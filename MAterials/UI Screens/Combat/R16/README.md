# R16 — фоновые ассеты Green Fields

**Актуально: выбран Revision04/background.png.** Карта стиля и проверка 6 врагов/босса — в Revision04. Мастер новой версии ещё не подготовлен. `Final/`, Candidate и Checks ниже — история первоначальной сдачи, не использовать старый Final для интеграции. Полная актуализация: [контракт](../../../../Docs/UI/R16_Background_Assets.md).

## История первоначальной сдачи

Статус: **фон Б принят владельцем 2026-10-31**. Для интеграции использовать только `Final/location_01_green_fields_master_2560.png`; [Final/README.md](Final/README.md) содержит краткую передачу.

- `Variants/A_Open_Fields_source.png` — открытые поля, далёкий замок.
- `Variants/B_Meadow_Edge_source.png` — луг у края рощи, без замка.
- `Prompts/` — точные запросы встроенному imagegen. Оба используют `../R15/Approved_A_Hero_Centered.png` только как стиль и `../R15/Ground_Master_Mask.png` как геометрическое ограничение.
- `Checks/` — проверочные листы принятого фона; не кадры Unity.
- `Candidate/GreenFields_B_master_2560.png` — подготовленный мастер 2560×2560, равномерный Lanczos3 upscale исходника 1254×1254; RGB/sRGB с ICC, без alpha.
- `Candidate/Preparation.json` — происхождение, параметры и хеши.
- `Checks/B_Review_Six_Boss.png`, `B_All_Profiles.png`, `B_One_Death_Wide.png` — итоговые сравнительные листы кандидата.
- `Checks/B_Asset_Evidence.json` — 20 сочетаний, 40 листов, совпадение геометрии с R15, проверки покрытия/земли.
- `prepare_candidate.cjs` и `build_asset_proof.cjs` — воспроизводимая подготовка/проверка, без Unity. Запуск из корня через node, без установки зависимостей в проект.

Оба исходника в Variants остаются 1254×1254, RGB PNG/sRGB. Подготовленный мастер — увеличение, не нативная детализация 2560. Финальный PNG побайтно совпадает с проверенным кандидатом; Manifest в Final фиксирует приёмку и хеш. Вариант А не выбран и не предназначен для импорта.

Контракт: [R16_Background_Assets.md](../../../../Docs/UI/R16_Background_Assets.md).
