# issues-mcp

[![nuget](https://img.shields.io/nuget/v/IssuesMcp)](https://www.nuget.org/packages/IssuesMcp)
![OS](https://img.shields.io/badge/OS-Windows%20%7C%20Linux-blue)
[![license](https://img.shields.io/badge/license-MIT-green)](LICENSE)

**English** | [Русский](README.ru.md)

Issue queue for a git repository: a .NET tool and an MCP server for AI agents. Tasks live as markdown
files in `Issues/`; the tool finds and reads them by number, moves them between queues, shows a local
viewer and talks to MCP clients.

> **Status: 0.1.0.** Commands and tool names may change before 1.0.

## Install

```bash
dotnet tool install -g IssuesMcp
issues --version
```

With `dnx` (no install):

```bash
dnx IssuesMcp@0.1.0 --yes --version
```

## Quick start

```bash
issues counter reserve
issues show 61
issues status --strict
issues ui --port 9180
```

The tool expects a git repository with an `Issues/` folder and `AGENTS.md` at the root. Use `--repo` or
the `ISSUES_REPO` environment variable when the current folder is not the repository root.

## MCP

```json
{
  "mcpServers": {
    "issues": {
      "command": "dnx",
      "args": ["IssuesMcp@0.1.0", "--yes", "mcp"],
      "env": { "ISSUES_REPO": "D:\\work\\my-repo" }
    }
  }
}
```

Full documentation is being prepared.
