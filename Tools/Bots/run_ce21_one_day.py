"""Bounded CE21 experiment; protocol is Docs/ContentExpansion/CE21_Protocol.md."""
import datetime,json,subprocess,time,sys
from pathlib import Path
root=Path(__file__).resolve().parents[2]
evidence=root/'Docs/ContentExpansion/Evidence/CE21/one-day'
raw=root/'Tools/Bots/results'/('ce21-one-day-'+datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%d-%H%M%S'))
raw.mkdir(parents=True,exist_ok=False)
(evidence/'reports').mkdir(exist_ok=True)
start=time.monotonic(); source="CC60939672A52B8DB665AB67BDDE2454F89072A1C8F36815810D1764186AACAA"; ledger=[]
for config in sorted((evidence/'configs').glob('*.json')):
 if time.monotonic()-start>95: raise RuntimeError('Campaign budget exhausted before next run')
 target=raw/config.stem
 command=['dotnet',str(root/'Tools/Bots/bin/Debug/net9.0/Bots.dll'),'--config',str(config),'--out',str(target)]
 if source:command+=['--expect-source',source]
 run=subprocess.run(command,cwd=root,capture_output=True,text=True,timeout=20)
 report=target/'report.json'
 if not report.exists():
  (evidence/'runner-error.txt').write_text(run.stdout+'\n'+run.stderr)
  raise RuntimeError('Missing report '+config.stem)
 data=json.loads(report.read_text()); source=source or data['provenance']['sourceHash']
 if data['provenance']['sourceHash']!=source:raise RuntimeError('Source changed')
 (evidence/'reports'/(config.stem+'.json')).write_text(json.dumps(data,ensure_ascii=False,separators=(',',':'))+'\n')
 result=data.get('result',{})
 row={'profile':config.stem,'exit':run.returncode,'stop':result.get('Stop'),'virtualSeconds':result.get('VirtualMicroseconds',0)/1e6,'rawPath':str(target)}
 ledger.append(row);(evidence/'RunLedger.json').write_text(json.dumps({'elapsedSeconds':time.monotonic()-start,'runs':ledger},indent=2)+'\n')
 print(json.dumps(row),flush=True)
 if result.get('Stop') in ['error','scheduler_fault','command_rejected','cannot_advance']:raise RuntimeError('Runner stopped with failure')
reports=sorted((evidence/'reports').glob('*.json'))
summary=subprocess.run(['dotnet',str(root/'Tools/Bots/bin/Debug/net9.0/Bots.dll'),'summarize',*[str(x) for x in reports]],cwd=root,capture_output=True,text=True,timeout=30)
(evidence/'summary.txt').write_text(summary.stdout+'\n'+summary.stderr)
if summary.returncode:raise RuntimeError('Aggregation failed')
print('CE21 finished '+str(len(ledger))+' runs',flush=True)
