# CE07 — управленческая приёмка

2026-11-02. ACCEPTED в объёме staging, opt-in achievement/accounting API и isolated persistence. Base `fe656b8429bd2f391c20ea41d0a1dfdecff87f0c`, проверенный feature `92d4125361985339b936ca159d7e3b8bee95d8ab`, merge `a369db2eb0e3a2d0e21665f9d546231ac08c2c9b`. Дерево merge совпадает с проверенным feature. Блокирующих замечаний не обнаружено.

Проверены шесть fragments по Powers/CE04 API, compiler bridge, добавления GameSession/StatAchievementUnlocks/SaveSnapshotDto и тесты. P020–P025 соответствуют утверждённым коэффициентам/получателям. Учёт P025 суммирует incoming connected ResolvedDamage в том же draft, что combat/scheduler/RNG; сохранение/загрузка не повторяют начисление. Unlock — постоянное account право без ownership/EXP/offer mutation. Новый параметр AdvanceCombat остаётся opt-in; production callers не изменены.

Управляющий принимает необходимое узкое расширение account/DTO `cumulativeDamageTaken` и фиксирует его в Save_Transition/File_Ownership: обязательное неотрицательное каноническое NumberDto Schema7, начальный 0, copy/reset/reload сохраняют сумму, missing/negative отвергаются. Nonzero aggregate нельзя потерять через schema<7 writer. Это не partial-action payload, не миграция и не переключение production constants.

Независимые команды на feature: `unity recompile --project-path <absolute project> --json` — up_to_date, compiling=false, failed=false, 0 ошибок/0 предупреждений. Project: `Unity Project [Idle build master]/IdleRPGBuildMaster` этого репозитория. Для каждого класса: `unity command --project-path <absolute project> run_tests --mode EditMode --filter IBM.Tests.EditMode.<class> --include_explicit false --async_tests true --json`; completed, точный filter и counts проверены через `test_status --json`.

| Класс | Passed / total |
|---|---:|
| CE07PowerTests | 29/29 |
| CE07AchievementTests | 51/51 |
| CE06PowerTests | 28/28 |
| CE06AchievementTests | 46/46 |
| CE05PowerTests | 42/42 |
| CE04EffectTests | 57/57 |
| ArchitectureTests | 26/26 |
| HeroStatSeparationTests | 24/24 |
| PowerChoiceIntegrationTests | 29/29 |
| ResetUpgradeIntegrationTests | 76/76 |
| R102SaveTests | 13/13 |

Итого 421/421; failed/skipped/inconclusive 0. Raw evidence: `../Evidence/CE07_Review/`. Все 51 SHA256 manifest исполнителя совпали; `git diff --check fe656b8..92d4125` прошёл. Production content/tuning/Resources и прежний staging не изменены. Тесты CE05/CE06 переписали только line endings своих generated hash evidence без текстового diff; эти исторические файлы восстановлены из Git. Исходники реализации при проверке не менялись.

Границы: CE12 включает новый aggregate в final strict catalog/stamp/save binding; CE13 подключает accounting и регистрирует stat peaks после каждого committed action/transition. Текущий opt-in advance проверяет final batch snapshot и не решает потерю промежуточного temporary peak — это остаётся явным критерием CE13. CE18A проверяет aggregate в реальных isolated file-fault/recovery сценариях. P009 production selector/P005/P007 corrections — CE12, UI worldCamera — CE18B.

NOT_RUN: production binding, полный world/save file-fault/S01–S16 suite, UI/Play/native/device, performance и массовые боты. Приёмка не означает проходимость/темп/визуальную приёмку. Авторитетный handoff: `../Staging/CE07/README.md`. Следующая выданная задача — только CE08 (I002–I004 и independent loot).
