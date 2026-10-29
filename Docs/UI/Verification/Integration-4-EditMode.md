# Автоматические проверки пункта 4: выбор силы

29 октября 2026. Ветка `feature/power-choice-game-integration`, база `dev` / `df9688d`. [Контракт и реализация](../06_Power_Choice_Implementation.md).

**Итог: 99/99 пройдены, 0 failed/skipped/inconclusive.** Unity **6000.6.5f1**, настоящий Unity Test Framework через асинхронный Pipeline Runner, только EditMode. [Полный финальный результат](Integration-4-EditMode.json). Новые **22** проверки `PowerChoiceIntegrationTests` и прежние **77** регрессий пунктов 1–3/архитектуры/настроек/локализации/тюнинга прошли вместе.

| Проверки пункта 4 | Содержание |
|---|---|
| 7 случаев 1–7 кандидатов | Реальные ID/параметры, неизменяемость состояния/RNG, точка вехи, codec предложения/контекста, число карточек, отсутствие автополучения даже единственного кандидата |
| Каталог и тексты | Все 10 runtime-сил и RU/EN, временные style/level 1, fallback без preview, замена SO/иконки/оформления без игровых изменений, duplicate ID validation |
| Изменение GameContent SO на копии | Шанс/длительность/cooldown, множитель характеристики и EXP меняют текст из реальных параметров, без изменения production-ассета |
| Команды/бой | Ровно одна выдача и повтор operation ID, чужой/устаревший run/milestone/набор при пересекающемся Power ID, не предложенный ID, атомарность при ошибке live transition, codec результата, бой до/после выбора и HP-процент по текущей формуле |
| Панель/контекст | Отдельное подтверждение, блокировки навигации/Auto Push, новая ревизия/боевой tick и язык сохраняют выбор; информация/возврат/прокрутка; JSON view preference восстанавливается только в совпадающем контексте; pointer-down/смена выделения, свежее чтение, отказ и повтор |
| 4 случая геометрии | Семь карточек: 1206×1122 RU, 1206×918 EN, 680×825 RU/EN; подтверждение вне viewport, положительная доступная высота, последняя карточка достигается прокруткой. Это размеры панели, **без отрисовки** и без device acceptance |

Промежуточные результаты сохранены для аудита:

- [Первый scoped-прогон: 14/17](Integration-4-EditMode-Baseline.json). Исправлена production-ошибка Unity fake-null: пустой Sprite в найденной записи не проходил через C# `??`; теперь используется Unity-проверка `icon != null` и гарантированный fallback. Fixture MaxHP ошибочно ожидал ×10 всего HP вместо текущей формулы с базовым слагаемым; ожидание сверено с реальным stat provider. Для проверки прокрутки prefab fixture получил явные размеры и единичный scale (у сохранённого Overlay Canvas scale 0 вне Canvas lifecycle); дополнительно сохранена позиция при языковом reflow.
- [Scoped-набор после исправлений: 17/17](Integration-4-EditMode-Choice.json). Затем добавлены 4 расчёта геометрии и проверка боевых проекций.
- [Первый полный прогон: 98/99](Integration-4-EditMode-Regression-Baseline.json). Новый fixture требовал роста transaction revision на каждом шаге времени, хотя без события revision может сохраниться. Проверка теперь требует реального продвижения combat time и неизменного контекста предложения. Production-правила не менялись. Финальный полный повтор — 99/99.

Компиляция успешна (`EditorUtility.scriptCompilationFailed == false`), загруженная тестовая сборка MVID `2e35357a-d3eb-4854-8226-ee5e318c4202`. Scene `Assets/Scenes/HeroScreen.unity` не dirty, Play stopped. Четыре прежних CS0618 — `EquipmentScreenChecks` и `HeroScreenPreview`. В текущей Console также остаётся диагностическая ошибка инструмента: установленный CLI сначала пытается `script recompile` / `script recompile_status`, которых нет в старом Pipeline, затем успешно использует старые команды. Это не ошибка компиляции игры; обновление Pipeline не входит в пункт 4. Ground truth перед передачей: compilationFailed false, Console 1 error / 4 warnings; cursor 203, session `cd6b352249b74b13b43e6959ddf2f524`. Console не очищалась ради отчёта.

Узкий `PowerChoiceIntegrationBuilder` проверен двумя последовательными запусками: SHA256 Card/Panel/UiRoot одинаковы. Новые ссылки и семь карточек проверяются через загрузку сохранённых префабов. RU/EN содержат **616** уникальных ключей с одинаковым набором. `git diff --check` проходит.

Повторить из корня репозитория при готовом Editor без Play:

```powershell
$unityProject = (Resolve-Path -LiteralPath 'Unity Project [Idle build master]/IdleRPGBuildMaster').Path
unity command --project-path $unityProject editor_status
# При правках — дождаться успешной компиляции, не запускать старую тестовую сборку.
unity command --project-path $unityProject run_tests --mode editor --filter IBM.Tests.EditMode --filter_type assembly --async_tests true
# После завершения:
unity command --project-path $unityProject test_status --result-only
# Только пункт 4: --filter IBM.Tests.EditMode.PowerChoiceIntegrationTests --filter_type testName
```

Тесты используют отдельные GameState, codec, копии SO и временно загруженные prefab contents; реальный GameRoot не запускается и сохранение игрока не меняется. Исходная языковая preference восстанавливается. Панельные проверки вызывают callbacks в EditMode, без настоящего ввода/рендера; проверка persistence — codec и JSON view state, а не перезапуск реального приложения. Play Mode, native/визуальная автоматизация, Player build и устройство не запускались. Владельцу остаются реальное предложение/бой/подтверждение/перезапуск, визуальные RU/EN и Safe Area на базовом/коротком портрете. Feature не слита в dev до этой приёмки; следующий пункт не начинался.
