using System.Collections.Generic;
using Verse;

namespace PMC
{
    /// <summary>Shows the member's Drill level and lets the player drag the target they drill toward.</summary>
    public class Gizmo_DrillTarget : Gizmo_Slider
    {
        private static bool draggingBar;

        public Gizmo_DrillTarget(Need_Drill need)
        {
            Need = need;
        }

        public Need_Drill Need { get; }

        protected override float Target
        {
            get => Need.Target;
            set => Need.Target = value;
        }

        protected override float ValuePercent => Need.CurLevelPercentage;

        protected override string Title => "PMC_DrillGizmoTitle".Translate();

        protected override bool IsDraggable => true;

        protected override bool DraggingBar
        {
            get => draggingBar;
            set => draggingBar = value;
        }

        protected override IEnumerable<float> GetBarThresholds()
        {
            yield return Need_Drill.LowBand;
            yield return Need_Drill.HighBand;
        }

        protected override string GetTooltip()
        {
            return "PMC_DrillGizmoTip".Translate(Need.CurLevel.ToStringPercent("0").Named("LEVEL"),
                Need.Target.ToStringPercent("0").Named("TARGET"));
        }
    }
}
