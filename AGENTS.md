# Orchideskit

Local-first orchid collection for Windows 11 and Linux. C# / .NET 10, Avalonia, SQLite.

## Simple Made Easy

- Change one behavior at a time. Prefer plain data and functions to new layers, frameworks or shared mutable state.
- `src/Orchideskit/Orchid.cs` holds immutable data and pure rules. An ID identifies a plant; two plants can share a name.
- `OrchidStore.cs` owns parameterized SQL. Preserve existing collections. Never reset a database to fix a schema mismatch.
- `App.axaml.cs` selects the data directory. `MainWindow.axaml` and its code-behind own presentation and input, not business rules or SQL. Keep blocking I/O off the UI thread.
- Keep paths and APIs portable. Use compiled bindings and check native publishing when changing dependencies.

## Verify from the repository root

- Use `./.dotnet/dotnet` in every shell, not a system SDK. On a fresh checkout or after SDK/lock changes, run `./setup.sh` (Linux) or `./setup.ps1` (Windows PowerShell). No activation required. Never commit `.dotnet/`.
- Run `./.dotnet/dotnet build` and `./.dotnet/dotnet test`. Add focused tests in `tests/Orchideskit.Tests` for changed behavior.
- Restores are locked by default. Never bypass a mismatch just to pass a build. For an intentional SDK or dependency update follow [README.md](README.md#sdk-and-dependencies), review and commit the generated `packages.lock.json` changes. Do not edit lock files manually.
- Never use personal data for testing. Set `ORCHIDESKIT_DATA_DIR` to a new absolute temporary directory before running the UI.
- Report what ran and what could not be verified. Cross-publishing is not a runtime test.

## Shared skills

Codex, Google Antigravity and Pi use `.agents/skills/<name>/SKILL.md`. Keep a single copy with matching `name` and a task-specific `description` in YAML frontmatter.

- `desktop-smoke-test` — exercise Avalonia with an isolated collection.
- `sqlite-schema-change` — evolve the schema without losing plants.
