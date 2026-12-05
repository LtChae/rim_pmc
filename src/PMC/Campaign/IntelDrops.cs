using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// Intel dropped by fallen enemies. One runtime roll per pawn, when it is downed or killed (whichever comes
    /// first), from the Harmony hooks in Patch_IntelDrops. No drop table changes, and nothing happens unless the
    /// colony is signed and campaigns have begun, so a game without a PMC unit never sees Intel.
    /// </summary>
    public static class IntelDrops
    {
        /// <summary>Tests: true or false forces the chance roll, null rolls.</summary>
        public static bool? ForceChance;

        /// <summary>How much Intel this pawn carries: a guaranteed amount, or a chance of 1. Zero if none.</summary>
        public static int Roll(Pawn pawn)
        {
            CampaignManager manager = CampaignManager.Current;
            Faction faction = pawn.Faction;
            if (manager == null || faction == null || faction.IsPlayer || !pawn.HostileTo(Faction.OfPlayer))
                return 0;
            CampaignDef def = CampaignManager.Def;
            if (faction.leader == pawn)
                return def.leaderIntel;
            if (pawn.royalty != null && pawn.royalty.AllTitlesForReading.Count > 0)
                return def.carrierIntel;
            bool rival = PMCFaction.IsRival(faction);
            if (rival)
            {
                IntelCarrierExtension carrier = pawn.kindDef?.GetModExtension<IntelCarrierExtension>();
                if (carrier != null)
                    return carrier.count;
            }
            if (!rival && faction != manager.RecentTarget)
                return 0;
            float chance = def.dropChance * PlanManager.IntelDropFactor();
            return (ForceChance ?? Rand.Chance(chance)) ? 1 : 0;
        }

        /// <summary>Whether this pawn's fall should be considered at all (live play, signed, campaigns begun).</summary>
        public static bool Applies(Pawn pawn)
        {
            if (pawn == null || Current.ProgramState != ProgramState.Playing || MapGenerator.mapBeingGenerated != null)
                return false;
            if (!ServiceContract.Signed || CampaignManager.Current?.DropsActive != true)
                return false;
            if (!pawn.RaceProps.Humanlike || pawn.IsPrisoner || PawnGenerator.IsBeingGenerated(pawn))
                return false;
            return pawn.MapHeld != null;
        }

        /// <summary>Called as a pawn falls: rolls once per pawn and drops the Intel where it lies.</summary>
        public static void Notify_Fell(Pawn pawn)
        {
            if (!Applies(pawn))
                return;
            CampaignManager manager = CampaignManager.Current;
            if (manager.HasRolled(pawn))
                return;
            int count = Roll(pawn);
            // Only pawns that could carry Intel are remembered, so the set stays small.
            if (pawn.Faction == null || pawn.Faction.IsPlayer || !pawn.HostileTo(Faction.OfPlayer))
                return;
            manager.MarkRolled(pawn);
            if (count <= 0)
                return;
            Thing intel = ThingMaker.MakeThing(PMC_DefOf.PMC_Intel);
            intel.stackCount = count;
            if (GenPlace.TryPlaceThing(intel, pawn.PositionHeld, pawn.MapHeld, ThingPlaceMode.Near))
                PMCMod.Debug($"{pawn.LabelShort} ({pawn.Faction?.Name}) dropped {count} intel");
        }
    }
}
