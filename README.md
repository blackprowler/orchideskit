# Orchideskit

A desktop app for tracking a personal orchid collection on Windows 11 and Linux. Add a plant by name; each gets its own ID, even when names match. Data stays on your computer.

## Develop

From the repository root, run setup once after cloning and again after SDK or dependency updates:

| Platform | Setup |
| --- | --- |
| Windows 11 (PowerShell) | `./setup.ps1` |
| Linux (Bash, curl, tar) | `./setup.sh` |

Setup installs the exact SDK from `global.json` into `.dotnet/` and restores locked packages into `.dotnet/packages/`. No global SDK, administrator access or shell activation is needed. Use the local executable in either shell:

```sh
./.dotnet/dotnet build
./.dotnet/dotnet test
./.dotnet/dotnet run --project src/Orchideskit
```

Linux needs the [.NET system dependencies](https://learn.microsoft.com/dotnet/core/install/linux) and, to run the UI, X11 or XWayland and fontconfig. SQLite is bundled.

The app creates `collection.db` in `%LOCALAPPDATA%\Orchideskit` on Windows or `$XDG_DATA_HOME/Orchideskit` (normally `~/.local/share/Orchideskit`) on Linux. Set `ORCHIDESKIT_DATA_DIR` to an absolute directory to use a separate collection.

## SDK and dependencies

- To rebuild the local environment, delete `.dotnet/` and rerun setup. This does not touch the collection. Unset `NUGET_PACKAGES` if it overrides the repository cache.
- Normal restores are locked. If a restore fails unexpectedly, check the project and lock-file changes rather than regenerating the locks.
- For an intentional dependency change, edit the relevant `.csproj`. For an SDK upgrade, change `global.json` and rerun setup to install it. If the new SDK changes implicit packages, the locked restore will stop until you refresh the locks.

Refresh **only for an intentional change**, then review and commit the affected `packages.lock.json` files with it:

```sh
./.dotnet/dotnet restore --force-evaluate -p:RestoreLockedMode=false
./.dotnet/dotnet restore --locked-mode
./.dotnet/dotnet test --no-restore
```

## Native builds

Install the [Native AOT build prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites). Setup restores both targets; publish the matching one **on the target OS**:

```sh
./.dotnet/dotnet publish src/Orchideskit -c Release -r win-x64 --no-restore -o artifacts/win-x64
./.dotnet/dotnet publish src/Orchideskit -c Release -r linux-x64 --no-restore -o artifacts/linux-x64
```

Keep the executable and native libraries together. No .NET installation is needed on the destination machine.

## Coding agents

Start Codex, Google Antigravity or Pi at the repository root. See [AGENTS.md](AGENTS.md) for project rules and [.agents/skills](.agents/skills) for shared workflows. Pi discovers project skills in trusted workspaces; run `/reload` after edits.
