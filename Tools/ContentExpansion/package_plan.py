"""Render the canonical task index and validate/package the executor handoff.

Run from any directory: python Tools/ContentExpansion/package_plan.py
Does not run Unity, bots, or modify gameplay files. Standard library only.
"""
import csv
import hashlib
import io
import json
import re
import zipfile
import argparse
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PLAN = ROOT / 'Docs/ContentExpansion'
OUTPUT = ROOT / 'Deliverables/Content_Approved_Expansion_Plan_v2.zip'
PREFIX = 'Content_Approved_Expansion_Plan_v2/'


def sha(data):
    return hashlib.sha256(data).hexdigest()


def dump(value):
    return json.dumps(value, ensure_ascii=False, indent=2) + '\n'


def write(name, text):
    path = PLAN / name
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text.rstrip() + '\n', encoding='utf-8')


def expand_sources(value):
    match = re.search(r'\{([^}]+)\}', value)
    if match:
        result = []
        for part in match[1].split(','):
            result.extend(expand_sources(value[:match.start()] + part + value[match.end():]))
        return result
    match = re.match(r'(.+?\.(?:md|json|mjs))(?:\s|$)', value)
    if not match:
        raise ValueError('Unresolved source expression: ' + value)
    return [match[1]]


def task_body(task):
    text = f"## {task['id']} — {task['name']}\n\n"
    text += f"Фаза: {task['stage']}. Зависимости: {', '.join(task['deps']) or 'нет'}. Статус: {task['status']}.\n\n"
    text += f"Ветка: `{task['branch']}`. Отчёт: `{task['report']}`.\n\n"
    text += '**Цель и объём.** ' + task['scope'] + '\n\n'
    text += '**Предметные источники.**\n\n' + ''.join('- `' + s + '`\n' for s in task['sources']) + '\n'
    text += '**ID / сущности.** ' + task['ids'] + '\n\n'
    text += '**Файлы и выходные материалы.**\n\n' + ''.join('- `' + s + '`\n' for s in task['targets']) + '\n'
    text += '**Порядок работы.**\n\n' + ''.join(f'{i}. {s}\n' for i, s in enumerate(task['steps'], 1)) + '\n'
    for key, label in [('art', 'Арт'), ('localization', 'Локализация'), ('save', 'Сохранения'), ('verification', 'Проверки'), ('accept', 'Критерии приёмки'), ('parallel', 'Порядок исполнения'), ('notes', 'Примечания')]:
        text += f'**{label}.** {task[key]}\n\n'
    return text


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--render-only', action='store_true', help='Refresh current cards/prompts only; preserve historical ZIP/manifests.')
    args = parser.parse_args()
    tasks = json.loads((PLAN / 'Tables/Task_Index.json').read_text(encoding='utf-8'))
    config = json.loads((PLAN / 'Package_Config.json').read_text(encoding='utf-8'))
    ids = [t['id'] for t in tasks]
    assert len(ids) == len(set(ids)) == len(config['executionOrder'])
    assert ids == config['executionOrder']
    seen = set()
    for task in tasks:
        assert set(task['deps']) <= seen, (task['id'], 'dependency not earlier in issuance order')
        seen.add(task['id'])
    by_id = {t['id']: t for t in tasks}
    assert 'CE02S' in by_id['CE04']['deps'] and 'CE02S' in by_id['CE12']['deps']
    assert all('CE04' in by_id[i]['deps'] for i in ['CE05', 'CE06', 'CE07'])
    assert by_id['CE17']['deps'] == ['CE12', 'CE13']
    assert 'CE16' not in by_id['CE18A']['deps'] and 'CE16' in by_id['CE18B']['deps']
    assert by_id['CE20']['status'] == 'BLOCKED_EXTERNAL_EVIDENCE'
    assert config.get('autonomousCompletion') or len([t for t in tasks if t['status'] == 'ISSUED']) <= 1

    write('Tasks.md', '# Карточки задач расширения\n\nСгенерировано из Tables/Task_Index.json. Порядок выдачи и разрешённый параллелизм — Management.md; последнее поручение владельца приоритетнее исторической очереди.\n\n' + '\n---\n\n'.join(task_body(t) for t in tasks))
    for task in tasks:
        header = f"# Задание исполнителю — {task['id']}\n\n"
        header += 'Выполнять только после явной выдачи управляющим чатом. Эта карточка не разрешает начать остальные задачи.\n\n'
        header += 'Работай в полном Git-репозитории Idle-Build-Master. Прочитай актуальные AGENTS.md, Docs/Правки/Reports/FINAL_First_Iteration.md и Docs/ContentExpansion/Management.md, затем предметные источники ниже. При расхождении архивного снимка с принятым dev сообщи управляющему; старые архивы поверх проекта не распаковывай. R21 уже принят, R23 отменён.\n\n'
        header += 'Перед правками зафиксируй branch/base/head и git status. База — принятый dev на момент выдачи, включающий принятые зависимости. Исходный снимок v2: `' + config['sourceBaseCommit'] + '`. При отсутствующей зависимости останови зависимую работу и верни точный блокер. Не меняй геймдизайн, коэффициенты, цены или правила сохранений догадкой.\n\n'
        if task['id'] == 'CE01':
            header += 'Для первой выдачи: ветка `feature/content-ce01` от актуального принятого dev. Только чтение игры и документы инвентаризации; не начинать реализацию или миграцию.\n\n'
        header += task_body(task)
        header += '\n## Сдача управляющему\n\n'
        header += 'Остановись на границе этой задачи. Сдай feature commit/head/base, git status и один отчёт по указанному пути: проблема/результат, изменённые файлы, ссылки на источники, точные команды проверок, passed/failed/NOT_RUN и оставшиеся ограничения. Для кода укажи проверенный commit/tree и source/data hashes; при изменениях после теста повтори затронутые проверки. Не выдавай подготовленную фикстуру за выполненный тест.\n\n'
        header += 'Не сливай в dev и не начинай следующую задачу: приёмку/интеграцию делает управляющий. Play Mode, native UI/device и массовые кампании не запускать вне явно выданной области и действующих разрешений AGENTS.md. Исторические результаты не считать новой проверкой.\n'
        write('Prompts/' + task['id'] + '.md', header)

    cols = ['id', 'name', 'stage', 'stream', 'deps', 'status', 'branch', 'report', 'scope', 'accept']
    stream = io.StringIO(newline='')
    writer = csv.DictWriter(stream, fieldnames=cols, lineterminator='\n')
    writer.writeheader()
    for task in tasks:
        row = {key: task[key] for key in cols}
        row['deps'] = ';'.join(task['deps'])
        writer.writerow(row)
    write('Tables/Task_Index.csv', stream.getvalue())

    # Tracker is deliberately not overwritten on later builds; it is the management ledger.
    if not (PLAN / 'Tracker.md').exists():
        text = '# Управленческий трекер расширения\n\nДата подготовки: 2026-11-01. Первая выданная задача: CE01; выполнение ещё не подтверждено. Задачи выдаёт только управляющий чат, по одной.\n\n'
        text += '| Очередь | ID | Статус | Принятый commit / evidence |\n|---:|---|---|---|\n'
        text += ''.join(f"| {i} | {t['id']} | {t['status']} | — |\n" for i, t in enumerate(tasks, 1))
        text += '\nCE20 не блокирует завершение текущей волны. Статусы в карточках — исходный снимок; актуальные выдачи и приёмки записывать здесь, с base/branch/head и датой.\n'
        write('Tracker.md', text)

    if args.render_only:
        print(dump({'renderedTasks': len(tasks), 'renderedPrompts': len(tasks), 'dependencyOrderValid': True, 'archiveUnchanged': True}))
        return

    source_paths = {'AGENTS.md', 'Docs/README.md', 'Docs/Правки/Reports/FINAL_First_Iteration.md'}
    future_outputs = set()
    for task in tasks:
        for expression in task['sources']:
            for path in expand_sources(expression):
                if path.startswith('Docs/ContentExpansion/Contracts/'):
                    future_outputs.add(path)
                elif not path.startswith('Docs/ContentExpansion/'):
                    source_paths.add(path)
    source_paths.update(['Docs/Content/World_01_04_Ledger.json', 'Docs/Content/Tools/world_baseline.mjs', 'Docs/Technical/01_Engineering_Handoff.md'])
    missing = [p for p in sorted(source_paths) if not (ROOT / p).is_file()]
    assert not missing, 'Missing required sources: ' + repr(missing)
    assert {p.name for p in (PLAN/'Prompts').glob('*.md')} == {i+'.md' for i in ids}

    # Reject stale active instructions; historical document copies are intentionally unchanged.
    banned = [r'c92d52a', r'непринятый.*R21', r'keep R21 pending', r'Pending_R21/', r'\bCE18\b']
    allowed_history = {'Revision_Notes.md', 'Plan.md'}
    for path in PLAN.rglob('*'):
        if path.suffix not in {'.md', '.json', '.csv'} or path.name in {'PLAN_MANIFEST.json', 'VALIDATION.json'}:
            continue
        text = path.read_text(encoding='utf-8')
        mentioned_ids = set(re.findall(r'\bCE\d{2}[A-Z]*\b', text))
        if path.name in allowed_history:
            mentioned_ids.discard('CE18')
        assert mentioned_ids <= set(ids), (str(path), 'unknown task references', mentioned_ids - set(ids))
        for pattern in banned:
            if pattern == r'\bCE18\b' and path.name in allowed_history:
                continue
            assert not re.search(pattern, text), (str(path), 'stale instruction', pattern)

    payload = {}
    for path in sorted(PLAN.rglob('*')):
        if path.is_file() and path.name not in {'PLAN_MANIFEST.json', 'VALIDATION.json'}:
            payload[path.relative_to(PLAN).as_posix()] = path.read_bytes()
    for path in sorted(source_paths):
        payload['Sources/' + path] = (ROOT / path).read_bytes()
    source_manifest = [{'path': p, 'sha256': sha((ROOT/p).read_bytes())} for p in sorted(source_paths)]
    payload['Sources/SOURCE_MANIFEST.json'] = dump({'sourceBaseCommit': config['sourceBaseCommit'], 'files': source_manifest, 'notes': 'Reference snapshots from accepted source base plus this delivery planning update to AGENTS.md. Current accepted repository and later owner decisions take priority. Links may target the full repository.'}).encode('utf-8')
    validation = {'taskCount': len(tasks), 'promptCount': len(tasks), 'dependencyOrderValid': True, 'sourceDocumentsIncluded': len(source_paths), 'missingRequiredSources': missing, 'futureContractOutputsNotYetCreated': sorted(future_outputs), 'staleActiveInstructions': 0, 'generatedPromptsMatchCanonicalCards': True, 'unityOrBotsRun': False, 'gameplayAcceptanceClaimed': False}
    write('VALIDATION.json', dump(validation))
    payload['VALIDATION.json'] = (PLAN/'VALIDATION.json').read_bytes()
    manifest = {'version': 2, 'sourceBaseCommit': config['sourceBaseCommit'], 'originalUserArchiveSha256': config['sourceArchiveSha256'], 'repositoryRequired': True, 'files': [{'path': name, 'bytes': len(data), 'sha256': sha(data)} for name, data in sorted(payload.items())], 'selfHash': 'Manifest excluded from its own file list; archive SHA-256 is supplied beside ZIP.'}
    write('PLAN_MANIFEST.json', dump(manifest))
    payload['PLAN_MANIFEST.json'] = (PLAN/'PLAN_MANIFEST.json').read_bytes()
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(OUTPUT, 'w', zipfile.ZIP_DEFLATED) as archive:
        for name, data in sorted(payload.items()):
            entry = zipfile.ZipInfo(PREFIX + name, (2026, 11, 1, 0, 0, 0))
            entry.compress_type = zipfile.ZIP_DEFLATED
            archive.writestr(entry, data)
    with zipfile.ZipFile(OUTPUT) as archive:
        assert archive.testzip() is None
        assert set(archive.namelist()) == {PREFIX + n for n in payload}
        for name, data in payload.items():
            assert archive.read(PREFIX+name) == data, name
        for record in manifest['files']:
            assert sha(archive.read(PREFIX+record['path'])) == record['sha256']
    digest = sha(OUTPUT.read_bytes())
    OUTPUT.with_suffix('.zip.sha256').write_text(digest + '  ' + OUTPUT.name + '\n', encoding='ascii')
    print(dump({'archive': str(OUTPUT), 'sha256': digest, 'files': len(payload), 'validation': validation}))


if __name__ == '__main__':
    main()
