# R12 — кристаллы, награды и доверенное время

2026-10-31. Предлагаемый статус: **на проверке управляющего чата**; визуальную и игровую приемку выполняет владелец.
База `dev/f1f892a`, ветка `feature/r12-crystals-rewards`. Игровые правила: [R11 §3/§11](../GameDesign/R11_Crystals_And_Shop_Contract.md).
R13/R14, R10.6, платежи, покупки, рекламный SDK и новые ассеты не реализованы.

## Состояние и API

Пути ниже относительно `Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts/`.

| Владелец / API | Назначение |
|---|---|
| `Application/AccountRewards`, `AccountState.Rewards` | checked nonnegative Int64 balance, 4 счетчика, последние оплаченные числовые пороги, текущий UTC-период и claims |
| `AccountRewards.Credit/Debit` | Точная проверка суммы/переполнения/остатка; возвращают новое целое, не пишут состояние. Будущая покупка R13 обязана менять кошелек и право в одном draft/ExecutePersisted |
| `GameSession.ReadRewards()` | Копия состояния; внутри неопределенного checkpoint может быть tentative, для UI не использовать |
| `GameRoot.ReadConfirmedRewards()` | Копия последнего подтвержденного сохранением состояния; только она подключена к UI |
| `RewardTimeCommand`, `ExecutePersisted` | Единый снимок периода, минут, активного дня, всех порогов, баланса и daily claim |
| `RewardTime` | HTTPS-привязка UTC к монотонному времени, поколение запроса, RTT, противоречия и неоднозначная полночь |
| `Presentation/RewardsRuntime` | Stopwatch, lifecycle, сохранение интервалов, асинхронная проверка/claim, ошибка записи и повтор |
| `Infrastructure/PublicHttpsTime` | Реальный UnityWebRequest с обычной TLS-проверкой; не использует часы устройства для выдачи |
| `Presentation/UI/RewardsPanel`, `IRewardsScreenPort` | Кнопка на Герое, Ежедневные/Достижения, две кнопки claim, RU/EN, подтвержденный баланс без double/GameNumber |

Ресет вызывает начисление по **payout > 0**, до замены run. Босс начисляется в награжденном ResolveEncounterClear. Коллекции учитываются после изменения collectionClaims, включая Claim All.
Собственный эффект, RNG, claims и награды остаются в общем draft. Переполнение не публикует его. Для боя сохраняется R10.4 pending-checkpoint gate; подтвержденная проекция наград не показывает tentative баланс.

## Версии и переход

- **Schema4 / Rules2 / Numeric2 / RNG1**, контейнер JSON v1. Меняется сохраняемая структура; прежние формулы, числовое ядро, RNG и collection rules не меняются.
- `RewardsSaveCompatibility` принимает только Schema3/Rules2/Numeric2/RNG1 с тем же content/hash и CollectionRules2. Сначала полностью валидирует старый DTO через его исходную схему.
- CollectionTiers = сумма полученных tiers, пороги выплачиваются сразу: 6 → 60. Reset/boss история = 0: CompletedRunCount включает нулевые выплаты, DefeatedBosses — множество этапов, не число разных run.
- Если в текущем run уже завершен boss stage, BossRunId устанавливается в текущий run без исторического +1. CollectionClaims остаются постоянной границей ранее полученных tiers.
- Старые онлайн-дни/дейли не восстанавливаются. Начальный кошелек = 0 до доказуемой ретровыплаты; `initialized` и Schema4 — постоянная отметка перехода.
- Codec помечает преобразованный GameState как RequiresVerifiedMigration. `SaveCoordinator.RestoreOrThrow` публикует новый снимок через прежний CommitVerified **до возврата/активации**; повторный старт уже читает Schema4.
- Используются те же три проверенных поколения. Нет второго файла кошелька. Ошибки и неподдерживаемые версии не создают новый профиль поверх старого. Numeric1/Rules1 не поддерживаются.

## Компактные источники и однократность

Префикс всех ключей — profileId единственного snapshot; строки ниже — семантические IDs из контракта, физически хранятся фиксированными полями.

| Источник | Постоянная защита |
|---|---|
| `runId/reset.settlement` | ConfirmReset требует текущий run; завершенный run закрывается атомарно. LastReset хранит receipt; старый source не становится текущим после eviction operationId |
| `runId/boss.first_rewarded` | BossRunId текущего учтенного run + существующие encounterRewardClaimed/completedStages; другой босс того же run не дает +1 |
| `collectionId/tier` | Существующий монотонный CollectionClaims; CollectionTiers сверяется с их суммой при загрузке |
| `YYYY-MM-DD/daily.login`, `daily.active15`, `active15.completed` | Period не откатывается, отдельные LoginClaimed/ActiveClaimed/ActiveCompleted; истекший день не открывается |
| `achievement.resets_positive/boss_runs/active_days/collection_tiers + threshold` | PaidResets/PaidBosses/PaidDays/PaidCollections содержат **значение порога**, не индекс; все пересеченные пороги оплачены одним draft |
| Интервалы активности | ActivityThroughUtcTicks отсекает уже учтенный диапазон; повтор команды с другим operationId не прибавляет минуты |

После 1024 операций защита сохраняется: recentOperationIds — дополнительный guard, не источник наград. Нет растущего списка тиков/дней. Намеренный откат всех локальных поколений остается вне локальной гарантии R10.4.

## Время и lifecycle

- При запуске нет доверенной привязки: ранее записанные минуты видны, новые до HTTPS не начисляются. Проверка при старте, раз в 30 минут, после потери непрерывности, и **каждый claim делает отдельный новый запрос**, как повторно подтвердил владелец.
- После привязки сеть может пропасть: UTC идет по Stopwatch, интервалы делятся на UTC-полуночи, старые незавершенные минуты/дейли истекают. Активный день считается при durable 900 сек без claim.
- Фокус, OS pause и `SetAdvertisementActive(bool)` независимо исключают время. Меню/попапы не исключаются и не управляют боевой паузой. Рекламного SDK нет.
- Сохранение каждые 30 сек, на границе дня, на 900 сек и lifecycle-переходе. UI показывает сохраненный прогресс, поэтому таймер обновляется порциями.
- OS pause и необъяснимый foreground gap >5 сек считаются потерей доказанной непрерывности: неизвестный интервал не начисляется, требуется HTTPS. Это консервативная политика, возможна потеря активности при длительном зависании main thread.
- При корректном HTTPS resync уже записанные минуты не пересчитываются; нижняя UTC-граница не двигается назад, поправка UTC не превращается в активность. Известное монотонное время записи предыдущего интервала учитывается отдельно от поправки. Проекция впереди верхней границы свежего ответа считается противоречием.
- Противоречие с последним HTTPS или принятым днем останавливает новые таймерные начисления, не бой/нетаймерные достижения. Неоднозначная полночь запускает до двух свежих проверок, затем ручной повтор без claim.
- Ошибка записи удерживает незаписанный интервал для повтора и приостанавливает добавление новых минут. Хвост не гарантирован при закрытии/отказе storage. Неопределенный commit использует прежний RecoveryRequired/reload, не слепой повтор.

## Публичный endpoint и настройка

Владелец заменил собственный сервис публичным API. Деплой/хостинг/аккаунт не нужны.
Default: `https://timeapi.io/api/time/current/zone?timeZone=UTC`. `RewardsRuntime.endpoint` сериализуем: можно добавить компонент на GameRoot и задать URL в Inspector; при отсутствии компонента GameRoot добавляет его с этим реальным адресом.
При смене провайдера нужен соответствующий JSON-парсер и повтор live-проверки, одной замены несовместимого URL недостаточно.
Настройка не содержит секретов. Проверяются HTTPS, отсутствие redirect, UTC timeZone, HTTP Date против body (≤2 сек), cache Age/HIT, размер ответа, timeout/RTT ≤10 сек и одноразовый ID запроса.
Уникальный query + no-cache/no-store и конкретный объект запроса предотвращают обычное повторное использование cache/callback. Публичный API не эхо-подписывает nonce; это не серверный anti-cheat/ledger.
[FAQ провайдера](https://timeapi.io/home/faqs) подтверждает текущую бесплатность; опубликованную гарантию SLA/бессрочности/числовой квоты не заявляем. Доступность из сетей целевых устройств проверяет владелец.

## Проверки и границы

Runner: `Tools/Codex/Run-R12Checks.ps1`; 8 фильтров: R12RewardsTests (52), R12RewardsPersistenceTests (14), R12RewardsUiTests (2), R104PersistenceTests (48), R103RewardTests (3), ResetConfirmationTests (40), CollectionsIntegrationTests (32), R12LiveTimeTests (1). Итого **192/192**, failures/skipped 0; compile 0 errors / 0 warnings. Live-класс запускается явно через `-Classes R12LiveTimeTests`, не входит в default offline-набор.
Последний итог, UTC, commit и SHA256: [сводка по классам](../UI/Verification/R12-Final.json), [история evidence](../UI/Verification/R12-Baseline.json), [уникальные результаты](../UI/Verification/R12-Baseline-Latest.json), [компиляция](../UI/Verification/R12-Compilation.json).
Реальный TimeAPI.io проверен через curl и через Unity EditMode адаптер (два последовательных свежих HTTPS-ответа). Подключение сервиса больше не незакрытая инфраструктурная зависимость.
Проверки сохранений используют fixtures и временные `ibm-r12-*` каталоги; пользовательский persistentDataPath не читался/не менялся. В evidence сохранены ранние неуспехи, они не считаются дополнительными тестами.
Play Mode, native UI automation, полный suite, build, IL2CPP, device, боты и performance не запускались. R10.6 и ограничение 38,42 мс остаются открытыми.
Владелец проверяет RU/EN и размеры окна, реальный фокус/сон/15 минут/перезапуск и сеть на целевых устройствах; это не заменено EditMode.
