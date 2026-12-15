# Orchideskit

A desktop app for tracking a personal orchid collection on Windows 11 and Linux. Add a plant by name; each gets its own ID, even when names match. Data stays on your computer.

## Develop

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Linux needs a graphical desktop with X11 or XWayland and fontconfig. SQLite is bundled.

```sh
dotnet build
dotnet test
dotnet run --project src/Orchideskit
```

The app creates `collection.db` in `%LOCALAPPDATA%\Orchideskit` on Windows or `$XDG_DATA_HOME/Orchideskit` (normally `~/.local/share/Orchideskit`) on Linux. Set `ORCHIDESKIT_DATA_DIR` to an absolute directory to use a separate collection.

## Native builds

Install the [Native AOT build prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites) and run the matching command **on the target OS**:

```sh
dotnet publish src/Orchideskit -c Release -r win-x64 -p:PublishAot=true -o artifacts/win-x64
dotnet publish src/Orchideskit -c Release -r linux-x64 -p:PublishAot=true -o artifacts/linux-x64
```

Keep the executable and native libraries together. No .NET installation is needed on the destination machine.

## Coding agents

Start Codex, Google Antigravity or Pi at the repository root. See [AGENTS.md](AGENTS.md) for project rules and [.agents/skills](.agents/skills) for shared workflows. Pi discovers project skills in trusted workspaces; run `/reload` after edits.
