# 08 — Textures, Sounds, Language Files

## Textures

- Location: `Textures/` in a load folder. `texPath` is relative to it, with **no extension**: `PMC/Weapons/Carbine` resolves to `Textures/PMC/Weapons/Carbine.png`.
- Format: PNG (32-bit RGBA). Also supported: JPG and PSD; use PNG. Use dimensions that are powers of two or multiples of 4 (64, 128, 256). Vanilla items are mostly 64–128 px per cell, buildings ~64 px per cell × `drawSize`. Oversized textures waste VRAM.
- Always put textures under a **mod-unique subfolder** (`Textures/PMC/...`). Same-path files override across mods (that's how retexture mods work).
- Vanilla textures are packed in Unity assets. You can reference vanilla paths (e.g. `Things/Projectile/Bullet_Small`) but you **cannot ship extracted copies**.

### Graphic classes (`graphicData/graphicClass`)

| Class | Files needed |
|---|---|
| `Graphic_Single` | `X.png` |
| `Graphic_Multi` | `X_north.png`, `X_east.png`, `X_south.png` (optional `X_west.png`, else east mirrored). Used for rotatable buildings and worn apparel |
| `Graphic_Random` | folder `X/` with any number of PNGs (random pick) |
| `Graphic_StackCount` | folder `X/` with files sorted by name: low to high stack count |
| `Graphic_Appearances` | stuff-dependent appearances (e.g. `X_Planks`, `X_Bricks`) |

**Masks**: for `shaderType` `CutoutComplex`, add `X_m.png` (for `Graphic_Multi`: `X_northm.png` etc., no underscore before `m`; see [14](14-art-style.md)) whose red channel marks regions tinted by `color` or stuff color, and green by `colorTwo`.

### Worn apparel

`apparel/wornGraphicPath` = `PMC/Apparel/PlateCarrier/PlateCarrier`. The game looks for `<path>_<BodyType>_<rot>.png` with body types `Male`, `Female`, `Thin`, `Hulk`, `Fat` (plus `Child`/`Baby` under Biotech). Headgear (last layer `Overhead`/`EyeCover`) and packs rendered as backpacks use `<path>_<rot>.png` with no body type (`RimWorld/ApparelGraphicRecordGetter.cs`). The `Graphic_Multi` naming applies. Missing body types give pink/red error textures in game and an error in the log.

### UI icons

Load via `ContentFinder<Texture2D>.Get("PMC/UI/Icon")` in a `[StaticConstructorOnStartup]` class. Gizmo icons look best at 64×64 or 128×128 with transparent background.

## Sounds

- Location: `Sounds/` (OGG or WAV; OGG preferred). Referenced by a `SoundDef`:

```xml
<SoundDef>
  <defName>PMC_Shot_Carbine</defName>
  <context>MapOnly</context>
  <eventNames />
  <maxSimultaneous>3</maxSimultaneous>
  <subSounds>
    <li>
      <grains>
        <li Class="AudioGrain_Clip"><clipPath>PMC/Weapons/Carbine_Shot</clipPath></li>  <!-- Sounds/PMC/Weapons/Carbine_Shot.ogg -->
        <!-- or AudioGrain_Folder with <clipFolderPath> for random variants -->
      </grains>
      <volumeRange>40~45</volumeRange>
      <pitchRange>0.95~1.05</pitchRange>
      <distRange>0~60</distRange>
      <sustainLoop>False</sustainLoop>
    </li>
  </subSounds>
</SoundDef>
```

Study vanilla `Data/Core/Defs/SoundDefs/` for a similar sound type before writing one. Only ship audio you made or have a licence for (CC0 or CC-BY with credit).

## Language files

```
Languages/
  English/
    Keyed/PMC_Keys.xml                 strings used from C#: "PMC_Key".Translate()
    DefInjected/ThingDef/Weapons.xml   (only for translating defs into other languages)
    Strings/Names/PMC_Callsigns.txt    word lists for name generation (one per line)
```

Keyed file:

```xml
<?xml version="1.0" encoding="utf-8"?>
<LanguageData>
  <PMC_ContractSigned>{PAWN_nameDef} signed a contract worth {AMOUNT} silver.</PMC_ContractSigned>
</LanguageData>
```

- Save as **UTF-8** or special characters break.
- English label and description text lives directly in the Def XML. You don't need DefInjected for English.
- Prefix every key (`PMC_`). Keys are global across all mods.
- Dev mode → "Translation report" lists missing keys.
