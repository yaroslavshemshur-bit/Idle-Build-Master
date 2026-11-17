# Store baseline and save compatibility

`release` points to `d876c0a` (11 November 2026, version 0.1.7). This is the last runtime merge before the local `Builds/StoreCapture-Nov11/20261111-192212/` store-profile capture, whose log reports startup version 0.1.7. The AAB itself is not retained in Git, so the branch is based on the strongest available history evidence rather than a binary-to-commit attestation.

Production saves use schema 12, rules 4, numeric 2, RNG 1 and `content-expansion-v1`. The baseline mechanical catalog hash is `dc43257f119a72fff7a91da937c9d842248132e3ce787f6c949df95668ca337a`.

The P101 catalog changes that hash to `ae045582171e29d8dbe6adf55749bf1b772f2b590490871e78c7a1596250e6db`. `UnityJsonSaveCodec` accepts this exact transition, validates the complete saved state with the new catalog, and requests a verified resave. Previously issued starter choices containing P013 remain readable, although new starter choices exclude P013.

For each later update, retain a tested restore and resave path from the `release` baseline and every subsequent shipped catalog. If a saved field or ID changes, implement an explicit migration before accepting that update as release-ready.
