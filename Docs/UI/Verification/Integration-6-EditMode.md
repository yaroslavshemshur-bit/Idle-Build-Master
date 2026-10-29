# Автоматические проверки пункта 6 — улучшения ресета

29 октября 2026. Ветка `feature/reset-upgrades-game-integration` от `dev` / `f4e4c28`. Механики/зависимости **`3ca664b`**, UI/builder/localization **`91bfe84`**, фильтрация нулевых весов **`7ea44d8`**. [Авторитетный контракт](../08_Reset_Screen_Implementation.md).

**169/169 passed, 0 failed/skipped/inconclusive.** Unity **6000.6.5f1**, настоящий Unity Test Framework через асинхронный Pipeline Runner, только EditMode. [Полный результат](Integration-6-EditMode.json): **54** `ResetUpgradeIntegrationTests` в трёх partial-файлах и прежние **115** тестов пунктов 1–5/архитектуры/сохранений/настроек/локализации/тюнинга. Длительность и каждый отдельный результат приведены в JSON.

| Покрытие | Фактическая проверка |
|---|---|
| Экономика всех 16 ID | Первые две реальные цены каждого; последовательное округление EXP 10+15+23+34=82; частичный пакет 10 и Max; недостаток/нулевой баланс с ненулевым прогнозом |
| Защита команд | Дубли operation, stale level/revision/run, неизвестный ID, неверный batch, закрытая покупка, обязательный выбор, suspended offline; неизменность снимка при отказе |
| Лимиты/большие числа | Выбор 4, Compression 9, retention 94, Overkill 299, Limit 98; кошелёк 1e1000; EXP Max на 1e100000 — более 500000 уровней без цикла по каждому уровню, следующая цена уже не помещается |
| Постоянные права | Все boss/reset/downed/Overkill gates; C002 открывает покупку без бесплатного уровня; полученные коллекции не выдаются повторно |
| Эффекты статов/EXP | Zero/one/count Amplifier, реальные Multi и формула роста; живая VIT-покупка сохраняет HP%; Catalog reward/HUD умножаются один раз; офлайн-политика использует тот же reward resolver |
| Downed | Покупка уменьшает оставшийся clock вдвое без мгновенного revive; codec/recovery; sub-microsecond покупка явно отвергается без списания/изменения сейва |
| Силы | Будущий обычный offer меняет размер; готовый/fixed не меняются; пустой fixed credit не блокирует поздний actionable, подтверждение и codec сохраняют настоящий milestone; normal исключает нулевые веса, полностью пустой weighted credit остаётся dormant без изменения RNG |
| Compression/профили/награды | Покупка не меняет уже начатый R; новый R и sampling финальных профилей; реальный compressed clear даёт одну награду/C001, пересекает unlock/choice, открывает reset и пишет глубину; codec хранит R=1 |
| Overkill | Новый Block один раз, nearest/stable-ID порядок, отдельный origin без attack/OnHit; exact-lethal не переносит урон; настоящая симуляция с лимитом 1/3 дополнительных боёв, Auto Push OFF, once-only EXP/Collections, остановка на choice/Boss; остатка нет в возвращённом результате/codec |
| Баланс/прогноз/сейвы | Прогноз текущего run record, не destination; только claimed C003; баланс/уровни/снимки/operation переживают codec и следующий run; новый run обнуляет глубину/снимки, сохраняет аккаунт |
| Реальный UI adapter contract | Нижний Reset, 16 production ID, реальный пакет/покупка; preview отвергается; HP/revision не пересоздают данные/строки; покупки/язык/навигация/view JSON сохраняют режим и позицию, новый run сбрасывает контекст |
| Подготовка и pointer race | Нажатие Prepare только сообщает о пункте 7 либо вызывает отдельный event; bytes сейва не меняются; required choice блокирует маршрут; pointer-down с устаревшим snapshot/пакетом отвергается |
| Конфигурация | Отдельный SO совпадает с выбранным baseline; его копия меняет реальную цену/EXP-эффект; несовпадающий fingerprint отвергается при восстановлении; production не использует fixture |
| Геометрия, **без рендера** | RU/EN: 1206×1180, 1206×940, 680×825. Положительный viewport, постоянный Scrollbar шириной 48, доступная последняя из 16 строк, footer вне content, реальные иконки |

Первый прогон основной экономики был 31/31. [Расширенный baseline](Integration-6-Effects-Baseline.json) — 39/41: две fixture ошибочно предполагали первый выбор силы на P=3 и запускали проверку свободной цепи через настоящий выбор на P=2. Подготовка исправлена по runtime-каталогу: свободная цепь начинается на Stage 2, граница выбора проверяется на P=2. Gameplay-правила ради тестов не менялись. После исправления и UI — 50/50; затем добавлены три проверки compressed reward/exact lethal/precision и выполнен общий успешный прогон 168/168. Итоговая проверка зависимости обнаружила обработку normal-кредита с нулевыми весами только внутри sampler; фильтрация перенесена перед генерацией, добавлен regression, финальный общий прогон **169/169**.

Последняя компиляция: `completed`, `failed=false`, `compilationFailed=false`. Загруженная тестовая assembly MVID **`71927b3e-af8f-4b29-8731-7726baa3923c`**. Финальное чтение Editor: `scriptCompilationFailed=false`, Play stopped, saved scene clean. Четыре прежних CS0618 относятся к `EquipmentScreenChecks.cs` и `HeroScreenPreview.cs`; новых compiler warnings нет. После проверки Console в ней **1 diagnostic error / 4 warnings / 6 logs**: error вызван моей попыткой запросить отсутствующую Pipeline-команду `get_console_logs`, а не игрой, компиляцией или Test Runner. Затем Console прочитана поддерживаемыми `console`/`console_status`; [точный снимок](Integration-6-Console.json), cursor 313/session `cd6b352249b74b13b43e6959ddf2f524`. Console не очищалась ради результата. Ранее вспомогательный eval имел неверное shell quoting и был вызван до обновления namespace загруженной сборки; повтор после recompile успешно создал SO.

`Ensure Reset Integration Assets` повторён дважды без переписывания SO (SHA256 **DFEE56812270962AF93BF8FA183481568F844FB80C7BDEE1994B0DD51509C2E6**). Три существующих UI prefab не изменены в Git: ResetPanel, ResetUpgradeRow и UiRoot. Исходные dirty NunitoSans/RobotoCondensed сохранены побайтно относительно резервной копии перед UI-проверками, не включены в коммиты; Materials также сохранены отдельно. RU/EN — **628** уникальных ключей с одинаковым набором; `git diff --check` проходит.

Повтор из корня репозитория при готовом Editor без Play:

```powershell
$unityProject = (Resolve-Path -LiteralPath 'Unity Project [Idle build master]/IdleRPGBuildMaster').Path
unity command --project-path $unityProject recompile
unity command --project-path $unityProject recompile_status
# После completed / compilationFailed=false:
unity command --project-path $unityProject run_tests --mode editor --filter IBM.Tests.EditMode --filter_type assembly --async_tests true
unity command --project-path $unityProject test_status --result-only
# Только пункт 6: --filter IBM.Tests.EditMode.ResetUpgradeIntegrationTests --filter_type testName
```

Все state/команды/codec/simulation callbacks работают на отдельных GameState, SO-копиях и временных prefab contents. Языковая preference восстанавливается. Production GameRoot и сохранение игрока не запускались/не изменялись. Play Mode, визуальная/native автоматизация, реальный ввод, рендер/Safe Area на устройстве, Player build и перезапуск приложения **не проверялись**. Их выполняет владелец по AGENTS.md. Устройство и полноценный игровой цикл с начислением/переносами ожидают пункта 7; визуальная приёмка пункта 6 остаётся открыта.
