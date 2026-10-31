# R22 scoped evidence

Verified implementation: `385f322a181788b322852634a96b90f1280e337f`, clean working tree at each recorded process launch. Standalone .NET 9.0.102 SDK / 9.0.1 runtime. No Unity/Editor, full suite, performance campaign or external services.

Exact command from the isolated R22 repository:

```powershell
& ./Tools/Bots/Verify.ps1 -OutputRoot ./Tools/Bots/results/acceptance
```

The script built `Tools/Bots/Bots.csproj` (0 warnings/errors), ran `dotnet Tools/Bots/bin/Debug/net9.0/Bots.dll check` ([36/36](checks.txt)), sequentially launched the three supplied profiles plus balanced replay, tested overwrite refusal and a 0.001-second watchdog, and aggregated the three distinct profiles ([5/5 process checks](process-checks.txt)). [runs.json](runs.json) preserves per-process commit, dirty state, source hash, result digest, timing and counters; [summary.txt](summary.txt) excludes the duplicate replay from aggregate counts.

| Profile, seed 1 | Virtual sec | Machine sec | Actions | Scheduler events | Resets | Rejected |
|---|---:|---:|---:|---:|---:|---:|
| balanced | 900 | 3.856 | 317 | 3035 | 1 | 0 |
| specialist | 600 | 1.640 | 58 | 781 | 0 | 0 |
| saver | 600 | 1.466 | 14 | 812 | 0 | 0 |
| balanced replay | 900 | 3.816 | 317 | 3035 | 1 | 0 |

All four reached their virtual horizon under the 30-second configured machine limit. Balanced and replay have identical complete deterministic digests. The positive reset paid 21 Reset Points through the real command. The watchdog case exited 2 and produced a readable `wall_limit` partial report. Timing numbers describe these smoke executions only; they are not performance acceptance.

The [small complete sample](sample/report.md) includes [JSON](sample/report.json), [config](sample/config.json), [bounded events CSV](sample/events.csv) and [milestones CSV](sample/milestones.csv). Replay using its config into a fresh output directory; compare `deterministicDigest`, `DecisionDigest` and `StateDigest`, not machine timestamps. Raw source/data hashes may differ after line-ending transformations; compare actual inputs before pooling runs. Build caches, fault fixtures and other generated logs remain ignored.

Internal checks additionally use seed 2 for isolation, never a seed search. Loader fault fixtures contain deliberately malformed copies of the real text asset; smoke metrics use unchanged real data. Independent small integer price/large-number oracles and rollback/access invariants are narrow evidence, not proof of all shared game formulas. Offline/dailies, permanent purchases, guaranteed carry, long-duration achievements, balance and UI/device acceptance remain outside this delivery. See [contract](../../../Docs/Technical/R22_Bot_Harness.md).
