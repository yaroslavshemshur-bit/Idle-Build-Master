# Late world headless comparison — 2026-11-03

Runner: `dotnet build Tools/Bots/Bots.csproj --nologo --verbosity quiet` (0 warnings, 0 errors), then `dotnet Tools/Bots/bin/Debug/net9.0/Bots.dll probe-late`. Raw 60-case result: [LateProbe.json](LateProbe.json). This uses the real authored `GameContent.asset`, balance, combat timeline, boss phase controller, item generator, save DTO and catalog session. It does not use the Unity runner.

The probe constructs a save-valid state at each Boss 4–8: all prior stages and Boss gates completed, one rare named item actually available by that point, four primary-stat purchase counts with one favored stat and the other three at a quarter of that count. It tests strength, Dexterity/accuracy and Vitality/defense allocations at 100,000, 1,000,000, 100,000,000 and 10,000,000,000 favored purchases. Each fight gets 300 simulated seconds. Each initial and final state passes JSON DTO encode/decode against the active catalog. This checks combat and persistence at D350–560, but **does not establish that the synthetic purchase budgets can be earned in a normal campaign**.

| Boss | Strength item / time at 100m | Accuracy item / time at 100m | Defense item / time at 100m |
|---|---:|---:|---:|
| 4 | Raider Blade / 5 s | Scout Charm / 8 s | Warden Heart / 14 s |
| 5 | Raider Blade / 8 s | Amber Bough / 9 s | Warden Heart / 26 s |
| 6 | Raider Blade / 16 s | Amber Bough / 17 s | Frostguard / 53 s |
| 7 | Sunstone Edge / 19 s | Amber Bough / 31 s | Frostguard / 107 s |
| 8 | Sunstone Edge / 38 s | Amber Bough / 164 s, one down | Ruin Helm / 244 s |

All 15 Boss × build cases at 100m purchases clear within 300 seconds and save/reload successfully. All 15 cases at 1m purchases time out at 300 seconds with repeated downings; this also occurs at unchanged Boss 4. The 10b purchase cases clear in 2–3 seconds. The Location 05–08 ×2 enemy coefficient curve therefore introduces no new absolute combat wall in these bounded states, but its actual economy pace remains unaccepted. Earlier 24-hour route evidence did not pass Boss 2 with the tested no-reset strategies; it cannot establish late-world reachability. Balance acceptance needs full account campaigns with reset and gear decisions, ideally comparing the same profiles before and after this content package.

Source audit: `IsAuthoredWorldCompleted` iterates catalog Locations; `AdjacentLocation` orders catalog IDs; `ResetProgress.Credit` computes `70*locationIndex`, so D560 is representable. Save validation enforces nonnegative depth without a four-world cap. `ProgressExpRules.TierCount=56`; headless roundtrips at D350/420/490/560 record tiers 35/42/49/56. `CollectionRules` has 16 distinct item-discovery tracks; `Tools/IterationNov/check_world.py` checks each item, source stage and matching drop table. The Unity test `NovemberWorldTests.NewBossDepthAndProgressAwardsSurviveCurrentVersionSave` is prepared for the managing runner.
