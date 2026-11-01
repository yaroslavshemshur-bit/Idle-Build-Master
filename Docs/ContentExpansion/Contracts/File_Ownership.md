# CE01 — владельцы общих файлов

Назначение владельцев по задачам; право записи возникает только после выдачи соответствующей задачи управляющим. Последовательно один исполнитель. CE01 пишет только эти документы и отчёт.

| Общий файл / область (Assets/Project/) | Единственный интегратор | Поставщики / ограничение |
|---|---|---|
| Content/Authoring/GameContent.asset и meta | CE12 | CE05–CE11 поставляют проверенные фрагменты отдельно; не перезаписывают общий SO |
| Authoring schema / reader / Domain ContentCatalog | CE03 | CE04 обработчики; CE12 сборка и hash |
| Scripts/Application/Collections.cs | CE13 | CE08 описывает источники; C001–C008 и C002/3 сохраняются |
| Scripts/Application/ResetProgression.cs / reset tuning | CE13 | существующие 16 ID; без новой экономики |
| SaveSnapshotDto / compatibility / codec / publication | CE12 | только по принятому CE02S; CE13 meta, CE18A fault checks |
| Resources/Localization/ru.json и en.json | CE14 | поставщики передают список ключей; сохранять текущие записи |
| Content/Authoring/Presentation catalogs / Art | CE15 | CE16 wiring; сохранять GUID и R21 |
| Prefabs/UI/HeroScreen/UiRoot.prefab, UI presenters | CE16 | CE18B проверка, текущая HUD навигация сохраняется |
| Docs/Content/World_01_04_Ledger.json | управляющий, контрактный source | CE09–CE11 читают; изменения требуют отдельного решения |
| Tracker.md / принятие / merge dev | управляющий | исполнитель сдаёт feature и отчёт |

Все пути Unity относительны Unity Project [Idle build master]/IdleRPGBuildMaster/. CE02S владеет контрактом перехода, а не реализацией. CE17/CE18A и CE21 владеют своими проверками/лабораторией; не переавторивают игровой каталог. При конфликте поставщик возвращает фрагмент интегратору, не создаёт вторую версию общего файла.
