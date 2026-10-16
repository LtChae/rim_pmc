# 11 — Originality: Learning From Mods Without Plagiarizing

The user explicitly requires that this mod not plagiarize the installed mods. This page defines the line.

## Allowed (learning patterns)

- Reading any installed mod to learn **how** something is done: folder layout, which def type or comp achieves an effect, xpath idioms, Harmony target methods, CE patch shapes.
- Using **public APIs and conventions**: vanilla abstract parents (`ParentName="BaseHumanMakeableGun"`), vanilla `texPath`s and SoundDefs, CE's patch operations, ammo sets and AI tags, framework mods' documented XML (if we depend on them).
- Re-implementing a **mechanic idea** in our own way with our own code. Game mechanics aren't copyrightable, but crediting inspiration in the description is good form.
- Short generic snippets that are effectively the only way to write something, like the `[DefOf]` boilerplate, a `Scribe_Values.Look` line, or a standard About.xml shape.

## Not allowed

- Copying **textures, sounds, models, preview images or icons** from any mod or from the game files.
- Copying **descriptions, labels, flavour text, backstories, letters or names** (rewording a sentence word by word also counts).
- Copying **C# code** beyond trivial boilerplate: classes, methods, algorithms copied and renamed. Write it from your understanding, not from the other file side by side.
- Copying a mod's **stat tables or def sets** (e.g. their 12 guns with all stats) and renaming them. Derive our numbers from vanilla balance and our own design.
- Copying the **structure plus content** of a distinctive feature in a way that is recognizably someone else's work.
- Shipping decompiled game code, extracted vanilla assets, or DLC content.

Licences: some mods have permissive licences (MIT, CC-BY). **Even then, don't copy without explicit user approval**, and credit the source according to the licence. Default: write it ourselves.

## Working practice

1. When studying a reference mod, **summarize the pattern in your own words** (or in the KB), close the file, then write our version.
2. Name everything with our prefix. Never reuse another mod's defNames, texture paths or translation keys.
3. Run the checker before release and after any session that involved reading other mods:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\originality-check.ps1
```

It compares our mod against every installed local and workshop mod:
- **Text**: descriptions, labels and other text nodes ≥ 40 characters, normalized; plus C# lines ≥ 50 characters (excluding `using` lines and simple boilerplate).
- **Files**: byte-identical textures and sounds (size + SHA256).

It also reports matches against vanilla text as INFO (e.g. a vanilla description left in a def by accident).

4. Any **HIT** must be rewritten or justified. Examples of justified hits: a shared CE ammo defName reference, or a generic phrase.

## Assets

Make textures ourselves, use AI-assisted art only if the user is fine with that and owns the output, or use CC0 sources. Record each asset's origin in `mod/About/Credits.md` (or the description) when it's not ours.
