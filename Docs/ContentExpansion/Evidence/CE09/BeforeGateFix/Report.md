# CE09 — Location02 Iron Quarry staging / gate blocker

2026-11-02. Выполнялась только CE09 в подготовленной `feature/content-ce09`. Входной HEAD/base **94b06236daeaa6eff9bfb099aaa5eed8b60f3d14**, ветка верная, git status --short пуст. Ветка не пересоздавалась. Прочитаны актуальные AGENTS/CE09, Management/Plan/Tracker/FINAL_First_Iteration, ownership и профильные CE03/CE05/CE08 handoffs.

**Статус: staging подготовлен, CE09 не закрыта по критерию межлокационных gates.** Реальные positive gate tests дают **0/2** после Boss1/Boss2 clear. Общий runtime не расширялся: исходный prompt прямо требует отдельного согласования. Владельцу представлен конкретный запрос на узкий GameSession gate/Auto Push fix; на момент этой сдачи разрешение не получено. Нет заявления ready/accepted для полного runtime доступа.

Проверенный source commit **566e12cb02e51a4d43f5b55438d2f7d459b683b6**, tree **7778c359672c8d311266351a24b072df93fe2fc5**. Финальный HEAD — следующий commit с отчётом/evidence, source/data после проверок не менялись. На сдаче git status --short пуст. Merge/push/CE10 не выполнялись.

## Готовая часть

[Staging/CE09/Location02.json](../Staging/CE09/Location02.json) и [README](../Staging/CE09/README.md) формируют полный **reference-composed** пакет Location02: принятые Location/10 ordinary stages/100 source profiles/240 ordinary actors + Quarry Overseer из CE03, milestones/Power definitions CE05, I002/Stage8 rewards CE08. Source IDs, precision, actor near→far ordering, role B/F/A/S/E и коэффициенты не переписывались во вторую gold-копию.

Добавлены 90 ordinary reward profiles с procedural .20 и boss profile с guaranteed procedural Rare/Epic/Legendary/Godlike 60/30/9/1, ItemLevel140. Десять Stage8 profiles .35/.05 импортируются **один раз** из CE08 I002, без дублей. Итого 101 reward profile для 101 source encounter. Обычный ItemLevel=floor(принятого sourceDepth), EXP — один ledger L² budget на encounter, metadata EXP/N на actor сохранена. Base rewards/slots/rarity/affix rules не перекалиброваны.

RU/EN labels и art index берутся из CE03: location, пять quarry roles, boss; 240 actor→role bindings, theme/reuse, стабильные asset keys. Null asset paths означают поставку CE15/binding CE16, без назначения выдуманных картинок или фонов. Progress EXP D80–140 и navigation/current-run requirements передаются ссылками на CE03 metadata; production Progress/account binding остаётся CE12/CE13.

`Tools/ContentExpansion/ce09_package.py` воспроизводит только CE09 package; --check сравнивает canonical LF bytes. Шесть независимых Python unittest проверяют source/ledger exact parity, 100/240 counts, primary values, role/order, per-enemy EXP metadata, 101 unique reward coverage, source floors, boss values/cycle, milestones, all R=1…10 compression endpoints и RU/EN/art index. Ledger/generator/принятые fixtures не регенерировались и не менялись.

## Настоящий compiler / fallback / runtime evidence

`CE09Fixture` разрешает package references поверх принятого CE05 memory bridge и вызывает настоящий GameContentAsset.Compile. Все EnemyRecord fallback MaxHP/MinDamage/MaxDamage/attackIntervalSeconds рассчитаны настоящими CombatMath.Baseline/CombatStatResolver и CombatMath.AttackInterval с compiled BalanceCatalog. Ни Python копии combat formulas, ни display-only Boss stats не используются. Унаследованные P005/P007 corrections остаются только в memory, production asset не исправлен.

Производный [compiled-authoring.json](../Evidence/CE09/compiled-authoring.json) содержит готовые typed Location02 records: **11 stages /101 encounters /241 enemies /1 cycle /101 reward profiles**, включая точные fallback поля. Это review/CE12 export из проверенного compiler adapter, не ещё один редактируемый source. [compiled-fixture.json](../Evidence/CE09/compiled-fixture.json):

- MechanicalHash **34b286560585ba62892d982231ae81bc8663ce6f009712c46d074e5fdeb51f16**;
- BalanceHash **78370c76bba2defe98c8e78cc0e43fd58b24a705dfaacd2d164f3938cf2e9784**.

Это isolated CE05 + Location02/I002 catalog, не финальный 25-Power production expansion hash. Package не импортирует Location03/04 fixtures и не начинает CE10.

15 CE09ContentTests: полный staging/compiler linkage, 241 реальный fallback/primary resolver parity, exact boss inputs/stun.2/cycle/rewards, CE08 Stage8 import, все R=1…10 через реальные Prepare/BeginEncounter/ResolveEncounterClear на явно подготовленных completed-combat inputs. Для каждого из 550 выбранных ordinary clears проверены actual source slot/progress, соответствующий EXP без skipped rewards и умножения на N, exact reward-plan Loot RNG/items, floor ItemLevel, credited HighestResetDepth, unlock P011/P012/P013 при P14/P28/P43 без ownership, один D101 choice credit и endpoint source10. Checkpoint reload после стадий, repeat farm slot10 и duplicate clear no-op. Это транзакционные fixtures, не кампания или доказательство достижимости compression на первом проходе.

5 CE09BossTests: real timeline Normal6s→Fortify, 12 connected direct hits; breaking damage использует pre-break ×3 Block, следующий hit — ×.25 Exposed без нового damage multiplier; Exposed6s→Normal6s→новый Fortify с counter0. Miss/reflect/enemy self-hit не ломают segments, обычный direct counter ломает. Downed приостанавливает Boss phase clock и regen; strict Schema7 reload/continuation совпадает с uninterrupted state, без heal/restart Boss. Реальный boss clear выдаёт EXP19600 и один procedural ItemLevel140, C003 не меняется, reset points напрямую не начисляются. Compression становится постоянным account access без free level; after reset остаётся account access и исчезает current-run Boss2 clear. Повтор обработки clear не платит; явно подготовленный следующий run может получить следующий boss reward/instance.

## Блокер доступа — не скрыт expected-rejection тестом

Оба `CE09GateTests` ожидают **Applied**, получают **Rejected**, runner завершается с exit1:

1. `Location02EntryOpensAfterCurrentRunBoss1Clear`: реальный Boss1 clear не делает SelectStage(Location02.stage01) доступным.
2. `Boss2ClearOpensNextLocationBoundaryWitness`: реальный Boss2 clear не делает следующий endpoint доступным.

Причина проверена в неизменённом `GameSession.cs`: IsAccessible разрешает предшественника только через index>0 внутри той же Location. Первая стадия новой Location имеет index0. Auto Push в ResolveEncounterClear также выбирает только следующий элемент текущего Location.StageIds. В модели LocationRecord нет исполняемого previous-boss navigation field; метаданные CE03 сами handler не заменяют.

Второй case использует synthetic `fixture.ce09.next-*` endpoint Location03 с уже существующим Location01 enemy исключительно как access boundary witness. Это не CE10 data: обычный CE09 catalog/export/hash его не содержит, новые Raider Pass stats/stages/rewards не готовились.

Предложенное узкое исправление для отдельного разрешения: GameSession.IsAccessible проверяет предыдущий Boss в **Run.CompletedStages**, открывает первую стадию следующей Location после current-run clear; account discovery/DefeatedBosses не обходят gate, после reset он снова закрыт. Auto Push использует эту же границу, без нового боя/формул/коэффициентов или production wiring. До согласования shared runtime остаётся неизменным. Исходный отказ: [Initial-Gate-Checks](../Evidence/CE09/Initial-Gate-Checks.json); итоговый повтор на source commit: [CE09GateTests](../Evidence/CE09/CE09GateTests.json). Эти 2 failures не названы PASS и не исключены из default runner: полный default прогон fail-fast на gate классе.

## Команды и точные итоги

Из корня репозитория:

```powershell
python -B Tools/ContentExpansion/ce09_package.py --check
python -B -m unittest discover -s Tools/ContentExpansion -p ce09_package_test.py
unity recompile --project-path 'W:\Projects Ya\Idle Build Master\Idle-Build-Master\Unity Project [Idle build master]\IdleRPGBuildMaster' --json
& .\Tools\Codex\Run-CE09Checks.ps1 -Classes CE09ContentTests,CE09BossTests,CE05PowerTests,CE08ItemTests,CE08LootTests,ArchitectureTests,ResetUpgradeIntegrationTests
& .\Tools\Codex\Run-CE09Checks.ps1 -Classes CE09GateTests
git diff --check 94b06236daeaa6eff9bfb099aaa5eed8b60f3d14 HEAD
git status --short
```

Unity CLI Editor EditMode: run_tests exact IBM.Tests.EditMode.<class> filter, mode EditMode, include_explicit=false, async_tests=true; polling test_status до completed, exact filter/nonzero count/failed проверены. Все raw results в [Evidence/CE09](../Evidence/CE09), итоговые на указанном source commit.

| Итоговый class | Passed /total | Failed /skipped /inconclusive |
|---|---:|---:|
| CE09ContentTests | 15 /15 | 0 /0 /0 |
| CE09BossTests | 5 /5 | 0 /0 /0 |
| CE09GateTests | **0 /2** | **2 /0 /0** |
| CE05PowerTests | 42 /42 | 0 /0 /0 |
| CE08ItemTests | 15 /15 | 0 /0 /0 |
| CE08LootTests | 36 /36 | 0 /0 /0 |
| ArchitectureTests | 26 /26 | 0 /0 /0 |
| ResetUpgradeIntegrationTests | 76 /76 | 0 /0 /0 |
| **Уникальные EditMode cases** | **215 /217** | **2 /0 /0** |

Отдельно Python **6/6 PASS**, canonical package byte check PASS — [Python-Checks.json](../Evidence/CE09/Python-Checks.json). Повторы не суммируются. Компиляция исходников: completed, failed=false, compilationFailed=false, **0 errors /0 warnings**. Дополнительный final compile на source commit — up_to_date, compiling=false, failed=false, 0/0 — [Compilation.json](../Evidence/CE09/Compilation.json), не новый compile cycle.

[Source-Data-Manifest.json](../Evidence/CE09/Source-Data-Manifest.json) содержит base/source/tree, SHA256 **43** физических source/data/dependency файлов и **2** производных compiler artifacts. GameContent.asset SHA256 **e2293ff610a9e0fd6698b02e7fa567099ae040093da319e3a439580e2f44e10d**. Source diff — только новые CE09 файлы. Shared runtime, GameContent.asset/meta, balance/Resources, ledger, CE03 fixtures, CE05/CE08 staging и production wiring идентичны базе. Generated CE05/CE08 compiled-fixture evidence, переписанные regression tests по line endings, восстановлены из Git; проверенные исходники не менялись. Whitespace/protected diff проверки прошли.

**NOT_RUN / незавершено:** исправление межлокационных gates и его успешные positive/reset/discovery regressions до отдельного разрешения; production catalog/stamp/Progress EXP/access/presentation binding CE12–16; полный new-catalog save/file-fault/world suite, весь EditMode suite, UI/visual acceptance, Play Mode, native/device/performance и боты. Статус CE09 не повышался до принятого/полностью завершённого. P009 production selector/worldCamera не исправлялись. Никаких миграций, удалений/подмен профиля или hash обходов. Merge/push/CE10 не выполнялись.
