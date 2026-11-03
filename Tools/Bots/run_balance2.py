"""Paired balance acceptance runs; production files are never mutated here."""
import datetime,json,re,shutil,subprocess,sys,time,threading
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
root=Path(__file__).resolve().parents[2]
e=root/'Docs/ThreeEnemyFormation/BalanceAcceptance';e.mkdir(exist_ok=True)
sources=e/'sources';sources.mkdir(exist_ok=True)
production=root/'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Content/Authoring/GameContent.asset'
if not (sources/'current.asset.txt').exists():shutil.copyfile(production,sources/'current.asset.txt')
baseline=root/'Docs/ThreeEnemyFormation/baseline/GameContent.asset.txt'
mode=sys.argv[1]
folder=e/mode;folder.mkdir(exist_ok=False)
ledger=[]
lock=threading.Lock()
def run(name,config,catalog,reference=None):
 path=folder/(name+'.config.json');path.write_text(json.dumps(config,indent=2))
 target=root/'Tools/Bots/results'/('balance2-'+mode+'-'+name)
 command=['dotnet',str(root/'Tools/Bots/bin/Debug/net9.0/Bots.dll'),'--config',str(path),'--out',str(target),'--catalog',str(catalog)]
 completed=subprocess.run(command,cwd=root,capture_output=True,text=True,timeout=config['WallSeconds']+20)
 if not (target/'report.json').exists():raise RuntimeError(completed.stdout+completed.stderr)
 report=json.loads((target/'report.json').read_text(encoding='utf-8-sig'))
 (folder/(name+'.json')).write_text(json.dumps(report,ensure_ascii=False,separators=(',',':')),encoding='utf-8')
 result=report['result']; row=dict(name=name,exit=completed.returncode,stop=result['Stop'],seconds=result['VirtualMicroseconds']/1e6,wall=report.get('machineSeconds'),stage=(result.get('Final') or {}).get('stage'),stateDigest=result.get('StateDigest'))
 if reference:row['originalStateParity']=result.get('StateDigest')==reference['result'].get('StateDigest')
 with lock:
  ledger.append(row);(folder/'ledger.json').write_text(json.dumps(ledger,indent=2));print(json.dumps(row),flush=True)
 if result['Stop'] in ['error','scheduler_fault','command_rejected','cannot_advance']:raise RuntimeError(str(result.get('Error')))
 if reference and not row['originalStateParity']:raise RuntimeError('Instrumentation/loop reuse changed the measured game state')
 return report
def original(build,seed,route,phase):
 source=('baseline' if phase=='before' else 'after')+('-guard' if build=='guard' else '')
 return json.loads((root/'Docs/ThreeEnemyFormation'/source/f'{build}-{seed}-{route}.json').read_text())
if mode=='current-hours':
 for build in ['attack','guard']:
  for seed in [17,41,83]:
   for phase in ['before','current']:
    old=original(build,seed,'reset','before' if phase=='before' else 'after');config=old['config']|dict(WallSeconds=180,LogLimit=100000)
    run(f'{phase}-{build}-{seed}-reset',config,baseline if phase=='before' else sources/'current.asset.txt',old)
elif mode.startswith(('late-','meta-')):
 phase=mode.split('-',1)[1];meta=mode.startswith('meta-');catalog=baseline if phase=='before' else sources/(phase+'.asset.txt')
 def late_case(pair):
   build,seed=pair
   config=original(build,seed,'push','before')['config']|dict(VirtualSeconds=86400,WallSeconds=1800,LogLimit=100000,MaxActions=10000000,MaxSteps=10000000,MaxEvents=100000000,CampaignGoal='first_world_complete',StalledFarmAfterSeconds=1800,StalledFarmSeconds=600)
   if meta:config.update(ResetIntervalSeconds=3600,ShopPriority=['str','vit','agi','dex'],ResetUpgradePriority=['exp','str','vit','agi','dex','powers'])
   report=run(f'{phase}-{build}-{seed}-push',config,catalog)
   for sample in report['result'].get('RouteSamples',[]):
    if sample['kind'] in ['boss-entry','boss-win']:
     snapshot=sample['snapshot'];stage=snapshot['selectedStageId'];name=f'{phase}-{build}-{seed}-{stage}-{sample["kind"]}.json'
     (folder/name).write_text(json.dumps(snapshot,separators=(',',':')),encoding='utf-8')
 with ThreadPoolExecutor(max_workers=3) as pool:
  list(pool.map(late_case,[(build,seed) for build in ['attack','guard'] for seed in ([int(sys.argv[2])] if len(sys.argv)>2 else [17,41,83])]))
elif mode.startswith('candidate-hours'):
 def hour_case(case):
    build,seed,route=case
    config=original(build,seed,route,'before')['config']|dict(WallSeconds=180,LogLimit=100000)
    run(f'candidate-{build}-{seed}-{route}',config,sources/'candidate.asset.txt')
 with ThreadPoolExecutor(max_workers=3) as pool:
  list(pool.map(hour_case,[(build,seed,route) for build in ['attack','guard','defense'] for seed in [17,41,83] for route in ['push','reset','farm']]))
else:raise ValueError(mode)
