# 05 — C# API Essentials (RimWorld 1.6)

Signatures below were checked against the 1.6.4871 decompile. When in doubt, open the file in `.reference/decompiled/Assembly-CSharp/`.

## Namespaces

`Verse` (engine: Thing, Pawn, Map, Def, Log, Scribe), `RimWorld` (game rules: most comps, factions, research), `Verse.AI` (jobs, toils, think trees), `Verse.AI.Group` (Lords, i.e. group AI), `RimWorld.Planet` (world map, caravans, `PlanetTile`), `RimWorld.QuestGen`, `LudeonTK` (debug actions, dev tools), `UnityEngine` (Rect, Color, Vector3, Texture2D).

## Choosing an extension point

| Need | Use |
|---|---|
| Extra data on a def | `DefModExtension` + `def.GetModExtension<T>()` |
| Per-instance state/behaviour on a Thing | `ThingComp` + `CompProperties` |
| Per-instance state on a hediff | `HediffComp` + `HediffCompProperties` |
| Global per-save state / ticking | `GameComponent` |
| Per-map state / ticking | `MapComponent` |
| Per-world state | `WorldComponent` |
| New building/item behaviour too big for a comp | subclass (`Building`, `ThingWithComps`) set via `<thingClass>` |
| Change vanilla logic | Harmony (06) |
| New pawn work | `WorkGiverDef` + `WorkGiver_Scanner` + `JobDef` + `JobDriver` |
| New incident | `IncidentDef` + `IncidentWorker` |

Game/Map/World components are discovered **automatically by reflection** (any non-abstract subclass). They need a constructor with the right signature: `GameComponent(Game game)`, `MapComponent(Map map)`, `WorldComponent(World world)`.

## ThingComp pattern

```csharp
public class CompProperties_Overwatch : CompProperties
{
    public float radius = 8f;                       // XML: <radius>10</radius>
    public CompProperties_Overwatch() => compClass = typeof(CompOverwatch);
}

public class CompOverwatch : ThingComp
{
    private int ticksActive;                         // instance state must be saved
    public CompProperties_Overwatch Props => (CompProperties_Overwatch)props;

    public override void CompTickInterval(int delta) // 1.6: runs at a variable rate, delta = ticks elapsed
    {
        ticksActive += delta;
    }

    public override void PostExposeData()
    {
        Scribe_Values.Look(ref ticksActive, "ticksActive", 0);
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (var g in base.CompGetGizmosExtra()) yield return g;
        yield return new Command_Action
        {
            defaultLabel = "PMC_Overwatch_Toggle".Translate(),
            icon = TexCommand.Attack,                // or your own cached Texture2D (see below)
            action = () => ticksActive = 0
        };
    }
}
```

XML: `<comps><li Class="PMC.CompProperties_Overwatch"><radius>10</radius></li></comps>`.

Ticking requires the def's `<tickerType>`: `Normal` (calls `CompTick` every tick and `CompTickInterval` at a variable rate), `Rare` (`CompTickRare`, every 250 ticks), `Long` (`CompTickLong`, every 2000). Items default to `Never`. 60 ticks = 1 second at 1× speed; a day is 60,000 ticks.

Other useful ThingComp virtuals: `PostSpawnSetup(bool respawningAfterLoad)`, `PostDeSpawn(Map, DestroyMode)`, `PostDestroy`, `PostPreApplyDamage(ref DamageInfo, out bool absorbed)`, `PostPostApplyDamage`, `CompInspectStringExtra`, `CompGetWornGizmosExtra` (apparel), `CompFloatMenuOptions(Pawn)`, `Notify_Equipped/Unequipped(Pawn)`, `Notify_UsedWeapon`, `Notify_KilledPawn`, `SpecialDisplayStats`, `GetStatFactor(StatDef)`. The full list is in `Verse/ThingComp.cs`.

## 1.6 API changes that bite

- `Thing.Tick()` and `TickInterval(int delta)` are **`protected`** overrides now (previously `public Tick()`). Override them, or prefer comps.
- New interval ticking: `CompTickInterval(int delta)`, `HediffComp.CompPostTickInterval(ref float severityAdjustment, int delta)`, `Hediff.TickInterval(int delta)`. Off-screen things tick less often, so always use `delta` instead of assuming 1.
- World tiles are `PlanetTile` (struct with layers: surface, orbit) instead of `int`.
- Check `ModUpdating.txt` and the decompile for anything else. Don't trust 1.5 tutorials blindly.

## DefOf (typed static refs to defs)

```csharp
[DefOf]
public static class PMC_DefOf
{
    public static ThingDef PMC_Gun_ServiceRifle;     // field name == defName
    [MayRequireBiotech] public static GeneDef SomeBiotechGene;   // null if DLC absent
    static PMC_DefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(PMC_DefOf));
}
```

Fields are filled after defs load. Accessing them earlier logs a warning. For ad-hoc lookups use `DefDatabase<ThingDef>.GetNamed("X")` (errors if missing) or `GetNamedSilentFail("X")` (returns null).

## Saving (Scribe)

Everything in `ExposeData()` / `PostExposeData()` runs for **both** save and load.

```csharp
Scribe_Values.Look(ref count, "count", 0);                     // primitives, enums, strings, IntVec3
Scribe_Defs.Look(ref contractDef, "contractDef");              // Def references
Scribe_References.Look(ref targetPawn, "targetPawn");          // Thing/Pawn that is saved elsewhere
Scribe_Deep.Look(ref record, "record");                        // owned IExposable object
Scribe_Collections.Look(ref list, "list", LookMode.Reference); // LookMode.Value/Def/Reference/Deep
if (Scribe.mode == LoadSaveMode.PostLoadInit && list == null) list = new List<Pawn>();
```

Rules: label strings must be unique within the object; never rename a label after release (that breaks saves); null-check collections after loading. **Removing** a comp, def or class from a released mod breaks existing saves, so deprecate instead.

## Mod settings

The `Mod` subclass holds a `ModSettings` subclass (`GetSettings<T>()`), overrides `SettingsCategory()` and `DoSettingsWindowContents(Rect)`, and uses `Listing_Standard` (`CheckboxLabeled`, `Label`, `Slider`, `TextFieldNumericLabeled`, `GapLine`). Settings save to `Config/Mod_<id>_<ModClass>.xml`. See the template `ModEntry.cs`.

## Startup code & textures

```csharp
[StaticConstructorOnStartup]
public static class PMC_Textures
{
    public static readonly Texture2D ContractIcon = ContentFinder<Texture2D>.Get("PMC/UI/ContractIcon");
}
```

Textures and materials **must** be loaded on the main thread after content loads. `[StaticConstructorOnStartup]` classes run then. Loading textures in a `Mod` constructor or a field initializer of a non-startup class gives errors. Path is relative to `Textures/`, without extension.

## Translation

```csharp
"PMC_ContractSigned".Translate(pawn.Named("PAWN"), amount.Named("AMOUNT"))
```

The key goes in `Languages/English/Keyed/*.xml`: `<PMC_ContractSigned>{PAWN_nameDef} signed for {AMOUNT} silver.</PMC_ContractSigned>`. `Translate()` returns `TaggedString`; use `.Resolve()` or implicit string conversion. Use `.CapitalizeFirst()` for labels.

## Main tabs (verified 1.6)

- A `MainButtonDef` with `workerClass` (subclass `MainButtonWorker_ToggleTab`) and `tabWindowClass` (subclass `MainTabWindow`). Example: `src/PMC/UI/`.
- `MainButtonWorker.Visible` is virtual, and `MainButtonsRoot` skips invisible buttons, so override it to hide a tab until it applies. `ButtonBarPercent` draws a fill bar on the button (Research shows project progress). Both are read every frame, so keep them cheap.
- Sub-tabs are `TabRecord(label, clickedAction, Func<bool> selected)`. `TabDrawer.DrawTabs(rect, tabs)` draws them *above* `rect`, so first move `rect.yMin` down by `TabDrawer.TabHeight` (32).
- Drag to reorder: on `EventType.Repaint` only, call `ReorderableWidget.NewGroup((from, to) => ..., ReorderableDirection.Vertical, listRect)`, then `ReorderableWidget.Reorderable(group, rowRect)` for each row. `to` is the insertion index *before* removing `from`, so for `to > from` the final index is `to - 1`. It stores screen rects, so it works inside scroll views. Bills use `TexButton.ReorderUp/ReorderDown` arrows instead.
- Open a tab from code: `Find.MainTabsRoot.SetCurrentTab(def)`. From an alert, override `Alert.OnClick`.
- UI can only be drawn inside OnGUI. To exercise a window from a test, hook `GameComponent.GameComponentOnGUI` and draw on `EventType.Repaint`.

## Logging

`Log.Message`, `Log.Warning`, `Log.Error`, `Log.ErrorOnce(text, key)`, `Log.WarningOnce(text, key)`. Prefix messages with `[PMC]`. Red errors pop open the debug log in dev mode, so don't log errors for expected situations.

## Common lookups

- Current map: `Find.CurrentMap`; all maps: `Find.Maps`; tick: `Find.TickManager.TicksGame`
- Player faction: `Faction.OfPlayer`; colonists: `map.mapPawns.FreeColonists`
- Spawn: `GenSpawn.Spawn(ThingMaker.MakeThing(def, stuff), cell, map)`
- Pawn gen: `PawnGenerator.GeneratePawn(new PawnGenerationRequest(kindDef, faction))`
- Letters: `Find.LetterStack.ReceiveLetter(label, text, LetterDefOf.PositiveEvent, lookTargets)`
- Messages: `Messages.Message(text, target, MessageTypeDefOf.NeutralEvent)`
- Random: `Rand.Value`, `Rand.Range(a,b)`, `Rand.Chance(p)`, `list.RandomElement()`. Use `Rand`, not `System.Random`, for determinism.
- Hash-interval check: `thing.IsHashIntervalTick(250)` spreads work across ticks
