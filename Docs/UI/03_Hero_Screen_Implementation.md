# Экран «Герой»: первый этап сборки

**Уточнение пункта 3, 29 октября:** [текущая очередь](05_Equipment_Swap_Implementation.md) уже имеет production-адаптер; подтверждённый ноль отличается от прежнего отсутствующего API. Бой продолжается даже во время обязательного выбора; окна блокируют ввод, не симуляцию. Добавлено восстановление run-scoped состояния панелей при перезапуске. Исторические проверки паузы/неподключённой очереди ниже не описывают новую версию; финальный Play-прогон по-прежнему ожидает владельца.

## Верхний HUD v1.1

Игровая сцена `HeroScreen` использует обновлённый `UiRoot.prefab` в той же оболочке Safe Area. Слева расположены событие, награда за активное время и сокровищница. Справа расположены настройки, коллекции, гардероб и видимая кнопка питомцев без действия. Награда и сокровищница сохраняют свои позиции, когда кнопка события скрыта. Центральная группа центрируется независимо от обеих колонок. Её зона нажатия сохраняет штатный маршрут в Мир и его ограничения.

| Элемент | Источник и маршрут |
|---|---|
| Локация, этап и прогресс | `HeroScreenQuery` читает выбранный этап текущего забега. `HeroScreenPresenter` локализует название. `StageProgressView` отображает засчитанные победы и количество боёв из `StageTraversal`. Босс остаётся отдельным этапом, а Endless отображает текущий уровень, включая предусмотренные бои с боссом. Фаза босса продолжает поступать из боевой проекции. Для зимней локации используется существующий тематический спрайт. |
| Награда за активность | `HeaderRewardView` читает `IRewardsScreenPort` и `IRewardsProgressPort`, показывает отсчёт, готовность или подтверждённое получение. Кнопка вызывает штатное получение награды либо информационное окно. |
| Сокровищница, настройки, коллекции | Сокровищница вызывает `ShopPanel.OpenStore` и получает уведомление из модели наград. Настройки открываются через `HeroScreenPresenter`. Коллекции открывают существующую панель, красная точка следует состоянию доступных наград. |
| Гардероб | `SkinWardrobePresenter` открывает существующее окно и читает `HasUnseenSkins` для уведомления. |
| Событие | `SeasonEventPresenter` выбирает событие по действующим правилам и использует `ConfirmedSeasonUtc`. `SeasonHudButton` отображает его эмблему, локализованное название и отсчёт до закрытия или будущего открытия. После закрытия текущий событийный забег по-прежнему доступен, а окно события открывается прежней кнопкой. Эмблема назначается в `SeasonEventPresentation` по ID темы. Новый сезон использует тот же компонент и свой набор локализации и графики. |

`UnifiedCombatHeaderLayout` пересчитывает геометрию при изменении размеров прямоугольника Safe Area. На коротком экране размер эмблемы и высота левой группы ограничены, чтобы освободить место над полосой здоровья героя. Обычные кнопки используют пропорции HUD01 и один способ оформления. Гардероб, питомцы и сокровищница созданы из `MainHudSideButton.prefab`. Кнопки и текст настроек, коллекций и награды сохраняют существующие ссылки. Прогрессия переиспользует созданные маркеры и соединители, меняя спрайты при изменении состояния. Награда за время опрашивает текущую проекцию пять раз в секунду и обновляет текст при изменении отображаемой секунды. Кнопка события обновляет время раз в секунду через существующий presenter.

`Assets/Project/Art/UI/MainHud` содержит игровые спрайты HUD01–HUD07 и HUD09–HUD17 из v1.1. HUD01, HUD10 и HUD12 используют индивидуальные границы нарезки. Спрайты входят в атлас `MainHud`. Обычная центральная панель использует деревянный спрайт `location_01_plaque`. Название локации, этап и маркеры расположены внутри плашки сверху вниз. Команда **IBM → Main HUD → Apply v1.1** применяет оформление к существующему префабу и настраивает импорт. Нижняя панель, AUTO, реклама, боевые акторы, сохранения и игровые команды остаются в существующих компонентах.

Кадры Unity, список изменённых файлов и результаты тестов приведены в [отчёте проверки](MainHudVerification/README.md).

## Интеграция, пункт 1 — 29 октября 2026

**Статус: код подготовлен; итоговая игровая и визуальная приёмка ожидает владельца.** Владелец остановил Computer Use и перенёс последующие игровые проверки на свой запуск. Исторические записи ниже не подтверждают приёмку этого изменения.

- По [актуальному плану интеграции](11_Screens_Game_Integration_Tasks.md) нижняя навигация: **Герой / Экипировка / Силы / Ресет / Коллекции**. Верхняя прежняя Powers-кнопка стала **Миром**, со значком карты; число сил и NEW перенесены на нижнюю вкладку Силы. Название локации, стадия и верхний Мир идут через один `OpenWorld` / `WorldRequested`. Пока пункт 10 не подключён, показывается честное сообщение о следующем этапе. Верхний EXP открывает Героя.
- `GameplayPanel` задаёт индексы разделов. Единый маршрут скрывает соседние панели, сохраняет их экземпляры/скролл и не перепривязывает списки на каждом HP-тике. Готовые размеры, шрифты, арт, Safe Area и раскладка экранов сохранены. Обновлён именно `UiRoot.prefab`, без полной пересборки Hero и остальных экранов. Меню **IBM → UI → Integrate Hero Shell** повторяет точечную миграцию; полный Hero builder вызывает тот же шаг.
- Существующие покупки, Auto Push, порт сессии, надетая экипировка, коллекции, настройки и событийный боевой отклик сохранены. Пустой/неподключённый Reset не выдаётся за рабочую экономику. До пункта 5 нижние Силы показывают прежний список реальных названий в диалоге; тестовые карточки PowerDex в обычном запуске не подставляются. Кристаллы остаются «—».
- Старый **рабочий** обязательный диалог силы сохранён до пункта 4. Его контекст включает run ID, milestone ID и ID кандидатов; HP-тик не пересоздаёт кнопки, язык сохраняет выбор. Устаревшее/исчезнувшее предложение сбрасывается. Подтверждение закрывает окно только после `Applied`; ошибка перечитывает предложение. Обязательность проверяется также перед переходом, Auto Push и покупкой по удержанию. Панели не меняют `Time.timeScale` и симуляцию.

### Контракт зависимости для пункта 3

В `Scripts/Presentation/UI/GameplayNavigation.cs` добавлен **только контракт адаптера** `IEquipmentQueueScreenPort.ReadEquipmentQueue()` → `EquipmentQueueData(ContextId, Count, Candidate)`. Производственного API очереди пока нет; `HeroScreenPort` намеренно его не реализует. Отсутствующий адаптер означает недоступную зависимость, а не подтверждённый ноль; бейдж скрыт. Старый `RunState.Inventory` не интерпретируется как очередь.

Пункт 3 должен дать снимок из той же сессии через порт либо `HeroScreenPresenter.BindEquipmentQueue`. `Count` включает текущего кандидата; при нуле `Candidate == null`, при положительном числе кандидат обязателен. `ContextId` стабилен на боевых тиках, но меняется при смене забега, кандидата, сравниваемой вещи или цены. Оболочка перепривязывает сравнение только при смене контекста, сохраняя busy-состояние и прокрутку. Решения, цены, порядок, сохранение и переход к следующему предмету принадлежат пункту 3.

Из другой вкладки Экипировка открывает авторитетного кандидата при его наличии, иначе надетые вещи. «Моя экипировка» оставляет кандидата; нижняя вкладка возвращает к нему. При опустошении очереди скрывается бейдж и открываются вещи. Прежняя отдельная кнопка «К сравнению» скрыта. Проверена только оболочка на тестовом адаптере; реальный дроп/продажа/сохранение очереди этим не реализованы.

### Проверки и запуск владельцем

Финальная компиляция Unity 6000.6.5f1 после всех правок: **0 ошибок, 4 прежних предупреждения**, `compilationFailed=false`, `compiling=false`. Подтверждено наличие последних WorldRequested/restore-hook в загруженных сборках; Play оставался остановленным. Таблицы RU/EN содержат по **597 уникальных одинаковых ключей**. `git diff --check` проходит. Служебные изменения динамических font caches от Editor отменены; исходные шрифты не менялись.

До переноса проверки владельцу Unity компилировал изменения; в Play на копиях сессии прошли фактические UI callbacks VIT: 1 покупка за 1 EXP, 10 за 385 EXP, Max — 66 за 98021 EXP. Проверены контрактные маршруты непустой/пустой очереди, «Моя экипировка», повторный вход, сохранение busy и скрытие нулевого бейджа. Настоящий GameRoot не отключался, его EXP эти проверки не меняли. Эти результаты относятся к промежуточной ревизии; последние защитные правки требуют повторного запуска.

Обычный bootstrap был запущен в отдельном QA-каталоге сохранений, без Preview. Бой не прошёл: Editor передал потерю фокуса, и GameRoot штатно оставался в состоянии отсутствия. Попытка Computer Use остановлена владельцем. **Настоящие бой → покупка → выбор → перезапуск, финальная визуальная проверка и устройство не подтверждены.** Play остановлен, исходные productName, путь сохранений и языковая настройка восстановлены. Оригинальный каталог прогресса не подменялся тестовыми данными.

Для проверки без изменения личного прогресса:

1. Открыть сохранённую `Assets/Scenes/HeroScreen.unity`, вне Play выбрать **IBM → UI → Hero Integration QA → 1 Start isolated game**. Это настоящий GameRoot с обычным bootstrap, но отдельным persistent-data каталогом, а не отключённая симуляция/Preview. Держать Game View в фокусе, чтобы сессия не считала игрока отсутствующим.
2. Вручную пройти бой → покупку → обязательный выбор → вкладки Экипировка/Коллекции/Силы → настройки. Проверить 1/10/Max, удержание, цену/прирост и EXP, живые HP/готовность/цель/эффекты, продолжение боя при просмотре, язык и отсутствие сброса скролла. Пока пункты 3/5/6/10 не подключены, не ожидать реальную очередь, полный PowerDex, экономику ресета или карту.
3. Меню **2 Snapshot purchases and queue contract** и **3 Snapshot combat HUD** выполняют проверки на копиях текущей сессии; они не заменяют реальный боевой маршрут. Вторая проверка подготовлена для обычных акторов, смерти/восстановления и Normal/Fortify/Exposed босса; новый HUD-helper ещё не запускался. Не запускать их одновременно с ручным нажатием игровых кнопок.
4. Проверить RU/EN, Game View 1206×2622 и 1080×1920; на коротком экране включить Editor-only `SafeAreaRoot.previewInsets`, прокрутить до конца, проверить верхний Мир, нижние Силы и счётчики. После проверки отключить previewInsets без сохранения тестовых overrides.
5. Для сохранения/загрузки остановить Play обычной кнопкой, затем снова Play, пока имя продукта ещё QA; сверить покупки, силы и Auto Push. В конце выбрать **4 Stop and restore project** — восстановление переживает domain reload. Если Play уже остановлен, это же меню сразу возвращает исходные настройки проекта.

Ветка: `feature/hero-game-integration` от `dev` (`ea57903`). Merge в `dev` отложен до игровой приёмки владельцем; остальные пункты не начаты. Посторонние перемещения/новые референсы в `MAterials/` сохраняются отдельно.

Источник визуала: `MAterials/UI Screens/Chibi RPG Battle Stats Interface.png`. Сборка разрешена владельцем; остальные основные панели подключаются следующими этапами.

## Состав первого этапа

| Элемент | Компонент / источник |
|---|---|
| Локация, стадия, EXP, множитель, Auto Push | HeroScreenView ← HeroScreenPresenter ← IHeroScreenPort ← Application |
| STR/VIT/AGI/DEX, прирост и цена | StatPurchaseRow prefab; единая Application quote для 1/10/Max |
| Покупка | Одна revisioned/deduplicated команда на весь пакет; сохранение после успеха |
| HP, готовность, цель, эффекты | ActorHud prefab; данные по actor ID |
| Персонажи | CombatActor prefab, SpriteRenderer; 3 колонки × 2 ряда, настраиваемый визуальный сдвиг |
| Основная панель | ScrollRect → Viewport/RectMask2D → Content/VerticalLayoutGroup + ContentSizeFitter |
| Производные параметры | 8 значений, сетка на две колонки; раскрытие/сворачивание |
| Силы | Кнопка списка и минимальное обязательное окно выбора с явным подтверждением |
| Остальная навигация | Сохранены места и кнопки; уведомление о следующем этапе вместо имитации готовых панелей |
| Кристаллы | Подготовлен UI-компонент, баланс пока не подключён; отображается «—» |
| Арт и тексты | HeroScreenCatalog SO, отдельные PNG, TMP font asset |
| Адаптивность | CanvasScaler, процентные RectTransform anchors, единый SafeAreaRoot |

Числа и персонажи берутся из текущей сессии, а не с картинки. Старт игры не обязан выглядеть как нарисованная стадия 6 с накопленным EXP.

## Арт

Встроенный image_gen использован в режиме генерации по визуальному референсу для подготовки чистого фона `GreenFields.png`, прозрачного атласа `CharactersAndIcons.png` и прозрачного `PanelAtlas.png`. Unity импортирует отдельные Sprite subassets; исходный макет не используется как плоский игровой UI. Основные панели используют 9-slice; простые служебные основы создаются Editor-инструментом.

Сгенерированные ресурсы требуют визуальной приёмки владельцем: их можно заменять через SO без изменения игровых правил. Целый макет повторно не генерировался.

## Рабочие файлы

- Unity scene: `Assets/Scenes/HeroScreen.unity` — отдельная сцена, SampleScene сохраняется.
- Prefabs: `Assets/Project/Prefabs/UI/HeroScreen/`.
- Catalog: `Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset`.
- Builder: `Assets/Project/Editor/UI/HeroScreenBuilder.cs`, меню `IBM/UI/Build Hero Screen`.
- Runtime: `Assets/Project/Scripts/Presentation/UI/`.

## Как открыть и править

Открыть `Assets/Scenes/HeroScreen.unity` в Unity 6000.6.5f1 и нажать Play. Режим игры подключает текущую локальную сессию и её сохранение. Смена вкладок, кроме Hero, пока показывает уведомление о следующем этапе; кристаллы не начисляются и не тратятся.

Редактировать `UiRoot.prefab` и вложенные префабы обычными средствами Unity. Каталог задаёт шрифт, подписи, спрайты, размеры верхней границы панели/навигации, частоту обновления и jitter. Координаты формации находятся в `HeroScreenPresenter.LateUpdate`; они влияют только на представление. Builder предназначен для воспроизводимой исходной сборки и **перезаписывает созданные им префабы и сцену**: после ручной правки их не следует пересобирать без переноса изменений в builder.

Меню `IBM/UI/Preview Six Enemies (Play Mode)` включает временный визуальный fixture. Он не добавляет врагов в симуляцию и не сохраняет тестовые данные. В этом режиме игровые команды недоступны; выход из Play возвращает обычную привязку. В SafeAreaRoot доступны Editor-only previewInsets для проверки вырезов.

## Проверено 2026-10-11

- Editor обновлён до 6000.6.5f1; CLI — 1.0.0-beta.13; Input System — 1.20.1. Pipeline 0.8.0-exp.1, uGUI 2.6.0; импортированы официальные TMP Essential Resources.
- Unity-компиляция: 0 ошибок, 0 предупреждений.
- Edit Mode: **41/41 passed**, включая сумму пакетной покупки, Max на точной границе бюджета и лимите long, атомарность/повтор команды. [Полный результат](Verification/HeroScreen-EditMode.json).
- Play Mode через реальные UI callbacks: VIT 1 → 2, EXP 78.3051 → 77.3051; режим 10 показал 505 EXP и недостающий баланс, Max — 54 EXP. Auto Push переключён и возвращён. Проверка выполняла настоящую покупку в локальной тестовой сессии.
- Выбор силы: до выбора 0, после выбора варианта 0, после Confirm 1. Одного выбора карточки недостаточно для выдачи.
- Проверены портрет 1206×2622, короткий 1080×1920 и планшет 1600×2560; шесть врагов и Safe Area с отступами. На коротких экранах часть Derived Stats уходит в штатный ScrollRect; прокрутка до конца открывает последние строки.
- Снимки из Game View находятся в `Docs/UI/Verification/Screenshots/`: `HeroScreen-review.png`, `HeroScreen-six-safe.png`, `HeroScreen-short-safe.png`, `HeroScreen-short-scroll.png`, `HeroScreen-tablet.png`. Кадры с шестью врагами используют визуальный fixture, остальные — текущую сессию. Ранние проверочные снимки могут содержать предыдущий вариант оформления.
- Один вызов Pipeline получил main-thread timeout 5s; после повторного вызова с 50s проверка выполнена. Это инструментальная ошибка; ошибок runtime-компонентов экрана в просмотренной консоли не обнаружено.

## Границы этой версии

Это первая рабочая сборка Hero, а не завершение всех экранов игры. Кристаллы имеют место и иконку, но не подключённый account balance. Equipment/World/Reset/Collection и полные Settings/осмотр/офлайн-отчёт остаются следующим этапом. Базовые фазы босса и downed/reviving отображаются, но их визуальная приёмка во всех состояниях ещё не проведена. До трёх эффектов показаны значками у владельца; полный список доступен через его осмотр. Для неизвестного эффекта используется заменяемая иконка по умолчанию.

Сгенерированные персонажи и панели близки к выбранному направлению, но не являются точным извлечением оригинального арта. Их визуальная приёмка и финальная полировка остаются отдельным шагом. Проверки выполнялись в Editor Game View, не на физических телефонах; сборка Android/iOS не выполнялась.

Git: изменения не закоммичены; base HEAD `0e4a8ab`, ветка main. Предшествующие изменения рабочего дерева сохранены.

## Визуальная корректировка: блок 1 — 2026-10-11

После сравнения скриншота с макетом работа разделена на три последовательные приёмки владельцем: (1) композиция/читаемость, (2) материалы/иконки/детали HUD, (3) состояния/предпросмотр/адаптивность. Не переходить к следующему блоку до одобрения текущего.

В первом блоке увеличены базовые размеры текста на 25%, высота кошельков и кнопок покупки, портрет укрупнён. Высоты PurchasePanel и DerivedStats изменены на 530 и 390 единиц; большая пустая полоса внизу устранена. Название локации остаётся в одну строку с autosize. Отдельный ExecuteAlways-компонент BattleBackdropLayout позиционирует фон одинаково в Edit/Play Mode; раньше раскладка фона существовала только в runtime Presenter.

Повторный скриншот владельца показал недостаточный масштаб текста. Проверка сериализованных TMP-полей не обнаружила сброса размера шрифта. Во второй итерации блока 1 множитель базовых размеров поднят с 1.25 до 1.5 (ещё 20%); для однострочного названия локации оставлен 1.25 с autosize. Проверен и сохранён кадр непосредственно в 410×894: `Docs/UI/Verification/Screenshots/HeroScreen-block1-v2-410.png`. Компиляция без ошибок. Сцена и префабы пересобраны, Play остановлен. Блок 1 всё ещё ожидает одобрения; блоки 2–3 не начаты.

## Визуальная корректировка: блок 2 — 2026-10-11

Владелец одобрил переход ко второму блоку; общий масштаб текста сохранён. Панели получили нативную геометрию `UiRoundedPanel` (наследник uGUI Image): мягкие светлые секции, тёмные неактивные вкладки, полупрозрачный верхний HUD, отдельные палитры для кошельков, покупки и выбора. Существующие картинные атласы остаются в проекте; перерисовывать их не требуется. Геометрия панели и её радиус редактируются в компоненте.

Добавлены обычный Arial для поясняющих подписей и Derived Stats, крупнее иконки характеристик/шлем/валюты, подложки прироста, чередование строк, монохромные значки, разделители колонок/строк и стрелка сворачивания. На EXP-звёздах появились подписи. Auto Push разделён на название, треугольник и цветное ON/OFF. У Powers — отдельная молния, круглый счётчик и подложка NEW. Прогресс локации показан четырьмя точками и значком босса; Fortify сохраняет отдельную полосу разрушения защиты.

Вкладки содержат выключенные по умолчанию визуальные бейджи. `HeroScreenView.SetNavigationNotification(tab,visible)` — точка подключения будущих уведомлений; игровые правила обнаружения нового контента не добавлялись. На проверочных кадрах эти бейджи включены только fixture-кодом.

Проверка: Unity-компиляция без ошибок; новая сцена запущена после пересборки; все 14 активных UiGlyphGraphic имеют CanvasRenderer. Первоначальная ошибка отсутствующего CanvasRenderer исправлена обязательным компонентом; после новой сборки groundTruth консоли показывает 0 ошибок/предупреждений. Callback-проверки: режим 10 выделяется синим, Derived Stats скрывает содержимое вместе с разделителем и раскрывается обратно, подсказка EXP открывается/закрывается. Проверены кадры 1206×2622 и 410×894; после изменения размера выполнен ForceMeshUpdate TMP для актуального SDF-масштаба. Игровая логика не менялась; набор экономических тестов повторно не запускался.

Кадры: `Docs/UI/Verification/Screenshots/HeroScreen-block2-review.png` и `HeroScreen-block2-410.png`. Использованы три врага из временного визуального fixture, без изменения сохранённой формации. Новые монохромные значки являются редактируемой геометрией uGUI, а не точным извлечением оригинального арта. Блок 2 ожидает визуальной приёмки. Блок 3 — заполненный Edit Mode preview, состояния и полная адаптивная проверка — ещё не начат. Изменения не закоммичены.

Unity-компиляция прошла без ошибок; новый кадр Game View: `Docs/UI/Verification/Screenshots/HeroScreen-block1-review.png`. Для сопоставимости кадр использует временный fixture с тремя врагами; формация на шесть мест сохранена. Значения не копируют макет и не являются предметом визуальной приёмки. Материалы и детали HUD ещё не исправлялись в этом блоке. Во время автоматического обновления сборок после выхода из Play соединение CLI оборвалось; проверка ready и повторная проверка компиляции успешны. Изменения не закоммичены.


### 2026-10-11 — block 2, depth correction (awaiting visual review)
- UiRoundedPanel now draws layered bevels, raised bottom lips, upper highlights and stronger face gradients. Gold stays warm; selected blue and dark navigation use distinct palettes. Font sizes unchanged.
- Portrait crop shifted up/right; wallet and derived-stat icons enlarged. Mode 1 has selected styling in the generated prefab before runtime binding.
- Added transparent HudSymbols.png with separately imported hud.lightning/hud.boss sprites, replacing the simplified native glyphs. Source generated with built-in imagegen using the approved mockup as style reference; atlas lives inside Assets. Stable sprite IDs retained on rebuild.
- Rebuilt UiRoot, StatPurchaseRow, catalog and HeroScreen scene through HeroScreenBuilder (no YAML edits). No gameplay-rule changes. Existing dirty working tree preserved; no commit.
- Checks: Unity recompile returned 0 errors / 0 warnings; Play Mode mode-10 selection callback returned true. Inspected final 410x894 Play Mode capture Docs/UI/Verification/Screenshots/HeroScreen-block2-depth.png with the six-enemy visual fixture. Currency placeholder verified as U+2014 after correcting an intermediate source-encoding error. Current console sample reported 0 errors / 0 warnings (historical CS0618 warnings in preview helper remain in log).
- CLI Edit Mode screen capture returned only the camera background even though Canvas and SafeArea were enabled and had valid dimensions; it is not evidence of the final UI. Use the verified Play Mode capture. The similarly named depth-editor capture is diagnostic only.
- Play Mode stopped after verification. Full reference fidelity is not claimed: scenery/character art and combat presentation remain different. Block 3 not started; block 2 awaits owner review.


### 2026-10-11 — block 2, painted 9-slice skins and portrait
- Replaced cream/inset/gold/blue/navy panel geometry with imported 9-slice painted sprites; UiRoundedPanel keeps native geometry fallback for glass, wallets and custom primitives. Serialized paletteSprites support selected/unselected mode transitions through SetPalette. MainTexture delegates to Image for skinned panels.
- Added PaintedPanels.png and HeroPortrait.png under Assets/Project/Art/UI/HeroScreen. Generated using built-in imagegen; prompts preserved in Verification/Painted-Art-Prompts.txt. No image-processing scripts used to alter raster pixels. Atlas split via Unity SpriteDataProvider with stable IDs and explicit slice borders. Interior panels/modes use inset source rectangles to exclude dark outer outline.
- Portrait now uses its own centered asset (no combat-sprite zoom). HUD EXP icon and boss marker enlarged; NEW badge moved inside lower Powers area to avoid Auto Push overlap. Sizes of fonts unchanged.
- Rebuilt generated scene, catalog and prefabs using builder. Recompile 0 errors/0 warnings. Play Mode mode-10 selection returned sprite paint.blue. Inspected initial 410x894 and final 1206x2622 captures; final source-rectangle correction verified in HeroScreen-block2-painted-full.png. HeroScreen-block2-painted.png is an intermediate smaller capture before the last corner correction.
- Six enemies in verification are a visual fixture; no claim of final combat layout or full mockup fidelity. No game-rule changes. Editor returned to stopped Play Mode, GameView 1206x2622. Block 2 awaiting owner review; block 3 not started. Existing dirty tree preserved, no commit.


### 2026-10-13 — owner art integration prepared, Unity license blocked
- Owner confirmed final Hero UI assembly; Derived Stats must always remain expanded, with no chevron. Existing primary-stat icons retained; final portrait deferred.
- Copied original owner slices and corrected Opaque derived icons to Assets/Project/Art/UI/HeroScreen/Owner. Copied Nunito Sans 800 / Roboto Condensed 600 static TTF and OFL licenses into Fonts. No external Materials dependency in resulting runtime assets.
- Added HeroScreenFinalArt partial builder: imports/slices owner sprites, creates TMP assets, skins panels/buttons/navigation/wallets, applies opaque derived icons, masks temporary portrait, configures combat bar sprites and target. Selected mode palettes stay dynamic. Owner EXP sprite has no duplicate overlaid EXP monogram. Empty Power count badge hidden. Known existing strength/agility/vitality effect IDs mapped to restored sword/boot/heart icons; other art is available without inventing status rules.
- Removed derived collapse listener and builder chevron; final skin pass removes header Button. Updated nested purchase-row builder too.
- Verification: separate dotnet net8 compile of project runtime and Editor source against installed Unity/package references succeeded, 0 errors, 3 CS0649 warnings on existing serialized GameRoot fields. This is NOT Unity compilation or Play Mode verification and does not validate assembly boundaries/assets.
- BLOCKER: Unity 6000.6.5f1 fails launch: licensing Code 404, Found 0 entitlement groups and 0 free entitlements matching requested entitlement ids, No valid Unity Editor license found. The log is available in Git history at `52b49a5:hero-final-editor.log`. Owner asked to activate in Unity Hub and reopen project.
- Generated prefabs, scene and catalog have NOT been rebuilt with this pass. After license activation: Unity recompile, HeroScreenBuilder.Build, inspect owner-art result, test purchases 1/10/Max with isolated state, fixed derived section, ScrollRect at short ratio, Safe Area, six-enemy fixture; inspect screenshots before claiming done.
- Existing dirty working tree retained; no commit. Do not call this final-ready until Editor validation succeeds.


### 2026-10-13 — Hub launch resumed; generated assets rebuilt
- Hub-launched Unity is reachable; licensing blocker resolved. Unity compilation returned 0 errors/0 warnings. HeroScreenBuilder.Build completed and saved scene, UiRoot, nested prefabs, owner-art catalog and TMP assets.
- Play fixture confirmed derivedContent active, derivedToggle null, NunitoSans-800 bound. Initial full screenshot: Docs/UI/Verification/Screenshots/HeroScreen-owner-final.png (INTERMEDIATE: before HP fitting fix, not final proof).
- Fixed HP label invisible with new font due too-small height/ellipsis: no wrap, autosize range 18..36. Reduced header/wallet icons to prevent text collision. Recompiled and rebuilt afterward successfully. Final visual recheck pending.
- Added Editor-only HeroScreenChecks.Purchases: invokes UI callbacks for 1/10/Max against GameSession copies, verifies debit and unchanged live EXP, then restores six-enemy fixture. It has compiled but has NOT yet run.
- Running StatPurchaseQuoteTests through synchronous Pipeline run_tests timed out (3 tests selected, no pass results). Editor stopped responding to eval/test_status/set_autotick/cancel_tests; status heartbeat still ready. Owner asked to restart via Hub. Do NOT report those tests as passed. Avoid synchronous test-runner retry; continue Play Mode QA after restart.
- Pending: run HeroScreenChecks.Purchases; capture fixed HP labels and final UI; verify Safe Area and short-screen scrolling; restore stopped Editor/reference GameView. Do not claim final ready. Existing dirty tree/no commit.

### 2026-10-13 — Play Mode QA completed after Hub restart
- Supersedes the pending/blocker entries above. Owner art, fonts, scene, catalog and prefabs rebuilt and saved. Unity compilation: 0 errors, 0 warnings; final Console query: 0 errors. Play Mode stopped; GameView restored to 1206x2622.
- HeroScreenChecks.Purchases passed using isolated copies and the production CombatBuildTransition policy: mode 1 bought 1 (4 EXP), mode 10 bought 10 (505 EXP), Max bought 32 (12528 EXP). Live EXP unchanged by test purchases. Initial helper failure LiveStatPolicyRequired was corrected in the test adapter, not bypassed in gameplay.
- All seven actor HP labels render nine characters. Six enemies use a transient 3-column x 2-row fixture; the screenshot is a visual fixture, not a persisted combat state.
- Verified 1080x1920 with simulated Safe Area anchors (0,.03)..(1,.96). ScrollRect content 932 vs viewport 714.29; scrolled to bottom and visually checked all derived stats and navigation. Fixed Auto Push autosize: title not truncated; ON renders both characters.
- Derived content remains active; derivedToggle null; no collapse arrow. Snapshot fixture now selects mode 1 to match its mode-1 purchase DTO.
- Screenshots: Docs/UI/Verification/Screenshots/Hero-Final-1206.png and Hero-Final-Short-Safe.png. Short screenshot intentionally shows the bottom scroll position.
- Limitations: no mobile device/build verification; timed-out Test Runner results are not passes. Other tabs remain placeholders; final hero/portrait, full combat animation and crystal economy remain separate scope. Unknown status icons still use catalog fallback. Visual approval belongs to the owner.
- Working tree retains existing changes and new UI assets; no commit created.

### 2026-10-13 — Reference fidelity refinement
- Rebuilt saved scene/prefabs after owner-approved visual correction pass. Background framingZoom 1.12, top aligned without exposed clear-color strip; uses existing temporary background, not an exact reproduction of mockup scenery.
- Reduced location/settings/header/navigation icon bounds, increased Stage dots/track, adjusted Powers NEW badge, Auto Push bounds and navigation label padding. Purchase/header/derived typography scaled down 12% where oversized. Preserved owner sliced skins.
- Added visible alternating purchase row tints and derived row/column dividers. Derived Stats stays expanded, no arrow.
- InlineTextIcon follows multiplier preferred width with a right boundary, instead of fixed distant info icon. Actor title/HP use persisted TMP outline materials with white face dilation for readability.
- Unity compile 0 errors/0 warnings; Builder completed. Play visual QA at 1206x2622 and 1080x1920 with simulated safe insets; Auto Push not truncated, all five navigation labels have complete character counts and no truncation. Verified scroll-bottom derived content visually. Fixed short-screen navigation text disappearing by lowering autosize minimum to 16.
- Review images: Docs/UI/Verification/Screenshots/Hero-Reference-Refinement.png and Hero-Reference-Short.png (latter at scroll bottom). Six-enemy fixture only; runtime economy unchanged. Play stopped, GameView restored 1206x2622. No device validation or new gameplay test run needed for this visual pass.
- Remaining visual limitations: temporary hero/portrait/scenery; per-actor effects rather than a copied decorative global strip; source art and fonts do not provide pixel-identical mockup reproduction. Existing dirty tree retained, no commit.
