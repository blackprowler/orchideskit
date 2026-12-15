---
name: desktop-smoke-test
description: Check Orchideskit startup, keyboard input and persistence in a disposable collection. Use after Avalonia, startup, packaging or native dependency changes.
---

Run from the repository root after the local SDK setup in `AGENTS.md`. Keep the same shell open for both launches. Never launch against the user's collection.

Linux (Bash):

```bash
ORCHIDESKIT_DATA_DIR=$(mktemp -d) || exit 1
export ORCHIDESKIT_DATA_DIR
./.dotnet/dotnet run --project src/Orchideskit
```

Windows (PowerShell):

```powershell
$env:ORCHIDESKIT_DATA_DIR = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
./.dotnet/dotnet run --project src/Orchideskit
```

1. Check that the empty collection opens, the count is zero and blank input adds nothing.
2. Add `Phalaenopsis 'Léa'` twice, once with Enter and once with the button. Expect two distinct IDs, newest first.
3. Close and relaunch with the same directory. Check both names, IDs and order. Resize to the smallest window and check the controls remain usable.
4. For packaging changes repeat with the published executable instead of the SDK command. Report the OS, build and observations. If no display is available, use a virtual display or explicitly mark UI checks unverified.
