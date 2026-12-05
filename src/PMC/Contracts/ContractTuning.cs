using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace PMC
{
    /// <summary>
    /// Tuning for one of our contract quest scripts, as a mod extension on its QuestScriptDef.
    /// Each contract reads only the fields it uses. All numbers are placeholders until playtesting.
    /// </summary>
    public class ContractTuning : DefModExtension
    {
        // Payout: a pool of Performance split among the members who take part.
        /// <summary>Pool = vanilla's favor for the reward value x this factor.</summary>
        public float performancePoolFactor = 1f;
        public IntRange performancePool = new IntRange(2, 20);

        /// <summary>Standing lost when the contract fails after acceptance.</summary>
        public int failPenalty = 8;

        /// <summary>Raid points = threat points x this.</summary>
        public FloatRange pointsFactor = new FloatRange(1f, 1f);

        // Bad intel: the enemy turns out stronger than the briefing. The briefing and reward use the predicted points.
        public float badIntelChance = 0.2f;
        public FloatRange badIntelFactor = new FloatRange(1.4f, 1.8f);

        // Defend the FOB
        public FloatRange warningDays = new FloatRange(1f, 2.5f);
        public IntRange waves = new IntRange(1, 3);
        public float waveGapHours = 3.6f;

        // Hold Position
        public IntRange siteDistance = new IntRange(2, 6);
        public float reachDays = 6f;
        public FloatRange holdDays = new FloatRange(1.5f, 2.5f);
        public FloatRange firstRaidHours = new FloatRange(2f, 4f);
        public FloatRange raidIntervalHours = new FloatRange(10f, 16f);
        /// <summary>Bad intel: hours after arrival before the unreported force hits the position.</summary>
        public FloatRange badIntelDelayHours = new FloatRange(1f, 3f);

        // Patrol
        public IntRange waypoints = new IntRange(2, 3);
        /// <summary>Tiles from the base to the first waypoint, and between waypoints.</summary>
        public IntRange waypointSpacing = new IntRange(2, 4);
        /// <summary>No waypoint lies further than this many tiles from the unit's base, so the chain loops nearby.</summary>
        public int maxFromBase = 6;
        public float patrolDays = 14f;
        /// <summary>Chance that a waypoint holds a threat. At least one always does.</summary>
        public float threatChance = 0.6f;
        public string threatTag = "ItemStashQuestThreat";

        // Deployment
        /// <summary>Share of the members on the base that HQ asks for (at least 1, never all).</summary>
        public FloatRange deployFraction = new FloatRange(0.25f, 0.5f);
        public IntRange deployDays = new IntRange(5, 12);
        public int minMembersOnBase = 2;
        /// <summary>Reward value per member-day deployed.</summary>
        public float rewardValuePerMemberDay = 90f;
        public FloatRange rewardValueClamp = new FloatRange(400f, 4000f);

        // Redeployment (an order from HQ after a won campaign, not drawn from the contract pool)
        public int minMembers = 3;
        /// <summary>Standing lost when the unit lets the order lapse without accepting it.</summary>
        public int refusePenalty = 15;
        /// <summary>Travel distance in tiles from the base to the new area.</summary>
        public IntRange areaDistance = new IntRange(10, 30);
        /// <summary>The unit must settle within this many tiles of the area's center.</summary>
        public int areaRadius = 3;
        public FloatRange deadlineDays = new FloatRange(20f, 30f);
        /// <summary>Share of the unit's members that must be on the new base.</summary>
        public float memberFraction = 0.75f;
        public FloatRange rewardValue = new FloatRange(2500f, 5000f);
        /// <summary>How long company shuttles wait at the base before lifting off with whatever is aboard.</summary>
        public float shuttleWaitDays = 3f;
        public int pawnsPerShuttle = 8;
        public int maxShuttles = 4;

        // Campaign missions (reuse siteDistance, reachDays, holdDays, firstRaidHours, raidIntervalHours, waves)
        /// <summary>Depot strike: supply caches to destroy.</summary>
        public IntRange caches = new IntRange(3, 5);
        /// <summary>High-value target: how long the officer stays at the outpost.</summary>
        public FloatRange stayDays = new FloatRange(3f, 5f);
        /// <summary>High-value target: the bodyguard's points, as a share of the mission's points.</summary>
        public float escortPointsFactor = 0.4f;
        /// <summary>High-value target: a captured officer raises the Performance pool by this share.</summary>
        public float captureBonusFactor = 0.5f;
        /// <summary>Convoy ambush: loaded pack animals, and their loot as a share of the reward value.</summary>
        public IntRange packAnimals = new IntRange(2, 3);
        public float convoyLootFactor = 1f;
        /// <summary>Assault the FOB: garrison = points x this, at least the unit's own Defend the FOB points x the minimum.</summary>
        public float garrisonFactor = 2f;
        public float minGarrisonFactor = 1.5f;

        public static ContractTuning For(QuestScriptDef def) => def?.GetModExtension<ContractTuning>() ?? new ContractTuning();

        /// <summary>The tuning of the script whose root is this node (QuestGen.Root is not set during test runs).</summary>
        public static ContractTuning ForRoot(QuestNode root) =>
            For(QuestGen.Root?.root == root ? QuestGen.Root : DefDatabase<QuestScriptDef>.AllDefsListForReading.FirstOrDefault(d => d.root == root));
    }
}
