using System.Diagnostics;
using System.Text;

namespace Issues.Common;

/// <summary>Result of an external command: exit code and streams.</summary>
public sealed record ToolResult(int ExitCode, string StandardOutput, string StandardError)
{
    public bool Succeeded => ExitCode == 0;
}

/// <summary>Wait limits for an external command: silence in the streams and the total limit.</summary>
public sealed record CommandLimits(TimeSpan IdleTimeout, TimeSpan TotalTimeout);

/// <summary>The limit that fired: idle or total.</summary>
public enum CommandTimeoutKind
{
    Idle,
    Total,
}

/// <summary>
/// The command exceeded a limit and was killed together with its process tree. The last lines show where
/// it stopped; the caller adds the phase to the message.
/// </summary>
public sealed class CommandTimeoutException(string message, CommandTimeoutKind kind, string lastLines)
    : Exception(message)
{
    public CommandTimeoutKind Kind { get; } = kind;

    public string LastLines { get; } = lastLines;
}

/// <summary>
/// Runs an external command and captures its output. UTF-8 is set by the repository tools themselves.
/// stdin is closed, so the command does not wait for input. With <see cref="CommandLimits"/>, silence over
/// the idle limit and the total limit kill the process tree; the exception carries the last output lines.
/// </summary>
public static class CommandRunner
{
    const int LastLinesLimit = 20;
    static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    public static async Task<ToolResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string? workingDirectory,
        CancellationToken cancellationToken,
        CommandLimits? limits = null,
        Action<string>? onLine = null)
    {
        var info = Create(fileName, workingDirectory);
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        return await ExecuteAsync(info, cancellationToken, limits, onLine);
    }

    /// <summary>Runs `run.cmd` of a tool from `Tools/`.</summary>
    public static Task<ToolResult> RunToolAsync(
        string toolDirectory,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        string? workingDirectory = null,
        bool build = false)
    {
        var runCmd = Path.Combine(toolDirectory, "run.cmd");
        if (!File.Exists(runCmd))
        {
            throw new FileNotFoundException($"not found: {runCmd}");
        }

        // `/s /c` with an explicit quoted string: ArgumentList escapes quotes with a backslash, which
        // cmd.exe does not understand and breaks a path with spaces.
        var info = Create("cmd.exe", workingDirectory);
        info.Arguments = $"/d /s /c \"\"{runCmd}\" {string.Join(' ', arguments.Select(Quote))}\"";

        // Checks do not build tools: a rebuild on the fly waits 10 seconds for a busy exe.
        // The build step enables the build explicitly; otherwise a fresh tree has no exe yet.
        if (!build)
        {
            info.Environment["TOOLRUN_NOBUILD"] = "1";
        }

        return ExecuteAsync(info, cancellationToken, null, null);
    }

    static ProcessStartInfo Create(string fileName, string? workingDirectory)
    {
        var info = new ProcessStartInfo(fileName)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        if (workingDirectory is not null)
        {
            info.WorkingDirectory = workingDirectory;
        }

        return info;
    }

    static async Task<ToolResult> ExecuteAsync(
        ProcessStartInfo info,
        CancellationToken cancellationToken,
        CommandLimits? limits,
        Action<string>? onLine)
    {
        using var process = Process.Start(info)
            ?? throw new InvalidOperationException($"cannot start {info.FileName}");
        process.StandardInput.Close();

        var activity = new ActivityClock();
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        var output = PumpAsync(process.StandardOutput, stdout, onLine, activity);
        var errors = PumpAsync(process.StandardError, stderr, onLine, activity);

        CommandTimeoutKind? timeout = null;
        if (limits is null)
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        else
        {
            timeout = await WaitWithLimitsAsync(process, limits, activity, cancellationToken);
        }

        await Task.WhenAll(output, errors);

        if (limits is not null && timeout is { } kind)
        {
            var lastLines = LastLines(stdout, stderr);
            throw new CommandTimeoutException(
                $"command {info.FileName} {Describe(kind, limits)}; the process tree was killed. "
                + $"Last output lines:{Environment.NewLine}{lastLines}",
                kind,
                lastLines);
        }

        return new ToolResult(process.ExitCode, stdout.ToString(), stderr.ToString());
    }

    static async Task<CommandTimeoutKind?> WaitWithLimitsAsync(
        Process process,
        CommandLimits limits,
        ActivityClock activity,
        CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var exit = process.WaitForExitAsync(cancellationToken);
        while (true)
        {
            var finished = await Task.WhenAny(exit, Task.Delay(PollInterval, cancellationToken));
            if (finished == exit)
            {
                await exit;
                return null;
            }

            cancellationToken.ThrowIfCancellationRequested();

            var timeout = Stopwatch.GetElapsedTime(started) >= limits.TotalTimeout
                ? CommandTimeoutKind.Total
                : activity.SinceLastActivity() >= limits.IdleTimeout
                    ? CommandTimeoutKind.Idle
                    : (CommandTimeoutKind?)null;
            if (timeout is null)
            {
                continue;
            }

            Kill(process);
            await process.WaitForExitAsync(CancellationToken.None);
            return timeout;
        }
    }

    static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
            // The process exited between the check and Kill - nothing to kill.
        }
    }

    static async Task PumpAsync(
        StreamReader reader,
        StringBuilder buffer,
        Action<string>? onLine,
        ActivityClock activity)
    {
        var chunk = new char[4096];
        var pending = new StringBuilder();
        while (true)
        {
            var read = await reader.ReadAsync(chunk);
            if (read == 0)
            {
                break;
            }

            activity.Touch();
            buffer.Append(chunk, 0, read);
            if (onLine is null)
            {
                continue;
            }

            pending.Append(chunk, 0, read);
            EmitLines(pending, onLine);
        }

        if (onLine is not null && pending.Length > 0)
        {
            onLine(pending.ToString());
        }
    }

    static void EmitLines(StringBuilder pending, Action<string> onLine)
    {
        var start = 0;
        for (var i = 0; i < pending.Length; i++)
        {
            if (pending[i] != '\n')
            {
                continue;
            }

            onLine(pending.ToString(start, i - start).TrimEnd('\r'));
            start = i + 1;
        }

        if (start > 0)
        {
            pending.Remove(0, start);
        }
    }

    static string LastLines(StringBuilder stdout, StringBuilder stderr)
    {
        var lines = (stdout.ToString() + stderr.ToString())
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        return lines.Length == 0
            ? "(no output)"
            : string.Join(Environment.NewLine, lines.TakeLast(LastLinesLimit));
    }

    static string Describe(CommandTimeoutKind kind, CommandLimits limits)
        => kind == CommandTimeoutKind.Idle
            ? $"was silent for {limits.IdleTimeout.TotalSeconds:F0} s (idle limit)"
            : $"exceeded the total limit of {limits.TotalTimeout.TotalSeconds:F0} s";

    static string Quote(string value) => $"\"{value}\"";

    sealed class ActivityClock
    {
        long _last = Stopwatch.GetTimestamp();

        public void Touch() => Interlocked.Exchange(ref _last, Stopwatch.GetTimestamp());

        public TimeSpan SinceLastActivity() => Stopwatch.GetElapsedTime(Interlocked.Read(ref _last));
    }
}
