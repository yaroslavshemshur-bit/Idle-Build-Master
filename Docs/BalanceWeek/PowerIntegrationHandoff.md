# Интеграция сил в Idle Build Master

**Исходный пакет · 5 ноября 2026.** Изначально согласованы 76 карточек: 25 базовых P, три отдельные стартовые идеи A и 48 кандидатов N. Счётчик формы дал 73. Ещё N28, N30 и N42 получили прямое указание владельца «сделать так» в комментариях. Они входят в этот пакет. P026–P100 прежнего школьного каталога исключаются из обычной выдачи. Их обозначения в старых бот-пробах описывают экспериментальные слоты; например, проверенная в слоте P052 механика теперь называется N04.

[Реестр](PowerRosterDecisions.md) · [первый раунд](PowerReviewOwner.json) · [второй](PowerReviewRound2Owner.json) · [третий](PowerReviewRound3Owner.json) · [четвёртый](PowerReviewRound4Owner.json). Если формулировки разойдутся, последнее решение и текстовый комментарий владельца имеют приоритет перед старым предложением формы. Ниже они сведены в один контракт. Описание реализации и порядок работ — инженерные рекомендации. Рабочие допущения перечислены отдельно.

**Как читать.** Для каждой силы дано правило боя, модификаторы, открытие, необходимая работа и готовая строка для генерации иконки. В формулах «урон до блока», «после блока», «фактическая потеря HP» и «избыток лечения» — разные величины. Базовые числа P001–P025 сверены с текущим каталогом; использовать существующие ID эффектов и точные семантики движка там, где сохраняется поведение. Локационные «точки» — значения поля point в конкретной локации, а не номера этапов. Для новых сил условия открытия важнее предполагаемого дня или локации.

**Уточнения владельца после передачи.** Старых сохранений нет, миграция прежнего каталога исключена. Проверять сохранение нового профиля, активного боя, предложения, выбора и переноса на изолированных файлах. Тексты нужны на всех языках GameLocalization.SupportedLanguages: ru, en, es, pt-BR, de, fr, zh-Hans, ja, ko. Эти решения имеют приоритет над упоминаниями миграции и RU/EN ниже.

## Дополнение владельца — N67–N69 и текущая приёмка

Результат интеграции и проверки: [PowerIntegrationCompletion.md](PowerIntegrationCompletion.md). Полная таблица ID и условий: [PowerIntegrationStatus.csv](PowerIntegrationStatus.csv).

Текущий состав — 79 сил. N67 «Боевая ярость», N68 «Ловкая рука» и N69 «Безошибочный удар» добавлены сверх исходных 76. P013 и P017 сохраняют самостоятельные эффекты.

Приёмка исходного пакета ограничена интеграцией и тестами движка. Описание N68 и N69 ниже учитывает последующие правки.

- N67. STR ×1,5. После каждой собственной обычной атаки, включая промах, отдельный заряд +10% STR на 4 секунды, максимум 10. На пределе заменяется самый старый заряд. Суммарный множитель зарядов равен 1 + 0,1 × число зарядов. Контратаки, эхо, отражения и периодические эффекты зарядов не дают. Гибель и завершение встречи удаляют заряды. Открытие — 20 собственных обычных атак за встречу без гибели. HUD показывает число зарядов.
- N68. DEX ×2. Попадание обычной атакой даёт отдельный множитель DEX ×1,1 с базовой длительностью 3 с. Заряды перемножаются и истекают независимо. Промах обычной атакой снимает один заряд с ближайшим сроком истечения. Открытие — 2 500 итоговой DEX.
- N69. Меткость ×1,5. Итоговая меткость прибавляется к базе минимума перед его множителями. База равна `20 + итоговая DEX + 0,1 × итоговая AGI` у героя и `5 + итоговая DEX` у врага. При обеих силах формула учитывает итоговую DEX со всеми зарядами N68. Прочие прибавки (например, P017 и N04) и множители участвуют в обычном порядке. Правило применяется к герою и врагам, N56 читает итоговый минимум из DerivedStats. Открытие — 10 000 меткости и победа над вторым боссом в любом порядке. Достижение N10 подтверждает порог, победа хранится в Account.DefeatedBosses.
- Для N67 применяется действующее правило N54 об увеличении длительности новых временных баффов. Базовая длительность 4 секунды, с N54 — 6 секунд. Эхо N19 заряд ярости не создаёт.
- Локализация охватывает все девять поддерживаемых языков. Идентификаторы N67–N69 совпадают в дизайне, каталоге, сохранениях и UI.
## Маршрут интеграции

| Область | Где начать | Результат, который проверить |
|---|---|---|
| Каталог, компиляция | От Assets/Project: Content/Authoring/GameContent.asset, Content/Authoring/Tuning/BalanceTuning.asset, Scripts/Authoring/GameContentAsset.cs и Scripts/Domain/ContentCatalog.cs | Единый реестр активных ID, весов, эффектов и условий. Для новых ключей использовать устойчивое отображение design ID → runtime ID. Можно оставить A/N как runtime ID, если все потребители допускают строковые ID; иначе назначить свежие P101+ и сохранить таблицу. Не переиспользовать P026–P100 для другого эффекта. |
| Предложения и достижения | Scripts/Application/StatAchievementUnlocks.cs, GameSession.cs, WeightedPowerOfferPolicy.cs, PowerChoiceQuery.cs, PowersBrowserQuery.cs | Убрать обязательный цикл 26…100 и валидаторы старой длины; проверить фиксированные milestone, стартовый пул с P013/P015, перенос сил и отсутствие повторов. Достижение навсегда добавляет силу в пул будущих обычных предложений. Игрок строит билд из реально выпавших карт. |
| Характеристики и часы | PrimaryStatProgression, CatalogHeroStatSnapshotProvider, CombatStatResolver, CombatMath, CombatTimeline, RelativeCombatClockAdjustment | Разделить rating скорости и фактические attacks/second. Применять изменение темпа к остатку подготовки. Для процентных конверсий брать один снимок статов без рекурсии. Показания экрана героя должны совпадать с боем. |
| Триггеры и эффекты | CatalogAttackModifierPolicy, CatalogHitTakenActionPolicy, CatalogTimedHitEffectPolicy, CatalogReactiveDamagePolicy, EffectLifetimeController | Использовать существующий диспетчер и боевые часы. Новые данные нужны для источника действия, типа удара, длительности, адресата и временных ресурсов. Различать обычный удар, ответ, перенаправление, отражение, тик, эхо, платёж HP. Для каждого решить, расходует ли он счётчик и вызывает ли следующую реакцию. |
| Серии и состояния | GameSession, состояние боя/забега/аккаунта, GameSnapshotDto, UnityJsonSaveCodec | Текущее состояние стойки, счётчик, цель по instanceId, очередь тиков и оставшиеся таймеры должны переживать save/load. Встреча владеет локальными флагами, забег — переносимыми зарядами, аккаунт — открытиями. Восстановление героя не тождественно предотвращению смерти. |
| Экипировка | CatalogHeroStatSnapshotProvider, расчёт именованных эффектов и процедурных аффиксов, обработчик смены экипировки | N35 действует по правилам оружия, N66 — по источнику именованного свойства. При снятии/замене/продолжении игры не должно оставаться старого вклада. |
| Представление | Content/Authoring/Presentation/PowerChoicePresentation.asset, PowersBrowserPresentation.asset, Assets/Project/Resources/Localization/{ru,en}.json | Имя, описание, числовые статы, условие и прогресс открытия, иконка для выбора, PowerDex, текущего билда, подготовки ресета. Показывать человеку единицы и знаменатель. Для длинных эффектов проверять RU и EN на мобильном размере. |
| Экономика и боты | OfflineCalculator, награды коллекций, Tools/Bots/Program.cs, Policy.cs, Engine.cs | Пересмотреть задания Книги на 75/100 разных сил, валидатор бота P001–P100 и жёсткие пары тестового каталога. Сохранить прежние выданные награды; недостижимый порог 100 не оставлять релизной целью. Предложить числовую замену для коллекций на основании нового состава. |

### Общие правила и зависимости

1. **Сохранения.** Сначала зафиксировать старый hash каталога, pending offers, временные эффекты, mastery/коллекции, переносимые и выбранные силы во всех местах, где встречается старый ID. Предпочтительный путь — оставить старые определения для чтения и завершения старого активного забега, выключить их из новой выдачи и переноса в следующий забег. Согласовать и проверить альтернативу для уже выбранного переносимого ID и любых несовместимых активных эффектов. Новая версия схемы и только известные пары хешей. Проверить загрузку дважды, сохранность валюты, прогресса и отложенной офлайн-награды. Никогда автоматически не стирать файлы игрока.
2. **Достижимость.** Отдельно доказать выполнение каждого условия до владения самой силой. Уник и Legendary — разные признаки. Отбирать разные экземпляры в реально надетых слотах. Для «разных боссов» хранить ID, для «разных врагов одной встречи» — instanceId. Прогресс открытия обновлять вместе с причиной и до очистки состояния. Отразить в PowerDex реальный числитель/знаменатель. Для N15 проверить доступность двух именованных оружий и определение бронированного босса.
3. **Вражеские способности.** EnemyRecord сейчас описывает параметры, tags и behaviorId; отдельного списка владения силами, как у героя, в этой записи нет. Для N59 нужен минимальный каталог подходящих пассивов врага и реальные встречи с двумя силами. Для N17/N25/N30/N55/N58 и ряда открытий доказать наличие подходящего дебаффа, баффа или отражения в обычной игре. Если их нет — спроектировать минимальное наполнение, предъявить влияние на старые бои. Синтетическая раздача в тесте сама по себе достижимости не доказывает.
4. **Контракт боя.** Зафиксировать порядок попытки → шанс попадания → перенаправление → бросок урона/пробой → блок → барьер/долг → HP → смертельный исход/реакции. Это схема для проверки порядка существующего движка, а не команда переставить его этапы глобально. Для N40 различать 90% и 95% по значениям движка, без округления HUD. Для N09 принять любой удар, чей урон был уменьшен блоком. При трёх живых врагах идентифицировать источник, атакующего, жертву и основную цель раздельно.
5. **Барьер и смерть.** Определить единый порядок для N03/N06/N11/N20/N21/N39/N42/P025. Вести барьеры с лимитами по источнику. Отложенный урон и кровотечение не создают искусственные удары. Не порождать барьер из собственного поглощения бесконечно. Смертельный платёж, отмена смерти, настоящий downed, взрыв и revive должны иметь по одной точке выдачи. Восстановление и сохранение в середине тика проверять на боевых часах.
6. **Офлайн.** Использовать действующий контракт офлайн-наград. Не начислять подряд попадания, заряды, убийства или открытия, которые расчёт офлайна не моделирует. Заранее рассчитанную конкретную награду выдавать один раз. После возвращения восстанавливать только предусмотренные сохранённым состоянием таймеры. Отдельно проверить реальную семантику переносимых 30-секундных зарядов N64 при приостановке.
7. **Неустановленные числа.** Владелец одобрил направления A01–A03, долю ускорения N08, принцип шрама N13, потери HP у N17, задержки N20, отсрочки N21, цену N39, формулу избытка точности N44 и другие правила без всех констант. Вынести выбранные значения, приоритеты, веса предложений и кулдауны в tuning, подписать их как варианты для проверки. Например, для A01 испытать +25% и +50% времени после тяжёлого удара; для N20 — 25% и 40% урона в три одинаковых тика. Сопоставить на одинаковых seed. Предположения с существенным влиянием на игру согласовать одной группой вопросов после разбора данных.
8. **Идентичность при пересечениях.** P017 и N10 сохраняются обе по решению владельца. У P017 усиление минимального урона, у N10 — максимального со штрафом уклонения. N02 ослабляет блок первым попаданием героя, N57 требует трёх ударов конкретного врага по герою. Сохранить разные триггеры и несколько путей получить пробой. Не менять линейную формулу ресетного EXP ради усиления слабой сборки.

## Арт и источник промптов

Для P001–P010 найден [исходный одобренный промпт v2](<../../MAterials/UI Screens/Dynamic Assets/Powers/Atlases/atlas_powers_P001_P010_v2.prompt.txt>), [образец стиля](<../../MAterials/UI Screens/Main Screen Elements/Chibi RPG Battle Stats Interface.png>) и [проверенный маршрут импорта](../UI/Verification/Power-Icons-V2-Integration.md). Для P011–P025 CE15 сохранил [описания мотивов и правила экспорта](../ContentExpansion/Staging/CE15/README.md), [манифест](../ContentExpansion/Staging/CE15/ArtManifest.json) и [происхождение изображений](../ContentExpansion/Staging/CE15/GenerationSources.json). Промпты ниже адаптированы для одиночных спрайтов; для новых сил написаны заново. Существующие принятые спрайты P001–P025 использовать первыми, перерисовывать лишь при отсутствии либо несовпадении с новой механикой.

У каждой записи ниже **полный промпт**, его можно копировать отдельно. Задать генератору прозрачный фон, передать стилевой референс и несколько принятых игровых иконок. Выходной размер после подготовки 512×512 RGBA. Проверить настоящий alpha, отсутствие белой каймы и читаемость при 64×64 на светлой и тёмной подложке. Unity: Sprite Single, центрированный pivot, FullRect, Bilinear/Clamp, без mipmaps; стабильная .meta. Не вшивать рамку редкости или текст в рисунок. Одна сила — один свой символ во всех точках показа. Для N16 и N37 отдельно проверить, что смысл читается без необходимости пересчитывать мелкие детали.

## Карточки сил

### Существующие силы P001–P025

#### P001 — Мощь великана

**Бой.** STR ×10.

**Открытие.** Стартовый выбор локации 1.

**Интеграция.** Существующий пассивный множитель STR.

**Промпт иконки.** `Red clenched fist, short wrist. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P002 — Шаг ветра

**Бой.** AGI ×10.

**Открытие.** Стартовый выбор локации 1.

**Интеграция.** Существующий пассивный множитель AGI.

**Промпт иконки.** `Blue boot with a single white three-feather wing. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P003 — Тренировка меткости

**Бой.** DEX ×10.

**Открытие.** Стартовый выбор локации 1.

**Интеграция.** Существующий пассивный множитель DEX.

**Промпт иконки.** `Golden bullseye pierced by one straight red arrow. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P004 — Железное тело

**Бой.** VIT ×10.

**Открытие.** Первый ресет.

**Интеграция.** Существующий множитель VIT и разблокировка при ресете.

**Промпт иконки.** `Green heart wrapped in a single silver armor band. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P005 — Клеймо бури

**Бой.** При атаке 50% шанса проигнорировать половину блока. При попадании 20% шанса оглушить на 1 с, перезарядка 1 с.

**Открытие.** 1-я локация, точка 28.

**Интеграция.** Существующие пробой и оглушение.

**Промпт иконки.** `Gray shield split by a thick violet lightning bolt. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P006 — Призрачный шаг

**Бой.** При входящем попадании 20% шанса ответной атаки. При начале встречи одна дополнительная атака.

**Открытие.** 1-я локация, точка 43.

**Интеграция.** Существующие встречная и стартовая атаки.

**Промпт иконки.** `Short silver curved blade with one turquoise returning swoosh. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P007 — Огненный оберег

**Бой.** При полученном попадании отражение 20% урона; при атаке игнорировать 20% блока.

**Открытие.** 1-я локация, точка 57.

**Интеграция.** Существующие отражение и пробой.

**Промпт иконки.** `Orange flame charm encircled by a single yellow return arrow. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P008 — Силовая хватка

**Бой.** Максимальный урон ×5. Для обычного удара бросить урон дважды, взять больший. Минимальный урон ×0,5.

**Открытие.** 1-я локация, точка 72.

**Интеграция.** Доработать выбор урона обычной атаки. Два броска только для владельца, один результат урона и один комплект on-hit. Проверить последовательность RNG после загрузки.

**Промпт иконки.** `Gray armored gauntlet grasping a short upward blade. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P009 — Боевое чутьё

**Бой.** Точность ×5 и EXP ×5.

**Открытие.** 1-я локация, точка 86.

**Интеграция.** Существующие пассив и отдельный канал награды EXP; проверить боевую и офлайн-выплаты.

**Промпт иконки.** `Open blue eye with gold outline and one small blue diamond. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P010 — Облик трикстера

**Бой.** 10% шанса перенаправить входящую атаку; дополнительная атака в начале встречи. Сохранить существующую маршрутизацию.

**Открытие.** 1-я локация, точка 100.

**Интеграция.** Существующие перенаправление и стартовая атака; добавить регрессию взаимодействия с новой P024.

**Промпт иконки.** `Purple trickster mask and one cyan bent arrow. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P011 — Дыхание дракона

**Бой.** При атаке 50% шанса игнорировать 70% блока.

**Открытие.** 2-я локация, точка 14.

**Интеграция.** Существующий вероятностный пробой.

**Промпт иконки.** `Dragon muzzle breathing a flame through a shield. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P012 — Подчинение

**Бой.** 30% шанса заставить атакующего ударить себя, EXP ×10.

**Открытие.** 2-я локация, точка 28.

**Интеграция.** Существующие перенаправление и канал EXP.

**Промпт иконки.** `Violet mind-eye beneath a small gold crown. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P013 — Сила сквозь боль

**Бой.** При полученном попадании герой получает временный множитель STR ×1,1. Накопление сохраняется. Сравнить продолжительность 1 и 2 с с текущими 5 с.

**Открытие.** 2-я локация, точка 43; также входит в расширенный стартовый выбор.

**Интеграция.** Переиспользовать стеки с таймером, менять только параметры. Сравнить DPS на быстрых врагах и время до босса.

**Промпт иконки.** `Red fist wrapped in two taut leather bands. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P014 — Инстинкт палача

**Бой.** STR ×(1 + 20 × доля недостающего HP текущей основной цели). При смене цели использовать её здоровье.

**Открытие.** STR 1 000.

**Интеграция.** Существующая зависимость от HP основной цели, проверять её смену.

**Промпт иконки.** `Heavy axe blade biting into a cracked ruby. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P015 — Кошачья грация

**Бой.** AGI ×5 и максимальный урон ×5.

**Открытие.** AGI 10 000; также входит в расширенный стартовый выбор.

**Интеграция.** Существующие два пассива.

**Промпт иконки.** `Leaping ochre cat silhouette. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P016 — Паучий инстинкт

**Бой.** AGI ×3. При попадании независимо по 10% шанса на 1 с уменьшить рейтинг скорости и уклонение цели вдвое.

**Открытие.** AGI 1 000.

**Интеграция.** Существующие независимые временные эффекты на цели.

**Промпт иконки.** `Dark spider hanging from one thick strand of silk. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P017 — Орлиный глаз

**Бой.** Точность ×5. Добавить к минимуму урона 20% итоговой точности.

**Открытие.** Точность 1 000.

**Интеграция.** Существующая конверсия Accuracy → MinDamage; совместный тест с N10.

**Промпт иконки.** `Eagle head in profile with one sharp amber eye. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P018 — Каменная форма

**Бой.** STR ×2, блок ×5, рейтинг скорости ×0,5, уклонение ×0,5, регенерация ×0,25.

**Открытие.** Блок 1 000.

**Интеграция.** Существующие пассивы и штрафы; тест с N01.

**Промпт иконки.** `Squat gray stone torso with broad rock shoulders. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P019 — Шипастая броня

**Бой.** При полученном попадании 50% шанса отразить 50% урона после защиты по правилам P019.

**Открытие.** Блок 10 000.

**Интеграция.** Существующее отражение, разделять исходный и возвращённый урон для N58.

**Промпт иконки.** `Iron breastplate with three stout outward spikes. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P020 — Подавляющее присутствие

**Бой.** Точность ×3, VIT героя ×0,5. Попадание с шансом 50% даёт цели VIT ×0,75. Сравнить 1 с с исходными 3 с и вариантом 3 с при фактической частоте атак героя ×0,7.

**Открытие.** VIT 1 000.

**Интеграция.** Механика изменения VIT есть. Для варианта со штрафом нужен отдельный множитель фактических атак/с и пересчёт оставшегося времени до удара. Проверить восстановление MaxHP цели при окончании эффекта.

**Промпт иконки.** `Green beetle gripping a shrinking purple heart. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P021 — Спокойный страж

**Бой.** VIT ×2. При входящем попадании 50% шанса уменьшить рейтинг скорости атакующего вдвое на 1 с.

**Открытие.** VIT 10 000.

**Интеграция.** Существующее реактивное замедление атакующего.

**Промпт иконки.** `Jade lotus resting on a broad shield. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P022 — Средоточие исцеления

**Бой.** VIT ×5, регенерация ×10, минимальный и максимальный урон ×0,5.

**Открытие.** Регенерация 100 000.

**Интеграция.** Существующие пассивы; повторить контроль N04 после удаления школьных ×10.

**Промпт иконки.** `Emerald heart cradled between two pale leaves. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P023 — Кровопийца

**Бой.** VIT ×5, регенерация ×2. При попадании 25% шанса вылечить героя на 10% нанесённого урона.

**Открытие.** DEX 1 000 000.

**Интеграция.** Существующий вампиризм; для N11 публиковать фактическое лечение и избыток.

**Промпт иконки.** `Ruby heart between two ivory fangs. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P024 — Зеркальная вуаль

**Бой.** Уклонение ×5. Три попадания по герою дают один заряд. Следующую атаку, которая прошла проверку попадания, перенаправить в другого живого врага, а при его отсутствии — в самого атакующего. Промах сохраняет заряд. Заменяет старое случайное перенаправление P024.

**Открытие.** Уклонение 100 000.

**Интеграция.** Добавить счётчик 0–3 и состояние готовности, выбрать валидного адресата в момент перенаправления, запретить повторную маршрутизацию той же атаки. Проверить 1/2/3 врага, save/load заряда и промах.

**Промпт иконки.** `Silver mirror splitting an incoming red arrow toward a second target. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### P025 — Проклятие излучения

**Бой.** Регенерация ×0,2. Отражение 50% при полученном попадании, игнорировать 50% блока при атаке. При смерти удар по основной цели в размере 2 × максимального урона.

**Открытие.** Накопить 10 000 входящего ResolvedDamage.

**Интеграция.** Существующие отражение, пробой и взрыв. Проверить единственный взрыв и настоящий Revive с N61.

**Промпт иконки.** `Cracked violet curse crystal releasing a single dark pulse. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

### Отдельные механики A01–A03

#### A01 — Размах

**Бой.** Каждый третий обычный удар наносит верхнюю границу урона и дольше готовит следующую атаку. STR ×2.

**Открытие.** Один обычный удар должен снять не менее половины полного HP рядового врага.

**Интеграция.** Счётчик обычных атак и модификатор следующей задержки. Третий удар не должен давать второй on-hit. Порядок с P008 и N15 зафиксировать в тесте. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Heavy bronze axe on the widest of three nested swing arcs. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### A02 — Инерция

**Бой.** Последовательные обычные атаки ускоряют следующую до трёх ступеней. Входящее попадание сбивает серию. AGI ×2.

**Открытие.** Нанести 6 обычных атак за встречу до первого попадания по герою.

**Интеграция.** Серия до трёх, сброс на подтверждённом входящем попадании. Пересчитать остаток времени до атаки при смене ступени. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Amber running wheel with three broad forward fins. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### A03 — Пристрелка

**Бой.** Промах по одной цели даёт заряд точности, максимум три. Первое попадание расходует заряды, смена цели обнуляет их. DEX ×2.

**Открытие.** Промахнуться трижды подряд по одной цели и победить её в этой встрече.

**Интеграция.** Заряды хранить вместе с instanceId цели. Бонус действует на следующую проверку попадания, расход после её результата. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Three blunt crosshair jaws closing around a small red dot. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

### Новые и переработанные силы N

#### N01 — Удар щитом

**Бой.** Удар щитом. К максимальному урону прибавляется 1,5 × блок, уклонение падает вдвое. Добавить блок ×1,5 к испытанной версии.

**Открытие.** 2 500 блока. При проверке темпа сравнить с 1 000 и 5 000.

**Интеграция.** Конверсия из Block в MaxDamage и два пассива уже выразимы данными. Проверить граф зависимостей и использование итогового блока P018. Порог стата: расширить существующий Stateless-предикат достижений, проверять на причинной границе действия.

**Промпт иконки.** `Iron shield striking sideways, one thick orange impact wedge. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N02 — Брешь

**Бой.** Брешь: первое попадание по свежей цели снижает её блок на 40% на 4 секунды. Всё это время ослаблением пользуются остальные атаки и эффекты. STR ×2.

**Открытие.** Победить первого босса.

**Интеграция.** Флаг первого попадания по конкретному свежему врагу, таймер блока на нём. Ослабленный блок должен видеть и вторичный урон. Прогресс мира: подписать открытие на уже подтверждённую первую победу.

**Промпт иконки.** `Small bronze wedge prying apart the center of a blue shield. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N03 — Укрытие

**Бой.** Если в начале встречи у героя полное здоровье, первый полученный удар за встречу может снять не более четверти максимального HP. VIT ×2.

**Открытие.** Пережить попадание, потеряв от одного удара хотя бы половину максимального HP

**Интеграция.** Добавить одноразовое ограничение потери HP при первом ударе, запомнить вход в бой с полным здоровьем. Проверить барьер и смертельный урон. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Intact green heart under a squat stone roof. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N04 — Второе дыхание

**Бой.** Второе дыхание. К минимальному урону прибавляется 20 × регенерация в секунду, блок падает вдвое.

**Открытие.** Впервые достичь 500 регенерации HP/с

**Интеграция.** Конверсия RegenPerSecond в MinDamage уже выразима данными. Брать характеристику регенерации даже при полном HP, проверить P022 и N56. Порог стата: расширить существующий Stateless-предикат достижений, проверять на причинной границе действия.

**Промпт иконки.** `A green sprout blowing an orange blade-shaped breath. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N06 — Перекачка (ранее «Аванс кровью»)

**Бой.** Перекачка: раз в секунду герой отдаёт 5% текущего HP и получает барьер в 5% своего максимального HP. Копится до 25% максимума. Барьер пропадает после встречи. Оплата не считается вражеским ударом.

**Открытие.** Победить босса, имея меньше 25% HP в момент победы.

**Интеграция.** Периодический тик оплаты от текущего HP, собственный источник барьера и его потолок. Проверить 1/100 HP, окончание боя и отсутствие зарядов P013 от оплаты. Победа: проверить снимок до очистки целей/HP и расходования награды, выдавать открытие атомарно с победой.

**Промпт иконки.** `Red drop pouring into a crescent-shaped cyan shield. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N07 — Отметина охотника

**Бой.** Каждое четвёртое подряд успешное обычное попадание по одной цели дополнительно снимает 0,05% её максимального HP чистым уроном. Промах снимает один заряд, смена цели сбрасывает серию. Протестировать против полного сброса при промахе. DEX ×2.

**Открытие.** Попасть 12 обычными атаками подряд по одной цели. Промах или смена цели обнуляют серию

**Интеграция.** Заряды на текущей цели, фильтр обычных попаданий, источник чистого урона без пробития защиты повторными триггерами. Проверить промах на трёх зарядах. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Four claw notches converging on a single orange target. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N08 — Перехват

**Бой.** Перехват. Когда герой оглушает врага, часть оставшегося времени до удара этого врага приближает собственную следующую атаку. Раз за оглушение. STR ×1,5.

**Открытие.** Оглушить трёх разных боссов. Повтор одного босса засчитывается один раз

**Интеграция.** При реально применённом оглушении снять остаток вражеского замаха до остановки и один раз приблизить собственную атаку. Исключить отрицательное время. Аккаунт: накапливать подтверждённые факты между забегами, один раз на событие; сохранять промежуточный прогресс.

**Промпт иконки.** `Bronze hook catching a violet pendulum mid-swing. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N09 — Смена стойки

**Бой.** После уклонения блок ×5; после любого входящего попадания, на котором сработал блок, уклонение ×5. Новое состояние заменяет предыдущее.

**Открытие.** Одновременно надеть в разные слоты 4 вещи редкости Legendary или выше. Более высокая Godlike тоже засчитывается

**Интеграция.** Два взаимоисключающих состояния; наблюдать результат уклонения или факт снижения урона блоком. Один удар не включает обе стойки. Экипировка/коллекции: проверять снимок инвентаря или завершённые коллекции после изменения, в том числе при загрузке.

**Промпт иконки.** `Split medallion made from a teal feather and ochre shield. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N10 — Выверенный удар

**Бой.** Выверенный удар. К максимальному урону прибавляется 4 × точность, уклонение падает вдвое.

**Открытие.** Достичь 10 000 точности.

**Интеграция.** Конверсия Accuracy в MaxDamage и штраф Evasion выражаются данными. Тест P009+P017+N10 на порядок и отсутствие повторной конверсии. Порог стата: расширить существующий Stateless-предикат достижений, проверять на причинной границе действия.

**Промпт иконки.** `Blue sight aligned with a long red spear tip. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N11 — Сгусток

**Бой.** Избыточное лечение превращается в барьер, максимум 10% собственного максимального HP. Регенерация ×1,5.

**Открытие.** За один бой получить суммарное избыточное лечение в размере хотя бы собственного максимального HP на старте боя

**Интеграция.** В точке лечения вычислять requested минус фактически восстановленное HP. Зачислять избыток один раз, отдельно от N06, без цикла лечения и барьера. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Small overflowing ruby vial capped by a blue shield bubble. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N12 — Разрыв ритма

**Бой.** Подготовка каждой третьей обычной атаки каждого врага длится вдвое дольше. Атака, завершившаяся промахом, также считается. Уклонение ×1,5.

**Открытие.** Уклониться от трёх обычных атак одного босса подряд

**Интеграция.** Отдельный счётчик на каждого врага. Применять задержку в начале подготовки 3/6/9-го удара, сохранять между кадрами и загрузками. Проверить с замедлением. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Three pendulum bobs, the last caught by a violet clasp. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N13 — Незаживающий шрам

**Бой.** Незаживающий шрам. Когда герой погибает, часть уже нанесённого цели урона задаёт предел, до которого она может вылечиться до конца встречи. Повторная смерть сохраняет самый низкий достигнутый предел. VIT ×2.

**Открытие.** Победить босса в той же встрече после хотя бы одного восстановления героя

**Интеграция.** Запоминать нанесённый урон и потолок лечения для конкретной цели на смерти героя. Ограничивать реген и прямое лечение, не трогать максимальный HP и следующую встречу. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Dark scar stitched across a pale enemy heart. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N15 — Смена оружия

**Бой.** Успешные попадания чередуют лёгкий и тяжёлый удар. Лёгкий быстрее готовится и при попадании ставит метку. Тяжёлый использует верхнюю границу урона, по меченой цели игнорирует половину блока и расходует метку. Промах не ставит метку. AGI ×1,5.

**Открытие.** Победить бронированного босса с двумя разными именованными оружиями в разных забегах.

**Интеграция.** Автомат фаз обычной атаки, метка на экземпляре цели и однократное потребление перед блоком. Развести бросок урона с A01/P008, проверить промах и смену цели. Аккаунт: накапливать подтверждённые факты между забегами, один раз на событие; сохранять промежуточный прогресс.

**Промпт иконки.** `A short cyan dagger crossing a broad amber hammer. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N16 — Перегрузка

**Бой.** При наборе пяти одновременно активных любых боевых баффов снять их и оглушить всех живых врагов на 3 секунды. STR ×2.

**Открытие.** В одном бою одновременно удержать три временных положительных боевых эффекта разных типов

**Интеграция.** При появлении пятого баффа снять активные положительные боевые эффекты и применить общий stun по списку живых целей. Исключить постоянный STR и повторное срабатывание в той же операции. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Five chunky golden motes bursting from a violet gauntlet. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N17 — Линька

**Бой.** Линька. После восстановления герой до конца встречи теряет часть максимального HP и избавляется от одного наложенного врагом длительного ослабления. Максимум два раза. VIT ×2.

**Открытие.** Восстановиться под вражеским ослаблением и выиграть ту же встречу

**Интеграция.** На настоящем Revive удалить один подходящий дебафф, снизить MaxHP до конца встречи, сохранить число линек 0–2. Определить порядок выбора при нескольких дебаффах. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `A small jade serpent slipping out of a cracked gray shell. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N18 — Эстафета

**Бой.** Эстафета. При гибели отмеченного врага его действующие ослабления переходят на следующую цель с оставшейся длительностью. DEX ×1,5.

**Открытие.** Победить двух врагов за одну встречу. У каждого в момент смерти должно быть минимум три дебаффа.

**Интеграция.** На смерти до очистки энкаунтера снять список переносимых ослаблений, владельцев и оставшиеся интервалы. Назначить их следующей живой цели без перезапуска длительности. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `A violet baton passing a small green curse drop between two claws. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N19 — Эхо приёма

**Бой.** Эхо приёма. Первый сработавший активный эффект силы за встречу повторяется через две секунды. Эхо не копирует себя, смерть или выдачу ресурсов. Точность ×1,5.

**Открытие.** Закрыть коллекции трёх именованных предметов. Достаточно выполнения, момент ручного получения награды роли не играет

**Интеграция.** Белый список повторяемых эффектов и отложенное событие на +2 с. Указать происхождение «эхо», отменять при завершении встречи, повтор не порождает эхо. Экипировка/коллекции: проверять снимок инвентаря или завершённые коллекции после изменения, в том числе при загрузке.

**Промпт иконки.** `Two offset violet bells sharing a single clapper silhouette. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N20 — Кровный договор

**Бой.** Кровный договор. Часть входящего урона откладывается и выплачивается тремя равными тиками. Первичный удар и тики вместе активируют реакцию на попадание только один раз. Регенерация ×2.

**Открытие.** За один забег фактически восстановить в боях суммарно 10 собственных полос здоровья. Долю считать по максимальному HP в момент лечения

**Интеграция.** Разделить входящий урон на немедленную часть и три тика долга. Хранить остаток и сроки, обеспечить сохранение суммы и отсутствие повторного on-hit. Забег: накопить условие в пределах текущего забега, сбросить на ресете.

**Промпт иконки.** `Red droplet bound to three iron chain links. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N21 — Обратный отсчёт

**Бой.** Первое падение ниже 20% HP за встречу даёт короткую отсрочку смерти. Убийство врага в это окно лечит героя до полного HP. VIT ×5.

**Открытие.** Победить босса обычной атакой, имея меньше 10% HP

**Интеграция.** Одноразовое окно отсрочки, перехват смерти и лечение до полного HP за убийство. Определить порядок с N39/P025, корректно завершить окно при смене встречи. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Ruby hourglass with a green heart rising from its lower bulb. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N25 — Быстрое очищение

**Бой.** Входящие временные ослабления длятся вдвое меньше. Силу можно дать и отдельным врагам. Постоянные эффекты не затрагивает. VIT ×1,5.

**Открытие.** Выиграть три встречи, в которых на герое истёк вражеский дебафф.

**Интеграция.** Ввести классификацию бафф/дебафф и масштаб длительности при наложении. Одинаковый путь для героя и врага, не сокращать постоянные эффекты и повторно не менять таймер при загрузке. Аккаунт: накапливать подтверждённые факты между забегами, один раз на событие; сохранять промежуточный прогресс.

**Промпт иконки.** `Pale cleansing brush sweeping a purple droplet off a shield. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N28 — Кровавая жатва

**Бой.** Следующий удар после убийства наносит дополнительный урон в размере 5% здоровья предыдущей цели. Для прототипа взять максимальный HP убитого, не расходовать собственный HP. STR ×1,5.

**Открытие.** Добить пятерых врагов в одном забеге, имея меньше половины HP.

**Интеграция.** В квитанции убийства снять HP предыдущей цели до удаления, хранить один оплаченный заряд на следующий удар, в том числе между встречами. Не переносить через ресет. Забег: накопить условие в пределах текущего забега, сбросить на ресете.

**Промпт иконки.** `Crimson sickle carrying a single oversized red drop. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N30 — Сайленс

**Бой.** Первое попадание героя накладывает сайленс на 4 секунды: цель не может накладывать новые дебаффы на героя и новые баффы на себя. Уже наложенные эффекты продолжают действовать. DEX ×2.

**Открытие.** За историю аккаунта победить 10 врагов, которые хотя бы один раз замедлили или ослабили героя. Засчитывать победу один раз за встречу, показывать прогресс 0/10. Сначала проверить доступность таких противников.

**Интеграция.** Проверять запрет публикации нового эффекта по его источнику, получателю и полярности. Не прерывать текущие таймеры. Тест: бафф на враге и дебафф на герое до и после сайленса. Аккаунт: накапливать подтверждённые факты между забегами, один раз на событие; сохранять промежуточный прогресс.

**Промпт иконки.** `Closed violet mouth held shut by a silver clasp. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N31 — Равновесие

**Бой.** Самая низкая из четырёх базовых характеристик получает добавку в размере половины второй снизу. При равенстве работает один фиксированный приоритет. Эффект сам повышает характеристику. Дополнительного множителя нет.

**Открытие.** Купить по 100 улучшений каждой из четырёх характеристик в одном забеге.

**Интеграция.** Снять четыре стата до собственного бонуса, стабильно выбрать два минимальных, затем применить плоскую прибавку. Тест равенства и отсутствия циклической зависимости. Забег: накопить условие в пределах текущего забега, сбросить на ресете.

**Промпт иконки.** `A tiny gold balance scale lifting the smaller of two stones. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N32 — Неподъёмный доспех

**Бой.** На полном HP блок удваивается. Чем меньше осталось здоровья, тем больше этого дополнительного блока заменяется прибавкой к скорости атак. Блок ×1,5 постоянно.

**Открытие.** Одновременно надеть четыре предмета с бонусом к защите или живучести.

**Интеграция.** По доле HP перераспределять бонус между Block и фактической скоростью. Снимать HP до действия, один пересчёт расписания. Проверить максимальное HP при N47. Экипировка/коллекции: проверять снимок инвентаря или завершённые коллекции после изменения, в том числе при загрузке.

**Промпт иконки.** `Overweight breastplate shedding a plate that becomes a wing. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N35 — Клятва оружейника

**Бой.** Каждое убийство усиливает статы надетого оружия на 2%, включая уникальные характеристики оружия. Максимальный урон ×1,5 сразу.

**Открытие.** Победить двух разных боссов, не меняя экземпляр оружия между победами.

**Интеграция.** Счётчик убийств привязать к экземпляру надетого оружия. Модифицировать расчёт обычных и именованных бонусов оружия; исходный предмет сохранять неизменным. Проверить переодевание и N66. Забег: накопить условие в пределах текущего забега, сбросить на ресете.

**Промпт иконки.** `A hammer stamping a bright notch into a well-used sword. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N37 — Резерв дыхания

**Бой.** После выхода из оглушения герой мгновенно выполняет все пропущенные обычные атаки. Один раз за встречу. Регенерация ×2.

**Открытие.** Победить в бою после оглушения героя.

**Интеграция.** Во время стана учитывать пропущенные обычные атаки по боевому времени. Первый выход из стана за бой исполняет все накопленные атаки в детерминированной очереди. Лимит событий кадра переносит остаток, не отбрасывает его. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `A spring-loaded blue blade released from a frozen shackle. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N39 — Откуп

**Бой.** Один раз за встречу смертельный удар расходует часть свободного EXP забега и оставляет героя с четвертью HP. Срабатывает лишь при достаточном кошельке. VIT ×1,5.

**Открытие.** Победить босса, оставив EXP на 100 последовательных покупок самой дешёвой характеристики.

**Интеграция.** Перехват смертельного исхода и атомарное списание EXP до возможного Revive. Цена и доступность через реальный кошелёк. Проверить двойное срабатывание при одновременном уроне. Победа: проверить снимок до очистки целей/HP и расходования награды, выдавать открытие атомарно с победой.

**Промпт иконки.** `Gold coin wedged between a red heart and a black blade. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N40 — Ломаный клинок

**Бой.** Если блок цели поглотил не меньше 95% обычного удара, наложить кровотечение на 3 секунды. За всё время оно наносит 10% исходного урона этого удара, минуя блок. Новое кровотечение только обновляет предыдущее. STR ×1,5.

**Открытие.** За один забег нанести 10 обычных ударов, в каждом из которых блок врага поглотил не меньше 90% урона.

**Интеграция.** Сравнить исходный урон и результат блока до барьера; различить 90% для открытия и 95% для кровотечения. Три секунды DoT с обходом блока без on-hit, обновлять один экземпляр. Забег: накопить условие в пределах текущего забега, сбросить на ресете.

**Промпт иконки.** `Broken steel blade with a ruby bead on its jagged edge. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N42 — Глухая оборона

**Бой.** 10% входящего урона переводить в барьер. Рабочий порядок: преобразовать эту долю, затем зачислить барьер после разрешения текущего удара. Блок ×1,5.

**Открытие.** Получить в бою замедление атаки и победить, пока оно действует.

**Интеграция.** Разделить входящий урон и добавить барьер после расчёта удара; исключить повторное превращение уже поглощённого. Проверить соседство с N06/N11/N20. Победа: проверить снимок до очистки целей/HP и расходования награды, выдавать открытие атомарно с победой.

**Промпт иконки.** `Red incoming wedge split into a smaller cyan shield tile. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N44 — Насквозь

**Бой.** При избытке точности сверх необходимой для максимального шанса попадания обычный удар получает частичный пробой блока. Верхний предел пробоя 60%. Точность ×1,5.

**Открытие.** Достичь максимального шанса попадания против двух разных боссов.

**Интеграция.** Сохранить шанс попадания до ограничения, вычислить избыток и ограничить полученный пробой 60%. Не брать уже округлённые проценты HUD. Тест с P011 и N60. Аккаунт: накапливать подтверждённые факты между забегами, один раз на событие; сохранять промежуточный прогресс.

**Промпт иконки.** `Narrow golden arrow drilling through two stacked blue plates. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N47 — Два сердца

**Бой.** Доля оставшегося HP плавно усиливает STR, доля потерянного — AGI. При полном здоровье весь бонус уходит в STR, при половине каждая характеристика получает половину своего бонуса. VIT ×1,5. Предельные множители STR и AGI по шкале здоровья — ×5.

**Открытие.** Получить в боях суммарно 100 000 фактически потерянных HP за историю аккаунта. Счётчик накапливается между забегами. Специально держать здоровье в узком диапазоне не требуется.

**Интеграция.** Функция от доли собственного HP меняет STR/AGI противоположно. Применять на границе действий и не менять HP задним числом. Проверить половину HP и реальный причинный урон для открытия. Аккаунт: накапливать подтверждённые факты между забегами, один раз на событие; сохранять промежуточный прогресс.

**Промпт иконки.** `One heart split into a red stone half and a winged teal half. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N48 — Болевая волна

**Бой.** Раз в две секунды, пока герой жив, текущая цель получает урон в размере 5% недостающего HP героя. Волна не считается обычным попаданием. Лечение ослабляет следующую волну. VIT ×2, регенерация ×0,75.

**Открытие.** Прожить 12 секунд подряд ниже половины HP и выиграть встречу.

**Интеграция.** Каждые 2 боевые секунды снимать недостающий HP живого героя, направлять вторичный урон в текущую живую цель. Исключить on-hit и тики во время восстановления. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Cracked red heart emitting one broad violet ripple. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N49 — Текучее тело

**Бой.** После вражеского попадания фактическая частота обычных атак героя удваивается на одну секунду. Следующее попадание обновляет время. Уклонение ×2, блок ×1,5.

**Открытие.** После входящего попадания успеть нанести два обычных удара этому врагу до его следующего попадания. Повторить в 20 разных встречах. Прогресс сохраняется после ресета.

**Интеграция.** Продлеваемое окно ×2 к фактическому APS на полученном попадании. Для открытия вести ответные удары по instanceId нападавшего, максимум одна отметка за встречу. Аккаунт: накапливать подтверждённые факты между забегами, один раз на событие; сохранять промежуточный прогресс.

**Промпт иконки.** `A blue water droplet curling into a swift striking fist. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N51 — Слепящая вспышка

**Бой.** Первый удар врага, который действительно ранил героя, ослепляет всех живых врагов на две секунды. Их точность падает до 30%. Один раз за встречу. DEX ×2.

**Открытие.** В одной встрече получить попадания от трёх разных врагов и выжить.

**Интеграция.** Триггер первого фактического снятия HP со встречным массовым модификатором Accuracy ×0,3 на 2 с. Полное поглощение барьером оставляет заряд. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Ivory flash covering a closed amber eye. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N52 — Кинетический удар

**Бой.** AGI ×2. Первая обычная атака или контратака, включая промах, даёт +8% к минимальному урону на 2 с. Каждая следующая атака в этом окне добавляет 8 процентных пунктов, максимум +120%. Таймер общий и не продлевается. После истечения следующая атака запускает новое окно с +8%.

**Открытие.** Впервые достигнуть восьми фактических обычных атак в секунду.

**Интеграция.** Начислять заряд после попытки атаки. Активные заряды дают один множитель минимального урона и сохраняются с общим сроком истечения. N54 увеличивает базовую длительность до 3 с. Ускорение N63 учитывается в статах перед первым ударом любого владельца силы. Порог стата: расширить существующий Stateless-предикат достижений, проверять на причинной границе действия.

**Промпт иконки.** `A copper piston driving a fast blue spearhead. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N53 — Нерастраченный опыт

**Бой.** К каждому базовому стату прибавить min(2 × свободный EXP⁰·², 25% базы и покупок этого стата до временных эффектов). Пересчитывать при изменении кошелька. Доход EXP не меняется.

**Открытие.** Убить босса с запасом EXP, на который в момент победы можно купить 20 уровней самой дешёвой характеристики.

**Интеграция.** В резолвер первичных статов включить кошелёк забега до временных баффов, безопасное вычисление пятого корня GameNumber и отдельный cap каждого стата. Инвалидировать после покупок и получения EXP, сверить бой/офлайн/UI. Ручная продажа предмета и отладочное начисление EXP пересчитывают боевые характеристики и таймеры в той же транзакции, сохраняя долю оставшегося HP. Победа: проверить снимок до очистки целей/HP и расходования награды, выдавать открытие атомарно с победой.

**Промпт иконки.** `Sealed indigo book storing one bright gold experience shard. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N54 — Долгое послевкусие

**Бой.** Новые положительные боевые эффекты героя с таймером длятся в полтора раза дольше. Уже активные таймеры не обновляются при получении карты, постоянные эффекты не затрагиваются. DEX ×1,5. Время собственных временных баффов ×1,5.

**Открытие.** Иметь три разных положительных эффекта с таймером одновременно в бою с боссом.

**Интеграция.** Множитель длительности при создании положительного эффекта; классифицировать по получателю и знаку, не удлинять существующие эффекты при взятии, загрузке или повторной отрисовке. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `A green hourglass cradling a slowly fading golden flame. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N55 — Рассечение чар

**Бой.** Каждое третье обычное попадание вычитает две секунды из оставшегося времени самого долгого положительного эффекта цели. Истёкший эффект снимается сразу. Точность ×3.

**Открытие.** Прервать оглушением атаку двух разных врагов, пока у них действует временный бафф.

**Интеграция.** Каждое третье обычное попадание выбрать самый долгий действующий бафф цели, изменить срок и отменить старое событие истечения. При равенстве нужен стабильный порядок. Аккаунт: накапливать подтверждённые факты между забегами, один раз на событие; сохранять промежуточный прогресс.

**Промпт иконки.** `A short silver blade cutting the wick of a violet buff candle. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N56 — Смерч

**Бой.** После успешного уклонения нанести атакующему отдельный удар величиной 150% минимального урона. Не чаще раза в секунду. Он не запускает эффекты попадания. Контратака P006, наоборот, требует получить удар. Уклонение ×2.

**Открытие.** Уклониться по одному разу от каждого из трёх врагов за одну встречу.

**Интеграция.** Реакция на успешное уклонение, адресат — атакующий. Брать MinDamage и применять секундный кулдаун. Запретить on-hit по результату вторичного урона. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `A turquoise spiral wrapping a single crescent blade. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N57 — Кислотный панцирь

**Бой.** После трёх попаданий одного врага по герою блок этого врага падает до 20% на две секунды. Новое накопление начинается после окончания эффекта. Блок ×2.

**Открытие.** Победить босса, пережив три последовательных входящих попадания без уклонения.

**Интеграция.** Счётчик на каждого атакующего. При третьем попадании отдельный дебафф блока ×0,2 на 2 с, повторное накопление только после истечения. Тест двух врагов. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `A green acid drop eating a crescent hole in iron armor. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N58 — Ясный разум

**Бой.** Обычные атаки героя защищены от вражеского перенаправления на себя. Возвращённый шипами урон снижен на 75%. Защита действует только на удары самого героя. Точность ×2.

**Открытие.** Пережить отражение собственного обычного удара и победить в этой встрече.

**Интеграция.** Учитывать происхождение redirect/reflect. Собственный обычный удар не перенаправляется на героя, к отражённому урону от него применить ×0,25. Обеспечить настоящий вражеский reflect для открытия. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `A clear blue crystal eye reflecting a bent arrow outward. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N59 — Печать забвения

**Бой.** После пятого попадания по одной цели подавить одну её пассивную силу до конца встречи. Выбор воспроизводим, одна печать на цель, последняя сила защищена. Если у врага одна сила, карта даёт только стат. DEX ×2.

**Открытие.** За один забег победить двух разных врагов, у которых хотя бы две силы. Сначала проверить достижимость.

**Интеграция.** Нужны силы врага как данные: список доступных пассивов, выдача реальным противникам, исключение одной способности из расчёта до конца встречи. Испытать 0/1/2 силы и воспроизводимый выбор; без такой выдачи открытие недостижимо. Забег: накопить условие в пределах текущего забега, сбросить на ресете.

**Промпт иконки.** `A violet wax seal stamped over one pale rune-shaped gem, no lettering. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N60 — Безошибочный выстрел

**Бой.** Если без ограничения расчётный шанс попадания выше обычного максимума, для каждой четвёртой обычной атаки разрешить шанс до 100%. Остальные три используют обычный предел. Точность ×3.

**Открытие.** Достичь обычного предела шанса попадания против трёх разных боссов.

**Интеграция.** Счётчик попыток обычной атаки и доступ к шансу до cap. На каждой четвёртой попытке повысить потолок до 100% только при избытке точности. Промах остаётся попыткой. Аккаунт: накапливать подтверждённые факты между забегами, один раз на событие; сохранять промежуточный прогресс.

**Промпт иконки.** `A single golden sight perfectly concentric with a silver arrow tip. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N61 — Ярость возвращения

**Бой.** После настоящего восстановления герой на четыре секунды получает ×2 к фактической частоте обычных атак. Новое срабатывание обновляет окно. Спасение от смертельного удара не является восстановлением. AGI ×2 постоянно.

**Открытие.** После восстановления победить босса в той же встрече в течение десяти секунд.

**Интеграция.** При настоящем Revive открыть окно фактического APS ×2 на 4 с. Спасение N21/N39 не даёт окно. Корректировать уже назначенный следующий удар. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `A red phoenix wing bursting from a cracked gray helmet. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N62 — Отравленное исцеление

**Бой.** Каждое пятое попадание заражает цель на 1 секунду. Естественная регенерация в это время наносит урон вместо лечения, без отдельного потолка по HP. Прямое лечение не инвертировать. DEX ×2.

**Открытие.** В одном бою победить врага, который успел восстановить естественной регенерацией хотя бы 10% своего максимального HP.

**Интеграция.** На пятое попадание инвертировать только поток естественной регенерации цели на 1 с. Урон считается от HP-якоря до истечения яда или гибели цели, независимо от длины шага и сохранения посередине. При падении героя отсчёт воскрешения и восстановление HP начинаются в один момент. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `A green healing leaf dripping violet poison into a heart. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N63 — Ускоренная дуэль

**Бой.** Первая атака героя по любому врагу за встречу открывает дуэль с ним на 4 секунды. Оба атакуют вдвое чаще, остальные враги сохраняют темп. VIT ×2.

**Открытие.** Получить десять обычных попаданий одного босса и победить его в этой встрече.

**Интеграция.** При первой атаке героя сохранить instanceId партнёра дуэли, 4 с применить APS ×2 только этой паре. Третий участник не ускоряется; смерть дуэлянта не переносит бонус на нового врага. Встреча: новый составной предикат. Сохранять счётчик/флаги в активном бою, очищать на новую встречу.

**Промпт иконки.** `Two opposing short swords joined by a single lightning bridge. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N64 — Пир победителя

**Бой.** За убийство врага получить на 30 секунд заряд VIT (+15% от базы, до пяти). Заряды переносятся между встречами забега и истекают по одному. При ресете сбрасываются. VIT ×1,5 постоянно.

**Открытие.** Победить десять врагов подряд за 30 активных секунд.

**Интеграция.** Пять независимых зарядов с остатками 30 с. Хранить между встречами на уровне забега, сбрасывать при ресете. Брать VIT до собственных зарядов, не перемножать их. Забег: накопить условие в пределах текущего забега, сбросить на ресете.

**Промпт иконки.** `A crimson fang holding a small green vitality berry. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

#### N66 — Усиление реликвий

**Бой.** Однократно удвоить числовую прибавку уникального эффекта каждого надетого именованного предмета. ×1,5 → ×2, ×2 → ×3. Не изменять аффиксы, вероятность и таймеры. STR, VIT, AGI, DEX ×1,5 и без надетых уников.

**Открытие.** Закрыть коллекции восьми именованных предметов.

**Интеграция.** На чтении именованных эффектов экипированных предметов удвоить только числовую прибавку. Для множителя m вернуть 1+2(m−1). Снять собственный вклад один раз при замене предмета. Проверить N35 и четыре разных стата. Экипировка/коллекции: проверять снимок инвентаря или завершённые коллекции после изменения, в том числе при загрузке.

**Промпт иконки.** `Two amber relic facets mirrored inside a silver amulet. Single centered mobile fantasy skill icon, match the approved Idle Build Master chibi icons. Chunky silhouette, dark brown outline, flat cel shading, 2–3 broad tones. Square 512×512 RGBA, transparent outer margin at least 64 px, opaque interior, legible at 64 px. No text, border, background, particles or cast shadow.`

## Порядок поставки и приёмка

1. Зафиксировать baseline из текущего рабочего дерева и копий изолированных профилей. Подготовить проверяемый реестр 76 записей, связь с четырьмя раундами и таблицу runtime ID. Проверить уникальность ID, ссылки на эффекты, переводы, спрайты, таблицы весов и реально достижимые источники открытий. Первая поставка — каталог, совместимость и сохранённые базовые силы.
2. Интегрировать слоями. Сначала простые пассивы и конверсии N01/N04/N10; затем наблюдение условий открытия, счётчики и адресация ударов; затем барьеры, лечение, смерть, контроль и вражеские способности. Для каждого слоя доводить механику до UI, нового профиля, сохранения и обычной выдачи. Сохранять результаты и незавершённые зависимости в одном handoff.
3. На каждую новую механику подобрать один содержательный граничный сценарий. Примеры: N07 промах на трёх зарядах; N18 две смерти в одной последовательности; N39 хватает EXP ровно на платёж или не хватает одной единицы; N40 ниже порога, ровно 90% для открытия, ровно 95% для эффекта; N53 трата/получение EXP и лимит по каждому стату; N66 надевание/снятие одного уника на другом фоне экипировки; P024/N58/N59 при 1, 2 и 3 врагах. При save/load того же состояния результаты и RNG должны совпадать.
4. Баланс — два разных измерения. Для изолированных стен использовать контроль, одиночные карты и пару при одних входных данных. Для обычной кампании бот выбирает только среди выпавших, допускает досрочный ресет после 180 активных секунд без продвижения. Сравнить те же seed и расписание 3×20 минут в сутки, без покупок, полная неделя. Начать с дешёвого пилота, затем расширять только там, где вывод зависит от случайности. Отдельно проверить быстрое восстановление после ресета и доход EXP с P009/P012/N53. Цель — обычный игрок встречает финального босса примерно на седьмой день; это критерий плейтеста, а не гарантия, следующая из теста кода.
5. Обязательные контрольные пары: P004+N01, P004/P022+N04, P009+N10, P017+N56, P025+N61. Для рисков — N35+N66, N06+N11+N42, P013+N54+N63 и отражение против иммунитета. Показывать долю побед, время до убийства, время до ресета, полученные/выбранные предложения, время до первого обгона прежней глубины. Завершать наблюдение явно; не записывать пропущенную победу как нулевое время. Старые контрольные результаты [по четырём прототипам](SchoolPowerPilot.md) и [по N53](N53ReserveTests.csv) использовать для объяснения различий, а не как норматив всех новых сил.
6. Для реальных тестеров привязать к [карте аналитики](Analytics.md) версии каталога/баланса, run ID, глубину и активное время, прогресс открытия, первое выполнение условия, факт предложения и выбор либо отказ, состав сил у стены, досрочный ресет и достижение прежнего рекорда. Боевые величины собирать агрегированно по встрече: обычный/вторичный урон, срез MaxHP, поглощение блоком/барьером, отложенный урон, предотвращённая смерть, фактическая частота атак. Нужна возможность отличить слабую карту от сильной, которую игрок ни разу не увидел.
7. Готовность фиксировать по ID: боевой эффект, открытие из нормальной игры, сохранение, локализация, изображение, фактическая привязка к UI и релевантное подтверждение. Отдельно отмечать проверенные ботами, видимые в Editor, Android-проверку и оставшиеся ограничения. Само наличие строки в каталоге, макета или тестового принудительного grant не закрывает ID.

## Промпт для нового чата

```text
Ты отвечаешь за интеграцию согласованного набора сил в Idle Build Master. Начни с AGENTS.md рабочей папки и Idle-Build-Master/AGENTS.md, затем открой Idle-Build-Master/Docs/BalanceWeek/PowerIntegrationHandoff.md. Это твой рабочий контракт. По нему доведи 76 карточек до работающей игры, сохранив решения владельца из четырёх раундов. В число 76 входят три переработки N28/N30/N42. Откровенно отмечай, что проверено и что осталось.

Сначала проверь текущее дерево, реальные ID, механические хеши, готовые изображения и кандидатов в предыдущих документах. Не затирай незакоммиченные результаты исследования. Предъяви короткий порядок реализации и сразу выполни первый проверяемый этап. Существующие P001–P025 сохраняют идентичность. Исключи старые школьные P026–P100 из новых выдач, не подменяй сохранённые силы другими по тому же ID. Сделай явный переход состояния, зафиксируй судьбу старых предложений/переноса и протестируй на изолированной копии. Проверь коллекции и цели PowerDex после изменения численности.

Для каждой карточки реализуй боевое поведение, модификаторы, открытие и прогресс условия, обычные случайные предложения, RU/EN и подключение иконки во всех экранах. Для существующих иконок сохрани принятый арт. Новые генерируй по полному промпту под соответствующим ID, проверь на 64 px и подключи спрайт с устойчивой .meta. Не выдавай иконку по умолчанию за законченную. Для N59 и остальных сил с требованиями к врагам обеспечь достижимый обычный контент и понятное игроку отображение. Переносить регрессии или выдумывать подтверждение устройства нельзя.

Работай экономно: повторяемые проверки и генерацию таблиц делай скриптами, симуляции — существующими Tools/Bots. Новые силы проверяй поодиночке и в комбинации, затем проведи парные кампании с обычными случайными предложениями и добровольным досрочным ресетом. Если важное правило не утверждено, отдели технический вариант от решения владельца, проверь доступные варианты и вынеси только существенную развилку. Рутинные обратимые шаги выполняй сам. Не добавляй EXP и базовую силу всему аккаунту, чтобы спасти отдельный неудачный билд.

В финале отдай фактический реестр статусов всех 76, таблицу ID, доказательства загрузки/переноса и открытий, контактный лист иконок, результаты профильных EditMode-проверок и ботов, известные ограничения и ссылки на изменённые файлы. Отдельно скажи, выполнена ли проверка на Android. Публикация в стор в эту задачу не входит.
```
