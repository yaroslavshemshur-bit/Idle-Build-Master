# Автоматические проверки пункта 7 — подготовка и подтверждение ресета

29 октября 2026. Ветка `feature/reset-upgrades-game-integration`, продолженная по прямому указанию владельца от dev / `de4d47e`. Механики/сохранения **`c209674`**, UI/builder/пауза **`ea861c9`**, явная нулевая награда и проверка покупки за заработанные очки **`c09f8fd`**. [Авторитетный контракт](../12_Reset_Preparation_Implementation.md).

**198/198 passed, 0 failed/skipped/inconclusive**, длительность 11.46 с. Unity **6000.6.5f1**, настоящий Unity Test Framework через асинхронный Pipeline Runner, только EditMode. [Полный результат](Integration-7-EditMode.json): **29** `ResetConfirmationTests` в двух partial-файлах (15 механик, 14 UI/callback/геометрия) и прежние **169** тестов. [Отдельный финальный прогон пункта 7](Integration-7-UI-EditMode.json): 29/29 за 6.17 с.

| Покрытие | Фактическая проверка |
|---|---|
| Подготовка и отмена | Read-only снимок, выбор/информация без изменения GameState/RNG; нулевая вместимость не даёт бесплатного переноса, свободные места допустимы; HP/time/EXP не меняют identity последствий |
| Защита команды | Run/revision/context, доступ, уникальность/владение/вместимость сил, pending choice, offline suspension; отказ оставляет снимок неизменным; старое pointer-нажатие не подтверждает изменившуюся сводку |
| Выплата и постоянные данные | Награда по старому run и claimed C003 ровно один раз; сохранение валюты, upgrades/claims/unclaimed rewards/unlocks; первое открытие P004 без автоматической выдачи; следующий нулевой ресет допустим и явно объяснён в UI |
| Перенос | Силы текущего run, пустые места; вещи 0/100% и промежуточный независимый seeded chance; exact instance/slot/level/affixes/effects/provenance, одинаковое правило named/обычных вещей; без повторного Collection credit; unresolved queue удаляется |
| Сохранения | Storage failure откатывает всю операцию; duplicate/reload не повторяет payout/rolls; receipt и ack через codec; защита malformed receipt; explicit absence marker для Unity JsonUtility; заблокированная старая генерация не отменяет опубликованный save |
| Новый run | Compression sampled при создании; свежие combat/time/EXP/stats/credits, безопасные item IDs, допустимый offline fallback и первый симулированный бой с перенесённым билдом; dormant fixed credit не блокирует claim |
| Настоящий UI adapter | Реальные HeroScreenPort/GameRoot APIs с изолированным Root/session/save store; preparation → confirm → persisted result → ack; обновление существующих панелей/HUD/очереди; покупка реального EXP upgrade за заработанные reset points |
| Финальная пауза | Root driver не продвигает бой только при confirmation, Time.timeScale не меняется; посторонние команды блокированы, cancel/disable освобождают только reset gate; required choice прерывает modal и возвращает подготовку |
| Навигация/восстановление | Candidate/equip при очереди, шесть слотов без очереди; нижний Reset сохраняет выбор и обновляет заменённый слот; RU/EN сохраняют selection; восстановленная confirmation становится свежей preparation без паузы; результат не перебрасывается |
| Геометрия без рендера | RU 1206×1180, EN 1206×940, RU/EN 680×825: реальный ScrollRect, scrollbar 48, положительный viewport, footer вне content и доступный конец списка |

Первый scoped прогон механик был 11/11. [Первый общий baseline](Integration-7-Core-Baseline.json) — **147/183**, 36 падений: Unity JsonUtility восстанавливал отсутствующий вложенный receipt как пустой объект. Добавлен явный `hasResetReceipt` и regression отсутствующего результата; [исправленный общий прогон механик](Integration-7-Core-EditMode.json) — **184/184**. [Первый UI baseline](Integration-7-UI-Baseline.json) — **27/28**: fixture неверно ожидала автоматический OnDisable у prefab в EditMode. Тест исправлен на явный lifecycle callback; gameplay ради теста не менялся. Затем scoped 28/28 и общий 197/197. После явного предупреждения о нулевой награде и проверки расходования полученных очков выполнены финальные **29/29** и **198/198**.

Последняя компиляция: `completed`, `failed=false`, `compilationFailed=false`. Загруженная тестовая assembly MVID **`049d4d7a-f854-49fe-9118-cc2437acdd8b`**. Финальное чтение Editor: `scriptCompilationFailed=false`, Play stopped, сохранённая сцена clean. Console groundTruth: **0 errors / 0 warnings / 8 logs**, cursor 399, session `cd6b352249b74b13b43e6959ddf2f524`, sampled `2026-10-29T14:06:38.5413935Z`. Накопительные counts исторического Pipeline-буфера не являются текущим состоянием Console; она не очищалась ради результата.

RU/EN — **662** уникальных ключа с одинаковым набором; `git diff --check` scoped изменений проходит. Все **18** исходных посторонних путей сохранили existence/SHA256. В частности, исходные dirty NunitoSans/RobotoCondensed не включены в коммиты и сохранены побайтно. Готовые UI prefab не изменены, кроме добавления новой регистрации в UiRoot (**115 additions / 0 deletions**); два Reset preparation prefab добавлены отдельно вместе с `.meta` и builder.

Повтор из корня репозитория при готовом Editor без Play:

```powershell
$unityProject = (Resolve-Path -LiteralPath 'Unity Project [Idle build master]/IdleRPGBuildMaster').Path
unity command --project-path $unityProject recompile
unity command --project-path $unityProject recompile_status
# После completed / compilationFailed=false:
unity command --project-path $unityProject run_tests --mode editor --filter IBM.Tests.EditMode --filter_type assembly --async_tests true
unity command --project-path $unityProject test_status --result-only
# Только пункт 7: --filter IBM.Tests.EditMode.ResetConfirmationTests --filter_type testName
```

Изолированные GameState, временные файлы, prefab contents и неактивный Root с подставленными session/storage не загружают сохранение игрока. Локализационная preference восстановлена; временные объекты очищены. Настоящие production APIs и UI callbacks проверены автоматически, но **Play Mode, реальный ввод, рендер, визуальная/native автоматизация, Safe Area на устройстве, Player build и перезапуск приложения с player save не проверялись**. Их выполняет владелец по AGENTS.md. Расчёт геометрии не заменяет эту приёмку. Runtime-контент локаций 2–4 не добавлялся. Пункт 8 не начинался; task 7 merge/push не выполнялись.
