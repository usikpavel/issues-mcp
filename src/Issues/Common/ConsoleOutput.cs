using System.Text;

namespace Issues.Common;

/// <summary>
/// Writes tool output as UTF-8. The console code page is not changed: it is shared by every process in
/// the window. When stdout or stderr is redirected (a pipe or a file), the stream is replaced with a
/// UTF-8 writer, so non-ASCII text survives the caller's capture.
/// </summary>
public static class ConsoleOutput
{
    static bool _applied;

    public static void Utf8()
    {
        if (_applied)
        {
            return;
        }

        _applied = true;

        try
        {
            if (Console.IsOutputRedirected)
            {
                Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true });
            }

            if (Console.IsErrorRedirected)
            {
                Console.SetError(new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true });
            }
        }
        catch (IOException)
        {
            // No console (a service) - print as is.
        }
        catch (System.Security.SecurityException)
        {
            // No permission - the same.
        }
    }

    /// <summary>Writes a ready report in one call, so the caller does not lose the tail.</summary>
    public static void Write(string text) => Console.Out.Write(text);

    /// <summary>Joins lines with the platform newline.</summary>
    public static string Lines(IEnumerable<string> lines)
        => string.Join(Environment.NewLine, lines) + Environment.NewLine;
}
