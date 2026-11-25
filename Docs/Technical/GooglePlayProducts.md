# Google Play products

Create these nine **one-time products** in Play Console with exactly the IDs below. In Unity IAP, the five crystal packs are `Consumable`; the permanent purchases are `NonConsumable`. Prices are set in Play Console and displayed from the fetched store metadata; the old dollar amounts in the visual mockup are not authoritative.

| Product ID | Type | Game delivery |
| --- | --- | --- |
| `crystals_500` | Consumable | 500 crystals |
| `crystals_1100` | Consumable | 1,100 crystals |
| `crystals_2250` | Consumable | 2,250 crystals |
| `crystals_6500` | Consumable | 6,500 crystals |
| `crystals_15000` | Consumable | 15,000 crystals |
| `bundle_wayfarer` | NonConsumable | 500 crystals, permanent STR and EXP multiplier ×1.5 |
| `bundle_hero` | NonConsumable | 1,000 crystals, permanent STR and EXP multiplier ×2 |
| `bundle_legend` | NonConsumable | 2,000 crystals, permanent STR and EXP multiplier ×3 |
| `no_ads_lifetime` | NonConsumable | Permanent no-ads entitlement |

The game persists the paid crystal receipt and reward together. Google Play's purchase token, prefixed with `GooglePlay:`, is the transaction key so a repeated callback cannot credit it twice. IAP confirms a pending order only after this persisted delivery succeeds. Previously confirmed non-consumables are fetched for restoration. Hard Reset preserves real-money purchases.

`GooglePlayTangle.cs` is generated from this app's Google Play public licensing key for local receipt validation. If that file is missing or unpopulated, the game does not enable paid buttons or acknowledge orders. The nine products must be created and activated in Play Console before device acceptance with license testers.

## Handoff, 2026-11-25

The IAP bridge is wired to the existing persisted game commands. Editor recompilation succeeded; focused EditMode runs passed 4/4 Hard Reset, 34/34 R13 and 31/31 R21 checks before the owner asked to stop verification. An Android verification build was started before that request and reached APK signing, then failed because custom keystore passwords were unavailable. The generated Google Play key was added after that build. No real Google Play purchase or Android device acceptance is claimed.
