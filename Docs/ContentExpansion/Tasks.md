# Карточки задач расширения

Сгенерировано из Tables/Task_Index.json. Порядок выдачи и разрешённый параллелизм — Management.md; последнее поручение владельца приоритетнее исторической очереди.

## CE01 — Контрактный freeze, фактические ID и порядок интеграции

Фаза: A. Зависимости: нет. Статус: ACCEPTED.

Ветка: `feature/content-ce01`. Отчёт: `Docs/ContentExpansion/Reports/CE01.md`.

**Цель и объём.** Собрать неизменяемую матрицу current-dev ↔ approved-v1: 1→4 locations, 10→25 powers, I001→I004, C001–C008, gates 16 существующих reset lines. Снять риск перекрытия более раннего ошибочного C-плана; определить, кто имеет право писать общий `.asset`.

**Предметные источники.**

- `Docs/Content/{Powers,Locations_02_04,Items,Collections}.md`
- `Docs/Technical/R14_Implementation_Baseline.md`
- `AGENTS.md`
- `Docs/Правки/Reports/FINAL_First_Iteration.md`
- `Docs/Technical/R21_Shop_Visuals.md`

**ID / сущности.** P001–P025; I001–I004 → hobgoblin-bulwark/quarry-sigil/scout-charm/warden-heart; C001–C008; location-01..04; reset 16 lines

**Файлы и выходные материалы.**

- `Content/Authoring/GameContent.asset (READ)`
- `Scripts/Application/Collections.cs (READ)`
- `Scripts/Application/ResetProgression.cs (READ)`
- `Docs/Content/World_01_04_Ledger.json (READ)`
- `Новый документ mapping/ownership вне game sources`
- `Docs/ContentExpansion/Contracts/Content_Map.md (создать)`
- `Docs/ContentExpansion/Contracts/File_Ownership.md (создать)`

**Порядок работы.**

1. Зафиксировать фактические HEAD/branch/clean status принятого dev. Исходный снимок плана: 11988248a2277793c9410d33538fb019e11ea5c9; R21 принят и интегрирован (63400ee). Старые архивы не накладывать на рабочий репозиторий.
2. Сверить списки id и ссылки в существующих коде, SO, ledger; взять поздние Gear/Collections/R14; построить ID mapping без переименований
3. Назначить владельцев общих файлов и составить матрицу ID/hash/сохранённых ссылок для CE02S. Сначала закончить и принять CE01, затем выдавать CE02.
4. Пометить неизвестные значения/отложенные системы как gaps, не как open design

**Арт.** Инвентаризация art-ключей; рисунки не создавать.

**Локализация.** Проверить существующие RU/EN ID-ключи, только список отсутствующих.

**Сохранения.** Проверить сохранённые строки ID и Schema6/Rules3/Numeric2/RNG1; не менять версии.

**Проверки.** Статическая проверка наличия/уникальности ID, отсылок source↔runtime, ссылок на источники и версий; без Unity.

**Критерии приёмки.** Имеется одна утверждённая таблица соответствий и ownership; старые P026+/loc05+ исключены; неопределённости перечислены без новых чисел. Матрица построена по текущему репозиторию; входы CE02S и различия со снимком перечислены. Это инвентаризация, а не решение о миграции.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE02 — Аудит компилятора и минимальных effect primitives P011–P025

Фаза: A. Зависимости: CE01. Статус: ACCEPTED.

Ветка: `feature/content-ce02`. Отчёт: `Docs/ContentExpansion/Reports/CE02.md`.

**Цель и объём.** Для всех 15 утверждённых сил составить «семантика → имеющийся EffectTrigger/Operation → реально работающий handler → требуемый узкий extension». Никаких новых эффектов за пределами Content/Powers.md. Включить I002–I004 в ту же матрицу механизмов и владельцев.

**Предметные источники.**

- `Docs/ContentExpansion/Contracts/Content_Map.md`
- `Docs/ContentExpansion/Contracts/File_Ownership.md`
- `Docs/ContentExpansion/Contracts/Localization_Art_Map.md`
- `Docs/Content/Powers.md §P011–P025, §Project event and stat semantics`
- `Docs/GameDesign/03_Combat.md`
- `Docs/Technical/{02_Architecture_Decisions,04_Simulation_Contracts,R09_Large_Numbers_Contract}.md`
- `Docs/Content/Items.md`

**ID / сущности.** P011–P025; target/source/stat dependency graph; действующие P001–P010 (regression)

**Файлы и выходные материалы.**

- `Scripts/Authoring/GameContentAsset.cs`
- `Scripts/Domain/{ContentCatalog,CombatStatResolver,CombatEventProcessor,CombatMath}.cs`
- `Scripts/Application/Catalog*Policy.cs`
- `Scripts/Application/{CombatTimeline,EffectLifetimeController,CombatBuildTransition}.cs`
- `Docs/ContentExpansion/Contracts/Effect_Matrix.md (создать)`

**Порядок работы.**

1. Сверить Authored `EffectRecord` и compiler с `EffectDefinition`: целевые trigger, probability, cooldown, duration, child effects
2. Разделить data-only/handler extensions: P014 dynamic missing-target factor; P016/P020/P021 timed debuffs; P023 heal; P025 on-death packet и т.д.
3. Зафиксировать event origin, mitigated ResolvedDamage, stat dependency, target, stacking, offline & saved lifetime для каждого
4. Описать compatibility/save fields, тестовые boundary fixtures и единый code-owner для дальнейшего CE04

**Арт.** Не требуется.

**Локализация.** Только список описаний/длительностей для будущего CE14.

**Сохранения.** Определить, какие новые instance/timer fields требуют schema/revision, не назначать их без проверки R12–R14.

**Проверки.** Code/read-only matrix, API/enum audit, отсутствие дублирования формул; для любого TBD есть точный контракт, не самостоятельно выбранное число.

**Критерии приёмки.** Матрица 15/15 и план минимального handler set, ни одна механика IS не выдается за подтверждённую без источника; исходники на этапе аудита неизменны. Также проверены три предмета; описан формат staging и граница API для CE04, перечислены все затрагиваемые сохраняемые поля.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE02S — Контракт сохранений новой версии без миграции старых профилей

Фаза: A. Зависимости: CE01, CE02. Статус: ACCEPTED.

Ветка: `feature/content-ce02s`. Отчёт: `Docs/ContentExpansion/Reports/CE02S.md`.

**Цель и объём.** По решению владельца совместимость старых/test сейвов не нужна. Зафиксировать версии/hash, сохранение и загрузку новой версии, атомарную запись/recovery и безопасное отклонение несовместимых данных. Только контракт и сценарии, без реализации и без изменения номеров версий в игре.

**Предметные источники.**

- `Docs/ContentExpansion/Contracts/Save_Scope.md`
- `Docs/ContentExpansion/Contracts/Content_Map.md`
- `Docs/ContentExpansion/Contracts/Effect_Matrix.md`
- `Docs/ContentExpansion/Contracts/File_Ownership.md`
- `Docs/ContentExpansion/Reports/CE02_Review.md`
- `Docs/Economy/01_Offline_Farming.md`
- `Docs/Technical/00_Architecture_Requirements.md`
- `Docs/Technical/05_Persistence_and_Services.md`
- `Docs/Technical/R10_Implementation_Baseline.md`
- `Docs/Technical/R12_Implementation_Baseline.md`
- `Docs/Technical/R13_Implementation_Baseline.md`
- `Docs/Technical/R14_Implementation_Baseline.md`
- `Docs/Content/Powers.md`

**ID / сущности.** Новые P011–P025/I002–I004 и эффекты; текущая исходная база Schema6/Rules3/Numeric2/RNG1; версии и mechanicalHash новой поставки

**Файлы и выходные материалы.**

- `Docs/ContentExpansion/Contracts/Save_Transition.md (создать)`
- `Scripts/Infrastructure/UnityJsonSaveCodec.cs (READ)`
- `Scripts/Application/SaveSnapshotDto.cs и SavePorts.cs (READ)`
- `Существующие verified save store и compatibility guards (READ; без расширения legacy chains)`

**Порядок работы.**

1. Прочитать решение Save_Scope.md и текущие DTO/codec/store. Зафиксировать исходные версии; предложить необходимые изменения версий и правило вычисления/проверки нового contentVersion/mechanicalHash. Старые hashes ради миграции не восстанавливать.
2. Определить матрицу загрузки: валидный сейв новой версии; старый каталог или неподдержанная версия/hash; повреждённый файл; совместимые резервные поколения. Явный отказ не удаляет, не перезаписывает и не подменяет профиль.
3. Для профиля новой версии перечислить roundtrip-инварианты боя/HP/эффектов/expiry/таймеров/RNG, offers/credits, run/account progression, gear/queue, claims/wallet/shop/carry/ad/offline/trusted time. Учитывать новые поля из Effect_Matrix и запрет save mid-action.
4. Сохранить обычные открытия сил в новой игре и неизменность уже сгенерированного offer при reload. Не проектировать ретроспективные открытия или перенос достижений из прежнего каталога.
5. Описать validate → verified write → readback → activate, три поколения, повтор после сбоя, recovery и различие повреждения/несовместимости. Не расширять legacy migration; существующие R12–R14 специально не демонтировать.
6. Составить точные сценарии: new-save roundtrip, reload после expiry/действия, duplicate claims/retry, несовместимый hash/version без изменения байтов, ошибки записи до/после публикации и recovery из совместимых поколений. Реализация CE04/CE12, обычные открытия CE13, файловые проверки CE18A.

**Арт.** Нет.

**Локализация.** Диагностика несовместимости должна использовать существующий путь ошибок; UI не проектировать.

**Сохранения.** Старые/test профили переносить не требуется. Для профиля новой версии обязательны сохранность состояния/прав, атомарность и recovery. Несовместимый профиль не удалять и не подменять; hash не обходить. Неизвестное поведение новой версии вернуть управляющему.

**Проверки.** Чтение актуальных DTO/validator/codec/store и сопоставление с контрактом и ожидаемыми результатами. Не открывать реальные профили; не запускать миграцию или игровые тесты в этой документальной задаче.

**Критерии приёмки.** Есть точный контракт версий/hash новой поставки, roundtrip-инвариантов, отказа и сбоев без TBD, влияющего на CE04/CE12. Миграция прежнего каталога и ретроспективные открытия явно исключены; принято управляющим.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE04 — Минимальная реализация approved effect primitives

Фаза: B. Зависимости: CE02S. Статус: ACCEPTED.

Ветка: `feature/content-ce04`. Отчёт: `Docs/ContentExpansion/Reports/CE04.md`.

**Цель и объём.** Реализовать только отсутствующие из матрицы CE02 handler/event primitives для существующих P011–P025 и I002–I004 без расширения контентных коэффициентов. При возможности переиспользовать текущие каталожные политики.

**Предметные источники.**

- `Docs/ContentExpansion/Contracts/Effect_Matrix.md`
- `Docs/ContentExpansion/Contracts/File_Ownership.md`
- `Docs/ContentExpansion/Reports/CE02S_Review.md`
- `Docs/ContentExpansion/Contracts/Save_Scope.md`
- `Docs/Content/Powers.md §P011–P025 и семантики`
- `Docs/Content/Items.md`
- `Docs/GameDesign/03_Combat.md`
- `Docs/Technical/02_Architecture_Decisions.md`
- `Docs/Technical/R14_Implementation_Baseline.md`
- `Docs/ContentExpansion/Contracts/Save_Transition.md (результат CE02S)`

**ID / сущности.** P014 missing target multiplier, P016 two independent debuffs, P020 target VIT, P021 source AS, P023 on-hit heal, P025 death packet; статовые зависимости I002–I004

**Файлы и выходные материалы.**

- `Scripts/Domain/{CombatEventProcessor,CombatStatResolver,ContentCatalog}.cs`
- `Scripts/Application/{Catalog*Policy,CombatTimeline,EffectLifetimeController,CombatBuildTransition}.cs`
- `Scripts/Authoring/GameContentAsset.cs (только согласованная schema extension, единый owner)`
- `Tests/EditMode (new narrow cases)`
- `Scripts/Application/SaveSnapshotDto.cs (model/validators по CE02S; без legacy migration)`

**Порядок работы.**

1. По матрице CE02 закрыть только реально отсутствующие event operations; не менять уже работающие P001–P010
2. Сохранить deterministic RNG + order by IDs, reaction recursion guard, committed ResolvedDamage, target/source и HP ratio on stat change
3. Гарантировать duration/cooldown/stack preserved & serialized где необходимо; отсутствие нового enum без оправданной потребности
4. Подготовить scoped tests, не менять GameContent.asset до CE12
5. Зафиксировать окончательный формат staging/API. Сохраняемые поля и валидаторы реализовать только по принятому Save_Transition; если аудит выявил новый случай, сначала вернуть контракт на проверку.
6. Проверить fixture-каталог всех 18 сущностей через реальный compiler и handlers; GameContent.asset остаётся неизменным. Финальный формат fragment/API записать в Docs/ContentExpansion/Contracts/Effect_Implementation.md для CE05–CE08/CE12.
7. Целевой save contract: Schema7/Rules4/Numeric2/RNG1, content-expansion-v1; границы CE04/CE12 — Save_Transition и CE02S_Review. Каждый новый mechanical selector/basis включить в hash. Не сохранять partial causal actions и не добавлять миграцию.
8. Выполнить компиляцию и адресные автоматические проверки новых обработчиков, save/load эффектов и регрессий P001–P010/I001. Сохранить воспроизводимые команды, runner, точные counts/failures, commit/source/data hashes и NOT_RUN для оставшихся S-сценариев.

**Арт.** Нет; не создавать эффекты отложенных Crit/DoT/AoE.

**Локализация.** Строки отображения ошибок/таймеров по существующим RU/EN rules; CE14 UI.

**Сохранения.** Поля новых эффектов/expiry и battle RNG сериализуются и валидируются по CE02S для новой версии. Миграция старого каталога не требуется; несовместимое отклоняется безопасно.

**Проверки.** Unit tests on P014 change-target, P016 independent rolls, P020 live HP rebase, P023 cap, P025 no recursive proc, existing P005 cooldown; deterministic repeat. Обязательно: независимые RNG draws P016, P013 stacks/expiry, P019/P025 recipient mitigation, P021 incoming-source target, fatal-hit eligibility, сохранность P007 и isolated new-effect roundtrip. Не запускать Play/native/device или массовую кампанию.

**Критерии приёмки.** Каждый новый handler имеет конкретный approved источник; P001–P010 outcomes не меняются; не возникает механики power levels/mastery/rarity.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE03 — Воспроизводимые data-fixtures мира 02–04

Фаза: A–B. Зависимости: CE01. Статус: ACCEPTED.

Ветка: `feature/content-ce03`. Отчёт: `Docs/ContentExpansion/Reports/CE03.md`.

**Цель и объём.** Из утверждённых `Locations_02_04.md` и `World_01_04_Ledger.json` подготовить stage/encounter/enemy/boss/bossCycle/milestone manifests без изменения чисел: 3 locations, 30 ordinary +3 boss stages, 300 ordinary source profiles, 910 ordinary actors +3 bosses.

**Предметные источники.**

- `Docs/Content/Locations_02_04.md`
- `Docs/Content/World_01_04_Ledger.json`
- `Docs/Content/Tools/world_baseline.mjs (проверить воспроизводимость в CE03, не менять формулы)`
- `Docs/GameDesign/06_World_and_First_Version.md`

**ID / сущности.** location-02/03/04; 02:100 ordinary profiles/240 actors; 03:100/310; 04:100/360; bossDepth D140/D210/D280

**Файлы и выходные материалы.**

- `Отдельные fixture tables/JSON (никаких одновременных правок GameContent.asset)`
- `Read-only GameContent.asset and GameContentAsset.cs for serialization mapping`

**Порядок работы.**

1. Проверить формулы P,L, role coefficients, per-enemy sqrt(N), L² EXP и ItemLevel=floor(L)
2. Зафиксировать `ceil(10*i/R)` compression source order, source10 offline farm, stage8 E и boss gate transitions
3. Сформировать deterministic ID manifest, источник каждого поля, diff со 01 baseline
4. Разделить пакеты CE09/CE10/CE11 и commit/merge окна для единого CE12

**Арт.** Только ссылки на существующие/заказываемые themes; не создавать новую пятую локацию.

**Локализация.** Список 3 названий локаций, 15 archetype labels, 3 boss labels RU/EN для CE14.

**Сохранения.** Все старые ID 01 неизменны; новые ID не наследуют индекс массива, сохранённые source references проверяются.

**Проверки.** Статические counts 100/100/100 ordinary, 240/310/360 actors, 3 bosses; конечный 10-й слот и boss milestone; одинаковые формулы/ledger.

**Критерии приёмки.** Все новые числа буквально трассируются к docs/ledger; zero additions to Economy/Reset/Shop; staging разрешён к дальнейшей интеграции.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE05 — Подключение P011–P013 как данных и world-unlocks

Фаза: B. Зависимости: CE04. Статус: ACCEPTED.

Ветка: `feature/content-ce05`. Отчёт: `Docs/ContentExpansion/Reports/CE05.md`.

**Цель и объём.** Подготовить три approved Power определения + эффекты и открытия: P011 Dragon Breath (D80), P012 Domination (D90), P013 Pain-Forged Strength (D100); без собственной переоценки множителей.

**Предметные источники.**

- `Docs/Content/Powers.md §P011–P013`
- `Docs/Content/Locations_02_04.md §Milestones`
- `Docs/GameDesign/06_World_and_First_Version.md`
- `Docs/ContentExpansion/Contracts/Effect_Implementation.md`
- `Docs/ContentExpansion/Fixtures/CE03/README.md`
- `Docs/ContentExpansion/Fixtures/CE03/location-02.json`

**ID / сущности.** P011,P012,P013; D80/D90/D100; локация02 P14/28/43 (normalized)

**Файлы и выходные материалы.**

- `Staging P011-P013 effects/records`
- `GameContent.asset только через CE12`
- `Power presentation RU/EN через CE14`

**Порядок работы.**

1. Записать точные эффекты/trigger/proc/EXP semantics from approved table
2. Указать ID/expiry/target/source/order зависимости CE04
3. Связать milestone unlock, не создавать немедленно owned Power и не мутировать saved offer
4. Добавить фикстуры на D threshold crossing/compression and save offer persistence
5. Разделить evidence: staging подготовлен / компилируется / поведение проверено. Для приёмки нужны все три на принятой реализации CE04, а не только JSON-фикстура.

**Арт.** Три читаемые иконки power; CE15, без редкости/уровней.

**Локализация.** Полные RU/EN имена и descriptions, не только preview label.

**Сохранения.** Unlocked/owned/pending offers после reset сохранять в соответствии с действующей моделью; нет лишних grants.

**Проверки.** P011 block bypass; P012 incoming self-attack + EXP×10; P013 timed STR×1.1/5s incoming hits and group triggers.

**Критерии приёмки.** 3/3 ID трассируются в source; P011–013 не копируются в другой PowerID/Collection; source milestones проверяются.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE06 — P014–P019 + achievement gates

Фаза: B. Зависимости: CE04. Статус: ACCEPTED.

Ветка: `feature/content-ce06`. Отчёт: `Docs/ContentExpansion/Reports/CE06.md`.

**Цель и объём.** Подготовить шесть approved Power effect records, threshold unlock events и tests: P014 STR by missing target HP, P015 AGI/MaxDamage, P016 timed AS/Ev, P017 Accuracy→MinDamage, P018 Stone Form, P019 incoming reflect.

**Предметные источники.**

- `Docs/Content/Powers.md §Stat-achievement unlocks, §Effects for P014–P025`
- `Docs/GameDesign/04_Powers_Builds.md`
- `Docs/GameDesign/03_Combat.md`
- `Docs/ContentExpansion/Contracts/Effect_Implementation.md`
- `Docs/ContentExpansion/Staging/CE05/README.md`

**ID / сущности.** P014–P019: total STR1000; AGI10000/1000 (P015/P016); Acc1000; Block1000/10000

**Файлы и выходные материалы.**

- `Staging P014–P019 records`
- `Approved achievement thresholds in Application; интеграция CE13`
- `Tests/EditMode fixtures without shared GameContent edit`

**Порядок работы.**

1. Проверить порядок magnitude/target in stat graph и avoiding cycles
2. P014 uses committed target HP, before next snapshot; P016 two independent rolls/1 sec; P017 one-way Acc conversion
3. Permanent unlock from fully resolved stat maxima, not raw purchases; owned only after chosen
4. Проверить save/pending offer semantics на принятых обработчиках CE04; записать их commit в evidence
5. Разделить evidence: staging подготовлен / компилируется / поведение проверено. Для приёмки нужны все три на принятой реализации CE04, а не только JSON-фикстура.

**Арт.** Шесть иконок согласно P-ID, можно подготовить art в CE15.

**Локализация.** Шесть RU/EN имён и описаний + точные source/achievement labels.

**Сохранения.** Account ever-unlock persists; temporary high stat snapshot should unlock once; rewards do not replay after load/reset.

**Проверки.** 6/6 Power definitions; tested thresholds and target-switch, no reroll/duplicate; multi-enemy policy source-target unaffected.

**Критерии приёмки.** Пакет staged ready to CE12/CE13, no new skill families, unchanged accepted multipliers.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE07 — P020–P025 + achievement gates

Фаза: B. Зависимости: CE04. Статус: ACCEPTED.

Ветка: `feature/content-ce07`. Отчёт: `Docs/ContentExpansion/Reports/CE07.md`.

**Цель и объём.** Подготовить шесть approved Power records: P020 Crippling Presence, P021 Calm Guard, P022 Healing Focus, P023 Blood Drinker, P024 Mirror Veil, P025 Radiation Curse и соответствующие статовые/damage taken unlocks.

**Предметные источники.**

- `Docs/Content/Powers.md §P020–P025 + §Project event and stat semantics`
- `Docs/GameDesign/03_Combat.md`
- `Docs/GameDesign/06_World_and_First_Version.md`
- `Docs/ContentExpansion/Contracts/Effect_Implementation.md`
- `Docs/ContentExpansion/Staging/CE06/README.md`

**ID / сущности.** P020 VIT1000; P021 VIT10000; P022 Regen100000; P023 DEX1000000; P024 Evasion100000; P025 DamageTaken10000

**Файлы и выходные материалы.**

- `Staging P020–P025 records`
- `Application unlock condition fixtures`
- `GameContent.asset via CE12 only`
- `Presentation via CE14`

**Порядок работы.**

1. Encode P020 target VIT temporary; P021 source enemy AS; P022 passive dmg tradeoff; P023 heal on resolved hit
2. P024 independent redirect semantics; P025 reflect/bypass/fatal death to primary only
3. DamageTaken accumulation uses resolved incoming damage, not actual HP lost; preserve unlock after reset
4. Test proc cooldown, downed prevention, death packet ровно 2×снимок MaxDamage до очистки баффов; без выдуманного лимита урона & no AoE/Overkill/reactions
5. Разделить evidence: staging подготовлен / компилируется / поведение проверено. Для приёмки нужны все три на принятой реализации CE04, а не только JSON-фикстура.

**Арт.** Шесть power icons after content ID validation.

**Локализация.** Six RU/EN descriptions including source/duration/target.

**Сохранения.** Achievement once-ever account; stable save of temporary debuffs; safe power carry ownership.

**Проверки.** All six unique P-ID/conditions, no recursion, no unresolved runtime enum, no duplicate reward; no XP from Power unlock itself.

**Критерии приёмки.** Approved effects exactly matched; deferred Crit/DoT/AoE/Power levels excluded.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE08 — Именные I002–I004: fixed effects + independent loot

Фаза: B. Зависимости: CE02, CE04. Статус: ACCEPTED.

Ветка: `feature/content-ce08`. Отчёт: `Docs/ContentExpansion/Reports/CE08.md`.

**Цель и объём.** Описать/реализовать 3 named-item definitions и их fixed-only effects, независимые Stage8 5% rolls, ItemLevel=floor(sourceDepth), никаких procedural affixes on named; связать runtime ID с approved I-ID.

**Предметные источники.**

- `Docs/Content/Items.md`
- `Docs/Content/Locations_02_04.md §Loot`
- `Docs/GameDesign/05_Gear.md (2026-10-28/29)`
- `Docs/Content/Collections.md`
- `Docs/ContentExpansion/Contracts/Effect_Implementation.md`
- `Docs/ContentExpansion/Staging/CE07/README.md`
- `Docs/ContentExpansion/Reports/CE08_Review.md`
- `Docs/ContentExpansion/Contracts/File_Ownership.md`

**ID / сущности.** I002=quarry-sigil (Accessory; MaxDamage +=2×DEX before max multipliers); I003=scout-charm (Accessory; Accuracy×2, Evasion×2); I004=warden-heart (Chest; MaxHP×1.5, Regen×2)

**Файлы и выходные материалы.**

- `Staging item definitions/reward profile snippets`
- `Scripts/Application/ProceduralGearGenerator.cs (READ/if necessary narrow change)`
- `GameContent.asset via CE12`
- `Equipment/World presentation CE14–16`
- `Scripts/Application/EquipmentDecisions.cs, CombatBuildTransition.cs, RelativeCombatClockAdjustment.cs, Collections.cs — узкое разрешение CE08 rework: согласование retained hero после завершения encounter; адресные EditMode tests`

**Порядок работы.**

1. Обеспечить fixed effects и правильный слой статов, current HP ratio on equip/unequip
2. Stage8 procedural 35% independent from named 5%; separate two grants if both roll
3. Сохранить I001, 6 slots, no inventory/auto equip, queue newest-first и sell=ItemLevel EXP one-shot
4. Проверить source Stage8 linkage and physical item identity vs first-discovery Collections
5. Исправить stale MaxHP после equip I004 и claim C008 в завершённом inactive encounter с retained actors. Согласовать derived stats/HP ratio/anchors общей transition policy, не запускать бой и не создавать новые attack events.
6. Заменить два expected-rejection repro успешными Schema7 encode/decode roundtrip tests после реального ResolveEncounterClear; проверить следующее encounter, отсутствие повторных grants/claims и атомарность отказа без обязательной policy.
7. Проверить active, downed и empty-actor/new-run states; сохранить существующие clock/HP semantics. Не ослаблять Schema7 validation, не удалять actors/профили и не начинать следующий бой ради обхода ошибки.

**Арт.** Три item icons + special effect icons if needed; C006–C008 используют те же item images.

**Локализация.** RU/EN имена предметов и эффектов в equipment, world и C006–C008.

**Сохранения.** Same equipped instance ID/affixes on carry; newly acquired item event one time; no extra claim/grant from load. После equip/claim на завершённом encounter Schema7 roundtrip обязан проходить; это блокер CE08, не отложенная CE12/CE13 интеграция.

**Проверки.** Deterministic independent drops; dual-drop C004 counts two; I002/3 Accessory mutual exclusion; I004 HP ratio preserved; sale once. Обязательны успешные completed-encounter equip/claim roundtrips, active/downed/empty-state regression и отсутствие оживления/новых атак в inactive combat; targeted shared-transition regressions.

**Критерии приёмки.** Все 3 ID есть, 5% independent and no affixes; gear/queue/reset guarantees R14 не изменены. Два known-rejection tests заменены проверкой корректного save/load завершённого encounter. Все затронутые адресные регрессии проходят; отказ загрузки легального состояния не считается PASS критерия.

**Порядок исполнения.** Последовательно, только CE08 REWORK в существующей feature/content-ce08. Base dev 5e76475913c7fa0766bc106b1a811ae7495847ad, проверенная сдача a3c6f856ff14f1d980ac658ced260bbd4564a753; продолжить поверх управленческого review commit, не пересоздавать ветку. Узкое разрешение общих файлов закреплено в File_Ownership; прочие механизмы CE04 и production CE12/CE13 не расширять. Merge выполняет управляющий.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE09 — Подготовить Location 02 Iron Quarry

Фаза: B. Зависимости: CE03, CE05, CE08. Статус: ACCEPTED.

Ветка: `feature/content-ce09`. Отчёт: `Docs/ContentExpansion/Reports/CE09.md`.

**Цель и объём.** Полный staged пакет location-02: 10 ordinary stages (10 source profiles каждая) + boss; 240 ordinary enemy actors; Boss2 Quarry Overseer с утверждёнными фазами, rewards, unlock.

**Предметные источники.**

- `Docs/Content/Locations_02_04.md §Role/Stage/Boss/Milestones`
- `Docs/Content/World_01_04_Ledger.json location-02`
- `Docs/ContentExpansion/Fixtures/CE03/README.md`
- `Docs/ContentExpansion/Staging/CE05/README.md`
- `Docs/ContentExpansion/Staging/CE08/README.md`
- `Docs/ContentExpansion/Contracts/Effect_Implementation.md`
- `Docs/ContentExpansion/Contracts/File_Ownership.md`

**ID / сущности.** location-02.stage-01..10, location-02.boss, boss D140; Stage8 I002; C006 source; unlock Compression and Location03 after boss2

**Файлы и выходные материалы.**

- `Staging location02 records; owner not GameContent.asset`
- `BossCycle/RewardRecord proposals based on selected tables`
- `Boss/ordinary UI asset index`
- `Scripts/Application/GameSession.cs — принятый узкий current-run gate / cross-location Auto Push fix; Reports/CE09_Review.md`

**Порядок работы.**

1. Записать AB.. compositions exact ledger, role B/F/A/S/E and distances near→far
2. Boss2 STR/VIT/AGI/DEX ratios and 6s/×3/12/6s/×0.25, stun0.2
3. 100 ordinary profiles and 240 actors; EXP per battle L², /N per actor, guaranteed boss item
4. World milestone P011–13 and D101 choice; compression source slots reach 10
5. Использовать принятые CE03 location-02 fixture и CE08 I002/Stage8 reward snippets; не дублировать их определения или менять source IDs. Fallback stats получать настоящими CombatStatResolver/CombatMath с compiled BalanceCatalog, не копировать формулы и не подставлять display-only числа.
6. Проверить staged compile, source linkage, реальные reward/clear transactions и boss cycle; permanent discovery не обходит current-run boss gate. Подготовить RU/EN labels и art index для CE14/CE15, без production presentation integration.

**Арт.** Quarry role palettes/enemy silhouettes and one boss from CE15; reuse when possible.

**Локализация.** Quarry Worker/Tunnel Runner/Quarry Guard/Tunnel Runt/Quarry Enforcer + boss RU/EN.

**Сохранения.** IDs immutable, permanent Boss2 access once; no reset skip on discovery.

**Проверки.** Ledger parity 100/240; boss rewarded once per run, no C003 credit; gate L03 after boss2. Независимые Stage8 .35/.05 брать из CE08; проверить compression selected source и no skipped rewards, отсутствие обхода current-run gates после reset, отсутствие повторной награды за повторную обработку одного clear.

**Критерии приёмки.** Location02 staged fully without changed balance or GameContent merge; ready for CE12.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему. Только Location02 staging и адресные tests/adapters; общий GameContent.asset, stamp/hash binding и production integration остаются CE12/CE13. Не начинать Location03/04, не менять ledger, generator, баланс или shared runtime без адресного решения управляющего.


---

## CE10 — Подготовить Location 03 Raider Pass

Фаза: B. Зависимости: CE03, CE08, CE09. Статус: ACCEPTED.

Ветка: `feature/content-ce10`. Отчёт: `Docs/ContentExpansion/Reports/CE10.md`.

**Цель и объём.** Полный staged пакет location-03: 10 ordinary stages + boss, 100 ordinary profiles, 310 ordinary enemy actor records, boss3 and Overkill unlock.

**Предметные источники.**

- `Docs/Content/Locations_02_04.md §Location3, Boss3`
- `Docs/Content/World_01_04_Ledger.json location-03`
- `Docs/ContentExpansion/Fixtures/CE03/README.md`
- `Docs/ContentExpansion/Staging/CE08/README.md`
- `Docs/ContentExpansion/Staging/CE09/README.md`
- `Docs/ContentExpansion/Reports/CE09_Review.md`
- `Docs/ContentExpansion/Contracts/File_Ownership.md`

**ID / сущности.** location-03.stage-01..10, location-03.boss at D210; Stage8 I003; C007 source; boss3 Overkill

**Файлы и выходные материалы.**

- `Staging location03 records; no shared SO`
- `Separate snapshot tests/visual map IDs`

**Порядок работы.**

1. Transfer FF/FB/SSSS/AFF and remaining exact stage composition from ledger
2. Boss3 ratios 1.3/1.8/1.4/1.3, 8s/×2/10 hits/5s/×0.5 and stun0.2
3. Ordinary EXP L², enemy /sqrt(N), on-farm slot10; milestones D151/201 choices
4. Only Boss2 clear this run permits Location03; Boss3 opens Location04/Overkill
5. Использовать CE03 location-03 и CE08 I003/Stage8 snippets без дублей и смены source IDs. Взять CE09 reference-composed package/compiler adapter как образец; fallback stats вычислять настоящими CombatStatResolver/CombatMath, не копировать формулы или display-only числа.
6. Проверить Boss2→Location03 и Boss3→следующий endpoint при Auto Push ON/OFF, после reset/reload; использовать принятый общий GameSession gate, не переизобретать его. Для следующей границы допустим явно помеченный synthetic witness, не поставка CE11.
7. Overkill access открывается после Boss3 без бесплатного уровня; проверить остановку на обязательном боссе и отсутствие повторных наград. RU/EN и art index передать CE14/CE15; production binding остаётся CE12/CE13.

**Арт.** Raider roles and boss distinctive but within existing style.

**Локализация.** Five enemy role labels and Raider Captain RU/EN.

**Сохранения.** No current-run Boss2 skip from permanent unlock; no duplicate boss reward on revisit.

**Проверки.** Ledger parity 100/310; Overkill not jumping across mandatory Boss; no C003 for Boss3. Staged compile; fallback/source parity; .35/.05 Stage8 independent drops from CE08; current-run gates/reset/reload and Auto Push ON/OFF; Boss3 timeline and no duplicate rewards.

**Критерии приёмки.** Location03 staged, no invented PvP/Rogue/Slayer actions.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему. Только Location03 staging/tests/adapters. Не менять общий GameContent.asset, ledger, generator, баланс, production wiring или shared runtime без адресного решения управляющего. Не начинать Location04. Реальная проходимость/темп и Play/device/боты не входят в выдачу.


---

## CE11 — Подготовить Location 04 Ash Citadel

Фаза: B. Зависимости: CE03, CE08, CE10. Статус: ACCEPTED.

Ветка: `feature/content-ce11`. Отчёт: `Docs/ContentExpansion/Reports/CE11.md`.

**Цель и объём.** Полный staged пакет location-04: 10 ordinary stages + final authored Boss4, 100 ordinary profiles, 360 ordinary actor records; four Stat Amplifier gates.

**Предметные источники.**

- `Docs/Content/Locations_02_04.md §Location4, Boss4`
- `Docs/Content/World_01_04_Ledger.json location-04`
- `Docs/GameDesign/06_World_and_First_Version.md §After Boss 4`
- `Docs/ContentExpansion/Fixtures/CE03/README.md`
- `Docs/ContentExpansion/Staging/CE08/README.md`
- `Docs/ContentExpansion/Staging/CE10/README.md`
- `Docs/ContentExpansion/Reports/CE10_Review.md`
- `Docs/ContentExpansion/Contracts/File_Ownership.md`

**ID / сущности.** location-04.stage-01..10, location-04.boss at D280; I004/C008; Boss4 unlock four amp lines

**Файлы и выходные материалы.**

- `Staging location04 records; no shared SO`
- `Existing Boss4/World end-boundary logic queries`
- `Scripts/Application/GameSession.cs — принятый terminal AutoPush=false fix; Reports/CE11_Review.md`

**Порядок работы.**

1. Transfer exact AAB/FFSS/AFF/SSSSSS/... composition from ledger and 100 profiles
2. Boss4 ratios 1.35/2.5/0.85/1.25, 6s/×4/20 hits/8s/×0.2, stun0.2
3. Milestone D251 choice; D280 terminal depth and Boss4 clear tracked once
4. After Boss4 stop Auto Push, retain state, allow farming accessible ordinary stages/reset, no invented fifth destination
5. Использовать CE03 location-04 и CE08 I004/Stage8 snippets без дублей и смены source IDs; CE10 reference-composed adapter как основу. Fallback stats вычислять настоящими CombatMath/CombatStatResolver с compiled BalanceCatalog, не display-only числами или копиями формул.
6. Проверить Boss3→Location04 при Auto Push ON/OFF, reset/reload и запрет обхода current-run Boss через permanent discovery. Использовать принятый GameSession gate.
7. Проверить настоящий gameplay loop после Boss4 повторными Advance: остаётся completed Boss snapshot, нет нового encounter/повторных EXP/items или выдуманной пятой локации; доступны ручной farm обычной стадии и reset. Проверить остановку Overkill перед обязательным Boss4.
8. Четыре Stat Amplifier access открываются только после Boss4, без бесплатных уровней, сохраняются после reset; сам current-run доступ к Location04 после reset закрыт. RU/EN и art index передать CE14/CE15; production binding остаётся CE12/CE13.

**Арт.** Citadel role palettes + Warden boss silhouette, no lava system.

**Локализация.** Five role names and Citadel Warden RU/EN.

**Сохранения.** No reset auto start at L4; preserve completed Boss4 gate and run progress.

**Проверки.** Ledger 100/360; no silent L05; can farm afterward; no C003 credit Boss4. Staged compile, source/fallback parity, 101 reward profiles including CE08 Stage8; Boss4 timeline/downed/save; terminal loop idle without duplicate rewards; four amplifier access gates; current-run reset/reload and manual farm.

**Критерии приёмки.** Location04 staged using approved definitions only.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему. Только Location04 staging/tests/adapters. Не менять shared runtime, GameContent.asset, ledger, generator, баланс или production wiring без адресного решения управляющего. Обнаруженный runtime blocker вернуть управляющему, не скрывать ожидаемым отказом. CE12, Play/device/боты не начинать.


---

## CE12 — Единая компиляция GameContent и world traversal до D280

Фаза: C. Зависимости: CE04, CE05, CE06, CE07, CE08, CE09, CE10, CE11, CE02S. Статус: ACCEPTED.

Ветка: `feature/content-ce12`. Отчёт: `Docs/ContentExpansion/Reports/CE12.md`.

**Цель и объём.** Интегрировать утверждённые fragments в GameContent.asset: 4 locations, 40+4 stages, 400+4 encounters, P001–P025, I001–I004. Подключить новые версии/hash и сохранения по CE02S без миграции прежнего каталога.

**Предметные источники.**

- `Docs/ContentExpansion/Contracts/Save_Scope.md`
- `Docs/Content/{World_01_04_Ledger.json,Locations_02_04.md,Powers.md,Items.md}`
- `Docs/GameDesign/06_World_and_First_Version.md`
- `Docs/Technical/{R10_Implementation_Baseline,R12_Implementation_Baseline,R14_Implementation_Baseline}.md`
- `Docs/ContentExpansion/Contracts/Save_Transition.md (результат CE02S)`
- `Docs/ContentExpansion/Contracts/Effect_Implementation.md`
- `Docs/ContentExpansion/Fixtures/CE03/README.md`
- `Docs/ContentExpansion/Staging/CE05/README.md`
- `Docs/ContentExpansion/Staging/CE06/README.md`
- `Docs/ContentExpansion/Staging/CE07/README.md`
- `Docs/ContentExpansion/Staging/CE08/README.md`
- `Docs/ContentExpansion/Staging/CE09/README.md`
- `Docs/ContentExpansion/Staging/CE10/README.md`
- `Docs/ContentExpansion/Staging/CE11/README.md`
- `Docs/ContentExpansion/Reports/CE11_Review.md`
- `Docs/ContentExpansion/Contracts/File_Ownership.md`

**ID / сущности.** location01..04, P001..025, I001..004/runtime, all referenced bossCycles/loot/rewardProfiles, 16 reset lines remain

**Файлы и выходные материалы.**

- `Content/Authoring/GameContent.asset (EXCLUSIVE OWNER)`
- `Content/Authoring/Tuning/BalanceTuning.asset (only if already authored approved values need data)`
- `Scripts/Authoring/GameContentAsset.cs`
- `Scripts/Application/{StageTraversal,CatalogGameplayLoop}.cs`
- `Tests/EditMode`
- `Scripts/Infrastructure/UnityJsonSaveCodec.cs и существующий compatibility/store путь (только по CE02S)`
- `Фактический production bootstrap/composition root и VersionStamp binding — только атомарное подключение compiled expansion catalog и strict codec по CE02S`

**Порядок работы.**

1. Merge CE09/10/11 world once, CE05–07 power definitions and CE08 items/reward rolls, ensure unique stable IDs
2. Собрать boss cycles и 3 новых mandatory boss gates; сохранить исходные milestones Location01. Подготовить точные данные/сопоставление 28 account Progress EXP milestones D10..280 для CE13; сами once-only grants и observation wiring относятся CE13, не вводить выдуманный enum ordinal.
3. Finish progression to D280 with all original choice credits, 1st-run special and saved offers without double credit
4. Compile and validate cross-references, missing/duplicate IDs, no negative/NaN/prob sum and deterministic RNG/time
5. Подключить новую версию каталога и версии/validators по CE02S. Проверить new-save roundtrip и безопасный отказ для несовместимых файлов. Не реализовывать перенос старого профиля, legacy chain или молчаливую подмену hash.
6. Исправить исходные P005.block-bypass/P007.block-bypass: operation=7 означает Revive, утверждённый IgnoreBlock имеет ordinal 6. Использовать enum mapping CE04, проверить реальный bypass обеих сил и полный capability validation итогового каталога; in-memory исправление CE04 fixture не является production исправлением.
7. Исправить исходный P009.accuracy statTarget=7 (Block) на утверждённый CombatStat.Accuracy=8 без изменения множителя x5. Проверить P009 и synergy P017 через production compiled catalog; memory correction CE06 не является исправлением asset.
8. Включить принятый CE07 account aggregate cumulativeDamageTaken в итоговую Schema7 strict поставку по Save_Transition; missing/negative поле не подменять нулём, старые test bytes не мигрировать.
9. Использовать принятые CE08–CE11 reference-composed packages и compiler adapters/exports как входы, не импортировать synthetic witnesses или fixture-only исправления вместо production asset corrections. Проверить итоговый GameContent.asset настоящим production compile/load path, без in-memory подмены эффектов/selector-ов.
10. Сохранить принятые CE08 completed-build reconciliation, CE09 current-run gates и CE11 terminal AutoPush=false; проверить их на итоговом каталоге, включая reset/reload, Overkill stop и отсутствие повторных boss rewards.
11. Атомарно подключить Schema7/Rules4/Numeric2/RNG1, content-expansion-v1, CollectionRules2 и compiled MechanicalHash к writer/reader/bootstrap. Проверить strict roundtrip, несовместимость без Transform и сохранность bytes. GameContent SO schemaVersion не путать с save Schema7.
12. Проверить новые effect capabilities/recipient/basis и целевые primary enemy records на итоговом каталоге. Location01 сохранить по контракту; необходимое заполнение primary/fallback для поддержки новых debuffs брать из принятого ledger/resolver без изменения коэффициентов и silent rounding.
13. Оставить CE13 production achievement observation (включая temporary peaks), opt-in cumulative damage accounting, Progress EXP once-only grants и проверки discovery/claim integration. Передать точный список уже подключённого и оставшегося; не заявлять полную игровую интеграцию или проходимость по staged/transaction tests.

**Арт.** Content IDs map to symbols/prefabs, art can be placeholders only as approved fallback with no wrong meaning, CE16 attaches final.

**Локализация.** Content authoring IDs matched by localized keys, CE14 supplies finished tables.

**Сохранения.** Целевая поставка: Schema7/Rules4/Numeric2/RNG1, content-expansion-v1, CollectionRules2, прежний IBM.LocalSave.JSON.v1 envelope. Compiled MechanicalHash и resetTuningHash проверяются по Save_Transition. Без миграции/Transform старого каталога; несовместимые bytes не удалять/перезаписывать/подменять новым профилем. Сохранить три поколения и existing recovery; полный fault-suite CE18A.

**Проверки.** Scoped authoring compile; world 4×(10+1), 400+4 encounters, no missing references; no skipped Boss/loot/Progress; no P-ID duplicate; current L01 smoke unaffected. Проверки на фактически загруженном production asset: P005/P007 IgnoreBlock, P009 Accuracy×5/P017 synergy, 25 Powers/4 named items, current-run gate chain и terminal Boss4 idle. Разделять каталог/транзакционное прохождение и доказательство реального баланса.

**Критерии приёмки.** Каталог содержит утверждённую цепочку, переходы Boss1→Boss4 проверены управляемыми сценариями (не доказательство баланса). Сохранения новой версии и отказ для несовместимой версии/hash соответствуют CE02S; адресные проверки проходят.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему. В CE12 разрешено подключение общего production каталога/версий/strict codec; баланс не перекалибровывать. CE13/CE14–16 и CE18A не начинать. Ledger/generator не изменять, GUID сохранять. Зависимые runtime blockers вне выданной интеграции возвращать управляющему.


---

## CE13 — Связать прогресс, открытия и источники C006–C008

Фаза: C. Зависимости: CE12. Статус: ACCEPTED.

Ветка: `feature/content-ce13`. Отчёт: `Docs/ContentExpansion/Reports/CE13.md`.

**Цель и объём.** Убедиться, что runtime gates и транзакции правильно связывают принятые 4 Boss, milestones D80..280, 12 stat unlocks, Stage8 discoveries I002–I004 и reset unlocks, при этом не дублируют C001–C005/вознаграждения.

**Предметные источники.**

- `Docs/ContentExpansion/Contracts/Save_Scope.md`
- `Docs/Content/{Powers,Collections,Locations_02_04}.md`
- `Docs/GameDesign/06_World_and_First_Version.md §Complete access chain`
- `Docs/Economy/03_Reset_Formulas_and_Forecast.md (с R14 overrides)`
- `Docs/Technical/R14_Implementation_Baseline.md`
- `Docs/ContentExpansion/Contracts/Save_Transition.md (результат CE02S)`
- `Docs/ContentExpansion/Staging/CE06/README.md`
- `Docs/ContentExpansion/Staging/CE07/README.md`
- `Docs/ContentExpansion/Staging/CE12/README.md`
- `Docs/ContentExpansion/Staging/CE12/CE13_Handoff.json`
- `Docs/ContentExpansion/Reports/CE12_Review.md`
- `Docs/GameDesign/06_World_and_First_Version.md §Progress EXP — owner decision 2026-11-02`

**ID / сущности.** P011–P025 eligibility; C006/C007/C008; boss2→compression, boss3→overkill(+limit after purchase), boss4→amp.str/vit/agi/dex; C002/3→equipment

**Файлы и выходные материалы.**

- `Scripts/Application/{StageTraversal,GameSession,Collections,ResetProgression,PowerChoiceQuery}.cs`
- `Scripts/Domain/LocationProgression.cs`
- `Tests/EditMode`
- `No new ResetBalanceTuning rows`
- `Scripts/Presentation/GameRoot.cs и production composition path — только CE13 observation/damage/Progress policies`
- `Scripts/Application/CatalogGameplayLoop.cs и необходимые domain combat commit hooks — только per-action observation/atomic ingestion`
- `Минимально необходимые account state / SaveSnapshotDto strict поля для Progress; документировать в Contracts/Save_Transition.md`

**Порядок работы.**

1. Решение владельца 2026-11-02: автоматически применять Progress EXP D10–280 once per account. Ранний путь D10–70 в базе 33357c77 отсутствует: реализовать весь диапазон с утверждёнными факторами, без ручного claim/команды/кнопки/нового экрана. Сначала triggering battle payout со старыми бонусами, затем новые crossed tiers по возрастанию; новые бонусы действуют на последующие выплаты.
2. Ensure account max fully resolved stats, cumulative ResolvedDamage and carry ownership checkpoint unlock semantics
3. Enable C006–C008 from exact item definition first acquisition; C004 counts every newly awarded instance, including dual drop
4. Retain existing C002 tier3 no VIT, C003 boss1-only, manual claims, unlock gates without free purchase
5. Verify save/race/no duplicate after repeated navigation/offline and reset
6. Проверить обычные открытия в профиле новой версии: below/equal/above threshold, временный пик статов, reload, неизменность generated offer и отсутствие повторной выплаты. Ретроспективные открытия из старого каталога исключены.
7. Подключить принятый achievement API после committed action/stat transition до потери temporary peak и до нового offer. Проверить применение баффа и expiry внутри одного длинного batch против раздельного advance: unlock должен сохраниться в обоих случаях, включая reload/reset, без mutation готового offer. Единственного end-frame snapshot недостаточно; CE06 пока содержит только явный API.
8. Подключить CE07 opt-in cumulative incoming ResolvedDamage accounting вместе с combat/scheduler/RNG commit; проверить fatal hit, miss, self-redirect, несколько действий в batch, reload/reset и отсутствие повторного ingestion. Final-batch stat observation не заменяет требование учитывать промежуточные temporary peaks.
9. Использовать CE12 production catalog/strict binding и CE13_Handoff.json: 28 Progress mappings, 400 source profiles, 12 achievement gates, boss/item sources. Не копировать fixture-only каталог и не читать Docs JSON как runtime источник.
10. Для Progress проверить несколько crossed tiers при compression и точный утверждённый factor каждого tier: payout со старыми бонусами → автоматическая фиксация/применение новых tiers в той же атомарной clear transaction. Account-маркеры и бонусы сохраняются после reset; повторная команда/clear, reload/decode и repeat farm не начисляют уже выданное повторно. Отдельных pending/manual Progress claims нет; ручные Collection claims сохраняются.
11. При необходимости минимально расширить account state/DTO/strict validation для долговечных Progress entitlements; явно описать поля/инварианты в Save_Transition и проверить roundtrip/negative input. Это не разрешение на legacy migration, ослабление hash или автоматический сброс профиля.
12. Подключить policies в настоящий production composition root/gameplay loop. Проверки должны проходить через фактическое production wiring; явный вызов ObserveStatAchievements только из теста не завершает CE13. Сравнить длинный batch и раздельные actions, включая buff apply/expiry внутри одного batch и заранее сформированный offer.

**Арт.** Reusing I002–I004 item icons for C006–C008; no new reward panels.

**Локализация.** RU/EN unlock/locked/claim labels from CE14; no raw IDs visible.

**Сохранения.** Claimed rewards, gates, stat high water, pending offers persist across reset/reload; no retroactive offline bonus. Progress award markers и bonuses атомарны с clear/payout; decode/reset не выдают повторные tiers. Ручное получение Progress не реализуется.

**Проверки.** Tests D milestones crossing/compression, 12 achievement exact threshold and first account grant, C006–8 first acquisition, boss gates, no C003 on bosses2–4. Production-wired tests; 28 Progress tiers including D10–70, compressed crossings and payout order; long batch vs split temporary peaks; incoming damage accounting once with atomic commit; negative DTO/roundtrip for any added persistent fields. Проверить отсутствие ретроактивного бонуса на triggering payout, автоматическое применение без UI/claim, несколько tiers за один clear, сохранение markers/factors после reset/reload и атомарность повторной обработки.

**Критерии приёмки.** Existing 16 permanent upgrades unchanged in price/cap, formerly unreachable gates become obtainable; no duplicated collection/stat reward. Все 28 Progress tiers D10–280 автоматически применяются после triggering payout once per account по решению владельца; ручные claims коллекций не меняются.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему. Production asset/stamp принят CE12. Не менять GameContent.asset/BalanceTuning, коэффициенты/цены/лимиты и 16 reset lines ради тестов. Не расширять visual/localization/art scope и не начинать CE14/CE17/CE18. Новое неразрешённое игровое решение вернуть управляющему одним конкретным вопросом. Уточнение владельца 2026-11-02 снимает вопрос о способе claim: только автоматический Progress. Продолжать существующую feature/content-ce13 поверх документационного уточнения, сохранив текущие рабочие изменения; ветку не пересоздавать.


---

## CE17 — Подготовить покрытие ботов R22 для новой цепочки и R11 сценариев

Фаза: B. Зависимости: CE12, CE13. Статус: ACCEPTED.

Ветка: `feature/content-ce17`. Отчёт: `Docs/ContentExpansion/Reports/CE17.md`.

**Цель и объём.** Расширить именно проверочное покрытие standalone R22: адаптер настоящего offline settlement/time, daily/achievements, shop+reset purchases, 0–2+ad carry, manual stage farm, build preference. Не запускать массовые кампании до CE18A.

**Предметные источники.**

- `Docs/Technical/R22_Bot_Harness.md`
- `Docs/GameDesign/R11_Crystals_And_Shop_Contract.md §8`
- `Docs/Economy/01_Offline_Farming.md`
- `Docs/Technical/{R12,R13,R14}_Implementation_Baseline.md`
- `Docs/ContentExpansion/Reports/CE12_Review.md`
- `Docs/ContentExpansion/Reports/CE13_Review.md`
- `Docs/ContentExpansion/Reports/CE13.md`
- `Docs/ContentExpansion/Contracts/Save_Transition.md`
- `Docs/GameDesign/06_World_and_First_Version.md §Progress EXP / After Boss4`

**ID / сущности.** R22 existing baseline; metrics for P011–P025, Boss2–4, C002/3, C006–8, later seeds; shop prices untouched

**Файлы и выходные материалы.**

- `Tools/Bots/{Engine,Policy,AssetReader,ReportSummary}.cs`
- `Tools/Bots/Bots.csproj`
- `Tools/Bots/Checks.cs`
- `Tools/Bots/verify_summary.py`
- `Tools/Bots/Program.cs (явная политика завершения и время после Boss4)`

**Порядок работы.**

1. Keep same Domain/Application engine and C# commands; no copied formula or hidden state policy
2. Add opt-in deterministic lab clock/authorized service stubs for approved actual offline/daily without real production providers or fake grants
3. Add policies for shop/reset purchases, guaranteed selected carry, farm targets & alternate builds with declared config/seed
4. Update reader for expanded GameContent sections without silent defaults; update metrics/unknown/censored and source/data hashes
5. Write address-only tests/oracles for adapter; smoke not presented as 1–2-month audience evidence
6. Добавить явный параметр цели кампании: первое завершение мира либо развитие аккаунта. Для первого оставить остановку authored_world_complete; для второго наблюдать Boss4 и продолжать реальные команды фарма/ресета/покупок. Не изменять gameplay completion и не телепортировать героя.
7. Проверить отсутствие busy loop, остановленного virtual time и cannot_advance при удержании завершённого Boss4, отсутствии доступного действия и ожидании следующего решения/офлайн-цикла; ограниченные детерминированные шаги и причины остановки должны сохраняться.
8. После интеграции CE12/13 обязательно пересобрать reader, проверить все новые fields/enums и source/data hashes; провести короткие сценарии Boss4→farm→reset→повторный проход и сохранения Amplifier gate. Это проверка сценария, не естественного темпа прокачки.
9. Адаптировать standalone composition к принятому CE13: та же GameSession achievement policy (включая CE07), progressExpAwards=true, новые production versions/hash и обязательный ProgressExpTier. Не обходить политики ради скорости и не копировать их формулы в лабораторию; Unity Presentation не требуется standalone runner-у.
10. Проверить reader на реальном CE12 GameContent/Balance assets: 4/44/404, P001–P025, четыре named items, approved selectors/parameters без silent defaults. Сравнить compiled hashes с production evidence; новые account markers/Progress factor/damage/temporary peaks должны участвовать в state digest и проверках детерминизма согласно их смыслу.
11. Разрешены build, unit/adapter/oracle checks и только ограниченные детерминированные smoke-сценарии для проверки инструментов. Массовые seed grids, балансные кампании и утверждения о длительности/проходимости не входят в CE17; не запускать их автоматически после тестов.
12. После Boss4 использовать реальные farm/reset/purchase команды в account-lifecycle режиме; не включать AutoPush или продолжать бой через прямую правку state. Проверить сохранение Progress и запрет повторных Boss/Progress rewards. Test service stubs изолированы в лаборатории, production providers/награды ими не подменять.

**Арт.** No assets.

**Локализация.** Metrics/labels can be machine-readable; translations not required for bot logic.

**Сохранения.** In-memory persistence is NOT file durability; new save/retry tests separate CE18A.

**Проверки.** Repeat determinism+digest, config rejection, offline once, no-daily grant without HTTPS, zero vs unknown metric, paid-right gate, source-hash checking, censored aggregator. Два режима завершения, отсутствие повтора Boss4 reward, продолжение времени и команд после Boss4, тесты reader на итоговом каталоге обязательны.

**Критерии приёмки.** Bot can exercise same commands across all future approved content without granting own rewards; extended bot policies independent of balance tuning. Реализованы и проверены оба режима завершения; сценарий после Boss4 не завершается автоматически в account-lifecycle режиме.

**Порядок исполнения.** Последовательно: один активный исполнитель. Только назначенная ветка от актуального принятого dev; интеграцию выполняет управляющий чат.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему. Только инфраструктура R22 и её адресная верификация. Runtime/catalog/balance CE12/CE13 не менять для удобства бота; обнаруженный gameplay blocker вернуть управляющему. Missing P011–P025 icons остаются CE15/CE16/CE18B и не исправляются в лаборатории.


---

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


---

## CE14 — RU/EN контентные подписи и presentation mapping

Фаза: B. Зависимости: CE01. Статус: ACCEPTED.

Ветка: `feature/content-ce14`. Отчёт: `Docs/ContentExpansion/Reports/CE14.md`.

**Цель и объём.** Подготовить адресный RU/EN инвентарь и labels P011–P025, named I002–I004, 3 locations+archetypes+Bosses, C006–C008 и reset unlocks в существующих UI catalog/popup схемах.

**Предметные источники.**

- `Docs/Content/{Powers,Items,Locations_02_04,Collections}.md`
- `Docs/UI/{07_Powers_Browser_Implementation,09_Collections_Screen_Implementation,13_World_Screen_Implementation,14_Dynamic_Art_Asset_Backlog}.md`

**ID / сущности.** P011–P025; I002–I004; C006–C008; location-02..04 + role/boss keys; only existing reset upgrade IDs

**Файлы и выходные материалы.**

- `Resources/Localization/{en,ru}.json (one localization owner)`
- `Content/Authoring/Presentation/{PowerChoicePresentation,PowersBrowserPresentation,WorldScreenCatalog,CollectionsCatalog,EquipmentScreenCatalog}.asset (staged tables first)`
- `Scripts/Presentation/UI/GameLocalization.cs`

**Порядок работы.**

1. Inventory current localization IDs and presentation gaps; no invented rarity words/Power levels mechanics
2. Draft descriptions from exact approved effect semantics, max 1 source-of-truth value per binding
3. Use one icon per Power across PowerChoice and PowerDex; item icons reused for discovery Collections
4. Check fallback fonts/line wrapping/localized numeric units; actual art references integrated CE16

**Арт.** Assign ID-to-art-key table; CE15 delivers assets, not duplicate icons across screens.

**Локализация.** Two languages fully covered; UI may have separate flavor names but must not alter mechanics.

**Сохранения.** Presentation assets do not modify mechanicalHash; localized state never enters authoritative command.

**Проверки.** Static missing key/duplicate key check, RU/EN switch and long labels in later EditMode/owner check.

**Критерии приёмки.** All new content IDs have correct RU/EN without raw ID/fake level/rarity claims; no new UI tabs.

**Порядок исполнения.** Автономная волна 2026-11-02: независимые владельцы файлов; Git/Unity runner сериализует управляющий. См. Management.md и Autonomous_Decisions.md.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему. Current delivery includes1029 RU/EN bindings per language and locked PowerDex hints for the existing25 unlock conditions;4 new hint cases plus65 targeted regressions passed. No balance changes.


---

## CE15 — Арт по утверждённым P011–P025, I002–I004 и миру 02–04

Фаза: B. Зависимости: CE01. Статус: ACCEPTED.

Ветка: `feature/content-ce15`. Отчёт: `Docs/ContentExpansion/Reports/CE15.md`.

**Цель и объём.** Подготовить production art backlog и assets для именно существующей approved цепочки: 15 Power icons, 3 fixed item icons + unique effects, 3 Boss silhouettes, role/reused body variants и 3 battle/world backdrops при необходимости. Не проектировать loc05+ mechanics.

**Предметные источники.**

- `Docs/UI/{14_Dynamic_Art_Asset_Backlog,15_Dynamic_Art_Generation_Prompts,R16_Background_Assets}.md`
- `Docs/Content/{Powers,Items,Locations_02_04}.md`
- `Docs/GameDesign/06_World_and_First_Version.md §Фоны будущих локаций`
- `Docs/Technical/R16_R17_Implementation_Baseline.md`

**ID / сущности.** P011–P025; I002–I004; boss2–boss4; location02–04 character roles, backgrounds; C006–8 reuse named item icons

**Файлы и выходные материалы.**

- `Новые PNG/texture imports с прозрачностью/правильным alpha`
- `Presentation id→sprite mapping staged for CE16`
- `MAterials/UI Screens/… assets full repository; сохранять существующий принятый арт R21`

**Порядок работы.**

1. Проверить реальные существующие спрайты в полном репозитории, не заказывать дубликаты
2. Для new sprites сохранить утверждённый calm chibi fantasy стиль, чистые плоскости без ряби, UI-battle consistent sizes
3. Развести большие боевые спрайты и small portrait crops; Boss icons на последнем progress dot
4. Подготовить export/naming/import settings и `.meta` ownership; никаких боевых эффектов «яд/крит/АОЕ» без утверждения

**Арт.** Исходные Power PNG 512² RGBA; item PNG 512²; status/effect icons 256²; combat sprites ориентир 1024²; sizes из UI/14 — **рекомендации художнику**, не гарантированные native размеры.

**Локализация.** Не наносить текст на игровые sprite; RU/EN остаётся в UI.

**Сохранения.** No gameplay save impact, asset references must preserve existing IDs/meta GUID.

**Проверки.** Art checklist silhouette/readability at small UI scale, enemy orientation and ground contact, transparency and no UI baked in; owner visual review separate.

**Критерии приёмки.** У всех утверждённых добавляемых ID однозначный art key; missing assets tracked, no fabricated future location. Итоговый список явно разделяет готовые assets и отсутствующие. CE16 требует готовых ресурсов или явно согласованного временного отображения; запись missing сама по себе не закрывает визуальную поставку.

**Порядок исполнения.** Автономная волна 2026-11-02: независимые владельцы файлов; Git/Unity runner сериализует управляющий. См. Management.md и Autonomous_Decisions.md.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE16 — Подключить новый контент в существующие экраны

Фаза: C. Зависимости: CE12, CE13, CE14, CE15. Статус: ACCEPTED.

Ветка: `feature/content-ce16`. Отчёт: `Docs/ContentExpansion/Reports/CE16.md`.

**Цель и объём.** Используя уже реализованные Hero/Equipment/Powers/World/Collections/Reset UI, отобразить 4 locations, 25 Powers, named items и locked/unlocked states без нового flow и с сохранением принятого R21.

**Предметные источники.**

- `Docs/UI/{00_UI_UX_Specification,01_Screens_Elements_and_Layout,07_Powers_Browser_Implementation,09_Collections_Screen_Implementation,13_World_Screen_Implementation,14_Dynamic_Art_Asset_Backlog}.md`
- `Docs/Technical/R16_R17_Implementation_Baseline.md`
- `Docs/Technical/R18_Combat_Motion.md`
- `Docs/Technical/R21_Shop_Visuals.md`

**ID / сущности.** P001–P025; I001–I004; C001–C008; location01..04 and 4 Boss; 16 reset upgrades unchanged

**Файлы и выходные материалы.**

- `Content/Authoring/Presentation/*.asset`
- `Resources/Localization/{ru,en}.json`
- `Scripts/Presentation/UI/{WorldScreenPresenter,PowersBrowserPanelPresenter,CollectionsPanelPresenter,EquipmentScreenPresenter,ResetPanelPresenter}.cs`

**Порядок работы.**

1. Map new content IDs to proper sprite/loc keys, not index positions
2. Preserve current nav/HUD (settings→powers→auto push, boss last dot), continuous combat in Power choices/Equipment/Reset preparation
3. Display C006–C008 as actionable only when source implemented, show Boss2–4 gates/Stage choices
4. Check no stale screen caches, scroll/safe area in two device target ratios and RU/EN
5. Сохранить R18 motion, ограничения эффектов, R17 HUD и принятую реализацию R21. Визуальные проверки выполняет владелец; не запускать Play/native automation без отдельного поручения.

**Арт.** Apply CE15 art; missing final hero remains explicitly deferred.

**Локализация.** RU/EN from CE14 with localized numerical labels only from authoritative calculations.

**Сохранения.** UI must not award EXP/loot/currency or mutate save outside commands; repeated openings no grants.

**Проверки.** Scoped presenters/serialized references and smoke navigation tests; actual visual/gameplay on device owner acceptance (not automated proof).

**Критерии приёмки.** UI shows all 4 locations and 25 Powers with correct states and no invented mechanics; no compromise of fixed combat HUD.

**Порядок исполнения.** Автономная волна 2026-11-02: независимые владельцы файлов; Git/Unity runner сериализует управляющий. См. Management.md и Autonomous_Decisions.md.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему. Baseline05367b4 accepted with264/264 presentation checks; later CE22 actual Play found background mapping defect A10. Fix/recheck pending in CE22; this status is not final visual/build acceptance.


---

## CE18B — Проверка интеграции экранов и локализации

Фаза: D. Зависимости: CE18A, CE16. Статус: ACCEPTED.

Ветка: `feature/content-ce18b`. Отчёт: `Docs/ContentExpansion/Reports/CE18B.md`.

**Цель и объём.** Проверить ссылки presentation, RU/EN и маршруты команд после CE16. Ручная визуальная/игровая приёмка остаётся отдельной.

**Предметные источники.**

- `Docs/UI/00_UI_UX_Specification.md`
- `Docs/Technical/R16_R17_Implementation_Baseline.md`
- `Docs/Technical/R18_Combat_Motion.md`
- `Docs/Technical/R21_Shop_Visuals.md`
- `Docs/ContentExpansion/Reports/CE05_Review.md`

**ID / сущности.** 4 locations/40+4 stages; P001–P025; I001–I004; C001–C008; 16 Reset upgrade IDs; Schema6/Rules3/Numeric2/RNG1

**Файлы и выходные материалы.**

- `Tests/EditMode (scope only)`
- `Tools/Bots check/single-seed deterministic cases`
- `No production player saves`

**Порядок работы.**

1. Проверить все новые content→presentation IDs, sprites, RU/EN keys и сериализованные prefab references; отсутствие неправильных fallback и потерянных .meta.
2. Провести scoped EditMode проверки presenters/commands/stale contexts, сохранности R17/R18/R21 и непрерывного боя по действующим контрактам.
3. Если CE16 изменил механику/сохранения, повторить затронутую часть CE18A; не считать ранний результат достаточным после новых изменений.
4. Составить чек-лист владельцу для Safe Area, двух соотношений экрана, прокрутки, длинных подписей и новых противников. Указать NOT_RUN для невыполненных ручных проверок.
5. Закрыть известный baseline-отказ ResetConfirmationTests.PreparationKeepsCombatNavigationAndCommandsRunningWithoutChangingTimescale: HeroScreenPresenter.worldCamera не назначена. Воспроизвести и проверить production wiring/test fixture, исправить причину и повторить затронутый набор; не скрывать исключение или исключать case. Evidence CE05/CE05_Review не является успешной UI-приёмкой.

**Арт.** Visual owner check separate; may reuse art checklist CE15.

**Локализация.** RU/EN coverage tests and portrait fallback readability.

**Сохранения.** Никаких новых правил сохранений. Повторить затронутые CE18A при изменении источников.

**Проверки.** Адресные EditMode и статические проверки bindings/localization; без запуска Play/native/device автоматизации.

**Критерии приёмки.** Автоматические проверки интеграции пройдены, ручные статусы отражены отдельно. Не означает финальную визуальную или релизную приёмку.

**Порядок исполнения.** Автономная волна 2026-11-02: независимые владельцы файлов; Git/Unity runner сериализует управляющий. См. Management.md и Autonomous_Decisions.md.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему. Baseline05367b4 accepted with264/264 presentation checks; later CE22 actual Play found background mapping defect A10. Fix/recheck pending in CE22; this status is not final visual/build acceptance.


---

## CE19 — Реестр доказательств IS и unknown-source backlog

Фаза: A–E. Зависимости: CE01. Статус: ACCEPTED.

Ветка: `feature/content-ce19`. Отчёт: `Docs/ContentExpansion/Reports/CE19.md`.

**Цель и объём.** Составить реестр IS-OBS/IS-DOC/IBM-APPROVED/UNKNOWN по доступной документации и первичным материалам рабочего репозитория. Старые внешние индексы, 8 вложений R11 и save-inspection не считаются переданными этим пакетом; недоступное отметить MISSING. Новое исследование/измерения не входят в задачу.

**Предметные источники.**

- `Docs/References/IdleSuperpowers_Screenshots_2026-10-08.md`
- `Docs/GameDesign/R11_Crystals_And_Shop_Contract.md`
- `Docs/Content/Powers.md`
- `Docs/ContentExpansion/Source_Gaps.md`

**ID / сущности.** IS reference analogs P001–P025; stat formulas; Time Energy; late Powers/Mastery; future world; evidence IDs S01–S34

**Файлы и выходные материалы.**

- `Source evidence register, future verification checklist, no changes in Unity source/data`

**Порядок работы.**

1. Record per-value exact source/time/account/app version and strength of evidence
2. Mark which IBM formulas are approved adaptation despite unclear IS original, especially n²/L²/reset payout/world
3. List query/search/export recipes for data not yet confirmed, keep unknown rather than numeric placeholder
4. For future waves attach source table and approval mapping before CE20; no automatic transfer beyond v1

**Арт.** Only screenshot indices/art provenance, not art generation.

**Локализация.** No in-game localization; note original titles and project localized analog IDs.

**Сохранения.** No save change; external IS save is observation not import contract.

**Проверки.** Trace links and evidence quality classification with reviewable limitations; 34/8 screenshot existence is not validity of formula.

**Критерии приёмки.** One authoritative Unknown register; no new inferred coefficients and no claim entire IS data restored.

**Порядок исполнения.** Автономная волна 2026-11-02: независимые владельцы файлов; Git/Unity runner сериализует управляющий. См. Management.md и Autonomous_Decisions.md.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE21 — Массовая seed-кампания R11 и отчёт о балансе после контента

Фаза: E. Зависимости: CE18A. Статус: ACCEPTED.

Ветка: `feature/content-ce21`. Отчёт: `Docs/ContentExpansion/Reports/CE21.md`.

**Цель и объём.** Только после успешного наполнения и R22 adapters: отдельная контролируемая кампания с 15/30/60 минутами активной игры, редким/частым входом, 3/8/12ч offline, no-pay/$5/$20, ad/no-ad, shop/Reset prioritization, 0–2+ad carry, C002/3, long builds and bosses2–4.

**Предметные источники.**

- `Docs/GameDesign/R11_Crystals_And_Shop_Contract.md §8`
- `Docs/Technical/R22_Bot_Harness.md`
- `Docs/Content/Powers.md build clusters`
- `Docs/GameDesign/06_World_and_First_Version.md`

**ID / сущности.** Metrics first reset, D140/D210/D280, C002/3, two permanent slots, shop 8h, P011–P025 unlocks, deep runs; no new mechanic ID

**Файлы и выходные материалы.**

- `Tools/Bots/results outside tracked repo`
- `New reproducible campaign configs/results with sources/data hashes`

**Порядок работы.**

1. Before running publish target metric definitions, seeds, horizon, censor rules and memory/CPU budget
2. Run sequential bounded batches with deterministic saved inputs; separate sessions/provider stubs and record exact assumptions
3. Aggregate distributions reached/total; do not convert interrupted to zero or limit time
4. Publish report: observed vs extrapolated vs blocked; every proposed balance change separate for owner decision, never applied automatically
5. Задать отдельно 15/30/60 активных минут в сутки и общий календарный горизонт, объём seed-выборки и режим account-lifecycle. Параметры эксперимента согласует управляющий до прогона; это не изменение экономики.
6. Измерить первые и повторные Boss1–4, реальные маршруты фарма/ресета, время до Amplifiers, покупки shop/reset, retention value, опасные multi-enemy builds. Не обещать второй Portable Power за 1e9 или достижимость всех 25 сил в пределах четырёх локаций.
7. Для каждого показателя показать reached/total, условную медиану среди достигших, цензурированные и прерванные случаи раздельно. Не выдавать условную медиану за медиану всех игроков; отдельно фиксировать стены прогресса и ограничения стратегий.

**Арт.** No art.

**Локализация.** Reports in RU/EN optional, metric machine names stable.

**Сохранения.** Bot in-memory save tests not disk proof; refer CE18A R10 save evidence.

**Проверки.** Campaign report has seeds, versions, provider policies, sample sizes, medians/ranges/censoring and explicit failure counts.

**Критерии приёмки.** Accepted only as the bounded evidence report8f56e6d:18 interrupted seven-day runs plus6 completed one-day runs in429.48s. No seven-day balance calibration, paid-cohort evidence or automatic coefficient changes claimed. See Reports/CE21.md and CE21_Protocol.md.

**Порядок исполнения.** Автономная волна 2026-11-02: независимые владельцы файлов; Git/Unity runner сериализует управляющий. См. Management.md и Autonomous_Decisions.md.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE23 — Базовое звуковое сопровождение и аудиоменеджер

Фаза: D. Зависимости: CE13. Статус: ACCEPTED.

Ветка: `feature/content-ce23`. Отчёт: `Docs/ContentExpansion/Reports/CE23.md`.

**Цель и объём.** Завершённые минимальные UI/combat SFX с настройками и ограничением нагрузки без связи с simulation.

**Предметные источники.**

- `Docs/Technical/00_Architecture_Requirements.md`
- `Docs/ContentExpansion/Autonomous_Decisions.md`

**ID / сущности.** UI click/confirm/reject/reward; attack/hit/defeat; existing settings

**Файлы и выходные материалы.**

- `Assets/Project audio scripts, assets, imports and scoped tests`

**Порядок работы.**

1. Инвентаризировать имеющийся audio и settings path; переиспользовать архитектуру.
2. Подготовить оригинальные/лицензированные короткие SFX; записать происхождение.
3. Подключить события интерфейса и live боя, bounded voice pool и rate limiting, сохранение громкости/mute; исключить offline replay.
4. Проверить загрузку, cleanup, volume/mute и отсутствие влияния на simulation; прослушать доступными средствами.

**Арт.** Без нового визуального стиля; использовать существующие настройки.

**Локализация.** RU/EN labels при необходимости.

**Сохранения.** Только presentation settings; не менять игровой save stamp.

**Проверки.** Scoped audio lifecycle/settings tests, compile and playback smoke.

**Критерии приёмки.** Звуки доступны в игре, управляются настройками, не создают неограниченные объекты/голоса и не дублируются.

**Порядок исполнения.** Автономная волна 2026-11-02: независимые владельцы файлов; Git/Unity runner сериализует управляющий. См. Management.md и Autonomous_Decisions.md.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE22 — Отдельная итоговая QA и приёмка владельцем

Фаза: E. Зависимости: CE18A, CE18B, CE21, CE23. Статус: ACCEPTED_LOCAL_WINDOWS.

Ветка: `feature/content-ce22`. Отчёт: `Docs/ContentExpansion/Reports/CE22.md`.

**Цель и объём.** Свести фактическую Play/device/UI/performance приёмку расширения. R21 уже принят и интегрирован; проверять его регрессии, не открывать старую задачу заново. Будущий этап качества R10.6 и подключение SDK имеют отдельную область и не считаются выполненными. Поручение 2026-11-02 разрешает доступные локальные Play/визуальные/производительные проверки и запускаемую desktop-сборку; фиксировать реальные ограничения, не приписывать физические устройства или SDK.

**Предметные источники.**

- `Docs/ContentExpansion/Contracts/Save_Scope.md`
- `AGENTS.md (поздние поправки)`
- `Docs/Technical/{R10_Implementation_Baseline,R16_R17_Implementation_Baseline,R21_Shop_Visuals,R22_Bot_Harness}.md`

**ID / сущности.** Existing UI and new loc02–04 assets; no new balance IDs

**Файлы и выходные материалы.**

- `Отчёт приёмки владельцем и отдельный measured performance report; без повторной интеграции R21`

**Порядок работы.**

1. По отдельному поручению владельца проверить реальный UI, Safe Area, RU/EN, 6 противников, новых боссов и взаимодействие при продолжающемся бое; отсутствие такого поручения = NOT_RUN, не запускать автоматизацию самостоятельно.
2. Performance check R10.6 with actual profiler context and acceptance threshold independently; SDK/IAP real providers separate
3. Check accepted dev / feature merge state, no missing `.meta` or overwritten reference assets
4. Final release report explicit NOT_RUN/FAILED/PASSED for each concern

**Арт.** Validate final character/frames only if separately approved; 3 new bosses/loc assets require visual check.

**Локализация.** No missing/broken localized text in target devices.

**Сохранения.** Device restart/recovery check to supplement CE18A but not silently change save compatibility.

**Проверки.** Report separate statuses for R21, R10.6, SDK, native UI and app lifecycle; never infer pass from EditMode.

**Критерии приёмки.** Windows64 development build and visible actual player/reload accepted;0 build errors/1 tooling warning,0 runtime errors. Archive and SHA256:Reports/CE22.md. Physical devices, real SDK and long-term balance NOT_RUN; no publication.

**Порядок исполнения.** Автономная волна 2026-11-02: независимые владельцы файлов; Git/Unity runner сериализует управляющий. См. Management.md и Autonomous_Decisions.md.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.


---

## CE20 — Верификация кандидатов следующей reference-only волны

Фаза: E (blocked). Зависимости: CE19. Статус: BLOCKED_EXTERNAL_EVIDENCE.

Ветка: `feature/content-ce20`. Отчёт: `Docs/ContentExpansion/Reports/CE20.md`.

**Цель и объём.** Не реализовывать механики! На основании **новых полученных подтверждений** (когда они появятся) составить доказуемый список отсутствующего оригинального IS контента, соответствие IBM-authorized pathways и precise source with version. До этого статус BLOCKED.

**Предметные источники.**

- `Docs/ContentExpansion/Source_Gaps.md`
- `Docs/GameDesign/06_World_and_First_Version.md`

**ID / сущности.** P026+ / loc05+ / Mastery / Challenges / Blood / Slayer / PvP — только если появился verified source + отдельная действующая IBM-authority

**Файлы и выходные материалы.**

- `Новый evidence-backed data manifest (future)`
- `NO changes to GameContent, ResetBalanceTuning, ShopCatalog or source code`

**Порядок работы.**

1. Gather verified source with version/raw figures and conditions, separate observed from inferred
2. Cross-reference already approved difference; do not silently supersede IBM
3. If source insufficient, leave candidate blocked; no numeric padding or simulated stats
4. Prepare future incremental task pack for manager assignment only after source and scope are authorised

**Арт.** Five visual background themes are only visual backlog, no stage/boss numbers.

**Локализация.** Original names and potential localized names are not gameplay approval.

**Сохранения.** No save change until real approved content revision exists.

**Проверки.** Evidence matrix contains source and limitations per proposed row; number of implemented new IDs = 0.

**Критерии приёмки.** No phantom C-stage content; separate future scope may be scheduled once evidence exists.

**Порядок исполнения.** Автономная волна 2026-11-02: независимые владельцы файлов; Git/Unity runner сериализует управляющий. См. Management.md и Autonomous_Decisions.md.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему.
