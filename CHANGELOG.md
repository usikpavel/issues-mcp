# Changelog

## 0.1.4 — 2026-12-23

- Base branch is configurable with `baseBranch` in `.solodotnetharness/harness.json` (default `dev`);
  `counter`, `status`, `review` and `resume` use it. `--base` overrides it for `status`.

## 0.1.3 — 2026-12-11

- Add the compact tagline to the README, package description and MCP server metadata.

## 0.1.2 — 2026-12-11

- Use absolute image and link URLs in the README so NuGet renders the screenshot, badges and links.

## 0.1.1 — 2026-12-11

- Add the `mcp-name` marker to the README so the MCP Registry can verify package ownership.
- Shorten the MCP server description to fit the registry limit.

## 0.1.0 — 2026-12-10

- First public release: the `issues` CLI, the local viewer and the MCP server.
