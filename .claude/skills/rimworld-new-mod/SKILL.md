---
name: rimworld-new-mod
description: Scaffold the RimWorld mod in this repo (mod/ folder with About.xml, LoadFolders.xml, Common/1.6 folders, language keys, tools/project.psd1) and optionally the C# project under src/ that builds into mod/1.6/Assemblies. Use when the mod folder doesn't exist yet, or when adding the C# assembly to an XML-only mod.
---

# Scaffold the mod

Background: `docs/kb/01-mod-structure.md`, `docs/kb/04-csharp-setup.md`. Templates are in this skill's `templates/` folder.

## 1. Collect identity (ask the user; don't invent)

Ask in one AskUserQuestion round for whatever isn't already known:
- **Mod name** (display name)
- **Author** name
- **packageId**: `Author.ModName`, alphanumeric and dots, ≤ 60 chars, no "Ludeon". It is permanent once released.
- **Prefix** for defNames, texture folder and keys (e.g. `PMC_`). Short, unique, ends with `_`.
- **C# namespace / assembly name** (e.g. `PMC`). Needed only if C# is wanted now.
- Whether to include **C#** now (default: yes if the planned features need behaviour, not just data)

Check the packageId and prefix don't collide with installed mods:
`Select-String -Path "D:\SteamLibrary\steamapps\common\RimWorld\Mods\*\About\About.xml","D:\SteamLibrary\steamapps\workshop\content\294100\*\About\About.xml" -Pattern "<packageId>$id</packageId>"`,
and `powershell -NoProfile -ExecutionPolicy Bypass -File tools\find-def.ps1 "<Prefix>*" -Mods` (it should find nothing).

## 2. Create the structure

```
mod/About/About.xml                 <- templates/About.xml (fill placeholders; drop the HARMONY block if no C#)
mod/LoadFolders.xml                 <- templates/LoadFolders.xml
mod/Common/Defs/                    (empty, add .gitkeep)
mod/Common/Patches/
mod/Common/Textures/<PrefixNoUnderscore>/
mod/Common/Languages/English/Keyed/<Prefix>Keys.xml   <- templates/Keys.xml
mod/1.6/Assemblies/                 (only if C#)
mod/Compat/CombatExtended/Patches/  (only when combat content is planned)
tools/project.psd1
```

Placeholders:
- `__MOD_NAME__`, `__AUTHOR__`, `__PACKAGE_ID__`, `__NAMESPACE__`
- `__DESCRIPTION__`: write a one-line draft and tell the user it's a draft
- `__PREFIX__`: the prefix **without** its trailing underscore (e.g. `PMC`). Templates write `__PREFIX___SettingsCategory`, which becomes `PMC_SettingsCategory`.

Remove the `<!--HARMONY_START-->`…`<!--HARMONY_END-->` markers. Keep the content between them only if C# is included.

If C# is not included, drop the `Keys.xml` settings strings (they belong to the settings UI in ModEntry.cs) and leave an empty `<LanguageData/>`.

`tools/project.psd1` (read by all tools):

```powershell
@{
    ModName     = 'My Mod'
    PackageId   = 'Author.ModName'
    Prefix      = 'PMC_'
    Namespace   = 'PMC'
    DevLinkName = 'rim_pmc_dev'
}
```

## 3. C# project (optional)

```
Directory.Build.props                  <- templates/Directory.Build.props (repo root)
src/<Namespace>/<Namespace>.csproj     <- templates/Project.csproj
src/<Namespace>/ModEntry.cs            <- templates/ModEntry.cs
```

Replace `__NAMESPACE__` and `__PREFIX__` (same rule as above). Then build:

```powershell
dotnet build src\<Namespace>\<Namespace>.csproj -c Debug
```

Expected: `Build succeeded`, 0 warnings, and only `<Namespace>.dll` (+ pdb in Debug) in `mod/1.6/Assemblies/`. The template was verified to build with .NET SDK 10.

## 4. Verify

1. `powershell -NoProfile -ExecutionPolicy Bypass -File tools\validate.ps1`: 0 errors (an INFO about the missing Preview.png is expected).
2. Offer to run `tools\deploy.ps1` (junction into the game's Mods folder) and `-Activate`. This modifies the user's game config, so ask first.
3. Suggest `git init` + first commit if the repo isn't under version control (ask first).

Then hand over to the **rimworld-test** skill for the first in-game load.
