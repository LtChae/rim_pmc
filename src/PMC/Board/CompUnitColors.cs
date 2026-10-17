using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace PMC
{
    public class CompProperties_UnitColors : CompProperties
    {
        public CompProperties_UnitColors()
        {
            compClass = typeof(CompUnitColors);
        }
    }

    [StaticConstructorOnStartup]
    public static class UnitColorsTextures
    {
        public static readonly Texture2D RequestBoard = ContentFinder<Texture2D>.Get("UI/Icons/Rituals/BestowCeremony");
    }

    /// <summary>The unit colors: where the unit asks HQ for a promotion board.</summary>
    public class CompUnitColors : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra())
                yield return gizmo;
            if (parent.Faction == null || !parent.Faction.IsPlayer)
                yield break;
            var request = new Command_Action
            {
                defaultLabel = "PMC_CommandRequestBoard".Translate(),
                defaultDesc = "PMC_CommandRequestBoardDesc".Translate(PMC_DefOf.PMC_Command.boardCooldownDays.ToString("0").Named("DAYS")),
                icon = UnitColorsTextures.RequestBoard,
                action = () => Board.Request(parent.Map)
            };
            AcceptanceReport can = Board.CanRequest();
            if (!can.Accepted)
                request.Disable(can.Reason);
            yield return request;
        }
    }
}
