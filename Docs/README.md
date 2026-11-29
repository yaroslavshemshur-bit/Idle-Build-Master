# Idle Build Master — Design Documentation

Source of truth for game design and production decisions.

## Project snapshot

- **Working public title:** Reborn Stronger: Idle RPG; short form: Reborn Stronger. Owner selected provisionally on 2026-11-07; [naming decision](GameDesign/00_Game_Vision.md#working-title). Internal project name: Idle Build Master.
- **Platform:** Mobile
- **Orientation:** Portrait
- **Genre:** Idle RPG / buildcraft / progression
- **Business model:** F2P, ads + IAP (exact monetization TBD)
- **Core references:** Idle Superpowers, Hypixel SkyBlock
- **Visual/production references:** Gear Defenders, Lucky Defense; casual mobile presentation with sprite-deformation animation only
- **Current phase:** Game skeleton / pre-production

## Documentation map

### Game Design

- [00 — Game Vision](GameDesign/00_Game_Vision.md)
- [01 — Core Loop](GameDesign/01_Core_Loop.md)
- [02 — Run & Progression Structure](GameDesign/02_Run_Progression.md)
- [03 — Combat](GameDesign/03_Combat.md)
- [04 — Powers & Build Archetypes](GameDesign/04_Powers_Builds.md)
- [05 — Gear](GameDesign/05_Gear.md)
- [06 — World & First Complete Version](GameDesign/06_World_and_First_Version.md) — selected rules, four-Boss access chain, milestones and content boundary.
- [07 — Collections](GameDesign/07_Collections.md)
- [08 — Reset & Permanent Upgrades](GameDesign/08_Prestige.md)
- [09 — Скины, параметризованные забеги и сезонные ивенты](GameDesign/09_Skins_and_Events.md) — новый утверждённый контракт; [технический план](Technical/Skins_and_Events_Implementation.md) и [текущий статус реализации](Technical/Skins_and_Events_Work_Status.md).

### Content

- [Powers](Content/Powers.md)
- [Items](Content/Items.md)
- [Starter Collections](Content/Collections.md) — eight selected tracks, counters, rewards and offline rules; initial calibration.
- [Location 01 — Goblin Outskirts / Goblin Camp](Content/Location_01_Mechanical_Baseline.md)
- [Locations 02–04 — Iron Quarry, Raider Pass, Ash Citadel](Content/Locations_02_04.md) — enemies, Bosses, rewards, milestones and named drops.
- [Фоны будущих локаций](GameDesign/06_World_and_First_Version.md#фоны-будущих-локаций) — пять визуальных заготовок из `MAterials/UI Screens/Backgrounds`; порядок и игровой контент пока не определены.
- [World content ledger](Content/World_01_04_Ledger.json) — generated expansion of 400 ordinary profiles and four Bosses; design data, not runtime assets.

Planned next:

- Enemies

### Economy

- [00 — Reference Economy Baseline](Economy/00_Reference_Economy_Baseline.md)
- [01 — Offline Farming](Economy/01_Offline_Farming.md)
- [02 — Reset Calibration](Economy/02_Reset_Calibration.md) — proposed payout/prices and reproducible analytical checks; gameplay bot tests are deferred.
- [03 — Reset Formulas and Forecast](Economy/03_Reset_Formulas_and_Forecast.md) — selected initial v1 formulas, upgrade gates/timing, retention and Overkill; 63 historical proxy scenarios plus component checks. Supersedes the initial numerical pass; actual gameplay validation is pending.

Planned next:

- Balance Principles

### UI / UX

- [16 — Арт-бэклог скинов и новогоднего ивента](UI/16_Skins_and_Events_Art_Backlog.md) — проверенный и дополненный бриф; объём и темы подтверждены 26.11.2026 как основа концептов, финальные изображения ещё не приняты.
- [17 — Визуальный стиль по категориям ассетов](UI/17_Visual_Style_Guide.md) — сводка существующего направления, референсы персонажей, фонов, иконок, UI и VFX, критерии экспорта и приёмки.
- [01 — Бриф экранов и генерации](UI/01_Screens_Elements_and_Layout.md) — required screen elements/actions, generation conditions and shared visual direction; composition, sizes and styling remain the designer's choice.
- [00 — UI / UX Specification](UI/00_UI_UX_Specification.md)
- [02 — Проверка макетов до вёрстки](UI/02_Mockup_Review_and_Acceptance.md) — functional completeness workflow and accepted Hero reference.
- [03 — Сборка экрана «Герой»](UI/03_Hero_Screen_Implementation.md) — scene, prefabs, dynamic bindings, tool versions, verification and current limits.
- [04 — Подготовка экрана «Экипировка»](UI/04_Equipment_Screen_Preparation.md) — implemented six-slot panel, up to three ordinary stats and a separate special effect. Next replacement screen uses manual equip or sale for EXP based on the item's source Location; formula pending (later owner clarification 2026-10-28).
- [05 — Экран «Новый предмет»](UI/05_Equipment_Swap_Implementation.md) — implemented comparison layout and isolated test preview; shared cards, sliced buttons, adaptive layout and verification. Production drops/sale remain a separate step.
- [06 — Выбор силы](UI/06_Power_Choice_Implementation.md) — saved production offers, 1–7 candidates, explicit confirmation, editable presentation SO and EditMode evidence; owner Play/visual acceptance pending.
- [07 — Просмотр сил](UI/07_Powers_Browser_Implementation.md) — real run ownership and account PowerDex bindings, independent presentation SO, stable scrolling and EditMode evidence; details remain deferred.
- [08 — Улучшения ресета](UI/08_Reset_Screen_Implementation.md) — task 6: 16 permanent purchases, authored economy/effects, production panel with stable context and 169/169 EditMode evidence; merged into dev.
- [09 — Коллекции](UI/09_Collections_Screen_Implementation.md) — task 8: проверка единого зачёта боёв/дропа/очереди, ручных claims, сводки и сохранности при ресете; C003/Portable Equip подключены, C006–C008 недоступны. Проверки и ограничения — в связанном отчёте.
- [12 — Подготовка и подтверждение ресета](UI/12_Reset_Preparation_Implementation.md) — task 7: portable Powers/equipment, final-only combat pause, atomic payout/new run and durable result; 198/198 EditMode, merged into dev. Owner visual/gameplay acceptance pending.
- [10 — Настройки](UI/10_Settings_Screen_Implementation.md) — пункт 9: предпочтения/язык/аудиоканалы, реальные боевые события, исправленные подписки и сохранность при ресете; 244/244 EditMode. Аудиоклипы и PGS/Android-приёмка остаются внешними зависимостями.
- [13 — Мир / Локации и стадии](UI/13_World_Screen_Implementation.md) — пункт 10: сохранённые префабы из отдельных элементов, настоящий каталог, просмотр без изменения боя, атомарный фарм с Auto Push OFF, навигация/приоритеты/восстановление; 280/280 EditMode. Визуальная и игровая приёмка владельца ожидается.
- [14 — Недостающая графика динамических объектов](UI/14_Dynamic_Art_Asset_Backlog.md) — аудит после интеграции карты: отсутствующие и временные изображения, переиспользование готового арта, размеры исходников, ID и порядок подключения.
- [15 — Запросы для генерации динамической графики](UI/15_Dynamic_Art_Generation_Prompts.md) — отдельные тематические атласы, точные сетки и ячейки, промпты персонажей/окружения и правила нарезки для Unity.

### Reference evidence

- [Idle Superpowers — 34 screenshot observations, 2026-10-08](References/IdleSuperpowers_Screenshots_2026-10-08.md): reset upgrades, achievement reward patterns, combat tooltip discrepancies and screen inventory. Observations are separated from approved project rules.

### Technical

- [00 — Architecture Requirements & Future-Proofing](Technical/00_Architecture_Requirements.md)
- [01 — Engineering Baseline & Chat Handoff](Technical/01_Engineering_Handoff.md)
- [02 — Architecture Scope & Decision Register](Technical/02_Architecture_Decisions.md)
- [03 — System Architecture](Technical/03_System_Architecture.md)
- [04 — Simulation Contracts](Technical/04_Simulation_Contracts.md)
- [05 — Persistence & Services](Technical/05_Persistence_and_Services.md)
- [06 — Implementation & Verification](Technical/06_Implementation_and_Verification.md)
- [07 — UI и визуальный слой](Technical/07_UI_and_Visual_Architecture.md) — prefab uGUI, separate 2D combat presentation, percentage anchors, Safe Area, dynamic bindings/SO, layout/scroll contracts and the dated tooling audit.

### Production

Will be added after the MVP gameplay skeleton is stable:

- Art Guidelines: [сводка существующего стиля](UI/17_Visual_Style_Guide.md); финальные сезонные концепты принимаются отдельно.
- MVP Scope
- Roadmap

## Documentation rules

1. **Git is the source of truth.** Chat discussions become decisions only after they are reflected in Docs.
2. **Do not split documents too early.** Create a separate file only when a topic becomes large enough to justify it.
3. **Separate decisions from open questions.** Avoid presenting assumptions as locked design.
4. **Prefer systems over feature lists.** Every mechanic should have a clear role in the core loop.
5. **Production cost matters.** Prefer mechanics that create combinatorial gameplay depth without requiring large amounts of unique animation or art.
6. **Balance numbers come later.** First define relationships, choices and progression structure; then tune timings and values.
7. **Discuss first, commit second.** New design branches are discussed in chat before they are promoted to locked decisions in Docs.

## Balance reuse policy

Owner direction confirmed 2026-10-04: the first version follows Idle Superpowers as a gameplay clone baseline, retaining the project's explicitly approved extensions. Preserve the reference's UI logic; do not reopen reference-equivalent decisions without a concrete adaptation need.

Hypixel SkyBlock is the reference for Collections and long-term progression, specifically Slayer and Hunting enemy shards. Collections also cover unique items. Eight starter Collection tracks and rewards are now authored as initial calibration; importing Collections does not authorize adding crafting. Gear retention is unlocked through progression and purchased using reset points, independently of permanent collection progress. Owner selected chance-based retention for run gear; separate later items from other mechanics will provide unique buffs and need their own lifecycle rules.

The product has a continuous progression/farming/reset loop. The player chooses when to leave; a session boundary or the current first-Location implementation slice is not a designed end to that loop.

First complete-loop scope was narrowed on 2026-10-08: reset upgrades cover repeated-run acceleration, build carryover and gear retention; Collections remain parallel progression with an achievement-like reward pattern. Slayer/Hunting, Mastery/Challenges, a separate full achievement system and broader resource economy are deferred. Persistent equipment growth remains a direction to discuss. See the scope clarification at the beginning of [Run & Progression](GameDesign/02_Run_Progression.md); older future-system lists do not make all of those systems requirements for this iteration.

When a mechanic is functionally equivalent to Idle Superpowers, use the reference game's values and curves as the first prototype baseline.

Adjust only where our systems materially differ, especially:

- multiple simultaneous enemies;
- AoE;
- Crit;
- Bleed / Poison;
- gear reset / retention;
- different progression pacing.

## Current design thesis

The hero fights automatically. The player wins by understanding progression, choosing goals, assembling synergies and adapting a build.

The central loop is:

**Build → Wall → Goal → Farm → Improvement → Breakthrough**
