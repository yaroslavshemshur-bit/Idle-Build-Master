# Idle Superpowers — screenshot evidence, 2026-10-08

**Status:** Reference observations, not new project rules.
**Source:** 34 owner-supplied Android screenshots in `MAterials/Screenshots/`.
**Version:** Not visible in this batch. The earlier separately supplied save reported 1.3.2; that does not prove the version of these captures.

The values below are an existing account's displayed state. They are not initial values, upgrade levels, complete price curves or guaranteed final caps unless explicitly shown as such. Static screenshots do not establish click behavior, auto-claim, pause behavior, transaction order or RNG independence.

## Supplementary wiki lookup — 2026-10-08

The owner requested an achievement lookup before supplying more screenshots. Search returned the [achievement index](https://idle-superpowers.fandom.com/wiki/Achievements), individual [Ouch](https://idle-superpowers.fandom.com/wiki/Ouch), [Strong](https://idle-superpowers.fandom.com/wiki/Strong), [Progress](https://idle-superpowers.fandom.com/wiki/Progress) and [Speedrun](https://idle-superpowers.fandom.com/wiki/Speedrun) tables. This is enough to author an initial Collection set; more screenshots are not currently required for that task. Some direct Fandom page requests failed, while indexed page text remained available.

The [Time Energy Upgrades table](https://idle-superpowers.fandom.com/wiki/Time_Energy_Upgrades) also lists price ratios, including x100,000 for Portable Powers. Use these as community evidence, not verified current executable data. Achievement tables contain omissions and suspicious rows (for example the Progress jump at tier 11), so they do not establish one universal reward formula or complete stacking semantics. [Starter Collections](../Content/Collections.md) states our own unambiguous initial reward math; [Reset Calibration](../Economy/02_Reset_Calibration.md) labels its formulas as proposals.

## Reset and permanent upgrades

S11 explains that Time Travel resets stats, items and Powers, keeps achievements, and awards Time Energy based on the reached level. Retention upgrades qualify the generic reset wording.

- Balance shown: 627.82 Sx Time Energy.
- Immediate reset reward shown: +11.15 T.
- Do not confuse stored currency with the prospective reward.
- Purchase quantities: 1 / 10 / 100 / Max.
- A distinct Reset Upgrades button costs 1 Gem. Its existence is confirmed; refund amount and reset consequences are not shown.
- Travel back in Time remains visible in the screenshots at different scroll positions.
- Time Travel and Season appear as subtabs; Season contents are not captured.

| Upgrade | Directly observed role | Current displayed value | Displayed next 1x cost | Evidence |
|---|---|---:|---:|---|
| Exp Multi | Multiply EXP gain | x116 | 17.8 Sx | S11–S12 |
| Gold Multi | Multiply Gold gain | x117 | 26.7 Sx | S12 |
| Chooseable Powers | Increase offered Power options | 0; button says Max | — | S12 |
| Portable Powers | Increase number of Powers taken through Time Travel | 5 | 100 Oc | S12 |
| Restock Interval | Reduce time between free shop restocks | 0.03 | 147.57 Sx | S12 |
| Passive Income | Grant Gold every 10 seconds | 27.92 T | 73.79 Sx | S13 |
| Strength Multi | Multiply the value of the Strength purchase | x27 | 7.45 Sx | S13 |
| Vitality Multi | Multiply the value of the Vitality purchase | x30 | 931.32 Sx | S13 |
| Agility Multi | Multiply the value of the Agility purchase | x30 | 931.32 Sx | S13 |
| Dexterity Multi | Multiply the value of the Dexterity purchase | Cut off | Cut off | S13 |
| Restock Cost | Reduce shop restock cost | 0.05 | 28.82 Sx | S14 |
| Sublevels | Reduce enemies required per level | 1; button says Max | — | S14 |
| Overkill | Pass a percentage of excess hit damage to the next enemy | ~0.077 (7.71%) | 2.5 Sp | S14 |
| Overkill Limit | Maximum levels traversed by Overkill | 4 | 400 Sx | S14 |
| Portable Equip | Chance to carry equipment through Time Travel | 74.58% | 1 Sp | S15 |
| Death Regeneration | Multiply regeneration while dead | 20.48 k | 1 Sp | S15 |
| Equip Level | Increase level of buyable equipment | 50 | 320 Sx | S15 |
| Equip Price | Decrease buyable equipment price exponentially | 1.0194 | 400 Sx | S15 |
| Agility Amplifier | Tooltip relates multiplier to Agility purchase level via a power expression | 1.028 | 6.25 Sp | S16 |

S12's Chooseable Powers value is anomalous: 0 with Max is not evidence that the normal maximum is zero. S17 shows an active Daily Challenge; its displayed restrictions do not explain this anomaly. Do not infer a cause without checking another state.

The retention tooltip confirms probability-based equipment carryover. It does not, by itself, establish whether rolls are independent per item, whether inventory is included, the cap, or the probability growth curve. The prior Steam report supports per-item rolls, but those extra details remain untested. Protected gear slots in our design remain an alternative, not a directly observed reference mechanic.

S16 shows five checked Powers, with 0 Remaining:
Acid Generation, Perfect Aim, Undying, Cyclone Spinning, Music Waves.
Owner clarification, 2026-10-08: five is already-purchased account progression. Portable Powers is a reset upgrade; this screenshot does not establish its initial capacity or maximum. See [Reset & Permanent Upgrades](../GameDesign/08_Prestige.md).
S29–S34 later show the same five Powers active against early enemies. This is consistent with carryover after a reset, but the reset action/confirmation is absent from the batch.

## Achievements as the Collection reward reference

S03–S05 show:
- a repeatable tier track with a level counter;
- a measured condition, current progress and next threshold;
- the next reward visible on the overview;
- a detail window listing completed, next and future tiers;
- ranges collapsed into summary rows for long tracks;
- permanent multiplier rewards, Power unlocks at selected tiers, and Gems.

Examples directly visible:
- Ouch: total incoming damage; first tier requires 1,000 and awards EXP Multi x1.01, Poison Tears unlock and 1 Gem.
- Ouch tier 2: 10,000 total damage, EXP Multi x1.02, Radiation Body and 1 Gem.
- Ouch tiers 1–10 have x10 thresholds from 1,000 through 1 T, each with a named Power unlock.
- Ouch next tier 74: threshold 1e76, EXP Multi x2.09 and 1 Gem.
- Flash: reaching level 501 within successively shorter times; tier 30 shows 44.18 seconds, Time Energy Multi x3.24, Berserk unlock and 1 Gem.
- Flash next tier 37: 18.06 seconds, Time Energy Multi x4.27 and 1 Gem.
- Progress: highest reached level 1,952, next threshold 1,960; next EXP Multi x7.03 and 1 Gem.
- Wealthy affects Gold Multi; speed achievements affect Time Energy Multi. Rewards are not universally EXP.

**Inference to test:** displayed Ouch multipliers fit rounding `1.01^tier` (tier 74 -> 2.09); Flash fits `1.04^tier` (tier 37 -> 4.27); Progress next tier 196 fits `1.01^196 -> 7.03`. This is a candidate formula for each displayed tier's reward, not proof of the complete aggregate stacking formula. Do not silently extrapolate our earlier linear-looking early-tier table into late game.

For our Collections, the approved analogy is counter -> tier -> permanent reward / selected unlock. These images do not decide our resource counters, duplicate-unique handling, thresholds, currency rewards or claim rules. Do not introduce Gems or the original achievement categories merely because they appear here.

## Combat formulas and misleading tooltip text

| Observation | Evidence | Interpretation |
|---|---|---|
| Max Damage includes Strength x2 plus Min Damage; current Power adds another term | S29 | Supports the existing base relationship; Power terms must remain visible separately |
| Attack Speed rating = 1 + Agility/100 | S30: Agility 45, rating 1.45 | Directly shown |
| Tooltip says attacks/sec = log2(attack speed), but list shows 1.54/s for rating 1.45 | S30 | log2(1.45) is ~0.54; log2(2 x 1.45) is ~1.54. The numeric display supports our existing conversion; tooltip omits the factor 2 |
| Block = Strength/10 + Vitality/2 | S31 | Directly shown |
| Tooltip labels 100/(Block+100) as reduction, while high Block shows 99.99% reduction | S31 | This expression is the remaining damage fraction. Our existing distinction between damage multiplier and reduction should be preserved |
| Accuracy = (100 + Dexterity) with a separate Perfect Aim x100 contribution | S32 | Breakdown visibly separates additive and multiplicative sources |
| Accuracy tooltip shows Accuracy / enemy Evasion | S32 | Base ratio shown; clamp and Power overrides are not fully specified |
| Hero displays 96% hit chance while Perfect Aim is active | S29–S34 | Do not use this to infer a universal 96% cap or discard our base 95% cap; inspect Power rules first |
| Evasion = 100 + Agility; evade ratio described as 1 - enemy Accuracy / Evasion | S33 | Base relationship shown |
| Regen = 1 + Vitality/10 | S34 | Directly shown |

S17 exposes active challenge penalties (Dexterity x0.01, Evasion x0.01, Block zero). S01/S02 are therefore not a clean baseline for inferring unmodified stat coefficients from final values. Full Max Health and Min Damage tooltips were not supplied.

## Screen and element inventory

The screenshots consistently preserve an upper combat region above a scrollable development panel and a bottom navigation bar. Approximate proportions are observations of this device, not locked layout dimensions.

| Surface | Visible elements / information | Evidence |
|---|---|---|
| Shared combat shell | EXP, Gold, Gems; Powers/achievement/shop/settings icons; hero/enemy names, health bars, attack progress bars, Power icons, buff summaries, sprites and combat numbers | S01–S02, S09–S22, S29–S34 |
| Progress strip | Stage number / Boss label, previous/next arrows, advance and pause-like controls | S02, S09–S22 |
| Bottom navigation | Upgrades, Equipment, Story, Time Travel, Blood, Bonus; selected-tab color and notification badges | Most screenshots |
| Upgrades | Quantity selector; four stat-purchase cards with description, value, cost and currency; derived-stat list; More stats; current Powers | S01–S02, S29–S34 |
| Stat breakdown dialog | Stat description, contributing sources, additions/multipliers, total, OK | S01, S29–S34 |
| Equipment | Six equipped slots; item detail; Skins; filter; shop settings; upgrade shop / Max; free-restock state; normal and rarity restock; item rows with name, level, slot, rarity, attributes and Buy | S07, S09 |
| Enemy Stats modal | Equipment, primary/derived stats, named Powers, buffs with duration and stack count | S08 |
| Story | Narrative body plus level-gated action | S10 |
| Time Travel | Reset explanation, balance, purchase quantity, Reset Upgrades, upgrade cards, Portable Power checkboxes, current Challenge, persistent reset-reward action, subtabs | S11–S17 |
| Achievements modal | Scrollable tier tracks, progress bars, next reward, detail arrows; nested tier detail window | S03–S05 |
| Challenges modal | Explanation, aggregate multiplier; challenge cards with restrictions, records, individual multiplier, unlock requirement where still locked, Choose | S23–S28 |
| Blood | Explanation, blood per enemy, balance, conversion progress, Run toggle, purchase quantity, upgrades and locked subtab | S18–S19 |
| Bonus | Daily reward action, possible rewards and chances, streak/multiplier, Gem Shop | S20–S22 |
| Bonus Shop modal | Restore Purchases, paid packs and listed benefits/prices | S06 |

For our next UI iteration:
- This supports the already-approved combat-above-panels direction; it does not require copying all six reference tabs.
- Preserve readable source breakdowns for stats and a reset-reward preview.
- Collection overview/detail can use the achievement track pattern.
- Our drop/inventory gear system needs its own panel adaptation; the reference shop is not authorization to add a shop.
- Screenshots show heavy combat-number overlap. Aggregating or reducing that visual noise is a presentation proposal, not a balance change.
- Modal pause behavior, reset confirmation flow, fresh Power-choice screen and item-comparison interaction are not established by this batch.

## Deferred systems captured for reference only

Challenges (S23) explicitly unlock Time Travel upgrades at specified levels and multiply Time Energy based on each challenge's highest level; individual challenge multipliers multiply together. Visible locked rewards include Strength Amplifier at Mimicry 1201, Dexterity Amplifier at Annoying 1401, Vitality Amplifier at Among the Gods 1601 (S27–S28). This strengthens the need for a replacement unlock route while our Challenges are deferred; it does not approve that route.

Blood (S18–S19) is a persistent resource/conversion system, not a Bleed damage status:
- enemy blood is collected after level 1700;
- conversion creates Powers; Blood and its upgrades survive Time Travel;
- the device only operates after level 1700;
- displayed upgrades include Speed, Potency, Potency Cap and Greater Overkill Limit.
Its presence in the reference does not add it to the current project scope.

Gem upgrades (S21–S22) include an 8-hour currently upgraded offline cap, rarity restocks, Auto Story and permanent stat multipliers. These stat multipliers say x1.5 per level and are distinct from Time Energy upgrades that multiply the value of stat purchases. Our approved 6-hour offline baseline remains unchanged.

## Remaining evidence gaps / project decisions

1. Exact reset-reward function, all modifiers and reached-level semantics.
2. Initial costs, level-by-level price/effect progression, limits and unlocks. One account snapshot is insufficient.
3. Normal Choosable Powers state without the current anomaly.
4. Equipment retention eligibility, roll granularity and chance curve. Owner has now selected chance-based run-gear retention; protected slots are superseded.
5. Alternative unlock route for included reset upgrades while Challenges are deferred.
6. Overkill adaptation to simultaneous enemies, encounters, milestones and required bosses.
7. Collection counters/rewards and the unresolved Crit/DoT/control proposals.
8. Power-choice, reset-confirmation, item comparison and offline-return UI; app version identifier.

## Source index

All 34 files were visually inspected. IDs are local evidence references used above.

| ID | Screenshot | Contents |
|---|---|---|
| S01 | [16_47_16_445](../../MAterials/Screenshots/Screenshot_2026_10_08_16_47_16_445_com_lutsgames_IdleSuperpowers.jpg) | Vitality contribution breakdown |
| S02 | [16_48_59_998](../../MAterials/Screenshots/Screenshot_2026_10_08_16_48_59_998_com_lutsgames_IdleSuperpowers.jpg) | Upgrades: bulk purchase, primary stats |
| S03 | [16_49_32_493](../../MAterials/Screenshots/Screenshot_2026_10_08_16_49_32_493_com_lutsgames_IdleSuperpowers.jpg) | Achievements: Ouch detail and reward tiers |
| S04 | [16_49_40_878](../../MAterials/Screenshots/Screenshot_2026_10_08_16_49_40_878_com_lutsgames_IdleSuperpowers.jpg) | Achievements: Flash detail |
| S05 | [16_49_46_247](../../MAterials/Screenshots/Screenshot_2026_10_08_16_49_46_247_com_lutsgames_IdleSuperpowers.jpg) | Achievements list and next rewards |
| S06 | [16_49_55_003](../../MAterials/Screenshots/Screenshot_2026_10_08_16_49_55_003_com_lutsgames_IdleSuperpowers.jpg) | Bonus Shop: paid packs |
| S07 | [16_50_24_886](../../MAterials/Screenshots/Screenshot_2026_10_08_16_50_24_886_com_lutsgames_IdleSuperpowers.jpg) | Equipment and item tooltip (captured small) |
| S08 | [16_50_27_471](../../MAterials/Screenshots/Screenshot_2026_10_08_16_50_27_471_com_lutsgames_IdleSuperpowers.jpg) | Enemy Stats: equipment, stats, Powers, buffs |
| S09 | [16_50_37_639](../../MAterials/Screenshots/Screenshot_2026_10_08_16_50_37_639_com_lutsgames_IdleSuperpowers.jpg) | Equipment: slots, shop, filter, restock |
| S10 | [16_50_42_405](../../MAterials/Screenshots/Screenshot_2026_10_08_16_50_42_405_com_lutsgames_IdleSuperpowers.jpg) | Story: current text and level-501 gate |
| S11 | [16_50_50_499](../../MAterials/Screenshots/Screenshot_2026_10_08_16_50_50_499_com_lutsgames_IdleSuperpowers.jpg) | Time Travel: explanation, balance, purchase amount, reset-upgrades button |
| S12 | [16_50_55_551](../../MAterials/Screenshots/Screenshot_2026_10_08_16_50_55_551_com_lutsgames_IdleSuperpowers.jpg) | Time upgrades: EXP, Gold, Choosable/Portable Powers, Restock Interval |
| S13 | [16_51_04_626](../../MAterials/Screenshots/Screenshot_2026_10_08_16_51_04_626_com_lutsgames_IdleSuperpowers.jpg) | Time upgrades: Passive Income and stat-purchase multipliers |
| S14 | [16_51_09_367](../../MAterials/Screenshots/Screenshot_2026_10_08_16_51_09_367_com_lutsgames_IdleSuperpowers.jpg) | Time upgrades: Restock Cost, Sublevels, Overkill, Overkill Limit |
| S15 | [16_51_12_754](../../MAterials/Screenshots/Screenshot_2026_10_08_16_51_12_754_com_lutsgames_IdleSuperpowers.jpg) | Time upgrades: Portable Equip, Death Regeneration, Equip Level/Price |
| S16 | [16_51_17_318](../../MAterials/Screenshots/Screenshot_2026_10_08_16_51_17_318_com_lutsgames_IdleSuperpowers.jpg) | Agility Amplifier and five selected Portable Powers |
| S17 | [16_51_21_654](../../MAterials/Screenshots/Screenshot_2026_10_08_16_51_21_654_com_lutsgames_IdleSuperpowers.jpg) | Active daily Challenge restrictions and abort action |
| S18 | [16_51_28_957](../../MAterials/Screenshots/Screenshot_2026_10_08_16_51_28_957_com_lutsgames_IdleSuperpowers.jpg) | Blood: explanation, balance, progress and Run toggle |
| S19 | [16_51_32_728](../../MAterials/Screenshots/Screenshot_2026_10_08_16_51_32_728_com_lutsgames_IdleSuperpowers.jpg) | Blood upgrades |
| S20 | [16_51_41_961](../../MAterials/Screenshots/Screenshot_2026_10_08_16_51_41_961_com_lutsgames_IdleSuperpowers.jpg) | Bonus: daily reward, reward probabilities, streak |
| S21 | [16_51_45_157](../../MAterials/Screenshots/Screenshot_2026_10_08_16_51_45_157_com_lutsgames_IdleSuperpowers.jpg) | Gem Shop: appearance, offline cap, restocks, Auto Story |
| S22 | [16_51_48_995](../../MAterials/Screenshots/Screenshot_2026_10_08_16_51_48_995_com_lutsgames_IdleSuperpowers.jpg) | Gem Shop: stat multipliers, Instant Time Energy |
| S23 | [16_52_27_845](../../MAterials/Screenshots/Screenshot_2026_10_08_16_52_27_845_com_lutsgames_IdleSuperpowers.jpg) | Challenges: explanation, multiplier, Daily, Naked Guy, Fat |
| S24 | [16_52_32_272](../../MAterials/Screenshots/Screenshot_2026_10_08_16_52_32_272_com_lutsgames_IdleSuperpowers.jpg) | Challenges: Yolo, Fragile, Unpredictable, Rich Guy |
| S25 | [16_52_35_400](../../MAterials/Screenshots/Screenshot_2026_10_08_16_52_35_400_com_lutsgames_IdleSuperpowers.jpg) | Challenges: Just Some Guy, Dice, Unpopular |
| S26 | [16_52_38_890](../../MAterials/Screenshots/Screenshot_2026_10_08_16_52_38_890_com_lutsgames_IdleSuperpowers.jpg) | Challenges: Decay, Paralyzed, Pacifist, Zombies |
| S27 | [16_52_41_775](../../MAterials/Screenshots/Screenshot_2026_10_08_16_52_41_775_com_lutsgames_IdleSuperpowers.jpg) | Challenges: Dumb, Mimicry, Annoying |
| S28 | [16_52_46_930](../../MAterials/Screenshots/Screenshot_2026_10_08_16_52_46_930_com_lutsgames_IdleSuperpowers.jpg) | Challenges: later Amplifier unlock thresholds |
| S29 | [16_57_10_750](../../MAterials/Screenshots/Screenshot_2026_10_08_16_57_10_750_com_lutsgames_IdleSuperpowers.jpg) | Max Damage breakdown and five active Powers |
| S30 | [16_57_19_191](../../MAterials/Screenshots/Screenshot_2026_10_08_16_57_19_191_com_lutsgames_IdleSuperpowers.jpg) | Attack Speed tooltip versus displayed attacks/sec |
| S31 | [16_57_24_142](../../MAterials/Screenshots/Screenshot_2026_10_08_16_57_24_142_com_lutsgames_IdleSuperpowers.jpg) | Block tooltip and reduction percentage |
| S32 | [16_57_26_825](../../MAterials/Screenshots/Screenshot_2026_10_08_16_57_26_825_com_lutsgames_IdleSuperpowers.jpg) | Accuracy tooltip with Perfect Aim |
| S33 | [16_57_29_318](../../MAterials/Screenshots/Screenshot_2026_10_08_16_57_29_318_com_lutsgames_IdleSuperpowers.jpg) | Evasion tooltip |
| S34 | [16_57_31_745](../../MAterials/Screenshots/Screenshot_2026_10_08_16_57_31_745_com_lutsgames_IdleSuperpowers.jpg) | Regeneration tooltip |

