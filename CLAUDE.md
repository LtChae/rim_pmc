# rim_pmc — RimWorld mod project

This repo holds a RimWorld mod under development, plus the knowledge base, tools and skills used to build it.

## Environment (verified 2026-10-16)

| What | Where |
|---|---|
| Game version | **1.6.4871** (Odyssey era). All DLCs installed: Royalty, Ideology, Biotech, Anomaly, Odyssey |
| Game install | `D:\SteamLibrary\steamapps\common\RimWorld` |
| Vanilla defs (XML, greppable) | `D:\SteamLibrary\steamapps\common\RimWorld\Data\<Core\|Royalty\|...>\Defs` |
| Official modding notes | `D:\SteamLibrary\steamapps\common\RimWorld\ModUpdating.txt` |
| Game DLLs | `D:\SteamLibrary\steamapps\common\RimWorld\RimWorldWin64_Data\Managed` |
| Local mods (examples) | `D:\SteamLibrary\steamapps\common\RimWorld\Mods` (~82 mods) |
| Workshop mods | `D:\SteamLibrary\steamapps\workshop\content\294100` (~309 mods) |
| Harmony DLL | `D:\SteamLibrary\steamapps\workshop\content\294100\2009463077\1.6\Assemblies\0Harmony.dll` |
| Player.log, config, ModsConfig.xml | `%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\` |
| Decompiled game code (local only) | `.reference/decompiled/Assembly-CSharp/` (regenerate with `tools/decompile.ps1`) |

Tooling: .NET SDK 10 (`dotnet`), `ilspycmd` (global dotnet tool), git, PowerShell 5.1. **No Python**, so tools are PowerShell scripts.

The user's active mod list is large (~150 mods). It includes Combat Extended, Vanilla Expanded Framework, Humanoid Alien Races and Prepatcher. Consider CE compatibility for any combat content.

## Repo layout

```
CLAUDE.md          this file
docs/kb/           RimWorld modding knowledge base (start at docs/kb/README.md)
docs/design/       the mod's design (pmc-design.md is the source of truth for features and decisions)
tools/             PowerShell helpers (validate, find-def, deploy, check-log, originality-check, decompile)
.claude/skills/    project skills (rimworld-*)
mod/               the mod itself (created by the rimworld-new-mod skill); junctioned into the game's Mods folder
src/               C# project(s); build output goes to mod/1.6/Assemblies
art/               full-size source art (not shipped); scale into mod/ with tools/scale-texture.ps1 (docs/kb/14-art-style.md)
.reference/        decompiled game code. Gitignored, never commit or redistribute
```

## Skills (`.claude/skills/`)

| Skill | Use for |
|---|---|
| `rimworld-new-mod` | Scaffold `mod/` (+ optional C# project in `src/`) from verified templates |
| `rimworld-lookup` | Finding vanilla defs, XML fields, game code, and patterns in other mods |
| `rimworld-defs` | New content via XML Defs (weapons, apparel, pawnkinds, factions, research, ...) |
| `rimworld-patch` | PatchOperations on vanilla or other mods, plus Combat Extended compat |
| `rimworld-csharp` | Comps, components, saving, settings, Harmony, building the DLL |
| `rimworld-test` | Validate → build → deploy → launch → read Player.log loop |
| `rimworld-originality` | Plagiarism scan against all installed mods and vanilla |
| `rimworld-release` | Release checklist and Workshop upload |

## Running tools

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\<script>.ps1 [args]
```

## In-game self-test

`src/PMC/Debug/PMCSelfTest.cs` checks the mod's behaviour in a live game. To run it, set `$env:PMC_SELFTEST='1'` and launch with `-quicktest`. It runs after the new game starts, saves to `PMC_SelfTest`, reloads that save and checks it again. It then logs `[PMC selftest] done: all N checks ok` (or lists the BAD ones) to Player.log. Add checks to it for every new feature. It changes the colony, so use it only on quicktest maps.

To check that an older save still loads, set `$env:PMC_SELFTEST_LOAD='<save name>'` and launch without `-quicktest`. The game loads that save at startup and logs the migration checks (`RunMigrationCheck`) the same way.

## Hard rules

1. **No plagiarism.** Installed mods are for learning *patterns* only. Never copy their textures, sounds, descriptions, C# code or distinctive stat tables. Read [docs/kb/11-originality.md](docs/kb/11-originality.md) and run `tools/originality-check.ps1` before any release.
2. **Never redistribute game content.** That covers decompiled code, extracted vanilla textures and sounds, and DLC defs copied wholesale. Inheriting from vanilla abstract bases and referencing vanilla `texPath`s is fine.
3. **Look it up, don't guess.** Check field names against vanilla XML or the decompiled source before using them. RimWorld silently ignores some mistakes and logs errors for others.
4. **Target 1.6.** API changed in 1.6, e.g. `Thing.Tick()` is now `protected` and there is a new `TickInterval(int delta)`. Check `.reference` before trusting older tutorials.
5. Every change must load with **zero red errors** in Player.log (`tools/check-log.ps1`).
