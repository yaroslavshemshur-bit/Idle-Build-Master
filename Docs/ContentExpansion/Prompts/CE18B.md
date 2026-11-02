# Задание исполнителю — CE18B

Выполнять только после явной выдачи управляющим чатом. Эта карточка не разрешает начать остальные задачи.

Работай в полном Git-репозитории Idle-Build-Master. Прочитай актуальные AGENTS.md, Docs/Правки/Reports/FINAL_First_Iteration.md и Docs/ContentExpansion/Management.md, затем предметные источники ниже. При расхождении архивного снимка с принятым dev сообщи управляющему; старые архивы поверх проекта не распаковывай. R21 уже принят, R23 отменён.

Перед правками зафиксируй branch/base/head и git status. База — принятый dev на момент выдачи, включающий принятые зависимости. Исходный снимок v2: `11988248a2277793c9410d33538fb019e11ea5c9`. При отсутствующей зависимости останови зависимую работу и верни точный блокер. Не меняй геймдизайн, коэффициенты, цены или правила сохранений догадкой.

## CE18B — Проверка интеграции экранов и локализации

Фаза: D. Зависимости: CE18A, CE16. Статус: ACCEPTED.

Ветка: `feature/content-ce18b`. Отчёт: `Docs/ContentExpansion/Reports/CE18B.md`.

**Цель и объём.** Проверить ссылки presentation, RU/EN и маршруты команд после CE16. Ручная визуальная/игровая приёмка остаётся отдельной.

**Предметные источники.**

- `Docs/UI/00_UI_UX_Specification.md`
- `Docs/Technical/R16_R17_Implementation_Baseline.md`
- `Docs/Technical/R18_Combat_Motion.md`
- `Docs/Technical/R21_Shop_Visuals.md`
- `Docs/ContentExpansion/Reports/CE05_Review.md`

**ID / сущности.** 4 locations/40+4 stages; P001–P025; I001–I004; C001–C008; 16 Reset upgrade IDs; Schema6/Rules3/Numeric2/RNG1

**Файлы и выходные материалы.**

- `Tests/EditMode (scope only)`
- `Tools/Bots check/single-seed deterministic cases`
- `No production player saves`

**Порядок работы.**

1. Проверить все новые content→presentation IDs, sprites, RU/EN keys и сериализованные prefab references; отсутствие неправильных fallback и потерянных .meta.
2. Провести scoped EditMode проверки presenters/commands/stale contexts, сохранности R17/R18/R21 и непрерывного боя по действующим контрактам.
3. Если CE16 изменил механику/сохранения, повторить затронутую часть CE18A; не считать ранний результат достаточным после новых изменений.
4. Составить чек-лист владельцу для Safe Area, двух соотношений экрана, прокрутки, длинных подписей и новых противников. Указать NOT_RUN для невыполненных ручных проверок.
5. Закрыть известный baseline-отказ ResetConfirmationTests.PreparationKeepsCombatNavigationAndCommandsRunningWithoutChangingTimescale: HeroScreenPresenter.worldCamera не назначена. Воспроизвести и проверить production wiring/test fixture, исправить причину и повторить затронутый набор; не скрывать исключение или исключать case. Evidence CE05/CE05_Review не является успешной UI-приёмкой.

**Арт.** Visual owner check separate; may reuse art checklist CE15.

**Локализация.** RU/EN coverage tests and portrait fallback readability.

**Сохранения.** Никаких новых правил сохранений. Повторить затронутые CE18A при изменении источников.

**Проверки.** Адресные EditMode и статические проверки bindings/localization; без запуска Play/native/device автоматизации.

**Критерии приёмки.** Автоматические проверки интеграции пройдены, ручные статусы отражены отдельно. Не означает финальную визуальную или релизную приёмку.

**Порядок исполнения.** Автономная волна 2026-11-02: независимые владельцы файлов; Git/Unity runner сериализует управляющий. См. Management.md и Autonomous_Decisions.md.

**Примечания.** Пути Scripts/, Content/, Resources/, Tests/ относятся к Assets/Project/ Unity-проекта; проверить фактическое расположение до правок. Шаблон имени файла не доказывает его существование. Сведения об отсутствующих файлах вернуть управляющему. Baseline05367b4 accepted with264/264 presentation checks; later CE22 actual Play found background mapping defect A10. Fix/recheck pending in CE22; this status is not final visual/build acceptance.


## Сдача управляющему

Остановись на границе этой задачи. Сдай feature commit/head/base, git status и один отчёт по указанному пути: проблема/результат, изменённые файлы, ссылки на источники, точные команды проверок, passed/failed/NOT_RUN и оставшиеся ограничения. Для кода укажи проверенный commit/tree и source/data hashes; при изменениях после теста повтори затронутые проверки. Не выдавай подготовленную фикстуру за выполненный тест.

Не сливай в dev и не начинай следующую задачу: приёмку/интеграцию делает управляющий. Play Mode, native UI/device и массовые кампании не запускать вне явно выданной области и действующих разрешений AGENTS.md. Исторические результаты не считать новой проверкой.
