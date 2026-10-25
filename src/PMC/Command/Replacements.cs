using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>HQ personnel deliveries: replacement officers (offered, accept or lose standing) and raw recruits (automatic).</summary>
    public static class Replacements
    {
        public static CommandDef Tuning => PMC_DefOf.PMC_Command;

        /// <summary>The home map with the most unit members, where HQ lands its shuttles.</summary>
        public static Map DeliveryMap()
        {
            return Find.Maps.Where(m => m.IsPlayerHome)
                .OrderByDescending(m => m.mapPawns.FreeColonistsSpawned.Count(Membership.IsMember))
                .FirstOrDefault();
        }

        public static Quest OfferReplacementOfficer(bool sendLetter = true)
        {
            Quest quest = Generate(PMC_DefOf.PMC_ReplacementOfficer, PMC_DefOf.PMC_Officer, 1, PMC_DefOf.PMC_SecondLieutenant, -1);
            if (quest != null && sendLetter && !quest.hidden)
                QuestUtility.SendLetterQuestAvailable(quest);
            return quest;
        }

        /// <summary>The officer HQ sends to found a newly signed unit, with the unit colors and a supply beacon.</summary>
        public static Quest SendFoundingOfficer(Map map)
        {
            return Generate(PMC_DefOf.PMC_FoundingOfficer, PMC_DefOf.PMC_Officer, 1, PMC_DefOf.PMC_SecondLieutenant, -1, map);
        }

        public static Quest SendRecruits(int count)
        {
            if (count <= 0)
                return null;
            return Generate(PMC_DefOf.PMC_Recruits, PMC_DefOf.PMC_Recruit, count, PMC_DefOf.PMC_Private, Tuning.recruitMaxCombatSkill + PlanManager.RecruitMaxSkillOffset());
        }

        private static Quest Generate(QuestScriptDef script, PawnKindDef kind, int count, RoyalTitleDef rank, int maxCombatSkill, Map map = null)
        {
            Faction pmc = PMCFaction.Faction;
            map = map != null && map.IsPlayerHome ? map : DeliveryMap();
            if (pmc == null || map == null)
                return null;
            var slate = new Slate();
            slate.Set("pmcFaction", pmc);
            slate.Set("map", map);
            slate.Set("pawnKind", kind);
            slate.Set("count", count);
            slate.Set("rank", rank);
            slate.Set("maxCombatSkill", maxCombatSkill);
            slate.Set("points", StorytellerUtility.DefaultThreatPointsNow(map));
            if (!script.CanRun(slate, map))
            {
                PMCMod.Debug($"{script.defName} cannot run right now");
                return null;
            }
            Quest quest = QuestUtility.GenerateQuestAndMakeAvailable(script, slate);
            PMCMod.Debug($"generated {script.defName}: {count}x {kind.defName} as {rank.defName}");
            return quest;
        }
    }
}
