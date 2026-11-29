# Initial Implementation Powers

**Status:** selected v1 content; all 25 effect definitions authored, gameplay tuning pending

**Date:** 2026-10-09

**Target:** First 25-Power reference-first implementation pool

## Purpose

This file contains the first concrete Power content planned for game implementation.

The first pool intentionally maximizes reuse of **Idle Superpowers** mechanics and values.

For v0.1:

- all 25 Powers have direct Idle Superpowers analogues;
- reference coefficients are reused as the prototype baseline;
- unlock order is adapted to our progression structure but stays close to the reference;
- custom Crit / Bleed / Poison Powers are intentionally postponed to the next content wave;
- multi-enemy changes are introduced only where 1v1 reference semantics are ambiguous or clearly scale with incoming enemy count.

## Reference snapshot

Primary reference pages checked on 2026-09-28:

- https://idle-superpowers.fandom.com/wiki/Powers
- https://idle-superpowers.fandom.com/wiki/Progress
- https://idle-superpowers.fandom.com/wiki/Achievements
- https://idle-superpowers.fandom.com/wiki/Builds

Reference values marked with `*` on the wiki are affected by Power Mastery in Idle Superpowers.

For the initial implementation, listed values below are the **base pre-Mastery values**.

## Multi-enemy event-scope rules

The reference game is primarily 1v1, so the following rules define how equivalent effects behave in our multi-enemy combat.

### Source-enemy rule

If an effect triggers **when the hero is hit** and affects "the enemy", it affects the enemy that caused that hit.

Examples:

- reflect damage;
- enemy Attack Speed reduction;
- enemy attacks itself.

### Primary-target rule

If an effect has no source enemy and the reference simply says "damage the enemy", it affects the hero's current primary target.

### Incoming-hit frequency

Effects triggered on getting hit initially trigger from every valid incoming hit.

This preserves reference semantics but can become much stronger against 4–6 enemies.

These Powers are explicitly marked **Normalize/Test** and should be benchmarked before balance is considered stable.

### Death-damage rule

A reference death effect that damages "the enemy" targets the current primary enemy in initial implementation v0.1.

It does **not** automatically hit all enemies.

AoE death variants can be separate future Powers.

### AoE proc rule

The first 25-Power pool does not depend on AoE attacks.

When AoE Powers are introduced later, proc rules must explicitly define whether secondary targets generate independent on-hit rolls.

Do not assume every secondary hit triggers every Power.

---

# Starting PowerDex

These three Powers are available on a fresh account.

The first Power choice presents all three.

## P001 — Giant's Might

**Reference:** Super Strength  
**Initial effect:** Strength ×10  
**Reference unlock:** Automatic  
**Our unlock:** Starting PowerDex  
**Family:** Strength / Max Damage  
**Trade-off:** None  
**Multi-enemy adjustment:** None  
**Implementation:** Simple stat multiplier

**Primary synergies:**
- Force Grip: Strength raises Max Damage, then Force Grip multiplies Max Damage.
- Executioner's Instinct: multiplicative baseline plus missing-enemy-HP scaling.
- Radiation Curse: increases the Max Damage used by death burst.

---

## P002 — Windstep

**Reference:** Super Speed  
**Initial effect:** Agility ×10  
**Reference unlock:** Automatic  
**Our unlock:** Starting PowerDex  
**Family:** Agility / Attack Speed / Evasion  
**Trade-off:** None  
**Multi-enemy adjustment:** None  
**Implementation:** Simple stat multiplier

**Primary synergies:**
- Spider Instinct: more Agility plus enemy Attack Speed/Evasion debuffs.
- Mirror Veil: Agility increases Evasion, making defensive avoidance stronger.
- Later Evasion→Damage conversions.

---

## P003 — Precision Training

**Reference:** Super Dexterity  
**Initial effect:** Dexterity ×10  
**Reference unlock:** Automatic  
**Our unlock:** Starting PowerDex  
**Family:** Dexterity / Min Damage / Accuracy  
**Trade-off:** None  
**Multi-enemy adjustment:** None  
**Implementation:** Simple stat multiplier

**Primary synergies:**
- Eagle Eye: Accuracy and Min Damage reinforce each other.
- Blood Drinker: higher reliable damage increases sustain value.
- Future Crit/Bleed extensions.

---

# First-reset unlock

## P004 — Iron Constitution

**Reference:** Super Vitality  
**Initial effect:** Vitality ×10  
**Reference unlock:** Time Travel Level 1  
**Our unlock:** First voluntary reset completed  
**Family:** Vitality / HP / Regeneration / Block  
**Trade-off:** None  
**Multi-enemy adjustment:** None  
**Implementation:** Simple stat multiplier

**Primary synergies:**
- Healing Focus.
- Calm Guard.
- Stone Form.
- Blood Drinker.

---

# World Progress unlock track

This track intentionally mirrors the early Idle Superpowers `Progress` Power sequence.

It teaches one new combat relationship at a time.

## P005 — Stormbrand

**Reference:** Electrokinesis  
**Initial effects:**
- 50% chance to ignore 50% of enemy Block.
- 20% chance to Stun the enemy for 1 second on hit.
- Stun cooldown: 1 second.

**Reference unlock:** Progress Level 2 / reach level 20  
**Our unlock:** First Location reference-equivalent level 20 milestone  
**Family:** Block Bypass / CC  
**Trade-off:** None  
**Multi-enemy adjustment:** No immediate change; proc applies to current hit target. Re-evaluate once AoE attacks exist.  
**Implementation:** OnHit + proc chance + stun cooldown + block bypass

**Primary synergies:**
- Windstep / Spider Instinct: more attacks create more proc opportunities.
- Dragon Breath: strong anti-Block package.
- Pain-Forged Strength: offensive build that can also suppress enemies.

---

## P006 — Ghost Step

**Reference:** Phasing  
**Initial effects:**
- 20% chance to directly attack after getting hit.
- Attack first at encounter start.

**Reference unlock:** Progress Level 3 / reach level 30  
**Our unlock:** First Location reference-equivalent level 30 milestone  
**Family:** Counterattack / Initiative  
**Trade-off:** None  
**Multi-enemy adjustment:** **Normalize/Test.** More enemies create more incoming-hit proc opportunities.  
**Implementation:** OnHitTaken → extra attack; encounter-start attack-charge advantage

**Primary synergies:**
- Stone Form: slower normal attacks can be supplemented by counterattacks.
- Pain-Forged Strength: incoming hits both buff Strength and can trigger an attack.
- Spike Skin / Flame Ward: reactive-build core.

---

## P007 — Flame Ward

**Reference:** Pyrokinetic  
**Initial effects:**
- 100% chance to damage the source enemy for 20% of damage when getting hit.
- 100% chance to ignore 20% of enemy Block.

**Reference unlock:** Progress Level 4 / reach level 40  
**Our unlock:** First Location reference-equivalent level 40 milestone  
**Family:** Reactive Damage / Block Bypass  
**Trade-off:** None  
**Multi-enemy adjustment:** **Normalize/Test.** Reflect effect can trigger much more often in swarm encounters.  
**Implementation:** OnHitTaken → counter damage to source enemy; passive block bypass

**Primary synergies:**
- Stone Form.
- Spike Skin.
- Ghost Step.
- Iron Constitution.

---

## P008 — Force Grip

**Reference:** Telekinesis  
**Initial effect:** Max Damage ×10  
**Reference unlock:** Progress Level 5 / reach level 50  
**Our unlock:** First Location reference-equivalent level 50 milestone  
**Family:** Max Damage  
**Trade-off:** None  
**Multi-enemy adjustment:** None  
**Implementation:** Simple derived-stat multiplier

**Primary synergies:**
- Giant's Might.
- Radiation Curse.
- Executioner's Instinct.

**Reference-known combo:** Super Strength + Telekinesis + Radiation Body is an established early reference build.

---

## P009 — Battle Insight

**Reference:** Psychometry  
**Initial effects:**
- Accuracy ×5.
- EXP Multi ×5.

**Reference unlock:** Progress Level 6 / reach level 60  
**Our unlock:** First Location reference-equivalent level 60 milestone  
**Family:** Accuracy / Progression  
**Trade-off:** None  
**Multi-enemy adjustment:** None  
**Implementation:** Stat multiplier + EXP-income multiplier

**Balance note:** EXP ×5 is intentionally copied from the reference. It accelerates spendable stat growth but does not directly advance World Progress or Power milestones.

**Primary synergies:**
- Eagle Eye.
- Precision Training.
- Any build that benefits from faster STR / VIT / AGI / DEX growth.

---

## P010 — Trickster Form

**Reference:** Shapeshifting  
**Initial effects:**
- 10% chance that an attacking enemy attacks itself instead.
- Attack first at encounter start.

**Reference unlock:** Progress Level 7 / reach level 70  
**Our unlock:** First Location reference-equivalent level 70 milestone  
**Family:** Control / Initiative  
**Trade-off:** None  
**Multi-enemy adjustment:** Source-enemy rule. Each attacking enemy resolves its own self-hit chance. **Normalize/Test** in large groups.  
**Implementation:** Incoming-attack replacement + encounter-start initiative

**Primary synergies:**
- Mirror Veil.
- Calm Guard.
- Ghost Step.

---

## P011 — Dragon Breath

**Reference:** Fire Breathing  
**Initial effect:** 50% chance to ignore 70% of enemy Block.  
**Reference unlock:** Progress Level 8 / reach level 80  
**Our unlock:** Early World Progress milestone 8  
**Family:** Block Bypass  
**Trade-off:** None  
**Multi-enemy adjustment:** None before AoE attacks are introduced.  
**Implementation:** OnHit block-bypass roll

**Primary synergies:**
- Stormbrand.
- High Attack Speed builds.
- Executioner's Instinct against durable armored enemies.

---

## P012 — Domination

**Reference:** Mind Control  
**Initial effects:**
- 30% chance that an attacking enemy attacks itself instead.
- EXP Multi ×10.

**Reference unlock:** Progress Level 9 / reach level 90  
**Our unlock:** Early World Progress milestone 9  
**Family:** Control / Progression  
**Trade-off:** None  
**Multi-enemy adjustment:** **Normalize/Test.** Independent enemies create more self-hit opportunities.  
**Implementation:** Incoming-attack replacement + XP multiplier

**Balance note:** The reference's EXP ×10 is intentionally retained. It strongly accelerates spendable stat growth but does not directly change Power-choice cadence.

**Primary synergies:**
- Trickster Form.
- Calm Guard.
- Battle Insight for extreme EXP and primary-stat acceleration.

---

## P013 — Pain-Forged Strength

**Reference:** Pain Muscles  
**Initial effect:** On getting hit, Strength ×1.1 for 5 seconds. Trigger chance: 100%.  
**Reference unlock:** Progress Level 10 / reach level 100  
**Our unlock:** Early World Progress milestone 10  
**Family:** Reactive Strength / Buff Stacking  
**Trade-off:** Requires taking hits to realize value.  
**Multi-enemy adjustment:** **High-priority Normalize/Test.** Six independent enemies can produce far more buff events than the 1v1 reference.  
**Implementation:** OnHitTaken → timed Strength multiplier

**Initial rule:** Start with the reference value and normal buff-stacking behavior. Do not pre-nerf until measured.

**Primary synergies:**
- Ghost Step.
- Stone Form.
- Giant's Might.
- Spike Skin.

---

# Stat-achievement unlocks

For the first reference-based Power set, use the Idle Superpowers achievement thresholds directly where the corresponding reference Power is achievement-gated.

These thresholds use **total / fully resolved combat stats**, matching the reference wording.

| Our achievement | Threshold | Unlock |
|---|---:|---|
| Strength Achievement I | 1,000 total Strength | P014 Executioner's Instinct / Fear Strength analogue |
| Agility Achievement I | 1,000 total Agility | P016 Spider Instinct / Spider Power analogue |
| Agility Achievement II | 10,000 total Agility | P015 Feline Grace / Cat Power analogue |
| Accuracy Achievement I | 1,000 total Accuracy | P017 Eagle Eye |
| Block Achievement I | 1,000 total Block | P018 Stone Form |
| Block Achievement II | 10,000 total Block | P019 Spiked Armor |
| Vitality Achievement I | 1,000 total Vitality | P020 Crippling Presence |
| Vitality Achievement II | 10,000 total Vitality | P021 Calm Guard |
| Regeneration Achievement III | 100,000 total Regeneration | P022 Healing Focus |
| Dexterity Achievement IV | 1,000,000 total Dexterity | P023 Blood Drinker |
| Evasion Achievement III | 100,000 total Evasion | P024 Mirror Veil |
| Damage Taken Achievement II | 10,000 cumulative damage taken | P025 Radiation Curse |

## Effects for P014–P025

These definitions complete the existing unlock table; they do not change its thresholds. Coefficients follow the community [Power list](https://idle-superpowers.fandom.com/wiki/Powers), checked 2026-10-09. Notation: AS = Attack Speed Rating, Acc = Accuracy, Ev = Evasion, Regen = Regeneration, hit = successful outgoing hit, taken = successful incoming hit. The compact table states base pre-Mastery effects.

| ID / project name | Reference | Effect |
|---|---|---|
| P014 Executioner's Instinct | Fear Strength | STR ×(1+20m), m=target's missing-HP fraction |
| P015 Feline Grace | Cat Power | AGI ×5; MaxDamage ×5 |
| P016 Spider Instinct | Spider Power | AGI ×3; hit: independent 10% AS ×0.5/1s and 10% Ev ×0.5/1s on target |
| P017 Eagle Eye | [Eagle Eyes](https://idle-superpowers.fandom.com/wiki/Eagle_Eyes) | Acc ×5; MinDamage += 0.2×Acc |
| P018 Stone Form | Stone Body | STR ×2; Block ×5; AS ×0.5; Ev ×0.5; Regen ×0.25 |
| P019 Spiked Armor | Spike Skin | taken: 50% reflect 0.5×damage |
| P020 Crippling Presence | Cockroach Power | Acc ×3; VIT ×0.5; hit: 50% target VIT ×0.75/3s |
| P021 Calm Guard | Calming | VIT ×2; taken: 50% source AS ×0.5/1s |
| P022 Healing Focus | Healing | VIT ×5; Regen ×10; MinDamage ×0.5; MaxDamage ×0.5 |
| P023 Blood Drinker | [Matter Ingestion](https://idle-superpowers.fandom.com/wiki/Matter_Ingestion) | VIT ×5; Regen ×2; hit: 25% heal 0.1×damage |
| P024 Mirror Veil | Illusion Creation | Ev ×5; 10% incoming self-attack redirect |
| P025 Radiation Curse | [Radiation Body](https://idle-superpowers.fandom.com/wiki/Radiation_Body) | Regen ×0.2; reflect 0.5×damage; ignore 50% Block; death: 2×MaxDamage burst |

### Project event and stat semantics

The following are explicit project adaptations, not claims about hidden reference implementation:

- All passive effects apply only while owned in the current run. Unlocking a Power alone supplies no effect. Carrying it through reset restores ordinary ownership.
- P014 observes the current primary living target's committed `clamp(1-HP/MaxHP,0,1)`. Recompute on primary-target changes and that target's HP/MaxHP changes, before the next action snapshot. No living target means factor 1. A full-health target gives ×1, half health ×11; the factor approaches ×21 as its HP approaches zero. The damage that changed HP is not recalculated retroactively.
- AS multipliers affect the rating before the existing logarithmic attacks-per-second conversion. Existing positive stat floors and clock rescaling apply; a debuff never creates negative attack intervals.
- P017 uses fully resolved Accuracy as a one-way conversion into MinDamage before the receiving stat's multipliers. P014's primary-stat multiplier and all other passives use the existing stat-dependency graph. No circular dependency is introduced.
- Timed debuffs create independent multiplicative instances, with separately saved expiries. P016 makes two independent rolls in table order; neither success requires the other. P020 recomputes the enemy's derived stats. On any live change to enemy MaxHP, current HP stays the same unless it exceeds the new cap; expiry does not restore HP. The stat change is not a damage/heal event.
- OnHit/OnHitTaken use the existing committed action's eligible event, including a connected hit that is fatal. Misses do not proc them. Reactive-origin actions remain excluded from generic recursive reactions. Counterattacks and redirected hits keep their existing origin/eligibility policy; these definitions add no exception that starts another reflect/counter chain.
- The damage basis is `ResolvedDamage`, before HP clamping, under the existing combat contract. P019/P025 reflect to the incoming source actor. Reflected packets go through that recipient's normal mitigation once and use Reactive origin. P025's reflect and Block bypass have 100% proc chance; compose bypass/redirect with other Powers by existing ascending-ID rules.
- P023 restores `0.1*ResolvedDamage` only on its successful proc, capped at missing HP; it cannot revive a downed hero. It is the Matter Ingestion analogue matching the existing DEX threshold, not a switch to the differently unlocked Vampiristic Power.
- P025 fires only if death remains after prevention. Capture resolved MaxDamage before death clears temporary hero buffs. Deal one `2*MaxDamage` packet to the current primary living enemy, subject to ordinary mitigation and the hero's applicable bypass effects. No attack hit/crit reroll, OnHit proc, AoE, recursive reflection or Overkill chain starts from this death packet. Normal enemy death/reward handling still applies.

Runtime activation must include these definitions for the complete 25-Power version. This documentation change does not claim that all required effect handlers or content assets already exist.

### Measurement semantics

Stat achievements observe the highest **fully resolved value actually reached** by the player.

Eligible sources include:

- purchased primary stats;
- Powers;
- gear;
- temporary buffs/stacks.

The unlock check runs after the action/stat transition that produced the value is committed.

Unlocks are permanent account progress.

A newly unlocked Power does not mutate an already-generated Power offer; it enters eligibility for future offers or unresolved pending credits.

### Power-choice offer rule

Each Power-choice event grants exactly one Power. A normal offer presents three distinct eligible, unowned Powers sampled without replacement using their authored weights. Current first-Location calibration assigns equal weight `1` to every Power, so the draw is uniform. Balance can change each weight without changing the selection algorithm; weight `0` excludes that Power from normal offers. If only one or two positive-weight eligible Powers remain, show all remaining candidates. A fixed offer, including the first choice among P001–P003, shows its authored options after excluding owned Powers. An offer is saved once generated and does not reroll when the UI reopens or balance changes during that run.

Selected v1, 2026-10-09: carried Powers follow ordinary ownership rules and are excluded from the pool; milestone grants otherwise remain unchanged. An empty credit remains non-blocking. The [reset formula specification](../Economy/03_Reset_Formulas_and_Forecast.md) selects earliest-actionable queue handling so an exhausted fixed credit cannot block later eligible choices, and normal offer expansion up to seven through Choosable Powers. The current three-option runtime baseline is unchanged by this documentation edit.

For cumulative Damage Taken achievements, count `ResolvedDamage` from successful incoming damage actions, consistent with the project-wide generic “damage” basis. Fatal prevention may change the final HP state without erasing the resolved hit amount.

Reference note: the public wiki directly confirms the thresholds for Strong/Fast/Healthy/Blocky/Mr/Healer/Accurate/Ouch and the matching Power unlocks. Evasion Achievement III follows the reference `Miss Level 3` unlock for Illusion Creation and the same ×10-per-level achievement progression pattern.

# Initial unlock sequence

The first Location is normalized to the Idle Superpowers original-timeline progression from levels 1–70.

| Phase | Newly available Powers | Approx. total PowerDex |
|---|---|---:|
| Fresh account | P001–P003 eligible for first choice | 3 |
| Reference-equivalent level 20 | P005 Stormbrand unlocks | 4 |
| Reference-equivalent level 30 | P006 Ghost Step unlocks + special first-run Power choice | 5 |
| Reference-equivalent level 40 | P007 Flame Ward unlocks | 6 |
| Reference-equivalent level 50 | P008 Force Grip unlocks + normal Power choice | 7 |
| Reference-equivalent level 60 | P009 Battle Insight unlocks | 8 |
| Reference-equivalent level 70 / first Location Boss | P010 Trickster Form unlocks | 9 |
| First reset | P004 Iron Constitution unlocks | 10 |
| Following progression | P011–P013 and achievement Powers enter over time | 11+ |

The exact display names of the progression milestones can differ from the reference, but the early cadence is intentionally inherited.

# First implementation build clusters

These are not formal classes. They are useful test clusters.

## Max Damage / Burst

Core:
- Giant's Might
- Force Grip
- Executioner's Instinct

Support:
- Dragon Breath
- Stormbrand
- Feline Grace

Question to test:

Can this build delete bosses but struggle with repeated group pressure?

## Reactive Tank

Core:
- Stone Form
- Spiked Armor
- Flame Ward

Support:
- Ghost Step
- Pain-Forged Strength
- Calm Guard

Question to test:

Does having more enemies create an interesting strength for this build without making swarm encounters trivial?

## Accuracy / Min Damage Sustain

Core:
- Precision Training
- Eagle Eye
- Blood Drinker

Support:
- Battle Insight
- Crippling Presence

Question to test:

Can high reliability + sustain compete with Max Damage burst?

## Control / Avoidance

Core:
- Windstep
- Mirror Veil
- Trickster Form

Support:
- Domination
- Spider Instinct

Question to test:

Can control reduce incoming pressure without creating permanent enemy lockout?

## Death / Revive

Core:
- Radiation Curse
- Force Grip
- Giant's Might

Support:
- Ghost Step

Question to test:

Does the reference death build survive adaptation to a multi-enemy encounter model?

# Known high-risk balance ports

These should be implemented at reference values first, then measured.

## Incoming-hit triggers

Highest risk:

- Ghost Step
- Flame Ward
- Pain-Forged Strength
- Spiked Armor
- Calm Guard
- Radiation Curse

Reason:

Several enemies can independently attack the hero, increasing trigger frequency beyond the 1v1 reference.

## EXP multipliers

Reference values:

- Battle Insight: EXP ×5
- Domination: EXP ×10

These behave close to the reference because EXP is spent on primary stats rather than used as a Power-progress bar.

They can still dramatically increase combat growth and therefore indirectly accelerate world pushing.

Keep the reference values first and calibrate only after the first Location economy is playable.

## Control

Highest risk:

- Stormbrand
- Trickster Form
- Domination
- Mirror Veil

Reason:

Independent enemies change the value of stun and self-attack effects.

The design goal is useful crowd control, not permanent shutdown.

# Explicitly postponed from v0.1

The following are intentionally excluded from this first reference-first pool:

- Crit-specific Powers
- Bleed
- Poison
- AoE / Chain / Explosion
- Gold/resource scaling
- Powers that themselves manipulate carryover (the separate Portable Powers reset upgrade is included in v1)
- Power-manipulation Powers
- advanced Death/Revive chains
- Rotation-style weird Powers

These are the next expansion layer after the 25 reference-based Powers are implemented.

# Implementation data requirements

Each Power should ultimately be represented using reusable data where possible.

Minimum fields:

- id
- name
- referenceId
- unlockCondition
- triggers
- conditions
- effects
- targets
- procChance
- cooldown
- duration
- stackRule
- masteryEligibleFields
- tags
- multiEnemyPolicy

The goal is for most of the 25 Powers above to require no unique custom combat code.


# Winter event powers

| Runtime ID | Unlock | Build effect |
|---|---|---|
| `event.winter.power.ice-shield` | Winter boss 3 | Vitality ×2. Damage to HP or a barrier gives a 10% chance to halve the attacker's attack rate for 3 seconds. A second application refreshes the same timer. |
| `event.winter.power.scorching-barrier` | Winter boss 7 | Evasion rating ×0.5, Strength ×2, Vitality ×3. Barrier damage gives a 10% chance to suppress one of the attacker's available triggered abilities for 3 seconds. If all eligible abilities are blocked, refresh the earliest remaining lock. |

The rewards unlock the powers in PowerDex. Their standard offer weight is 1 after unlock. Winter and Endless boss rolls exclude both powers. Artwork is imported from the archive's 400 × 400 Unity variants. Both powers have EN and RU strings. See [winter integration](../Technical/ChristmasEventUI/ContentIntegration.md) for save compatibility and the rewards ledger.
