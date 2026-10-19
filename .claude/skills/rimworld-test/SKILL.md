---
name: rimworld-test
description: Test this RimWorld mod in the real game. Validate statically, build, junction-deploy into the Mods folder, launch RimWorld (optionally -quicktest), and read Player.log for errors caused by our mod, iterating until it loads cleanly. Use after any change to defs, patches, textures or C#, or when the user reports an in-game error.
---

# Test the mod in RimWorld

Background: `docs/kb/10-testing-debugging.md` (error-message table).

## Loop

1. **Static check**: `powershell -NoProfile -ExecutionPolicy Bypass -File tools\validate.ps1`. Fix all ERRORs first; it's much faster than a game launch.
2. **Build** if C# changed: `dotnet build src\<Namespace>\<Namespace>.csproj -c Debug`. If it fails because the DLL is locked, the game is running, so ask the user to close it.
3. **Deploy** (first time only): `powershell -NoProfile -ExecutionPolicy Bypass -File tools\deploy.ps1`. It creates the junction `RimWorld\Mods\rim_pmc_dev → repo\mod`. `-Activate` adds our packageId to `ModsConfig.xml`, after a backup; the game must be closed. **Ask before activating**, because it changes the user's mod list.
4. **Launch**: the game takes minutes to load with the user's ~150 mods. Ask the user whether to launch it for them, or whether they will launch it themselves:
   ```powershell
   Start-Process "D:\SteamLibrary\steamapps\common\RimWorld\RimWorldWin64.exe" -ArgumentList "-quicktest"
   ```
   `-quicktest` skips the menu and generates a small dev map. Steam must be running. Wait for the user to confirm the game reached the main menu or map. You can't see the screen.
5. **Read the log**:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-log.ps1 -Mine            # only our stuff
   powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-log.ps1 -Filter <text>   # anything specific
   powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-log.ps1 -Prev -Mine     # after the game closed and restarted
   ```
   Other mods' errors are pre-existing noise. Only fix errors that mention our prefix, namespace, packageId or files. If unsure whether an error is ours, compare with a log from a session without our mod (`-Prev`).
6. **Fix → repeat.** XML-only changes to existing defs can be tried with dev-mode *Hot reload Defs* (Debug actions → General) without restarting. New defs, patches, textures and C# need a restart.
7. **Functional check**: tell the user exactly what to verify in game: dev mode → Debug actions → *Spawn thing* / *Spawn pawn* / *Execute incident*, the info card values, gizmo behaviour, save + reload.

## Done criteria

- `validate.ps1` has 0 errors.
- `check-log.ps1 -Mine -Warnings` shows 0 error **and** 0 warning entries after a full load **and** after loading a save. Some game warnings name only one of our types, which `-Mine` matches.
- The feature behaves as intended in the user's in-game check.

Report remaining warnings honestly. Don't claim "works in game" unless the user confirmed it or the log plus behaviour prove it.
