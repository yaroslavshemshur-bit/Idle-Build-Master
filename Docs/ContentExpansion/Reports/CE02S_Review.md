# CE02S — управляющая приёмка

**ACCEPTED**: feature `e6f38b23ccfe251b3a64c0104c3046d6b3af4116`, база `7dafb73fd08fbb8a91917a4cd946d9081e8b381c`. Merge --no-ff `78d25ea76f004988126d681804a2c1d898960fc4` без конфликтов; полный merge tree совпал с проверенным feature.

Контракт соответствует Save_Scope: нет old→new migration, переноса тестового прогресса или ретроспективных открытий. Сохраняются new-version roundtrip, state/rights/RNG, strict несовместимость без удаления/подмены, verified publication, три поколения и recovery. Наличие старых R12–R14 классов не превращается в обязательство расширять их.

Приняты целевые Schema7 / Rules4 / Numeric2 / RNG1, contentVersion `content-expansion-v1`, CollectionRules2 и прежний JSON envelope. Это решение контракта, не заявление о текущих runtime constants. CE04 реализует model/DTO/validators/hash discriminators и safe points; CE12 подключает итоговый каталог, полный stamp и strict codec binding. Увеличение schema без дополнительных payload-полей допустимо как явная граница нового набора validators/семантики. Новые persistent partial-action payloads этим контрактом не разрешены.

Проверено статически:

- Все восемь SHA256 исходников в отчёте совпали с повторным вычислением; все Markdown-ссылки контракта существуют; S01–S16 присутствуют ровно по одному разу в таблице.
- Прочитаны SaveCoordinator.Select/SaveSnapshot/RestoreOrThrow, FileSaveStore.CommitVerified/Verify/Generations/PrepareDevelopmentSchema и production GameRoot binding. Классификация несовместимости/повреждения, mixed profiles, read errors, publication ambiguity и rotation согласуется с действующими портами. Новый strict binding/validators явно отнесён к реализации, не объявлен готовым.
- `git diff --check 7dafb73 e6f38b2` прошёл; diff Unity-проекта пуст. До merge дерево чистое. Посторонних файлов для checkpoint нет.

NOT_RUN: Unity/compile/EditMode/Play/device, фактические S01–S16, реальные файловые roundtrip/fault tests и runtime hash. Документальная проверка не заменяет CE04/CE12/CE18A evidence. Следующая выданная задача — только CE04; CE03 и другие задачи не выдаются автоматически.
