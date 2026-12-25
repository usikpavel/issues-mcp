# issues-mcp

**Compact md-based MCP issue tracker, like Jira for your agent.**

<!-- mcp-name: io.github.usikpavel/issues-mcp -->

[![nuget](https://img.shields.io/nuget/v/IssuesMcp)](https://www.nuget.org/packages/IssuesMcp)
![OS](https://img.shields.io/badge/OS-Windows%20%7C%20Linux-blue)
[![license](https://img.shields.io/badge/license-MIT-green)](https://github.com/usikpavel/issues-mcp/blob/v0.1.5/LICENSE)

**English** | [Русский](https://github.com/usikpavel/issues-mcp/blob/v0.1.5/README.ru.md)

An issue queue that lives in your git repository: a .NET tool and an MCP server for AI agents. Tasks
are plain markdown files in `Issues/`, next to the code. The tool finds and reads them by number across
git worktrees and branches, moves them between queues, shows a local dashboard and talks to MCP clients.
There is no external service.

[![Issues dashboard](https://raw.githubusercontent.com/usikpavel/issues-mcp/v0.1.5/assets/issues-ui.png)](https://raw.githubusercontent.com/usikpavel/issues-mcp/v0.1.5/assets/issues-ui.png)

> **Status: 0.1.5.** Commands and tool names may change before 1.0.

> **Used by [Solo .NET Harness](https://github.com/usikpavel/solo-dotnet-harness); its [`issues` skill](https://github.com/usikpavel/solo-dotnet-harness/blob/main/Skills/issues/SKILL.md) sets the workflow for this tool: when to create a task, how to describe it, queues, and the review gate.**

> **Used by [issue-worktree](https://github.com/usikpavel/issue-worktree) through the `Issues.Core` library.**

## What is issues-mcp?

issues-mcp is a CLI and MCP server for task files in `Issues/`: it keeps them consistent across git
worktrees and agents. It is for a developer who keeps tasks as text, works in git worktrees, and often
hands work to an AI agent.

A task tracker usually lives in another service. The code is in git; the task is in a browser tab. You
copy the task into the agent chat, and after a new chat the agent no longer knows which branch,
worktree or file the work belongs to. You have to remember it too.

Here the task is a markdown file in `Issues/`, committed with the change it describes. `git log`, your
editor and the agent read the same file. There is no second copy and no sync.

Plain files are enough in one folder. They start to slip when worktrees and parallel agents enter the
picture:

- the same task number exists in several worktrees, and it is not obvious which copy is current;
- two agents reserve the same number at the same time;
- a hand-made move stays uncommitted or loses its history;
- after a break, neither you nor the agent remembers where the task lives.

issues-mcp closes these gaps without adding a server. It does not replace the files; it keeps them
consistent.

## Key Features

- **One number for all worktrees.** `issues counter reserve` takes the next number under a lock, writes
  `Issues/COUNTER.md` and commits it to `dev`. Two agents in two worktrees cannot get the same number.
- **A task found by number, not by path.** `issues show 42` finds the file in any worktree and prints it
  in UTF-8. If the number exists in several places, it says so instead of picking one; `--tree` or
  `--queue` chooses. `--path-only` gives a path for your editor or agent.
- **A safe handoff to an agent.** The MCP server exposes `issues_*` tools that see every worktree at
  once: list, read, check the index, reserve numbers and move files. The agent does not guess a tree in
  every call, and you do not paste paths.
- **A passport after a break.** `issues resume 42` prints the tree, branch, ahead/behind, task commits
  and changes to task files. One command instead of five, and a new chat can start from facts.
- **Review as one step.** `issues review 42 --tree 42` writes the ready marker, moves the file with
  `git mv`, commits, and runs the strict check. The move is in git history, not in an uncommitted
  working copy.
- **A guard against stale moves.** `move` accepts `--expected-hash`. If the file changed after the agent
  read it, the move is refused with exit code 4 instead of overwriting the newer version.
- **Dashboard.** `issues ui` shows tasks from all worktrees on a local read-only
  page: queues, categories, search and keyboard navigation. It binds to `127.0.0.1`, works offline and
  never writes to `Issues/`.
- **A check for CI.** `issues status --strict` exits with code 1 when a task is marked ready
  but still sits in `In Progress`, or a plan slice has no task file. `--json` gives the same report to
  scripts, so it is easy to wire into CI or a pre-commit hook.
- **No lock-in.** The tasks are plain markdown; the tool only reads and moves them. Uninstall it, and
  the files, history and links still work in git and on GitHub.

## Examples

```bash
issues counter reserve                     # 42 — once for all worktrees
git worktree add ../42 -b issue/42-add-feature
issues move 42 --tree 42 --to "In Progress"
# ... code and commits that reference (#42) ...
issues resume 42                           # tree, branch, commits, task-file changes
issues review 42 --tree 42                 # ready marker, move to Review, commit, strict check
issues ui                                  # every task from every worktree, read-only
```

## When not to use it

- **You need a tracker for people outside the repository.** Notifications, sprint boards, assigning
  work, permissions, time tracking, search across repositories — GitHub Issues, Linear or Jira are the
  right tools. issues-mcp does not try to be one.
- **Non-developers must see the tasks.** They would need a git client or the local dashboard; there is no
  shared web service.
- **You work alone in one folder, without worktrees or agents.** Plain markdown and your editor are
  enough. The tool becomes useful when copies, numbers and parallel work multiply.
- **Your repository has no `dev` branch and no `baseBranch` setting.** The base branch is `dev` by
  default; set `baseBranch` in `.solodotnetharness/harness.json` to use another branch.
- **You need tested macOS support.** CI covers Windows and Linux; macOS is not tested yet.

## Requirements

- .NET 10 SDK or runtime. The dashboard uses the ASP.NET Core shared framework; the SDK includes it.
- `git` on `PATH`.
- A git repository with `Issues/` queues (see the layout below). The repository root is found by
  `AGENTS.md`, or passed with `--repo` / `ISSUES_REPO`.
- A base branch: `dev` by default, or `baseBranch` from `.solodotnetharness/harness.json`. `counter`
  writes and commits `Issues/COUNTER.md` to it.

## Base branch

`status`, `review`, `resume` and `counter` use the base branch. By default it is `dev`. A project with
another base branch (for example `master`) sets it in `.solodotnetharness/harness.json`:

```json
{ "baseBranch": "master" }
```

`issues status --base <branch>` overrides the setting for one call. An empty `baseBranch` is an error.

## Installation

### dnx (one-off)

```bash
dnx IssuesMcp@0.1.5 --yes -- --version
```

### Global tool

```bash
dotnet tool install -g IssuesMcp --version 0.1.5
issues --version
```

### Local tool manifest

```bash
dotnet new tool-manifest
dotnet tool install IssuesMcp --version 0.1.5
dotnet tool restore
dotnet tool run issues --version
```

The package is also an MCP server: `PackageType=McpServer`, `.mcp/server.json` is inside the package.

## Repository structure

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
| `issues counter reserve` | Reserve the next number, write and commit `Issues/COUNTER.md` to the base branch. |
| `issues counter set <n>` | Set the counter manually in the main worktree on the base branch. |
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
| `issues cleanup [--tree <tree>] [--dry-run]` | Remove empty task folders left after moving the last task file out. |
| `issues index [--json]` | Index tasks across all worktrees. |
| `issues ui [--port 9181] [--no-browser]` | Local read-only dashboard. |
| `issues mcp [--http [--port 9180]] [--repo <path>]` | MCP server over stdio or HTTP. |

Common options: `--repo <path>` (repository root), `--tree <tree>` (`default`, a worktree folder or a
full path), `--queue <queue>`, `--category <category>`, `--json` where supported; `--base <branch>`
(base branch for `status`; default: `baseBranch` from `harness.json`, then `dev`).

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

After the move is committed, empty task folders left behind (`Issues/<queue>/<NNN>/`) are removed.
`issues cleanup [--tree <tree>] [--dry-run]` removes the folders left by earlier moves in all queues of
one tree; without `--tree` it cleans the main tree.

## Dashboard

`issues ui` binds Kestrel to `127.0.0.1` only and shows tasks from all git worktrees. It is read-only:
the dashboard never writes to `Issues/`. The default port is `9181`; the page polls `/api/index` every two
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
      "args": ["IssuesMcp@0.1.5", "--yes", "mcp"],
      "env": { "ISSUES_REPO": "D:\\work\\my-repo" }
    }
  }
}
```

With a global tool, set `command` to `issues` and `args` to `["mcp"]`. With a local tool, use
`dotnet`, `["tool", "run", "issues", "mcp"]`.

The server also speaks streamable HTTP: `issues mcp --http [--port 9180]` serves the same tools on
`http://127.0.0.1:9180/mcp`. Loopback only, no TLS and no auth, like the dashboard; stdio stays the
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

After updating a running dashboard or MCP server, restart it: the process keeps the old version.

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

MIT. See [LICENSE](https://github.com/usikpavel/issues-mcp/blob/v0.1.5/LICENSE).
