# R22 Bot Coverage — подготовка, адресные проверки, поздняя кампания

Этот документ — производственная расшифровка CE17 → CE18A → CE21. Никаких новых прогона/симуляций/коррекций баланса при создании плана не было.

**Действующие источники:** `Docs/Technical/R22_Bot_Harness.md`, `Docs/GameDesign/R11_Crystals_And_Shop_Contract.md §8`, `Docs/Economy/01_Offline_Farming.md`, R12/R13/R14. R22 использует **те же** Domain/Application и authoring compiler. Текущий host in-memory не гарантирует долговечность файлового save. У R22 есть smoke 600–900 virtual seconds на нескольких политиках; это не балансная выборка, и не закрытие 4 локаций.

| Coverage unit | Сегодня | Что добавляет CE17 в тестовый адаптер/политику | Адресный oracle (CE17/CE18A) | Поздняя метрика (CE21) |
|---|---|---|---|---|
| Разные силы и сборки | P001–P010 каталога, стратегии balanced/specialist/saver | Параметризованные P011–P025, особые unlocks, controlled PowerChoice priorities и статовые/gear builds, без скрытого GameState в policy | Стабильный RNG, eligibility после threshold, неизменность saved offer, no duplicate choices | Распределения прогресса D80/100/140/210/280 по разным сочетаниям; unknown if censored |
| Три новых босса | Фактически только Goblin Chieftain | Автопереход по 4 approved locations, фиксация Boss2/3/4 и gate events | Каждый обязателен, один grant/run, Overkill не перепрыгивает Boss, Auto Push stop after Boss4 | Reached/total Boss1/2/3/4, время закрытия, stalemates, downings |
| Целевой фарм и именные предметы | Простое compare level/rarity, автоматический push | Stage8 manual farm, статистика I001–I004, сохранение item InstanceID, drop/dual award | Independent 5% named vs 35% procedural; C004 count; 1 discovery claim only | Количество clears/censored lifetime до I002/I003/I004 и полезность по сборкам |
| Collections | Подбор и claim у работающих источников | C006–C008, C002 tier3, глубокий повторный farm и claim-all | Handled once, tier3 no VIT, offline entitlement только для валидного farm | Время до C002/3, C006–8; величина EXP/VIT/Reset factors |
| Реальный офлайн | **Не покрыт**: periodic — онлайн-автобой | Адаптер настоящего suspend/settlement из `OfflineCalculator`, caps 3/8/12h и R13 ×2 по допустимому receipt | Источник completed ordinary only, frozen fight, no Boss/stage push, idempotent pending settlement, no duplicate EXP/Collections | Чистый EXP и частота возврата в сетках 3/8/12h, ad/no-ad |
| Daily / trusted time | **Не покрыт** | Детерминированные разрешённые clock responses для R12, дни с пропусками и claim guard | No trust→no claim; HTTPS/UTC semantics; account wallet exact; повторный claim rejected | Количество daily claims/остатки кристаллов по типу расписания |
| Магазин/характеристики | Нет покупок | Шоп-политики по R11: 4×5 стат, офлайн5, 2 carry slots; no-pay/$5/$20 только по разрешённым simulated inputs без production payments | Exact Int64, per-level 50/100/200/400/800, офлайн 10/20/30/100/200; transaction no extra grants | 1/2 carry slots, offline8h, alternative spending priorities |
| Reset upgrades | Боты не покупают | Покупка 16 уже существующих линий, открытие Boss2/3/4 gates, перенос Powers/gear | Exact GameNumber prices, cap/gate/bulk price, no repeat purchase, payout D50+ | Частота reset, первая переносимая сила/вещь, пересечение с progression |
| 0–2+1 guaranteed carry | Ordinary lottery без выбранных платных слотов | Buy/select 0–2 permanent slots, temporary ad +1, selection by instance IDs | R14 40×2pp up to80%; chosen 100%, others independent lottery, shared pending ad blocks reset, no roll for chosen | Жизнь предметов, скорость новых забегов, value of ordinary retention |
| File save durability | In-memory sink | Не заменять R10 save tests; делегировать CE18A | Три поколения/readback/recovery, new-version roundtrip/ошибки и безопасный отказ для несовместимых версий/hash без удаления/подмены | Не метрика массовой кампании |
| Censor/отчёты | R22 умеет deterministic digest/aggregation | Позаботиться о новых полях `Unsupported`/status, timestamp/data/source hashes, predeclared horizon | Поврежденный/partial report = unknown, не ноль; одно и то же config+data повторяемо | Рange/median/reached-over-total и upper/lower bounds с цензурой |

## Принцип запуска

1. **CE17:** разрабатывает адаптеры и проверки; никакой массовой кампании. Для всех внешних сервисов только утверждённый test-ports contract; нельзя фабриковать production ad payment/HTTPS success для реального профиля.
2. **CE18A:** прогоняет узкие deterministic/transaction/regression cases после успешного CE12/13, независимо от арта. Изменения в SDK/emulation не считаются законченными без адресных правил отказа и rollback.
3. **CE21:** только после успешных предыдущих; заранее зафиксировать экспериментальные политики, seeds, горизонты, кампании offline/online и критерии. Отчёт включает source commit, data hashes, версии, `reached/total`, причины остановки; **отсутствие достижения — censored/unknown**, не ноль и не успех.
4. **Баланс:** будущий результат лишь обоснование предложений, не автоматическое изменение выбранных тарифов, эффектов и правил. Любая последующая корректировка — отдельная задача/решение владельца.

## Контроль честности старых результатов

- `balanced`: 900s, 317 commands, 3035 events, 1 reset; `specialist`: 600s, 58 / 781, 0; `saver`: 600s, 14 / 812, 0; repeat balanced same digest. Это **прошлые** результаты для ограниченного мира и односидовых сценариев, не новый прогон.
- Таймстемпы (первый Power choice 16s, gear 53s, reset-available394s, stage9 543s) являются первыми observed milestones одной политики/seed; не медианой игроков.
- Forecast 2026-10-09 — экономическая proxy-модель; старая Monte Carlo retention `1−0.9^n` уже отменена R14. Не переносить её результаты на текущую 40/80%-кривую.


## Обязательное дополнение v2: завершение мира и срок кампании

CE17 назначается после CE12/13 и повторно проверяет reader на итоговых data/source hashes. Разделить цель FirstWorldCompletion (остановка после Boss4) и AccountLifecycle (продолжение через настоящие farm/reset/purchase команды). Завершение мира не прекращает второй режим. Не менять правила игрового мира ради лаборатории.

Проверки: Boss4 награда один раз за run, фарм доступных стадий, новый reset/run, сохранение Amplifier gates, отсутствие зависшего времени/busy loop при задержке решения. Ограниченные управляемые сценарии используют только изолированные тестовые профили; массовая кампания стартует как обычный новый аккаунт без debug grants.

CE21 заранее фиксирует режим, seeds, выборку, бюджеты и два разных параметра: активные минуты в сутки и общий календарный горизонт. В отчёте reached/total, условные медианы, censored и ошибки раздельны. Отдельно измерять повторные глубокие ресеты, усилители, стены прогресса, reactive/control builds против групп. Второй Portable Power за 1e9 не объявлять обязательной целью маленького мира.

CE18A проверяет механику/сохранения без ожидания арта. CE18B проверяет UI отдельно. Изменение кода после CE18A требует повторения затронутых проверок и обновления provenance кампании.
