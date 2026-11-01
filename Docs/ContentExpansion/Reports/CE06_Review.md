# CE06 — управленческая приёмка

2026-11-01. ACCEPTED в объёме staging, явного achievement API и isolated checks CE06. Base `eb50849a415d609778a7063662f63cfcc32d8964`, проверенный feature `8bfd24bd19a1160da573af636bf7e08151aeb81f`, merge `d5033e3c26a1d633b7b4e37c7fe4c70e2023961e`. Дерево merge идентично проверенному feature. Блокирующих замечаний не обнаружено.

Проверены шесть fragments по Powers/CE04 API, test-only compiler bridge, StatAchievementUnlocks и tests. Пороги STR1000, AGI10000/1000, Accuracy1000, Block1000/10000 соответствуют документации. Policy использует fully resolved graph, включая temporary effects; Observe публикует permanent unlocks атомарно одним revision, без ownership/валюты/credits/offer/RNG mutation. Повторный вызов — no-op; catalog, mid-resolution и recovery guards присутствуют. Runtime hook не подключён — это последующая CE13, а не готовая production регистрация максимумов.

Независимый повтор на feature: `unity recompile --project-path <absolute project> --json` — up_to_date, compiling=false, failed=false, 0 ошибок/0 предупреждений. Project: `Unity Project [Idle build master]/IdleRPGBuildMaster` этого репозитория. Для каждого класса: `unity command --project-path <absolute project> run_tests --mode EditMode --filter IBM.Tests.EditMode.<class> --include_explicit false --async_tests true --json`; completed status, точный filter и counts проверены через `test_status --json`.

| Класс | Passed / total |
|---|---:|
| CE06PowerTests | 28/28 |
| CE06AchievementTests | 46/46 |
| CE05PowerTests | 42/42 |
| CE04EffectTests | 57/57 |
| ArchitectureTests | 26/26 |
| HeroStatSeparationTests | 24/24 |
| PowerChoiceIntegrationTests | 29/29 |
| ResetUpgradeIntegrationTests | 76/76 |

Итого 328/328, failed/skipped/inconclusive 0. Независимые raw evidence: `../Evidence/CE06_Review/`. Все 42 физических SHA256 manifest исполнителя совпали. `git diff --check eb50849..8bfd24b` прошёл; production content/tuning, CE03 fixtures и CE05 staging идентичны базе. Повтор CE05-теста переписал только line endings его generated compiled-fixture evidence без текстового diff; исторический файл восстановлен из Git. Исходники реализации не редактировались.

## Переданные обязательства

- **CE12:** P009.accuracy в исходном asset действительно имеет statTarget=7 (Block), тогда как CombatStat.Accuracy=8 и Powers требует Accuracy×5. Исправить production selector без изменения коэффициента и проверить P009 отдельно и с P017; вместе с ранее принятыми P005/P007 corrections. Memory correction CE06 не означает исправленный production asset.
- **CE13:** подключить observation на завершённых действиях/stat transitions до потери temporary peak и до нового offer. Проверить пик и expiry в одном длинном batch, равенство с раздельным advance, сохранение unlock после reload/reset и неизменность generated offer. Один end-frame snapshot после expiry недостаточен. CE06 не добавляет persistent maxima или migration.
- **CE07:** расширять принятый подход для следующего набора; сохранить регрессии CE06 и границы production integration.

NOT_RUN: production CE12/CE13 binding, полный save/file-fault/world suite, UI/worldCamera (остаётся CE18B), Play/native/device, performance и массовые боты. 328 passes не являются полной suite/балансной приёмкой. RU/EN подготовлены в staging, publication — CE14. Авторитетный API/handoff: `../Staging/CE06/README.md`. Следующая выданная задача — только CE07.
