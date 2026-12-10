# issues-mcp

<!-- mcp-name: io.github.usikpavel/issues-mcp -->

[![nuget](https://img.shields.io/nuget/v/IssuesMcp)](https://www.nuget.org/packages/IssuesMcp)
![OS](https://img.shields.io/badge/OS-Windows%20%7C%20Linux-blue)
[![license](https://img.shields.io/badge/license-MIT-green)](LICENSE)

**English** | [Русский](README.ru.md)

Issue queue for your git repository: a .NET tool and an MCP server for AI agents. Tasks are plain
markdown files in `Issues/`, stored in your repository next to the code. The tool keeps them in sync
across git worktrees and branches, finds and reads them by number, moves them between queues, shows a
local viewer and talks to MCP clients. There is no external service.

[![Issues viewer](assets/issues-ui.png)](assets/issues-ui.png)

*Click the image to open the full-size screenshot.*

> **Status: 0.1.1.** Commands and tool names may change before 1.0.

Used by [Solo .NET Harness](https://github.com/usikpavel/solo-dotnet-harness) — a repository workplace
for a solo .NET developer.

## What it does

- **Numbers.** `counter reserve` gives the next task number once for all worktrees and commits
  `Issues/COUNTER.md` to `dev`.
- **Reading.** `find` and `show` look up a task by number in every git worktree, without guessing paths.
- **Queues.** `move` and `review` move a task file with `git mv` and a commit; `review` also writes the
  ready marker and checks `status --strict`.
- **Status.** `status` shows `In Progress` and `Review` from git history and branch state.
- **Passport.** `resume` prints where a task lives, its branch, commits and issue-file changes.
- **Viewer.** `ui` serves a local read-only page with tasks from all worktrees.
- **MCP.** `mcp` runs a stdio server so an AI agent can list, read, move and create tasks.

## Requirements

- .NET 10 SDK or runtime. The viewer uses the ASP.NET Core shared framework; the SDK includes it.
- `git` on `PATH`.
- A git repository with `Issues/` queues and an `AGENTS.md` file at the root (see the layout below).
  Use `--repo` or `ISSUES_REPO` when the current folder is not the repository root.

## Install

### dnx (one-off)

```bash
dnx IssuesMcp@0.1.1 --yes --version
```

### Global tool

```bash
dotnet tool install -g IssuesMcp --version 0.1.1
issues --version
```

### Local tool manifest

```bash
dotnet new tool-manifest
dotnet tool install IssuesMcp --version 0.1.1
dotnet tool restore
dotnet tool run issues --version
```

The package is also an MCP server: `PackageType=McpServer`, `.mcp/server.json` is inside the package.

## Quick start

```bash
issues counter reserve
issues show 42
issues status --strict
issues ui --port 9181
```

## Repository layout

```text
<repo>/
├── AGENTS.md
└── Issues/
    ├── COUNTER.md
    ├── Backlog/
    ├── In Progress/
    │   └── 042. Feat - example task.md
    ├── Review/
    └── Done/
```

Queues: `Immediately`, `Backlog`, `In Progress`, `Review`, `Delayed`, `Declined`, `Done`. A task file
is named `{ddd}. {Category} - {title}.md`. Categories: `Bug`, `Feat`, `Refactor`, `Arch`, `Infra`,
`Docs`, `Test`, `Research`, `Report`; an unknown category is shown as `Other`.

Subtasks live in a folder named after the task: `Issues/In Progress/042/042.1. Test - example.md`.

## Commands

| Command | What it does |
|---|---|
| `issues counter get` | Current counter and the next number (also the default command). |
| `issues counter reserve` | Reserve the next number, write and commit `Issues/COUNTER.md` to `dev`. |
| `issues counter set <n>` | Set the counter manually in the main worktree on `dev`. |
| `issues counter sync` | Raise the counter to the maximum task number in all worktrees. |
| `issues status` | `In Progress`, `Review` and the counter from git history. |
| `issues status --json` | Machine-readable report. |
| `issues status --strict` | Exit code 1 when a ready task is still in `In Progress`, or a plan slice has no file. |
| `issues find <n>` | Find a task file in all worktrees. |
| `issues find --category <c>` | List task files of one category (no number). |
| `issues show <n>` | Print a task in UTF-8. |
| `issues show <n> --path-only` | Print only the absolute path. |
| `issues show <n> --hash` | Print the path, tree, queue and SHA-256. |
| `issues resume <n>` | Task passport: tree, branch, ahead/behind, commits, issue-file changes. |
| `issues move <n> --tree <tree> --to <queue>` | Move one task file with `git mv` and one commit. |
| `issues review <n> --tree <tree> [--note <text>]` | Add the ready marker, move to `Review`, commit and check strict. |
| `issues index [--json]` | Index tasks across all worktrees. |
| `issues ui [--port 9181] [--no-browser]` | Local read-only task viewer. |
| `issues mcp [--http [--port 9180]] [--repo <path>]` | MCP server over stdio or HTTP. |

Common options: `--repo <path>` (repository root), `--tree <tree>` (`default`, a worktree folder or a
full path), `--queue <queue>`, `--category <category>`, `--json` where supported.

## Exit codes

| Code | Meaning |
|---|---|
| `0` | Found / command completed. |
| `1` | Bad input, unknown queue or a failure. |
| `2` | Task not found. |
| `3` | The number exists in several places; pass `--tree` or `--queue`. |
| `4` | `--expected-hash` did not match; the move was not performed. |

## Finding and reading

`find` and `show` build an index from `git worktree list`, so the answer does not depend on the current
folder. When a number exists in several worktrees, `show` exits with code `3` and lists the copies;
`--tree` or `--queue` selects one.

`show --path-only` prints a path that can be passed to an editor or another tool. `show --json` returns
`treeId`, `queue`, `relativePath`, `fullPath`, `hash` and `isDirty`.

## Moving a task

`move` moves **one** file of **one** worktree to another queue: `git mv`, one commit with the message
`042: файл задачи → Review (#42)`, and `--no-commit` leaves the move staged.

| File state | `--expected-hash` | What `move` does |
|---|---|---|
| Clean (matches `HEAD`) | not needed | Moves and commits. |
| Changed | provided | Mismatch: exit `4`; match: moves with the change. |
| Changed | not provided | Exit `1`: take the hash from `show --hash` or pass `--force`. |
| Any | `--force` | Skips the hash check. |

`review` adds the `[готово к ревью]` marker to the `Состояние работ` section (or appends the section),
commits the file, moves it to `Review` and prints the `status --strict` result. It is the one-command way
to hand a task to review.

## Viewer

`issues ui` binds Kestrel to `127.0.0.1` only and shows tasks from all git worktrees. It is read-only:
the viewer never writes to `Issues/`. The default port is `9181`; the page polls `/api/index` every two
seconds with `If-None-Match` and gets `304` when nothing changed. The interface is English or Russian;
the `RU`/`EN` button remembers the choice.

`GET /api/index` returns trees, tasks, occurrences and warnings. `GET /api/file?tree=<id>&path=Issues/…md`
returns a file inside `Issues/`. `POST /api/open` opens a file with the default application; it requires
the `X-Issues-Ui: 1` header and a matching `Origin`.

## MCP

The server speaks stdio. The repository root is passed with `--repo`, or with the `ISSUES_REPO`
environment variable.

```json
{
  "mcpServers": {
    "issues": {
      "command": "dnx",
      "args": ["IssuesMcp@0.1.1", "--yes", "mcp"],
      "env": { "ISSUES_REPO": "D:\\work\\my-repo" }
    }
  }
}
```

With a global tool, set `command` to `issues` and `args` to `["mcp"]`. With a local tool, use
`dotnet`, `["tool", "run", "issues", "mcp"]`.

The server also speaks streamable HTTP: `issues mcp --http [--port 9180]` serves the same tools on
`http://127.0.0.1:9180/mcp`. Loopback only, no TLS and no auth, like the viewer; stdio stays the
default.

The server exposes `issues_*` tools: `issues_trees`, `issues_list`, `issues_show`, `issues_check`,
`issues_counter` and `issues_move`. They see all worktrees at once, so an agent does not have to guess a
tree in every call.

The `project_*` tools (`project_status`, `project_worktree_status`, `project_check`, `project_build`,
`project_test`) are an integration with [Solo .NET Harness](https://github.com/usikpavel/solo-dotnet-harness):
they run `Tools/status`, `Tools/worktree`, `Tools/check` and `Tools/dotnet-build` from the repository.
In a repository without those tools they return a clear error.

## Update and uninstall

```bash
dotnet tool update -g IssuesMcp
dotnet tool uninstall -g IssuesMcp
```

After updating a running viewer or MCP server, restart it: the process keeps the old version.

## Build from source

```bash
dotnet build issues.slnx -c Release
dotnet test --solution issues.slnx -c Release
dotnet pack src/Issues/Issues.csproj -c Release -o nupkg
```

The viewer model tests run separately:

```bash
node --test tests/Issues.Tests/view-model.test.js
```

## License

MIT. See [LICENSE](LICENSE).
