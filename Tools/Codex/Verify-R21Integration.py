"""R21 static preservation audit; run from repository root after scoped EditMode checks."""
from pathlib import Path
import subprocess, re, json, hashlib
BASE='c92d52a'
PROJECT=Path('Unity Project [Idle build master]/IdleRPGBuildMaster')
OUT=Path('Docs/Technical/Evidence/R21')
def git(*args): return subprocess.check_output(['git',*args])
def old(path): return git('show',BASE+':'+path.as_posix()).decode('utf-8-sig')
def docs(text):
    matches=list(re.finditer(r'^--- !u!(\d+) &(-?\d+).*$',text,re.M))
    return {m[2]:(m[1],text[m.end()+1:matches[i+1].start() if i+1<len(matches) else len(text)]) for i,m in enumerate(matches)}
def ref(text,field):
    match=re.search(r'^  '+field+r': \{fileID: (-?\d+)\}',text,re.M)
    return match[1] if match else None

def subtree(items,roots):
    rects=set(roots)
    while True:
        more={key for key,(kind,text) in items.items() if kind=='224' and ref(text,'m_Father') in rects}
        if more<=rects: break
        rects|=more
    objects={ref(items[key][1],'m_GameObject') for key in rects}
    return {key for key,(_,text) in items.items() if key in objects or ref(text,'m_GameObject') in objects}

prefab=PROJECT/'Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab'
a,b=docs(old(prefab)),docs(prefab.read_text(encoding='utf-8-sig'))
shop=next(key for key,(_,text) in a.items() if 'IBM.Presentation::IBM.Presentation.UI.ShopPanel\n' in text)
roots=lambda items:[ref(items[shop][1],f) for f in ['window','confirmation','offlineWindow']]
old_scope,new_scope=subtree(a,roots(a)),subtree(b,roots(b))
parents={ref(a[key][1],'m_Father') for key in roots(a)}
# Owner's follow-up explicitly authorizes the completion sprite on the reward HUD.
reward=next(key for key,(_,text) in b.items() if 'IBM.Presentation::IBM.Presentation.UI.HeaderRewardView\n' in text)
check_image=ref(b[reward][1],'completionIcon')
check_object=ref(b[check_image][1],'m_GameObject')
check_rect=next(key for key,(kind,text) in b.items() if kind=='224' and ref(text,'m_GameObject')==check_object)
new_scope|=subtree(b,[check_rect])
parents.add(ref(b[check_rect][1],'m_Father'))
changed={key for key in a.keys()&b.keys() if a[key]!=b[key]}
assert changed<={shop,reward}|parents,('Unrelated prefab changes',changed-({shop,reward}|parents))
assert a.keys()-b.keys()<=old_scope,'Removed non-shop objects'
assert b.keys()-a.keys()<=new_scope,'Added non-shop objects'
for key in parents:
    def strip_children(text): return re.sub(r'^  m_Children:\n(?:  - \{fileID:.*\n)*','',text,flags=re.M)
    assert strip_children(a[key][1])==strip_children(b[key][1]),'Parent geometry changed'
    def other_children(text,ignore):
        match=re.search(r'^  m_Children:\n((?:  - \{fileID:.*\n)*)',text,re.M)
        return [v for v in re.findall(r'fileID: (\d+)',match[1]) if v not in ignore]
    assert other_children(a[key][1],set(roots(a)))==other_children(b[key][1],set(roots(b))|{check_rect}),'Existing sibling order changed'

preserved=[]
for directory in ['MAterials/UI Screens/Shop/R21/ExternalKit',str(PROJECT/'Assets/Project/Art/UI/R21_Shop')]:
    for name in git('ls-files','-z',directory).decode().split('\0'):
        if not name: continue
        path=Path(name);blob=git('show',BASE+':'+path.as_posix());current=path.read_bytes()
        assert blob==current,('Supply changed',name)
        preserved.append({'path':name,'sha256':hashlib.sha256(current).hexdigest()})
catalog=PROJECT/'Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset'
current=catalog.read_text(encoding='utf-8-sig')
# Removing only new shop entries must recover the prior catalog byte-for-byte (normalized LF).
without=re.sub(r'^  - id: shop\.[^\n]+\n    text:\n    sprite: [^\n]+\n','',current,flags=re.M)
assert without=='\n'.join(line.rstrip() for line in old(catalog).splitlines())+'\n','Existing catalog data changed'
summary={'baseline':BASE,'prefabChangedExistingIds':sorted(changed),'allowedChanges':'ShopPanel, authorized HeaderRewardView completionIcon, and affected parent child lists only; other existing serialized documents identical',
         'prefabRemovedShopDocuments':len(a.keys()-b.keys()),'prefabAddedShopDocuments':len(b.keys()-a.keys()),
         'preservedFiles':len(preserved),'existingCatalogDataPreserved':True,'supplyHashes':preserved}
OUT.mkdir(parents=True,exist_ok=True)
(OUT/'Preservation.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps({key:value for key,value in summary.items() if key!='supplyHashes'},ensure_ascii=False))
