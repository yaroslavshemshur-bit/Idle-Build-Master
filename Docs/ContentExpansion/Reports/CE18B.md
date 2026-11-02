# CE18B — интеграционные проверки presentation

2026-11-02. Работа в общей автономной ветке; Git integration выполняет управляющий.

## Исправленные причины

1. Старый ResetConfirmation UI fixture клонировал UiRoot без внешней worldCamera. Реальная сцена задаёт её отдельно. Baseline воспроизведён:39/40, единственный UnassignedReferenceException. Fixture теперь создаёт изолированную orthographic camera и назначает её HeroScreenPresenter/Canvas; все assertions боя/команд/навигации сохранены, итог40/40.
2. В реальном CE22 Play screenshot AUTO рисовался поверх Settings. UnifiedCombatHeaderLayout каждый LateUpdate принудительно делал AUTO последним sibling. Удалено только это переупорядочивание: authoring/Shop builder уже размещают AUTO над нижними панелями, а Open модалей поднимает их самостоятельно. Геометрия/активность/AutoPush simulation не менялись. Проверены sibling ancestry в двух ratios и настоящий GraphicRaycaster после кадра: settings/info перехватывают точку AUTO, после закрытия target возвращается AUTO.
3. Старые UI tests ожидали10сил и брали row9 как последний, а также искали любой PNG в старой PowerIcons папке. Теперь явно ожидаются25/row24 и известный CE15 ContentExpansion путь для P011–25. Проверки captions, command neutrality, last-row reachability и точного Sprite identity сохранены.
4. Settings test обновлён с прежнего «все clips null» на пять реальных CE23 cues. Нет ослабления аккаунтных/настроечных assertions.
5. Collections fixtures модернизирует technical_validation отдельно: принят production strict codec и реальные подготовленные actor allocator, новые источники C006–8 проверяются как реализованные. Также исправлен повтор Boss1: после CE12 Auto Push уже переходит в Location2, поэтому test fixture теперь явно возвращает selectedStage к уже зачтённому Boss1 перед проверкой повторного clear. Итог34/34.

## Выполнено

| Набор | Результат |
|---|---:|
| CE16PresentationTests |15/15|
| PowerChoiceIntegrationTests |29/29|
| PowersBrowserIntegrationTests |26/26|
| EquipmentIconIntegrationTests |9/9|
| EquipmentIntegrationTests |4/4|
| WorldIntegrationTests |35/35|
| R17UnifiedHeaderTests |12/12|
| R18CombatMotionTests |19/19|
| R21ShopUiTests |9/9|
| SettingsIntegrationTests |28/28|
| ResetConfirmationTests |40/40|
| CE23AudioTests |15/15|
| CE22ProfileIsolationTests |6/6|
| CollectionsIntegrationTests |34/34|
| CE16ShowcaseTests |4/4 with swarm status powers|

Compile0/0. Evidence `Evidence/CE18B/*.json`; audio final evidence also `Evidence/CE23/UnityTests.json`. Новый runner `Tools/Codex/Run-CE18BChecks.ps1 -Classes <explicit list>` использует только CE18B output; ранние новые presentation JSON перенесены из ошибочно использованной CE18A output directory, tracked historical CE18A files восстановлены без изменения их bytes.

NOT_RUN здесь: финальные Play/device screenshots новой графики, standalone build/device lifecycle, real audio audition/performance. Это ответственность CE22; первоначальный Play обнаружил реальную modal regression и подтвердил audio output, но не заменяет финальную проверку после этих изменений.

Итого основные presentation/fixture наборы:264/264 (таблица без CE23Audio15 и CE22Profile6). Повторные прогоны не суммируются как новые cases.
