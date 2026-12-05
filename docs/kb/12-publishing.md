# 12 — Publishing (Steam Workshop)

Publishing is outward-facing and hard to undo. Only do it when the user explicitly asks, and confirm first.

## Checklist

- [ ] `About.xml`: final `name`, `author`, `packageId` (never change after release), `supportedVersions`, `modVersion` bumped, description in our own words with features, compatibility notes and credits.
- [ ] `About/Preview.png`: own artwork, ~2.468:1 aspect (e.g. 1280×518). Under 1 MB is safest for Steam.
- [ ] Release build: `dotnet build -c Release` (no pdb), and `mod/1.7/Assemblies` contains only our DLL(s).
- [ ] `tools/validate.ps1` clean.
- [ ] `tools/originality-check.ps1`: no unresolved HITs.
- [ ] Clean load with zero errors from our mod: minimal list, the user's full list, and with/without CE if compat is shipped.
- [ ] Save-compat check with the previous version's save (see 10).
- [ ] No dev junk in `mod/`: no `.psd` sources, notes, logs or build folders. Source code belongs in `src/` outside `mod/`.

## Uploading

1. Dev mode on → main menu → Mods → select our mod → **Upload** (only appears for local mods; the junctioned `rim_pmc_dev` folder works).
2. The game writes `About/PublishedFileId.txt` with the workshop id. Keep it, because future uploads update the same item.
3. Set visibility, tags and change notes on the Steam page itself.

## Updates

- Bump `modVersion`. Write change notes.
- Never remove or rename released defNames, classes or Scribe labels without a migration plan (`BackCompatibilityConverter` or keeping deprecated defs hidden).
