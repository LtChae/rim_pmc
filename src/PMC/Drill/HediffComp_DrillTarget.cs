using System.Collections.Generic;
using Verse;

namespace PMC
{
    public class HediffCompProperties_DrillTarget : HediffCompProperties
    {
        public HediffCompProperties_DrillTarget()
        {
            compClass = typeof(HediffComp_DrillTarget);
        }
    }

    /// <summary>Puts the Drill target slider on the member's gizmo bar (hediff gizmos need no Pawn patch).</summary>
    public class HediffComp_DrillTarget : HediffComp
    {
        private Gizmo_DrillTarget gizmo;

        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            Pawn pawn = Pawn;
            if (pawn == null || !pawn.IsColonistPlayerControlled || Find.Selector.SingleSelectedThing != pawn)
                yield break;
            Need_Drill need = DrillRules.NeedOf(pawn);
            if (need == null)
                yield break;
            if (gizmo == null || gizmo.Need != need)
                gizmo = new Gizmo_DrillTarget(need);
            yield return gizmo;
        }
    }
}
