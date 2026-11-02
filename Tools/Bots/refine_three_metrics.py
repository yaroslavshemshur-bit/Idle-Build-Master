"""Observer-only seed17 replay of measured catalogs, with state-digest parity."""
import json,subprocess
from pathlib import Path
root=Path(__file__).resolve().parents[2];e=root/'Docs/ThreeEnemyFormation'
out=e/'refined';out.mkdir(exist_ok=False)
ledger=[]
for build in ['attack','guard']:
 for route in ['push','farm','reset']:
  name=f'{build}-17-{route}'
  for phase,source in [('before','baseline' if build=='attack' else 'baseline-guard'),('after','after' if build=='attack' else 'after-guard')]:
   original=json.loads((e/source/(name+'.json')).read_text(encoding='utf-8-sig'))
   config=out/(name+'.config.json')
   config.write_text(json.dumps(original['config'],indent=2))
   target=root/'Tools/Bots/results'/('three-refined-'+phase+'-'+name)
   command=['dotnet',str(root/'Tools/Bots/bin/Debug/net9.0/Bots.dll'),'--config',str(config),'--out',str(target)]
   if phase=='before':command+=['--catalog',str(e/'baseline/GameContent.asset.txt')]
   run=subprocess.run(command,cwd=root,capture_output=True,text=True,timeout=70)
   report=json.loads((target/'report.json').read_text(encoding='utf-8-sig'))
   (out/(phase+'-'+name+'.json')).write_text(json.dumps(report,ensure_ascii=False,separators=(',',':')),encoding='utf-8')
   r=report['result'];parity=r.get('StateDigest')==original['result'].get('StateDigest')
   row=dict(profile=name,phase=phase,stop=r['Stop'],stateDigestParity=parity,items=r.get('ItemsGenerated'),payouts=len(r.get('PayoutSamples',[])),farm=r.get('FarmObservation'),returns=[x['time']/1e6 for x in r.get('RouteSamples',[]) if x['kind']=='return-depth'])
   ledger.append(row);(out/'ledger.json').write_text(json.dumps(ledger,ensure_ascii=False,indent=2))
   print(row,flush=True)
   if run.returncode or not parity:raise RuntimeError(run.stdout+run.stderr+' Replay must complete with identical game state')
