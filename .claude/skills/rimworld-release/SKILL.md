---
name: rimworld-release
description: Prepare a RimWorld mod release or Steam Workshop update for this repo. Runs the release checklist (About.xml, preview image, Release build, validate, originality check, clean load with and without CE, save compatibility) and guides the in-game upload. Use when the user wants to publish, update the workshop item, or package a version.
---

# Release the mod

Checklist and details: `docs/kb/12-publishing.md`. Publishing is public and hard to undo, so **confirm with the user before uploading**, and let the user click Upload in game.

## Steps

1. **Version**: bump `<modVersion>` in `mod/About/About.xml`. Draft change notes from the git log since the last release tag (if git is used).
2. **Metadata review**: show the user name, packageId (must never change after first release), supportedVersions, description and dependencies. Confirm `About/Preview.png` exists and is our own art.
3. **Release build** (if C#): `dotnet build src\<Namespace>\<Namespace>.csproj -c Release`. Then delete any stale `*.pdb` from `mod/1.7/Assemblies/`. Only our DLL(s) may remain.
4. **Static checks**: `tools\validate.ps1` → 0 errors. `tools\originality-check.ps1` (full) → 0 unresolved HITs (rimworld-originality skill).
5. **Clean-load matrix** (rimworld-test skill), each with `check-log.ps1 -Mine` at 0 errors:
   - minimal list (Harmony + Core + DLCs + our mod)
   - minimal + Combat Extended (if we ship CE compat)
   - the user's full list (ask; it takes long)
   - load an existing save made with the previous version
6. **Clean the folder**: no notes, logs, `.psd`/source art or build output inside `mod/` (validate lists dev files as INFO).
7. **Upload**: the user enables dev mode → Mods → selects our mod → Upload. The game creates `mod/About/PublishedFileId.txt`. Keep it (commit it) so updates go to the same workshop item.
8. **After upload**: if git is used, tag the release (`git tag v<modVersion>`), but ask before pushing.
