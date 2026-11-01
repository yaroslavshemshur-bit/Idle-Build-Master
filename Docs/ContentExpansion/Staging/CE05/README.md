# CE05 — P011–P013 staging

Согласованные источники: [Powers](../../../Content/Powers.md#p011--dragon-breath), [Locations milestones](../../../Content/Locations_02_04.md#milestones-and-power-access), [World](../../../GameDesign/06_World_and_First_Version.md#world-navigation-and-milestones), принятые [CE04 API](../../Contracts/Effect_Implementation.md) и [CE03 world fixture](../../Fixtures/CE03/location-02.json). Сборка общего GameContent.asset — только CE12.

| Fragment | Runtime effect ID | Exact effect | Открытие |
|---|---|---|---|
| [P011.json](P011.json) | P011.bypass | OnAttack / IgnoreBlock / HitTarget / Authored; magnitude .7, probability .5 | location-02.unlock-P011, P14 / D80 |
| [P012.json](P012.json) | P012.redirect | OnIncomingAttack / RedirectAttack / IncomingSource / Authored; probability .3 | location-02.unlock-P012, P28 / D90 |
| [P013.json](P013.json) | P013.str | OnHitTaken / ModifyStat / Hero / Authored; Strength Multiplier 1.1, probability 1, duration 5s | location-02.unlock-P013, P43 / D100 |

P012 EXP×10 — отдельный PowerExpModifierRecord, не ModifyReward и не эффект, исполняемый при чтении/открытии. P011 делает bypass draw до hit/damage resolution через принятый OnAttack handler CE04; краткая OnHit-пометка старой Powers-таблицы не меняет этот принятый API. Child effects пусты, cooldown=0. P013 source=hero/owner=hero; каждое eligible incoming hit создаёт отдельный stacks=1 instance с самостоятельным expiry, без proc draw, refresh, cap или нормализации против групп. Derived STR→Block/MaxDamage используют общий resolver, без пересчёта прошлого damage.

## Передача CE12/CE14

Каждый JSON содержит `sourceContract/section/contentId/effects/power/powerExpModifiers` по CE04, дополнительно:

- `balanceParameters`: existing-format weight `power.offer.weight.Pxxx=1`, утверждённый общий equal-weight offer rule Powers.md; перенос в итоговый tuning делает интегратор. Производственный BalanceTuning.asset не менялся.
- `unlock`: точная копия соответствующего CE03 milestone, source location/depth и metadata `grantsOwnership=false`, `mutatesExistingOffer=false`. Location02 milestone уже существует в world staging — **не добавлять повторно** при сборке CE12.
- `localization.ru/en`: полные имена и descriptions для CE14. RU имена сохранены из существующих preview names, тексты полных механик подготовлены здесь; production RU/EN catalogs/presentation не изменены. Арт/иконки — CE15, уровни/редкость не введены.

Enum fields в staging — имена, AuthoredNumber coefficient/exponent — строки. Это промежуточный формат, не production loader. Новые IDs не дублируют другой Power/Collection. CE12 переносит effects, powers, EXP record и weights, связывает существующие world milestones и компилирует единую поставку. Test-only bridge `Assets/Project/Tests/EditMode/CE05Fixture.cs` читает **эти JSON и принятый CE03 JSON**, переводит enum names и компилирует настоящий GameContentAsset. Не поддерживать второй hand-authored набор эффектов вместо fragments.

Для isolated compiler fixture дополнена только memory copy production catalog: принятая CE04 ordinal correction P005/P007, P011–P013, 100 source encounters/241 enemies + cycle Location02. EnemyRecord fallback derived fields вычислены существующими CombatMath/CombatStatResolver из CE03 primary, без копии игровых формул. Loot и Progress EXP reward integration нового мира не реализуются тестовым bridge. Compiled fixture hash — evidence, не production expansion hash.

## Compression и открытия

Проверки CE05 обнаружили задержку unlock в прежнем дробном projection: при R=3 первый clear Stage2 сражается с source slot4/P14, но дробный progress=13⅓ не пересекал authored P14. Это противоречит CE03 source selection и World credited SourceDepth. Аналогично могли расходиться фактически сражённый source и HighestResetDepth.

Исправление ограничено mapping завершённого clear в source coordinates:

- GameSession для полного набора source profiles передаёт прежний и текущий выбранные slots из существующего StageTraversal.SourceIndex в LocationProgression.CrossedSourceSlots.
- Новый range crossing включает все milestones между фактически выбранными slots и сохраняет сортировку progress → unlock-before-choice → ID.
- ResetProgress.Credit использует тот же выбранный source slot перед прежней формулой SourceDepth/floor. Коэффициенты, сами формулы, EXP/loot, snapshot R и RNG не изменены.
- Прежний public Crossed API и shared-profile synthetic stages сохраняют fractional progression. При R=10 coordinates идентичны прежним; тестируются ранние milestones и reset regressions.

Открытие добавляет только Account.UnlockedPowers. Run.OwnedPowers меняет только валидный ChoosePowerCommand либо выбранный carry при ConfirmReset. Existing offer/active milestone/Offers RNG не меняются при новом unlock или save/load. Следующий offer использует новые eligibility, без повторного milestone credit. Повторный clear receipt/choice operation не начисляет второй раз.

## Evidence boundary

Тесты проводят реальные compiler, policies, CombatTimeline, CatalogEncounterFactory, GameSession.ResolveEncounterClear/GenerateNextPowerOffer/ChoosePowerCommand/ConfirmReset и Schema7 codec roundtrip. Для unlock cases подаются явные завершённые combat inputs; это тест команды/данных, **не кампании и не доказательство достижимости D100**. Независимые incoming actor clocks/seed selection ограничены fixture; цифры combat content не тюнингуются.

Команды и окончательные результаты — [Reports/CE05.md](../../Reports/CE05.md). GameContent.asset, source CE03 fixtures/ledger, legacy migration, production stamps/strict binding, UI integration, Play/native/device и боты не входят в эту поставку.
