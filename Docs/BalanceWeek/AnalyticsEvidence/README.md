# Local verification evidence

See [AnalyticsImplementation.md](../AnalyticsImplementation.md) for the authoritative current implementation and limitations. `Results.json` contains 32 scenario groups with many assertions; `Compiler.json` describes the separate runtime compiler check. `SourceHashes.json` binds the report to uncommitted source/configuration bytes and the original branch/HEAD.

`PowerChoice.jsonl`, `Boss.jsonl`, `BossWin.jsonl` and `Reset.jsonl` are selected related rows from **independent internal fixtures**, not one player history or complete exports. `Boss.jsonl` is deliberately censored; `BossWin.jsonl` is an actual GameSession simulation/clear fixture with a deterministic test stats provider, not a balance acceptance run. `OptimizedStream.jsonl` is a complete local validation stream, including its snapshot and exact ledger.

`AnalysisOptimized.json` validates that complete stream. `AnalysisArchive.json` additionally checks a real voluntary JSONL export checksum/manifest. Completeness is structural for the observed file and declared checkpoint rows; it does not recover absent history. Synthetic metrics are explicitly .NET/FakeClock/MemoryStore, not Editor or Android measurements. Firebase is not connected.
