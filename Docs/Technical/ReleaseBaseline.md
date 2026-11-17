# Store baseline and save compatibility

`release` points to `d876c0a` (11 November 2026, version 0.1.7). The release chat «Подготовить плагины для игры» records a signed, non-Development AAB for the first Google Play closed test at 19:13 Moscow time: `Unity Project [Idle build master]/IdleRPGBuildMaster/Builds/GooglePlay-0.1.7-1-d876c0a/RebornStronger-0.1.7-1.aab`. That local file still exists (166,847,159 bytes). It is not tracked in Git. The later `Builds/StoreCapture-Nov11/20261111-192212/` profile reports startup version 0.1.7.

The 0.1.7 store-profile save header confirms schema 12, rules 4, numeric 2, RNG 1 and `content-expansion-v1`. Its mechanical catalog hash is `dc43257f119a72fff7a91da937c9d842248132e3ce787f6c949df95668ca337a`.

The P101 catalog changes that hash to `ae045582171e29d8dbe6adf55749bf1b772f2b590490871e78c7a1596250e6db`. `UnityJsonSaveCodec` accepts this exact transition, validates the complete saved state with the new catalog, and requests a verified resave. Previously issued starter choices containing P013 remain readable, although new starter choices exclude P013.

On 17 November, a temporary Unity EditMode check decoded all three local 0.1.7 store-profile save generations, encoded each with the new catalog, and decoded each again without a migration flag (1/1 test passed). The temporary test was removed because these personal, ignored save files are not portable test fixtures; the synthetic exact-hash transition regression remains committed.

For each later update, retain a tested restore and resave path from the `release` baseline and every subsequent shipped catalog. If a saved field or ID changes, implement an explicit migration before accepting that update as release-ready.
