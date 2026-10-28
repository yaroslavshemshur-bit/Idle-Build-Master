// Deterministic design ledger / structural validation, not Unity combat simulation.
import assert from 'node:assert/strict';
import {writeFileSync} from 'node:fs';
const roles={B:[1,1,1,1],F:[.55,.65,1.8,1],A:[1.25,1.75,.35,.65],S:[.65,.65,1.55,1.15],E:[1.25*1.35,1.75*1.35,.35*1.35,.65*1.35]};
const names=['Goblin Outskirts','Iron Quarry','Raider Pass','Ash Citadel'];
const compositions=[
 ['B','B','BB','FF','A','ABF','SSSS','E','SSSSSS','AFF'],
 ['AB','A','ABF','AA','FBB','ABB','ASS','E','AFF','AAB'],
 ['FF','FB','SSSS','AFF','FFF','SSSSSS','ABF','E','FFSS','AFF'],
 ['AAB','FFSS','AFF','SSSSSS','AA','ABFF','ASSS','E','AAFF','ABFSS']
];
const bosses=[
 {name:'Goblin Chieftain',stats:[109,238,64,89],normal:6,fortify:5,hits:16,exposed:6,exposedBlock:.25},
 {name:'Quarry Overseer',ratios:[1.1,2.4,.8,1.1],normal:6,fortify:3,hits:12,exposed:6,exposedBlock:.25},
 {name:'Raider Captain',ratios:[1.3,1.8,1.4,1.3],normal:8,fortify:2,hits:10,exposed:5,exposedBlock:.5},
 {name:'Citadel Warden',ratios:[1.35,2.5,.85,1.25],normal:6,fortify:4,hits:20,exposed:8,exposedBlock:.2}
];
const powerUnlocks={20:'P005',30:'P006',40:'P007',50:'P008',60:'P009',70:'P010',80:'P011',90:'P012',100:'P013'};
const P=d=>4.306533075*(10**((d-1)/50)-1);
const depth=(l,p)=>70*(l-1)+1+69*p/100;
const itemIds=['I001','I002','I003','I004'];
let checks=0;
function check(v,msg){assert.ok(v,msg);checks++;}
const ids=new Set();const locations=[];
for(let loc=1;loc<=4;loc++){
  const locationId=`location-${String(loc).padStart(2,'0')}`;
  const stages=[];
  for(let stage=1;stage<=10;stage++){
    const code=compositions[loc-1][stage-1];
    const profiles=[];
    for(let slot=1;slot<=10;slot++){
      const progress=(stage-1)*10+slot,d=depth(loc,progress);
      const id=`${locationId}.stage-${String(stage).padStart(2,'0')}.profile-${String(slot).padStart(2,'0')}`;
      check(!ids.has(id),'Unique profile ID');ids.add(id);
      const enemyStats=[...code].map((role,i)=>({role,targetOrder:i+1,stats:roles[role].map(m=>P(d)*m/Math.sqrt(code.length))}));
      check(enemyStats.every(e=>e.stats.every(s=>Number.isFinite(s)&&s>=0)),'Valid enemy stats');
      profiles.push({id,progress,sourceDepth:d,baseExp:d*d,itemLevel:Math.floor(d),enemies:enemyStats});
    }
    for(let r=1;r<=10;r++){
      const selected=Array.from({length:r},(_,i)=>Math.ceil(10*(i+1)/r));
      check(new Set(selected).size===r&&selected.at(-1)===10,'Compression slots unique with final profile');
    }
    stages.push({stage,composition:code,proceduralChance:stage===8?.35:(loc===1&&stage===1?0:.2),gearGate:loc===1?'progress>=14':'already unlocked',namedItem:stage===8?itemIds[loc-1]:null,namedChance:stage===8?.05:0,profiles});
  }
  const milestones=[];
  for(let d=70*(loc-1)+10;d<=70*loc;d+=10){
    const progress=Math.ceil(100*(d-(70*(loc-1)+1))/69);
    milestones.push({kind:'progressReward',depth:d,progress,tier:d/10,expFactor:1+d/1000,powerUnlock:powerUnlocks[d]??null});
  }
  if(loc===1)milestones.push({kind:'powerChoice',progress:2,fixed:['P001','P002','P003']},{kind:'powerChoice',progress:44,firstRunOnly:true});
  for(const d of [51,101,151,201,251])if(d>70*(loc-1)&&d<=70*loc)milestones.push({kind:'powerChoice',depth:d,progress:Math.ceil(100*(d-(70*(loc-1)+1))/69)});
  if(loc===1)milestones.push({kind:'gearAccess',progress:14},{kind:'resetAccess',progress:72});
  milestones.sort((a,b)=>a.progress-b.progress||(a.kind==='powerChoice'?1:-1));
  for(const m of milestones)check(m.progress>=1&&m.progress<=100,'Milestone within Location');
  const spec=bosses[loc-1],d=70*loc;
  const stats=spec.stats??spec.ratios.map(x=>P(d)*x);
  check(stats.every(s=>Number.isFinite(s)&&s>0),'Boss stats finite positive');
  const boss={...spec,id:`${locationId}.boss`,depth:d,stats,baseExp:d*d,itemLevel:d,stunDurationCoefficient:.2,proceduralChance:1,rewardOncePerRun:true};
  locations.push({id:locationId,name:names[loc-1],requiresBoss:loc===1?null:`location-${String(loc-1).padStart(2,'0')}.boss`,stages,milestones,boss});
}
const choices=locations.flatMap(l=>l.milestones.filter(m=>m.kind==='powerChoice'));
check(choices.length===7&&choices.filter(m=>!m.firstRunOnly).length===6,'Choice cadence first/subsequent runs');
check(locations.flatMap(l=>l.milestones).filter(m=>m.kind==='progressReward').length===28,'Exactly 28 permanent Progress factors');
check(locations[1].milestones.find(m=>m.powerUnlock==='P013').progress===43,'P013 unlock precedes next choice');
for(let i=1;i<4;i++)check(locations[i].requiresBoss===locations[i-1].boss.id,'Every Location gated by previous Boss');
const expFactorAt=d=>Array.from({length:Math.floor(d/10)},(_,i)=>1+(i+1)*.01).reduce((a,b)=>a*b,1);
const bossSummary=locations.map(l=>({location:l.id,depth:l.boss.depth,stats:l.boss.stats.map(x=>Math.round(x)),baseExp:l.boss.baseExp,resetBase:Math.floor(10*10**((l.boss.depth-50)/50)),progressExpFactor:expFactorAt(l.boss.depth)}));
const gates=[{upgrade:'exp/portable',source:'first reset'},{upgrade:'stat/choice',source:'Boss1'},{upgrade:'death regen',source:'first reset + downed'},{upgrade:'retention',source:'C002 tier3'},{upgrade:'compression',source:'Boss2'},{upgrade:'overkill',source:'Boss3'},{upgrade:'limit',source:'overkill1'},{upgrade:'amplifiers',source:'Boss4'}];
const report={date:'2026-10-09',status:'selected design ledger, not runtime data',checks,locations,bossSummary,gates,limitations:'Structural/numerical coverage only. No combat-reachability or pacing claim.'};
writeFileSync(new URL('../World_01_04_Ledger.json',import.meta.url),JSON.stringify(report,null,2)+'\n');
console.log(JSON.stringify({checks,normalProfiles:ids.size,bossSummary,choiceMilestones:locations.map(l=>({location:l.id,choices:l.milestones.filter(m=>m.kind==='powerChoice')}))},null,2));
