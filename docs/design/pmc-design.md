# PMC Unit — Design

Status: **phases 1–8 implemented, plus rival companies and fortunes of war** (next is playtesting and tuning) (2026-10-22). Mod: **Rim PMC** (`Liegeman.RimPMC`, prefix `PMC_`, namespace `PMC`). Faction name and all numbers are placeholders until tuning.

## Vision

A colony, or part of one, serves as a unit of a Private Military Company. The PMC supplies the unit with food, uniforms, weapons and armor, so the unit doesn't need to farm, weave or craft. In return the unit holds its ground, runs patrol, assault and defend contracts, and sometimes redeploys elsewhere in the world. The unit should feel like a military organization: ranks, a chain of command, drill, planning and HQ oversight.

**Requires Royalty.** Ranks, Performance, permits and quest rewards are built on the royal title system. Odyssey is optional (see [Redeployment](#redeployment)).

## Membership

Every colonist has exactly one status:

| Status | Becomes this by | Ranks / Performance | PMC supplies | Drill | Plan bonuses | Officer capacity |
|---|---|---|---|---|---|---|
| **Camp follower** | Default for anyone who joins by any non-PMC route, including birth, recruitment and events | No | Never | No | No | Not counted |
| **Soldier** | Enlistment ritual | Enlisted track | Yes | Yes | Yes | Uses 1 slot |
| **Officer** | Commission | Officer track | Yes | Yes (but usually busy with staff work) | Yes (and creates plans) | Provides slots |

Rules:

- **Every system checks status, never "is a colonist".** A large colony may host a small unit, and HQ doesn't care how many followers there are. Drill, Plans, supply entitlement, capacity, Performance and permits all ask a single membership lookup.
- **Followers are never supplied.** They farm and craft for themselves, or the unit feeds them through the Emergency Supplies permit.
- **Policies follow status.** When a pawn's status changes, they are automatically assigned the matching food policy (followers exclude PMC rations) and apparel policy (followers don't take issued uniforms). The player can override this. Followers eating rations through an override is an accepted leak for now. The repeated-meal mood penalty discourages it. Add ration accounting only if playtesting shows abuse.
- **PMC arrivals keep their status.** Pawns delivered by a PMC route arrive as soldiers or officers: replacements, the founding officer of a mid-game contract, scenario pawns, and visiting officers who stay. Every other route gives camp follower.

### Status edge cases

| Case | Status | Counts toward capacity |
|---|---|---|
| Captured or kidnapped | Kept | No, while held |
| On a caravan, lent out or deployed | Kept | Yes |
| Enslaved by the player | Automatic dishonorable discharge | n/a |
| Turned into a ghoul or other mutant (Anomaly) | Automatic honorable discharge | n/a |
| Child | Follower until adult, then eligible | n/a |
| Quest lodger or guest | Never eligible | n/a |

### Enlistment ritual

- **Presider:** an officer. **Candidate:** a camp follower.
- **Blocked unless:** a capacity slot is free, and the candidate is an adult who can do violence. Optionally the candidate must be wearing an issued uniform.
- **Outcome quality** comes from the presider's Social skill and the attendance. It sets the recruit's starting Drill and a mood thought ("Proud to serve" or "Signed the papers").
- **Result:** soldier status at the lowest enlisted rank.
- **Trigger:** a gizmo on a unit building (working idea: a colors flagpole).

The ritual framework works without Ideology. Royalty, Biotech and Odyssey all ship rituals that don't use an ideoligion (`isNonIdeoRitual`, `Dialog_BeginRitual`).

### Discharge

This reverses enlistment: the pawn becomes a follower and frees their slot. Officers leave the same way, by resigning.

- **Honorable discharge:** the title is removed quietly, without vanilla's "title lost" letter or mood thought. The pawn's rank and remaining Performance are stored. Re-enlisting **reinstates the stored rank**.
- **Dishonorable discharge** (for example after desertion or enslavement) wipes both.

## Ranks

### The ladder

There is one `RoyalTitleDef` ladder for the PMC faction, **stacked**: every enlisted rank has lower seniority than every officer rank.

```
Pvt → Cpl → Sgt → SgtMaj  ║  2Lt → Lt → Capt → Maj → Col
└──── enlisted track ────┘ gate └────── officer track ──────┘
```

Rank names are placeholders. The ladder is 4 enlisted plus 5 officer ranks, sized for a unit of 5–15 pawns.

- `canBeInherited` is false on every rank.
- **Seniority** values sit below the Empire's knight-level titles. A pawn holding both titles reads as an Empire noble first (`MostSeniorTitle` compares raw `seniority` across factions).

Why stacked: Royalty keeps one seniority-sorted list per faction (`FactionDef.RoyalTitlesAwardableInSeniorityOrderForReading`). Permit unlocks, quest minimum-title checks, "gained" or "lost" letters and skipped-title payouts all compare positions in that list. With the stacked layout, "higher in the list" always means "outranks", which is also real military protocol. The alternatives were rejected:
- **Interleaved tracks:** commissioning would move down the list and break every position check.
- **Two factions:** Performance, quests and permits would be split.
- **Officers outside the title system:** we would lose room requirements, permits and abilities.

### The gate

Without intervention, a Sergeant Major with enough Performance would advance into 2nd Lieutenant. Commissions set the title directly, so anyone at Sergeant Major is by definition uncommissioned, and the gate doesn't need to know about the pawn.

**Harmony patches** on `Pawn_RoyaltyTracker.CanUpdateTitle` and `Pawn_RoyaltyTracker.GetTitleAwardedWhenUpdating` block the step from Sergeant Major. We don't patch `GetNextTitle`: it's a static extension method (`RoyalTitleDefExt`) with no pawn parameter, and it's small enough that callers may inline it and skip the patch.

### Royalty patches (all scoped to the PMC faction)

| Patch | Purpose |
|---|---|
| `CanUpdateTitle`, `GetTitleAwardedWhenUpdating` | The enlisted/officer gate |
| `RoyalTitleUtility.ShouldGetBestowingCeremonyQuest` (both overloads) returns false | Vanilla would otherwise generate its Empire bestowing-ceremony quest for any faction the pawn can advance in (`Pawn_RoyaltyTracker.RoyaltyTrackerTickInterval`, every 37500 ticks) |
| `QuestUtility.CanPawnAcceptQuest` postfix | Only members can accept quests that pay PMC Performance |
| Conceit check | Enlisted ranks never make a pawn conceited; officer ranks follow vanilla |
| Title-removal letter and thought | Suppressed on honorable discharge |

### Promotions

| Promotion | Presider required | Otherwise |
|---|---|---|
| Within the enlisted track | Any officer | Wait for an officer |
| Commission (enlisted to officer), or within the officer track | An officer in the colony at or above the **target** rank | A **senior officer visits** |

- **Enlisted promotions** happen when Performance reaches the next rank's cost and an officer presides. They are frequent, so they're **batched**. A letter announces who is eligible, and a "Hold promotions" gizmo on the flagpole runs one officer-led ritual that promotes everyone eligible at once.
- **Commissions:**
  - **Eligible:** Sergeant and above, with Intellectual 6 and Social 6 (`PMC_Command`).
  - **Process:** the player nominates the soldier by starting the commissioning ceremony at the flagpole. It costs Performance equal to the 2nd Lieutenant cost. Any local officer can preside, since every officer is at or above 2nd Lieutenant.
  - **Capacity** is recalculated immediately. The pawn frees a soldier slot and adds officer slots.
  - Commissions set the title directly and **do not pay out the skipped enlisted titles**. Vanilla grants rewards and permit points for every title skipped on a jump (`Pawn_RoyaltyTracker.cs:479`, `:828-849`), so we must avoid that path or neutralize it.
- **The senior officer visit** is our own quest. Vanilla's bestowing ceremony quest can't be reused because it hard-codes Empire Janissaries and Empire shuttle arrival (`QuestNode_Root_BestowingCeremony.cs:103,113`).
  - The player requests it from the colors (the "promotion board"). The officer arrives by shuttle with an escort, waits at the colors while the board ritual is held, then leaves.
  - The visit is a raid target. Losing the visitor or escort costs standing.
- **Consequence:** the colony's top-ranked officer can never be promoted locally. Senior careers are paced by HQ.

### What titles carry

Use the existing `RoyalTitleDef` fields:

| Field | Use |
|---|---|
| `bedroomRequirements` | None below Sergeant. Sergeant and up: private bedroom (9 cells). Lieutenants: a floored room of 12. Captain and up: a floored room of 16 |
| `throneRoomRequirements` | Office requirement for officers only (to verify: how it ties to the throne assignment) |
| `requiredApparel`, `requiredMinimumApparelQuality` | Uniform standards, officers only |
| `disabledWorkTags` | Officers don't do menial labor |
| `grantedAbilities`, `speechCooldown` | NCO tactical orders (built): Sergeant "Charge", Sergeant Major "Charge" and "Hold the line". Officer rally speeches (later) |
| `decreeMtbDays`, `decreeTags` | Orders from HQ (small tasks) |
| `permits`, `permitPointsAwarded` | Support permits: 1 point at Sergeant (light mortar), the rest from officer ranks |
| `maxPsylinkLevel` | 0. No psylinks from PMC ranks |
| `foodRequirement` | None. Rations are fine |

## Performance (the honor currency)

- This is Royalty's favor, relabeled with `FactionDef.royalFavorLabel`.
- **Vanilla quests from the PMC award it automatically.** Any faction with titles and `allowRoyalFavorRewards` gets honor rewards (`RewardsGenerator.cs:95`).
- **Only unit members can receive it.** Quest favor goes to the pawn who accepts the quest (`QuestPart_GiveRoyalFavor.giveToAccepter`), and by default any free colonist can accept (`QuestUtility.CanPawnAcceptQuest`). One postfix on `QuestUtility.CanPawnAcceptQuest` requires the pawn to be a soldier or officer when the quest pays PMC Performance. This covers vanilla quests too, with no per-quest parts.
- **Who earns it:** vanilla quests pay the pawn who accepts. Our own contracts split Performance among the members who took part.
- **Spent on:** rank costs (`favorCost`, deducted on promotion as in vanilla) and, for officers, using permits while they're on cooldown. Using a permit now delays the officer's next promotion. That trade-off is intended.

## Supply

- **Entitlement, not shipments.** HQ computes an authorized stock from unit headcount: nutrient bases for the cooks, about two days of field rations, uniforms, basic weapons and armor. On a schedule, it drop-pods **only the shortfall**. This prevents flooding. Members away from the drop maps (caravans, deployments, other maps) are supplied by the first drop map, and the issued kit they carry counts as on hand there, so their gear isn't sent again. Drops come down at a powered orbital trade beacon, else a powered ship landing beacon (Royalty), else the unit colors. There is no company beacon.
- **Equipment accountability.** Dropping only the shortfall doesn't stop the unit selling supplies, because every sale creates a new shortfall. All issued items are ordinary defs carrying an "issued" marker (comp). Any issued item that leaves the unit other than through normal use is charged against standing: sold, gifted, or abandoned on another map. Eating, wear-out and destruction in combat count as normal use. Exact rules to tune. No trader buys issued items, the Quartermaster included (a postfix on `TradeUtility.PlayerSellableNow`), so the unit can't simply sell each drop back.
- **Rations** are the unit's fallback food: the scenario starts with 60 (a new unit has no stove), the emergency supplies permit drops them, and the Quartermaster sells them for scrip. The entitlement keeps about two days' worth per member on hand (3.5 each: two days at 1.6 nutrition is 3.6 rations). Against the packaged survival meal they are lighter (0.2 kg), cheaper (12 silver) and nearly weatherproof (deterioration 0.1), and suit anyone (no meat or vegetarian variants). The price is an escalating mood debuff: each ration moves one memory a stage worse, from −1 "ate a ration" to −8 "living on rations", and each day without one eases it a stage. Living on rations (about two a day) bottoms out in four days. That gives a unit a morale reason to farm without being forced to. Colonists choose real meals first. Vanilla food choice (`FoodUtility.FoodOptimality`) only scores the first fatigue stage, so the ration carries `optimalityOffsetHumanlikes` −60. Any reachable cooked meal, including one made from nutrient bases, beats a ration.
- **Nutrient bases** (protein base, vegetable base) let unit cooks make ordinary vanilla meals. They are raw food at vanilla's 0.05 nutrition a unit, so the cooking recipes, hoppers and food policies take them as-is: protein base is an animal product (fills the fine meal's protein slot, fine for vegetarians), vegetable base is plant food. Boxed, they start rotting at 60 days (refrigeration slows or stops that as usual) and deteriorate outdoors at 2 instead of 6. Eaten raw they give the usual "ate raw food". A cooked meal with any base in it gives one −2 "company stock in the meal" memory (below Ideology's −3 for despised fungus). Nutrient paste doesn't, via a small postfix on `FoodUtility.ThoughtsFromIngesting`. The entitlement issues 45 of each per member every 5 days (about 10 cooked meals each), and with the ration reserve it is the only food HQ sends on schedule.
- **Standing modifies supply.** Standing is the company's goodwill with the player. A unit with a good record gets full and timely drops. Failed contracts, harming company people and HQ penalties lower it, and deliveries become thinner and later (`PMC_Command`: half supply at 0, full at 75). Standing never falls below 1, so the alliance never breaks.
- **Combat Extended:** when CE is active, ammo for the issued weapons is part of the entitlement. Without it, issued CE guns are useless.

## Support permits

These are built on the vanilla permit workers and are almost entirely XML (`PMC_Permits.xml`). Every worker uses the permit's own faction, so PMC permits spend Performance and bring company people. **Permits are a command privilege.** A Sergeant gets 1 point, which opens the light mortar. Every other permit opens at an officer rank. A 2nd Lieutenant and each later officer rank add 1 point (6 in total at Colonel). Points add up along the ladder (`Pawn_RoyaltyTracker.GetPermitPoints`), so a commissioned sergeant keeps theirs. Permits are picked in the Permits card as with the Empire. Off cooldown a permit is free. On cooldown it costs Performance.

**Reinforcements open at Captain.** They stand for the wider unit (other platoons, the battalion reserve) sending temporary backup. That is a captain's or major's call, not a junior officer's.

| Permit | Vanilla worker | Opens at | Points |
|---|---|---|---|
| Light mortar: 3 small shells | `RoyalTitlePermitWorker_OrbitalStrike` | Sergeant | 1 |
| Fire mission: 8-shell barrage (needs the mortar) | `RoyalTitlePermitWorker_OrbitalStrike` | Major | 2 |
| Emergency supplies: rations and medicine (also the way to feed followers) | `RoyalTitlePermitWorker_DropResources` | 2nd Lieutenant | 1 |
| Engineer detail: 3 engineers for 5 days, no combat | `RoyalTitlePermitWorker_CallLaborers` | Lieutenant | 1 |
| Special weapons: rocket launcher, LMG, grenades | `RoyalTitlePermitWorker_DropResources` | Lieutenant | 1 |
| Company transport | `RoyalTitlePermitWorker_CallShuttle` | Captain | 1 |
| Reinforcement squad: 4 contractors | `RoyalTitlePermitWorker_CallAid` | Captain | 1 |
| Veteran section: 5 veterans (needs the squad) | `RoyalTitlePermitWorker_CallAid` | Major | 2 |

- Permits need no comms console.
- The Permits card opens on the company for a member who holds no title in the faction vanilla picks (the Empire). Without the Empire, vanilla would hide the tab entirely.
- Losing the rank (any discharge, or a ranked pawn joining by a non-PMC route) drops the pawn's PMC permits. Permits are not kept in the discharge record: the reinstated rank restores the points, and the pawn picks again.
- Permit drops are not issued items, so they don't count toward supply entitlement or accountability.

## Plans (officers)

*Redesigned 2026-10-22 (phase 8), tiered 2026-10-25. Plans work like research: the unit's officers produce a shared pool of **staff hours**, which keeps the active plans running and drafts new ones. Plans belong to the unit, not to one officer. They're managed in the [Unit tab](#unit-tab), not at the table.*

**Purpose.** Plans justify the officer corps: officers make the unit stronger from the operations table, without being risked in combat. Two axes: **more officers → more plans** (slots), **better officers → bigger plans** (more staff hours, so higher tiers are affordable).

### Tiers

Every plan is drafted at one of three tiers, chosen by the player: **Basic**, **Solid** or **Comprehensive**. A higher tier costs more to draft and to keep, and does more. There is no random or hidden quality: officer skill matters only through Planning speed. Tier effects are fixed numbers, shown on the catalog card for each tier.

| Tier | Draft cost | Upkeep | Effect |
|---|---|---|---|
| Basic | ×1 | ×1 | Noticeable |
| Solid | ×2 | ×1.75 | About Drill "sharp" for combat plans |
| Comprehensive | ×3.5 | ×3 | Strong, plus an extra effect line on some plans |

(`planTierDraftFactors`, `planTierUpkeepFactors` in `PMC_Command`.)

- **Upgrade:** draft only the difference in draft cost (`DraftCost(new) − DraftCost(old)`, locked at start). The plan stays in effect at its old tier meanwhile, and an upgrade doesn't need a free slot or an empty reserve. It's the one draft in progress, like any other.
- **Downgrade:** instant, no refund. It's the player's lever when labor runs short, instead of letting a plan lapse. It drops any upgrade under way for that plan.
- **Acting commander:** may draft Basic only. Plans already at a higher tier keep it, and lapse if the labor isn't there.

**Plan types and tier effects** (placeholders; member effects are the hediff stage for the tier, unit-wide effects are `PlanDef.tiers`). Combat stats are ones vanilla and CE both read; melee hit chance is in skill levels.

| Plan | Basic | Solid | Comprehensive |
|---|---|---|---|
| **Defensive Posture** (home maps) | aiming ×0.96, melee +1 | aiming ×0.93, melee +1.5 | aiming ×0.9, melee +2, mental break threshold −0.04 |
| **Operation Order** (the contract's maps) | aiming ×0.95, melee +1 | aiming ×0.92, melee +1.5, move +0.06 | aiming ×0.9, melee +2, move +0.12, break threshold −0.05 |
| **Casualty Care** | tend quality +8%, surgery +4% | +15%, +8% | +22%, +12%, injury healing ×1.2 |
| **Field Fortification** | construction speed +10%, success +3% | +20%, +5% | +30%, +8% |
| **Training** | Drill gain ×1.25, drain ×0.85 | ×1.5, ×0.7 | ×1.8, ×0.55 |
| **Morale** | recreation ×1.2 | ×1.4 | ×1.6, "looked after" +3 mood |
| **Logistics** | drop interval ×0.85 | ×0.8, standing loss ×0.5 | ×0.75, standing loss ×0.5, nutrient bases ×1.5 |
| **Intelligence estimate** | bad intel ×0.75, FOB warning +0.5 d | ×0.5, +1 d | ×0.25, +2 d |
| **Personnel Requests** | recruit interval ×0.8, skill cap +1 | ×0.6, +2 | ×0.45, +3 |
| **Storm Unit loadout** | a quarter of the rifles become SMGs and shotguns | half | three quarters |

- **Operation Order:** drafted for one accepted company contract that has ground to fight on (chosen in the tab). It stands down when the contract ends. One order per contract, so a unit can run several. Its buffer is longer (below), because the officers may be in the field.
- **Casualty Care, Field Fortification:** vanilla pawn stats (`MedicalTendQuality`, `MedicalSurgerySuccessChance`, `InjuryHealingFactor`, `ConstructionSpeed`, `ConstructSuccessChance`) on the hediff.
- **Morale:** recreation isn't a pawn stat (`JoyGainFactor` belongs to the joy source, and `Need_Joy.GainJoy` only applies tolerance), so one small prefix on `GainJoy` scales it for members. The Comprehensive mood thought is `PMC_MoraleLookedAfter` (`ThoughtWorker_PlanComprehensive`).
- **Logistics:** supply only. It absorbs the old Extra Rations request at Comprehensive. The standing loss is the gap between `Standing.SupplyFactor` and 1.
- **Intelligence estimate:** pays off only if you take contracts, so it competes with Defensive Posture. **Personnel Requests:** only useful while slots are free, a growth plan.
- **Storm Unit:** `supplyFactors` and `supplyExtras` on the tier; CE ammo follows any gun added or scaled.

Each plan has an effect hediff on unit members only, with one stage per tier, so players can see it. Plans with unit-wide effects still show the hediff, for visibility.

### Staff hours (the labor)

- An officer doing **Staff work** at an operations table produces staff hours, like research. Rate = a new **Planning speed** stat (from Intellectual and Social, like `ResearchSpeed` from Intellectual) × the table's speed factor. Staff work gives Intellectual and Social XP.
- 1 staff hour = 1 in-game hour (2,500 ticks) of work at Planning speed 1.0. An average officer with work to do gives about **6 staff hours a day**.
- Only officers, and an acting commander, produce staff hours. Officers off the home maps (caravans, deployments, contract sites) produce none.
- **Officers only work when there's work.** Staff work is offered while any plan's buffer is below 75% or a draft is in progress. When every buffer is full and nothing is being drafted, officers do other things. Unlike research, staff work never becomes a job that always has work.

### Unit size drives the cost

Let **N** be the unit's headcount: members who count toward capacity (soldiers and officers, never followers). This is the same headcount supply uses.

| Cost | Formula (placeholders) | Why |
|---|---|---|
| **Upkeep** per active plan, staff hours a day | `(upkeepBase + upkeepPerMember × N × unitSizeScaling) × upkeepFactor × tier upkeep factor` (Basic: 1 + 0.2 N); × 1.33 while understrength | More people to brief, roster and coordinate |
| **Draft cost** of a new plan, staff hours | `(draftBase + draftPerMember × N × unitSizeScaling) × draftFactor × tier draft factor` (Basic: 6 + 1.5 N) | A plan for a big unit is a bigger document |
| **Plan slots** (plans active at once) | Sum of every officer's `planSlots` by rank (1, 1, 2, 2, 3) | More officers can run more lines of effort |

The intended tension: officers scale both labor and slots, while N scales both costs. Small units have one or two slots but cheap drafts, so they can switch focus within a couple of days. Large units have many slots, but every plan is expensive to keep and slow to replace. Filling every slot takes skilled officers and good tables.

Worked example, using the current `commandPoints` and `planSlots`, average officers (6 staff hours a day), and the placeholder formulas:

| Unit | N | Slots | Staff hours/day | Upkeep per plan | Plans sustainable | Draft cost | Days to draft, no plans running | Days to draft a replacement, slots full |
|---|---|---|---|---|---|---|---|---|
| 2Lt + 3 soldiers | 4 | 1 | 6 | 1.8 | 1 (slot-limited, 4.2/day spare) | 12 | 2 | 3 |
| Capt + Lt + 9 soldiers | 11 | 3 | 12 | 3.2 | 3 (2.4/day spare) | 22.5 | 2 | 9 |
| Maj + Capt + Lt + 2Lt + 18 soldiers | 22 | 6 | 24 | 5.4 | 4 of 6 (2.4/day spare) | 39 | 2 | 16 |

The last column is the real "time to adapt". At these placeholder numbers a large unit at its labor limit needs about 16 days to draft a replacement. That's probably too slow; dropping a plan to free labor brings it to about 5. Tune `draftPerMember` first.

Per-type multipliers on upkeep and draft cost (`upkeepFactor`, `draftFactor` on the `PlanDef`) let a strong plan cost more than a cheap one. Plans whose value doesn't grow with the unit (Intelligence, Personnel) set `unitSizeScaling` to 0 and pay a flat cost instead (upkeep ×2.5, draft ×3 of the base).

**With tiers** (the table above is Basic). Planning speed is (0.7 + 0.05 × Int) × (0.7 + 0.05 × Soc), so a 3/3 officer gives about 4.3 staff hours a day, 6/6 about 6, and 12/12 about 10:
- **2Lt + 3 soldiers (N 4, 1 slot):** an average officer keeps a Solid plan (3.2/day) with spare for drafting. A skilled one can almost run Comprehensive (5.4).
- **Capt + Lt + 9 soldiers (N 11, 3 slots):** average officers (12/day) buy three Basic plans (9.6), or one Comprehensive (9.6) with spare, or a Solid and a Basic. Skilled officers (about 20/day) run all three at Solid (16.8).

Breadth against depth is the player's choice; more officers widen it, better officers deepen it.

### Readiness and priority

- Each active plan has a **readiness buffer**, measured in days of upkeep: 3 days for most plans, 5 for operation orders. Readiness drains continuously at the plan's upkeep rate, and staff hours refill it.
- **Priority order.** The player orders the active plans in the tab. Staff hours go to the highest-priority plan below full, then the next, then to the current draft. If labor runs short, the bottom of the list starves first. This makes shortfalls predictable and gives the player one decision: what to let slip.
- While readiness is above 0 the plan is **in effect** at its tier. When readiness hits 0 the plan **lapses**: it keeps its slot and its place in the list, but its effect is removed. It isn't lost. Once staff hours refill readiness to 1 day of upkeep, it comes back into effect. The 1-day threshold stops a barely-funded plan from flickering on and off.
- A plan's effect is exactly its tier's numbers: on or off, with no strength or freshness term. An **understrength command** raises plan upkeep (`understrengthPlanUpkeepFactor`, ×1.33) instead of weakening effects, so the tier label always means what it says.
- **Plans don't expire.** The fixed `durationDays` goes away. A plan ends only when the player cancels it or, for an operation order, when its contract ends.

### Drafting

- **One draft at a time**, like the current research project. The player picks it in the tab. A queue is possible later.
- The draft cost is locked at the N when drafting starts, so recruits arriving mid-draft don't move the target.
- The player picks the **tier** when drafting (see [Tiers](#tiers)). Who does the work doesn't change the result, only how fast it's done.
- **Finished drafts** go active if a slot is free. Otherwise they wait **in reserve** (one at a time) until the player swaps one in for an active plan or a slot opens. Swapping is instant. This is how a unit changes focus without a gap: draft the replacement, then swap.
- **Cancelling** an active plan frees its slot at once. Its work is lost. Cancelling a draft, or starting a different one, sets it aside with its progress; drafting it again resumes it. Only one draft is set aside at a time, so the next interrupted draft replaces it. *(Close to vanilla research, which keeps partial progress.)*
- **One plan per type is active** at a time, except operation orders (one per contract). A draft of a type already active or in reserve is an upgrade, and must be a higher tier.
- A set-aside draft resumes only at the same tier (and, for an upgrade, from the same tier).

### Losing slots

If officers are lost (killed, captured, demoted, away) and slots drop below the number of active plans, the lowest-priority plans past the slot line are **shelved**. They stay in the list, greyed out, get no staff hours and have no effect, and their readiness drains. They are never lost. When slots come back they're funded again and return to effect like any lapsed plan. A message names each shelved plan.

### Zero officers

With no officer on duty, the **acting commander** gives the unit 1 plan slot. They can do Staff work at their own Planning speed, so they produce staff hours like an officer, though an NCO's Intellectual and Social are usually lower. The top-priority plan can stay in effect, and the rest are shelved until a replacement officer arrives. They can also draft, but only at Basic.

### What changes from the phase-2 plans

| Phase 2 | Phase 8 |
|---|---|
| One officer backs each plan, per-officer `planSlots` | Plans belong to the unit. Slots are the sum of officer `planSlots` |
| Plan ends when its backer dies, is captured or demoted | Losing an officer only shrinks slots and labor; lowest-priority plans are shelved |
| Review every few days at the table | Continuous upkeep from the staff-hour pool, with a readiness buffer |
| Missed reviews decay strength until the plan ends | An unfunded plan lapses (no effect) and comes back when refilled. It's never lost |
| Fixed duration (10–15 days) | No expiry. Plans end only by cancelling, or when an operation order's contract ends |
| Plan chosen from a menu on the operations table | Chosen in the Unit tab. The table is only a workstation |
| No planning without an officer | The acting commander has 1 slot and does Staff work |
| "Plan review overdue" alert | "Plan lapsed" alert (a plan is out of effect, shelved or not) |

## Unit tab

A main tab, like Research, named **Unit**. It's a `MainButtonDef` with our `MainTabWindow`, and a button worker that hides it until the colony has signed a service contract (`ServiceContract.Signed`). The button shows draft progress as a fill bar, as the Research button does (`MainButtonWorker.ButtonBarPercent`). No default hotkey.

The window has four sub-tabs (`TabRecord`, as Research does for its Main and Anomaly tabs): Plans, Roster, Supply and, from phase 9, Campaign.

### Plans sub-tab

```
┌ Staff hours ──────────────────────────────────────────────────────────────────┐
│ Produced 18.4/day (last 3 days)   Upkeep 12.2/day   Spare 6.2/day   Slots 3/4   │
│ Unit size 14: a basic plan takes 27 h to draft and 3.8/day to keep               │
└──────────────────────────────────────────────────────────────────────────────────┘
 Active plans (drag to reorder; top is funded first)
 ▲▼ Defensive Posture   ████████░░  2.4 d   [Solid...]          6.7/day   [x]
 ▲▼ Training plan       ██████░░░░  1.8 d   [Basic...]          3.8/day   [x]
 ▲▼ Op order: Hold Ridge ███░░░░░░  2.0 d   [Comprehensive...] 11.4/day   [x]
 ── slot line ───────────────────────────────────────────────────────────────────
    (shelved plans appear here, greyed, reading "shelved"; a lapsed plan reads "lapsed" in red)
    The tier button opens: upgrade to a higher tier (draft h, upkeep) / cut back to a lower one

 Drafting: Logistics plan (solid)   ██████░░░░░░  16 / 54 h   about 6 days at current spare
           (an upgrade reads "Training plan (basic to solid)")
 Reserve:  —

 Plan catalog
   card: description; one line per tier: "Solid (54 h, 6.7/day): effects...";
         where it works; buffer; "Draft..." button → tier menu
         (or "Active: Solid..." / "In reserve: Basic..." → upgrade menu;
          operation order: "Draft for..." → contract → tier)
```

- The catalog cards resemble research project cards: each tier's effects and its costs at the current unit size.
- The operation order card lists the eligible accepted contracts. Choosing one starts that draft.
- Hovering the summary breaks down staff hours by officer, and upkeep by plan.

### Roster sub-tab

```
 Soldiers 11 / 13 slots   (understrength: no)   Unit size 14   Plan slots 4   Staff hours/day 18.4
 ┌ Officers ───────────────────────────────────────────────────────────────────────┐
 │ Capt  Okafor     command 5 (+1 Social)   plan slots 2   staff hours 8.1/day     │
 │ Lt    Reyes      command 4               plan slots 1   staff hours 5.9/day     │
 │ 2Lt   Hale       command 3               plan slots 1   staff hours 4.4/day     │
 └──────────────────────────────────────────────────────────────────────────────────┘
 Sergeant major  —
 Sergeant        Brandt  ★ eligible for commission
 Corporal        Ito, Vance  ★ promotion due
 Private         Kerr, Lund, Mbeki, Osei, Park, Quinn, Rao, Sato, Tal
 Away/held       Lund (caravan), Park (captured: not counted)
 Camp followers  4 (not counted, not supplied)
```

- One row per rank, highest first, with each member's name (click to select or jump), Performance toward the next rank, and markers for "promotion due", "eligible for commission" and "acting commander".
- **Capacity breakdown:** each officer's command points (rank plus Social bonus), the acting commander's points (and their 1 plan slot), the total, the slots used and free, and the overstretch state with its grace timer.
- Members held captive show but are marked as not counted, per the status edge cases.

### Supply sub-tab

```
 Next drop: in 2.3 days (day 14, 06h)   Drop point: orbital trade beacon (Home)
 Headcount 14   Standing 82 → full supply   Logistics plan: interval ×0.84
 ┌ Item ──────────────── Authorized ── On hand ── Next drop (if nothing changes) ┐
 │ Protein base             630         410          220                         │
 │ Vegetable base           630         702            0                         │
 │ Collared shirt            14          13            1                         │
 │ Flak vest                 14          14            0                         │
 │ 5.56 ammo (CE)          2100        1900          200                         │
 └────────────────────────────────────────────────────────────────────────────────┘
 Last drop: day 9, 48 items (Home).   Quartermaster: in orbit
```

- **Timing:** the next drop tick, with the Logistics plan's interval factor shown when active.
- **Contents:** a live preview of the shortfall per entitlement line (authorized, issued stock on hand, what would drop now after the standing factor). It's labeled as a forecast, since stock changes before the drop.
- **Lost drop:** if a "supply drop lost" incident has fired, the row reads "Lost (letter of day X). Next drop day Y covers the shortfall", which the letter already told the player.
- The understrength rule shows when it applies: "N soldiers beyond capacity not covered".
- A one-line Quartermaster status (in orbit, or away until day X) sits at the bottom. It's cheap and belongs with logistics.

### Campaign sub-tab

```
 Operation Iron Ledger   vs  ■ Grauwolf Security (rival company)          Campaigns won  ■ ■ □   (3 to rotate out)

   ┌────────┐       ┌────────┐       ┌────────┐       ┌────────┐       ┌──────────┐
   │ ✓      │       │ ✓      │       │        │       │        │       │  ASSAULT │
   │ Recon  │━━━━━━━│ Depot  │━━━━░░░│  HVT   │·······│ Convoy │·······│  THE FOB │
   │ day 12 │       │ day 25 │ 5 / 8 │ 8 intel│       │10 intel│       │ 14 intel │
   └────────┘       └────────┘       └────────┘       └────────┘       └──────────┘

 Next: High-value target     5 / 8 intel  (3 more)
 Unanalyzed intel on your maps: 4 (Home 4). Enough to unlock once analyzed.
 Intel from: Grauwolf fighters (15%, officers always), company contracts (+1–2, +2–4 against Grauwolf)

 Mission: offered, "Snatch Major Voss" (expires in 2.1 days)   [Open quest]

 History
   Operation Red Harrow   vs  Kessler Tribe        won day 140   (assault: 6 members)
```

- **Boxes:** one per stage, joined by lines.
  - A **won** stage is filled in the target's color, with a check and the day it was won.
  - The **current** stage is outlined, and reads "offered", "under way" or its cost.
  - A **locked** stage is a faint outline with its intel cost.
  - The **assault box** is larger. Hovering any box shows the mission's description and where it takes place.
- **Intel needed:** the line leading into the next locked stage is its progress bar. It fills with pool ÷ cost, and the number sits under it ("5 / 8"). The line before a won stage is solid, and lines further ahead are dotted. So the player reads the whole campaign as a line that fills up, and sees how far the next mission is without doing any arithmetic.
- **Unanalyzed intel** counts stacks on home maps and caravans, so the player knows when the next unlock is only an Analyze order away.
- **Campaigns won:** three pips toward Rotating Out. After the third, the line reads "Rotating Out offered" (or "available again in N days").
- **Between campaigns:** "Redeploying. The next campaign opens after the move" while an order is open, then "Standing down. Next campaign in 2 days." The intel pool shows on its own.
- **No campaign yet:** "HQ will open a campaign about N days after signing."

## Drill (soldiers)

- One **Drill need** per soldier. It has a player-set **target** level (25% for new members, enough to hold "drilled"), and the drain rate rises with the current level in bands.
- **Mental break threshold** falls by 4, 8 and 12 points at "drilled", "sharp" and "razor-sharp" (vanilla Steadfast is 9, Iron-willed 18).
- This is modeled on psyfocus, where the bands are 0–25%, 25–50% and 50–100%, drain is 3.5%, 5.5% and 7.5% per day, and the default target is 50% (`Pawn_PsychicEntropyTracker.cs:22,64,66`). We use our own numbers.
- **Scheduled with a Drill timetable block**, like Royalty's Meditate block.
- **Activities:**
  - **Firing range:** Shooting XP.
  - **Sparring ring:** Melee XP.
  - **Parade-ground zone:** discipline.

  All activities fill the same meter, so there is one bar per soldier, not one per discipline.
- **Bonuses** are combat stats, scaled by Drill level, through a hediff or stat part. Drill and Plan bonuses use only stats that both vanilla and Combat Extended read: aiming time, melee hit chance, move speed and mental break threshold. CE-only extras, such as suppression resistance, are added through a CE-conditional patch.
- **Learning:** the "sharp" and "razor-sharp" stages also speed up Shooting and Melee learning (×1.15 and ×1.3). These are two new stats, `PMC_ShootingLearningFactor` and `PMC_MeleeLearningFactor`, applied by a postfix on `SkillRecord.LearnRateFactor`. That is where vanilla applies `AnimalsLearningFactor`, and like it they affect indirect XP only.
- **Drill takes real time.** Ranges and dummies give 7% an hour and the colors formation 5%. Drain is 5%, 12% and 20% a day in the low, middle and high bands, after a 6-hour hold. Holding "sharp" costs about 1.5 range-hours a day, and holding "razor-sharp" about 3.
- **Drill hours mean drilling.** As with Meditate hours, a member in a Drill hour drills the whole time, even with a full meter. The meter caps, but skills keep training.
- **Ranges and dummies come first.** They train a skill, so they outscore the colors formation (+3 score), and the formation is only the fallback.

## Officer capacity and replacements

- **Capacity** is the sum of each officer's command points. Points come from rank, with a possible bonus from Social for officers.
- **Corporals provide 1 command point, Sergeants and Sergeant Majors 2**, and like officers they don't use a slot themselves. An NCO who is acting commander gives the acting points in place of their own.
- **Hard cap at enlistment.** The enlistment ritual can't start without a free slot.
- **Overstretch** only happens when capacity drops (an officer dies, is captured or is demoted). After a grace period, "Command understrength" applies until fixed:
  - no supply coverage for the excess
  - faster Drill drain
  - costlier plans (upkeep ×1.33)
  - a mood penalty

  HQ may send a replacement officer through a quest.
- **Zero officers.** The most senior NCO becomes **Acting Commander** and provides reduced capacity, so the unit isn't instantly understrength. HQ **guarantees** a replacement-officer quest within a fixed window. Letting the offer lapse costs standing, and HQ offers again. The acting commander can preside over promotion parades, but not enlistments or commissions.
- **Replacements.** While the unit is below capacity, HQ slowly sends low-skill recruits who are **already enlisted**, into free slots only. They arrive by company shuttle. Troop rewards from quests are only offered while a slot is free.

## Contracts (quests)

The PMC is the quest giver. HQ offers a contract from the pool (`PMC_Contracts.xml`) every 4–7 days, with the company leader as asker:
- **Assault:** vanilla opportunity sites (bandit camps, outposts) work as they are once the PMC is the giver.
- **Patrol:** new (`PMC_Patrol`). 2–3 waypoints, each 2–4 tiles from the previous one and none more than 6 from the base, must be swept within 14 days. Each waypoint may hold a vanilla quest threat (ambush, manhunters, outpost, sleeping mechanoids; the `ItemStashQuestThreat` tag) or nothing, and at least one holds a threat. A threat waypoint is a site, swept (`SitePartWorker_PMCPatrolWaypoint`) once a colonist is on its map, no ambush is still waiting (an ambush springs on its own an hour after arrival) and no awake enemy is left; dormant enemies count only where the patrol can see them. A threat waypoint left unswept stays on the world map for the patrol to come back to. An empty waypoint is a world object (`PMC_PatrolCheckpoint`) that looks the same, and the first caravan to reach it sweeps it on the world map without building a map. Running out of time fails the contract (the quest's own timer, not a waypoint's).
- **Hold Position:** new (`PMC_HoldPosition`). A contested position appears 2–6 tiles from the contract's base, owned by a hostile faction. A detachment must reach it within 6 days and hold it for 1.5–2.5 days after arriving. The enemy raids it every 10–16 hours, starting 2–4 hours after arrival. The site map has a ring of sandbags at the center. Leaving early or never arriving fails the contract.
- **Defend the FOB:** new (`PMC_DefendFOB`). HQ warns of an attack on the home base. After 1–2.5 days, 1–3 waves from a hostile faction arrive a few hours apart. Defeating every wave wins. A wave that arrives in several groups is defeated only when every group is gone (`QuestPart_PMCWaveDefeated`). Losing the base fails the contract.
- **Deployment:** new (`PMC_Deployment`), replacing vanilla PawnLend in the pool. HQ asks for 25–50% of the healthy adult members on the base (at least 1, never all) for 5–12 days. A company shuttle waits up to a day, and only members may board it. The detachment comes back by drop pod. The shuttle being destroyed or leaving without them fails the contract. If the whole detachment dies, the contract ends with no pay and no penalty.
- **Rewards:** Performance, replacement troops, company scrip (see [Scrip and the Quartermaster](#scrip-and-the-quartermaster)).

Our own contracts pay the same way:
- **Performance pool.** The pool is vanilla's favor for the quest's reward value times a factor (1 for the FOB and Deployment, 1.25 for Patrol, 1.5 for Hold Position), clamped to 2–20. Deployment's reward value is 90 per member-day. An early FOB pays about 4 and a 2-member, 11-day deployment about 10, so a contract is worth roughly one enlisted promotion. On success, it's split evenly (rounded up, at least 1 each) among the members who took part: those on the home base (FOB), at the position (Hold Position), on any waypoint when it was swept, or in the caravan that swept an empty one (Patrol), or deployed (Deployment). Followers get nothing. The pool is listed in every reward option.
- **Reward choice.** The player also picks scrip or goodwill (standing). Scrip replaces vanilla's item reward. Goodwill is only offered while standing is 92 or less. Favor is never offered as a reward to a single accepter.
- **Failure** after acceptance costs standing (6 for Deployment, 8 for the FOB and Patrol, 10 for Hold Position). Letting a contract or campaign mission offer lapse costs 3 (`penaltyIgnoredMission`). A contract that HQ withdraws costs nothing.

Tuning lives in a `ContractTuning` mod extension on each quest script.

**Rival targets.** While a rival company exists, 75% of contracts (`rivalTargetChance` on `PMC_Contracts`) are aimed at one. Defend the FOB and Hold Position fight the rival, Patrol's faction-owned threats and vanilla camps and stashes belong to it, and faction-less threats (manhunters, mechanoids) stay as they are. The rest go to any hostile faction, rival companies included.

## Rival companies

A planet holds several companies: 2 by default on the world-creation page, at most 5 (quicktest worlds get 2). They are instances of one `FactionDef`, so they share the rank ladder, permits and Performance label. The colony serves at most one of them, the **employer**. Every HQ system asks for the employer (`PMCFaction.Faction`); the rank patches apply to any company.

- **Every company is hostile to every other**, from the moment it's generated.
- **Colors.** Each company takes a palette color no other company uses: drab green, desert khaki, urban gray, faded blue and faded red (`CompanyColorsExtension` on the def). The color is the faction's color (world map, faction icons, permit menus). Company personnel wear it, so rival troops can be told apart in a fight. Issued uniforms take the employer's color.
- **Inherited enemies.** On signing, every faction hostile to the employer becomes hostile to the colony. Rival companies drop to −100. Other factions drop to −75 or stay lower if they already were.
- **The Empire** starts neutral to every company (a patch lists `PMC_Company` in its `permanentEnemyToEveryoneExcept`), so signing doesn't make it an enemy.
- **Locked rivals.** While under contract, the colony's goodwill with a rival company is capped at −100 (goodwill situation "rival of your employer"), so gifts and quests can't buy peace. The sweep also repairs the hostility. Other inherited enemies follow vanilla diplomacy after signing.
- **Before signing**, every company is neutral to the colony and pays no Performance. Any company's comms console entry offers the contract, and the terms name the enemies the colony would take on. HQ's offer comes from a random company the colony could sign with.

## Campaigns

*Designed and built 2026-10-26 (phase 9). Art is placeholder (vanilla textures) until our own is drawn. Campaigns give a unit its long arc. Contracts are the day-to-day work, and a campaign is the war they belong to. Three won campaigns earn the unit its way off the planet.*

A **campaign** is HQ's offensive against one enemy faction. The unit gathers **Intel**, spends it to unlock **campaign missions** one stage at a time, and ends the campaign by storming the enemy's forward operating base. That last mission is Defend the FOB turned around.

### The target

- **A rival company if there is one.** While any rival company is on the planet (not defeated), the campaign targets one of them, chosen at random and weighted toward the closest settlement.
- **Otherwise a hostile faction:** one that is hostile to the employer and the colony, not hidden, humanlike, and has at least one settlement. Mechanoids, insects and Anomaly entities never qualify, since they keep no paperwork to capture.
- The target is fixed for the whole campaign. While a campaign is on, `ContractTarget` prefers the campaign target over other rivals, so 75% of contracts (`rivalTargetChance`) fight it. That way the regular contract flow feeds the campaign too.
- **Retargeting.** If the target is defeated or stops being hostile mid-campaign (peace with a tribe, a mod event), HQ moves the campaign to a new target. The campaign keeps its stage. Any open mission ends with no penalty, and its intel is refunded. A letter explains the change.
- If no faction qualifies, the campaign waits and HQ checks again every day.

### Intel

`PMC_Intel` is a new item: captured orders, maps and radio logs. It stacks to 25, is light, and can't be traded (no trader buys or sells it, so it never becomes wealth or silver).

**Only in a PMC game.** No drop tables change. Intel isn't added to any pawn kind, faction or loot def. Drops come from one runtime roll in a Harmony hook, which does nothing unless the colony is signed (`ServiceContract.Signed`) and a campaign target exists. A game without a PMC unit, or one that hasn't signed yet, sees no Intel anywhere. Contract rewards add Intel only to quests from the employer.

**Sources:**

| Source | Intel |
|---|---|
| Fighter of the campaign target or of any rival company, killed or downed | 15% chance of 1 |
| An NCO or officer of a rival company, a pawn holding a royal title, or a faction leader | 1 always (3 for a faction leader) |
| Company contract reward, any target | +1–2, on top of the chosen reward (not an option) |
| Company contract reward against the campaign target | +2–4 instead |
| High-value target captured (see missions) | +3 |

- Drops spawn next to the pawn where it falls, so the player sees them. Each pawn rolls once, and it doesn't matter whether the pawn dies or is downed first.
- The **Intelligence estimate** plan also raises the drop chance: ×1.25, ×1.5 or ×2 by tier. That gives it a campaign role next to bad intel and FOB warnings.

**Using it.** Intel counts only once an **officer** analyzes it. Analyze intel is a right-click order on the item, offered only to officers. The acting commander, soldiers and followers can't do it. The officer carries the whole stack to a seat or table and works 15 minutes per item. The stack is used up, and its count goes into the campaign's **intel pool**. This gives officers a second job besides staff work. A unit without an officer can't move its campaign forward: the intel waits until the guaranteed replacement officer arrives. A "Unanalyzed intel" alert lists home-map stacks while the next stage still needs intel. Intel analyzed between campaigns waits in the pool for the next one.

### Stages

A campaign is a track of **three to five stages**. Each stage has an **intel cost**. When the pool reaches the next stage's cost, that cost is spent, the stage **unlocks**, and HQ offers its mission. Intel beyond the cost carries over to the next stage.

| Stage | Mission | Intel cost |
|---|---|---|
| 1 | Reconnaissance (always first) | 4 |
| 2 | Drawn from the operations pool | 6 |
| 3 | Drawn from the operations pool | 8 |
| 4 | Drawn from the operations pool | 10 |
| last | Assault the FOB (always last) | 14 |

One to three middle missions are drawn without repeats when the campaign opens, never the same set as the previous campaign's, so the whole track is known from the start and the player can plan for it. A shorter track skips the later middle costs: with one middle stage it costs 4, 6, 14.

- **Offer:** the mission comes as a quest from the company leader, open for 4 days. If it lapses, HQ re-offers it after 3 days without spending more intel.
- **Success** completes the stage and moves to the next.
- **Failure after acceptance** costs standing (10, or 15 for the assault). The stage locks again with **half its intel refunded**, rounded down.
- Campaign missions aren't part of the contract pool and don't take a contract slot. They're company contracts in every other way: scrip or goodwill reward, a Performance pool split among the members who took part, bad intel (where an enemy force is involved) and Operation Order plans all apply.

### Missions

| Mission | Where | Win | Notes |
|---|---|---|---|
| **Reconnaissance** | An observation post 4–8 tiles away, in the direction of the enemy FOB | Have a detachment on the site for 1 day | One enemy patrol (a raid) arrives at a random time. Success marks the **enemy FOB** on the world map (`PMC_EnemyFOB`). Until stage 5 it can't be entered, and its inspect string reads "Assault not yet authorized". Built like Hold Position |
| **Depot strike** | A target-owned outpost site 3–8 tiles away | Destroy every marked supply cache (3–5 `PMC_EnemySupplyCache`) | Whatever is lost there is the unit's to keep (not issued) |
| **High-value target** | A target-owned outpost hosting a visiting enemy officer | Kill or capture the officer before they leave (3–5 days) | Capture pays the pool ×1.5 and +3 intel when the officer reaches a home map as a prisoner |
| **Convoy ambush** | A tile 2–5 from the base on the convoy's route | Defeat the escort | The site expires after 2 days. Pack animals carry the enemy's loot |
| **Counterattack** | The home base | Defeat every wave | Defend the FOB against the target, with 2–3 waves and points ×1.3. The briefing says the enemy has found out what the unit is doing |

### Assault the FOB

The finale is Defend the FOB from the other side.

- **The site.** `PMC_EnemyFOB` sits where Reconnaissance marked it, 5–10 tiles from the base. Its map is a walled outpost (`GenStep_Outpost`, a larger variant) with sandbag lines, turrets where the target's tech allows them, and a **command post** at the center. A rival company's command post is its **unit colors**, glowing in its own palette color, which mirrors the player's own base.
- **Garrison:** threat points ×2 (at least 1.5× the unit's own Defend the FOB points), defending in place. Bad intel applies as usual.
- **Reinforcements:** 2–4 hours after the unit arrives, the FOB radios for help. 1–3 waves of the target then come in from the map edge, 4–8 hours apart. These are the waves from Defend the FOB, now hitting the unit from behind.
- **Win:** the command post is destroyed and every hostile on the map is defeated, reinforcements included.
- **Fail:** missing the 10-day deadline to reach the site, or the detachment leaving the map before it wins. The FOB stays put, and a later attempt faces a garrison 10% stronger.
- **Pay** (all placeholders):
  - **Assault pool:** vanilla's favor for the reward value ×4, clamped to 30–80, split among the members on the FOB map at the win.
  - **Campaign bonus:** a flat 5 Performance to every unit member on the roster, wherever they are, because the whole unit won the campaign.
  - **Standing +10**, and the usual scrip or goodwill choice.
- **The war doesn't end.** Winning destroys the FOB site and nothing else: the target keeps its settlements and goes on raiding. No faction is ever defeated by a campaign. The next campaign prefers a different rival company if there are several. With only one rival (the default), the next campaign fights the same company again under a new operation name. All the unit can hope for is to fight well and long enough to be rotated off the planet.

### Between campaigns

- The first campaign opens 10–15 days after signing. A letter names the operation, the target and the track (three to five stages). Operation names come from a rule pack, such as "Operation Iron Ledger" or "Operation Quiet Harrow".
- **A win means a redeployment.** With the FOB taken, HQ moves the unit to a new sector. Winning issues a [redeployment order](#redeployment) at once, with the usual area, transport choice, deadline and pay. If the unit has fewer than 3 members, as the regular order requires, no order comes.
- On a win that offers Rotating Out (the third and every later one), the redeployment order waits. It is issued only if Rotating Out is declined, lapses or fails.
- **Stand-down:** a short breather. The next campaign opens 2–3 days after the redeployment is resolved (met, missed or refused), or 2–3 days after the win if no order came. The move itself is the real break between campaigns, so the stand-down only gives the unit time to set up at the new base. Its target is weighted toward settlements close to the new base. Intel still drops and can be analyzed meanwhile, and it goes into the next campaign's pool.
- Campaigns don't expire. A unit can spend a long time on one, and nothing pushes it except Performance.

**Pacing target:** one campaign in roughly one in-game year (60 days). At a contract every 4–7 days, contract rewards bring about 0.5 intel a day. Kills during target raids and the missions themselves bring about as much again, so the 42-intel track takes 40–50 days, plus the missions. Three campaigns, plus two redeployments between them (20–30 days each, with short stand-downs), come to about 3.5–4 years, in line with the DLC endings. Tune drop chances first.

### Rotating Out

After the **third** won campaign, HQ offers **Rotating Out**: the unit's tour is over, and the company will lift it off the planet. It's an ending, like Royal Ascent or the ship launch, and the player may decline it and keep playing.

- **Offer:** a quest open for 10 days. If it's ignored or fails, HQ offers it again after each later campaign win, or 30 days on, whichever comes first.
- **Accepting:** in 3–5 days HQ sends the rotation transport: company shuttles at the unit colors, one per 8 colonists plus one, built on the redeployment shuttles. They wait 2 days.
- **The parting shot.** Word of the pullout gets out. While the shuttles wait, the most recent campaign target (or else a hostile faction) attacks the base in 2 waves at threat points ×1.5. That mirrors the attacks in Royal Ascent.
- **Departure:** "Lift off" (or the shuttles' timer) sends them away. Anyone aboard leaves the planet: members, followers, prisoners, animals. `QuestNode_EndGame` then rolls the credits, with intro and ending texts of our own, listing the pawns who rotated out.
- **Fail:** the shuttles are destroyed, or they leave with no member aboard. There's no standing penalty, and HQ offers again later.

### Saved state

`CampaignManager` (an `IExposable` owned by `PMCGameComponent`, like `Redeployment`) holds the current campaign (target faction, operation name, the five stage mission types, current stage, intel pool, open mission quest, the enemy FOB world object, the garrison factor after failed assaults). It also holds the count of campaigns won with a short history (operation, target, day won) and the Rotating Out offer timer. Analyzed intel lives only in the pool.

## Redeployment

- **Trigger:** HQ issues a redeployment order only when a campaign is won (see [Between campaigns](#between-campaigns)), and only with at least 3 members. It is not drawn from the contract pool and has no schedule of its own (an earlier timed schedule was dropped in playtest round 4; an order it already issued in a save still plays out). The order names an area 10–30 tiles away over passable ground, marked on the world map. The marker doesn't block settling or landing.
- **Refusing** (letting the offer lapse) costs 15 standing. Missing the deadline after accepting costs 20.
- **The order is met** when at least 75% of the unit's living members are on a player home within 3 tiles of the marker, within 20–30 days of accepting. Any home counts: a settled caravan, a landed gravship, a modded transport. That is why HQ doesn't need the gravship API.
- **Transport is the unit's choice.** After accepting, a letter asks:
  - **Company shuttles:** one shuttle per 8 colonists on the base, plus one for cargo (at most 4). They land at the base and take any of the player's pawns and goods, followers, prisoners and animals included. "Lift off" sends every loaded shuttle to the area; empty ones return to HQ. After 3 days they leave with whatever is aboard. On arrival they found the new base and land on it. If the tile can't be settled, or the player is at their settlement limit, everyone forms a caravan there instead. Later shuttles land on a base already founded. The shuttles always return to HQ.
  - **Our own way:** HQ only checks the arrival.
- **Followers** come along or stay behind as the player chooses. The old base is not HQ's concern: keep it as a separate colony (within the settlement limit) or abandon it.
- **Pay:** a Performance pool (vanilla's favor for a reward value of 2500–5000, times 3, clamped to 10–60) split among the members on the new base, plus the usual scrip or goodwill choice.
- Supply drops follow whatever drop point the new base has. The unit reinstalls its colors (uninstalled and carried along; colors left behind on an abandoned map count as lost to HQ, which sends a new set) or builds a vanilla beacon there.

## Scrip and the Quartermaster

- **Pay in scrip.** While signed, every quest from the employer pays scrip in place of reward items. That covers our contracts and the vanilla quests the employer gives. Each option's items become scrip of the same market value: one `PMC_Scrip` is worth 1 silver, and it stacks to 2,000 (large payouts arrive as several stacks). Troop, goodwill and Performance rewards stay as they are. The swap is a postfix on `QuestGen_Rewards.TryGenerateNonRepeatingRewards`. It runs after vanilla's repeat checks and before the reward text and drop pods are made, so a second scrip-only option counts as a repeat and is dropped.
- **Only the employer takes scrip.** While signed, the employer's traders use scrip as their currency instead of silver: the Quartermaster, the employer's caravans and its settlements. Silver drops out of those deals, and the trader's own silver turns into scrip when a trade opens, so it can pay. Every other trader won't take scrip, so it's worthless outside the company. That includes the employer before signing, rival companies and modded catch-all traders. Vanilla hard-codes silver in three places (`Tradeable.IsCurrency`, `TradeDeal.CurrencyTradeable`, `TradeDeal.AddAllTradeables`), plus `TraderKindDef.WillTrade`. Each is patched only for a scrip trader (`ScripTrade.Active`).
- **The Quartermaster** (`PMC_Quartermaster`, `QuartermasterShip`) is a trade ship that stays in orbit over every home map while the colony is signed. It is where the unit buys rations. Like any trade ship, it's called from a comms console and needs an orbital trade beacon to trade. Both need Microelectronics, which the company start knows.
  - **Stock:** industrial ranged and melee weapons, industrial to spacer armor and packed turrets, plus a scrip float to buy with (`StockGenerator_TechBand`). It also sells basic field stores: steel, components, medicine, chemfuel and cloth, go-juice, and parkas dyed in the company color (`StockGenerator_CompanyDyed`; bought, not issued, so they can be resold and carry no standing charge). Sniper rifles are always in stock for long range. With CE, disposable rocket launchers (anti-armor) and the sniper rifle's ammo are always in stock too (`StockGenerator_CEAmmo`). With Biotech it sells one genepack holding every hussar gene, labelled "hussar genes" (`StockGenerator_XenotypeGenepacks`), and buys any genepack. Vanilla generators only cap the top tech level. A def without a tech level, such as a vanilla turret, takes the highest tech level of its research prerequisites.
  - **Buying:** it buys the same kinds of goods it sells, except issued gear.
  - **Restocks** every 15 days.
  - **With CE:** it also stocks ammo, by CE's ammo tags, and buys any ammo back.
  - **Staying in orbit:** it ignores its departure timer and the "request a trader" call that sends other ships away. It leaves when the contract ends. It uses one of the five passing-ship slots.
- Scrip counts toward colony wealth like silver.

## Fortunes of war

HQ isn't perfectly reliable. Every setback is announced with an in-world reason, so the player can tell it's the story and not a bug. All chances are placeholders.

- **Supply drop lost** (`PMC_SupplyDropLost`, a Misc incident the storyteller fires; base chance 0.5, at most once every 15 days). The next scheduled drop won't come. A letter says why (shot down, diverted to a unit in contact, a launch fault, lost paperwork) and when it was due. On the due date a message stands in for the drop. Nothing is lost for good: drops top up to entitlement, so the drop after makes up the shortfall.
- **Quartermaster called away** (`PMC_QuartermasterAway`, Misc; base chance 0.4, at most once every 20 days). The ship leaves orbit for 3–8 days (restocking at the depot, escorting a convoy, repairs after a skirmish). A letter gives the reason and the return time. It comes back restocked.
- **Bad intel.** Each Defend the FOB, Hold Position and Patrol contract has a 20% chance (`badIntelChance` in `ContractTuning`) that the enemy is 1.4–1.8 times stronger than briefed (`badIntelFactor`). The briefing and reward stay at the predicted strength, and there's no hazard pay. An "Intel failure" letter arrives with the enemy:
  - **FOB:** every wave is heavier. The letter comes with the first wave.
  - **Hold Position:** the site's own raids are sized by the game, so bad intel adds an extra, unreported force 1–3 hours after arrival.
  - **Patrol:** the guaranteed threat waypoint is heavier. The letter comes when the patrol reaches it.
  - Deployment has no enemy, and vanilla assault sites aren't affected.

## Starting

A colony serves the company only once it has signed a **service contract**. Every HQ system asks one gate (`ServiceContract.Signed`). Until the colony signs, the company is an ordinary neutral faction: it pays no Performance, has no standing floor and isn't pinned as an ally. No supply, contracts, redeployment orders, replacement officers or follower policies.

- **PMC scenario ("Company Field Unit"):** starts signed with a random company on the planet. The standing-orders letter names it and its rivals.
  - **Pawns:** 4 uniformed contractors (`PMC_FieldContractor`: always capable of violence; issued shirt, pants, flak vest, helmet and the issued assault rifle (`PMC_IssuedRifle` weapon tag), dyed and marked issued, including while still in the drop pods; with Vanilla Apparel Expanded the military uniform replaces the shirt and pants). The most sociable becomes the 2nd Lieutenant and the rest enlist at 50% Drill.
  - **Base:** the unit colors are placed near the landing site. The colors must stand under open sky (like a long-range scanner): roofed, they go dark and give no drops, board, ceremonies or drill. They are also the supply drop point until the unit builds a powered vanilla beacon.
  - **Research:** Smithing, Electricity, Machining, Gunsmithing and Microelectronics (for the Quartermaster's comms console and trade beacon).
  - **Loose stores:** rations, medicine, 400 scrip, components, steel and wood.
  - **Letter:** a "Unit standing orders" letter explains the systems.
- **Mid-game contract:** any colony can sign, through either route:
  - **Comms console:** a "Sign a service contract" option in the company's dialog. It needs a negotiator who can use Social and a company that isn't hostile.
  - **HQ's offer:** a one-off offer quest 8–15 days into an unsigned game. Ignoring it costs nothing.

  On signing, the company becomes an ally at 100 standing. Everyone starts as a camp follower. HQ flies in one 2nd Lieutenant with a minified unit colors. That delivery counts as the pending replacement, so the zero-officer guarantee doesn't send a second officer.
- **Old saves** are migrated once. A save is signed if it has ranked members, the PMC scenario or a company quest under way. Otherwise it is unsigned, and the old pinned alliance is reset to neutral. Saves from before rival companies keep their single company, which becomes the employer and gets a palette color. No rivals are added to them (the "Add rival company" debug action can add one).
- Leaving a contract is not supported.

## Build order

1. **Foundation:** the PMC faction, membership status, the stacked rank ladder and gate patch, the enlistment ritual, enlisted promotions, Performance on quests (restricted to members), and supply entitlement and drops.
2. **Training:** Drill, then Plans.
3. **Command:** capacity, overstretch, replacements, commissions and the senior officer visit quest.
4. **Support:** permits, the custom contracts, and the deployment quest. In sub-phases: 4a permits; 4b Defend the FOB and Hold Position; 4c Patrol and Deployment; 4d the Operation Order plan.
5. **Redeployment:** the order, the transport choice (company shuttles or the unit's own), and the arrival check.
6. **Starts:** scenario polish and the mid-game contract flow. A basic scenario exists from phase 1 for testing.
7. **Scrip:** company scrip as pay and as the employer's trade currency, and the Quartermaster ship.
8. **Unit tab:** in sub-phases. 8a the staff-hour pool and readiness model replace per-officer backing and reviews (Planning speed stat, priority funding, shelving, reserve draft, acting commander slot, "Plan lapsed" alert, and the new plan types). 8b the main tab with the Plans sub-tab, which takes over plan selection from the table. 8c the Roster and Supply sub-tabs, which are read-only views of existing state (plus a supply forecast helper split out of `SupplyDrops.Deliver`).
9. **Campaigns:** in sub-phases. 9a `CampaignManager`, target choice, the Intel item, drops and contract rewards, Analyze intel, and the Campaign sub-tab. 9b the stage missions: Reconnaissance (and the enemy FOB marker), Depot strike, High-value target, Convoy ambush and Counterattack. 9c Assault the FOB and the campaign payout. 9d Rotating Out. Add self-test checks for each.

## To verify before implementing

- [ ] How `throneRoomRequirements` and room roles work, and whether an "office" can satisfy them without a throne.
- [x] Where `QuestPart_LendColonistsToFaction` uses `Faction.OfEmpire`, and whether a PMC deployment quest can reuse it. Only the return trip checks for the Empire (an Empire shuttle; every other faction returns colonists by drop pod), so the part works for the PMC as it is. The pickup subscript `Util_TransportShip_Pickup` has no faction ties either. Vanilla PawnLend itself doesn't suit us: it sizes the request from the whole colony and pays the accepter.
- [x] How to add a custom timetable assignment. A `TimeAssignmentDef` plus prefixes on `JobGiver_Work.GetPriority` and `JobGiver_GetRest.GetPriority` (both throw on unknown assignments); `allowJoy=false` makes the joy sorter return before its throw. The schedule tab picker is hard-coded, so a postfix on `TimeAssignmentSelector.DrawTimeAssignmentSelectorGrid` draws the extra cell. See `docs/kb/13-custom-timetable-blocks.md`.
- [x] Ritual trigger options without Ideology. Every faction gets a hidden ideo even without Ideology, holding every `classic` precept. Hidden classic `Precept_Ritual`s with `alwaysStartAnytime` and an obligation target filter on our building get their gizmo from `Thing.GetGizmos` automatically. Use `RitualRoleColonist` subclasses, not `RitualRoleOrganizer`, which fails when started from a gizmo.
- [x] The gravship relocation API in Odyssey. Not needed: the order checks for a player home in the area, which a landed gravship is (`Map.IsPlayerHome` covers gravship landings).
- [x] The PMC faction setup. It has settlements (vanilla quest givers need a leader and usually settlements) and isn't hidden (hidden breaks the title UI). Under contract it's pinned as an ally by a `GoodwillSituationDef` (natural goodwill +100), goodwill set to 100 on signing, and a prefix on `Faction.TryAffectGoodwillWith` that stops drops at the standing floor. `allowRoyalFavorRewards` lives on the `Faction` instance and is set in code.
- [x] The Empire's title `seniority` values. Freeholder 0, Yeoman 100, Acolyte 200, Knight 300. PMC ranks use 20–80 (enlisted) and 120–260 (officers).
- [x] Where the conceit check lives. `RoyalTitle.conceited` is set once, when the faction entry is created. A postfix on `Pawn_RoyaltyTracker.OnPostTitleChanged` sets it to `IsOfficerRank && ShouldBecomeConceitedOnNewTitle`.
- [x] How title removal sends its letter and thought. The letter comes from `OnPreTitleChanged` and is suppressed by `SetTitle(..., sendLetter: false)`. The thoughts come from the title's `awardThought`/`lostThought`, and PMC ranks have neither. Note the vanilla `ReduceTitle` bug: it checks `awardThought` but creates `lostThought`, so set both or neither.
- [x] Whether permits need anything faction-specific beyond titles. Workers, cooldowns, favor costs and CallAid all use the faction stored on the pawn's `FactionPermit`. The only Empire hard-code is `StatsReportUtility.Reset` selecting `Faction.OfEmpire` for the permits card, which a postfix on the `Dialog_InfoCard(Thing, …)` constructor corrects. Ranks need `permitPointsAwarded`, and `SetTitle(faction, null)` keeps permits, so we remove them ourselves.
- [x] How other installed mods give royal titles to non-Empire factions. The only example is Mort's "The Corporation", which uses its own `royalTitleTags` and `RoyalTitleAwardWorker_Instant`. We studied the pattern only and copied nothing.
- [ ] Which stats Combat Extended reads for aiming, melee and suppression.
- [ ] How to detect issued items leaving the unit (trade, gifting, map abandonment) for equipment accountability.
- [x] Unit tab plumbing. Research is a `MainButtonDef` (`tabWindowClass` `MainTabWindow_Research`, worker `MainButtonWorker_ToggleResearchTab`). `MainButtonWorker` has virtual `Visible`, `Disabled` and `ButtonBarPercent`, and `MainButtonsRoot` skips any button whose worker isn't `Visible`, so overriding it hides the tab. Sub-tabs are `TabRecord`s drawn by `TabDrawer.DrawTabs` above the content rect (`TabDrawer.TabHeight`). Drag-reordering uses `ReorderableWidget.NewGroup` (on Repaint) plus `Reorderable` per row; the callback's `to` is the insertion index before removal (`Page_ConfigureStartingPawns`). The roster uses clickable names (`CameraJumper.TryJumpAndSelect`), not portraits.
- [ ] **To do (requested 2026-10-22):** pawns incapable of Intellectual work can't be officers. Officers exist to do staff work (`PMC_StaffWork` carries the `Intellectual` work tag), so a pawn with that tag disabled would hold slots but produce no staff hours. Block it in `MembershipActions.CanBeCommissioned` (with its own reason string), and decide what happens to an officer who later loses the capability (trait, gene or injury), and to PMC arrivals delivered as officers (`Dispatch`, the founding officer, the scenario's most sociable pawn).
- [ ] Morale's recreation hook. `Need_Joy.GainJoy(float amount, JoyKindDef joyKind)` is the single gain point (`BabyPlayUtility` and `JoyUtility` read `JoyGainFactor` from the source thing). Check that popular joy mods still call it.
- [ ] Intel drops. Where to roll: a `Pawn.Kill` prefix (it captures the map and position before the corpse is made) plus downed handling, or `Pawn_HealthTracker.MakeDowned`. Each pawn must roll only once.
- [ ] How the redeployment shuttles' departure can send `QuestNode_EndGame` its `SENTCOLONISTS` signal argument (see `QuestPart_EndGame`), and how vanilla handles colonists left behind after the credits.
- [ ] `GenStep_Outpost` parameters (size, points) for the larger FOB map, and how to place our command post or a rival's colors at its center.
- [ ] Whether the drop chance needs a cap per raid, so mass kills (a mortar barrage on a big raid) don't flood the pool.
- [x] A Planning speed stat. `StatWorker` multiplies every `skillNeedFactors` entry (`StatWorker.cs:374`), so Intellectual and Social both feed `PMC_PlanningSpeed`. The table has its own `PMC_PlanningSpeedFactor`, built like `ResearchSpeedFactor` (outdoors, temperature and room cleanliness parts), applied the way `JobDriver_Research` applies the bench factor.

## Decision log

| Date | Decision |
|---|---|
| 2026-10-16 | Ranks, Performance and permits are built on Royalty. The mod requires Royalty |
| 2026-10-16 | Three statuses (follower, soldier, officer). Joining the colony never makes a pawn a soldier, only the enlistment ritual does |
| 2026-10-16 | Followers are never supplied. HQ doesn't care how many followers there are |
| 2026-10-16 | Plans affect unit members only |
| 2026-10-16 | Capacity is a hard cap at enlistment. Overstretch happens only when officers are lost |
| 2026-10-16 | Stacked rank ladder. Gate via Harmony on `CanUpdateTitle` and `GetTitleAwardedWhenUpdating` (superseded the `GetNextTitle` plan, which has no pawn parameter) |
| 2026-10-16 | Any officer presides over enlisted promotions. Officer promotions need a presider at or above the target rank, otherwise a senior officer visits |
| 2026-10-16 | The honor currency is named **Performance** |
| 2026-10-16 | Redeployment: the unit chooses about followers. Gravship if Odyssey is active, PMC shuttles otherwise |
| 2026-10-16 | Start from a PMC scenario or sign a contract mid-game |
| 2026-10-16 | Vanilla bestowing ceremony suppressed for the PMC. Enlisted promotions use one batched officer-led ritual |
| 2026-10-16 | Quest acceptance limited to members by one global postfix on `CanPawnAcceptQuest` |
| 2026-10-16 | Ladder trimmed to 4 enlisted + 5 officer ranks. Ranks not inheritable. Seniority below Empire knight |
| 2026-10-16 | Only officer ranks can make a pawn conceited |
| 2026-10-16 | Requirements: none below Sgt; Sgt+ private bedroom; officers quarters, office and uniform |
| 2026-10-16 | Pawns delivered by PMC routes arrive with their status (exception to "joining makes a follower") |
| 2026-10-16 | Honorable discharge stores rank and Performance, and re-enlistment reinstates them. Dishonorable wipes both |
| 2026-10-16 | Status edge cases per the table under Membership |
| 2026-10-16 | Zero officers: Acting Commander (senior NCO) plus a guaranteed HQ replacement |
| 2026-10-16 | Commissions: player nominates Sgt+, costs the 2Lt Performance cost, any local officer presides |
| 2026-10-16 | Plans need periodic review at the operations table or they decay |
| 2026-10-16 | Issued items are vanilla-style defs with an "issued" marker. Items leaving other than by use cost standing |
| 2026-10-16 | Followers eating rations is an accepted leak for now |
| 2026-10-16 | Vanilla quests pay the accepter; our contracts split Performance among participants |
| 2026-10-16 | Drill/Plan bonuses use stats shared by vanilla and CE, plus CE-only extras |
| 2026-10-16 | Status is derived from the PMC title (no title means follower, otherwise the rank's track). There's no separate registry. A GameComponent keeps only discharge records, follower policies, the supply schedule and promotion notices |
| 2026-10-16 | PMC ranks use the default (no-op) award worker. A prefix on `TryUpdateTitle` blocks every PMC title change our code didn't start. This matters because vanilla `GainFavor(<0)` would otherwise auto-promote several ranks and turn followers into privates. `CanUpdateTitleOfAnyFaction` skips the PMC, and `GenerateBestowingCeremonyQuest` is also blocked for it, because `OnFavorChanged` calls it directly |
| 2026-10-16 | The "issued" marker is a comp injected at startup into every apparel, weapon and entitlement def (including CE ammo). Supply drops count only issued stock |
| 2026-10-16 | Policies switch only between the default policy and our follower variant, once per status change, so a policy the player picks by hand sticks |
| 2026-10-16 | Phase-1 capacity uses only the hard cap (`commandPoints` per officer rank: 3–7). Overstretch and acting command come in phase 3 |
| 2026-10-16 | Drill applies to every PMC rank, officers included (officers are kept busy with staff work). The need is restricted with `NeedDef.titleRequiredAny`, no patch |
| 2026-10-16 | The parade ground is formation drill at the unit colors (flagpole), not a new zone type |
| 2026-10-16 | Operation Order plans wait for phase 4, where the custom contracts they bind to arrive. Phase 2 ships Defensive Posture, Logistics and Training |
| 2026-10-16 | Planning is a new "Staff work" work type; only officers take its jobs. Each officer rank backs 1–3 plans (`planSlots`) |
| 2026-10-16 | The Drill target slider is a `Gizmo_Slider` yielded by a HediffComp on the Drill hediff, so no Pawn.GetGizmos patch is needed |
| 2026-10-16 | Drill activities simulate training: the firing range fires no projectiles, so no ammo is used under CE |
| 2026-10-16 | After any Drill gain the level holds for 24 in-game hours before it fades, so members at target don't return to drill after every lost percent |
| 2026-10-17 | Standing is the company's goodwill with the player, floored at 1 (vanilla breaks an alliance at 0). It is set to 100 only for a new game, never on load. All phase-3 tuning lives in `CommandDef PMC_Command` |
| 2026-10-17 | Acting commander: the most senior soldier at Corporal or above (Social breaks ties) while no officer is on duty. Provides 2 slots, uses none, and may preside over promotion parades only. Shown as a marker hediff |
| 2026-10-17 | Overstretch: 2 days' grace, then understrength (excess soldiers unsupplied, Drill drain x1.5, plans x0.75, -4 mood, alert). Officers with Social 12+ give +1 command point |
| 2026-10-17 | Commissions are a third flagpole ritual (the player's nomination). Candidate: Sergeant+, Intellectual 6 and Social 6, 2Lt Performance cost; presider: any real officer. Officer promotions run in the same promotion parade, but only when the presider's rank is at or above the target. A vanilla title change resets Performance, so it is set after the rank |
| 2026-10-17 | HQ personnel arrive by shuttle through XML quests (`PMC_Recruits`, auto; `PMC_ReplacementOfficer`, offered for 3 days) built on vanilla's drop-off subscript plus one C# node that sets rank. With no officer on duty the offer is guaranteed within 2–5 days; letting it lapse costs 10 standing and HQ tries again. Recruits (max 2, combat skills capped at 6) come every 10–15 days while slots are free and standing is 50+ |
| 2026-10-17 | "PMC arrivals keep their status" is enforced on `Pawn.SetFaction`: a ranked pawn joining the player keeps the rank only with the hidden `PMC_Dispatched` marker, otherwise it is removed. A hediff rather than a saved set, so discarded quest candidates leave no dangling references. Troop rewards from PMC quests need a free slot and arrive as privates |
| 2026-10-17 | HQ's own standing penalties set goodwill directly, because vanilla scales goodwill hits when goodwill sits above its natural level |
| 2026-10-17 | Promotion board (the senior officer visit): requested from a "Request promotion board" gizmo on the colors when an officer's next rank is held by nobody local; one at a time, 10-day cooldown. A colonel and 3 veterans land by shuttle after 0.5–1 day, and the colonel waits at the colors for 2 days. The board ritual is a fourth flagpole precept that is only usable while the visitor waits. The visitor takes no ritual role, because `Dialog_BeginRitual` only offers colonists. Visitor lost: −15 standing; each escort killed: −5; no board held: adjourned with no penalty |
| 2026-10-17 | Permits are an officer privilege: only officer ranks award permit points (2Lt 2, then 1 per rank) and every permit opens at an officer rank. They use vanilla permit points. No comms console needed. Seven permits on the vanilla workers (supplies, engineers, special weapons, transport, two reinforcement tiers, fire mission). Engineers are a new non-fighting `PMC_Engineer` pawn kind |
| 2026-10-17 | A member's Permits card opens on the company (postfix on the `Dialog_InfoCard` constructor) unless they hold a title in the faction vanilla picked. Losing the PMC rank drops PMC permits (in the `OnPostTitleChanged` postfix); permits aren't stored in discharge records |
| 2026-10-17 | Defend the FOB and Hold Position are C# quest roots. Both pay a Performance pool split evenly among the members on the contract's map (`QuestPart_PMCSplitPerformance`), shown in every reward option. Favor is never paid to the accepter, so any colonist may accept. The vanilla reward choice is items or goodwill. Failing after acceptance costs standing |
| 2026-10-17 | Hold Position's site belongs to a hostile faction, so the site's built-in recurring raids come from that faction. Its site part turns off the automatic detection timer, and the quest starts the raids itself when the unit arrives. Success stops the raids. The world object is removed when the quest ends |
| 2026-10-17 | Patrol and Deployment are C# quest roots, completing phase 4's contracts. Patrol records the members on each waypoint's map when it's swept and pays them. Deployment reuses vanilla's pickup subscript and lend part, tags its shuttle, and a postfix on `CompShuttle.IsAllowed` lets only members board. It pays the members who were deployed when they return |
| 2026-10-17 | Operation orders bind to an accepted company contract at the table (one menu option per contract). A contract's ground is the sites it spawns, the maps it sends raids to, and the map its pay is tied to (not its look targets, which include the home map for reward drops). The plan saves its quest, and it ends when the quest is no longer ongoing |
| 2026-10-18 | Redeployment doesn't tap the gravship API. The unit picks its transport after accepting: company shuttles or its own way. Only the deadline and the arrival (enough members on a home in the area) matter, so any DLC or mod transport works. Supersedes "gravship if Odyssey is active, PMC shuttles otherwise" |
| 2026-10-18 | Service contracts: HQ systems are dormant until the colony signs (one `ServiceContract.Signed` gate). Before signing the company is neutral, pays no Performance and has no standing floor; signing pins it as an ally at 100. Supersedes "the company is allied in every game" |
| 2026-10-18 | Colonies sign at the comms console (postfix on `FactionDialogMaker.FactionDialogFor`) or by accepting HQ's one-off offer quest (8–15 days in, no penalty for ignoring it). HQ then sends a founding 2nd Lieutenant with a minified unit colors and supply beacon. The delivery counts as the pending replacement officer. The scenario starts signed |
| 2026-10-18 | Old saves are signed if they have ranked members, the PMC scenario or an ongoing company quest; otherwise unsigned, and the old pinned alliance is reset to neutral once |
| 2026-10-18 | Scenario polish: starting pawns are a uniformed `PMC_FieldContractor` kind (via our own ScenPartDef for the kind-def pawn page, since vanilla's is Biotech-only), with starting research and a standing-orders letter. The loose rifles, vests and helmets are dropped from the starting kit, since the pawns wear them |
| 2026-10-18 | Redeployment shuttles are permit-style quest shuttles with our own wait job (vanilla's send button would fly off with no destination and lose the contents). Their arrival action founds the base where they land, lands on an existing one, or forms a caravan when settling isn't allowed. Ignoring the order costs standing, polled like the replacement officer offer |
| 2026-10-18 | Several rival companies per planet: one `FactionDef`, 2 by default and at most 5, each with its own palette color (drab green, desert khaki, urban gray, faded blue, faded red) stored in `Faction.color`. Companies are hostile to each other from generation. The colony signs with one (the employer, saved on `ServiceContract`) and inherits its enemies. Rival goodwill is capped at −100 while under contract; other inherited enemies only start hostile. Company personnel wear their company's color and issued uniforms the employer's. The scenario picks the employer at random. Supersedes "one company per game" |
| 2026-10-18 | 75% of contracts target a rival company when one exists. A `ContractTarget` scope is set only while HQ generates a contract. Our roots read it through `ContractGen.TryFindEnemy`, and a postfix on `SiteMakerHelper.TryFindRandomFactionFor` hands vanilla camp, stash and Patrol threat sites to the rival when it may own them |
| 2026-10-18 | The employer pays in company scrip instead of reward items, on every quest it gives while the colony is signed (our contracts and vanilla quests). Goodwill, Performance and troop rewards are unchanged. Supersedes "the player picks a vanilla item or goodwill reward" |
| 2026-10-18 | Scrip is the currency of all the employer's traders while signed (the Quartermaster, caravans, settlements). Other companies and every trader before signing use silver and refuse scrip. With a scrip trader, silver is no money and isn't traded |
| 2026-10-18 | The Quartermaster is a permanent orbital trade ship over every home map while signed. It sells and buys industrial to spacer weapons, armor and turrets (plus ammo with CE), holds a scrip float, restocks every 15 days, and leaves when the contract ends |
| 2026-10-18 | Fortunes of war: storyteller incidents can lose the next supply drop (the whole drop; the following one makes up the shortfall) or call the Quartermaster away for 3–8 days, and 20% of FOB, Hold Position and Patrol contracts have bad intel (enemy 1.4–1.8x the briefing, no extra pay). Each setback sends a letter with an in-world reason |
| 2026-10-19 | No company supply beacon. Drops come down at a powered orbital trade beacon, else a powered ship landing beacon (Royalty), else the unit colors (`SupplyDrops.DropPoint`). The founding kit and the scenario bring only the colors. `PMC_SupplyBeacon` stays as an unbuildable legacy def so existing saves load; it can be deleted before the first release |
| 2026-10-19 | The unit colors are a ground emitter, not a flagpole. They glow in a vivid version of the company color (an additive overlay plus an untinted white-hot core layer), pulse slowly, and light the ground within 6 cells in the same hue |
| 2026-10-19 | The obstacle course is shelved for the first release: it would be the costliest asset, and drill works without it (firing range, sparring dummy, formation at the colors). Its def stays, unbuildable and untradeable, so it can return and saves load |
| 2026-10-19 | Scrip stacks to 2,000, not 10,000, so vanilla's stack-count graphics show a range of piles (with 4 images: 1, 2–999, 1,000–1,999, 2,000). Payouts already split into stacks by the limit. No saves existed to migrate |
| 2026-10-20 | Rations get their own niche against the packaged survival meal: lighter (0.2 kg), cheaper (12), deterioration 0.1, no food-kind variants. One escalating memory (`Thought_RationFatigue`) replaces the stacking −1: each ration a stage worse (−1 to −8), each day without one a stage better |
| 2026-10-20 | Protein and vegetable nutrient bases: long-life raw cooking stock in the entitlement. Raw = "ate raw food"; cooked into a meal = −2 memory; nutrient paste is exempt (Harmony postfix) |
| 2026-10-20 | Rations leave the supply entitlement, and the Quartermaster now sells them: the scenario's 60 cover the first days without a stove, after that they come from the Quartermaster (scrip, 40–80 in stock) or the emergency supplies permit. The entitlement feeds the unit with 45 protein and 45 vegetable base per member, which the cooks turn into meals |
| 2026-10-22 | Plans become a unit-wide, research-like system. Officers at operations tables produce staff hours (a new Planning speed stat × table factor) into one pool. Plans belong to the unit; slots are the sum of officers' `planSlots`. Supersedes per-officer backing, periodic reviews and fixed plan durations |
| 2026-10-22 | Plan upkeep and draft cost both grow with the unit's headcount (members, not followers), so small units switch focus fast and large units run many plans but adapt slowly |
| 2026-10-22 | Each plan has a readiness buffer (3 days of upkeep, 5 for operation orders). Staff hours fund plans in a player-set priority order, then the single current draft. A plan at 0 readiness lapses (keeps its slot, no effect) and returns to full effect once refilled to 1 day of upkeep; it is never lost. Plans past the slot line are shelved and lapse until slots return. Plans end only by cancelling or when an operation order's contract ends |
| 2026-10-22 | One finished draft can wait in reserve and be swapped in instantly. Cancelling a draft keeps its progress until another draft starts |
| 2026-10-22 | The acting commander gives 1 plan slot and does Staff work (and may draft) |
| 2026-10-22 | New plan types: Casualty Care (tend quality, surgery success) and Morale (recreation gain via a `Need_Joy.GainJoy` prefix, since there is no pawn joy-gain stat; mood thought as fallback). Also Intelligence estimate (bad intel ×0.5, FOB warning +1 day) and Personnel Requests (recruit interval ×0.6, combat skill cap +2). Logistics is split: Logistics becomes supply-only (drop interval ×0.8, half the standing shortfall), and Field Fortification takes construction speed and success. Fire Support Coordination was considered and dropped |
| 2026-10-22 | A Unit main tab (hidden until signed) with Plans, Roster (members by rank, capacity breakdown) and Supply (next drop time, live shortfall forecast, lost drops, Quartermaster status) sub-tabs. Plans are chosen there, not at the table |
| 2026-10-22 | Phase 8 built. Plan tuning lives in `PMC_Command` (upkeep 1 + 0.2 N, draft 6 + 1.5 N, 3-day buffer, return at 1 day, acting commander 1 slot). Planning speed is base 0.7 + 0.05 per level for Intellectual and for Social, multiplied, so 6/6 gives 1.0. Staff work is offered below 75% readiness, and a running job continues until every funded buffer is full, so officers don't bounce on and off the table. Shelved plans have no effect at once (they don't wait to drain). Plans reorder with arrows or by dragging |
| 2026-10-22 | With Vanilla Apparel Expanded loaded, its one-piece military uniform replaces the issued collared shirt and pants, in the entitlement and on the starting contractors (`Compat/VanillaApparelExpanded`, loaded via LoadFolders `IfModActive`) |
| 2026-10-22 | The unit colors are company-issued only: not buildable, deconstructible or tradeable, but they can be uninstalled and reinstalled. One set per unit. Each destroyed set costs 10 standing (`penaltyColorsLost`). A unit with no set anywhere (maps, caravans, transporters) gets a new minified set by drop pod in 1–2 days (`colorsReplacementDays`), unless one turns up first |
| 2026-10-22 | Scenario starting contractors require the Violent work tag and carry only the issued rifle (a `PMC_IssuedRifle` tag patched onto `Gun_AssaultRifle`). Plain `AssaultRifle` let the price-weighted weapon generator pick the hellcat rifle. The scenario part works on pawns and kit still in the drop pods, since only quicktest drops instantly |
| 2026-10-23 | Playtest round 2. Drill is slower to build and harder to hold: 7%/h at ranges and dummies, 5%/h at the colors, drain 5/12/20% a day after a 6 h hold. Members drill through their Drill hours even when full (like Meditate), and prefer ranges and dummies over the colors. The upper Drill stages speed up Shooting and Melee learning (new per-skill learning-factor stats). The Drill hediff's melee hit offsets were in the wrong unit (0.02 instead of skill levels) and are now +1/+2/+3 |
| 2026-10-23 | Sergeants and Sergeant Majors provide 1 command point and cover their own slot. Sergeants get 1 permit point and a light mortar permit, the prerequisite for the Major's fire mission. NCO ranks grant tactical orders: Charge (Sergeant) and Hold the line (Sergeant Major), short aura buffs on a 1-day cooldown built on Core ability and hediff classes. A 2nd Lieutenant's own permit points drop from 2 to 1 (still 2 in total with the sergeant point) |
| 2026-10-23 | Reinforcement permits move up: squad at Captain, veterans at Major. They model the wider unit sending backup |
| 2026-10-23 | Lieutenants want a floored room of 12, not 16. Performance pools halved (factors 1 to 1.5, cap 20, Deployment 90 per member-day). Patrol waypoints are 2–4 tiles apart and within 6 of the base, and Hold Position is placed near the contract's own base. The Quartermaster sells steel, components, medicine, chemfuel and cloth. Rations carry optimality −60 so colonists eat real meals first |
| 2026-10-23 | Playtest round 3. The company start brings 400 scrip (not silver) and knows Microelectronics, so the Quartermaster's console and beacon are buildable. The colors work only under open sky, like a long-range scanner (`PlaceWorker_NotUnderRoof`, `canBeUsedUnderRoof` false, `CompUnitColors.CanUseNow` gates drops, the board, ceremonies, drill and the glow). The entitlement now includes about two days of field rations per member (3.5). No trader buys issued gear. Members in the full issued uniform, in the uniform color, get +3 "in company uniform". Two supply plans: Extra Rations (1.5x nutrient bases) and Storm Unit (half the rifles become SMGs and shotguns). `PMC_Recruit` is a cheap (40 power) uniform-helmet-rifle soldier in company raids, so site detection raids at the 52.5-point floor have a strategy. Empty patrol waypoints resolve on the world map (`PMC_PatrolCheckpoint`). Quest delay texts (Hold Position relief, FOB attack) gained their missing `{0}`. The ration draws at 0.8 size, and company scrip has a category icon |
| 2026-10-25 | Plans get tiers: Basic, Solid and Comprehensive, chosen by the player (draft ×1/×2/×3.5, upkeep ×1/×1.75/×3). Random-feeling quality is gone: officer skill only sets Planning speed, so better officers afford higher tiers and more officers still give more slots. Tier effects are exact numbers per tier (no lerp). Upgrades draft the cost difference while the plan stays in effect; downgrades are instant with no refund. Understrength raises plan upkeep ×1.33 instead of weakening effects. The acting commander drafts Basic only. Extra Rations folds into Logistics (Comprehensive). Intelligence and Personnel have flat costs (`unitSizeScaling` 0). Plan melee hit offsets were in the wrong unit (percent, not skill levels) and are now +1/+1.5/+2. Comprehensive extras: mental break resistance (combat plans), injury healing (Casualty Care), a mood thought (Morale) |
| 2026-10-26 | Campaigns are the unit's meta-progression (phase 9, designed). Each targets a rival company if one exists, else a hostile humanlike faction with settlements. Intel (an untradeable item from target and rival fighters, plus every company contract) is analyzed by members into a pool. The pool unlocks a five-stage track: Reconnaissance, three drawn operations, then Assault the FOB (Defend the FOB turned around). Failing a stage refunds half its intel. Winning pays an assault pool, a flat bonus to every member and standing. The war is unending: no faction is ever defeated by a campaign, and the next one prefers a different rival if there is one. Intel drops are a runtime roll gated on a signed colony, with no drop-table changes. Only officers analyze Intel. Each win issues a redeployment order (held back while Rotating Out is on offer), and the next campaign opens 2–3 days after the move. Anyone aboard leaves on Rotating Out, and campaigns past the third run the same way, each win re-offering it. Three wins offer Rotating Out, an optional ending built on `QuestNode_EndGame` |
| 2026-10-26 | Phase 9 built. Tuning lives in `PMC_Campaign` (a `CampaignDef`) and each mission's `ContractTuning`. Rival pawns carry no ranks, so "rival NCO or officer" means the pawn kinds marked with `IntelCarrierExtension` (`PMC_Veteran`, `PMC_Officer`, `PMC_Director`). Drops start at the first campaign's opening; between campaigns the last target's fighters still count. Missions are offered outside the contract pool through `Contracts.Generate` with the target forced, and outcomes are read from the quest's state, as redeployment does. A mission HQ withdraws (retargeting) ends with no outcome and refunds its full cost. The enemy FOB marker is removed while an assault is under way and comes back if it fails or lapses. Rotating Out reuses the redeployment shuttles with its own wait job; it ends once no rotation shuttle is left waiting |
| 2026-10-26 | Playtest round 4. Patrol threat waypoints no longer use vanilla's AllEnemiesDefeated, which fires on arrival at an ambush (no pawns until triggered) and never fires while dormant enemies hide in fog. A waypoint worker springs a waiting ambush an hour after arrival and sends "Swept" once no awake enemy is left. Unswept waypoint sites survive the patrol leaving their map (`Site.ShouldRemoveMapNow` postfix). The fail timer is a plain quest delay. A periodic repair counts waypoints that vanished unswept (older builds) as swept, so stuck Patrols in existing saves complete |
| 2026-10-26 | Free-time Drill stops at the target (capped at 99%) and restarts only 5% below it, so members at a 100% target no longer hop between drill buildings |
| 2026-10-26 | Campaign tracks vary: 1–3 middle stages (`middleStageCount`), never the same set as the previous campaign. `stageCosts` is the longest track; shorter tracks take the first costs and always end on the assault's. Each campaign stores its own costs (older saves rebuild theirs from the def) |
| 2026-10-26 | Corporals provide 1 command point (covering their own slot), Sergeants and Sergeant Majors 2, so the unit can grow before a second officer. The enlistment ceremony is disabled at the colors with the slot count when the unit has no free command slot |
| 2026-10-26 | Playtest round 5. Supply forecasts count issued kit carried by members off the drop maps (caravans, other maps, shuttles) toward the first drop map, which already supplies their headcount. A cooked meal counts the "company stock" memory once in food choice: vanilla scored one entry per base, so a meal with both bases ranked below raw food. Defend the FOB and Assault the FOB waves pass only when every group of the raid is gone (one lord per arrival group, all sharing the tag); older quests are repaired by a `QuestPart_PassAll` prefix. Drill break threshold −4/−8/−12 points (was −1/−2/−3). New members start at a 25% Drill target; saves keep 0.6 as the omitted-value default so members left at the old default keep it |
| 2026-10-30 | Weapons from the Quartermaster and supply stay at industrial tech (supersedes the spacer weapons of 2026-10-18; armor and turrets still reach spacer). Sniper rifles are always in stock for long range. With CE, disposable rocket launchers give anti-armor, and the sniper rifle's ammo is always in stock |
| 2026-11-01 | Letting a contract or campaign mission offer lapse costs 3 standing, so ignoring HQ isn't comfortable (supersedes "ignoring an offer costs nothing"). Redeployment orders and officer offers keep their larger penalties; the service contract offer and the rotation offer stay free |
| 2026-11-01 | Companies are neutral to the Empire by default. Old saves are repaired once on load: companies become neutral to the Empire, and a signed colony that is hostile to it returns to neutral at goodwill 0 |
| 2026-11-08 | The Quartermaster sells go-juice (8–16). With Biotech it also sells one genepack holding every hussar gene, enough to assemble a hussar xenogerm, and buys genepacks |
| 2026-12-04 | The obstacle course is out of scope. Its def, its `restFallPerHour` drill option and its docs are removed. It was unbuildable and untradeable since 2026-10-19, before any save existed, so no save holds one |
