"""Verify persisted UiRoot isolation against the pre-R08 integration snapshot."""
from pathlib import Path
import re,json,hashlib,subprocess

repo=Path(__file__).resolve().parents[2]
before=subprocess.check_output(['git','show','381298f:Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab'],cwd=repo).decode('utf-8-sig').replace('\r\n','\n')
after=(repo/'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab').read_text(encoding='utf-8-sig')
def documents(text):
    return {re.search(r'&(-?\d+)',b).group(1):b for b in re.findall(r'^--- !u![^\n]+.*?(?=^--- !u!|\Z)',text,re.M|re.S)}
old,new=documents(before),documents(after)
changed=[];preserved=[]
for key in old.keys() & new.keys():
    a,b=old[key],new[key]
    if a==b:preserved.append(key);continue
    if 'IBM.Presentation.UI.HeroScreenView' in a:
        assert re.sub(r'^  world: .*$', '  world: ALLOWED',a,flags=re.M)==re.sub(r'^  world: .*$','  world: ALLOWED',b,flags=re.M)
    elif a.startswith('--- !u!224 '):
        aa=a.splitlines();bb=b.splitlines();delta=[(x,y) for x,y in zip(aa,bb) if x!=y]
        assert len(aa)==len(bb) and len(delta)==1 and all(x.startswith('  - {fileID:') for x in delta[0])
    else:raise AssertionError('Unrelated UiRoot document changed: '+key)
    changed.append(key)
assert len(changed)==2
evidence={'baselineCommit':'381298f','preservedCommonDocuments':len(preserved),'changedCommonDocuments':changed,
          'allowedChanges':['World child reference in host RectTransform','World presenter reference in HeroScreenView'],
          'oldWorldDocumentsRemoved':len(old.keys()-new.keys()),'newWorldDocuments':len(new.keys()-old.keys()),
          'beforeSha256':hashlib.sha256(before.encode()).hexdigest(),'afterSha256':hashlib.sha256(after.encode()).hexdigest()}
(repo/'Docs/UI/Verification/R08-UiRoot-Isolation.json').write_text(json.dumps(evidence,indent=2)+'\n',encoding='utf-8')
print(json.dumps(evidence))
