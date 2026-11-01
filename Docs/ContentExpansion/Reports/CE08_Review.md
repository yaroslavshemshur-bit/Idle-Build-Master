# CE08 — управленческая проверка: REWORK

Дата: 2026-11-02. Ветка `feature/content-ce08`; сдача `a3c6f856ff14f1d980ac658ced260bbd4564a753`. Base/dev: `5e76475913c7fa0766bc106b1a811ae7495847ad`. Merge не выполнен; CE09 не выдана.

## Блокер P1: легальное изменение build ломает загрузку

После завершения encounter сохранённые actors остаются в состоянии. Equip I004 либо claim C008 меняет build героя, но его MaxHP остаётся старым. Schema7 справедливо отклоняет reload: `Expansion actor MaxHP disagrees with reconstructed effects/build`.

В `Scripts/Application/EquipmentDecisions.cs:77–82` вызов transition ограничен HasBuildClock; в `Collections.cs:167–168` — Combat.Active. Сам `CombatBuildTransition.cs:33` также отбрасывает состояние без build clock. Поэтому исправления только вызывающего guard недостаточно. В `RelativeCombatClockAdjustment` необходимо сохранить разделение пересчёта stats и обслуживания живого боя: пересчёт retained hero не должен планировать атаки или активировать завершённый encounter.

Два cases `CE08LootTests.KnownInactiveClearedBuildChangeNeedsProductionReconciliationBeforeSchema7Save` успешно ожидают исключение и доказывают дефект. Основной lifecycle с предварительным запуском следующего encounter не проверяет проблемный safe point. Зелёная сумма тестов не закрывает критерий сохранения после легального equip/claim.

Исполнитель корректно сообщил ограничение и соблюдал прежнюю границу владения общими файлами. Управляющий теперь разрешает адресную доработку в этой же CE08: см. `Contracts/File_Ownership.md`. Откладывать этот дефект до CE12/CE13 нельзя; production catalog/binding по-прежнему остаются их задачами.

## Требуемый результат

1. Через общую transition policy согласовать retained hero stats, MaxHP, HP ratio и anchors после equip I004 и claim C008 на завершённом encounter. Не копировать формулы в handlers или тестовые обходы.
2. Заменить два rejection repro успешными Schema7 encode/decode roundtrip tests: реальный ResolveEncounterClear → equip/claim → capture/save/load → следующий encounter. Проверить отсутствие повторного grant/claim и сохранение inactive состояния до явного следующего боя.
3. Проверить active, downed и empty-actor/new-run случаи; сохранить существующие HP/clock semantics, атомарный отказ без необходимой policy. На inactive encounter не создавать новые атаки, не оживлять героя/бой.
4. Не ослаблять strict validation, не удалять actors/профили, не запускать следующий бой ради обхода ошибки. Миграция старых сохранений не нужна: дефект возникает в состоянии новой версии.
5. Повторить затронутые EditMode regression suites и компиляцию, обновить отчёт и evidence с проверенным source/tree. Сохранить исходное evidence как историю. Не менять GameContent.asset, коэффициенты и production wiring; не выполнять merge/push и не начинать CE09.

## Независимая проверка управляющего

- Diff и task/contracts проверены; `git diff --check 5e76475..a3c6f85` — PASS. 58 source/data/dependency hashes manifest совпали с файлами сдачи.
- `unity recompile --project-path <project> --json`: up_to_date, 0 errors / 0 warnings; `Evidence/CE08_Review/Compilation.json`.
- Для каждого класса выполнено `unity command --project-path <project> run_tests --mode EditMode --filter IBM.Tests.EditMode.<class> --include_explicit false --async_tests true --json`, затем `unity command --project-path <project> test_status --json` до completed.
- CE08ItemTests: 15/15; CE08LootTests: 36/36. Всего независимо повторено **51/51**, failed/skipped/inconclusive — 0. В число входят **два expected-rejection repro**, не успешные roundtrips. Полные ответы runner: `Evidence/CE08_Review/CE08ItemTests.json`, `CE08LootTests.json`.
- `<project>` = `W:/Projects Ya/Idle Build Master/Idle-Build-Master/Unity Project [Idle build master]/IdleRPGBuildMaster`.
- Заявленные исполнителем 298/298 не выдаются за независимо повторённые 298. Расширять прогон до устранения доказанного блокера не требуется.
- Play/native/device/visual/performance/боты — NOT_RUN. Известные P009 production selector и UI worldCamera этой проверкой не закрыты.

Продолжить существующую `feature/content-ce08` поверх управленческого commit этого review. Не пересоздавать ветку от dev и не терять подготовленные staging fragments. Актуальный промпт: `Prompts/CE08.md`, каноническая задача: `Tables/Task_Index.json`.
