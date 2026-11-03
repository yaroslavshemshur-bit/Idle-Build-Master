"""Matched, bounded campaign runner. Run before catalog mutation, then after."""
import json, subprocess, sys, hashlib
from pathlib import Path
root=Path(__file__).resolve().parents[2]
evidence=root/'Docs/ThreeEnemyFormation'
phase=sys.argv[1]
evidence.mkdir(exist_ok=True)
out=evidence/phase
out.mkdir(exist_ok=True)
catalog=root/'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Content/Authoring/GameContent.asset'
(out/'GameContent.asset.txt').write_bytes(catalog.read_bytes())
ledger=[]
for build in ([sys.argv[2]] if len(sys.argv)>2 else ['attack','defense']):
 for seed in [17,41,83]:
  for route in ['push','reset','farm']:
   name=f'{build}-{seed}-{route}'
   config=dict(Strategy='balanced',Seed=seed,VirtualSeconds=3600,WallSeconds=60,
      MaxActions=1000000,MaxEvents=10000000,MaxSteps=1000000,LogLimit=10000,
      CampaignGoal='account_lifecycle',TimeService='verified_stub',DailyClaims=True,
      PowerPriority=['P001','P003','P002'] if build=='attack' else ['P002','P003','P001'] if build=='defense' else ['P006','P007','P004','P002','P003','P001'],
      ResetIntervalSeconds=600 if route=='reset' else 1000000,
      FarmStage='location-01.stage-10' if route=='farm' else '')
   # A matched primary-stat purchase preference; all four remain purchasable.
   config['Specialty']='Strength' if build=='attack' else 'Vitality'
   config['Strategy']='balanced' if build=='guard' else 'specialist'
   path=out/(name+'.config.json');path.write_text(json.dumps(config,indent=2))
   target=root/'Tools/Bots/results'/('three-'+phase+'-'+name)
   run=subprocess.run(['dotnet',str(root/'Tools/Bots/bin/Debug/net9.0/Bots.dll'),'--config',str(path),'--out',str(target)],cwd=root,capture_output=True,text=True,timeout=70)
   report=json.loads((target/'report.json').read_text(encoding='utf-8-sig'))
   (out/(name+'.json')).write_text(json.dumps(report,ensure_ascii=False,separators=(',',':')),encoding='utf-8')
   r=report['result']; row=dict(profile=name,exit=run.returncode,stop=r['Stop'],seconds=r['VirtualMicroseconds']/1e6,final=r.get('Final'))
   ledger.append(row);(out/'ledger.json').write_text(json.dumps(ledger,ensure_ascii=False,indent=2))
   print(name,r['Stop'],row['seconds'],(r.get('Final') or {}).get('stage'),flush=True)
   if r['Stop'] in ['error','scheduler_fault','command_rejected','cannot_advance']:raise RuntimeError(run.stdout+run.stderr+str(r))
