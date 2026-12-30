# AGENTS.md

Browser-only Blazor WebAssembly apps. Read [README.md](README.md) first: it has the commands, the layout and the decisions.

- An app never references another app. Shared code goes to `shared/` when a second app needs it.
- No servers, no telemetry, no files from a CDN. The content security policy blocks other sites; don't loosen it.
- Migrations in a `DatabaseSettings` are only ever added at the end: users have databases of every earlier version.
- Test the published site (`tools/Build-Site.ps1`) after changing dependencies: trimming only happens there.
- An IL2026 error means trimming can break the code in the published app. Example: give SQL parameters with `WithParameter(name, value)`,
  not `WithParameters(new { ... })`.
- Tests use TUnit.
