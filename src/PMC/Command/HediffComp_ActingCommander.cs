using Verse;

namespace PMC
{
    public class HediffCompProperties_ActingCommander : HediffCompProperties
    {
        public HediffCompProperties_ActingCommander()
        {
            compClass = typeof(HediffComp_ActingCommander);
        }
    }

    /// <summary>Marks the acting commander. The hediff removes itself once the pawn no longer holds the role.</summary>
    public class HediffComp_ActingCommander : HediffComp
    {
        public override bool CompShouldRemove => !CommandState.IsActingCommander(Pawn);
    }
}
