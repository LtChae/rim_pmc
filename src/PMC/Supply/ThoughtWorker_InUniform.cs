using RimWorld;
using Verse;

namespace PMC
{
    /// <summary>
    /// A member wearing the full issued uniform (every apparel line of the entitlement) in the company's uniform color.
    /// Uniform pieces that can't be dyed only have to be worn; dyeable ones must match SupplyDrops.UniformColor.
    /// </summary>
    public class ThoughtWorker_InUniform : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            return p.apparel != null && Membership.IsMember(p) && InUniform(p);
        }

        public static bool InUniform(Pawn pawn)
        {
            bool anyUniform = false;
            foreach (SupplyEntry line in Entitlement.Lines)
            {
                if (!line.thing.IsApparel)
                    continue;
                anyUniform = true;
                Apparel worn = pawn.apparel.WornApparel.Find(a => a.def == line.thing);
                if (worn == null)
                    return false;
                CompColorable colorable = worn.TryGetComp<CompColorable>();
                if (colorable != null && (!colorable.Active || !colorable.Color.IndistinguishableFrom(SupplyDrops.UniformColor)))
                    return false;
            }
            return anyUniform;
        }
    }
}
