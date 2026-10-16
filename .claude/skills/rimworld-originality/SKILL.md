---
name: rimworld-originality
description: Check that the RimWorld mod contains no plagiarized material from installed mods or vanilla. Scans text, C# lines and byte-identical textures/sounds against ~390 local and workshop mods, then rewrites or justifies each hit. Use after studying other mods, before any commit that adds text or assets, and always before a release.
---

# Originality check

Policy: `docs/kb/11-originality.md`. The user explicitly requires that the mod not plagiarize the installed mods.

## Run

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\originality-check.ps1              # full: vanilla + local + workshop (~13 min, 395 sources; run in background)
powershell -NoProfile -ExecutionPolicy Bypass -File tools\originality-check.ps1 -LocalOnly   # quicker: vanilla + RimWorld\Mods (~1 min)
powershell -NoProfile -ExecutionPolicy Bypass -File tools\originality-check.ps1 -SkipFiles   # text/code only
```

Exit code 1 if there are HITs. Output lines:
- `[HIT] <our file>: text matches <Mod>: '...8 shared words...' (<their file>)`: copied or near-copied prose.
- `[HIT] ... code line matches ...`: an identical non-trivial C# line.
- `[HIT] ... identical file in ...`: byte-identical texture or sound.
- `[INFO] ... text matches Vanilla ...`: vanilla text reused (e.g. a leftover description). Rewrite unless it is intentionally the same term.

## Resolve each HIT

1. **Text**: rewrite from scratch in our own voice. Don't shuffle words, because 8-word runs will still match and it's still copying.
2. **Code**: if the line is a generic idiom that any implementation would contain (e.g. a standard `Scribe_Values.Look(ref x, "x", 0);` or a Harmony boilerplate signature), whitelist it. Otherwise re-implement the logic in our own structure.
3. **Assets**: remove the file and make or commission our own (or use CC0 with credit). Never keep a byte-identical asset.
4. **Justified matches** (shared API names such as CE ammo set references, or generic short phrases) go in `tools/originality-allow.txt`, one phrase per line with a `#` comment explaining why. Keep the list short; every entry must be defensible.

Re-run until there are 0 unresolved HITs, and report the result (counts and what was changed) to the user.

## Limits

The checker can't see other mods' compiled DLLs (only shipped `.cs` sources), paraphrased text, redrawn art, or copied *design*. The working practice in KB 11 still applies: study a pattern, close the file, and write our own version.
