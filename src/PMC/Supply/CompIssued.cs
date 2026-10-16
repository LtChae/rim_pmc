using Verse;

namespace PMC
{
    public class CompProperties_Issued : CompProperties
    {
        public CompProperties_Issued()
        {
            compClass = typeof(CompIssued);
        }
    }

    /// <summary>Marks an ordinary item as company property, issued to the unit by HQ.</summary>
    public class CompIssued : ThingComp
    {
        public bool issued;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref issued, "pmcIssued");
        }

        public override string TransformLabel(string label)
        {
            return issued ? "PMC_IssuedLabel".Translate(label).Resolve() : label;
        }

        public override string CompInspectStringExtra()
        {
            return issued ? "PMC_IssuedInspect".Translate().Resolve() : null;
        }

        /// <summary>Stacks only merge when both halves agree on being issued.</summary>
        public override bool AllowStackWith(Thing other)
        {
            return IsIssued(other) == issued;
        }

        public override void PostSplitOff(Thing piece)
        {
            base.PostSplitOff(piece);
            CompIssued pieceComp = piece.TryGetComp<CompIssued>();
            if (pieceComp != null)
                pieceComp.issued = issued;
        }

        public static bool IsIssued(Thing thing) => thing.TryGetComp<CompIssued>()?.issued ?? false;

        public static void MarkIssued(Thing thing)
        {
            CompIssued comp = thing.TryGetComp<CompIssued>();
            if (comp != null)
                comp.issued = true;
        }
    }
}
