"""Collect only isolated analytics verification outputs; never reads player saves."""
from pathlib import Path
import hashlib
import json
import shutil
import subprocess
from analyze_export import analyze

root = Path(__file__).resolve().parents[2]
artifacts = root / 'Tools/AnalyticsHarness/artifacts'
evidence = root / 'Docs/BalanceWeek/AnalyticsEvidence'
evidence.mkdir(exist_ok=True)
results = json.loads((artifacts / 'results.json').read_text(encoding='utf-8-sig'))
if results['failed'] or results['passed'] != 32:
    raise SystemExit('Expected the complete passing harness before collecting evidence')
copies = {
    'results.json': 'Results.json', 'optimization.json': 'Optimization.json',
    'synthetic-metrics.json': 'SyntheticMetrics.json', 'choice-example-1.jsonl': 'PowerChoice.jsonl',
    'boss-example.jsonl': 'Boss.jsonl', 'boss-win-example.jsonl': 'BossWin.jsonl',
    'reset-example.jsonl': 'Reset.jsonl', 'optimized-example.jsonl': 'OptimizedStream.jsonl'
}
for source, destination in copies.items():
    shutil.copyfile(artifacts / source, evidence / destination)
latest = max(artifacts.glob('archive-*/export'), key=lambda p: (p / 'manifest.json').stat().st_mtime_ns)
for name, path in [('AnalysisOptimized.json', evidence / 'OptimizedStream.jsonl'), ('AnalysisArchive.json', latest)]:
    report = analyze(path)
    if not report['complete_for_this_file']:
        raise SystemExit(f'Analyzer rejected {path}: {report}')
    (evidence / name).write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
scripts = root / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts'
files = [p for p in scripts.rglob('*') if p.suffix in ('.cs', '.asmdef', '.xml') and 'Editor' not in p.relative_to(scripts).parts]
files += list((root / 'Tools/AnalyticsHarness').glob('*.cs'))
files += [root / 'Tools/Bots' / name for name in ('Engine.cs', 'AssetReader.cs', 'AuthoringAttributes.cs')]
files += [root / 'Docs/BalanceWeek/AnalyticsEvents.json', root / 'Tools/AnalyticsHarness/AnalyticsHarness.csproj']
assets = scripts.parent
files += [assets / name for name in ('Content/Authoring/GameContent.asset', 'Content/Authoring/Tuning/BalanceTuning.asset', 'Resources/CollectionTuning.asset', 'Resources/ResetBalanceTuning.asset', 'Resources/ShopCatalog.asset')]
hashes = {p.relative_to(root).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(set(files))}
run_git = lambda *args: subprocess.check_output(['git', '-C', str(root), *args], text=True).strip()
provenance = {'branch': run_git('branch', '--show-current'), 'baseline_head': run_git('rev-parse', 'HEAD'),
              'working_tree_implementation_not_committed': True, 'sha256': hashes}
(evidence / 'SourceHashes.json').write_text(json.dumps(provenance, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
compiler = json.loads((artifacts / 'compile-result.json').read_text(encoding='utf-8-sig'))
if compiler['exit_code'] != 0 or compiler['errors'] != 0 or compiler['warnings'] != 0:
    raise SystemExit('Runtime compilation must have an observed passing result before collecting evidence')
(evidence / 'Compiler.json').write_text(json.dumps(compiler, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(f'Collected {results["passed"]} passing groups, two independent analyzer reports and source provenance')
