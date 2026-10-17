using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>Only unit members may board a deployment shuttle: HQ borrows soldiers and officers, not followers.</summary>
    [HarmonyPatch(typeof(CompShuttle), nameof(CompShuttle.IsAllowed))]
    public static class Patch_CompShuttle_IsAllowed
    {
        public static void Postfix(CompShuttle __instance, Thing t, ref bool __result)
        {
            if (__result && t is Pawn pawn && !Membership.IsMember(pawn) && QuestNode_Root_PMCDeployment.IsDeploymentShuttle(__instance.parent))
                __result = false;
        }
    }
}
