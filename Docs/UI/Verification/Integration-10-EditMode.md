# Пункт 10 — Мир / Локации и стадии

29 октября 2026. [Авторитетный контракт и реализация](../13_World_Screen_Implementation.md).
База: dev / `fd56e09` после разрешённого владельцем merge пункта 9; отдельная
`feature/world-game-integration`. Механики: `ddff739`, `67f04ee`; UI/префабы/тесты: **`aa3fe05`**, evidence отдельным коммитом.

**280/280 passed**, 0 failed/skipped/inconclusive, **26,76 с**. Unity **6000.6.5f1**,
настоящий Unity Test Framework через асинхронный Pipeline Runner, только EditMode.
14 `WorldCommandTests` + 22 `WorldIntegrationTests` + прежние 244.
[Полный результат](Integration-10-EditMode.json), [экранный прогон 22/22, 5,31 с](Integration-10-Scoped-EditMode.json),
[компиляция и состояние Editor/Console](Integration-10-Editor.json).

| Проверка | Фактическое покрытие |
|---|---|
| Обычный вход/возвраты | Сохранённый UiRoot, настоящий Hero presenter/World presenter/production port к изолированному GameRoot; верхняя кнопка, пять нижних вкладок, выделение карты, возврат к шести слотам/нерешённому кандидату и в детали коллекции |
| Просмотр | Настоящие карточки/строки открывают стадии без команд, смены фарма, Auto Push или записи game save; источник C005 открывает реальную закрытую stage-08 без перемещения |
| Переход | Успех на доступную stage-02, fresh encounter с атаками, Auto Push OFF, HUD обновлён; codec восстанавливает цель/бой/Auto Push. Уже полученный прогресс/EXP сохраняется, оставленный бой не выдаёт награду |
| Отказы | Unknown/locked stage, незавершённая предыдущая стадия, закрытый/уже побеждённый boss, старый run/текущая цель, обязательная сила, финальный Reset gate, duplicate operation; snapshots/RNG и число записей неизменны |
| Устаревший ввод/загрузка | Pointer-down на одной стадии и click после смены выделения; загрузка snapshot того же забега с потерей доступа; кнопка/причина обновлены, старый ввод не фармит другую цель |
| Сохранение/ошибка | ExecutePersisted + реальный SaveCoordinator/UnityJsonSaveCodec и memory store; IOException откатывает бой/цель/Auto Push/RNG, UI показывает причину; нет настоящего player save |
| Устойчивость | Реальные combat ticks продолжаются; экземпляры строк, выбранная stage-08 и прокрутка сохраняются. JSON GameplayViewState восстанавливает страницу/выделение/scroll/предыдущую панель. Назад сохраняет scroll локаций на явно синтетическом списке для переполнения |
| Приоритеты/ресет | Pending offer закрывает Мир и запрещает повторный вход/команду; final confirmation gate запрещает вход и команду. Настоящий подтверждённый reset создаёт новый run и сбрасывает старый контекст карты |
| Данные/ресурсы | Только runtime Location 1/11 строк; известный непроцедурный hobgoblin-bulwark появляется после фактического открытия. Реальные отдельные PNG, Sprite Single/Uncompressed/no mipmaps, положительные центры 9-slice, ссылки двух сохранённых prefab-страниц. Высота viewport стадий = 3×135 + 2×8; короткая геометрия прокручивает внешний контент без auto-sizing текста |
| RU/EN | Общая таблица/настройка языка, названия/причины/кнопка, сохранение выделения; по 691 уникальному ключу, наборы совпадают |

Первый командный прогон: 12/12. Первый экранный: 14/16 — исправлена production-причина
отказа (показывать конкретную предыдущую стадию), исправлена невалидная тестовая фикстура
пройденной стадии (добавлены k/R и CompletedStageOrder). Неподдерживаемые шрифтом символы
заменены существующими lock/boss sprites. После добавления marker-ссылки промежуточный
прогон дал 0/22 на старых prefab-строках: отложенный callback сборщика не исполнился;
прямой Build после компиляции пересобрал префабы, итог 22/22 успешен.
Первый общий: 279/280 — прежний тест коллекций ожидал заглушку источника; обновлён
под требуемый просмотр карты с сохранением проверок фарма/числа записей. Итог 280/280.

Первый прямой Build превысил 5-секундный лимит Pipeline, но создал assets. Последующий
прямой вызов с явным timeout завершился успешно. Финальная compilationFailed=false,
Editor ready / Play stopped; Console groundTruth **0 errors, 4 прежних CS0618 warnings**
из EquipmentScreenChecks/HeroScreenPreview. Накопленные buffer counts не равны текущей Console.
`git diff --check` успешен. Шрифты, сцены, чужие материалы не включены в изменения;
побочный dynamic font cache от EditMode восстановлен к исходным байтам.

Повтор из корня репозитория (Editor готов, Play остановлен):

```powershell
$unityProject = (Resolve-Path -LiteralPath 'Unity Project [Idle build master]/IdleRPGBuildMaster').Path
unity command --project-path $unityProject recompile
unity command --project-path $unityProject recompile_status
# Если менялся builder: после completed / compilationFailed=false
unity command --project-path $unityProject eval --code 'IBM.Editor.UI.WorldScreenBuilder.Build(); return "built";' --timeout 60
unity command --project-path $unityProject run_tests --mode editor --filter IBM.Tests.EditMode --filter_type assembly --async_tests true
unity command --project-path $unityProject test_status --result-only
```

Play Mode/визуальные/native/device/Player-build и реальный перезапуск **не запускались**.
Геометрические assertions не заменяют визуальную приёмку. Предварительные borders импортированы
и проверены численно; качество растяжения проверит владелец. Нет runtime локаций 2–4;
нет отдельной иконки известного особого предмета (показано настоящее название).
UI/код закоммичены в feature; merge пункта 10 ожидает приёмку владельца. Пункт 11 не начат.
