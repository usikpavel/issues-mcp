# Contributing

Thanks for taking the time to contribute.

## Scope

- This repository is the issue queue tool and MCP server. It works with any git repository that uses
the `Issues/` layout.
- Keep one change per pull request; describe the behavior and the test that proves it.
- Add or update tests for behavior changes. A bug fix comes with a test that fails before it.
- Do not include internal task numbers, private paths, or credentials.
- Update `CHANGELOG.md` for user-visible changes.

## Development

Requirements: .NET 10 SDK, `git`, and Node.js for the viewer model tests.

```bash
dotnet build issues.slnx -c Release
dotnet test --solution issues.slnx -c Release
node --test tests/Issues.Tests/view-model.test.js
```

If your machine defines the `PLATFORM` environment variable, clear it before building.

Packaging:

```bash
dotnet pack src/Issues/Issues.csproj -c Release -o nupkg
dotnet pack src/Issues.Core/Issues.Core.csproj -c Release -o nupkg
```

## Pull requests

- Keep changes focused; do not mix refactoring with behavior changes.
- Explain why the change is needed and how it was verified.
- Public text is English; `README.ru.md` is the Russian translation.

## License

By contributing, you agree that your contributions are licensed under the MIT License.
