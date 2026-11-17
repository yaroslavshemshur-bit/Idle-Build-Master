from __future__ import annotations

import csv
import hashlib
import subprocess
import zipfile
from datetime import datetime
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
OUT = Path(__file__).resolve().parent
DOCS = ROOT / "Docs"

SCREENS = [
    ("01_combat_power_choice.png", "IterationNov/November07Corrections/PlayMode/clean.png", "Бой и выбор силы"),
    ("02_hero.png", "IterationNov/November06Evidence/PlayMode/hero.png", "Герой и характеристики"),
    ("03_equipment.png", "UI/Verification/Screenshots/Equipment-RU-1206.png", "Экипировка; более старый кадр"),
    ("04_new_item.png", "UI/Verification/Screenshots/Equipment-Swap-RU-1206.png", "Сравнение нового предмета; более старый кадр"),
    ("05_powers.png", "IterationNov/November06Evidence/PlayMode/powers.png", "Силы"),
    ("06_reset_upgrades.png", "IterationNov/November07Corrections/PlayMode/rp.png", "Улучшения за очки ресета"),
    ("07_reset_prepare.png", "IterationNov/November07Corrections/PlayMode/reset-prepare.png", "Подготовка ресета"),
    ("08_reset_result.png", "IterationNov/November07Corrections/PlayMode/reset-result.png", "Результат ресета"),
    ("09_world.png", "IterationNov/November07Corrections/PlayMode/world-ru.png", "Мир и этапы"),
    ("10_world_late_en.png", "IterationNov/November07Corrections/PlayMode/world-late-en.png", "Поздняя локация, EN"),
    ("11_collections.png", "IterationNov/StatusCollectionAcceptance/PlayMode/collections.png", "Коллекции"),
    ("12_collection_detail.png", "IterationNov/November06Evidence/PlayMode/collection-detail-fixed.png", "Детали коллекции"),
    ("13_finds.png", "IterationNov/November06Evidence/PlayMode/finds.png", "Находки"),
    ("14_treasury.png", "IterationNov/November06Evidence/PlayMode/treasury-final.png", "Сокровищница"),
    ("15_crystals_shop.png", "IterationNov/November07Corrections/PlayMode/shop.png", "Магазин за кристаллы"),
    ("16_activity.png", "IterationNov/November06Evidence/PlayMode/activity.png", "Награда за активность"),
    ("17_offline.png", "IterationNov/November06Evidence/PlayMode/offline.png", "Офлайн награда"),
    ("18_settings.png", "IterationNov/DeveloperPopupEvidence/settings-after.png", "Настройки с кнопкой разработчика"),
    ("19_status_effects.png", "IterationNov/StatusCollectionAcceptance/PlayMode/hud-ru.png", "Статусы в боевом HUD"),
    ("20_barrier.png", "IterationNov/BarrierOverlay/Gameplay.png", "Боевой барьер"),
]


def archive(name: str, entries: list[tuple[Path, str]]) -> dict:
    target = OUT / name
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for source, destination in entries:
            z.write(source, destination)
    digest = hashlib.sha256(target.read_bytes()).hexdigest()
    return {"name": name, "files": len(entries), "bytes": target.stat().st_size, "sha256": digest}


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    docs = sorted(p for p in DOCS.rglob("*") if p.is_file())
    narrative_ext = {".md", ".txt", ".html"}
    data_ext = {".json", ".jsonl", ".csv", ".svg"}
    narrative = [(p, p.relative_to(ROOT).as_posix()) for p in docs if p.suffix.lower() in narrative_ext]
    narrative.append((ROOT / "AGENTS.md", "AGENTS.md"))
    data = [(p, p.relative_to(ROOT).as_posix()) for p in docs if p.suffix.lower() in data_ext]
    screenshots = []
    rows = []
    for name, relative, label in SCREENS:
        source = DOCS / relative
        if not source.is_file():
            raise FileNotFoundError(source)
        screenshots.append((source, name))
        rows.append((name, label, source.relative_to(ROOT).as_posix(), datetime.fromtimestamp(source.stat().st_mtime).strftime("%Y-%m-%d %H:%M")))
    with (OUT / "SCREENSHOTS.csv").open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.writer(f)
        writer.writerow(("file", "screen", "source", "source_modified_local"))
        writer.writerows(rows)
    results = [
        archive("01_project_documents.zip", narrative),
        archive("02_project_data.zip", data),
        archive("03_recent_screenshots.zip", screenshots),
    ]
    head = subprocess.check_output(["git", "rev-parse", "--short", "HEAD"], cwd=ROOT, text=True).strip()
    lines = [
        "# Reborn Stronger: пакет для планирования обновлений и контента",
        "",
        "Собрано 16 ноября 2026 из локального репозитория `Idle-Build-Master`, ветка `dev`, коммит `" + head + "`.",
        "Исходники проекта и сборки игры в этот пакет не входят.",
        "",
        "## Файлы",
        "",
        "- `01_project_documents.zip` — все Markdown, TXT и HTML из `Docs/`, плюс корневой `AGENTS.md`.",
        "- `02_project_data.zip` — все JSON, JSONL, CSV и SVG из `Docs/`: таблицы, балансовые данные, фикстуры и машинные отчёты. Загружайте при необходимости; большая часть не нужна для первого прохода.",
        "- `03_recent_screenshots.zip` — 20 отобранных игровых кадров. Состав и исходные даты — `SCREENSHOTS.csv`.",
        "- `SHA256.txt` — размеры, число файлов и хеши архивов.",
        "",
        "## С чего начать в другом чате",
        "",
        "1. Откройте `Docs/README.md` как карту документации, но учитывайте, что часть ссылок и статусов в ней историческая.",
        "2. Для базовой игры: `Docs/GameDesign/`, `Docs/Content/`, `Docs/Economy/`, `Docs/UI/00_UI_UX_Specification.md`.",
        "3. Для текущего расширения и реализации: `Docs/ContentExpansion/Plan.md`, `Docs/ContentExpansion/Management.md`, `Docs/ContentExpansion/Tracker.md`, `Docs/BalanceWeek/`, `Docs/IterationNov/November07Corrections/Integration.txt`, `Docs/IterationNov/BalanceNov07/`.",
        "4. Просмотрите `03_recent_screenshots.zip` вместе с `SCREENSHOTS.csv`. Это реальные кадры из Unity Play Mode и проверочных запусков, а не новый захват 16 ноября.",
        "5. При противоречиях отдавайте приоритет более позднему утверждённому решению и текущему статусу реализации. Архив содержит исторические задания, черновики и отвергнутые варианты.",
        "",
        "## Ограничения",
        "",
        "Кадры датированы 2–7 ноября 2026. Два кадра экипировки от 2 ноября старше остальных. Папка `Docs/` также содержит примерно 743 МБ PNG с историческими проверками и графическими вариантами; они не копировались целиком в эти архивы. Все текстовые и структурированные документы включены. В рабочем дереве есть незакоммиченные изменения, поэтому скриншоты и документы отражают состояние локальных файлов на момент упаковки.",
        "",
        "## Готовый запрос для ChatGPT",
        "",
        "> Проанализируй приложенную документацию и снимки игры Reborn Stronger: Idle RPG. Сначала составь краткую карту действующих систем, текущего контента и реализованного состояния. Отдели утверждённые правила от исторических планов, черновиков и предложений; указывай путь к документу для каждого важного вывода. Затем предложи варианты обновлений и расширения контента, оцени их по влиянию на игровой цикл, стоимости реализации, зависимостям и рискам для баланса. Не считай снимки тестом геймплея или актуальным состоянием после 7 ноября 2026. Перед изменением конкретных игровых правил выдели вопросы владельцу проекта.",
        "",
    ]
    (OUT / "START_HERE.md").write_text("\n".join(lines), encoding="utf-8")
    (OUT / "SHA256.txt").write_text("\n".join(f"{r['sha256']}  {r['name']}  ({r['files']} files, {r['bytes']} bytes)" for r in results) + "\n", encoding="utf-8")
    for result in results:
        print(f"{result['name']}: {result['files']} files, {result['bytes'] / 1024 / 1024:.1f} MiB")


if __name__ == "__main__":
    main()
