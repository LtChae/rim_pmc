using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Self-test only: records the throwaway pawns vanilla generates for tale data (e.g. a book's random author in
    /// TaleData_Pawn.GenerateRandom). Vanilla never saves them, yet they can form relations with real pawns; on load
    /// vanilla drops such relations (Pawn_RelationsTracker removes relations whose other pawn didn't resolve). The
    /// relations check ignores them. Inactive unless PMC_SELFTEST=1.
    /// </summary>
    public static class SelfTestTalePawns
    {
        public static readonly bool Active = Environment.GetEnvironmentVariable("PMC_SELFTEST") == "1";
        public static readonly HashSet<Pawn> Generated = new HashSet<Pawn>();
        internal static int depth;
    }

    [HarmonyPatch(typeof(TaleData_Pawn), nameof(TaleData_Pawn.GenerateRandom))]
    public static class Patch_TaleData_Pawn_GenerateRandom
    {
        public static bool Prepare() => SelfTestTalePawns.Active;
        public static void Prefix() => SelfTestTalePawns.depth++;
        public static void Finalizer() => SelfTestTalePawns.depth--;
    }

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), typeof(PawnGenerationRequest))]
    public static class Patch_PawnGenerator_GeneratePawn_TalePawns
    {
        public static bool Prepare() => SelfTestTalePawns.Active;

        public static void Postfix(Pawn __result)
        {
            if (SelfTestTalePawns.depth > 0 && __result != null)
                SelfTestTalePawns.Generated.Add(__result);
        }
    }
}
