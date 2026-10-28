// Analytical economy checks only. No combat, elapsed-time or player-policy simulation.
// Run from repository root: node Docs/Economy/Tools/reset_calibration.mjs
import assert from 'node:assert/strict';

const reward = (depth, multiplier = 1, period = 50) =>
  depth < 50 ? 0 : Math.floor(10 * 10 ** ((depth - 50) / period) * multiplier + 1e-8);
const cost = (base, ratio, purchased) => Math.ceil(base * ratio ** purchased);
const portableCost = n => cost(10000, 100000, n);
const buyExpOnly = balance => {
  let n = 0;
  while (balance >= cost(10, 1.5, n)) balance -= cost(10, 1.5, n++);
  return { purchases: n, remainder: balance, expMultiplier: 1.5 ** n };
};
let checks = 0;
function check(condition, message) { assert.ok(condition, message); checks++; }

for (let d = 0; d < 50; d++) check(reward(d) === 0, 'No pre-unlock payout');
for (let d = 51; d <= 350; d++) check(reward(d) >= reward(d - 1), 'Monotonic payout');
for (let d = 50; d <= 300; d++) {
  check(Math.abs(reward(d + 50) - 10 * reward(d)) <= 9, 'Decade growth with integer rounding');
  check(reward(d, 1.25) >= reward(d), 'Positive permanent modifier');
}
check(reward(50) === 10 && reward(70) === 25 && reward(200) === 10000, 'Calibration anchors');
check(reward(70) >= cost(10, 1.5, 0), 'First frontier pays for EXP upgrade');
check(reward(70) >= cost(25, 5, 0), 'Boss frontier can instead buy one stat upgrade');
check(10 * reward(70) < portableCost(0), 'Ten same-frontier resets cannot buy first portable');
check(Math.abs(portableCost(5) / 1e29 - 1) < 1e-12, 'Conditional screenshot/wiki price reconstruction (relative float tolerance)');
for (let n = 0; n < 9; n++) check(Math.max(1, 10 - n - 1) < 10 - n, 'Compression reduces ordinary fights');
for (let n = 0; n < 9; n++) check(cost(250, 50, n + 1) > cost(250, 50, n), 'Compression cost increases');

// Proposed evenly spaced ordinary-battle profile mapping. Boss is outside this list.
const slots = r => Array.from({ length: r }, (_, i) => Math.ceil(10 * (i + 1) / r));
for (let r = 1; r <= 10; r++) {
  const selected = slots(r);
  check(new Set(selected).size === r && selected.at(-1) === 10, 'Unique slots ending at stage end');
  check(selected.every((s, i) => s >= 1 && s <= 10 && (i === 0 || s > selected[i - 1])), 'Ordered valid ordinary slots');
}

// First-location no-farm reward exposure: same existing EXP curve for all choices.
const progressThresholds = [14, 28, 43, 57, 72, 86, 100];
function firstLocationExp(r) {
  let result = 0;
  let progress = 0;
  for (let stage = 0; stage < 10; stage++) {
    for (const slot of slots(r)) {
      const source = stage * 10 + slot;
      const depth = 1 + 69 * source / 100;
      const earnedTiers = progressThresholds.filter(t => t <= progress).length;
      const expMultiplier = Array.from({length: earnedTiers}, (_, i) => 1 + (i + 1) / 100)
        .reduce((a, b) => a * b, 1);
      result += depth ** 2 * expMultiplier;
      progress = source;
    }
  }
  return Math.round(result);
}

console.log(`PASS: ${checks} analytical checks. Tested reward range: depth 0..350, multiplier 1 and 1.25.`);
console.log('\nPayout and EXP-only spending (independent fresh balances):');
console.table([50, 60, 70, 100, 120, 150, 170, 200, 250, 300, 350].map(depth => {
  const points = reward(depth);
  const purchases = buyExpOnly(points);
  return { depth, points, expPurchases: purchases.purchases, expMulti: +purchases.expMultiplier.toFixed(3), unspent: purchases.remainder,
    resetsSavingOnlyForFirstPortable: Math.ceil(portableCost(0) / points) };
}));
console.log('\nGrowth-period sensitivity (35 / 50 / 75 depth units per x10):');
console.table([70, 100, 150, 200].map(depth => ({ depth, fast: reward(depth, 1, 35), baseline: reward(depth), slow: reward(depth, 1, 75) })));
console.log('\nOrdinary-fight compression: proposed mapping, no Boss reward, no gear/Power EXP modifiers:');
console.table([10, 9, 5, 2, 1].map(r => ({ fightsPerStage: r, slots: slots(r).join(','), ordinaryFights: 10 * r, exp: firstLocationExp(r), expShare: +(firstLocationExp(r) / firstLocationExp(10)).toFixed(3), requiredBosses: 1 })));
console.log('\nCollection factors after all five tiers:');
console.log(JSON.stringify({oneExpTrack: 1.01 ** 15, twoExpTracks: 1.01 ** 30, bossResetTrack: 1.02 ** 15, eliteVitTrack: 1.01 ** 15, eliteAndUniqueVit: 1.01 ** 15 * 1.1}, null, 2));
console.log('\nLimitations: no TTK, reachable frontier, viable builds, reset time, bot behavior or large-number runtime validation.');
