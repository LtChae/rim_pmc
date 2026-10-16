using Verse;

namespace PMC
{
    public class SpecialThingFilterWorker_Issued : SpecialThingFilterWorker
    {
        public override bool Matches(Thing t) => CompIssued.IsIssued(t);

        public override bool CanEverMatch(ThingDef def) => def.HasComp(typeof(CompIssued));
    }
}
