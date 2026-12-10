# issues-mcp

[![nuget](https://img.shields.io/nuget/v/IssuesMcp)](https://www.nuget.org/packages/IssuesMcp)
![OS](https://img.shields.io/badge/OS-Windows%20%7C%20Linux-blue)
[![license](https://img.shields.io/badge/license-MIT-green)](LICENSE)

[English](README.md) | **Русский**

Очередь задач для git-репозитория: .NET-инструмент и MCP-сервер для агентов. Задачи лежат markdown-файлами
в `Issues/`; инструмент находит и читает их по номеру, переносит между очередями, показывает локальный
просмотрщик и работает с MCP-клиентами.

> **Статус: 0.1.0.** До 1.0 команды и имена инструментов могут меняться.

## Установка

```bash
dotnet tool install -g IssuesMcp
issues --version
```

Через `dnx` (без установки):

```bash
dnx IssuesMcp@0.1.0 --yes --version
```

## Быстрый старт

```bash
issues counter reserve
issues show 61
issues status --strict
issues ui --port 9180
```

Инструмент ждёт git-репозиторий с каталогом `Issues/` и файлом `AGENTS.md` в корне. Если текущий каталог —
не корень репозитория, передайте `--repo` или переменную окружения `ISSUES_REPO`.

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

Полная документация готовится.
