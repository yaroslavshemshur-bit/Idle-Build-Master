# CE12 — production catalog handoff

Принято управляющим: feature 831f582, merge 592c887. Независимые 221/221 EditMode, publication 1/1 с asset byte parity, Python 5/5. [Review](../../Reports/CE12_Review.md).

CE12 публикует единый `Assets/Project/Content/Authoring/GameContent.asset`: 4 locations, 40 ordinary +4 boss stages, 400 ordinary +4 boss encounters, 1154 enemies, 55 effects, P001–P025, четыре named items и шесть procedural slot definitions. Существующие GUID/names, Location01 world/rewards/milestones и коэффициенты сохранены. SO schemaVersion=1 отличается от save Schema7.

Явная authoring-команда `IBM.Tests.EditMode.CE12PublicationTests.PublishAcceptedFragments` (`include_explicit=true`, exact method filter) повторяемо собирает CE03 + CE05–CE11 через принятые reference-composed packages и реальные CombatMath/CombatStatResolver fallback stats. Она пишет production asset и добавляет только утверждённые offer/gate parameters в BalanceTuning. Runtime JSON/staging loader отсутствует. Normal CE12 tests читают загруженный persisted asset без clone/corrections; negative compiler probes используют отдельные clones. Legacy CE04–CE11 staging probes отдельно выделяют исходный Location01 slice и базовые parameters, затем добавляют свои fragments; они не являются доказательством production binding.

Production P005/P007 теперь имеют IgnoreBlock=6, P009.accuracy — Accuracy=8, ×5 сохранён. Full capability validation применяется ко всем effects. Все enemies имеют primary attributes, включая неизменённую Location01, и поддерживают approved target debuffs. Reward profiles: **391**, поскольку 13 исходных ранних encounters Location01 не имеют gear roll. Это сохранённое поведение; 404 encounters не означают 404 loot profiles.

`ProductionCatalogBinding` используется настоящим GameRoot: compile → единые Content/Balance/Versions → strict codec/coordinator. Schema7 /Rules4 /Numeric2 /RNG1, content-expansion-v1, CollectionRules2; envelope IBM.LocalSave.JSON.v1 прежний. Compiled MechanicalHash **e1240a0c241452eed1ed5b60b2a3a4ebbc244387a67bc190c772bf7a5051acf2**, BalanceHash **4543beab0b7e5c02542063b930170c5e52b19077b1b8109ea7b92e643d1b125b**. ResetTuningHash проверяется strict codec до выбора поколения по фактически подключённому ResetBalanceTuning. Legacy Transform для expansion stamp запрещён даже при переданном compatibility handler. Старые классы сохранены, миграция/auto-delete/NewGame replacement не добавлены.

## Граница CE13

**Текущий статус после CE13:** feature 3edefc7, merge 526888b. Observation/damage ingestion и автоматический Progress D10–280 подключены; Schema7 требует progressExpTier. Нижеследующий список описывает handoff на момент сдачи CE12, а не оставшийся сейчас объём. Актуальные поведение/ограничения — Reports/CE13.md и Reports/CE13_Review.md.

Уточнение владельца 2026-11-02: Progress D10–280 применяется автоматически после triggering payout, без ручного claim. Нормативное правило — World §Progress EXP; CE13_Handoff.json остаётся mapping исходных tiers, а не признаком ручной выдачи. Раннего account/grant/factor path в базе 33357c77 нет: CE13 реализует весь диапазон с сохранением утверждённых ранних значений.

[CE13_Handoff.json](CE13_Handoff.json) — данные, **не runtime binding**:

- 28 account Progress EXP milestones D10…280: ledger pointer, location/point/stage, exact approved factor, исходный binary64 ledger factor отдельно, unlock dependency и selected source encounter для каждого R=1…10. `metadataKey` — ключ mapping, не новый runtime enum/событие.
- 400 sourceProfileId→stageId/encounterId, четыре boss mappings, 12 achievement definitions/approved balance parameters, I002–I004 Stage8/C006–C008 source mappings.
- CE13 подключает observation после каждого committed action/stat transition до потери temporary peak и до offer, opt-in committed incoming ResolvedDamage aggregate, once-only Progress entitlement/grant/factor path после triggering battle payout и проверку discovery/claim integration. Decode/reset/farm не дают повторных grants; unlock не означает ownership и не изменяет сформированный offer.

В текущем CatalogEncounterRewardPolicy отдельно читаются Collection/Reset/Power EXP factors; account Progress EXP entitlement/grant/factor path этим CE12 не добавлен. CE13 должен сохранить ранние правила D10–70 и обеспечить полные D10–280, не считать metadata исполненной выплатой. Никаких новых ordinal ProgressMilestoneKind нет. Production gameplay loop не получает achievement/damage policy от CE12; cumulativeDamageTaken лишь сохраняется/валидируется, а ingestion не выполняется. Существующие explicit APIs и generic Collection commands сохранены.

Воспроизведение mapping:

```powershell
python -B Tools/ContentExpansion/ce12_handoff.py --check
python -B Tools/ContentExpansion/ce12_handoff_test.py -v
```

Recompile и scoped EditMode: `Tools/Codex/Run-CE12Checks.ps1`; точные команды, source commit/tree, hashes и результаты — [Reports/CE12](../../Reports/CE12.md). Проверены production world/boss transitions, reset current-run gates, Overkill stop, completed-build Schema7 roundtrip, terminal AutoPush=false и safe incompatibility/recovery. Controlled stats/prerequisites/completed actor inputs не являются доказательством баланса. Production Progress/achievement/meta завершение, CE14–16 presentation, CE18A full file fault suite, Play/device/боты не заявляются.
