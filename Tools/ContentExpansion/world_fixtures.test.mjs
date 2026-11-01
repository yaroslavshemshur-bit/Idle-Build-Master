// Independent narrow data assertions; no combat/Unity/bot runner.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { repo, paths, read, outputDir, authored, number, sourceSlots, reproduceLedger,
  buildFixtures, generatedFiles, validate, baselineRows, canonicalSha } from './world_fixtures.mjs';

const ledger=JSON.parse(read(paths.ledger));
const fixtures=buildFixtures();
const roleCoefficients={B:[1,1,1,1],F:[.55,.65,1.8,1],A:[1.25,1.75,.35,.65],S:[.65,.65,1.55,1.15],E:[1.6875,2.3625,.4725,.8775]};
const compositions=[['AB','A','ABF','AA','FBB','ABB','ASS','E','AFF','AAB'],
  ['FF','FB','SSSS','AFF','FFF','SSSSSS','ABF','E','FFSS','AFF'],
  ['AAB','FFSS','AFF','SSSSSS','AA','ABFF','ASSS','E','AAFF','ABFSS']];
const fields=['strength','vitality','agility','dexterity'];
const near=(a,b)=>assert.ok(Math.abs(a-b)<=32*Number.EPSILON*Math.max(1,Math.abs(a),Math.abs(b)),a+' != '+b);
const clone=value=>structuredClone(value);
const pointer=source=>{
  const [file,part]=source.split('#');assert.equal(file,paths.ledger);
  return part.split('/').slice(1).reduce((value,key)=>value[key],ledger);
};

test('Unmodified accepted generator reproduces ledger bytes in isolation',()=>{
  const r=reproduceLedger();assert.equal(r.canonicalLfEqual,true);assert.equal(r.jsonEqual,true);
  assert.equal(r.generatorSummary.checks,1247);assert.equal(r.generatorSummary.normalProfiles,400);
});

test('Document equations and role coefficients are the independent oracle',()=>{
  const doc=read(paths.design);
  for(const equation of ['P = 10*(s-1)+j','L = 70*(loc-1)+1+69*P/100',
    'BasePrimary(L) = 4.306533075*(10^((L-1)/50)-1)',
    'EnemyStat = BasePrimary(L)*RoleCoefficient/sqrt(N)','BattleBaseEXP = L^2','ItemLevel = floor(L)'])assert.ok(doc.includes(equation));
  const rows=[...doc.matchAll(/^\| ([BFASE]) \| [^|]+\| ([\d.]+) \| ([\d.]+) \| ([\d.]+) \| ([\d.]+) \|$/gm)];
  assert.equal(rows.length,5);
  for(const [,role,...values] of rows)assert.deepEqual(values.map(Number),roleCoefficients[role]);
});

for(const [index,packet] of fixtures.packages.entries()) {
  const loc=index+2;
  test(packet.location.id+': exact doc/ledger counts, P/L/stat/EXP/ItemLevel parity',()=>{
    assert.equal(packet.profiles.length,100);assert.equal(packet.stages.length,11);
    assert.equal(packet.enemies.length-1,[240,310,360][index]);
    assert.equal(packet.encounters.length,101);assert.equal(packet.bossCycles.length,1);
    const enemies=new Map(packet.enemies.map(e=>[e.id,e]));
    const encounters=new Map(packet.encounters.map(e=>[e.id,e]));
    for(const stage of packet.stages.filter(s=>!s.isBossStage)) {
      const stageNumber=Number(stage.id.slice(-2));assert.equal(stage.composition,compositions[index][stageNumber-1]);
      for(const [slotIndex,encounterId] of stage.encounterIds.entries()) {
        const p=packet.profiles.find(p=>p.encounterId===encounterId),raw=pointer(p.source);
        const progress=10*(stageNumber-1)+slotIndex+1,depth=70*(loc-1)+1+69*progress/100;
        assert.equal(p.progress,progress);assert.equal(p.sourceSlot,slotIndex+1);assert.equal(p.sourceDepth,depth);
        assert.equal(p.itemLevel,Math.floor(depth));assert.equal(raw.sourceDepth,depth);assert.equal(raw.baseExp,depth**2);
        const encounter=encounters.get(encounterId),count=stage.composition.length;
        assert.equal(number(encounter.expBudget),raw.baseExp);assert.equal(encounter.enemyIds.length,count);
        near(p.perEnemyBaseExp*count,raw.baseExp);
        for(const [ei,id] of encounter.enemyIds.entries()) {
          const e=enemies.get(id);assert.equal(e.role,stage.composition[ei]);assert.equal(e.distanceFromHero,ei+1);
          assert.equal(e.usePrimaryAttributes,true);assert.equal(e.stunDurationMultiplier,1);
          const base=4.306533075*(10**((depth-1)/50)-1);
          fields.forEach((f,stat)=>{
            near(number(e[f]),base*roleCoefficients[e.role][stat]/Math.sqrt(count));
            assert.equal(number(e[f]),raw.enemies[ei].stats[stat],'No ledger precision lost');
          });
        }
      }
    }
  });
  test(packet.location.id+': all R, farm source10, Stage8 E and independent loot hints',()=>{
    for(const [si,stage] of packet.stages.filter(s=>!s.isBossStage).entries()) {
      assert.equal(stage.farmEncounterId,stage.encounterIds[9]);assert.equal(stage.offlineSourceSlot,10);
      assert.equal(stage.offlineRequiresCompletedOrdinaryStage,true);
      assert.equal(stage.proceduralChance,si===7?.35:.2);
      if(si===7){assert.equal(stage.composition,'E');assert.equal(stage.namedChance,.05);assert.ok(stage.namedItemId);}
      else {assert.equal(stage.namedItemId,null);assert.equal(stage.namedChance,0);}
      for(const c of stage.compressionCases) {
        assert.equal(new Set(c.sourceSlots).size,c.required);assert.equal(c.sourceSlots.at(-1),10);
        c.sourceSlots.forEach((slot,i)=>assert.equal(slot,Math.ceil(10*(i+1)/c.required)));
      }
    }
    const boss=packet.stages[10];assert.equal(boss.compressionApplies,false);assert.equal(boss.offlineEligible,false);
  });
  test(packet.location.id+': exact boss stats/phases/gates and terminal ordinary distinction',()=>{
    const expected=[{ratios:[1.1,2.4,.8,1.1],normal:6,fortify:3,hits:12,exposed:6,block:.25},
      {ratios:[1.3,1.8,1.4,1.3],normal:8,fortify:2,hits:10,exposed:5,block:.5},
      {ratios:[1.35,2.5,.85,1.25],normal:6,fortify:4,hits:20,exposed:8,block:.2}][index];
    const e=packet.enemies.find(e=>e.id===packet.boss.enemyId),cycle=packet.bossCycles[0];
    assert.equal(packet.boss.depth,70*loc);assert.equal(packet.boss.itemLevel,70*loc);
    assert.equal(packet.boss.baseExp,(70*loc)**2);assert.deepEqual(packet.boss.ratios,expected.ratios);
    fields.forEach((f,i)=>assert.equal(number(e[f]),ledger.locations[loc-1].boss.stats[i]));
    assert.equal(e.stunDurationMultiplier,.2);assert.equal(e.behaviorId,cycle.id);
    assert.equal(cycle.normalDurationSeconds,expected.normal);assert.equal(cycle.exposedDurationSeconds,expected.exposed);
    assert.equal(cycle.fortifyBreakHits,expected.hits);assert.equal(number(cycle.normalBlockMultiplier),1);
    assert.equal(number(cycle.fortifyBlockMultiplier),expected.fortify);assert.equal(number(cycle.exposedBlockMultiplier),expected.block);
    assert.equal(new Set([cycle.normalPhaseId,cycle.fortifyPhaseId,cycle.exposedPhaseId]).size,3);
    assert.equal(packet.navigation.requiresBossStageId,'location-0'+(loc-1)+'.boss');
    assert.equal(packet.navigation.scope,'currentRun');assert.equal(packet.navigation.permanentDiscoveryBypassesGate,false);
    assert.equal(packet.boss.rewardOncePerRun,true);assert.equal(packet.boss.permanentUnlockOnceEver,true);
    assert.equal(packet.boss.grantsC003Credit,false);assert.equal(packet.boss.permanentUpgradeGate,'boss'+loc);
    assert.equal(packet.boss.unlocksNextLocationId,loc===4?null:'location-0'+(loc+1));
    assert.equal(packet.profiles.at(-1).sourceDepth,packet.boss.depth);
    assert.notEqual(packet.profiles.at(-1).encounterId,packet.boss.encounterId);
  });
}

test('Milestones: exact unlocks/choices, 21 later Progress tiers, terminal BossAccess',()=>{
  const [l2,l3,l4]=fixtures.packages;
  assert.deepEqual(l2.location.milestones.filter(m=>m.kind==='UnlockPower').map(m=>[m.rewardId,m.point]),[['P011',14],['P012',28],['P013',43]]);
  assert.deepEqual(fixtures.packages.flatMap(p=>p.location.milestones.filter(m=>m.kind==='PowerChoice').map(m=>[p.location.id,m.point])),[['location-02',44],['location-03',15],['location-03',87],['location-04',58]]);
  const tiers=fixtures.packages.flatMap(p=>p.progressRewards);assert.equal(tiers.length,21);
  assert.deepEqual(tiers.map(t=>t.depth),Array.from({length:21},(_,i)=>80+10*i));
  for(const t of tiers){near(t.expFactor,1+t.depth/1000);assert.deepEqual(pointer(t.source).expFactor,t.expFactor);}
  for(const p of [l2,l3,l4]){
    assert.deepEqual(p.location.milestones.at(-1),{id:p.location.id+'.boss-access',point:100,kind:'BossAccess',rewardId:null,firstRunOnly:false,fixedOfferOptionIds:[]});
    assert.equal(p.progressRewards.at(-1).progress,100);assert.ok(p.location.milestones.every(m=>['UnlockPower','PowerChoice','BossAccess'].includes(m.kind)));
  }
});

test('Compression crossing retains milestone order without treating Stage10 as boss victory',()=>{
  for(const p of fixtures.packages)for(let r=1;r<=10;r++) {
    let from=0;const reached=[];
    const milestones=[...p.progressRewards.map(m=>({point:m.progress,kind:'progressReward'})),...p.location.milestones];
    for(let s=0;s<10;s++)for(const slot of sourceSlots(r)) {
      const through=10*s+slot;
      reached.push(...milestones.filter(m=>m.point>from&&m.point<=through));from=through;
    }
    assert.equal(reached.length,milestones.length);
    assert.equal(reached.filter(m=>m.kind==='BossAccess').length,1);
    assert.equal(from,100);
  }
});

test('All runtime IDs/source references are explicit, unique, resolvable and ordered',()=>{
  validate(fixtures);
  for(const p of fixtures.packages) {
    for(const row of p.idManifest)assert.notEqual(pointer(row.source),undefined);
    assert.deepEqual(p.location.stageIds,p.stages.map(s=>s.id));
    assert.deepEqual(p.navigation.ordinaryStageOrder,p.stages.filter(s=>!s.isBossStage).map(s=>s.id));
    const manifested=new Set(p.idManifest.map(r=>r.kind+':'+r.id));
    for(const kind of ['stage','encounter','enemy','bossCycle'])for(const row of p[{stage:'stages',encounter:'encounters',enemy:'enemies',bossCycle:'bossCycles'}[kind]])assert.ok(manifested.has(kind+':'+row.id));
  }
});

test('Location01 IDs/100 source mappings and existing six-decimal differences preserved',()=>{
  const rows=baselineRows(),b=fixtures.baseline;
  for(const key of ['locations','stages','encounters','enemies','bossCycles'])assert.deepEqual(b.existingIds[key],rows.get(key).map(r=>r.id));
  assert.equal(b.existingIds.locations.length,1);assert.equal(b.existingIds.stages.length,11);
  assert.equal(b.existingIds.encounters.length,101);assert.equal(b.existingIds.enemies.length,241);
  assert.equal(b.sourceProfileMappings.length,100);
  assert.equal(b.sourceProfileMappings[0].encounterId,'location-01.encounter-001');
  assert.equal(b.sourceProfileMappings.at(-1).encounterId,'location-01.encounter-100');
  assert.ok(b.maxPrimaryAbsoluteDifference<=.0000005001);assert.ok(b.maxExpAbsoluteDifference<=.0000005001);
});

test('CE14 labels: 3 locations / 15 roles / 3 bosses; no invented background mapping',()=>{
  assert.equal(fixtures.packages.flatMap(p=>p.labels.roles).length,15);
  for(const p of fixtures.packages) {
    for(const label of [p.labels.location,p.labels.boss,...p.labels.roles])assert.ok(label.ru&&label.en);
    assert.equal(p.art.backgroundAsset,null);assert.ok(p.art.theme);
  }
  assert.deepEqual(fixtures.packages[2].boss.finalBoundary,{stopAutoPush:true,retainCompletedBossState:true,nextDestination:null});
});

test('AuthoredNumber preserves shortest ledger doubles without six-decimal rounding',()=>{
  for(const value of [0,1,.47250000000000003,1.1400000000000001,2849.6998794137835,4093234.758714263,1e-20,1e30])assert.equal(number(authored(value)),value);
  assert.throws(()=>authored(Infinity));
});

for(const [fault,mutate] of [
  ['duplicate ID',f=>f.packages[0].idManifest.push(f.packages[0].idManifest[0])],
  ['collision with preserved Location01 ID',f=>{f.packages[0].idManifest.find(r=>r.kind==='enemy').id=f.baseline.existingIds.enemies[0];}],
  ['unknown saved enemy reference',f=>f.packages[0].encounters[0].enemyIds[0]='missing.enemy'],
  ['unknown saved encounter reference',f=>f.packages[0].stages[0].encounterIds[0]='missing.encounter'],
  ['wrong farm source',f=>f.packages[0].stages[0].farmEncounterId=f.packages[0].stages[0].encounterIds[0]],
  ['compression final slot',f=>f.packages[0].stages[0].compressionCases[0].sourceSlots=[9]],
  ['gate skip',f=>f.packages[1].boss.requiresBossStageId='location-01.boss'],
])test('Rejects '+fault,()=>{const changed=clone(fixtures);mutate(changed);assert.throws(()=>validate(changed));});

test('Outputs regenerate byte-identically; all checked-in packets match the generator',()=>{
  const first=generatedFiles(fixtures),second=generatedFiles(buildFixtures());
  assert.deepEqual(first,second);
  for(const [path,bytes] of first)assert.equal(readFileSync(join(repo,outputDir,path),'utf8'),bytes);
});

test('Source hashes are stable across Windows CRLF and LF checkouts',()=>{
  const text=read(paths.generator).replace(/\r\n/g,'\n');
  assert.equal(canonicalSha(text),canonicalSha(text.replace(/\n/g,'\r\n')));
});
