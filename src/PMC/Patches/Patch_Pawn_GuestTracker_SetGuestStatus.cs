using HarmonyLib;
using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>A member who is enslaved gets a dishonorable discharge.</summary>
    [HarmonyPatch(typeof(Pawn_GuestTracker), nameof(Pawn_GuestTracker.SetGuestStatus))]
    public static class Patch_Pawn_GuestTracker_SetGuestStatus
    {
        public static void Postfix(Pawn ___pawn, GuestStatus guestStatus)
        {
            if (guestStatus == GuestStatus.Slave)
                StatusRules.Enforce(___pawn);
        }
    }
}
