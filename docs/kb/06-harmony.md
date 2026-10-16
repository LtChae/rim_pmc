# 06 — Harmony Patching

Harmony (namespace `HarmonyLib`, package `brrainz.harmony`) rewrites game methods at runtime. Use it only when no comp, def, or subclass can do the job. Each patch is a compatibility risk with ~400 other mods.

## Setup

`new Harmony("YourName.ModName").PatchAll();` in the `Mod` constructor (see template). `PatchAll` applies every `[HarmonyPatch]` class in the assembly.

## Patch kinds

```csharp
[HarmonyPatch(typeof(Building_Door), nameof(Building_Door.PawnCanOpen))]
public static class Patch_BuildingDoor_PawnCanOpen
{
    // Postfix: runs after; can read/modify the result. Safest, prefer this.
    public static void Postfix(Building_Door __instance, Pawn p, ref bool __result)
    {
        if (__result && !PMC_Access.Allowed(__instance, p)) __result = false;
    }
}

[HarmonyPatch(typeof(Pawn), "Kill")]                // non-public or overloaded: use string + argument types
public static class Patch_Pawn_Kill
{
    // Prefix: runs before. Return false to SKIP the original (and other mods' prefixes); avoid that.
    public static void Prefix(Pawn __instance, DamageInfo? dinfo) { /* record a kill */ }
}
```

Special parameter names: `__instance`, `__result` (use `ref` to change it), `__state` (pass data from prefix to postfix), `___fieldName` (three underscores = private field access, `ref` to write), original parameter names as-is (`ref` to modify them).

Overloads: `[HarmonyPatch(typeof(X), "Method", new[] { typeof(int), typeof(Map) })]`. Property getters: `[HarmonyPatch(typeof(X), nameof(X.Prop), MethodType.Getter)]`.

**Transpilers** (IL rewriting) are powerful but fragile and hard to keep compatible. Avoid them unless a prefix or postfix truly can't work.

## 1.6 gotchas

- `Thing.Tick()` / `TickInterval(int)` are now `protected`, so patch with a string name: `[HarmonyPatch(typeof(Pawn), "Tick")]`.
- Patch the method that actually *declares* the logic. A virtual method overridden in a subclass needs the subclass's override patched.
- Inlined methods: tiny methods may be inlined by the JIT and then never hit the patch. Patch the caller instead.
- Methods that `yield return` (iterators) or use `async` compile into hidden classes. Postfix the method to wrap the returned `IEnumerable` instead.

## Hot paths: be careful

Patches on per-tick or per-frame methods (`Pawn.Tick`, `Thing.DrawAt`, `StatWorker.GetValue`, `PathFinder`, `GenClosest`, pawn rendering) run millions of times. Keep them allocation-free, return early, and cache lookups (e.g. per-def dictionaries built at startup). Large mod lists amplify the cost.

## Debugging

- Harmony writes errors to Player.log: `HarmonyLib.HarmonyException: Patching exception in method ...`. This usually means a wrong signature or a missing method (the game updated).
- `Harmony.DEBUG = true;` before `PatchAll` writes `harmony.log.txt` to the desktop. Never ship it enabled.
- In dev mode the Harmony mod adds patch info to error stack traces, showing which mods patched the failing method.
- Check other mods' patches on the same method when behaviour conflicts: `Harmony.GetPatchInfo(method)`.
