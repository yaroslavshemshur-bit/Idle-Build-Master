# CE13 — управленческая проверка: ACCEPTED

2026-11-02. Сдача `3edefc7`, implementation `3d8134552d389d2e04645d64deee05d8fa173891`; исходный dev/base `33357c77e4f8e5e9702e3def0bfddc27acbc3f89`, уточнение владельца `ebd41f1c290c7b9909ff680a2e64748f8bf53f3e`.

## Проверенный объём

Настоящий GameRoot создаёт сессию через ProductionCatalogBinding.CreateSession с achievement policy и automatic Progress awards. Observation вызывается на причинных границах unpublished draft, включая buff/expiry, continuous HP и build/offer transitions; внешний in-flight snapshot по-прежнему запрещён. Исключение не публикует частичные account/combat/RNG изменения. Готовые offers не перегенерируются, unlock не даёт ownership.

Incoming connected ResolvedDamage учитывается один раз на границе действия, а не повторно из итоговых presentation facts. Проверены fatal/miss/self-redirect, несколько действий и rollback. Временный пик сохраняется даже при apply/expiry внутри длинного batch.

Progress D10–280 автоматический по решению владельца: выплаты используют прежний фактор, затем account ProgressExpTier фиксирует новые tiers атомарно с clear. Фактор — произведение утверждённых tier factors; marker 0..28 сохраняется при reset. Schema7 требует канонический progressExpTier; missing/empty несовместимы без fallback/миграции, invalid значения отвергаются. Данные и граница изменения описаны в Save_Transition.

C006–C008 discovery, C004 dual drop, C003 Boss1-only, ручные Collection claims и отсутствие бесплатных reset levels проверены. Каталог, BalanceTuning, ResetBalanceTuning и approved coefficients не изменены.

## Независимые проверки

- 184 physical source/data hashes manifest совпали; protected Content/Resources и неизменённый PowerChoiceIntegrationTests сверены с ebd41f1.
- `git diff --check ebd41f1..HEAD` — PASS.
- `python -B Tools/ContentExpansion/ce12_handoff.py --check` — byte parity PASS; `python -B Tools/ContentExpansion/ce12_handoff_test.py` — **5/5 PASS**.
- `unity recompile --project-path <project> --json` — success/up_to_date, compiling=false, failed=false, errors=0, warnings=0. Новый compile cycle не заявляется.
- Независимый runner — исполняемая копия Run-CE13Checks.ps1 с repo текущего каталога и output Evidence/CE13_Review. Выбраны все три CE13 класса и CE12Persistence/World, CE08Transition, WorldCommand/Integration, ResetUpgradeIntegration, Architecture.
- Для каждого класса: `unity command --project-path <project> run_tests --mode EditMode --filter IBM.Tests.EditMode.<class> --include_explicit false --async_tests true --json`, затем test_status до completed с проверкой class filter.
- `<project>` = `W:/Projects Ya/Idle Build Master/Idle-Build-Master/Unity Project [Idle build master]/IdleRPGBuildMaster`.

651/651 исполнителя не выдаются за полный независимый повтор. Controlled fixtures не доказывают фактическую балансную проходимость или производительность.

## Открытая presentation-проверка

Исполнитель отдельно получил PowerChoiceIntegrationTests **28 PASS /1 FAIL**: AllRealPowersHaveLocalizedContentAndDedicatedSOPresentation требует sprites power_P011..P025. Независимо подтверждены отсутствие всех 15 файлов и в текущем tree, и в ebd41f1, а также неизменность теста/Content/Resources. Evidence/CE13_Review/PresentationBaseline.json. Это подтверждение неизменной предпосылки по файлам, не отдельный Unity run на baseline. Полный presentation pass не заявляется; поставка иконок CE15, binding CE16, проверка CE18B. Не исправлять это фиктивными sprites в CE13/CE17.

NOT_RUN: весь EditMode suite, baseline Unity run presentation failure, CE18A filesystem fault coverage целиком, Play/native/device/visual/performance, боты/кампании. UI worldCamera также остаётся открытым для CE18B. Push не выполнялся.

## Итог и merge

Независимо: CE13AchievementTests 43/43, CE13CollectionTests 8/8, CE13ProgressTests 45/45, CE12PersistenceTests 18/18, CE12WorldTests 19/19, CE08TransitionTests 7/7, WorldCommandTests 14/14, WorldIntegrationTests 35/35, ResetUpgradeIntegrationTests 76/76, ArchitectureTests 26/26. Всего **291/291**, failed/skipped/inconclusive=0. Raw results и UTC каждого прогона — Evidence/CE13_Review. Дополнительный presentation failure этим итогом не закрыт.

Блокирующих замечаний по CE13 нет. Merge --no-ff: `526888bf6b8cfd46b3e2ffb401291017c180a461`; diff merge tree с `3edefc7` пуст. Приёмка/docs/evidence фиксируются отдельным commit dev. Следующая по принятой очереди — CE17: инфраструктура R22, build/unit/adapter и bounded deterministic smoke, без массовых кампаний. CE18A и оформление остаются отдельными задачами.
