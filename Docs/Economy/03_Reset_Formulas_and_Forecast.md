# Reset formulas and balance forecast

**Status:** selected initial v1 reset-balance specification, 2026-10-09. Under the owner's delegation to finish outstanding rules, [World and First Version](../GameDesign/06_World_and_First_Version.md) adopts the complete v0.2 numerical proposal below. Rules are settled for implementation; tuning is not validated Unity balance. Supersedes unresolved numerical placeholders in [initial calibration](02_Reset_Calibration.md).

## Scope and evidence

This covers the first complete-loop reset economy: payout, all included reset-upgrade families, gear retention, ordinary-battle compression, Overkill, and carryover/offer integration. It does not invent Crit, DoT, deferred item-system effects, shops, premium currencies, Blood or Challenges.

Reference price ratios and upgrade families were checked against the community [Time Energy Upgrades](https://idle-superpowers.fandom.com/wiki/Time_Energy_Upgrades) table on 2026-10-09. The owner screenshots remain evidence for account values. Community tables do not establish exact current source-code behavior; proposed base prices, gates, caps and adaptations below are ours. The screenshot's 74.58% closely matches `1-0.9^13`, which supports a retention-curve candidate, not proof of its implementation.

## Definitions and reward

- `n` = purchased level of a particular permanent upgrade, starting at zero. A price at n buys level n+1.
- `N_s` = number of EXP purchases of stat s in the current run, before reset-upgrade multipliers. Existing price of the kth stat purchase stays `k^2`.
- `D` = highest credited depth in this run; `D_account` is the separate lifetime record. Do not reward an uncompleted selected destination.
- `C_boss` = persistent multiplier from the authored Boss Collection. Base value 1.

Let F be the furthest credited fight from 1–2 through 1–7 (0–60).

```
Reward = 0                                            if D < 50 and F = 0
Reward = floor((1 + floor(9 * (F - 1) / 59)) * C_boss) if D < 50 and F > 0
Reward = floor(10 * 10^((D-50)/50) * C_boss)           for the regular depth curve
```

Reset first becomes available after 1–7 is complete and stays accessible. The projected reward starts at 1 point after the first clear of 1–2. The remaining nine points are distributed across the 59 fights through the end of 1–7, so each increase is one point after six or seven fights. Completing 1–7 raises it to 10 points before the first fight of 1–8. At depth 50 and above the regular curve applies. The wallet receives the projected reward when the player resets.

Keep first-Location `D=floor(1+69*P/100)`. The selected small-world calibration uses `D=70*(locationIndex-1)+floor(1+69*P/100)`. Its Bosses sit at 70,140,210,280 and must be cleared to enter the next Location. Record D only after credited progress, not merely entering a Location. [Locations 2–4](../Content/Locations_02_04.md) now supply authored continuation data; this does not claim Unity asset implementation. Higher extrapolated depths in the historical forecast remain outside the authored world.

Read the reward multiplier before resetting, then commit reward, item rolls, carried Powers and new run together. No replay of the previous payout or item lottery on reload. Currency already owned persists.

## All included permanent upgrades

Round each currency price up separately. Bulk purchase sums sequential prices and stops at balance/cap; applying a multiplier to the first price is incorrect. Table effects are total effects at level n, not repeated grants to multiply into previous state.

| Upgrade | Price for next level | Total effect at n | Cap |
|---|---|---|---|
| EXP Multi | `ceil(10 * 1.5^n)` | `1.5^n` EXP income | None in this design |
| STR/VIT/AGI/DEX Multi, independent | `ceil(25 * 5^n)` | `1+n` on that stat's EXP-purchased growth | None |
| Choosable Powers | `ceil(500 * 1000^n)` | `3+n` normal offered options; still grant one | 4 purchases, 7 options |
| Portable Powers | `10^4 * 10^(5*n)` | n selected carried Powers | Limited by owned eligible Powers; no extra purchased cap |
| Stage Compression | `ceil(250 * 50^n)` | `max(1,10-n)` required ordinary fights per Stage | 9 purchases |
| Portable Equip | `ceil(1000 * 1.5^n)` | `p(n)=0.02*n` per unselected equipped item | 40 purchases, maximum 80% |
| Death Regeneration | `ceil(100 * 10^n)` | `2^n` multiplier to existing downed regeneration | None |
| Overkill | `ceil(10^4 * 10^n)` | `alpha(n)=min(0.95,1-0.99^n)` | 299 purchases |
| Overkill Limit | `ceil(10^5 * 100^n)` | `1+n` additional ordinary battles per chain, when Overkill n>0 | 98 purchases, limit 99 |
| STR/VIT/AGI/DEX Amplifier, independent | `ceil(10^6 * 50^n)` | exponent `a(n)=0.5*(1-0.98^n)` on that stat's purchase count | Asymptotic exponent 0.5; no purchased cap |

Retain high portable prices: first 10,000, second 1e9, third 1e14. The aim is delayed reliable build control, not a portable after each reset. Purchase capacity does not grant an additional random Power.

R14: retention has 40 levels, +2 percentage points each, capped at 80%. Only selected guaranteed instances get 100%. Price of purchase k is ceil(1000×1.5^(k−1)), rounding each formula result independently: level 40 costs 7,371,554,881; all levels total 22,114,662,659 Reset Points. Claimed C002/3 gates this line. Overkill's 95% cap ensures diminishing transferred damage even far beyond the tested range. Amplifier saturation is a proposed balance safeguard, not a claimed reference formula.

### Unlock routes without Challenges

| Upgrade | Selected permanent access requirement |
|---|---|
| EXP Multi, Item Stats | Available from the start at 10 RP for the first level of each |
| Portable Powers | First Boss defeated |
| Four stat-purchase multipliers, Choosable Powers | First Location Boss defeated at least once |
| Death Regeneration | First Boss defeated |
| Portable Equip | C002 tier 3, as already authored (100 Hobgoblin clears) |
| Stage Compression | Second Location Boss defeated at least once |
| Overkill | Third Location Boss defeated at least once |
| Overkill Limit | Overkill level 1 purchased |
| Four Stat Amplifiers | Fourth Location Boss defeated at least once |

These gates use existing boss/account/Collection concepts and avoid dependencies on deferred Challenges. They require a small continued world past Location 1; do not replace the gates with free debug unlocks in the player rules. Debug access is a testing aid only.

## Effect timing and stat math

Purchases spend the existing balance, never the projected reset reward. They are allowed during a run after unlock.

- EXP Multi affects subsequent reward transactions only. Reopening/reloading cannot recalculate a completed reward.
- Stat multipliers and Amplifiers immediately recompute purchased growth using saved purchase counts; no snapshotting different gains for each past purchase.
- Choosable affects future generated normal offers; saved offers and fixed authored offer sizes are unchanged.
- Portable capacity and gear chance affect the next confirmed reset. Selection is validated against the pre-reset owned Powers and current capacity.
- Compression is sampled on entry into the next Stage, or at the next run start; a current Stage's required count stays fixed. No retroactive clear or extra rewards on purchasing it.
- Overkill, its limit and Death Regeneration affect subsequent relevant actions. Buying during downed recovery uses the existing proportional clock recalculation, not a free revive.

For each stat:

```
PurchasedGrowth_s = N_s * max(1,N_s)^a(AmplifierLevel_s)
PreMultiplierStat_s = BaseStat_s + PurchasedGrowth_s + applicable flat terms + resolved conversions
FinalStat_s = PreMultiplierStat_s * (1 + MultiLevel_s) * other applicable multipliers
```

Then use the existing stat-dependency graph, conversions and Power/Collection multipliers. The linear RP factor now applies once to the entire stat after additions, including equipment and conversions (owner correction A04, November 6). The purchase exponent applies only to purchased growth. Historical measurements below precede this change. At N_s=0 growth is zero, avoiding 0^0 and free stats. At N_s=1 the Amplifier adds no benefit. Base stats and gear are not themselves amplified by the purchase-count exponent. MaxHP changes retain current HP percentage under the existing rule.

The exact downed formula, absent other modifiers, is:

```
DeathRegen = (1 + VIT/10) * 10 * 2^DeathRegenLevel
ReviveTimeFromZero = (20+100*VIT) / DeathRegen
```

As VIT grows, this tends to `100/2^n` seconds: 100,50,12.5,3.125,0.78125 at levels 0,1,3,5,7. This is a limit, not a universal duration: at VIT=1, level 0 is about 10.91 seconds. Buying VIT can lengthen recovery while also improving combat survival. No artificial minimum timer or instant-zero duration is added; large-number/timeline handling must preserve positive time. This upgrade changes active recovery, not offline clear speed.

## Chance-based run-gear retention

**Owner confirmed:** run items survive with chance; future special-buff items are a separate deferred system.

**Selected eligibility, updated 2026-10-28:** roll once for each of the at most six currently equipped run-item instances. Ordinary and named gear use the same chance. Owner revision removes inventory/storage and Lock; there are no unequipped inventory items to retain. Survivors keep their slots, identity, level, affixes and authored effects. Future special-buff items are excluded from this policy and await their own lifecycle. This documentation update does not migrate legacy saves.

All eligible rolls are independent, use the same pre-reset p, and commit once with reset. A failed named item stays discovered in its Collection. Surviving gear is not a new C004/C005 acquisition.

| Upgrade level | Per-item chance | Expected survivors from six unselected items | Chance one item survives five resets |
|---:|---:|---:|---:|
| 0 | 0% | 0 | 0% |
| 1 | 2% | 0.12 | 0.00000032% |
| 10 | 20% | 1.2 | 0.032% |
| 20 | 40% | 2.4 | 1.024% |
| 30 | 60% | 3.6 | 7.776% |
| 40 | 80% | 4.8 | 32.768% |

For k unselected equipped items, E[kept]=k*p, Pr(any)=1−(1−p)^k, Pr(all)=p^k. Guaranteed selected instances are retained without consuming ordinary lottery rolls. Permanent shop slots (0…2) plus one temporary ad slot permit up to three different equipped instance IDs. Selection persists within the run; replacing an instance removes its selection. Successful reset consumes the temporary slot even with empty selection. See [R11 §5](../GameDesign/R11_Crystals_And_Shop_Contract.md) and [R14 implementation](../Technical/R14_Implementation_Baseline.md).

## Overkill routing, math and boundaries

**Owner confirmed, 2026-10-09:** go to the next living target by the normal targeting order; if the last enemy died, continue into the next battle. The previous requirement that fixed Boss encounters always be fought remains in force.

Proposed complete resolution:

1. Only a direct hero attack against an ordinary enemy starts a chain. Its ordinary hit/crit/modifier processing is resolved once.
2. Transfer requires actual death after fatal prevention. Save the target HP before the hit. `Excess=max(0,ResolvedDamage-HP_before_hit)`; an exact lethal has zero excess.
3. `NextPacket=Excess*alpha`. Select the next living enemy using existing nearest-target ordering and stable-ID tie breaking; choose again after each death, not from a stale list.
4. The transfer packet is guaranteed to connect but goes through the new target's Block/mitigation exactly once. It does not reroll attack damage, crit, accuracy, bypass, outgoing multipliers or generic OnHit effects. It has a distinct Overkill origin.
5. If it kills, take its own post-mitigation excess, multiply by alpha again, and continue. Otherwise apply its damage and end the chain.
6. Enemy deaths, allowed OnDeath/OnKill processing and an actually completed battle's normal rewards occur once. Secondary effects cannot start fresh recursive Overkill chains; each credited clear advances appropriate Collections. Omitted ordinary profiles from Compression still pay nothing.
7. Same-battle transfers do not consume the cross-battle limit. Entering each additional ordinary battle consumes one unit. Original battle + L additional battles is the maximum. Limit 1 is available with the first Overkill purchase.
8. On reaching a fixed Boss, discard the remainder, instantiate the Boss normally and fight it using normal attacks. A Boss-origin kill does not carry excess out. Overkill never clears a Boss gate by numerical traversal alone.
9. If advancement creates an actionable Power choice, resolve the normal milestone/unlock transaction, discard the remaining packet and pause for the choice. No stored packet survives a choice, manual navigation, reset or downed boundary. Auto Push OFF may chain within the current battle but does not open repeated farm battles instantly.

Example: 10,000 post-mitigation damage versus 1,000 current HP leaves 9,000. With alpha=0.1, next raw packet is 900. If the next target has a 0.5 damage multiplier, it takes 450; if it survives, propagation stops.

For identical 100-HP unmitigated enemies, killing m targets with one original hit requires at least `100 * sum(alpha^(-j), j=0..m-1)`. This exposes the cost of dilution: a 1% early upgrade is a tool for vastly overpowered repeat traversal, not a way to push a current wall. Multiple enemies still consume damage, even though only crossing a battle consumes a limit unit.

## Carried Powers use ordinary ownership rules

**Owner confirmed:** a carried Power is already obtained and simply disappears from the eligible pool. It does not consume a future milestone grant or create a special selection mode.

```
EligibleNormal = UnlockedAndAllowedWithPositiveWeight - OwnedPowers
OfferedCount = min(3 + ChoosableLevel, EligibleNormal.count)
EligibleFixed = AuthoredFixedOptions - OwnedPowers
```

Keep one-copy ownership, existing weighted sampling and saved offers. Do not replace an owned fixed option with a random Power. Show the remaining one/two options if appropriate. An empty credit follows the existing non-blocking pending rule; while dormant it must not block a later credit with eligible options. Select the earliest actionable credit in milestone order. This last queue detail completes the empty-fixed-offer edge case for implementation review; no duplicate grant or new reroll is introduced. Temporary run credits disappear at reset as before.

At a uniform pool of 25 with two desired Powers, a three-option offer contains at least one with probability 23%; four options give 30%, seven give 49%. These are sampling probabilities, not a promise that a useful combination is available in every run. Carried ownership reduces the pool before this calculation. Real authored weights can change these numbers.

## Ordinary-battle sampling and later start points

Retain `R=max(1,10-compressionLevel)` and choose source slot `ceil(10*i/R)` for i=1..R within a Stage. Counts, normalized milestone crossing and final-profile farming stay separate. Fixed bosses are outside this list. This is the selected resolution for D15. A re-entered unfinished Stage retains its saved R and credited progress; navigation cannot resample a smaller R mid-Stage.

For the first full-loop baseline, every run starts at Location 1, Stage 1. Acceleration comes from upgrades, build/gear carryover and Overkill. Do not activate a later-start mechanic with undefined skipped rewards; it remains a future extension and must preserve mandatory bosses. This closes the baseline without inventing a skip economy.

## Forecast method

Reproduce with `node Docs/Economy/Tools/reset_forecast.mjs`; output is [reset_forecast_results.json](reset_forecast_results.json).

Three complementary checks were executed:

1. Exact/probabilistic component checks: retention binomial math, 50,000 seeded six-item resets at each of 10 levels (500,000 trials), Overkill boundaries and mitigation fixtures, amplifier saturation, offer probabilities.
2. Causal **stat-budget proxy**, 54 combinations of reward slope, build-strength assumption, farm allowance and spending strategy, plus 9 later-enemy-growth sensitivity scenarios, up to 100 resets each. Each next ordinary profile must be passable before it grants EXP; failure permits only a bounded farm of the last passed profile. EXP is divided equally among four stats with the exact sum of n-squared purchase costs. It compares an equivalent primary-stat budget to the existing enemy P(D); it is not a damage/HP simulation.
3. Local long-range growth analysis, plus compression and revival sensitivity. Beyond the first Location, enemy/profile curves are explicit extrapolations, not authored content.

The proxy omits actual Powers and offers, gear, boss gates/phases, damage/regen/miss RNG, elapsed time, offline and additional future achievement growth. Build-strength factors 1/3/10 are assumptions, not a measurement of any real build. Consequently it is not a rigorous upper or lower bound on real reachable depth. Balanced spending chooses among EXP, four equal stat upgrades and (after depth 280) four equal Amplifiers, by approximate marginal return per point. Amplifier return is estimated at 1,000 purchases; depth access is only a proxy for actually defeating the fourth Boss. The experiment permits early stat upgrades without verifying the first Boss. Most early comparisons cannot afford Amplifiers anyway. High-value build-control purchases are not bought in the proxy; "portable budget" means a pre-spending balance large enough to buy one, not actual ownership.

## Findings and selected baseline

### Reward slope: keep x10 per 50 depth

For a medium assumed build factor 3 and 100 additional farm clears per run:

| Reward x10 period | Spending | Proxy depth at run 10 / 100 | First pre-spending portable budget |
|---:|---|---|---:|
| 35 | EXP only | 155 / 198 | Run 8 |
| 35 | Balanced | 237 / 324 | Run 4 |
| 50 | EXP only | 132 / 165 | Run 42 |
| 50 | Balanced | 176 / 235 | Run 15 |
| 75 | EXP only | 122 / 149 | Not in 100 runs |
| 75 | Balanced | 139 / 194 | Run 78 |

The 50 baseline leaves meaningful purchase allocation and late carryover without the strongest fast-curve feedback. Under its balanced policy, the tested successful assumptions reached first portable budget between runs 3 and 50. This is **not** a promise of "15 resets" or any number of minutes. No-power/no-farm proxy stopped at depth 49; the proposed early reset gate therefore needs a real-play test with weak starting builds and accessible farming. Do not claim the gate universally reachable without grind.

Later-enemy sensitivity keeps the entire first-Location curve fixed and varies the subsequent x10 period to 40/50/60 depth. With build factor 3, farm allowance 100 and balanced spending, depth at run 100 becomes 177/235/311 respectively. Thus later enemy growth is as material as reset prices: keep the existing x10-per-50 baseline for initial extrapolation, and change it only with a coupled economy test.

### Amplifier bound and positive feedback

Since total stat-purchase cost is approximately N^3/3, a multiplicative EXP boost M increases purchase count approximately as M^(1/3). With exponent a, purchased strength scales as M^((1+a)/3). With EXP price and effect both growing x1.5, asymptotic affordable EXP power scales roughly with the currency budget. Enemy growth is x10 per 50 depth.

The local feedback from depth → payout → purchased stat budget → depth is approximately:

```
G = (50 / rewardPeriod) * (1+a) / 3
```

At period 50 and a<=0.5, G<=0.5. An unbounded linear exponent eventually reaches a=2 (G=1) and then exceeds it. The proposed saturating Amplifier avoids that particular runaway mechanism.

Death Regeneration adds another potentially offensive scaling path for death-trigger builds: its x2 effect at x10 price gives elasticity log10(2)≈0.301. In a simplified multiplicative damage/revival model, the combined exponent with max Amplifier is about 0.801 at period 50, but about 1.144 at period 35. This is another reason to keep the slower 50 curve. These are local asymptotic diagnostics, not global proofs: Power feedback, extra permanent factors, HP mechanics and finite upgrade levels can dominate.

### Compression trades income for speed

With identical proxy upgrades (EXP level 10, all stat multipliers level 3) and assumed build factor 3, uncompressed no-farm depth is 156; maximum compression yields 133. With 1,000 additional farm clears the comparison is 176 versus 175. Mandatory clears fall sharply, but total time cannot be inferred without real combat timing. Keep deliberate farming accessible and expose missing strength rather than compensating omitted fights with phantom EXP.

### Retention and transfer

Monte Carlo retained means matched binomial expectations within the scripted six-standard-error threshold. Level 13 produced mean 4.4784 survivors versus expected 4.4749 from six. A valuable individual item still has only 23.08% chance to survive five successive resets at that level: 74.58% is not permanent ownership.

Overkill fixtures confirm: exact-lethal has no transfer, target mitigation applies once, the same-battle target sequence is allowed at zero cross-battle budget, Boss/choice boundaries stop the packet, and each cleared battle is counted once. With alpha about 39.5% (level 50), a 100x-HP initial hit kills five equal unmitigated enemies in the sample; with 1%, even a 100x-HP hit does not kill the second enemy. The damage fraction, not just the limit, controls useful traversal.

## Remaining validation, not missing formulas

The selected rules now have explicit equations, caps, gates and timing. They still need real implementation/play validation: first reset under all starters; first-boss clear after reset; per-stat versus EXP purchase value; later Power-pool expansion; actual first portable timing; retained gear dominance; death-trigger burst builds; queue behavior with all fixed starter Powers carried; Overkill with real side effects; save/reload during reset and choice boundaries. Use bots on the first meaningful build for these checks. The second portable is beyond the intended practical progression of the small D280 slice.

The 63 proxy scenarios above predate the authored four-Location chain. In particular, they do not simulate its actual enemies/Bosses, all 25 effects, new named drops, or the extension of permanent Progress EXP tiers to 28. Keep their numerical results as diagnostics of formula feedback, not forecasts of time/runs to clear the new content.

Do not claim the supplied forecast certifies the full game's balance, high-precision runtime or endgame. No Unity code or content assets were changed by this design pass.
