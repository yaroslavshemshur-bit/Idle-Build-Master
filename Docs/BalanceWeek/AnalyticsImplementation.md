# Локальная аналитика и оптимизация объёма

Дата локальной реализации — 2026-11-06. Интеграция Firebase Analytics/Crashlytics от 2026-11-07 описана в [FirebaseIntegration.md](FirebaseIntegration.md). Ниже сохранены результаты локального этапа v2. Текущую схему v3 определяют [Analytics.md](Analytics.md), [AnalyticsEvents.json](AnalyticsEvents.json) и [AnalyticsArchitecture.md](AnalyticsArchitecture.md).

## Часовые прогоны v3

Команда `dotnet run --project Tools/AnalyticsHarness/AnalyticsHarness.csproj -c Release -- --hourly-volume` выполняет четыре сценария с seed 7301, шагом 250 мс и принимающим события в память провайдером. P1 выключен. Числа байтов относятся к локальному UTF-8 JSON без переводов строк. Firebase SDK и его автоматические события в замер не входят.

| Часовой сценарий | События до → после | Байты до → после |
|---|---:|---:|
| Кампания, новый профиль до D109 | 1 880 → 743 | 1 102 175 → 486 959 |
| Застой на первом боссе | 1 425 → 196 | 899 004 → 133 939 |
| Endless, застой на E1 | 305 → 7 | 179 942 → 3 884 |
| Endless, прогон до E15 | 347 → 13 | 205 784 → 7 288 |

В кампании 11 ошибок сверки кошелька стали нулём. Контрольные снимки снизились с 13 до 3, а `build_meta` — с 73 до 7 строк на наблюдаемый снимок. Сохранились 288 покупок статов, 42 решения по предметам, 4 выбора силы и победа над боссом. В отдельном прогоне босса 30 окон сохранили все 583 падения, 582 восстановления и длительности по сравнению с журналом исходных боевых фактов. В Endless боевой поток состоит из 2 или 3 `endless_slice`. Остальные записи описывают профиль, визит, диагностику и фактические награды.

До и после — `Tools/AnalyticsHarness/artifacts/hourly-volume-before.json` и `hourly-volume.json`. Стенд сохраняет отдельный JSONL каждого прогона. `analyze_export.py` проверяет версии, лимиты, точное равенство баланса и потоков и комплектность снимков. Замер не включает Android и сетевую доставку.

Telemetry-state сохраняется раз в **30 активных секунд**. После добавления туториала `tutorial_step` получает фактические показы и подтверждённые завершения. [Точки сбора](Analytics.md#туториал-и-первые-визиты).

## Реализованная карта источников

| События | Источник | Подтверждение | Поля |
|---|---|---|---|
| profile_start, visit_start, activity_slice, visit_end, telemetry_health | AnalyticsHost / монотонные часы | разрешённый сбор, нормализованный foreground | профиль, визит, активные интервалы, диагностика |
| run_start, reset_commit | GameSession.Execute / ExecutePersisted | успешный swap; для persisted только возврат persist | receipt, old/new run, RP before/after, уничтоженный EXP, переносы |
| power_unlock, power_offer, power_choice | ObserveDraft / GenerateNextPowerOffer / ChoosePowerCommand | принятый draft, не eligibility query | новые ID, identity предложения, варианты, выбор, EXP, ревизия |
| stat_buy_slice, reset_purchase, shop_purchase | успешные команды покупок | подтверждённый commit | счётчики before/after, точная стоимость, кошельки |
| wallet_slice, wallet_flow, exp_factors | компактные дельты подтверждённых операций | тот же commit, без повторного сложения reward событий | валюты, причины, факторы |
| gear_found_slice, gear_decision | ResolveEncounterClear / ResolveEquipmentCommand | выданный loot / принятая операция | экземпляр, слот, аффиксы, продажа, замена |
| stage_slice, progress_milestone | BeginEncounter / ResolveEncounterClear / выбор этапа | завершённая встреча и принятый переход | этап, режим, clears, skipped, required |
| boss_enter, boss_exit, boss_damage, hero_down, hero_revive, wall_slice | BeginEncounter / завершённый AdvanceCombat / clear | завершённый AtomicStep | attempt, категории фактической потери HP, восстановление, фазы |
| build_header/powers/primary/derived/gear/meta/affix | замороженная проекция постоянного билда | границы checkpoint после commit; pre-reset захвачен до swap | постоянные параметры, предметы, мета, counts |
| offline_offer, offline_claim | SettleOfflineReturn / подтверждённый claim | offer отдельно от фактической выдачи | settlement, cap, EXP, предметы |
| collection_earned, collection_claim, collection_progress | условия до/после принятого draft / ClaimCollectionCommand | earned отдельно от claim, Claim All по ступеням | rules, tier, reward, ожидание |
| reward_claim, ad_flow | RewardTimeCommand / рекламные команды и callbacks | только результат операции, rewarded после начисления | track, attempt, phase, amount, simulated |
| tutorial_step | показ карточки и панели выбора в UI, изменение флагов обучения в подтверждённой команде, граница визита | фактический показ, завершение или прерывание | шаг, фаза, действие, активное время |
| reset_preview, ui_view | явные уведомления владельца соответствующего UI | фактический показ/переход | quote/context, screen |
| action_rejected, game_health | граница команды / техническая диагностика | отказ или технический симптом | сигнатура, причина, повторы |

P1 (visit_end, ui_view, collection_progress, action_rejected) по умолчанию выключены. Остальные 41 типа P0 не семплируются.

## Код и границы

Пути к runtime относительно `Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts/`:

- `Application/Telemetry/`: `IGameTelemetryObserver`, `NullObserver`, типизированный `GameFactBatch`, компактные before/after и счётчики шага. Domain/Application не зависят от Analytics или SDK. В снимок предметов попадают шесть слотов и текущий кандидат; очередь предметов целиком не копируется. Незавершённый offline offer не копируется на каждом боевом шаге.
- `Analytics/`: отдельная `IBM.Analytics`, `noEngineReferences=true`; `AnalyticsManager`, `GameTelemetryBridge`, `BuildCheckpointBuilder`, schema factory/validator, экономика и окна, lifecycle/state. Генерируемый mirror проверяется против единственного JSON-каталога.
- `Analytics/Delivery/ProviderRouter.cs`: `IAnalyticsProvider`, recording/fake через управляемый результат/исключение, capability validation, явный recipient set, одна immutable запись и независимые pending-состояния. Init callbacks возвращаются через ограниченную main-thread очередь с generation token. Internal/bot запрещены для production destination.
- `Infrastructure/Analytics/`: checksum + atomic previous/current state, отдельный устойчивый резерв sequence по 256 ID, coalescing worker для сериализации state; независимый opt-in JSONL worker, экспорт, checksum/manifest, явная очистка. `link.xml` сохраняет DTO для linker; это не AOT/device acceptance.
- `Presentation/AnalyticsHost.cs`, `GameRoot.Analytics.cs`: composition root с **пустым внешним registry**, локальным opt-in, нормализацией Focus/Pause, Pump и Dispose. `DefaultExecutionOrder(1000)` ставит host после обычного игрового Update.

`ExecutePersisted` и `AtomicStep` буферизуют наблюдение. Принятый inner Execute ещё ничего не публикует: обычный rollback удаляет пакет; uncertain persist ставит recovery required и тоже не публикует успех. До подтверждения не закрываются окна, не расходуется EXP-агрегат и не меняется run context. Production `GameRoot.ConfirmReset` теперь использует существующий persisted path. Цена покупки берётся из **той же подтверждённой котировки Apply**, а не пересчитывается аналитикой и не восстанавливается из UI/разности кошелька.

Боевые шаги различаются observer generation + PresentationSequence даже при одинаковых Revision и SimTime. Это предотвращает ошибочное подавление нескольких бюджетных шагов на одной временной отметке. Наблюдатель не меняет игровые state/RNG. Технический save failure и аномалия active combat без scheduled events дают `game_health`; это диагностические факты, не успешные покупки.

## Частота и числа

Activity 60 с, stage 120 с, экономика/покупки/дропы до 300 с. Неполные окна закрываются на положенных границах. D10/D20/... — milestones, отдельно location_enter/world_complete; не каждое увеличение глубины. Несколько ревизий в stage окне дают mixed. Choice в текущем CatalogGameplayLoop не останавливает бой, поэтому сам pending offer не начисляет choice_wait_s.

У босса attempt переживает down/revive, фон и restore. Wall выходит каждые 120 активных секунд и при фоне; накопленная сводка урона при этом сохраняется. `boss_damage` закрывается при смене фазы и исходе; quit не создаёт поражение. Короткие down/revive внутри одного Advance не теряются. Периодический урон, реакции и max-HP rebase разделены; номинальный overkill не считается потерей HP. Peak P013/P020 измеряется по реально действующим timed effects.

Снимок фиксирует постоянные параметры без timed stacks; четыре primary, восемь derived, шесть слотов, аффиксы, нулевые reset-уровни, shop/collections/settings, carried powers и значимые входы. N53 EXP и N35 weapon kills двигают build revision, но не создают полные снимки на каждом действии. Снимок победы захватывается именно в clear draft, до следующего действия AtomicStep.

`GameNumber` сохраняется как точный canonical coefficient `e` exponent, 34 цифры текущего Numeric2. Огромный кошелёк может иметь одинаковое представление до и после маленькой покупки из-за **существующей** игровой точности. Подтверждённая цена всё равно учитывается целиком; вычисленный остаток округления показывается в `wallet_flow reason=adjustment` (earned/discarded). Это бухгалтерское объяснение существующей арифметики, не выдача награды и не изменение баланса. Независимая целочисленная проверка raw ledger включена в harness и Python-анализатор.

Неизвестные данные не подменяются нулём: -1 для неизвестного profile age/absence, восстановленных pool_size/generated_active_s, неизвестного времени ожидания collection claim и recovery ETA при отсутствии исходного перехода; unknown ID — none. Для объединённого старого offline offer суммарная исходная absence может быть неизвестна. `clock_quality=local_unverified` не означает доверенные серверные часы. Для P1 составных коллекций `main` — CollectionRules.Counter, `secondary` — SecondaryCounter (G2 named finds, P1 chosen powers).

Если подтверждённый clear побеждённого босса восстановлен без истории попытки, публикуется boss_exit=win с новым attempt_id, resume_count=1 и build_changed=true. Неизвестные elapsed_s/active_s/downed_s/downs/phases_seen/won_before_mechanic равны -1; min_hp_ratio=0 подтверждён смертью босса. Разрыв отмечается incomplete/recovered; исторические boss_enter и damage не создаются.

## Очередь, восстановление и потери

Глобальная граница — 2000 событий / 2 MiB **с wire metadata типизированного state и всех recipients**, что наступит раньше. Unicode и фактическая сериализация проверяются отдельно. P1 удаляются первыми; закрытые окна с обязательными разными границами и уже принятые payload не переписываются. Совместимое накопление выполняется до enqueue в открытом окне. Checkpoint и wallet header/flows резервируются целой группой; нехватка места даёт dropped_core/incomplete и pending recovery checkpoint с новым build ID. Игра продолжает работать.

Retry сохраняет event ID и payload. Backoff 1..300 с, bounded Pump до четырёх submissions суммарно, ориентир 0,2 ms; отдельный уже начавшийся вызов прервать нельзя. Инициализация/отказ одного получателя не удерживают остальные. Manifest содержит accepted_by_sdk/rejected/abandoned/retries/exceptions/pending по каждому получателю. Это **не server ack и не exactly-once**.

State восстанавливает открытые окна, boss attempt, dedupe последних 1024 operation IDs, резерв sequence, очередь и статусы/backoff. При расхождении game/telemetry поколений фиксируется разрыв и recovery checkpoint; покупки по итоговому кошельку не выдумываются. Повреждённый telemetry не блокирует игровой сейв. Если нельзя устойчиво зарезервировать ID, новые ID не выдаются, ошибка диагностируется. Периодическая запись не устраняет crash-gap между двумя независимыми сейвами.

JSONL не является outbox и не очищается после acceptance. Лимиты 24 MiB warning / 32 MiB stop без перезаписи начала. Экспорт содержит SHA-256, версии, balance_id, диапазоны sequence/установки, счётчики пропусков, завершённость последней строки и worker failure. Разрывы sequence сами по себе не доказывают потерю: номера расходуются также на контексты и резервы. После ошибки диска возможен экспорт сохранившегося префикса с явной неполнотой.

## Воспроизводимые проверки

Из корня репозитория:

```powershell
python Tools/AnalyticsHarness/generate_schema.py --check
dotnet run --project Tools/AnalyticsHarness/AnalyticsHarness.csproj
powershell -NoLogo -NoProfile -ExecutionPolicy Bypass -File Tools/AnalyticsHarness/CompileUnity.ps1
python Tools/AnalyticsHarness/analyze_export.py <папка-экспорта>
```

Harness использует production Domain/Application/Analytics и реальные authored assets, а не другую реализацию механик. Имеются отдельный подробный `LocalOracle`, fake clock, memory/holding/file store и два одновременно работающих fake providers. Проверяются determinism всех RNG/state, persist rollback/success/uncertain, atomic rollback, покупки/точный ledger, короткая экипировка, earned/claim/reload, offline, boss recovery/censoring/категории HP, окна, queue overflow/groups, corruption, sequence fallback, согласие, профиль, generation callbacks и defaults схемы. Подробные результаты и примеры: [AnalyticsEvidence](AnalyticsEvidence/Results.json).

Последний успешный прогон: **32/32 группы**, 0 failures. Отдельная runtime-компиляция против установленных Unity API — 0 errors / 0 warnings. Это .NET compiler check, а не Unity build или Editor test runner. Unity CLI сообщил STATUS_NO_INSTANCES: Editor с Pipeline недоступен. Unity Play Mode, player/build, визуальные и device-проверки не запускались. Native File.Replace проверен вне ограничивающей его песочницы, только в изолированных `Tools/AnalyticsHarness/artifacts/`.

Сравнение оптимизации: 20 покупок / 340 активных секунд → 2 stat slices; точные цены, итоговый кошелёк и raw ledger совпали с oracle. Дополнительные wallet/adjustment строки приведены в [Optimization.json](AnalyticsEvidence/Optimization.json). Подробный поток сравнивает все предложенные options, выборы, покупки, решения предметов, claimed/earned, победы/ресеты и конечные кошельки. Порядок покупок внутри агрегата не обещается.

Ограниченный синтетический час FakeClock без симуляции боя — [SyntheticMetrics.json](AnalyticsEvidence/SyntheticMetrics.json). Это расход именно этого .NET сценария с MemoryStore/RecordingProvider. CPU/GC/heap цифры не являются Editor/Android кадром, RAM полной очереди отдельно не изолирована, worker I/O в Pump-замер не входит. Медиана 300–600 для настоящих игроков, population P50/P95/P99, максимум реального дня, стресс weak Android/AOT и общая CPU/GC стоимость захвата checkpoint **не подтверждены**. Подготовка ограниченных каталогом строк/постоянных статов checkpoint остаётся на владельце состояния; JSON и запись идут на worker. Порог производительности требует отдельной приёмки, без подмены измерениями .NET.

## Примеры связей

- [Выбор силы](AnalyticsEvidence/PowerChoice.jsonl): power_offer.offer_id = power_choice.offer_id; options сохраняет все варианты, build_before → build_after. Полного snapshot на выбор нет.
- [Незавершённый босс](AnalyticsEvidence/Boss.jsonl): boss_enter.attempt_id = wall_slice.attempt_id; фон сохраняет попытку, boss_exit=loss не создаётся. Сводка HP продолжается после restore.
- [Подтверждённая победа босса](AnalyticsEvidence/BossWin.jsonl): реальный GameSession с тестовыми характеристиками; boss_enter → boss_damage → boss_exit=win связаны attempt_id, победный checkpoint — build_id. Это проверка интеграции, не приёмка баланса.
- [Ресет](AnalyticsEvidence/Reset.jsonl): старые wallet slices и финальный checkpoint → reset_commit (старый run_id, reward=10e0 в fixture D50) → run_start нового run_id. Failed persist не выпускает эту цепочку.
- [Полный локальный контрольный поток](AnalyticsEvidence/OptimizedStream.jsonl): snapshot + покупки + точные ledger/adjustment; проверяется offline-анализатором.

## Включение и выгрузка

По умолчанию collection и JSONL выключены; disabled root использует NullObserver и не создаёт telemetry-файлы. Во время **запущенной самим владельцем игры** на компоненте GameRoot: `Analytics/Enable voluntary local JSONL`, затем `Analytics/Export local JSONL`. Либо вызвать `SetLocalAnalyticsRecording(true)` и `ExportLocalAnalytics(absoluteDestination)`; постоянный opt-in для тестового профиля можно явно поставить в inspector `Local Analytics Opt In`. Внешние провайдеры от этого не включаются.

Журнал/state: `<LocalSaveLocation>/analytics/<technical-profile-hash>/`. Ручной context export создаёт новую папку `exports/<UTC timestamp>/`, `events.jsonl` + `manifest.json`; путь выводится в Console. Папка не перезаписывается. Сбор останавливается через `Analytics/Disable local recording` / `SetLocalAnalyticsRecording(false)`. Удаление архива — отдельный `Analytics/Delete local archive explicitly` / `DeleteLocalAnalyticsArchive()`, доступно и после отключения. Игровой прогресс эти действия не удаляют. Экспорт никуда автоматически не передаётся.

## Остаток для будущего Firebase

Только после отдельного поручения: добавить SDK/config и изолированный compile-time adapter assembly; реализовать IAnalyticsProvider с типизированными параметрами и capability/contract tests; зарегистрировать фабрику в composition root; настроить разрешённые среды, согласие и SDK collection до init, правила очистки уже переданного SDK. Проверить DebugView, затем обычный запуск и реальные acceptance/retry ограничения SDK. Разрешить только Spark без billing; BigQuery не является зависимостью клиента и подключается лишь отдельным решением. Отдельно выполнить Android functional/AOT/profiling и пилот реальных объёмов. Изменения GameSession/боевых механик для нового получателя не требуются.

Git: рабочие изменения на исходной `feature/settings-language-layout`, baseline `2caeabf`; отдельный коммит/merge не выполнялись. Чужие изменения документов, Bots и Deliverables сохранены. Этот handoff не объявляет gameplay/device acceptance.
