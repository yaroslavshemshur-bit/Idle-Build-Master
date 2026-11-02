# CE01 — владельцы общих файлов

Право записи возникает только после выдачи задачи. Один активный исполнитель; CE01 меняет только документы.

| Область | Владелец | Поставщики / ограничения |
|---|---|---|
| Content/Authoring/GameContent.asset и meta | CE12 | CE05–CE11 передают фрагменты |
| Authoring schema, эффекты, DTO и валидаторы | CE04 | по принятому CE02S; CE03 готовит world fixtures и читает схему |
| Account cumulativeDamageTaken и его Schema7 DTO/validation | CE07 — узкое исключение принято управляющим 2026-11-02 | Только aggregate для P025; Save_Transition уточнён. Production binding CE12/CE13, файловая проверка CE18A; это не передача общего владения effect model/codec |
| Scripts/Domain/ContentCatalog: расширение модели эффектов | CE04 | после принятого CE02S; CE03 только читает схему |
| Scripts/Domain/ContentCatalog: итоговая сборка каталога и hash | CE12 | последовательная передача владения после CE04; интеграция проверенных фрагментов |
| Tools/Bots reader лаборатории | CE17 | не переавторивает игровой каталог |
| compatibility, codec, publication | CE12 | по принятому CE02S; CE13 meta, CE18A проверки |
| Scripts/Application/Collections.cs, ResetProgression.cs и reset tuning | CE13 | C001–C008, 16 reset lines и текущая экономика сохраняются |
| Resources/Localization/ru.json и en.json | CE14 | подписи и ключи |
| Art и staged mapping | CE15 | поставка; интеграция presentation — CE16 |
| Content/Authoring/Presentation catalogs | CE16 | CE14 подписи, CE15 арт и staged mapping; сохранять GUID/R21 |
| Prefabs/UI/HeroScreen/UiRoot.prefab и UI presenters | CE16 | CE18B проверка |
| Docs/Content/World_01_04_Ledger.json | управляющий | контрактный source; CE09–CE11 читают |
| Tracker, принятие, merge dev | управляющий | исполнитель сдаёт feature и отчёт |

Unity-пути отсчитываются от Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/. Docs/ и Tools/Bots — от корня репозитория. CE02S владеет контрактом сохранений новой версии и безопасного отказа; миграция старых профилей исключена решением Save_Scope.md. Конфликты общего файла возвращаются интегратору, а не решаются созданием второй версии.

## CE08: узкое разрешение на доработку, 2026-11-02

Управляющий возвращает CE08 (a3c6f85) на REWORK и разрешает её исполнителю адресные изменения Scripts/Application/EquipmentDecisions.cs, CombatBuildTransition.cs, RelativeCombatClockAdjustment.cs и Collections.cs, а также соответствующие EditMode tests. Единственная цель — согласовать сохранённого героя после equip I004 / claim C008 на завершённом encounter и обеспечить успешный Schema7 roundtrip. Разделить пересчёт retained actor stats и обслуживание live clocks; не оживлять бой, не планировать новые атаки inactive героя. Проверить active/downed и отсутствие actors. Не менять validation для сокрытия ошибки, каталог, баланс, reset economy или production wiring. Это исключение для текущей CE08, а не передача общего владения CE04/CE13. Прежний запрет и отсрочка этого дефекта в CE12/CE13 заменены настоящим решением. См. Reports/CE08_Review.md.

CE08 rework принят: feature e07ac84, merge 6859e74, Reports/CE08_Recheck.md. Узкое разрешение исполнено и закрыто; это не разрешение CE09 менять общие runtime transitions.

## CE09: принятый адресный runtime fix

Feature abb5bd1, merge 646f73b: управляющий принимает GameSession.IsAccessible / AdjacentLocation / межлокационный Auto Push по действующему World contract. В отчёте исполнителя указано отдельное разрешение владельца на этот fix; независимая проверка — Reports/CE09_Review.md. Исключение закрыто приёмкой, общего владения runtime CE10/CE11 не получают. Они используют принятый механизм и возвращают обнаруженные новые блокеры управляющему. Production catalog/stamp/binding остаются CE12/CE13.

## CE11: адресное разрешение владельца на terminal Auto Push

2026-11-02, после сдачи afb45bb: владелец разрешил узкий fix terminal Auto Push после Boss4 в feature/content-ce11. Разрешено в GameSession.ResolveEncounterClear выключать Auto Push при completed final Boss без следующей Location, сохраняя completed snapshot и однократность наград; повторить затронутые EditMode-регрессии. Баланс, production wiring, merge/push и CE12 исключены. Это адресное исключение, а не передача общего владения runtime.

CE11 terminal fix принят управляющим: feature 7d7e181, merge 62f8279, Reports/CE11_Review.md. Узкое исключение закрыто приёмкой.

## Выдача CE12 после CE11

CE12 получает запись общего GameContent.asset с сохранением GUID, production compiler/bootstrap/version binding и strict codec по CE02S. Это включает исправление исходных P005/P007/P009 selector/operation, не перекалибровку баланса. CE12 собирает данные и mapping account Progress EXP D10..280; CE13 подключает once-only grants D80..280 и сохраняет владение achievement/temporary-peak observation, opt-in cumulativeDamageTaken ingestion и meta integration. Не выдавать эти CE13 проверки за выполненные при приёмке одного каталога. Детальные задания — Prompts/CE12.md и CE13.md.

## CE12 принят, выдана CE13

Production binding принят: feature 831f582, merge 592c887. CE13 получает адресные production hooks в GameRoot/CatalogGameplayLoop/domain commit path для achievement observation и atomic damage ingestion, account Progress D10–280 и discovery/claim verification. Минимальное persistent account/DTO расширение Progress допустимо с явной записью в Save_Transition и negative/roundtrip tests; это не передача владения общим каталогом/балансом и не разрешение миграции. Ранние D10–70 проверить по коду и сохранить их правила, без дубля уже существующих выплат.

CE13 принят: feature 3edefc7, merge 526888b, Reports/CE13_Review.md. CE17 получает только Tools/Bots и инфраструктурные adapter/checks; использует принятые runtime policies и catalog без самостоятельных изменений gameplay/коэффициентов. Missing power icons остаются CE15/CE16, проверка CE18B.

## CE17 acceptance / CE18A scope — 2026-11-02

CE17 accepted as ac4f370. CE18A owns scoped test fixtures, isolated temporary save files and technical evidence. It may add targeted laboratory checks, but does not acquire production runtime/catalog/codec/validation ownership. Return production blockers to management before changing behavior. Current Schema7 includes mandatory progressExpTier 0..28 from CE13; no legacy migration.
