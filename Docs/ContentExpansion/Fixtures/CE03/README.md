# CE03 — world 02–04 data-fixtures

Авторитетные источники: [Locations](../../../Content/Locations_02_04.md), [ledger](../../../Content/World_01_04_Ledger.json), [неизменённый generator](../../../Content/Tools/world_baseline.mjs), [World](../../../GameDesign/06_World_and_First_Version.md). Это воспроизводимые staging inputs, не публикация runtime каталога и не доказательство проходимости.

## Пакеты и окна интеграции

| Потребитель после отдельной выдачи | Fixture | Ordinary stages / profiles / actors | Boss |
|---|---|---:|---|
| CE09 | [location-02.json](location-02.json) | 10 / 100 / 240 | Quarry Overseer, D140 |
| CE10 | [location-03.json](location-03.json) | 10 / 100 / 310 | Raider Captain, D210 |
| CE11 | [location-04.json](location-04.json) | 10 / 100 / 360 | Citadel Warden, D280 |

Каждый пакет содержит location/stages/encounters/enemies/bossCycles, boss metadata, profiles, runtime milestones + separate Progress rewards, ID manifest, navigation, 3×(1 location +5 role +1 boss) labels RU/EN и art source/theme. Всего 30 ordinary +3 boss stages, 300 ordinary profiles, 910 ordinary enemy definitions +3 bosses. Эти определения — authored actor records; runtime InstanceId выделяет allocator, это не фиксированные номера живых актёров.

[Индекс](index.json) фиксирует источники/SHA256 и counts; [baseline-01](baseline-01.json) — read-only inventory всех существующих ID и 100 mappings ledger→Location01 runtime; [comparison-01](comparison-01.json) — композиции/depth/count/boss diff относительно 01. Существующие IDs не переименовываются, данные 01 не регенерируются.

Окна: CE03 передаёт эти fixtures; затем отдельно назначенные CE09 → CE10 → CE11 готовят свои проверенные полные staging-пакеты и коммиты. Управляющий принимает/интегрирует их последовательно. Только CE12 изменяет общий GameContent.asset, добавляет final graph/hash/stamp и проверяет совместную сборку. CE03 не выдаёт задания CE09–CE11 и не начинает их. CE14 получает labels из `labels`, CE15 — ссылки на themes/reuse из `art`; готовые фоны не назначены. Пять будущих фоновых концептов не становятся новыми локациями этой цепочки.

## Воспроизведение

Из корня репозитория, Node.js со встроенным `node:test` (проверено v24.17.0), без npm/dependencies:

```powershell
node Tools/ContentExpansion/world_fixtures.mjs --write
node Tools/ContentExpansion/world_fixtures.mjs --check
node --test Tools/ContentExpansion/world_fixtures.test.mjs
```

`--write` пишет только шесть generated JSON в этой папке. README не генерируется. `--check` сравнивает все fixture bytes с вновь построенными данными без записи. Оба режима запускают точную копию исходного world_baseline.mjs в отдельной временной директории, проверяют ledger JSON и SHA256/byte parity (canonical LF при CRLF checkout), затем удаляют только созданную/проверенную temp directory. Исходный ledger не перезаписывается. Встроенные 1247 checks генератора — отдельный структурный результат, не 1247 симуляций и не дополнительные node:test cases.

## Формат и числовая точность

`IBM.CE03.WorldFixture.v1` — промежуточное представление, его нельзя напрямую передать JsonUtility как полный GameContentAsset. Enum milestone kinds записаны именами. Metadata/source/role/compression/farm/navigation/labels/art не являются дополнительными полями Unity authoring schema. Из формул не добавлено ничего к Economy/Reset/Shop.

Новые primary/EXP значения берутся из ledger без округления к шести знакам. `AuthoredNumber {coefficient,exponent}` получает shortest roundtripping decimal JS binary64 числа, оба поля — строки, trailing zero coefficients нормализуются. Это сохраняет числовое значение исходного ledger при обратном чтении Number, не обещает равенства всех дальнейших операций с double и GameNumber. В CE09–CE12 вычислять derived stats настоящим CombatStatResolver с действующим compiled BalanceCatalog. Не использовать приблизительные display-only Boss stats из Markdown.

Ledger содержит обычные binary64 особенности: например, D140 Progress factor записан `1.1400000000000001`. Fixture сохраняет это исходное значение буквально в `progressRewards`; не выдаёт его за новую игровую калибровку. Утверждённая формула permanent factor остаётся World `1 + 0.01*t`, runtime интеграция существующих Progress rewards относится к CE12/CE13. Независимый oracle проверяет формулы с допуском 32×Number.EPSILON относительно величины; точная fixture↔ledger parity проверяется отдельно без допуска.

Location01 source asset уже содержит primary, округлённые до 1e-6. Максимальная обнаруженная разница с полным ledger — 4.98840734053374e-7; EXP — 9.094947017729282e-13. Они записаны в baseline inventory; CE03 не исправляет и не распространяет это округление на новые данные.

## Сопоставление полей и источники

| Fixture поля | Источник / mapping в authoring или дальнейшем owner |
|---|---|
| location.id | ledger locations[].id; существующий location-01 не меняется |
| location.stageIds/progressUnits/progressStageCount | World 10 ordinary +1 boss, P=0..100; LocationRecord, 100/10 |
| stages.id/locationId/encounterIds | explicit location prefix + authored stage 01..10, затем `.boss`; StageRecord |
| stages.baseRequiredEncounters/isBossStage | 10 source profiles /1 mandatory boss; StageRecord |
| encounters.id / sourceProfileId | `location-XX.encounter-P` с P=001..100 из ledger progress; boss `.boss-encounter`; ledger design profile ID сохраняется отдельной ссылкой |
| encounters.enemyIds/expBudget | ledger ordered enemies / baseExp=L²; EncounterRecord. EXP один на battle, `/N` только per-enemy accounting metadata |
| profiles.sourceSlot/progress/sourceDepth/itemLevel | ledger profile, slot=P−10*(stage−1), P=10*(s−1)+j, L formula, floor(L); source traces/reward item inputs |
| enemies.id | `location-XX.slot-P.role-targetOrder`: P и targetOrder — авторские ключи, не индекс массива сохранения; B/F/A/S/E→basic/fast/armored/swarm/elite-armored |
| enemies.strength/vitality/agility/dexterity | ledger profile.enemies[].stats[0..3], AuthoredNumber без UI rounding; EnemyRecord.usePrimaryAttributes=true |
| enemies.distanceFromHero | ledger targetOrder, near→far 1..N; EnemyRecord.distanceFromHero |
| enemies.stunDurationMultiplier | ordinary=1 (обычная длительность), Boss ledger .2; EnemyRecord |
| enemies.behaviorId | ordinary=null, boss→cycle.id; EnemyRecord. Source role — metadata, а не новая power/status/tag policy |
| EnemyRecord maxHp/minDamage/maxDamage/attackIntervalSeconds | **не заполнены CE03**: это обязательные fallback поля schema даже при usePrimaryAttributes. CE09–CE12 получают их через существующие resolver/CombatMath, без копии формул в JS и без выдуманных placeholder stats. `tags`/presentation binding также относятся к поставщикам пакетов |
| bossCycles normal/exposed seconds, hits, Block multipliers | ledger boss.normal/exposed/hits/fortify/exposedBlock; Normal Block=1; BossCycleRecord, отдельные phase IDs `.boss.normal/fortify/exposed` |
| boss IDs | boss stage `.boss`, encounter `.boss-encounter`, enemy `quarry-overseer`/`raider-captain`/`citadel-warden` с location prefix; cycle `<boss-name>-cycle` с тем же prefix |
| runtime milestones | ledger powerUnlock→UnlockPower, powerChoice→PowerChoice; World terminal P100→BossAccess. IDs `unlock-Pxxx`, `choice-depth-D`, `boss-access` с prefix. `rewardId`/fixedOfferOptionIds сохраняют semantics |
| progressRewards | все 21 исходных ledger progressReward D80…280 с depth/progress/tier/expFactor; отдельно от enum, который имеет только UnlockPower/PowerChoice/GearDropsBegin/BossAccess. Никакого несуществующего enum ordinal не введено |
| compressionCases/farmEncounterId | Locations compression/repeat farming; ceil(10*i/R), R=1…10; farm slot10; source references на реальные encounter IDs |
| proceduralChance/namedChance/namedItemId | Locations loot/Stage8; .2 ordinary, .35 Elite Stage8, независимый .05 named; I002/3/4→quarry-sigil/scout-charm/warden-heart. Полные RewardRollRecord/loot tables/item effects — CE09–CE12, здесь только исходные hints |
| boss reward flags/itemLevel/baseExp | Locations boss table: 100% procedural, D, D², once per run; C003 только Chieftain, поэтому bosses2–4 не начисляют C003 |
| navigation / permanent gate / terminal boundary | World access chain; requires previous Boss **current run**, permanent discovery не обходит; Boss2→Compression+L03, Boss3→Overkill+L04, Boss4→four amps и остановка Auto Push без пятой destination. Это спецификация к последующей интеграции, не выполнение переходов |
| labels/art | Locations working titles, local role table, boss table и scope/reuse; не утверждённая финальная localization key/asset publication |

Каждая profile/enemy/encounter/stage/boss запись содержит source reference `Docs/Content/World_01_04_Ledger.json#/…`; `idManifest` даёт kind/id/source для всех новых reserved IDs. `index.sourceHashes` закрепляет документы, ledger, generator, authoring asset/schema по UTF8/LF canonical SHA256; baseline.assetSha256 использует ту же нормализацию. Physical input SHA256 фиксируется отдельно в evidence. Scoped .gitattributes удерживает generated JSON в LF, поэтому --check воспроизводим при Windows core.autocrlf=true. Stable source IDs не выводятся из позиции будущего каталога; JSON pointers указывают положение только в неизменном source ledger. Ссылки на P011–P013 и named items остаются external dependencies, определения не дублируются здесь.

## Семантические границы

Stage8 E не получает Boss phases. Каждый Boss начинает Normal, Fortify counter reset, breaking hit использует прежний Block; normal/exposed multipliers заменяют phase factor, не складываются. Утверждённый counter/direct-hit eligibility остаётся в действующем runtime. Boss clear, terminal ordinary depth credit, once-ever permanent access и once-per-run payout — разные факты.

После ordinary Stage10 можно пересечь terminal depth milestone и BossAccess, но это не defeatedBosses. Location03 требует Boss2 текущего забега, Location04 — Boss3; offline и Overkill Boss не закрывают. После Boss4 Auto Push останавливается с сохранённым completed Boss state, доступны farm/reset, новой destination нет. Compression не начисляет skipped EXP/loot/Collection credit; milestones проверяются по crossed P. Offline source10 доступен только для завершённой доступной ordinary stage и не создаёт виртуальные combat achievements.

Проверки здесь — воспроизводимость, числовая/структурная parity, source refs и declarative gates. Реальный compiler, полные reward records, live navigation/Boss/Progress reward commands, persistence новой поставки, UI/assets и баланс не проверялись CE03. Play/native/device/массовые боты не запускались.
