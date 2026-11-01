# Управленческий трекер расширения

CE01, CE02, CE02S, CE04, CE03, CE05, CE06 и CE07 приняты. CE07: feature `92d4125`, merge `a369db2`, независимые 421/421 scoped EditMode. CE08 возвращена на REWORK: сдача `a3c6f85`, ветка `feature/content-ce08`, base/dev `5e76475`; merge не выполнен. Блокер — stale MaxHP и отказ Schema7 roundtrip после equip I004 / claim C008 в завершённом encounter. Узкая доработка общих transitions разрешена в File_Ownership. Независимые 51/51 включают два expected-rejection repro; Reports/CE08_Review.md. CE09 и остальные задачи не выданы. Миграция старых/test сейвов не требуется. Schema7 aggregate cumulativeDamageTaken закреплён в Save_Transition. UI worldCamera остаётся CE18B; P009 selector — CE12; production accounting/observation временных пиков — CE13.

| Очередь | ID | Статус | Принятый commit / evidence |
|---:|---|---|---|
| 1 | CE01 | ACCEPTED | Feature 3da1bdb; merge 922114f; Reports/CE01_Review.md |
| 2 | CE02 | ACCEPTED | Feature c9a6920; merge 791194c; Reports/CE02_Review.md |
| 3 | CE02S | ACCEPTED | Feature e6f38b2; merge 78d25ea; Reports/CE02S_Review.md |
| 4 | CE04 | ACCEPTED | Base 2552dc7; feature 97f25db; merge a8116cb; Reports/CE04_Review.md; 2026-11-01 |
| 5 | CE03 | ACCEPTED | Base 5a39480; feature e00de4f; merge ac102a2; Reports/CE03_Review.md; 2026-11-01 |
| 6 | CE05 | ACCEPTED | Base fa58c86; feature ee3f483; merge c8203ce; Reports/CE05_Review.md; 2026-11-01 |
| 7 | CE06 | ACCEPTED | Base eb50849; feature 8bfd24b; merge d5033e3; Reports/CE06_Review.md; 2026-11-01 |
| 8 | CE07 | ACCEPTED | Base fe656b8; feature 92d4125; merge a369db2; Reports/CE07_Review.md; 2026-11-02 |
| 9 | CE08 | REWORK | Base/dev 5e76475; feature a3c6f85; Reports/CE08_Review.md; Prompts/CE08.md; 2026-11-02 |
| 10 | CE09 | NOT_ISSUED | — |
| 11 | CE10 | NOT_ISSUED | — |
| 12 | CE11 | NOT_ISSUED | — |
| 13 | CE12 | NOT_ISSUED | — |
| 14 | CE13 | NOT_ISSUED | — |
| 15 | CE17 | NOT_ISSUED | — |
| 16 | CE18A | NOT_ISSUED | — |
| 17 | CE14 | NOT_ISSUED | — |
| 18 | CE15 | NOT_ISSUED | — |
| 19 | CE16 | NOT_ISSUED | — |
| 20 | CE18B | NOT_ISSUED | — |
| 21 | CE19 | NOT_ISSUED | — |
| 22 | CE21 | NOT_ISSUED | — |
| 23 | CE22 | NOT_ISSUED | — |
| 24 | CE20 | BLOCKED_EXTERNAL_EVIDENCE | — |

CE20 не блокирует завершение текущей волны. Статусы в карточках — исходный снимок; актуальные выдачи и приёмки записывать здесь, с base/branch/head и датой.
