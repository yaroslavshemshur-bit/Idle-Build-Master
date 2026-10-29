# Автоматические проверки пункта 5: Current / PowerDex

29 октября 2026. `feature/power-choice-game-integration`, продолжение по прямому указанию владельца после пункта 4 (`12721e5`). Application — `de0ec99`, UI/ассеты/тесты — `0d5672f`. [Авторитетный контракт/реализация](../07_Powers_Browser_Implementation.md).

**Итог: 115/115 пройдены, 0 failed/skipped/inconclusive.** Unity **6000.6.5f1**, настоящий Unity Test Framework через асинхронный Pipeline Runner, только EditMode. [Полный результат](Integration-5-EditMode.json). Это **16** `PowersBrowserIntegrationTests` и прежние **99** тестов, включая выбор силы, очередь/экипировку, архитектуру, сохранения, настройки, локализацию и тюнинг.

| Покрытие пункта 5 | Проверка |
|---|---|
| Реальные независимые данные | Current из владения Run; весь runtime PowerDex и отдельный account-флаг открытия; стабильный порядок; неизменяемость проекций и игрового состояния/RNG |
| Persistence / reset | Codec сохраняет Current/Library/context; новый забег очищает владение и сохраняет реальные unlock-флаги; view JSON восстанавливает обе позиции/активную вкладку только для того же run |
| Настоящее открытие | Завершение авторской встречи пересекает существующую unlock-веху: PowerDex меняется, сила в Current не выдаётся |
| Реальное описание / SO | Все текущие ID/эффекты из игры, account-метки, RU/EN, временные style/level 1; отдельный browser SO с fallback и переопределениями не меняет каталог выбора/игровые правила |
| Read-only / пустой список | Нет активных карточных Buttons/информации/выделения; пустой Current и видимые закрытые Library; постоянный ScrollRect/Scrollbar; просмотр не отправляет команды |
| Тики / обновления / пул | Боевые шаги и новая revision не меняют identity и не вызывают повторный RenderRows/создание строк; вкладки переиспользуют пул и помнят разные позиции; вставка перед видимой строкой сохраняет её stable ID/смещение; язык сохраняет контекст |
| Общий маршрут | Нижняя Силы, возврат в сравнение либо обычный осмотр экипировки, сохранность всей очереди/состояния; preview отклоняется production-портом; обязательное предложение блокирует просмотр, отдельное подтверждение добавляет силу в Current и возвращает прежнюю вкладку |
| 4 расчёта геометрии | Панели 1206×1180 RU, 1206×940 EN, 680×825 RU/EN, реальная Library из 10 сил; viewport положительный, scrollbar 48 и постоянный, последняя строка достигается. **Без рендера** |

[Первый scoped-прогон: 15/16](Integration-5-EditMode-Baseline.json). Единственное падение — `RealMilestoneUnlockChangesPowerDexWithoutGrantingThePower`: авторская встреча имела loot-профиль, а fixture вызывал `ResolveEncounterClear` без существующей политики наград. Подключён реальный `CatalogEncounterRewardPolicy` с текущим `ProceduralGearGenerator`; gameplay/unlock-правила не изменялись. [Повтор: 16/16](Integration-5-EditMode-Browser.json), затем общий прогон 115/115.

Компиляция подтверждена `recompile_status: completed, failed=false, compilationFailed=false`, новой загруженной тестовой сборкой MVID `5b5b780d-7ede-40dc-951d-825d06a91324` и финальным `EditorUtility.scriptCompilationFailed == false`. Один запрос статуса попал в domain reload и вернул HTTP 400; повторный `editor_status` подтвердил ready, тип новой тестовой сборки загружен, до успешной компиляции Runner не запускался. Использовались старые прямые команды Pipeline `recompile`/`recompile_status`, без обновления инструментария.

Финальная Console ground truth: **0 errors / 0 warnings**, cursor 244/session `cd6b352249b74b13b43e6959ddf2f524`; это текущее состояние после тестов, а не накопленные счётчики старых сообщений. Play stopped, сохранённая HeroScreen scene не dirty. RU/EN — **618** уникальных ключей с одинаковым набором. `git diff --check` проходит.

Повтор `PowersBrowserIntegrationBuilder.Build()` оставил неизменными SHA256 `PowersBrowserCardStyle.asset`, `PowersBrowserPresentation.asset` и `PowerListCard.prefab`. Сохранённые геометрия Card/Panel, Scrollbar и другая оболочка не перестраивались; variant получил только read-only/общий значок/пустые authoring-тексты. Источники SO не перезаписываются при повторе.

Из корня репозитория при готовом Editor без Play:

```powershell
$unityProject = (Resolve-Path -LiteralPath 'Unity Project [Idle build master]/IdleRPGBuildMaster').Path
unity command --project-path $unityProject editor_status
# После правок дождаться completed/compilationFailed=false:
unity command --project-path $unityProject recompile
unity command --project-path $unityProject recompile_status
unity command --project-path $unityProject run_tests --mode editor --filter IBM.Tests.EditMode --filter_type assembly --async_tests true
# После завершения:
unity command --project-path $unityProject test_status --result-only
# Только пункт 5: --filter IBM.Tests.EditMode.PowersBrowserIntegrationTests --filter_type testName
```

Проверки используют изолированные GameState, codec/JSON, копию SO и временные prefab contents; PlayerPrefs-язык восстанавливается. Production GameRoot и сохранение игрока не запускаются/не изменяются. Прямые UI callbacks в EditMode не подтверждают настоящий ввод, рендер или перезапуск приложения. Play Mode, визуальная/native автоматизация, Player build и устройство **не запускались**. Владельцу остаются обычный выбор → Current, реальные account-открытия, перезапуск/ресет, просмотр RU/EN/Safe Area на базовом и коротком портрете. Пункты 4–5 остаются в общей feature-ветке; пункт 6 не начинался. Посторонние fonts/Materials сохранены вне коммитов.
