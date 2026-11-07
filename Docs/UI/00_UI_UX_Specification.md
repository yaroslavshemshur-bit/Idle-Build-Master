# 00 — UI / UX Specification

## R17 — единая плашка и награды (2026-11-01)

Принят вариант 1 бежевого оформления и пакет `R17_ProductionPack_v2`. Он заменяет прежние верхние кнопки/Auto из 04_Auto_On. Геометрия участников и компактный HUD остаются R15, фон — Revision04 R16. Все тексты, точки и таймер рисуются UI отдельно от PNG.

Общая деревянная плашка: название локации, «Этап 3-2» (локация 3 / этап 2), точки прогресса. Она открывает Мир; отдельной кнопки карты нет. Один кружок — полностью побеждённая группа. Число кружков = действующий StageTraversal.Required с учётом апгрейдов, заполнение = Clears. У босса одна точка; фаза/Fortify отдельно. Механика прохождения не меняется.

Справа сверху: квадратные бежевые Настройки, Коллекции с карточками/badge, Награда. По уточнению владельца стороны этих кнопок уменьшены на 20%; отдельный старый дубль Коллекций над Auto скрыт, обработчик использует только верхнюю кнопку с карточками. Плашка и первая кнопка имеют одинаковый верхний отступ. Auto — широкая низкая вкладка у правого верхнего края нижнего окна: AUTO и зелёное ON / красное OFF. Старые стрелки/красный квадрат отменены. Верхний блок EXP убран; иконка EXP и множитель находятся слева от 1/10/Макс в Герое. Нажатие показывает существующую справку EXP. Кошельки сохраняются.

Награда использует существующие права R12 и подтверждённые сохранения:
1. Доступна ежедневная награда — кристалл; нажатие собирает её.
2. После её сбора — оставшееся время до 15 минут активности за текущий игровой день; накопленное время не сбрасывается. Нажатие таймера открывает существующий InformationPopup с понятным игроку описанием и обновляемым временем.
3. Подтверждена награда за активность — кристалл для её сбора. Само отображение 00:00 не даёт права начисления.
4. После обеих наград — галочка до следующего дня; по нажатию «Награды на сегодня получены». Бесконечных повторных циклов нет. Следующий день определяется существующими правилами R12/HTTPS, не часами устройства.

Новый попап не создаётся. При ошибке сети/сохранения права не выдаются UI, повторная проверка использует существующий сервис. Прежняя отдельная кнопка Наград скрыта. **Доступ к оставшимся Наградам и дальнейшее размещение Коллекций требуют отдельной задачи**; права не удаляются, верхние карточки остаются. Магазин и его кошелёк сохранены.

Геометрия в SafeArea W×H, S=W/1206: плашка x=.20W, y=18S, ширина .60W, отношение 1536:435 без деформации; правый край квадратных кнопок .98W, сторона .8×min(.155W, (.218H−42S)/3), промежуток 12S. Нижние окна сохраняют anchors R01, верхний offset = 0 по последнему решению владельца; native layout и scroll пересчитываются. Панель поднята на 140S до уровня второго скриншота владельца. После просмотра владелец уточнил позиции: ноги нижнего ряда на 12S выше выступа Auto, верхнего — на 12S выше HUD нижнего ряда. Размеры тел сохранены, герой между рядами; точные координаты в R15. Auto: x=.72W, ширина .28W, высота 94S, выступ 92S, перекрытие окна 2S. Тела и точки опоры R15 не смещаются. Короткие профили и размер областей нажатия требуют визуальной приёмки владельца.

Параметры PNG, границы nine-slice, источники и промпты расширения: `MAterials/UI Screens/Combat/R16/R17_ProductionPack_v2/README.txt`, `Manifest.json`, `Future_Location_Prompt.txt`. Коррекция после скриншота владельца: название до 64 reference units, этап 44, точки до 44 с ограничением высотой строки; EXP 40–48. Auto и нижняя подложка объединены в отдельный PNG `Bottom_Back_Auto_Joined.png`, собранный из существующих спрайтов без генерации. Исходный `Bottom_Back_Simple.png` сохранён. Отдельный фон Auto и маскирующая полоса отключены; остаются надписи и прозрачная область нажатия. Верхние иконки дополнительно уменьшены на 20%, включая часы/кристалл/галочку; размеры кнопок сохраняются. Числа лечения группируются в окне настроек numberWindow, одновременно видны максимум три разнесённых числа на участника; начисления не меняются. Бумажные макеты не подтверждают Unity-приёмку; неравномерное растяжение нижнего окна из бумажной композиции не является требованием к реализации.

## R13 — магазин и офлайн-награда (2026-10-31)

Нижняя кнопка «Магазин» заменяет «Коллекции»; кристаллы Героя открывают тот же магазин. Коллекции доступны компактной верхней кнопкой с индикацией доступных наград. Доступ к «Наградам» R12 уточнён разделом R17 выше. Покупки подтверждаются без паузы боя: эффект до/после, точная цена и остаток. При нехватке доступен отдельный переход к пока недоступным денежным пакетам. Офлайн-предложение можно снова открыть из магазина; закрытие окна его не отменяет. RU/EN обновляются в открытых окнах. Финальная композиция HUD — R17.

Контракт: [R11 §4–6/9](../GameDesign/R11_Crystals_And_Shop_Contract.md); реализация и проверки: [R13](../Technical/R13_Implementation_Baseline.md).

## R01 — единые нижние окна и шапки (согласовано владельцем 2026-10-30)

Этот раздел — авторитетный геометрический контракт R01; он заменяет прежние размеры
согласованных окон. Визуальный эталон — **текущий Герой**, а не новый дизайн.

- Окно занимает всю ширину Safe Area оболочки: anchors `(0, .097)`–`(1, .525)`,
  нулевые offsets, высота 42,8% доступной высоты. Масштабирование Canvas сохраняется:
  referenceResolution 1206×2622, ScaleWithScreenSize, matchWidthOrHeight=0.
- Синяя плашка: `owner.header` Героя, sliced, pixelsPerUnitMultiplier=.72.
  Единственный источник оформления — Image `HeroHeader` текущего Героя: остальные
  шапки берут оттуда эффективный спрайт, материал, цвет и параметры 9-slice,
  включая масштаб границ; отдельные настройки каталогов не переопределяют эталон.
  Верх совпадает с верхом окна; высота — 12,5% окна. Базовые горизонтальные
  границы — 3–52% ширины. Иконка и текст начинаются на тех же координатах, что
  у Героя; их левая граница не меняется при расширении плашки.
- Заголовок: белый, шрифт, материал, начертание и диапазон автоподбора размера
  из HeroHeader/HeroLabel (сейчас NunitoSans-800, 42.504–60.72), MidlineLeft.
  Одна строка; длинная подпись сначала расширяет плашку вправо до служебной зоны,
  затем уменьшается в этом диапазоне. Ellipsis — только защита от непредусмотренно
  длинных будущих строк; текущие RU/EN подписи должны помещаться при приемке.
- Специфичные кнопки, кошельки, счетчики, подзаголовки и действия сохраняются.
  Их зоны ограничивают расширение; нижняя граница шапки едина. Контент и скролл
  начинаются ниже нее; увеличение текста/списков обслуживается существующей прокруткой.
- Базовая подложка всех согласованных окон берется из Image `StatsPanel` Героя
  (`Bottom_Back_Simple`, сейчас sliced/.72): общий спрайт, материал, цвет, масштаб
  9-slice и параметры заполнения. Отдельная `panel_cream` Мира и локальные масштабы
  экранов не используются для внешней подложки. Внутренние карточки не меняются.
- Охват: Герой; шесть слотов Экипировки и сравнение кандидата; Силы (текущий
  забег/библиотека); улучшения Ресета, подготовка и результат; Коллекции
  (список, детали коллекции, все бонусы); Мир (локации/этапы).
- Вне R01: Настройки, обязательный выбор Силы, информационные/прочие попапы,
  **финальное модальное подтверждение ресета**, магазин, боевой HUD, R02–R18.
  Общая карточка подготовки/результата временно возвращает прежнюю верстку
  при переходе в модальное подтверждение; правила паузы и подтверждения не меняются.
- Приемка владельцем: 1206×2622 и 1080×1920, RU/EN, также Safe Area с отступами.
  Без отступов высота нижнего окна ≈1122.216/821.76 px, шапки ≈140.277/102.72 px.
  При переключении совпадают границы окон, верх/низ плашки, начало и центр строки
  заголовка; допустимы разные правые границы плашек из-за длины текста/кнопок.

Реализация: `LowerWindowLayout`, вызов из `HeroScreenView` до LateUpdate экранов,
единая высота в расчетах содержимого. Сохраненные prefab и сборщики остаются
источником содержимого/связей; геометрия R01 применяется общим runtime-слоем,
включая повторно собранные окна. Это не требует пересборки чужого арта или каталогов.
Автоматические геометрические/EditMode проверки не заменяют визуальную приемку.

## R03 — приобретенные и текущие характеристики Героя (согласовано 2026-10-30)

- Рядом с покупкой STR/VIT/AGI/DEX — только число единиц, приобретенных за EXP
  в текущем забеге (`Run.PurchasedStats`); без вложений **0**, стартовые значения исключены.
  Прирост покупки — чистое число приобретаемых единиц для режима 1/10/Max.
  Постоянные/временные бонусы, множители и усилители ресета не меняют эти два числа.
  Цена, фактический игровой прирост, правила покупки и сохранения остаются прежними.
- В начале «Параметров» две строки: **STR | VIT**, затем **AGI | DEX**.
  Это текущие итоговые поля общего `CatalogHeroStatSnapshotProvider`, включая старт,
  рост от EXP с улучшениями ресета, коллекции, силы, экипировку и временные боевые
  модификаторы. Набор модификаторов совпадает с первичными характеристиками R20.
  Прежние производные параметры следуют ниже в прежних колонках; содержимое прокручивается.
  Геометрия шапки/внешнего окна и Safe Area R01 сохраняются.
- Иконки — существующие `Art/UI/HeroScreen/PrimaryIcons/{str,vit,agi,dex}.png`,
  обычный Image, preserveAspect, черный tint; новые растровые копии не создаются.
- Справка покупки R02 поясняет чистое приобретение без стартовых значений и бонусов.
  Нажатие итогового параметра открывает R02: текущее значение, приобретено за EXP,
  база со стартом и ростом после улучшений ресета, примененные прямые источники
  модификаторов (коллекции, силы, предметы/аффиксы, каждый стек временного эффекта).
  У каждого источника показаны тип и величина; улучшения роста ресета перечислены
  по имени/уровню отдельно, поскольку действуют на рост от EXP, а не на всю базу.
  Конверсии подписаны исходным полем; нейтральные ×1 скрыты. Неизвестный источник
  применения эффекта не выдумывается: показывается известное имя эффекта.
- Тексты справок предназначены игроку: коротко объясняют пользу характеристики и
  смысл числа. Не перечисляют внутренние поля, устройство расчета, названия других
  попапов для сравнения или правила построения строк. Источники бонусов — в параметрах.
- Проекции read-only; UI не дублирует игровые формулы. Покупка обновляет сразу,
  модификаторы и открытая справка обновляются существующим циклом refresh (0,1 с).
  RU/EN и UiNumber сохраняются; новый диапазон больших чисел относится к R09–R10.
  Приемка: 1206×2622 / 1080×1920, RU/EN, Safe Area, длинные числа и прокрутка.
  Компиляция/EditMode — агент, Play Mode и визуальная/игровая приемка — владелец.

## R04 — счетчик и уведомление Сил (согласовано 2026-10-30)

- Синяя шапка просмотра: «Силы · N» / «Powers · N», включая N=0.
  N — число уникальных текущих сил из `Run.OwnedPowers` / `ReadPowersBrowser.Current`;
  это не сумма уровней оформления и не количество открытых записей Библиотеки.
  При просмотре Библиотеки шапка по-прежнему показывает текущий забег.
- Красная точка нижней навигационной кнопки «Силы» видна только при существующем
  доступном незавершенном предложении (`ReadHeroScreen.PowerOffer.Count > 0`),
  по тому же условию, что используется существующим обязательным выбором.
  Пустой отложенный кредит выбора, непросмотренные открытия и число сил точку не включают.
  После выбора точка отражает оставшееся актуальное предложение; после ресета — новый забег.
- Старые плашка NEW и счетчик владения на нижней кнопке Сил скрыты; используется
  уже существующая красная точка навигации. Уведомления других объектов не изменяются.
- Обновление идет существующим refresh после команды и в текущем цикле чтения данных;
  переоткрывать просмотр не требуется. Сохраняются переключение/память прокрутки,
  R02, приоритет выбора силы и геометрия R01, RU/EN, Safe Area и оба целевых разрешения.
- Верхние кнопки используют спрайты Настроек из `Art/UI/Settings/Owner/`:
  `settings_segment_selected.png` — активная синяя с белым текстом,
  `settings_segment_unselected.png` — неактивная бежевая с темным текстом.
  Прямые ссылки без копий; Image Sliced, pixelsPerUnitMultiplier 1/2 как в Настройках.
  Две равные кнопки высотой 96 UI-единиц, промежуток 18, подписи в одну строку,
  авторазмер 22–34, горизонтальные anchors .04–.96 и дополнительные отступы по 10.
  Подписи только «Текущий забег» / «Библиотека» (Current Run / PowerDex), без счетчиков;
  число текущих сил остается в шапке. Общая геометрия окна R01 сохраняется,
  увеличение высоты кнопок обслуживается существующей прокруткой списка.
  Экран выбора и R19 в объем задачи не входят.

## R19 — выбор силы (согласовано 2026-10-30)

- Сохраняются текущие карточки, иконки, их оформление и выделение выбранной силы.
  По уточнению владельца обводка выбора — мягкий зеленый `#5C9E65`, непрозрачный,
  без свечения; толщина существующего Outline `(3, -3)` сохраняется.
  Строка про веху/продолжающийся бой и текстовый «Текущий билд» не показываются.
- Внизу вне прокрутки две равные желтые кнопки с существующим 9-slice `owner.gold`:
  слева «Мои силы» / «My Powers», справа «Подтвердить выбор» / «Confirm choice».
  Правая кнопка недоступна до выбора и во время отправки; цвет приглушается, подложка
  остается желтой. Название кандидата в кнопку не вставляется. Правила команды не меняются.
- «Мои силы» открывает обычный просмотр на вкладке текущего забега, включая доступ
  к Библиотеке. При ожидающем выборе это явное исключение из блокировки навигации:
  сам выбор не отменяется, прочие экраны/покупки остаются заблокированы, бой продолжается.
  Крестик просмотра и нижняя кнопка «Силы» возвращают к предложению с прежним выбранным
  кандидатом и прокруткой. Новый контекст предложения/забег снимает этот временный просмотр.
  Без предложения нижняя кнопка Сил открывает обычный просмотр как в R04.
- Название — строго одна строка. Плашка расширяется по тексту до доступной границы
  с отступом `cardGap` от плашки уровня; ее прямоугольник никогда не заходит на уровень.
  Затем авторазмер от текущего максимума (42, в компактной карточке ≈36) до 36.
  Если этого недостаточно, по явному решению владельца **текст выходит вправо за плашку**:
  без второй строки, увеличения ее высоты, многоточия и внутреннего обрезания названия.
  Это разрешенное исключение для чрезмерного текста; реальные P001–P010 проверяются в RU/EN.
- Общая геометрия модального выбора сохраняется; стандарт размеров нижних окон R01
  не распространяется на него. Сохраняются Safe Area, прокрутка карточек, R02 с возвратом
  без потери кандидата, приоритет обязательного выбора и уведомление R04 после команды.
  RU/EN, 1206×2622 и 1080×1920; агент — компиляция/EditMode, владелец — визуальная приемка.

## R14 — гарантии экипировки (2026-10-31)

В подготовке ресета отмечаются надетые экземпляры: выбранные показывают галочку и 100%, остальные — обычный шанс (0…80%). Счетчик — использовано/доступно; переполнение отклоняется без вытеснения выбора. Замена вещи снимает ее отметку. Выход и reload сохраняют выбор.

Покупка постоянного места открывает существующее подтверждение R13 поверх подготовки. Реклама предлагает +1 временное место без C002/3; пока провайдер не подключен, показ недоступен. Pending блокирует только запуск ресета; повтор проверки и явный отказ используют общие состояния R13. Прямой фиолетовый ресет R06 сохраняется. Редактируемые элементы находятся в UiRoot; новый дизайн магазина и HUD сюда не входят.

[Контракт](../GameDesign/R11_Crystals_And_Shop_Contract.md), [handoff](../Technical/R14_Implementation_Baseline.md).

## R06 — подготовка ресета (согласовано 2026-10-30)

- Владелец утвердил прямое действие: фиолетовая кнопка «Ресет · +N» с иконкой очков
  сразу выполняет защищённый ресет и открывает его результат. Финальный modal удалён;
  ни подготовка, ни справка, ни ресет не вводят отдельной UI-паузы. Это заменяет прежнее
  исключение пункта 7 о паузе финального подтверждения. Time.timeScale не используется.
- Закреплённая шапка R01 «Подготовка ресета» и отдельная кнопка «i»; подробности в R02.
  Прокручиваемые блоки: гарантированная награда с иконкой очков и актуальным количеством;
  «Перенос N/M» (выбрано/купленная вместимость) и силы с галочками;
  шесть строк экипировки в стиле строк сил: иконка слева, слот/название/уровень
  в середине, шанс сохранения справа. Пустые слоты также остаются строками.
  Пустой слот не обещает награду/перенос. Шанс не выдаётся за гарантированный результат.
- Внизу вне прокрутки — короткое предупреждение о сбросе прогресса и потере неперенесённого,
  «Назад» и фиолетовая кнопка с актуальной наградой. При нуле очков показан явный ноль;
  существующая доступность повторного ресета без награды сохраняется.
- Владелец утвердил существующую нейтральную RoundedButton.png с фиолетовым оттенком,
  сохранённым рельефом, белым текстом и текущей иконкой очков. Новые растровые ассеты не нужны.
  Остальные фоны/иконки — интегрированные игровые материалы. R14 и переделка R05 исключены.
- Отдельной кнопки изменения экипировки нет. Нижняя вкладка Экипировки использует обычную
  очередь кандидатов/шесть слотов; нижний Ресет возвращает в подготовку, сохраняя допустимый
  выбор и перечитывая предметы, награду, ограничения и шансы. Старые правила отбора сохраняются:
  потерянные силы снимаются, при превышении уменьшенной вместимости выбор очищается с сообщением;
  автоматической замены сил нет. Свободные места допустимы, при нулевой вместимости выбор закрыт.
- Защита: отдельная кнопка вне прокрутки, pointer-down/context guard, повторное чтение значимых
  условий перед выполнением, проверка run/context/выбора в существующей атомарной команде.
  Изменение значимых данных между нажатием и отпусканием отклоняет старое нажатие;
  подготовка обновляется без ресета. Время/HP и обычные тики боя не делают сводку устаревшей.
  На время синхронного выполнения повторный ввод закрыт. После успеха показан результат;
  повторное нажатие не выдаёт награду/броски снова. Ошибка сохранения оставляет старый забег,
  показывает понятное сообщение и позволяет повторить действие или выйти.
- «Назад»/Escape отменяют подготовку без изменения прогресса. Старый сохранённый view финального
  подтверждения восстанавливается как свежая подготовка без паузы. При обязательном выборе силы
  действует прежний приоритет: подготовка скрыта, после выбора возвращается с допустимым выбором.
- R02: объяснение нового забега, гарантированной выплаты и выбранных сил, независимых шансов
  шести вещей, потери неперенесённого/очереди и сохранения постоянных открытий.
  Динамические значения обновляются без команд, RNG и покадрового перерасчёта формул в UI.
  Просмотр/закрытие справки не меняют выбор, вкладку и прокрутку подготовки.
- RU/EN: только тексты для игрока, без внутренних ID, формул и терминов реализации.
  Safe Area, 1206×2622/1080×1920, читаемые подписи и доступная прокрутка всех блоков.
  Компиляция и scoped EditMode — агент; Play/визуальная/игровая приёмка — владелец.
- Масштаб после сравнения владельцем с соседними экранами: в Canvas 1206
  награды/названия сил/заголовки секций — 42, пояснения/названия вещей/предупреждение — 36,
  шансы — 34; подписи основных кнопок 48 с минимумом 40. Минимальная строка силы — 136. Тексты не уменьшаются
  ради укладывания контента: растут строки и прокрутка. Синие кнопки «i» — 96×96,
  белая буква 64; галочка — отдельный квадрат 96×96. Название силы и органы
  управления центрированы по высоте строки, длинное название переносится целиком.

## R05 — краткие карточки улучшений ресета (согласовано 2026-10-30)

- Владелец согласовал реализацию на текущих ассетах; новые материалы не требуются.
  Используется уже интегрированный набор Reset (`b91c08c`), без интеграции другой ветки.
- Карточка: название, текущий уровень и предел (для бесконечных — без «∞»),
  короткая подпись смысла эффекта, текущий результат → результат выбранного пакета,
  цена и фактическое число уровней в пакете. Доступ, нехватка очков и максимум явные.
  Важные условия не прячутся: например, «Шанс каждой вещи при ресете».
- Информационная область карточки с видимым значком «i» открывает только R02.
  Покупает только отдельная кнопка цены с существующей защитой устаревшего нажатия.
  В R02 покупки нет. Справка доступна также у закрытого и предельного улучшения.
- R02 показывает выбранное улучшение, описание для игрока, текущие уровень/эффект,
  следующий уровень/эффект по выбранному пакету, цену/количество, доступность,
  условие открытия и ограничения применения. На максимуме следующего уровня нет.
  При нехватке очков будущие значения обозначают предварительный просмотр,
  а не обещают доступную покупку. Полученная валюта отделена от будущей награды.
- Все тексты RU/EN адресованы игроку: без ID коллекций, формул, «авторских предложений»,
  названий команд, параметров реализации и технических причин отказа.
  Усилители показывают реальный множитель приобретенного за EXP прироста при текущем
  числе покупок характеристики; расчёт остаётся в Application и совпадает с игровым.
  При нуле/одной покупке объясняется отсутствие текущей прибавки усилителя.
- Согласованные примеры для режима 1 при достаточном балансе и открытом доступе:
  EXP ур. 0 — «Боевые и офлайн-награды EXP», ×1 → ×1,5, цена 10;
  перенос экипировки ур. 0/40 — «Шанс каждой невыбранной вещи при ресете», 0% → 2%, цена 1 000;
  выбор сил ур. 4/4 — «Выбрать одну силу», 7 кандидатов, «Максимум» вместо цены.
  Справка переноса объясняет независимый шанс невыбранных вещей до 80% и отдельные гарантии выбранных экземпляров;
  справка выбора — только будущие обычные предложения, без изменения уже открытых
  и предложений с заранее определенным набором.
- Справка читает актуальный снимок по стабильному ID, обновляется при изменениях,
  смене языка/пакета и покупке; другой элемент сбрасывает данные/прокрутку R02.
  Смена забега закрывает прежнюю справку. Чтение не меняет прогресс и не ставит бой на паузу.
- Сохраняются геометрия R01, прокрутка вкладки, все 16 улучшений, RU/EN, Safe Area,
  1206×2622 и 1080×1920. R06/R14, экономика, лимиты, цены и правила ресета не меняются.
  Автоматические проверки — компиляция/EditMode; визуальная и игровая приемка у владельца.

## R02 — универсальный информационный попап (согласовано 2026-10-30)

Эталон владельца: `MAterials/UI Screens/Info Popup/Mockups/Info_Popup_Stun_v1.png`.
Нарезка `Sliced_v1` принята; шапка заменена полной `BlueHeader.png` с прозрачностью.
Синяя шапка содержит значок информации, заголовок и крестик; кремовая подложка —
иконку выбранного элемента, описание, параметры, источник и желтую кнопку «Понятно».
Нижняя подложка рисуется поверх нижнего края шапки; одинаковая внешняя ширина,
совмещение по видимым пикселям, а не растяжение прозрачных полей независимо.

- Содержимое определяется выбранным элементом и актуальными данными игры.
  Параметры — динамические пары «название / значение», источник — известный источник.
  Пустые секции скрываются. Используем доступные полезные сведения; не добавляем
  выдуманные значения, происхождение или механики ради заполнения макета.
- Охват: справки характеристик Героя, справка/осмотр экипировки и сравниваемых предметов,
  существующие справки ресета и переносимых сил, информация кандидата выбора силы,
  существующие текстовые сообщения коллекций, осмотр боевых персонажей и их эффектов.
  Детальные экраны библиотеки сил/коллекций сохраняют свою структуру.
  Справки улучшений и подготовки ресета уточнены в разделах R05/R06 выше.
- Таймеры и текущие значения обновляются, пока окно открыто. Завершившийся эффект
  остается в просмотре с отметкой «Завершен». Повторное наложение не подменяет старый
  выбранный экземпляр эффекта. Смена забега/обязательный выбор снимают устаревший просмотр.
- Текст рядом с иконкой имеет ограниченный авторазмер; затем блок растет вниз.
  При достижении максимальной высоты внутри Safe Area прокручивается содержимое;
  шапка и «Понятно» остаются доступны. Длинный заголовок переносится без многоточия;
  чрезвычайно длинный заголовок доступен полностью через прокрутку своей области.
- Закрытие: крестик, «Понятно», нажатие на затемнение, системный Back/Escape.
  Закрывается только верхний попап; выбор/исходное окно сохраняются. Открытие нового
  элемента сбрасывает прежние данные и прокрутку; обновление текущего сохраняет прокрутку.
- RU/EN, 1206×2622 и 1080×1920, включая Safe Area. Подтверждения/покупки не заменяются.
  Правила паузы боя сохраняются: просмотр информации не вводит новую паузу.
- Автоматическая компиляция и применимые EditMode проверки выполняются агентом;
  Play Mode и визуальная/игровая приемка — владельцем по отдельному запросу.

Реализация R02: `InformationPopup`/`InformationContent` и адаптер `HeroInformation`;
оформление загружается из `Resources/InfoPopup`. Старый слой диалога сохраняет
внешние ссылки и обработчики закрытия; информационное содержимое рисуется общим
компонентом. Сборка интерфейса выполняется при первом открытии, пересборка prefab не нужна.
Полная шапка 711×127; подложка шириной 711 начинается на y=107 (перекрытие 20 px).
Значения масштабируются вместе с шириной окна; подтвержденный стык и альфа-границы:
`MAterials/UI Screens/Info Popup/Sliced_v1/header-alignment.json`.
Текущая модель эффекта хранит актера-источник, но не отдельную ссылку на применившую
силу/предмет: поле «Источник» показывает известного актера, без догадки по названию эффекта.
Примеры чисел и «Клеймо бури» на макете не являются игровыми данными.

## R20 — «Участник боя» (2026-10-30)

Расширение R02 по [заданию R20](../Правки/Tasks/R20_CombatParticipant.md).
Визуальный эталон — `MAterials/UI Screens/Info Popup/Sliced_Combat_v1/Paper_Proof/Paper_Comparison.png`:
два положения прокрутки одного окна. Однотонные спрайты применяются только к этому виду попапа.

- Герой, противник и босс: портрет из существующего каталога, имя/тип, текущая цель,
  HP/полоса, итоговые STR/VIT/AGI/DEX, боевые характеристики, реальные сопротивления и эффекты.
  Синтетические старые данные без первичных статов показывают «—», без обратного вывода формул.
- Данные — read-only проекция общих `CatalogCombatStatsProvider`, `CombatMath`,
  `BossCycleController` и политики обхода блока. Блок/точность/уклонение — рейтинги.
  Для врага сравниваем с героем, для героя — с текущей целью; без цели сравнение скрыто.
- Обычное снижение блоком отделено от среднего снижения против героя с учетом
  вероятностного обхода. Среднее вычисляется по исходам реальных независимых proc,
  через общий ApplyBlock, без расходования боевого RNG; это не обещание следующего удара.
- Цикл босса, множители, длительности, порог/прогресс пробития берутся из данных игры.
  При восстановлении героя показываются фактически приостановленные таймеры противника.
- Окно связано с конкретным экземпляром участника и сессионным токеном боя,
  сохраняемым при копировании состояния. Повторный бой с теми же ID не заменяет выбранного.
  После смерти/окончания/смены боя показывается завершенное состояние, активные таймеры скрыты.
  Токен не входит в save/игровой RNG; после восстановления сессии это новый контекст просмотра.
  Окно участника и вложенные подробности не восстанавливаются из сохраненного UI-состояния.
- Эффект открывает подробности R02; все способы закрытия подробностей возвращают
  к тому же участнику и позиции прокрутки. Обязательный выбор силы/финальный ресет
  сохраняют приоритет. Просмотр не меняет цель, Auto Push, стадию, прогресс или паузу боя.
- Редактируемые prefab окна/строки/эффекта/фазы; фиксированные шапка и кнопка,
  ScrollRect, VLG/HLG/LayoutElement, общая скругленная Mask таблиц, чередование цвета
  одного спрайта строк, отдельные fill полос, 9-slice из manifest. Числа обновляются
  в существующих элементах; иерархия и прокрутка не пересоздаются при каждом обновлении.
- Игровой раздел называется «Умения» (Skills). Термин применяется и в связанных
  подписях выбора, библиотеки и переноса при ресете. Название характеристики — «Сила».
- В попапах героя и врага умения, активные эффекты, свойства и сопротивления
  оформлены карточками. Иконка и название стоят в шапке, описание и значения
  занимают всю ширину ниже. Карточка активного эффекта открывает подробности по нажатию.
- Визуальная корректировка R20: заголовки секций ≈5,5% ширины окна, подписи строк ≈4,6%,
  видимые иконки строк 64, атрибутов 76 единиц при базовой ширине окна ≈1134.
  Подписи таблиц — bodyFont обычного начертания; заголовки/числа — акцентный шрифт.
  Атрибут: крупная иконка слева, подпись и значение справа; бейдж типа компактный.
  Числа R20: до четырех цифр перед разделителем и до одной после, сокращения K/M/B/T
  сохраняются. Колонка значения подстраивается под длину; числа атрибутов уменьшают
  размер до переноса, иконки остаются в своих карточках.
  Портреты вписываются по alpha bounds. Иконки используют обычный Image с preserveAspect,
  без UV-подгонки. STR/VIT/AGI/DEX — общие PNG в Art/UI/HeroScreen/PrimaryIcons, выделенные
  из цельных рисунков атласа без прозрачных полей. Тот же источник использует экран героя.
  Фазы босса имеют номера/стрелки; прогресс пробития расположен в текстовой колонке,
  подсказка и строка текущего множителя — с самостоятельной иконкой.
- RU/EN и проектные шрифты через каталог. Компиляция/EditMode — агент,
  Play Mode и визуальная приемка — владелец. Отчет: `Docs/Правки/Reports/R20.md`.

**Status:** Draft v0.4 — complete-version screen iteration started

**Owner supersession, 2026-10-29:** combat continues through every UI surface, including mandatory Power choices and final reset confirmation. Blocking means input/navigation only. Older pause statements below no longer apply. Gear candidates are durable newest-first run decisions; sale currently grants Item Level EXP; restart preserves state, run reset deletes pending drops. See [current integration decisions](11_Screens_Game_Integration_Tasks.md).

**Navigation supersession, 2026-10-29:** [Integration decisions](11_Screens_Game_Integration_Tasks.md) replace the older navigation diagrams below. Bottom tabs: Hero / Equipment / Powers / Reset / Collections. World moves to the former upper Powers button. Equipment opens the authoritative pending candidate when available; My Equipment browses equipped slots and the bottom tab returns to the candidate. Queue production rules/commands remain task 3; task 1 implements the shell contract. See [Hero integration status](03_Hero_Screen_Implementation.md) for completed code and outstanding owner verification.

**Date:** 2026-10-09

**Platform:** Mobile  
**Orientation:** Portrait

**Design and generation brief, 2026-10-09:** [Бриф экранов и генерации](01_Screens_Elements_and_Layout.md) defines the required elements, information and actions for all 26 surfaces. Per the owner's latest direction, composition, sizes, shapes and appearance belong to the designer; old geometric prescriptions are not binding. It includes shared visual direction and generation conditions. This file remains the supporting functional checklist; future labels for Reset/Collections do not defer their complete-version screens.

## Purpose

Define the complete first-implementation UI structure for Idle Build Master:

- primary screens;
- navigation;
- first-time user journey;
- returning-player journey;
- all major screen elements;
- modal dialogs;
- popups;
- tooltips;
- notifications;
- empty / locked / error states;
- future screens the UI architecture should not block.

This document is a **product/UI specification**, not a visual style guide.

Exact colors, fonts, iconography, spacing and animation timings will be defined later in the visual UI system.

## Approved direction for the next UI iteration — 2026-10-04

- Preserve Idle Superpowers' interface logic. Use its visible combat area above development panels as the starting layout reference.
- Use casual mobile visuals inspired by Gear Defenders and Lucky Defense. The reference's UI logic does not require copying its visual skin.
- Animation is limited to sprite deformation and simple transforms; do not require complex character animation.
- The loop is continuous across player-chosen sessions. Location completion is a progression event, not an end-of-session screen.
- Account progression must accommodate resource and unique-item Collections, Slayer, and enemy shards based on Hunting. Collection rewards will be specified separately; do not assume crafting.
- Collection ownership/progress must be distinguished from ownership of a live equipment instance and reset retention. Retention unlocks through progression and is purchased with reset points.

This direction takes precedence over the older recommendation for five separate primary screens, including a standalone Combat tab. The existing screen inventory below remains a functional checklist; its final grouping, panel layout and navigation will be revised in the screen-by-screen iteration. Existing gameplay pause/choice rules are unchanged by this layout direction.

Reference evidence added 2026-10-08: [34 owner-supplied screenshots and screen inventory](../References/IdleSuperpowers_Screenshots_2026-10-08.md). They show the shared combat shell, scrolling development panels, stat breakdown dialogs, Time Travel upgrades/carryover selection, and achievement overview/detail pattern for Collections. They do not establish modal pause behavior or approve importing Blood, Challenges, a gear shop or monetization. Current complete-loop scope defers Slayer/Hunting, Mastery/Challenges and the broader economy; future-screen entries below are not all requirements for that iteration.

## Complete-version screen iteration — 2026-10-09

Gameplay coverage comes from [World and First Version](../GameDesign/06_World_and_First_Version.md). Balance validation is still pending, but screen design can proceed from its selected rules. This iteration starts with the working screen map below; navigation placement is a UI draft for review, not a claim of owner approval of final layouts or runtime implementation.

Use one portrait shell with combat above the development panel. There is no separate Combat tab in this working map. Five lower-panel tabs are **Stats / Gear / World / Reset / Collections**. Powers is a labelled shortcut in the combat shell opening Current Powers / PowerDex; Settings uses the header gear icon. Selecting tabs does not move the hero or change the farm target.

| Surface | Required content and player action | States to describe in its detailed pass |
|---|---|---|
| Shared combat shell | Location, Stage and actual fight progress; hero/enemies and HP; target, attack readiness and key effects; EXP; Auto Push; Powers and Settings access | Ordinary group, Elite, Boss phases/break counter, downed recovery, pending choice, final authored Boss completed |
| Stats panel | Spendable EXP; four primary-stat purchase rows with total value, purchase amount, cost and action; derived stats and contribution breakdowns | Affordable/unaffordable, live value changes, selected purchase quantity |
| Gear panel | Six equipped slots only; item inspection. New drops use manual replace/sell-for-EXP in the separate replacement flow; price is based on the item's source Location, formula pending (later owner clarification 2026-10-28). No inventory, sort/filter, unequip-to-storage, Lock or Auto Equip | Empty slots, 1/2/3 stats by rarity, separate special effect, named items and equipped retention eligibility |
| World panel | Four Locations, Stage/Boss list, current frontier, selected online/offline farm targets, milestone and known-drop information | Undiscovered, permanently discovered but inaccessible this run, available, completed, Boss required, no fifth Location |
| Reset panel | Owned points separately from projected reward; upgrade catalog with current/next effect, cost and unlock condition; carryover selection; reset summary and confirmation | Before reset unlock, locked upgrade families, insufficient points, maxed upgrade, zero reward, zero/positive portable capacity, unused capacity, retention chance |
| Collections panel | Eight tracks; lifetime counter, tier, next threshold/reward; detail with earned/future tiers and farming source | In progress/completed, unique discovered/undiscovered, item discovered but physical copy lost; rewards are automatic |
| Powers / PowerDex surface | Owned run Powers and full effect details; permanent unlocked/locked entries with conditions; distinction between unlock and ownership | No owned Powers, carried Power, new unlock, locked entry, dormant empty choice credit |
| Power Choice modal | One selection from the saved eligible offer, full effects, current build context | Fixed starter, normal 3–7 candidates, only 1–2 eligible options; empty credits do not display a blocking empty modal |
| Supporting sheets/dialogs | Enemy/hero stats, stat breakdown, item comparison, Location detail, Collection detail, reset confirmation, offline summary, Settings | Back/close behavior, preserved scroll/selection, critical save errors; pause follows gameplay/UI contracts rather than appearance alone |

Each detailed screen specification will list entry/exit, visual regions, elements in display order, shown values, actions, enabled/locked/empty states, feedback and simulation behavior. Describe the main shell and Stats first, then Gear/Powers, World, Reset, Collections and supporting dialogs. Detailed styling follows content and hierarchy: casual mobile art, readable icons/numbers and sprite deformation/simple transform animation.

Sections below retain the older functional inventory. Where they refer to a standalone Combat screen, read it as the shared combat shell. The navigation model in section 2 is replaced by this iteration. Collections and Reset are now required for the complete version; their older "Future" headings and the narrower first-Location acceptance list do not defer them. Screen descriptions are not yet all updated to the new map.

---

# 1. UI principles

## 1.1 Combat is always the context

The game is about watching the consequences of build decisions.

The UI should therefore keep the player oriented around:

- current Location;
- current Stage;
- current encounter;
- current build;
- current progression goal.

The player should not feel like they leave the game when opening Stats, Powers or Gear.

## 1.2 Idle execution, active decisions

The player does not need to tap to attack.

The UI should emphasize decisions:

- spend EXP;
- choose a Power;
- equip gear;
- choose a Stage;
- toggle Push/Farm;
- inspect why a build succeeds or fails.

Avoid adding fake interaction purely to keep fingers busy.

## 1.3 Information should be layered

Default view should be readable.

Detailed formulas and explanations should be available through:

- info icons;
- tap/hold tooltips;
- detail sheets;
- expandable sections.

Do not place every derived stat and formula on the Combat screen.

## 1.4 Do not hide meaningful trade-offs behind a single score

There is no authoritative Gear Score.

The UI may show individual stat gains/losses, but it must not resolve a replacement automatically. The player accepts or sells the new item for EXP; Auto Equip is excluded by the owner revision of 2026-10-28.

Items with trade-offs must show:

- what is gained;
- what is lost;
- what unique mechanics change.

## 1.5 Interrupt only for decisions that cannot be automated safely

Blocking modal examples:

- Power Choice;
- first-time system tutorial requiring acknowledgement;
- reset confirmation;
- critical save/error recovery.

Non-blocking examples:

- normal gear drops;
- EXP gain;
- Stage completion;
- ordinary unlock notifications;
- common item acquisition.

---

# 2. Navigation model

## 2.1 Persistent bottom navigation

Working navigation for the complete-version UI iteration:

1. **Stats**
2. **Gear**
3. **World**
4. **Reset**
5. **Collections**

The selected tab changes the lower panel; the upper combat shell remains. This navigation remains visible while browsing these panels unless covered by a modal or expanded detail surface. Use labels as well as icons. Powers / PowerDex is reached from a labelled shortcut in the shared shell, and Settings from the header gear icon.

### Stats

EXP spending and primary / derived stat inspection.

### Gear

Six equipped items and inspection; a new drop leads to a separate manual replace/sell flow. No inventory.

### World

Locations, Stages, farming target and progression route.

### Reset

Permanent upgrades, reset-point balance/reward, carryover selection and reset confirmation. Before access, show the unlock condition; do not allow the reset action.

### Collections

Permanent farming and unique-discovery tracks, tier rewards and source details. No manual reward-claim step is introduced.

## 2.2 Secondary systems

Deferred systems do not consume navigation slots in this iteration.

Future examples:

- Achievements;
- Mastery;
- Challenges;
- Shop;
- Slayer / Hunting;
- account services beyond the existing Settings requirements.

Do not display inactive placeholder tabs for these systems. Their eventual entry points will be designed when their gameplay is authored.

## 2.3 Global settings access

A small Settings / Menu icon is available from the top-right of primary screens.

---

# 3. Simulation behavior while navigating UI

## 3.1 Combat continues while browsing non-blocking screens

Combat continues while the player views:

- Stats;
- Powers;
- PowerDex;
- Gear;
- item details;
- World;
- Location details;
- Settings.

The complete-version UI also permits continued combat while browsing Collections, reset upgrades and reset preparation. The final reset-confirmation dialog is blocking, as specified in [screen 18](01_Screens_Elements_and_Layout.md); cancelling it removes its own pause without committing the reset.

The player should be able to inspect and modify the build without losing farming time.

## 3.2 Blocking decisions pause progression

Combat / progression pauses while a blocking modal is active.

First required example:

- Power Choice.

The complete-version screen pass also includes:

- final reset confirmation, before committing the operation;
- mandatory tutorial choice;
- save conflict resolution.

Ordinary contextual coach marks in the complete-version screen specification are dismissible and non-blocking; only an underlying mandatory gameplay choice keeps its own pause.

## 3.3 Opening World does not move the player

The current encounter continues until the player explicitly selects a different Stage / Location.

Merely browsing the map does not change the farming target.

---

# 4. High-level screen map

```
Launch
  ↓
Combat
 ├─ Stats
 ├─ Powers
 │   ├─ Current Run
 │   └─ PowerDex
 ├─ Gear
 │   └─ Item Detail / Comparison
 └─ World
     └─ Location Detail
         └─ Stage Select

Blocking overlays from anywhere:
- Power Choice
- System Unlock
- Boss Intro
- Location Complete
- Offline Rewards
- Reset Confirmation (future)

Non-blocking overlays:
- Item Drop
- Rare Item Drop
- Power Unlocked
- Stage Complete
- New Location
- Tooltip / Info Sheet
```

---

# 5. First-time user journey

The onboarding should mostly happen through the real first Location.

Avoid a separate fake tutorial level.

## Step 1 — First launch

Player enters:

**Combat → Goblin Outskirts → Stage 1**

Visible immediately:

- hero;
- one Goblin Grunt;
- HP bars;
- Stage progress;
- Auto Push state;
- bottom navigation.

One-time coach mark:

> Combat is automatic. Improve your build to progress.

No tap-to-attack tutorial.

## Step 2 — First EXP

After first EXP gain:

- EXP display animates;
- Stats tab receives a one-time attention pulse / badge.

Coach mark:

> Spend EXP to improve Strength, Vitality, Agility or Dexterity.

Opening Stats shows the four upgrade cards.

## Step 3 — First Power

After cumulative encounter 2:

- combat pauses;
- Power Choice modal opens;
- all three starter Powers are shown;
- player chooses exactly one.

After selection:

- short acquisition feedback;
- combat resumes.

## Step 4 — Normal progression

Player sees:

- Stage progress fill;
- Auto Push advance between Stages;
- stats become affordable;
- current Power affects combat.

No additional mandatory tutorial popup.

## Step 5 — Gear unlock

At cumulative encounter 14:

- System Unlock notification: **Gear Drops Unlocked**;
- Gear tab becomes visually active if it was previously subdued;
- next item drop creates a non-blocking item card.

On first item:

- one-time coach mark points to Gear tab.

## Step 6 — First item comparison

Player opens Gear:

- item is highlighted as New;
- tapping it opens Item Detail;
- equipped comparison is visible;
- Equip action available.

One-time help explains:

> Higher rarity means more affixes, not automatically a better item for every build.

## Step 7 — First multiple-enemy encounter

Stage 3 introduces two Goblin Grunts.

One-time non-blocking tooltip:

> Enemies attack independently. Some builds perform differently against groups.

## Step 8 — First Armored enemy

Stage 5 Goblin Guard.

One-time contextual tooltip anchored to Block / shield indicator:

> Block reduces incoming damage. Some Powers can ignore part of it.

## Step 9 — Push vs Farm

After the player completes a Stage for the first time:

Auto Push is already ON by default.

A one-time tooltip on the toggle:

> Turn Auto Push OFF to stay on this Stage and farm it.

Do not require the player to disable it during onboarding.

## Step 10 — Stage 8 named-item farm

When Stage 8 becomes accessible:

- Location detail can show discovered / discoverable special drop area;
- after Hobgoblin Bulwark is first seen, its source becomes permanently visible in known drops.

Do not force the player to farm it.

## Step 11 — Boss

Before first Goblin Chieftain attempt:

- short Boss Intro overlay;
- Boss name;
- one-sentence mechanic hint.

During first Fortify:

- one-time tooltip explains successful hits break Fortify;
- 16-segment break indicator is visible.

## Step 12 — First Location completion

On Boss death:

- Location Complete modal;
- rewards / new unlocks;
- next route unlocked;
- CTA to continue to World.

No forced reset at this point unless later design explicitly changes first-reset timing.

---

# 6. Returning-player journey

Recommended flow:

```
Launch
↓
Offline Rewards if applicable
↓
Combat screen at configured farming target
↓
Review:
- EXP
- gear
- progression
↓
Choose:
- keep farming
- spend EXP
- change gear
- push
- change Stage / Location
```

If a strategic choice became pending while the player was away:

- do not auto-select it;
- present it when the player returns.

Example:

Power Choice remains pending and becomes the first blocking modal after offline rewards.

---

# 7. Global UI shell

Elements shared across primary screens.

## 7.1 Top context bar

Recommended elements:

- current Location name;
- current Stage / Boss label;
- compact progression indicator;
- Settings / Menu button.

Optional contextual icon:

- farming / push state.

## 7.2 Bottom navigation

Five tabs:

- Combat;
- Stats;
- Powers;
- Gear;
- World.

Each supports notification badges.

## 7.3 Badge rules

### Stats badge

May pulse when:

- player receives EXP for the first time;
- tutorial requires opening Stats.

Do **not** permanently show a red badge every time one upgrade is affordable.

That would create constant noise.

### Powers badge

Superseded by R04 above: the bottom Powers badge indicates an available unfinished
Power choice only. Unviewed library entries and system unlocks do not light this badge.
The existing mandatory choice modal and its priority remain unchanged.

### Gear badge

Show count of newly acquired items not yet viewed.

### World badge

Show when:

- new Stage / Location becomes accessible;
- new route unlocks;
- first-time location information becomes available.

---

# 8. Screen — Combat

## Purpose

Main live gameplay screen.

The player should be able to understand within seconds:

- what they are fighting;
- whether they are winning efficiently;
- where they are in progression;
- whether they are pushing or farming.

## Layout zones

Portrait recommendation:

### A. Top context zone

Contains:

- Location name;
- Stage number / Boss label;
- encounter progress;
- Auto Push toggle;
- Settings icon.

Example:

```
Goblin Outskirts
Stage 7
Encounter 6 / 10
Auto Push [ON]
```

### B. Enemy combat zone

Largest visual area.

Contains:

- enemy sprites;
- per-enemy HP;
- status icons;
- target highlight;
- Boss phase indicator where applicable;
- floating damage / healing feedback.

For multiple enemies:

- each enemy must remain individually identifiable;
- current primary target is visually distinct.

### C. Hero combat zone

Contains:

- hero sprite;
- hero HP bar;
- downed / revive state;
- important current buffs/debuffs;
- temporary stack indicators when relevant.

### D. Compact economy / state strip

Contains:

- current EXP;
- optional tap shortcut to Stats;
- newly gained EXP feedback.

Do not place every currency here.

### E. Bottom navigation

Persistent navigation.

## Combat screen interactions

### Auto Push toggle

ON:

- automatically advances when Stage requirement is met.

OFF:

- remains on current Stage.

Tap tooltip / info:

> Auto Push ON advances when the Stage is complete. OFF keeps farming this Stage.

### Stage label tap

Opens Location / Stage selector.

### EXP tap

Opens Stats.

### Enemy tap

Opens Enemy Info sheet.

It does **not** manually retarget combat.

### Hero HP / status area tap

Opens Hero Combat Details sheet.

## Combat states

### Normal encounter

Standard combat.

### Multi-enemy encounter

Several enemy panels / HP bars.

### Elite

Elite label / frame.

### Boss

Additional:

- Boss name;
- phase;
- mechanic indicator;
- phase-specific UI.

### Hero downed

Replace normal HP feedback with:

- Downed label;
- revive progress / HP refill;
- enemy HP remains visible.

Do not show:

- Defeat;
- Retry;
- Game Over.

### Encounter complete

Short non-blocking feedback:

- EXP gained;
- drops;
- Stage progress increment.

Next encounter begins automatically unless blocked by:

- Power Choice;
- Boss transition;
- player moving to another Stage.

---

# 9. Combat — Boss UI

## Boss intro overlay

Shown on first encounter with a Boss in the current account progression.

Elements:

- Boss portrait / silhouette;
- Boss name;
- short mechanic line;
- Continue button.

Goblin Chieftain hint:

> Break his Fortify with successful hits, then punish the Exposed window.

The full mathematical values do not need to be in the intro.

## Boss header

Contains:

- Boss name;
- HP bar;
- phase name;
- phase icon.

## Fortify state

Show:

- shield icon;
- **16-segment break indicator**;
- current segments remaining or broken;
- Fortify label.

Tap info tooltip:

> Successful direct hits damage Fortify. Misses do not. Breaking Fortify makes the Chieftain Exposed.

## Exposed state

Show:

- Exposed label;
- remaining Exposed time;
- obvious visual state change.

Tooltip:

> Block is greatly reduced while Exposed.

## Boss HP after hero death

Must remain visibly unchanged when hero enters Downed state.

This reinforces the persistent-chip rule.

---

# 10. Enemy Info sheet

Opened by tapping an enemy.

Non-blocking bottom sheet.

## Elements

- enemy name;
- type tags, e.g. Armored / Elite / Boss;
- current / max HP;
- Damage range;
- Attack Speed;
- Accuracy;
- Evasion;
- Block;
- relevant active buffs/debuffs;
- special mechanics;
- known drops if discovered.

## Derived stat tooltips

Tap any stat for short explanation.

Example Block:

> Block reduces incoming damage with diminishing returns. Effects that ignore Block reduce its effective value before mitigation is calculated.

Do not expose unnecessary internal IDs.

---

# 11. Hero Combat Details sheet

Non-blocking.

## Elements

- current HP / max HP;
- Regen;
- current Damage range;
- Attack Speed;
- Accuracy;
- Evasion;
- Block;
- active buffs;
- active debuffs;
- temporary stacks;
- cooldowns relevant to visible Powers.

Each modifier should eventually support source explanation.

Example:

```
Strength
Base: 41
Giant's Might: ×10
Pain-Forged Strength: ×1.1 × 4 stacks
Final: ...
```

Full source breakdown can initially be development-only if production scope requires.

---

# 12. Screen — Stats

## Purpose

Spend EXP and understand character stat relationships.

## Header

- current EXP;
- optional EXP multiplier indicator;
- close/back not required because bottom nav remains visible.

## Primary-stat cards

Four cards:

1. Strength
2. Vitality
3. Agility
4. Dexterity

Each card contains:

- icon;
- stat name;
- current value;
- next upgrade cost;
- +1 upgrade button;
- short summary of affected derived stats.

Example Strength:

```
Strength 41
+1 Cost: 1,764 EXP
Affects:
Max Damage
Block
[ +1 ]
```

## Upgrade interaction

First implementation:

- tap buys one upgrade;
- hold repeats purchases at controlled rate.

Do not require hundreds of individual taps at high progression.

Future QoL can add:

- Buy ×10;
- Buy Max;
- saved allocation presets.

These are not required for first playable.

## Insufficient EXP

Button becomes disabled.

Tap / press tooltip:

> Need X more EXP.

No blocking popup.

## Derived stats section

Expandable section below primary stats.

Contains:

- Min Damage;
- Max Damage;
- Max HP;
- Regen;
- Block;
- Accuracy;
- Evasion;
- Attack Speed.

Each shows:

- final value;
- info tooltip.

Optional later:

- source breakdown.

## Primary stat tooltips

### Strength

> Increases Max Damage and Block.

### Vitality

> Increases Max Health, Regeneration and Block.

### Agility

> Increases Attack Speed and Evasion.

### Dexterity

> Increases Min Damage and Accuracy.

## EXP tooltip

> EXP is earned from combat and spent on primary stats. Spending EXP does not advance World Progress.

---

# 13. Screen — Powers

Two internal tabs:

1. **Current Run**
2. **PowerDex**

## Current Run tab

### Purpose

Show the build currently active in this run.

### Elements

- owned Power count;
- Power cards;
- search/filter later if library becomes large.

Power card:

- icon;
- name;
- concise effect;
- mechanic tags;
- tap for detail.

No rarity color hierarchy.

### Empty state

Before first Power:

> Your first Power choice arrives early in the run.

## PowerDex tab

### Purpose

Permanent library / unlock progression.

### Power states

- unlocked;
- locked;
- newly unlocked;
- future Mastery state.

### Unlocked card

Shows:

- icon;
- name;
- effect summary;
- source / unlock category;
- viewed/new marker.

### Locked card

Depending on design intent:

- silhouette;
- exact unlock requirement if known;
- or category hint if intentionally undiscovered.

Do not falsely show rarity.

## Power Detail sheet

Elements:

- name;
- full description;
- current-run ownership state;
- permanent unlock state;
- triggers;
- proc chance;
- cooldown;
- duration;
- stacking rule;
- relevant tags;
- unlock source;
- future Mastery section when implemented.

### Rules terminology tooltips

Examples:

**Independent stacks**

> Each stack has its own duration and expires separately.

**Block Ignore**

> Reduces the target's effective Block for this effect.

**Source enemy**

> The enemy responsible for the triggering attack.

---

# 14. Modal — Power Choice

## Blocking behavior

- Current behavior is defined by R19 above and the integrated Power Choice contract:
  combat continues; browsing My Powers is the explicit read-only navigation exception.
- cannot be dismissed without choosing unless a future system explicitly allows postponing;
- Android/system Back does not discard the choice.

## Elements

Header:

- Choose a Power.

Cards:

- 3 offered Powers in first implementation;
- name;
- icon;
- full readable effect;
- relevant tags;
- current synergy hints only if they can be explained objectively.

Action:

- tap card selects it;
- the separate confirmation button applies the selected candidate, as defined in R19.

## First starter choice

Always shows:

- Giant's Might;
- Windstep;
- Precision Training.

## Future controls

Reserved space / architecture support for:

- reroll;
- banish;
- more offered choices;
- portable Powers.

Do not show disabled fake buttons before systems exist.

---

# 15. Popup — Power Unlocked

Non-blocking unless combined with a Power Choice milestone.

Elements:

- Power icon;
- name;
- “Added to PowerDex”;
- short effect line;
- View button.

If several unlock simultaneously:

- show a compact sequence or grouped modal;
- do not stack multiple independent overlays on top of each other.

---

# 16. Screen — Gear

## Purpose

Inspect the six equipped slots. Owner revision, 2026-10-28: no inventory or storage; a new item can only replace the item in its matching slot or be sold for EXP (later clarification). Replaced gear is removed rather than stored. See the [Equipment preparation/art brief](04_Equipment_Screen_Preparation.md).

## Header

- Gear title;
- info action explaining the six-slot replace/sell model.

No universal Gear Score.

## Equipped area

Six slots:

1. Weapon
2. Head
3. Chest
4. Gloves
5. Boots
6. Accessory

Each slot shows:

- equipped item icon;
- rarity frame;
- Item Level;
- empty state if none.
- item name and slot label;
- up to three ordinary stat affixes: Common / Uncommon / Rare / Epic / Legendary / Godlike use 1 / 1 / 2 / 2 / 3 / 3;
- a separate special-effect area, or “No special effect”. This does not grant effects to unauthored items; named-item affix rules are unchanged.

Tapping equipped item opens Item Detail.

## Layout and excluded controls

The supplied references show a 3-column × 2-row arrangement in slot order. Reuse the implemented Hero combat shell, HUD, panel skin and navigation. Rarity chooses the skin independently of the slot. The panel scrolls/reflows when space or localized text requires it. No inventory list, item capacity, filter, sort, Auto Equip, Lock or unequip-to-storage controls. Do not show a universal “+15% better” recommendation.

---

# 17. Item Detail / Comparison sheet

Opened from an equipped slot for inspection, or from a new-drop replacement offer. The replacement screen is the next separate task; only its two outcomes are fixed here. Pause, simultaneous/offline delivery and pending-choice recovery require a separate specification before implementation.

## Elements

- item name;
- rarity text + frame;
- slot;
- Item Level;
- all affixes;
- unique effect if named item;
- source if discovered;
- no Lock toggle or storage action.

## Comparison section

When comparing to equipped item:

Two-column or gained/lost presentation.

Example:

```
+14 STR
+21 Accuracy
-10 VIT
Lost: On Evade → Attack Speed
```

Derived-stat changes may be shown where practical.

Avoid green/red coloring as the only signal; use +/- text and icons.

## Actions

For a new drop:

- Replace (Equip when the matching slot is empty): accept the new instance and remove the previous equipped instance;
- Sell new item for {price} EXP: keep current equipment unchanged, remove the new candidate and grant EXP once. Price uses the Location where that item was found, not the current Location; the exact formula is pending.

An equipped item can be inspected; it cannot be moved into storage. There is no inventory or Lock / Unlock action.

Manual sale of the new candidate is required by the later owner clarification of 2026-10-28. Salvage and broader inventory/shop sale controls remain outside scope.

## Named item example

Hobgoblin Bulwark:

> Max Damage increases by 50% of current Block.

Tooltip on “current Block” clarifies it updates dynamically.

---

# 18. Item drop presentation

**Owner revision, 2026-10-28, including later sale clarification:** the rarity-specific visuals below describe acquisition feedback only. They do not automatically equip, sell or place an item in a bag. A pending new item requires the explicit replace/sell decision defined in Gear. The older default combat-pause statements in this section are provisional for the future replacement flow; specify its pause and delivery rules separately before implementation.

## Common / Uncommon

Non-blocking compact loot toast.

Contains:

- item icon;
- item name;
- rarity;
- slot.

Auto-dismiss.

## Rare

More visible toast / card.

Still non-blocking.

## Epic / Legendary / Godlike

Use a stronger acquisition popup animation, but do not stop combat by default.

Elements:

- item;
- rarity;
- key affixes;
- View button.

Godlike should feel exceptional.

## Named item

Special acquisition presentation.

Example:

**Hobgoblin Bulwark Found**

- unique icon/frame;
- unique effect line;
- source discovery recorded;
- View Item button.

Combat continues unless the player opens the item detail.

---

# 19. Screen — World

## Purpose

Choose where to push or farm and understand long-term route.

## Layout

Vertical / scrollable portrait map.

Each Location node shows:

- name;
- visual icon;
- discovered / locked state;
- current-run cleared state;
- account highest progress state;
- Boss status;
- current target marker.

The UI must distinguish:

- discovered permanently;
- accessible in current run;
- already re-cleared this run;
- known but temporarily blocked after reset.

## Current frontier

Visually marked.

## Current farming target

Separate marker.

The player may farm older content while frontier remains elsewhere.

## Location states

### Undiscovered

Hidden or silhouette.

### Discovered but inaccessible this run

Visible with route-lock indicator.

Tooltip:

> Re-clear the required route in this run to access this Location.

### Accessible

Selectable.

### Current

Highlighted.

### Completed this run

Boss-clear indicator.

---

# 20. Location Detail screen / sheet

Opened by selecting a Location node.

## Elements

- Location name;
- visual thumbnail;
- current-run status;
- highest progress;
- Stage list;
- Boss node;
- known drops;
- future Collection information when implemented.

## Stage list

For each Stage:

- Stage number;
- enemy composition icon(s);
- accessibility;
- completion / encounter requirement;
- current farming marker;
- special drop indicator if discovered.

Example Stage 8:

```
Stage 8
Hobgoblin Guard
Required: 10 encounters
Special Drop: Hobgoblin Bulwark [discovered]
```

## Stage actions

Accessible Stage:

- **Go / Farm Here**

If already current:

- Current.

Locked:

- disabled with requirement tooltip.

## Boss node

Shows:

- Boss name if discovered;
- defeated-this-run state;
- first-clear state;
- known mechanics after discovery;
- known drops.

---

# 21. Push / Farm UX

## Auto Push ON

Combat screen clearly shows ON state.

When Stage completes:

- brief Stage Complete feedback;
- automatically starts next Stage.

## Auto Push OFF

Current Stage remains active indefinitely.

Combat screen should show:

**Farming Stage X**

rather than implying progression is stuck.

## Selecting an older Stage

Player chooses it from World / Location Detail.

Result:

- current encounter transitions to selected Stage;
- Auto Push state remains whatever the player selected unless design later decides otherwise.

Recommended:

Keep Auto Push OFF automatically when intentionally selecting an older completed Stage for farming.

Show a small confirmation toast:

> Farming Stage 8. Auto Push turned OFF.

This prevents the game from immediately leaving the farming target.

---

# 22. Popup — System Unlock

Used for first-time system unlocks.

Examples:

- Gear Drops Unlocked;
- New Location Unlocked;
- future Collections;
- future Prestige.

Elements:

- system icon;
- name;
- one-sentence purpose;
- Go There / Continue.

Avoid long tutorial text.

---

# 23. Popup — Stage Complete

Non-blocking.

Elements:

- Stage complete;
- next Stage;
- optional newly unlocked milestone.

Usually toast/banner rather than modal.

If Auto Push OFF:

> Stage complete — continuing to farm.

---

# 24. Popup — Location Complete

Blocking celebratory modal after Boss death.

Elements:

- Location name;
- Boss defeated;
- meaningful rewards;
- newly unlocked route/content;
- Continue button.

Primary CTA:

**View World**

Secondary CTA if appropriate:

**Keep Farming**

Exact availability depends on world progression implementation.

---

# 25. Offline Rewards popup

Shown when returning after an eligible offline period that produced progress or rewards.

## Elements

- total time away;
- rewarded time;
- offline cap status if reached;
- Offline Farm Target;
- virtual encounter clears;
- EXP earned;
- items obtained;
- future Collection progress;
- notable rare drops.

Baseline informational line:

```
Offline Efficiency: 50%
Minimum encounter time: 60 sec
```

If the cap is reached:

```
Away: 11h 42m
Rewarded: 6h
Offline cap reached
```

## Item summary

Do not list large numbers of common items individually.

Show grouped summary plus notable items.

Example:

```
63 items found
1 Godlike
5 Epic
57 other
```

Named items should always appear individually.

CTA:

- Continue;
- View Gear if notable items exist.

## Strategic limits

Offline farming never:

- chooses a Power;
- spends EXP;
- equips gear;
- changes the farming target;
- advances World Progress;
- defeats a required Boss.

The active encounter resumes from its saved state after the offline reward transaction.

# 26. Screen — Settings

Minimal first implementation.

## Audio

- Music volume;
- SFX volume.

## Feedback

- Haptics on/off;
- screen shake on/off;
- damage-number density: Full / Reduced.

## Accessibility / readability

- reduce flashes;
- large-number notation preference if implemented;
- language when localization exists.

## Other

- version/build number;
- credits/legal/support links later.

Do not place gameplay progression settings here.

---

# 27. Generic tooltip behavior

## Desktop-style hover is unavailable

Mobile tooltip triggers:

- tap info icon;
- tap stat label where affordance exists;
- press-and-hold for compact definitions where useful.

## Tooltip form

Small anchored card or bottom sheet depending on content size.

Should contain:

- term name;
- concise explanation;
- optional formula / example;
- close by tapping outside.

## Tooltip stacking

Only one tooltip open at a time.

Opening another replaces the current tooltip.

---

# 28. Required gameplay tooltips

## EXP

> Earned from combat. Spend it on Strength, Vitality, Agility and Dexterity. Spending EXP does not advance World Progress.

## World Progress

> Determines where you can progress and when major unlocks occur. It is separate from EXP.

## Strength

> Increases Max Damage and Block.

## Vitality

> Increases Max Health, Regeneration and Block.

## Agility

> Increases Attack Speed and Evasion.

## Dexterity

> Increases Min Damage and Accuracy.

## Min Damage

> The lowest normal damage roll of a direct attack.

## Max Damage

> The highest normal damage roll of a direct attack.

## Block

> Reduces incoming damage with diminishing returns.

## Accuracy

> Improves the chance to hit evasive enemies.

## Evasion

> Makes enemy direct attacks more likely to miss.

## Attack Speed

> Increases attacks per second with diminishing returns.

## Regen

> Restores Health over time. Regeneration is faster while Downed.

## Auto Push

> ON advances after Stage completion. OFF keeps farming the current Stage.

## Stage Progress

> Counts completed encounters, not enemies killed.

## Rarity

> Higher rarity adds more affixes. It does not automatically make an item correct for every build.

## Item Level

> Determines the strength of an item's affixes.

## PowerDex

> Permanently unlocked Powers that can appear in eligible Power choices.

## Fortify

> Successful direct hits break Fortify. Misses do not.

## Exposed

> The Boss has greatly reduced Block while Exposed.

## Downed

> You are temporarily unable to fight. Enemies keep their current Health while you recover.

---

# 29. Contextual first-time coach marks

Coach marks are one-time onboarding hints, not permanent tooltips.

Required first implementation set:

1. Combat is automatic.
2. Stats tab after first EXP.
3. First Power Choice.
4. Gear unlocked.
5. First item comparison.
6. Multiple enemies attack independently.
7. Armored enemy / Block.
8. Auto Push can be turned off to farm.
9. Boss Fortify break indicator.

Rules:

- never show more than one coach mark simultaneously;
- never cover critical combat information;
- dismiss permanently once understood;
- player can revisit explanations through normal tooltips.

---

# 30. Notification / toast queue

Several events may happen in one combat second.

Examples:

- Stage complete;
- item drop;
- PowerDex unlock;
- achievement later;
- new Location.

The UI needs a queue / priority system.

Recommended priority:

1. blocking strategic choice;
2. system unlock;
3. Legendary/Godlike/named item;
4. Location/Stage unlock;
5. Rare/Epic item;
6. ordinary item;
7. routine progression feedback.

Do not allow five overlapping acquisition popups.

---

# 31. Empty states

## Gear — no items

> Gear begins dropping as you progress through the first Location.

## Current Powers — none

> Reach the first Power milestone to begin your build.

## PowerDex — locked entry

Show unlock hint when appropriate.

## World — only first Location

Do not show a giant empty map.

Focus camera/scroll region tightly on available world.

## Known drops — none discovered

> Special drops have not been discovered here yet.

---

# 32. Locked states

Locked UI should explain the route to unlock whenever that information is intended to be known.

Examples:

**Gear before encounter 14**

> Gear drops unlock as you progress further through Goblin Outskirts.

**Future Location**

> Defeat the current Location Boss.

**Power**

> Reach World Progress level equivalent 40.

Avoid:

> Locked.

with no useful explanation.

---

# 33. Error / confirmation patterns

## No EXP

Non-blocking inline feedback.

## Locked Stage

Tooltip / inline explanation.

## Equipment replacement

The player explicitly accepts a new item into its matching slot or sells that new item for EXP based on its source Location (formula pending). Acceptance removes the old instance; there is no inventory, Lock or Auto Equip. Detailed replacement-screen interaction is deferred to its own task.

## Leaving blocking Power Choice

Not allowed.

## Reset

Future reset action requires a clear confirmation modal explaining:

- what is lost;
- what is kept;
- expected reset gain.

Exact reset UI is deferred until Prestige is designed.

---

# 34. Future screen — Collections

Not required for first playable implementation.

UI architecture should reserve a future screen capable of:

- Collection categories;
- resource and unique-item collection progress;
- milestone track;
- claimed/unlocked rewards;
- source navigation;
- “Go Farm” action.

Collections should be reachable from relevant enemies/Locations later.

No detailed layout is locked yet.

Slayer and Hunting shards also need dedicated views or panels in the upcoming interface design. Their concrete grouping and actions depend on the pending mechanic specifications. Do not substitute a Bestiary counter for Hunting shards or present unapproved rewards as final.

---

# 35. Future screen — Prestige / Reset

Not required until Prestige design is finalized.

Expected needs:

- current reset value;
- benefits gained;
- what resets;
- what persists;
- start-point improvement;
- Stage Compression;
- gear retention;
- starting-build control.

Reset must never be represented as a vague “Restart” button.

The player should understand the trade.

---

# 36. Future screen — Achievements / Mastery / Challenges

Architecture should support:

- category list;
- progress values;
- permanent rewards;
- Power unlock rewards;
- Power Mastery detail;
- challenge rules.

Not needed in first UI pass.

---

# 37. Future screen — Shop / Monetization

Monetization is deliberately undefined.

Do not reserve critical main-navigation space yet.

Future Shop must not become required for basic progression.

No Energy UI should exist.

---

# 38. Visual hierarchy guidelines

Without defining final art style, use the following hierarchy.

## Highest attention

- Power Choice;
- Boss mechanics;
- death/downed state;
- Legendary/Godlike/named item;
- Location completion.

## Medium attention

- Stage completion;
- Rare/Epic item;
- Power unlock;
- system unlock.

## Low attention

- normal EXP gain;
- common item;
- routine encounter completion.

If every reward uses a full-screen animation, nothing will feel important.

---

# 39. Rarity accessibility

Rarity should use more than color.

Every item should also include:

- written rarity name or recognizable icon/frame treatment;
- consistent border pattern;
- optional VFX intensity for high rarity.

Do not rely on color alone.

---

# 40. Numeric formatting

The game will eventually use large values.

UI must support compact notation.

Recommended progression:

```
999
1.2K
15.4K
2.1M
...
```

Where precision matters, tap/tooltip may show exact value.

Avoid layout that assumes values remain 2–4 digits.

---

# 41. Safe-area / portrait requirements

Owner clarification, 2026-10-09: every screen uses adaptive portrait layout across aspect ratios. iPhone 17 is only a visual reference. For generated screen concepts, 1206 × 2622 pixels is a recommended full-frame portrait target; other suitable high-resolution portraits are acceptable. Element sizes and placement are the designer's decisions. Do not reserve model-specific notch/status/gesture strips in mockups or bake them into art.

Unity applies the device's current Safe Area to the meaningful UI parent at runtime; backgrounds and decorative backdrops fill the full screen. Children reflow within their available parent bounds using anchors, flexible widths, wrapping and scrolling. Safe Area is applied once, without hardcoded per-device offsets or uniformly shrinking a finished screen image. Recalculate when the available area changes.

The [current brief](01_Screens_Elements_and_Layout.md) defines required screen content and adaptation checks for short, tall, narrow and wide portrait formats. These are validation cases, not a device whitelist or mandatory pixel grid. Keep tap targets readable and usable as layout changes.

---

# 42. Back-button behavior

Recommended behavior:

## On primary tab

Back does not quit immediately if a sheet/modal is open.

Close order:

1. tooltip;
2. bottom sheet;
3. non-blocking popup detail;
4. return to previous primary screen if navigation history is used;
5. system exit behavior.

## Blocking Power Choice

Back does not close the choice.

## Item Detail

Back closes detail and returns to Gear.

## Location Detail

Back returns to World map.

---

# 43. UI state must survive screen rebuilds

The game should preserve relevant UX state such as:

- selected Gear filter;
- selected Powers tab;
- World scroll position where practical;
- current Stage selection;
- Auto Push setting;
- viewed/new flags.

Do not make opening another tab reset all UI context unnecessarily.

---

# 44. First playable UI scope

The first implementation should have complete functional UI for:

1. Launch / loading;
2. Combat;
3. Stats;
4. Powers — Current Run;
5. Powers — PowerDex;
6. Power Choice modal;
7. Gear;
8. Item Detail / Comparison;
9. World;
10. Location / Stage selection;
11. Enemy Info;
12. Hero Combat Details;
13. Boss Intro;
14. Boss phase UI;
15. item-drop notifications;
16. Power unlock notification;
17. system unlock popup;
18. Stage Complete feedback;
19. Location Complete popup;
20. Settings.

Offline Rewards can be implemented once offline progression is actually enabled.

Collections / Prestige / Mastery / Achievements / Shop remain future screens.

---

# 45. UI acceptance path for Location 01

A complete first-Location UI build must allow the player to perform this journey without debug controls:

```
Launch
→ watch Stage 1 combat
→ gain EXP
→ open Stats
→ purchase stat
→ receive Power Choice
→ choose starter Power
→ continue pushing
→ unlock gear
→ receive item
→ open Gear
→ compare/equip item
→ inspect current Power
→ inspect PowerDex
→ fight multiple enemies
→ understand Block
→ switch Auto Push OFF
→ manually farm a Stage
→ return Auto Push ON
→ select Stage 8 from World
→ farm Hobgoblin Guard
→ inspect named item if obtained
→ reach Boss
→ understand Fortify
→ experience Downed/revive
→ kill Boss
→ complete Location
→ view World route
```

If any step requires a hidden debug action or unexplained state change, the UI flow is incomplete.

---

# 46. Open / Later UI decisions

The following are intentionally not required for the first playable implementation:

1. Exact colors, fonts and component styling within the approved casual mobile direction (Gear Defenders / Lucky Defense).
2. Exact bottom-navigation iconography.
3. Whether Stats eventually gets Buy ×10 / Buy Max.
4. Salvage / auto-disposal and broader sale UI beyond the approved manual sale of a new item in its replacement screen.
5. Exact reset / Prestige screen.
6. Collections screen layout.
7. Achievement / Mastery screen layout.
8. Monetization / Shop screens.
9. Cloud-save/account UI.
10. Advanced PowerDex search/filter UI.
11. Future loadouts / gear profiles.
12. Multiple-drop/offline delivery and pending replacement-choice recovery; no player inventory or overflow UI is authorized.
13. Future repeat-Boss farming UI if later content explicitly adds repeatable Boss rewards.

Current baseline:

- inventory and storage do not exist (owner revision 2026-10-28);
- no overflow UI is required;
- defeated required Location Bosses are not repeat-farmed in the same run.

Later items should be decided when their dependent game systems are designed.

---

## Final UX principle

The main UI loop should feel like:

> **Watch → Notice a problem → Inspect build → Change something → See the result immediately.**

Combat provides feedback.

Stats, Powers, Gear and World provide decisions.

The UI should make moving between those two states fast, readable and low-friction.
