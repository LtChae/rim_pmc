# 14 — Art Style and Texture Production

How to make textures that look at home next to vanilla RimWorld, and how to name and size them so the game finds them. File-format basics and graphic classes are in [08](08-assets-and-language.md). Read [11](11-originality.md) before using any reference image.

## Tools

| Tool | Use for |
|---|---|
| **Krita** (free, krita.org) | Main painting tool. Stabilized brushes give clean outlines; alpha lock and clipping layers keep shading inside the silhouette |
| Paint.NET (free, Windows) | Quick edits, resizing, batch exports |
| GIMP (free) | Colour masks (`_m`): channel editing, select-by-colour |
| Inkscape (free) | Optional: drawing flat shapes as vectors, then exporting to PNG |

Keep the source files (`.kra`, `.xcf`, `.svg`) out of `mod/`, because everything in `mod/` ships. Put them in `art/` at the repo root, next to `mod/`.

## The look

RimWorld art is clean and lightly painted, not pixel art and not photographic. It reads from a zoomed-out, top-down camera.

1. **Silhouette first.** Each object must be recognisable as a flat dark shape at 50 % zoom. Exaggerate the parts that identify it, like a rifle's magazine or a helmet's visor.
2. **Outline.** Use one continuous dark outline around the silhouette, about 2–3 px at final size (4–6 px when painting at 2×). Pick a very dark shade of the object's own colour instead of pure black. Interior lines should be thinner and lighter than the outline, or left out.
3. **Flat colour plus one or two shades.** Use a base tone, one shadow tone and an optional small highlight. Don't use gradients, noise, photo textures or soft airbrush glows.
4. **Light from the top-left.** Keep it consistent across every texture in the mod.
5. **Muted, slightly desaturated palette.** Save strong colours for small accents like lights, markings and unit colours. Colourable areas should be painted in light greys and coloured with a mask (see below), not baked in.
6. **Camera angle.** Items, weapons and floors are drawn straight top-down. Buildings and pawn apparel use RimWorld's ¾ view: the top and the south face are both visible, and the south face is a little darker.
7. **Shadows.** Don't paint a drop shadow. The game draws its own shadow from `graphicData/shadowData` for buildings, and items don't get one.
8. **Transparent padding.** Keep a few pixels of empty space around the object so the outline isn't clipped when the texture is scaled down.

## Sizes

Resolution is about how many pixels cover one map cell (the `drawSize` in cells). A sample of ~4,000 textures from the installed workshop mods (2026-10-19) gives these common sizes:

| Kind | Most common | Also seen |
|---|---|---|
| Weapon (`Graphic_Single`, drawSize ~1) | 128×128 | 256×256 |
| Item (drawSize 1) | 128×128 | 256×256, 64×64 |
| Worn apparel (`_north/_south/_east`) | 256×256 | 512×512 |
| Building | 256×256 | 128×128, 512×512 |
| UI icon / gizmo | 128×128 | 64×64 |

Rules of thumb:

- Aim for **~128 px per cell** of `drawSize`. A building with `drawSize` (3,2) gets a 384×256 canvas.
- Paint at **2× the final size**, then downscale (bicubic) when exporting. Lines come out crisper and wobbles are hidden.
- Use multiples of 4 for every dimension, and powers of two where possible ([08](08-assets-and-language.md)).
- Match the source aspect ratio to `drawSize`. Otherwise the texture is stretched to fit it.

## File naming (checked against the decompile)

The path is `Textures/PMC/<Kind>/<Name>`, and `texPath` leaves out the extension.

| Graphic class | Files | Notes |
|---|---|---|
| `Graphic_Single` | `X.png`, mask `X_m.png` | `Verse/Graphic_Single.cs` (`MaskSuffix = "_m"`) |
| `Graphic_Multi` | `X_north.png`, `X_east.png`, `X_south.png`, optional `X_west.png` | If west is missing, east is mirrored. If north is missing, south is used rotated 180°. The masks are **`X_northm.png`, `X_eastm.png`, `X_southm.png`, with no underscore before the `m`** (`Verse/Graphic_Multi.cs`) |
| `Graphic_Random` | Folder `X/` with any PNGs | Files ending `_m` are skipped as variants. One mask for all of them sits **beside** the folder as `X_m.png` (`Verse/Graphic_Collection.cs`) |
| `Graphic_StackCount` | Folder `X/` with files sorted by name, e.g. `X_a`, `X_b`, `X_c` | The first file is for a stack of 1, the last for a full stack, and the middle ones are spread over the range (`Verse/Graphic_StackCount.cs`). Three files is typical |
| `Graphic_MealVariants` | Like StackCount, in three equal groups: plain, meat, vegetarian | Only used for the food-kind split when Ideology is active (`Verse/Graphic_MealVariants.cs`) |
| Worn apparel | `X_<BodyType>_<rot>.png` for `Male`, `Female`, `Thin`, `Hulk`, `Fat` | Headgear has no body type: `X_<rot>.png`. See [08](08-assets-and-language.md) |

Collections group files by the part of the name before the first `_`. A name like `Scrip_a.png` is fine, but avoid underscores in the base name itself.

## Colour masks

Use masks with `shaderType` `CutoutComplex` (or another mask-supporting shader) when stuff colour or `colorTwo` should tint part of the texture.

- Paint the main texture in **light neutral greys** wherever tinting should happen. The tint multiplies, so dark greys come out dark.
- The mask has the same size as the texture. **Red** marks where `color` (stuff or `color`) applies, **green** marks where `colorTwo` applies, and **black** leaves the texture untinted.
- Make it in GIMP or Krita from a duplicate of the silhouette layer, filled flat, with no anti-aliasing on the inside edges.
- Name it according to the class (`X_m`, or `X_northm` for Multi). A wrongly named mask just fails silently and you get an untinted texture, so check in game.

## Workflow

1. Look up the def's `graphicClass` and `drawSize` to work out the canvas size and the files needed.
2. Paint it in Krita at 2×. Keep layers for silhouette, outline, base, shade and highlight, plus the mask source.
3. Export PNG (RGBA, 8-bit per channel) at 1× into `mod/<load folder>/Textures/PMC/...`.
4. Change the def's `texPath` from the vanilla placeholder to `PMC/...`.
5. Test with the `rimworld-test` skill. Check it at several zoom levels, on dark and light floors, and with stuff colours, then make sure `tools/check-log.ps1` is clean. A missing texture shows as a pink and black checker and logs an error.
6. Run `tools/originality-check.ps1`. It catches byte-identical textures.

For additive glow overlays, a second "hot core" layer drawn untinted over the tinted one makes the brightest parts burn white while the halo keeps its color. Derive it from the same art instead of painting it: `scale-texture.ps1 <glow.png> <X_GlowCore.png> -Scale 0.5 -AlphaPower 3` (higher powers keep less white). Regenerate it whenever the glow art changes.

For stacked items such as packaged meals, paint one copy **without** an outline and let `tools/make-stack-variants.ps1 <art.png> <Textures/.../Name>` build `Name_a`, `_b` and `_c` (1, 2 and 3 copies). The first copy is the top of the stack and the ones under it peek out below, like vanilla meal stacks. Each gets its own outline, so the outlines separate the copies. `-Angles 0,-5,4 -OffsetX 0.06` makes a messier pile instead. By default the copies are the same size in every variant. `-Counts`, `-Angles`, `-OffsetX`/`-OffsetY`, `-Outline`, `-OutlineColor` and `-FitEach` tune the result. Three files suit `Graphic_StackCount` (1 / 2 to limit−1 / full stack). For a tidy stack of boxes, use `-WholeOutline` instead, as vanilla's survival meal packs do: one flat outline round the whole stack, and between the copies a thinner separator in one flat, lighter shade (`-SeamWidth`, `-SeamShade`), with `-OffsetY` set to the box's side-face height (about 0.4 for ¾-view crates) so every box shows its full side. If the art already has its outline painted in, `-StripOutline 24` removes it (and its antialiased rim) first. Keep borders one flat colour: never sample per-pixel colours for an outline or separator. `Graphic_MealVariants` divides its files into three groups by Ideology food kind, so it needs 3 files per kind.

## Reference, not source

Look at vanilla items in game (dev mode → spawn) or in screenshots to check scale, line weight and palette. Never trace, paint over or recolour vanilla textures or another mod's textures, and never ship extracted copies ([11](11-originality.md), CLAUDE.md hard rules 1–2).

## PMC textures still to make

These defs still use vanilla textures as placeholders (as of 2026-10-19):

| Def | Current placeholder | Class / drawSize | Suggested canvas |
|---|---|---|---|
| ~~`PMC_Flagpole`~~ (unit colors) | Done 2026-10-19: `PMC/Buildings/UnitColors` (+ `_Glow` tinted the company color, + `_GlowCore` = glow with `-AlphaPower 3`, untinted; both drawn by `CompUnitColors` with `MoteGlow`) | `Graphic_Single`, (1,2), drawOffset (0,0,0.5) | 128×256 |
| ~~`PMC_FiringRange`~~ | Done 2026-10-19: folder `PMC/Buildings/FiringRange/` with rotation sets `TargetA_*`, `TargetB_*` (front differs by bullet holes). Source `art/training_target*` is named by facing: front→`_north`, back (`_north` source)→`_south`, east `-FlipX`→`_east`. Add a set by adding `TargetC_*` | `Graphic_Random` of `Graphic_Multi` sets, (1,1.3) | 128×168 |
| ~~`PMC_SparringDummy`~~ | Done 2026-10-19: `PMC/Buildings/SparringDummy` `_north` (front), `_south` (back), `_east` (faces west; West mirrors it). Greyscale, stuff-tinted. Source in `art/training_dummy_*` is named by facing, so south→`_north`, north→`_south`, east flipped→`_east` | `Graphic_Multi`, (1.2,1.6), drawOffset (0,0,0.15) | 152×204 |
| ~~`PMC_ObstacleCourse`~~ | Shelved for the first release (not buildable); art only if it returns | `Graphic_Single`, (3,1.2) | 384×152 |
| ~~`PMC_OperationsTable`~~ (standard 3×1 bench, officer in front of the middle) | Done 2026-10-19: `PMC/Buildings/OperationsTable_south` = `art/planning_table_north.png` (it is the far-side view), `_north` = that mirrored, `_east`; masks `_southm`, `_northm`, `_eastm` likewise (`CutoutComplex`; red = stuff color, full on the body, 44% on props). West mirrors East. Source `art/planning_table_*` is 224×96 (64 px per cell) | `Graphic_Multi`, (3.5,1.5) | spec 448×192 / 192×448; current art half that |
| ~~`PMC_Ration`~~ | Done 2026-10-20: `PMC/Items/Ration/Ration_a` to `_c` (1, 2, 3 trays), built from `art/ration_borderless.png` with `make-stack-variants.ps1`; knife and fork emblem by Lorc (game-icons.net, CC BY 3.0; credited in `About/Credits.md`) | `Graphic_StackCount` (no food-kind variants) | 128×128 each, final colors |
| ~~`PMC_ProteinBase`, `PMC_VegetableBase`~~ | Done 2026-10-20: `PMC/Items/ProteinBase/ProteinBase_a` to `_c`, `PMC/Items/VegetableBase/...` likewise (1, 2, 3 crates), from the already-outlined 64×64 `art/protein_base.png` and `art/vegetable_base.png` with `make-stack-variants.ps1 -StripOutline 24 -WholeOutline -OffsetY 0.42 -Outline 5` (outer outline twice the default; separators stay 1.5 px) (the painted outline removed; one flat outline round the stack and flat lighter separators between crates, like the survival meal; each crate shows its full side face) | `Graphic_StackCount` | 128×128 each, final colors |
| ~~`PMC_Scrip`~~ (stack limit 2,000) | Done 2026-10-19: `PMC/Items/Scrip/Scrip_a` to `_d` (note, bundle, two bundles, lockbox) | `Graphic_StackCount`: folder `PMC/Items/Scrip/`, files sorted by name. 4 files show 1 / 2–999 / 1,000–1,999 / 2,000; 5 files show 1 / 2–499 / 500–1,499 / 1,500–1,999 / 2,000. The last is the icon | 128×128 each, final colors (not stuff-tinted) |
| Rituals: ~~enlistment, commissioning, promotion board~~, promotion parade | Done 2026-10-20 except the parade (still `UI/Icons/Rituals/BestowCeremony`): `PMC/UI/Rituals/Enlistment`, `Commissioning`, `PromotionBoard` (game-icons.net, CC BY 3.0; credited in `About/Credits.md`) | `iconPath` | 128×128 icon |
| ~~NCO orders: Charge, Hold the line~~ | Done 2026-10-23: `PMC/UI/Abilities/Charge` ("Upgrade" by Delapouite) and `PMC/UI/Abilities/HoldTheLine` ("Defensive wall" by HeavenlyDog), game-icons.net, CC BY 3.0; credited in `About/Credits.md` | `iconPath` on the AbilityDefs | 128×128 icon |
| Request-board gizmo (`src/PMC/Board/CompUnitColors.cs`) | `UI/Icons/Rituals/BestowCeremony` | `ContentFinder` | 128×128 icon |
| ~~Company faction icon (`PMC_Company`)~~ | Done 2026-10-20: `PMC/UI/FactionIcon`, "Divided square" by Skoll (game-icons.net, CC BY 3.0; credited in `About/Credits.md`) | `factionIconPath` | 128×128, the stroke variant (`art/divided-square-stroke.png`, 2026-10-22): white fill with a black outline. The UI multiplies it by each company's color (`FactionUIUtility`), so the fill takes the color and the outline stays black |
| Mod preview (`About/Preview.png`) | none | Workshop and mod list | 640×360 (16:9); required before publishing |
| Optional: company settlement | `World/WorldObjects/DefaultSettlement` | `settlementTexturePath` | 64×64, white (tinted like the icon) |
| Optional: contract sites (outpost, ambush) and redeployment marker | vanilla `World/WorldObjects/Expanding/...`, `JourneyDestination` | `expandingIconTexture`, `texture` | 64×64 world icons |

Not planned: `PMC_SupplyBeacon` is a legacy def (see `PMC_Supply.xml`), and the operations table and redeployment gizmos use fitting vanilla command icons. Permits keep vanilla's default permit icons.

Canvas sizes are rounded up to multiples of 4. When you replace one, update this table.
