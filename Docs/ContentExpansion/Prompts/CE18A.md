# Задание исполнителю — CE18A

Выполнять только после явной выдачи управляющим чатом. Эта карточка не разрешает начать остальные задачи.

Работай в полном Git-репозитории Idle-Build-Master. Прочитай актуальные AGENTS.md, Docs/Правки/Reports/FINAL_First_Iteration.md и Docs/ContentExpansion/Management.md, затем предметные источники ниже. При расхождении архивного снимка с принятым dev сообщи управляющему; старые архивы поверх проекта не распаковывай. R21 уже принят, R23 отменён.

Перед правками зафиксируй branch/base/head и git status. База — принятый dev на момент выдачи, включающий принятые зависимости. Исходный снимок v2: `11988248a2277793c9410d33538fb019e11ea5c9`. При отсутствующей зависимости останови зависимую работу и верни точный блокер. Не меняй геймдизайн, коэффициенты, цены или правила сохранений догадкой.

## CE18A — Техническая проверка контента, механик и сохранений

Фаза: D. Зависимости: CE13, CE17. Статус: ACCEPTED.

Ветка: `feature/content-ce18a`. Отчёт: `Docs/ContentExpansion/Reports/CE18A.md`.

**Цель и объём.** Проверить интегрированную цепочку и реальные файловые сохранения независимо от готовности арта. Управляемые фикстуры проверяют механику, но не доказывают естественную достижимость D280.

**Предметные источники.**

- `Docs/ContentExpansion/Contracts/Save_Scope.md`
- `Docs/Technical/04_Simulation_Contracts.md`
- `Docs/Technical/05_Persistence_and_Services.md`
- `Docs/Technical/R10_Implementation_Baseline.md`
- `Docs/Technical/R12_Implementation_Baseline.md`
- `Docs/Technical/R13_Implementation_Baseline.md`
- `Docs/Technical/R14_Implementation_Baseline.md`
- `Docs/Technical/R22_Bot_Harness.md`
- `Docs/Content/Powers.md`
- `Docs/Content/Locations_02_04.md`
- `Docs/Content/Collections.md`
- `Docs/Content/Items.md`
- `Docs/ContentExpansion/Contracts/Save_Transition.md (результат CE02S)`
- `Docs/ContentExpansion/Staging/CE07/README.md`
- `Docs/ContentExpansion/Reports/CE12_Review.md`
- `Docs/ContentExpansion/Reports/CE13_Review.md`
- `Docs/ContentExpansion/Reports/CE17_Review.md`

**ID / сущности.** 4 locations/40+4 stages; P001–P025; I001–I004; C001–C008; 16 Reset upgrade IDs; Schema7/Rules4/Numeric2/RNG1; content-expansion-v1; CollectionRules2; mandatory reset tuning hash; progressExpTier 0..28

**Файлы и выходные материалы.**

- `Tests/EditMode (scope only)`
- `Tools/Bots check/single-seed deterministic cases`
- `No production player saves`

**Порядок работы.**

1. Compile content and check unique IDs, every reference/weight/phase/role/stage
2. Run targeted encounter cases (weak/tank/control/high APS) and status source/primary target semantics; verify reward transactions exact once
3. Test Boss gates, compression, Overkill stopping, World completion/farming, reset direct without UI pause
4. Проверить версии/hash новой поставки, три поколения, безопасный отказ для несовместимых файлов без удаления/подмены, replay и double claims
5. Record concrete commands, commits/data hashes, counted cases and unresolved blockers
6. Проверить профиль новой версии через production codec/store в изолированной тестовой директории: roundtrip, rollback/readback, повтор записи после сбоя, поля CE02S, три совместимых поколения. Старые→новые миграции не требуются; не открывать профиль игрока и не подменять файловые тесты in-memory ботом.
7. Сверить P001–P025 и I001–I004 с независимыми ожидаемыми значениями, включая P013 expiry/stack, P014 смену цели, P016 независимость rolls, P020 HP ratio, P025 fatal-hit/death order. Проверить /sqrt(N), L²/N, compression и first/later run 7/6 choices.
8. Проверить cumulativeDamageTaken Schema7 из CE07 в файловом roundtrip/recovery: partial sum до порога, threshold crossing, reset/reload, crash/fault и отсутствие повторного начисления завершённого incoming action; missing/negative aggregate отклоняется.
9. Составить матрицу S01–S16 из Save_Transition: каждый пункт связать с конкретным тестом, командой и результатом; непроверенное явно NOT_RUN. Использовать реальные production codec/FileSaveStore и изолированные временные директории, включая три поколения, injected faults по SaveWriteStage, readback/rollback/retry и конкурирующую либо устаревшую запись согласно контракту. Контролируемый fault не называть реальным process crash или доказательством device durability.
10. Проверить принятый CE13: обязательный canonical progressExpTier 0..28; автоматические D10–280 once-only после triggering payout со старыми бонусами, несколько tier в порядке возрастания, новые бонусы со следующего payout, reset/reload/farm/replay без дублей. Schema7 без marker несовместима, без fallback/migration/изменения исходного файла. Проверить per-action achievements и cumulativeDamageTaken на принятом production binding.
11. Использовать адресные EditMode и ограниченные deterministic cases. Не запускать full suite, массовые кампании, Play/device и калибровку баланса. Не менять runtime, production asset, коэффициенты, версии или validation ради зелёного теста: найденный production blocker вернуть управляющему с воспроизведением и ожидаемым поведением. Исправления тестов/фикстур допустимы при независимом oracle.

**Арт.** Не блокируется CE15/CE16; не проверяет визуальную готовность.

**Локализация.** Проверка полноты RU/EN и UI bindings относится к CE18B.

**Сохранения.** Обязательны новые save/load, rollback/recovery и несовместимость без изменения файла. Миграция прежнего каталога не входит в приёмку.

**Проверки.** Explicit test evidence with no failed scoped cases and no unsupported guessed values; any failure is reported and addressed narrowly.

**Критерии приёмки.** Все адресные технические проверки проходят на принятой интеграции; сохранения подтверждены файловыми тестами по CE02S. Арт, Play/device, производительность и баланс не объявляются принятыми.

**Порядок исполнения.** Автономная волна 2026-11-02: независимые владельцы файлов; Git/Unity runner сериализует управляющий. См. Management.md и Autonomous_Decisions.md.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


## Сдача управляющему

Остановись на границе этой задачи. Сдай feature commit/head/base, git status и один отчёт по указанному пути: проблема/результат, изменённые файлы, ссылки на источники, точные команды проверок, passed/failed/NOT_RUN и оставшиеся ограничения. Для кода укажи проверенный commit/tree и source/data hashes; при изменениях после теста повтори затронутые проверки. Не выдавай подготовленную фикстуру за выполненный тест.

Не сливай в dev и не начинай следующую задачу: приёмку/интеграцию делает управляющий. Play Mode, native UI/device и массовые кампании не запускать вне явно выданной области и действующих разрешений AGENTS.md. Исторические результаты не считать новой проверкой.
