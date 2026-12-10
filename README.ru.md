# issues-mcp

[![nuget](https://img.shields.io/nuget/v/IssuesMcp)](https://www.nuget.org/packages/IssuesMcp)
![OS](https://img.shields.io/badge/OS-Windows%20%7C%20Linux-blue)
[![license](https://img.shields.io/badge/license-MIT-green)](LICENSE)

[English](README.md) | **Русский**

Очередь задач для вашего git-репозитория: .NET-инструмент и MCP-сервер для агентов. Задачи — обычные
markdown-файлы в `Issues/`, лежат в вашем репозитории рядом с кодом. Инструмент синхронизирует их между
git-деревьями и ветками, находит и читает по номеру, переносит между очередями, показывает локальный
просмотрщик и работает с MCP-клиентами. Внешнего сервиса нет.

[![Просмотрщик задач](assets/issues-ui.png)](assets/issues-ui.png)

*Нажмите на картинку, чтобы открыть скриншот в полном размере.*

> **Статус: 0.1.0.** До 1.0 команды и имена инструментов могут меняться.

Используется в [Solo .NET Harness](https://github.com/usikpavel/solo-dotnet-harness) — рабочем месте
для solo .NET-разработчика.

## Что делает

- **Номера.** `counter reserve` выдаёт следующий номер задачи один раз для всех деревьев и коммитит
  `Issues/COUNTER.md` в `dev`.
- **Чтение.** `find` и `show` ищут задачу по номеру во всех git-деревьях, без угадывания путей.
- **Очереди.** `move` и `review` переносят файл задачи через `git mv` и коммит; `review` ещё пишет
  маркер готовности и проверяет `status --strict`.
- **Состояние.** `status` показывает `In Progress` и `Review` по git-истории и веткам.
- **Паспорт.** `resume` печатает, где лежит задача, её ветку, коммиты и правки файлов задач.
- **Просмотрщик.** `ui` поднимает локальную страницу только для чтения с задачами из всех деревьев.
- **MCP.** `mcp` запускает stdio-сервер, чтобы агент мог читать, искать, переносить и заводить задачи.

## Требования

- .NET 10 SDK или runtime. Просмотрщик использует общий фреймворк ASP.NET Core; в SDK он есть.
- `git` в `PATH`.
- Git-репозиторий с очередями `Issues/` и файлом `AGENTS.md` в корне (структура ниже). Если текущий
  каталог — не корень, передайте `--repo` или переменную `ISSUES_REPO`.

## Установка

### dnx (разовый запуск)

```bash
dnx IssuesMcp@0.1.0 --yes --version
```

### Глобальный инструмент

```bash
dotnet tool install -g IssuesMcp --version 0.1.0
issues --version
```

### Локальный манифест

```bash
dotnet new tool-manifest
dotnet tool install IssuesMcp --version 0.1.0
dotnet tool restore
dotnet tool run issues --version
```

Пакет одновременно является MCP-сервером: `PackageType=McpServer`, внутри пакета лежит `.mcp/server.json`.

## Быстрый старт

```bash
issues counter reserve
issues show 42
issues status --strict
issues ui --port 9181
```

## Структура репозитория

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

Очереди: `Immediately`, `Backlog`, `In Progress`, `Review`, `Delayed`, `Declined`, `Done`. Файл задачи
называется `{ddd}. {Категория} - {название}.md`. Категории: `Bug`, `Feat`, `Refactor`, `Arch`, `Infra`,
`Docs`, `Test`, `Research`, `Report`; неизвестная показывается как `Other`.

Подзадачи лежат в каталоге задачи: `Issues/In Progress/042/042.1. Test - example.md`.

## Команды

| Команда | Что делает |
|---|---|
| `issues counter get` | Текущий счётчик и следующий номер (она же команда по умолчанию). |
| `issues counter reserve` | Зарезервировать номер, записать и закоммитить `Issues/COUNTER.md` в `dev`. |
| `issues counter set <n>` | Задать счётчик вручную в основном дереве на `dev`. |
| `issues counter sync` | Поднять счётчик до максимального номера по всем деревьям. |
| `issues status` | `In Progress`, `Review` и счётчик по git-истории. |
| `issues status --json` | Машинный отчёт. |
| `issues status --strict` | Код 1, если готовая задача ещё в `In Progress` или у слайса плана нет файла. |
| `issues find <n>` | Найти файл задачи во всех деревьях. |
| `issues find --category <c>` | Список файлов одной категории (без номера). |
| `issues show <n>` | Напечатать задачу в UTF-8. |
| `issues show <n> --path-only` | Только абсолютный путь. |
| `issues show <n> --hash` | Путь, дерево, очередь и SHA-256. |
| `issues resume <n>` | Паспорт задачи: дерево, ветка, ahead/behind, коммиты, правки файлов задач. |
| `issues move <n> --tree <tree> --to <queue>` | Перенести один файл через `git mv` и один коммит. |
| `issues review <n> --tree <tree> [--note <text>]` | Маркер готовности, перенос в `Review`, коммит и проверка strict. |
| `issues index [--json]` | Индекс задач по всем деревьям. |
| `issues ui [--port 9181] [--no-browser]` | Локальный просмотрщик только для чтения. |
| `issues mcp [--http [--port 9180]] [--repo <path>]` | MCP-сервер по stdio или HTTP. |

Общие опции: `--repo <path>` (корень репозитория), `--tree <tree>` (`default`, каталог worktree или
полный путь), `--queue <queue>`, `--category <category>`, `--json` где поддерживается.

## Коды возврата

| Код | Значение |
|---|---|
| `0` | Найдено / команда выполнена. |
| `1` | Неверный вход, неизвестная очередь или сбой. |
| `2` | Задача не найдена. |
| `3` | Номер есть в нескольких местах; передайте `--tree` или `--queue`. |
| `4` | `--expected-hash` не совпал; перенос не выполнен. |

## Поиск и чтение

`find` и `show` строят индекс по `git worktree list`, поэтому ответ не зависит от текущего каталога.
Если номер есть в нескольких деревьях, `show` возвращает код `3` и список копий; `--tree` или `--queue`
выбирает одну.

`show --path-only` печатает путь, который можно отдать редактору или другому инструменту. `show --json`
возвращает `treeId`, `queue`, `relativePath`, `fullPath`, `hash` и `isDirty`.

## Перенос задачи

`move` переносит **один** файл **одного** дерева в другую очередь: `git mv`, один коммит с сообщением
`042: файл задачи → Review (#42)`, а `--no-commit` оставляет перемещение в индексе.

| Состояние файла | `--expected-hash` | Что делает `move` |
|---|---|---|
| Чистый (совпадает с `HEAD`) | не нужен | Переносит и коммитит. |
| Изменённый | указан | Не совпал: код `4`; совпал: переносит вместе с правкой. |
| Изменённый | не указан | Код `1`: возьмите хеш из `show --hash` или передайте `--force`. |
| Любой | `--force` | Снимает проверку хеша. |

`review` дописывает маркер `[готово к ревью]` в раздел `Состояние работ` (или добавляет раздел),
коммитит файл, переносит его в `Review` и печатает итог `status --strict`. Это сдача задачи одной
командой.

## Просмотрщик

`issues ui` слушает только `127.0.0.1` и показывает задачи из всех git-деревьев. Просмотрщик только
читает: в `Issues/` он никогда не пишет. Порт по умолчанию — `9181`; страница опрашивает `/api/index`
раз в две секунды с `If-None-Match` и получает `304`, если ничего не изменилось. Язык интерфейса —
английский или русский; кнопка `RU`/`EN` запоминает выбор.

`GET /api/index` отдаёт деревья, задачи, вхождения и предупреждения. `GET /api/file?tree=<id>&path=Issues/…md`
возвращает файл внутри `Issues/`. `POST /api/open` открывает файл приложением по умолчанию; нужен
заголовок `X-Issues-Ui: 1` и совпадающий `Origin`.

## MCP

Сервер работает по stdio. Корень репозитория передаётся через `--repo` или переменную окружения
`ISSUES_REPO`.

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

С глобальным инструментом укажите `command` = `issues` и `args` = `["mcp"]`. С локальным — `dotnet`
и `["tool", "run", "issues", "mcp"]`.

Сервер умеет и streamable HTTP: `issues mcp --http [--port 9180]` отдаёт те же инструменты на
`http://127.0.0.1:9180/mcp`. Только loopback, без TLS и авторизации, как у просмотрщика; stdio
остаётся режимом по умолчанию.

Сервер даёт инструменты `issues_*`: `issues_trees`, `issues_list`, `issues_show`, `issues_check`,
`issues_counter` и `issues_move`. Они видят все деревья сразу, поэтому агенту не нужно угадывать дерево
в каждом вызове.

Инструменты `project_*` (`project_status`, `project_worktree_status`, `project_check`, `project_build`,
`project_test`) — интеграция с [Solo .NET Harness](https://github.com/usikpavel/solo-dotnet-harness):
они запускают `Tools/status`, `Tools/worktree`, `Tools/check` и `Tools/dotnet-build` из репозитория.
В репозитории без этих инструментов они возвращают понятную ошибку.

## Обновление и удаление

```bash
dotnet tool update -g IssuesMcp
dotnet tool uninstall -g IssuesMcp
```

После обновления работающий просмотрщик или MCP-сервер нужно перезапустить: процесс держит старую
версию.

## Сборка из исходников

```bash
dotnet build issues.slnx -c Release
dotnet test --solution issues.slnx -c Release
dotnet pack src/Issues/Issues.csproj -c Release -o nupkg
```

Тесты модели просмотрщика запускаются отдельно:

```bash
node --test tests/Issues.Tests/view-model.test.js
```

## Лицензия

MIT. См. [LICENSE](LICENSE).
