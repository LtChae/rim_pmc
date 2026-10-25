using RimWorld;

namespace PMC
{
    /// <summary>The Unit tab's button: shown only while the colony serves a company, with the draft's progress as its bar.</summary>
    public class MainButtonWorker_UnitTab : MainButtonWorker_ToggleTab
    {
        public override bool Visible => base.Visible && ServiceContract.Signed;

        public override float ButtonBarPercent => PlanManager.Current?.Draft?.ProgressPercent ?? 0f;
    }
}
