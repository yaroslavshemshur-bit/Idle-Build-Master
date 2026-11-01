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
