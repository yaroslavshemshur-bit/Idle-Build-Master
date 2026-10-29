# Автоматические проверки пункта 8 — Коллекции

29 октября 2026. Новая `feature/collections-game-integration` от чистого dev / `a975b06`. Код и тесты: **`0492d09`**. [Авторитетный контракт](../09_Collections_Screen_Implementation.md). Новых игровых правил, миграций и источников C006–C008 нет.

**223/223 passed, 0 failed/skipped/inconclusive**, 12.12 с. Unity **6000.6.5f1**, настоящий Unity Test Framework через асинхронный Pipeline Runner, только EditMode. [Полный результат](Integration-8-EditMode.json): **25** `CollectionsIntegrationTests` (17 данных/транзакций, 8 UI/callback) + прежние **198**. [Отдельный прогон пункта 8](Integration-8-Scoped-EditMode.json): **25/25**, 3.11 с.

| Покрытие | Фактическая проверка |
|---|---|
| Online и предметы | Обычный бой/Guard/Boss, отказ незавершённого/проигранного боя, несколько экземпляров за одну транзакцию, повторы named-discovery; зачёт до решения по очереди. Осмотр, надевание, продажа и codec не начисляют прогресс повторно |
| Production-дроп | 256 seeded награждённых боёв Stage 8 с настоящими `CatalogEncounterRewardPolicy` / `ProceduralGearGenerator`: реальные обычные и named-дропы, C004 и очередь точно равны числу выданных экземпляров, C005 = 1; тот же результат после загрузки |
| Offline и атомарность | Перезагрузка до/после settlement, фиксированный исходный multiplier, фактические экземпляры и virtual clears; нет офлайн-босса, повтор settlement — no-op. Ошибка online/offline reward-транзакции не меняет counters/queue/RNG/state |
| Claims и бонусы | Ручной single / Claim All, последовательность, stale tier и operation replay, многопороговый прогресс, lifetime counter после последнего этапа; complete только после последнего claim. Точные накопленные EXP/VIT/C003-факторы; блокировка при mandatory choice/offline |
| Реальный UI adapter | Копия UiRoot, настоящий `HeroScreenPort` и неактивный изолированный GameRoot/session/save store. Нижняя навигация, карточка/подробности/источник, глобальные badge и Claim All count при Items-фильтре, сохранение успешных claims, фильтр/очередь при восстановлении; RU/EN и только claimed-эффекты в сводке |
| Защита ввода и бой | Смена трека/этапа/набора наград между pointer-down и click отклоняется; неизменившийся polling разрешён. Binding до Awake у неактивной панели. VIT обновляет общий resolver/HUD и HP с сохранением доли; root driver продолжает бой на Collections |
| Подтверждённый ресет | Уже claimed C003 даёт точный payout; прежний C002/3 открывает реальную покупку Portable Equip без бесплатного уровня. Counters/claims/pending rewards/бонусы сохраняются, unresolved queue удаляется, retained named-instance не переучитывается. Отдельно: потерянный named-instance не стирает C005, незабранная награда получается после reset+reload без копии |
| Границы контента | C006–C008 не имеют runtime-источника, остаются uncredited/unclaimable; подробности явно сообщают недоступность. Локации 2–4 не добавлялись |

[Первый baseline](Integration-8-Baseline.json): **17/20**, 3 падения новых fixtures. Pending-item не имел обязательной provenance; два ожидания неверно умножали весь Max HP на VIT-фактор вместо использования общей формулы derived stats. В промежуточном 22/23 уточнено ещё одно ожидание: исходный VIT = 1, не 10. Исправлены тестовые данные и assertions, игровые формулы сохранены. Затем 24/24 и общий 222/222; после дополнительного сценария потери named-копии выполнены финальные **25/25** и **223/223**. Начальная ошибка компиляции теста (`SessionView.RunId`) исправлена на чтение существующего run ID; production API не менялся.

[Состояние Editor](Integration-8-Editor.json): recompile `completed`, `failed=false`, `compilationFailed=false`; Editor ready, Play stopped. Console groundTruth **0 errors / 0 warnings / 8 logs**, sampled `2026-10-29T14:27:21.2320852Z`, cursor 455/session `cd6b352249b74b13b43e6959ddf2f524`. Накопительные counts старого Pipeline-буфера не являются текущими ошибками Console; она не очищалась ради результата.

RU/EN — **660** уникальных ключей с одинаковым набором. Удалены три неиспользуемые пометки отложенных Collection-эффектов, добавлена короткая подпись уже открытого Portable Equip; полное объяснение сохранено во «Все бонусы». `git diff --check` проходит. Prefab, сцены, арт/шрифты, builder и согласованная геометрия не менялись; `git diff --exit-code a975b06 -- <Prefabs> <Scenes> <Art> <Editor/UI>` успешен. В начале дерево было чистым, посторонних изменений в коммиты нет.

Повтор из корня репозитория при готовом Editor без Play:

```powershell
$unityProject = (Resolve-Path -LiteralPath 'Unity Project [Idle build master]/IdleRPGBuildMaster').Path
unity command --project-path $unityProject recompile
unity command --project-path $unityProject recompile_status
# После completed / compilationFailed=false:
unity command --project-path $unityProject run_tests --mode editor --filter IBM.Tests.EditMode --filter_type assembly --async_tests true
unity command --project-path $unityProject test_status --result-only
# Только пункт 8: --filter IBM.Tests.EditMode.CollectionsIntegrationTests --filter_type testName
```

Изолированные state/codec/store/prefab copies не читают и не пишут player save; исходная локализационная preference восстановлена. **Play Mode, реальный ввод/рендер, визуальная/native автоматизация, базовый/короткий портрет с Safe Area, device/Player build и перезапуск приложения с настоящим сохранением не проверялись.** Их выполняет владелец по AGENTS.md; assertions не заменяют приёмку. Ветка остаётся feature для этой приёмки; dev/remote не менялись. Пункты 9–11 не начинались.
