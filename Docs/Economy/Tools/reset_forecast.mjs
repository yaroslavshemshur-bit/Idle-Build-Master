// Design laboratory, not the Unity simulation. Run from repository root.
import assert from 'node:assert/strict';
import { writeFileSync } from 'node:fs';
const out = new URL('../reset_forecast_results.json', import.meta.url);
const round = (v, n=4) => Number(v.toFixed(n));
const cost = (b,r,n) => Math.ceil(b*r**n);
const reward = (d,period=50,m=1) => d<50?0:Math.floor(10*10**((d-50)/period)*m+1e-8);
const retention = n => n>=94?1:1-0.9**n;
const amp = n => 0.5*(1-0.98**n);
const overkill = n => Math.min(0.95,1-0.99**n);
const enemy = (d,period=50) => 4.306533075*(10**(d<=70?(d-1)/50:69/50+(d-70)/period)-1);
const totalStatCost = n => n*(n+1)*(2*n+1)/6;
function countPurchases(totalExp) {
  let n = Math.max(0,Math.floor(Math.cbrt(3*totalExp/4)));
  while(4*totalStatCost(n)>totalExp) n--;
  while(4*totalStatCost(n+1)<=totalExp) n++;
  return n;
}
let checks=0;
function check(v,msg){assert.ok(v,msg);checks++;}
function rng(seed) { let s=seed>>>0;return()=>{s^=s<<13;s^=s>>>17;s^=s<<5;return(s>>>0)/4294967296;}; }

// A direct hit resolves excess damage; each next target mitigates the new packet.
// Boss / choice boundaries cancel carryover. One chain spans at most limit new battles.
function chain(hit, battles, alpha, limit, choiceBefore = -1) {
  const remaining=battles.map(b=>b.hp.slice());
  let packet=hit, killed=0, clears=0, used=0;
  for(let b=0;b<battles.length;b++) {
    if(b>0){if(battles[b].boss || b===choiceBefore || used>=limit)break;used++;}
    for(let t=0;t<remaining[b].length;t++) {
      const damage=packet*(battles[b].mitigation??1);
      const hp=remaining[b][t];
      remaining[b][t]=Math.max(0,hp-damage);
      if(damage<hp)return {killed,clears,used,remaining};
      killed++; packet=Math.max(0,damage-hp)*alpha;
      if(t===remaining[b].length-1)clears++;
      if(packet<=0 || battles[b].boss)return {killed,clears,used,remaining};
    }
  }
  return {killed,clears,used,remaining};
}
const fixture=[{hp:[100,100,100]},{hp:[100,100]},{hp:[100],boss:true},{hp:[100]}];
check(chain(10000,fixture,0.5,99).killed===5,'No boss bypass');
check(chain(10000,fixture,0.5,0).killed===3,'Zero cross-battle budget still permits same-battle targets');
check(chain(10000,fixture,0.5,99,1).killed===3,'Choice boundary suspends carryover');
check(chain(100,fixture,0.5,99).killed===1,'Exact lethal has no excess');
check(chain(50,fixture,0.5,99).killed===0,'Nonlethal starts no chain');
check(chain(10000,fixture,0,99).killed===1,'Disabled transfer');
check(chain(10000,[{hp:[100],boss:true},{hp:[100]}],0.5,99).killed===1,'Boss origin stops transfer');
check(chain(1000,[{hp:[100],mitigation:0.5},{hp:[100],mitigation:0.25}],0.5,2).remaining[1][0]===50,'Mitigate each packet once');

const seeded=rng(20261009);
const retained=[];
for(const n of [0,1,3,5,10,13,20,30,50,94]) {
  const p=retention(n);let all=0,any=0,sum=0;
  const trials=50000;
  for(let k=0;k<trials;k++) {let count=0;for(let j=0;j<6;j++)if(seeded()<p)count++;sum+=count;if(count)any++;if(count===6)all++;}
  const se=Math.sqrt(6*p*(1-p)/trials);
  check(Math.abs(sum/trials-6*p)<=6*se+1e-10,'Retention mean matches binomial model');
  retained.push({level:n,p:round(p,6),mean:round(sum/trials),expected:round(6*p),any:round(any/trials),allSix:round(all/trials),sameItemFiveResets:round(p**5),anyOf100Duplicates:round(1-(1-p)**100)});
}
for(let n=1;n<=94;n++)check(retention(n)>retention(n-1),'Retention monotonic until cap');
for(let n=0;n<=2000;n++)check(amp(n)>=0 && amp(n)<=0.5,'Bounded amplifier exponent');

// Purchase growth elasticity: n^2 costs => N~EXP^(1/3), amplifier => N^(1+a).
const feedback=[];
for(const period of [35,50,75])for(const a of [0,0.25,0.5,2,3]) {
  const gain=50/period*(1+a)/3;
  feedback.push({rewardPeriod:period,amplifierExponent:a,oneRunFeedback:round(gain),stableInLocalApproximation:gain<1});
}

// Causal progression proxy: equal EXP allocation, stat budget threshold vs P(D).
// No actual combat clocks, damage/healing, gear, bosses, loot, offers or offline.
// Each passed ordinary profile pays D^2; failed profiles pay nothing.
const tiers=[14,28,43,57,72,86,100];
function runProxy(account,{build,enemyPeriod=50,farm=100,compression=0,ampEnabled=true}) {
  let xp=0,depth=1,farmSpent=0,clears=0;
  const R=10-compression;
  const statBudget=d=>{
    const N=countPurchases(xp);
    return (1+N*(1+account.s)*Math.max(1,N)**(ampEnabled?amp(account.a):0))*(d>=2?build:1);
  };
  const pay=d=>{
    const progress=Math.min(100,Math.max(0,(depth-1)*100/69));
    const k=tiers.filter(t=>t<=progress).length;
    let pm=1;for(let j=1;j<=k;j++)pm*=1+j/100;
    xp+=d*d*1.5**account.e*pm;
  };
  for(let loc=0;loc<14;loc++)for(let stage=0;stage<10;stage++)for(let i=1;i<=R;i++){
    const slot=Math.ceil(10*i/R);
    const d=loc*70+1+69*(stage*10+slot)/100;
    while(statBudget(d)<enemy(d,enemyPeriod)&&farmSpent<farm&&clears>0){pay(depth);farmSpent++;}
    if(statBudget(d)<enemy(d,enemyPeriod))return {depth:Math.floor(depth),clears,farmSpent,xp};
    pay(d);depth=d;clears++;
  }
  return {depth:Math.floor(depth),clears,farmSpent,xp,censored:true};
}
function spend(account,policy){
  for(let i=0;i<500;i++){
    const candidates=[{key:'e',price:cost(10,1.5,account.e),gain:Math.log(1.5)*(1+amp(account.a))/3}];
    if(policy==='balanced') {
      candidates.push({key:'s',price:4*cost(25,5,account.s),gain:Math.log((account.s+2)/(account.s+1))});
      if(account.best>=280)candidates.push({key:'a',price:4*cost(1e6,50,account.a),gain:(amp(account.a+1)-amp(account.a))*Math.log(1000)});
    }
    const c=candidates.filter(c=>c.price<=account.cash).sort((a,b)=>b.gain/b.price-a.gain/a.price)[0];
    if(!c)return;
    account.cash-=c.price;account[c.key]++;
  }
  throw Error('Spending loop cap');
}
const trajectories=[];
for(const period of [35,50,75])for(const build of [1,3,10])for(const farm of [0,100,1000])for(const policy of ['expOnly','balanced']){
  const account={e:0,s:0,a:0,cash:0,best:0};
  let cumulative=0,firstPortableBudget=null,firstDepth200=null;
  const samples=[];
  for(let run=1;run<=100;run++){
    const r=runProxy(account,{build,farm});
    account.best=Math.max(account.best,r.depth);
    const payout=reward(r.depth,period);
    account.cash+=payout;cumulative+=payout;
    if(firstPortableBudget===null && account.cash>=1e4)firstPortableBudget=run;
    if(firstDepth200===null && r.depth>=200)firstDepth200=run;
    if([1,2,5,10,25,50,100].includes(run))samples.push({run,depth:r.depth,payout,farm:r.farmSpent,cashBeforeSpend:round(account.cash,2),censored:!!r.censored});
    spend(account,policy);
    if(!payout)break;
  }
  trajectories.push({period,build,farm,policy,firstPortableBudget,firstDepth200,samples});
}
const compression=[];
const difficultySensitivity=[];
for(const enemyPeriod of [40,50,60])for(const build of [1,3,10]) {
  const account={e:0,s:0,a:0,cash:0,best:0};
  const samples=[];
  for(let run=1;run<=100;run++) {
    const r=runProxy(account,{build,farm:100,enemyPeriod});
    account.best=Math.max(account.best,r.depth);account.cash+=reward(r.depth);
    if([1,10,100].includes(run))samples.push({run,depth:r.depth,cashBeforeSpend:round(account.cash,2)});
    spend(account,'balanced');
    if(r.depth<50)break;
  }
  difficultySensitivity.push({enemyPeriod,build,samples});
}
for(const c of [0,1,5,9])for(const farm of [0,100,1000]) {
  compression.push({reduction:c,farm,...runProxy({e:10,s:3,a:0},{build:3,farm,compression:c})});
}
const death=[0,1,3,5,7,10,20].map(n=>({level:n,multiplier:2**n,highVitalityReviveSeconds:100/2**n,nextPrice:cost(100,10,n)}));
const transfer=[];
for(const n of [1,5,10,25,50,100,299])for(const ratio of [10,100,10000]){
  const result=chain(100*ratio,Array.from({length:20},()=>({hp:[100,100,100]})),overkill(n),4);
  transfer.push({level:n,alpha:round(overkill(n)),hitOverTargetHp:ratio,kills:result.killed,clears:result.clears});
}
const offerProbability=(pool,useful,options)=>{
  let miss=1;for(let i=0;i<Math.min(options,pool);i++)miss*=(pool-useful-i)/(pool-i)>0?(pool-useful-i)/(pool-i):0;
  return 1-miss;
};
const offers=[10,25,50].flatMap(pool=>[3,4,5,7].map(options=>({pool,useful:2,options,probability:round(offerProbability(pool,2,options))})));
const result={date:'2026-10-09',seed:20261009,checks,retained,feedback,trajectories,difficultySensitivity,compression,death,transfer,offers,
  limits:['Not Unity gameplay or player-time forecast','Proxy has no boss gates, gear, real Power selection, combat or offline; not a rigorous bound on real depth','First portable budget is affordability before spending, not an owned portable or a predicted unlock time','Current reference-equivalent growth extrapolated above first Location for sensitivity only']};
writeFileSync(out,JSON.stringify(result,null,2)+'\n');
console.log(JSON.stringify({checks,scenarioCount:trajectories.length+difficultySensitivity.length,difficultySensitivity,report:out.pathname},null,2));
