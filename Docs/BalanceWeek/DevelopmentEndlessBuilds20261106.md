# Dev: Windows и Android — 6 ноября 2026

Все локальные ветки включены в dev. Исходные изменения сохранены отдельным checkpoint 4f3e3c9; основные merge: 28c6ba1 (settings/collections/local analytics), a8585f0 (эквивалентная ветка коллекций), 6d753a8 (уже cherry-picked checkpoint), 6147750 (endless/item-stats). Старые эквивалентные ветки не возвращают прежний код. Внешний push не выполнялся.

Исходный коммит обеих сборок: **ba57185**. Unity **6000.6.5f1**, обе сборки Development. Состав: текущие интерфейсные правки, коллекции, локальная opt-in аналитика, баланс 5–8, endless с силами врагов, его экономика и улучшение обычных характеристик предметов. Рекомендованное смягчение первых десяток не реализовано: поставляется протестированный вариант.

| Платформа | Файл относительно репозитория | Результат |
|---|---|---|
| Windows x64 Development, Mono | Builds/Development-Endless-Nov06/IdleBuildMaster-Windows-Development.zip | Succeeded, 0 ошибок / 4 предупреждения, 110,7 с |
| Android ARM64 Development, IL2CPP | Builds/Development-Endless-Nov06/Android/IdleBuildMaster-Development.apk | Succeeded, 0 ошибок / 6 предупреждений, 550,3 с |

## Запуск и профили ПК

Распаковать ZIP целиком. `Launch-Development.cmd` использует папку **Profile** рядом с EXE, лог **Player.log**. Добавлены `Launch-Profile-1.cmd`, `Launch-Profile-2.cmd`, `Launch-Profile-3.cmd`: у каждого своя папка **Profile-1/2/3** и отдельный лог. Пустая папка запускает новую игру, повторный запуск продолжает её. Перед переключением закрыть игру; два окна с одной папкой сохранений не запускать. Папки с сейвами в архив не включены.

Удалять прежние сейвы не нужно. Обычный запуск EXE без скрипта использует стандартный saves-endless-v2; скрипты изолируют профили рядом с игрой. Это не миграция старых несовместимых сейвов. На Android переключение папок через эти скрипты недоступно.

## Проверки и исправления интеграции

- IBM.Authoring получил недостающую ссылку на IBM.Application для CollectionTuningAsset (daffb2d).
- Найден и исправлен отсутствующий r05.short.item-stats во всех девяти локалях: строка и информационный попап больше не показывают технический ключ.
- Старые reset fixtures обновлены: C002 → E1, C001 → W1, текущие награды коллекций без RP-множителя, явная обычная встреча вместо первой в каталоге (куда теперь входит endless), последняя строка списка вместо индекса 15. Authored reset tuning содержит дополнительный endless-параметр, поэтому проверены повторяемый hash и совпадение цен/коэффициентов/лимитов базовых улучшений, а не равенство полного hash старому набору.
- После исправлений Unity ResetUpgradeIntegrationTests: **86/86**; дополненный тест authored tuning отдельно **1/1**. Компиляция Unity: **0 ошибок / 0 предупреждений**.
- На объединённом коде .NET analytics harness: **32/32**, endless checks: **281/281**. Новые бот-прогоны не запускались.
- Windows PE — AMD64. UnityPlayer.dll побайтно совпадает с установленным **win64_player_development_mono**. ZIP CRC проверен.
- APK: com.yagames.idlebuildmaster, version 1.0/code 1, minSdk 26, targetSdk 36, debuggable, arm64-v8a. `apksigner verify` — exit 0, APK Signature Scheme v2.

Предупреждения сборки: отсутствует необязательный RuntimePipelineConfig; две директивы DEVELOPMENT_BUILD устарели по мнению Unity. Android также сообщил о трёх больших методах TMP, вынесенных IL2CPP в отдельные C++ файлы. Windows сообщил о старой версии метаданных стандартного LiberationSans. Ошибок упаковки нет.

Билды не запускались в Player/на устройстве; эта поставка не утверждает визуальную или Android performance-приёмку. Генерируемые шрифтовые/URP изменения возвращены к исходным данным, PerformanceTestRun resources удалены штатным build callback. APK/ZIP/логи остаются в игнорируемой Builds, исходные материалы и отчёт закоммичены.

[Размеры, SHA-256 и манифест](DevelopmentEndlessBuilds20261106.json). Полные BuildReport и результаты Unity-тестов находятся в Builds/Development-Endless-Nov06/.
