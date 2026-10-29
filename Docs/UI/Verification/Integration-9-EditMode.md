# Автоматические проверки пункта 9 — Настройки

29 октября 2026. `feature/settings-game-integration` от чистого dev / **`7cd1564`**.
Этот dev содержит готовый пункт 8 (`6c2bdbd`), слитый с `--no-ff` по подтверждению владельца;
merge без конфликтов, его дерево точно равно feature пункта 8. Изменения пункта 9 изолированы.
[Авторитетный контракт](../10_Settings_Screen_Implementation.md).
Код и финальные тесты: **`f316c66`**. Новых игровых правил или миграций нет.

**244/244 passed, 0 failed/skipped/inconclusive**: 21 новый `SettingsIntegrationTests` + прежние 223,
включая 9 `SettingsTests`. Unity **6000.6.5f1**, настоящий Unity Test Framework через
асинхронный Pipeline Runner, **только EditMode**, 20.11 с. [Полный результат](Integration-9-EditMode.json),
[целевой прогон 21/21](Integration-9-Scoped-EditMode.json),
[компиляция/состояние Editor/Console](Integration-9-Editor.json).

| Область | Проверено |
|---|---|
| Обычная шестерёнка | Сохранённый UiRoot, настоящий HeroScreenPresenter/SettingsRuntime/window, real production port к изолированному GameRoot; реальные значения, все ползунки/переключатели/сегменты, немедленное применение и повторное открытие |
| Подписки | Повторные Open/Close/rebind не добавляют слушателей Account/Preferences; повторный audio Bind оставляет один слушатель канала; disable/destroy feedback снимают боевой listener, enable/rebind подключают ровно один |
| Сохранение | JSON → новый UserSettingsService, неизвестная версия/неполный/повреждённый JSON, реальные PlayerPrefs store round-trip 0/100% со всеми флагами. Исходный settings-ключ восстановлен в finally. Снимок сервиса не даёт менять его извне (прежний тест) |
| Бой и числа | Настоящий `GameRoot.Update → CombatPresented → HeroScreenPort → HeroCombatFeedback`: число/цель/сумма/тип точно соответствуют Vitals, бой продолжается с открытыми настройками. Отдельные damage/healing buckets за 0,5 с, flush смерти/смены режима, ограничение 64 активных чисел |
| Эффекты | Немедленные переключатели, cooldown вибрации/тряски и их счётчики, возврат камеры при отключении/смене забега; реальные mild/strong tint у SpriteRenderer. Haptic подменён счётчиком, физический Android-отклик не проверен |
| Независимость симуляции | Два одинаково seeded боя при противоположных значениях всех предпочтений дают побайтно одинаковые codec snapshots, включая HP, часы, очереди событий и RNG. Управление настройками без боя не меняет game snapshot и не пишет игровые saves |
| Приоритеты/ресет | Mandatory Power choice закрывает Settings и language picker, gear не обходит выбор, бой продолжается. Финальная Reset confirmation запрещает Settings, отмена возвращает доступ. Настоящий подтверждённый reset сохраняет предпочтения, прежние числа/агрегация удаляются, одна durable запись |
| Восстановление UI | Существующий GameplayViewState JSON восстанавливает панель экипировки + открытые настройки, громкости и нормализованную прокрутку. Это проверка контракта на копии, без запуска приложения заново |
| Язык | Единый IBM.Language, RU/EN выбор из окна, настройка сохраняется, подписи сохранённого UiRoot/данные подключённых вкладок используют общую таблицу. 660 уникальных ключей на язык, наборы совпадают. Прежний тест сохраняет выбор пользователя поверх языка устройства |
| Аккаунт/аудио | Реальный unconfigured GooglePlayAccountService не даёт фиктивного входа; production-каталог без SDK/config/клипов. Account UI проверен через изолированный сервис для busy/error/retry/connected/disconnected и аватара. Два настоящих AudioSource независимо принимают значения, включая 0/100% |

Исправления production: снятие старых подписок окна при Close/rebind; симметричный lifecycle
боевого feedback; очистка временного feedback при смене run ID. Domain/Application, формулы,
навигация/очередь, префабы, сцены, каталог, builder, арт и шрифты не менялись.

[Первый baseline](Integration-9-Baseline.json): **12/16**, воспроизведены две ошибки подписок;
ещё два падения относились к подготовке тестов (у RunId нет setter; заменённая Session требовала
перенастроить изолированный gameplay loop). Затем исправлена фикстура pending offer:
она обязана иметь account unlocks для успешного codec validation. Смена run ID и настоящий
reset подтверждают очистку прежнего feedback.
[Промежуточный 20/21](Integration-9-View-Fixture.json) был ошибкой тестового Canvas:
WorldSpace-копия требовала единичного масштаба перед проверкой ScrollRect. После исправления
фикстуры восстановление проходит с **прежним production-кодом прокрутки**; пробное изменение
этого маршрута удалено. Это не исправление игрового бага прокрутки.

Повтор из корня репозитория при готовом Editor без Play:

```powershell
$unityProject = (Resolve-Path -LiteralPath 'Unity Project [Idle build master]/IdleRPGBuildMaster').Path
unity command --project-path $unityProject recompile
unity command --project-path $unityProject recompile_status
# После completed / compilationFailed=false:
unity command --project-path $unityProject run_tests --mode editor --filter IBM.Tests.EditMode --filter_type assembly --async_tests true
unity command --project-path $unityProject test_status --result-only
# Только новые проверки пункта 9: --filter IBM.Tests.EditMode.SettingsIntegrationTests --filter_type testName
```

Player saves не читались/не менялись: использованы копии состояния, in-memory ISaveStore и
prefab contents. Исходные языковая/settings preferences восстановлены. `git diff --check`
успешен; diff от dev по Prefabs/Scenes/Art/Editor/UI пуст. Новых зависимостей нет.
Финальная компиляция: completed / failed=false / compilationFailed=false. Editor ready,
Play stopped. Console groundTruth **0 errors / 0 warnings / 6 logs**, sample
`2026-10-29T14:48:08.7173828Z`, cursor 537/session `cd6b352249b74b13b43e6959ddf2f524`.
Накопительный Pipeline counts содержит прежние записи и не заменяет текущий groundTruth;
Console не очищалась ради результата. Целевой 21/21 выполнен до дополнительных assertions
точного числа preference/audio listeners; финальный общий 244/244 включает эти assertions.

По AGENTS.md **Play Mode, настоящий ввод и игровой маршрут на живом сохранении, визуальный
рендер/базовый и короткий портрет с Safe Area, native UI, устройство/Player build и перезапуск
приложения не запускались**; это приёмка владельца. Тестовая геометрия/числа не заменяют её.
Музыка/SFX пока неслышимы без авторских AudioClip. Android SDK-ветка PGS и физическая вибрация
не скомпилированы/не проверены; зависимости Play Console и порядок включения перечислены
в контракте. Облако/перенос/объединение прогресса не входят в пункт 9.

Пункт 9 остаётся в feature до приёмки владельцем; merge в dev и push не выполнялись.
Пункты 10–11 не начинались. Точные коммиты кода и документации — в Git и текущем handoff.
