// CE03: deterministic data staging only. No Unity asset writes or gameplay execution.
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { readFileSync, writeFileSync, mkdirSync, mkdtempSync, copyFileSync, rmSync, realpathSync } from 'node:fs';
import { join, resolve, dirname, basename } from 'node:path';
import { tmpdir } from 'node:os';
import { fileURLToPath } from 'node:url';
import { spawnSync } from 'node:child_process';

export const repo = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
export const paths = {
  ledger: 'Docs/Content/World_01_04_Ledger.json',
  generator: 'Docs/Content/Tools/world_baseline.mjs',
  design: 'Docs/Content/Locations_02_04.md',
  world: 'Docs/GameDesign/06_World_and_First_Version.md',
  asset: 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Content/Authoring/GameContent.asset',
  schema: 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts/Authoring/GameContentAsset.cs',
};
export const outputDir = 'Docs/ContentExpansion/Fixtures/CE03';
export const read = path => readFileSync(join(repo, path), 'utf8');
export const sha = bytes => createHash('sha256').update(bytes).digest('hex');
export const canonicalSha = text => sha(String(text).replace(/\r\n/g, '\n'));
const json = value => JSON.stringify(value, null, 2) + '\n';
const pad = (n, length=2) => String(n).padStart(length, '0');
const roles = { B:'basic', F:'fast', A:'armored', S:'swarm', E:'elite-armored' };
const bossKeys = ['quarry-overseer', 'raider-captain', 'citadel-warden'];
const items = ['quarry-sigil', 'scout-charm', 'warden-heart'];

// Shortest roundtripping decimal representation of a ledger binary64 number, without UI rounding.
export function authored(value) {
  assert.ok(Number.isFinite(value));
  const [mantissa, power='0'] = String(value).toLowerCase().split('e');
  const [whole, fraction=''] = mantissa.split('.');
  let coefficient = BigInt(whole + fraction);
  let exponent = Number(power) - fraction.length;
  if (coefficient === 0n) return { coefficient:'0', exponent:'0' };
  while (coefficient % 10n === 0n) { coefficient /= 10n; exponent++; }
  return { coefficient:String(coefficient), exponent:String(exponent) };
}
export const number = value => Number(value.coefficient + 'e' + value.exponent);
export function sourceSlots(required) {
  assert.ok(Number.isInteger(required) && required >= 1 && required <= 10);
  return Array.from({length:required}, (_, i) => Math.ceil(10*(i+1)/required));
}

// Execute an exact byte copy of the accepted generator in a disposable directory: never overwrite the ledger.
export function reproduceLedger() {
  const before = readFileSync(join(repo, paths.ledger));
  const original = readFileSync(join(repo, paths.generator));
  const temporary = mkdtempSync(join(tmpdir(), 'ibm-ce03-ledger-'));
  try {
    const script = join(temporary, 'Tools', 'world_baseline.mjs');
    mkdirSync(dirname(script));
    copyFileSync(join(repo, paths.generator), script);
    assert.equal(sha(readFileSync(script)), sha(original));
    const result = spawnSync(process.execPath, [script], {encoding:'utf8'});
    assert.equal(result.status, 0, result.stderr);
    const generated = readFileSync(join(temporary, 'World_01_04_Ledger.json'));
    assert.deepEqual(JSON.parse(generated), JSON.parse(before), 'Accepted ledger must reproduce exactly as JSON values');
    assert.equal(sha(readFileSync(join(repo, paths.ledger))), sha(before));
    return { generatorSha256:sha(original), committedLedgerSha256:sha(before), generatedLedgerSha256:sha(generated),
      byteEqual:before.equals(generated), canonicalLfEqual:canonicalSha(before)===canonicalSha(generated), jsonEqual:true, generatorSummary:JSON.parse(result.stdout) };
  } finally {
    // Delete only the exact temporary directory created above, checked against the explicit temp parent.
    const target = realpathSync(temporary);
    assert.equal(dirname(target).toLowerCase(), realpathSync(tmpdir()).toLowerCase());
    assert.ok(basename(target).startsWith('ibm-ce03-ledger-'));
    rmSync(target, {recursive:true});
  }
}

// Narrow parser for the checked-in flat authoring YAML; it rejects missing sections/fields.
// This is an inventory reader, not a general YAML loader or a runtime content compiler.
export function baselineRows(text=read(paths.asset)) {
  const sections = new Map();
  const headers = [...text.matchAll(/^  (\w+):[^\r\n]*$/gm)];
  for (let i=0; i<headers.length; i++) {
    const block = text.slice(headers[i].index + headers[i][0].length, headers[i+1]?.index ?? text.length);
    const rows = [...block.matchAll(/^  - (?:id|encounterId): ([^\r\n]+)$/gm)];
    if (rows.length) sections.set(headers[i][1], rows.map((row,j) => ({
      id:row[1], text:block.slice(row.index, rows[j+1]?.index ?? block.length)
    })));
  }
  for (const section of ['locations','stages','encounters','enemies','bossCycles']) assert.ok(sections.has(section), section);
  return sections;
}
function scalar(row, field) {
  const match = row.text.match(new RegExp('^    '+field+': ([^\\r\\n]+)', 'm'));
  assert.ok(match, row.id + '/' + field);
  return match[1];
}
function list(row, field) {
  const value=scalar(row,field);
  assert.ok(value.startsWith('[') && value.endsWith(']'));
  return value.slice(1,-1).split(',').map(x=>x.trim()).filter(Boolean);
}
function yamlNumber(row, field) {
  const match=scalar(row,field).match(/^\{coefficient: (-?\d+), exponent: (-?\d+)\}$/);
  assert.ok(match, row.id+'/'+field);
  return Number(match[1]+'e'+match[2]);
}

const labels = [
  {en:'Iron Quarry',ru:'Железный карьер',boss:{en:'Quarry Overseer',ru:'Смотритель карьера'},
    roles:{B:['Quarry Worker','Рудокоп'],F:['Tunnel Runner','Бегун тоннелей'],A:['Quarry Guard','Страж карьера'],S:['Tunnel Runt','Тоннельный коротыш'],E:['Quarry Enforcer','Надзиратель']}},
  {en:'Raider Pass',ru:'Перевал налётчиков',boss:{en:'Raider Captain',ru:'Главарь налётчиков'},
    roles:{B:['Raider','Налётчик'],F:['Pass Scout','Разведчик перевала'],A:['Shield Raider','Щитоносец'],S:['Raider Runt','Мелкий налётчик'],E:['Veteran Raider','Ветеран налётчиков']}},
  {en:'Ash Citadel',ru:'Пепельная цитадель',boss:{en:'Citadel Warden',ru:'Хранитель цитадели'},
    roles:{B:['Citadel Soldier','Солдат цитадели'],F:['Ashblade','Пепельный клинок'],A:['Citadel Guard','Страж цитадели'],S:['Ash Runt','Пепельный коротыш'],E:['Inner Guard','Внутренний страж']}},
];

function buildLocation(location, locationIndex) {
  const id=location.id, loc=locationIndex+1, owner='CE'+pad(loc+7);
  const li='/locations/'+locationIndex;
  const enemies=[], encounters=[], stages=[], profiles=[], idManifest=[], runtimeMilestones=[], progressRewards=[];
  const reserve=(kind,id,source)=>idManifest.push({kind,id,source:paths.ledger+'#'+source});
  reserve('location',id,li+'/id');
  for (const [si, stage] of location.stages.entries()) {
    const stageId=id+'.stage-'+pad(stage.stage), sp=li+'/stages/'+si;
    const encounterIds=[];
    reserve('stage',stageId,sp+'/stage');
    for (const [pi, profile] of stage.profiles.entries()) {
      const pp=sp+'/profiles/'+pi, encounterId=id+'.encounter-'+pad(profile.progress,3);
      const enemyIds=[];
      reserve('encounter',encounterId,pp+'/id');
      for (const [ei, enemy] of profile.enemies.entries()) {
        const enemyId=id+'.slot-'+pad(profile.progress,3)+'.'+roles[enemy.role]+'-'+enemy.targetOrder;
        enemyIds.push(enemyId);
        reserve('enemy',enemyId,pp+'/enemies/'+ei);
        const [strength,vitality,agility,dexterity]=enemy.stats.map(authored);
        enemies.push({id:enemyId,usePrimaryAttributes:true,strength,vitality,agility,dexterity,
          distanceFromHero:enemy.targetOrder,stunDurationMultiplier:1,behaviorId:null,
          role:enemy.role,source:paths.ledger+'#'+pp+'/enemies/'+ei});
      }
      encounters.push({id:encounterId,enemyIds,expBudget:authored(profile.baseExp),
        sourceProfileId:profile.id,source:paths.ledger+'#'+pp});
      encounterIds.push(encounterId);
      profiles.push({sourceProfileId:profile.id,source:paths.ledger+'#'+pp,stageId,encounterId,
        sourceSlot:profile.progress-10*(stage.stage-1),progress:profile.progress,sourceDepth:profile.sourceDepth,itemLevel:profile.itemLevel,
        initialEnemyCount:enemyIds.length,perEnemyBaseExp:profile.baseExp/enemyIds.length});
    }
    stages.push({id:stageId,locationId:id,encounterIds,baseRequiredEncounters:10,isBossStage:false,
      composition:stage.composition,compressionCases:Array.from({length:10},(_,r)=>({required:r+1,sourceSlots:sourceSlots(r+1)})),
      farmEncounterId:encounterIds[9],offlineSourceSlot:10,offlineRequiresCompletedOrdinaryStage:true,
      proceduralChance:stage.proceduralChance,namedItemId:stage.stage===8?items[loc-2]:null,namedChance:stage.namedChance,
      source:paths.ledger+'#'+sp});
  }
  const boss=location.boss, bp=li+'/boss', bossEnemyId=id+'.'+bossKeys[loc-2], bossEncounterId=id+'.boss-encounter';
  const cycleId=id+'.'+bossKeys[loc-2]+'-cycle';
  const phaseIds=['normal','fortify','exposed'].map(p=>id+'.boss.'+p);
  reserve('stage',boss.id,bp+'/id');reserve('encounter',bossEncounterId,bp);
  reserve('enemy',bossEnemyId,bp+'/stats');reserve('bossCycle',cycleId,bp);
  for(const phaseId of phaseIds)reserve('bossPhase',phaseId,bp);
  const [strength,vitality,agility,dexterity]=boss.stats.map(authored);
  enemies.push({id:bossEnemyId,usePrimaryAttributes:true,strength,vitality,agility,dexterity,
    distanceFromHero:1,stunDurationMultiplier:boss.stunDurationCoefficient,behaviorId:cycleId,
    role:'Boss',source:paths.ledger+'#'+bp});
  encounters.push({id:bossEncounterId,enemyIds:[bossEnemyId],expBudget:authored(boss.baseExp),source:paths.ledger+'#'+bp});
  stages.push({id:boss.id,locationId:id,encounterIds:[bossEncounterId],baseRequiredEncounters:1,isBossStage:true,
    compressionApplies:false,offlineEligible:false,source:paths.ledger+'#'+bp});
  const milestone=(m,source)=>{runtimeMilestones.push(m);reserve('milestone',m.id,source);};
  for(const [mi,m] of location.milestones.entries()) {
    const mp=li+'/milestones/'+mi;
    if(m.kind==='progressReward') {
      progressRewards.push({...m,id:id+'.progress-depth-'+pad(m.depth,3),source:paths.ledger+'#'+mp,
        runtimeStorage:'existing Progress reward rules; integration CE12/CE13, not a new ProgressMilestoneKind'});
      reserve('progressReward',progressRewards.at(-1).id,mp);
      if(m.powerUnlock)milestone({id:id+'.unlock-'+m.powerUnlock,point:m.progress,kind:'UnlockPower',rewardId:m.powerUnlock,firstRunOnly:false,fixedOfferOptionIds:[]},mp+'/powerUnlock');
    }
    if(m.kind==='powerChoice')milestone({id:id+'.choice-depth-'+pad(m.depth,3),point:m.progress,kind:'PowerChoice',rewardId:null,firstRunOnly:false,fixedOfferOptionIds:[]},mp);
  }
  milestone({id:id+'.boss-access',point:100,kind:'BossAccess',rewardId:null,firstRunOnly:false,fixedOfferOptionIds:[]},bp);
  const cycle={id:cycleId,normalPhaseId:phaseIds[0],fortifyPhaseId:phaseIds[1],exposedPhaseId:phaseIds[2],
    normalDurationSeconds:boss.normal,exposedDurationSeconds:boss.exposed,fortifyBreakHits:boss.hits,
    normalBlockMultiplier:authored(1),fortifyBlockMultiplier:authored(boss.fortify),exposedBlockMultiplier:authored(boss.exposedBlock)};
  return {format:'IBM.CE03.WorldFixture.v1',packageTask:owner,location:{id,stageIds:stages.map(s=>s.id),progressUnits:100,progressStageCount:10,milestones:runtimeMilestones},
    stages,encounters,enemies,bossCycles:[cycle],profiles,progressRewards,idManifest,
    navigation:{requiresBossStageId:location.requiresBoss,scope:'currentRun',permanentDiscoveryBypassesGate:false,
      ordinaryStageOrder:stages.filter(s=>!s.isBossStage).map(s=>s.id),bossStageId:boss.id},
    boss:{source:paths.ledger+'#'+bp,stageId:boss.id,encounterId:bossEncounterId,enemyId:bossEnemyId,cycleId,
      depth:boss.depth,itemLevel:boss.itemLevel,baseExp:boss.baseExp,ratios:boss.ratios,
      rewardOncePerRun:boss.rewardOncePerRun,proceduralChance:boss.proceduralChance,
      grantsC003Credit:false,permanentUnlockOnceEver:true,permanentUpgradeGate:'boss'+loc,
      unlocksNextLocationId:loc===4?null:'location-'+pad(loc+1),requiresBossStageId:location.requiresBoss,
      finalBoundary:loc===4?{stopAutoPush:true,retainCompletedBossState:true,nextDestination:null}:null},
    labels:{location:{en:labels[loc-2].en,ru:labels[loc-2].ru},boss:labels[loc-2].boss,
      roles:Object.entries(labels[loc-2].roles).map(([code,[en,ru]])=>({code,en,ru}))},
    art:{source:paths.design+'#Scope and navigation',theme:labels[loc-2].en,
      reuse:'existing ordinary/armored goblin bodies and large shield-cycle boss body; palette/attachments supplied by CE15',
      backgroundAsset:null,backgroundStatus:'CE15 mapping pending; five future background concepts are not assigned to locations 02–04'}};
}

export function buildFixtures() {
  const ledger=JSON.parse(read(paths.ledger));
  const rows=baselineRows();
  const baseline={assetSha256:canonicalSha(read(paths.asset)),hashNormalization:"UTF8 text with CRLF normalized to LF; physical input SHA256 belongs to verification evidence",
    existingIds:Object.fromEntries([...rows].map(([kind,values])=>[kind,values.map(v=>v.id)])),
    sourceProfileMappings:[],maxPrimaryAbsoluteDifference:0,maxExpAbsoluteDifference:0,
    interpretation:'Location01 asset is immutable; recorded differences are its existing decimal rounding, never a request to regenerate it.'};
  const stageMap=new Map(rows.get('stages').map(x=>[x.id,x]));
  const encounterMap=new Map(rows.get('encounters').map(x=>[x.id,x]));
  const enemyMap=new Map(rows.get('enemies').map(x=>[x.id,x]));
  for(const stage of ledger.locations[0].stages) {
    const stageId='location-01.stage-'+pad(stage.stage);
    const ids=list(stageMap.get(stageId),'encounterIds');
    for(const [pi,profile] of stage.profiles.entries()) {
      const encounter=encounterMap.get(ids[pi]);const enemyIds=list(encounter,'enemyIds');
      baseline.maxExpAbsoluteDifference=Math.max(baseline.maxExpAbsoluteDifference,Math.abs(yamlNumber(encounter,'expBudget')-profile.baseExp));
      for(const [ei,id] of enemyIds.entries())
        for(const [statIndex,field] of ['strength','vitality','agility','dexterity'].entries())
          baseline.maxPrimaryAbsoluteDifference=Math.max(baseline.maxPrimaryAbsoluteDifference,Math.abs(yamlNumber(enemyMap.get(id),field)-profile.enemies[ei].stats[statIndex]));
      baseline.sourceProfileMappings.push({sourceProfileId:profile.id,stageId,encounterId:encounter.id,enemyIds});
    }
  }
  const packages=ledger.locations.slice(1).map((location,i)=>buildLocation(location,i+1));
  return {packages,baseline,sourceHashes:Object.fromEntries(Object.entries(paths).map(([key,path])=>[key,{path,sha256:canonicalSha(read(path)),normalization:"UTF8/LF"}]))};
}

export function validate(fixtures) {
  const {packages,baseline}=fixtures;
  assert.equal(packages.length,3);
  const namespaces={locations:'location',stages:'stage',encounters:'encounter',enemies:'enemy',bossCycles:'bossCycle',
    effects:'effect',powers:'power',items:'item',lootTables:'lootTable',rewardProfiles:'rewardProfile'};
  const ids=new Set(Object.entries(baseline.existingIds).flatMap(([kind,values])=>values.map(id=>(namespaces[kind]??kind)+':'+id)));
  const counts=[];
  for(const [index,packet] of packages.entries()) {
    assert.equal(packet.location.id,'location-'+pad(index+2));
    assert.equal(packet.profiles.length,100);assert.equal(packet.stages.length,11);
    assert.equal(packet.enemies.length,[241,311,361][index]);assert.equal(packet.encounters.length,101);
    for(const row of packet.idManifest){const key=row.kind+':'+row.id;assert.ok(!ids.has(key),'Duplicate ID '+key);ids.add(key);}
    const enemies=new Map(packet.enemies.map(e=>[e.id,e]));const encounters=new Map(packet.encounters.map(e=>[e.id,e]));
    for(const encounter of packet.encounters)for(const id of encounter.enemyIds)assert.ok(enemies.has(id),'Missing saved enemy reference '+id);
    for(const stage of packet.stages)for(const id of stage.encounterIds)assert.ok(encounters.has(id),'Missing saved encounter reference '+id);
    for(const stage of packet.stages.filter(s=>!s.isBossStage)) {
      assert.equal(stage.encounterIds.length,10);assert.equal(stage.farmEncounterId,stage.encounterIds[9]);
      for(const c of stage.compressionCases){assert.deepEqual(c.sourceSlots,sourceSlots(c.required));assert.equal(c.sourceSlots.at(-1),10);}
    }
    assert.equal(packet.boss.requiresBossStageId,'location-'+pad(index+1)+'.boss');
    assert.equal(packet.boss.depth,70*(index+2));
    assert.equal(packet.location.milestones.at(-1).kind,'BossAccess');
    assert.equal(packet.location.milestones.at(-1).point,100);
    assert.equal(packet.labels.roles.length,5);
    counts.push({locationId:packet.location.id,ordinaryProfiles:packet.profiles.length,ordinaryActors:packet.enemies.length-1,bosses:1});
  }
  assert.equal(counts.reduce((sum,c)=>sum+c.ordinaryActors,0),910);
  assert.equal(baseline.sourceProfileMappings.length,100);
  assert.ok(baseline.maxPrimaryAbsoluteDifference<=0.0000005001);
  assert.ok(baseline.maxExpAbsoluteDifference<=0.0000005001);
  return counts;
}
export function generatedFiles(fixtures) {
  const counts=validate(fixtures);
  const ledger=JSON.parse(read(paths.ledger));
  const old=ledger.locations[0];
  const comparison={source:paths.ledger,baselineLocationId:old.id,baselineAssetSha256:fixtures.baseline.assetSha256,
    changes:fixtures.packages.map((packet,i)=>({locationId:packet.location.id,packageTask:packet.packageTask,
      ordinaryProfiles:{baseline:100,new:packet.profiles.length},
      ordinaryActors:{baseline:old.stages.flatMap(s=>s.profiles).flatMap(p=>p.enemies).length,new:packet.enemies.length-1},
      stages:packet.stages.filter(s=>!s.isBossStage).map((s,si)=>({stage:si+1,baselineComposition:old.stages[si].composition,
        composition:s.composition,baselineEndDepth:old.stages[si].profiles[9].sourceDepth,
        endDepth:ledger.locations[i+1].stages[si].profiles[9].sourceDepth})),
      boss:{baseline:{depth:old.boss.depth,stats:old.boss.stats,normal:old.boss.normal,fortify:old.boss.fortify,hits:old.boss.hits,
        exposed:old.boss.exposed,exposedBlock:old.boss.exposedBlock},new:ledger.locations[i+1].boss},
      sameOrdinaryFormula:true,additionalLocationMultiplier:false,baselineIdsRenamed:[],
      fieldPrecision:'New primary/EXP inputs preserve ledger binary64 values as shortest decimal strings; existing Location01 six-decimal inputs are untouched.'}))};
  return new Map([
    ...fixtures.packages.map(p=>[p.location.id+'.json',json(p)]),
    ['baseline-01.json',json(fixtures.baseline)],
    ['comparison-01.json',json(comparison)],
    ['index.json',json({format:'IBM.CE03.WorldFixtureIndex.v1',sourceHashes:fixtures.sourceHashes,counts,
      packets:fixtures.packages.map(p=>({task:p.packageTask,locationId:p.location.id,path:p.location.id+'.json'})),
      total:{locations:3,ordinaryStages:30,bossStages:3,ordinaryProfiles:300,ordinaryActors:910,bosses:3},
      schemaBoundary:'Primary authoring inputs only; direct-stat fallback fields, loot records, Progress rewards and gates are supplied/verified by CE09–CE13. No production asset modified.'})],
  ]);
}
export function run(mode) {
  assert.ok(['--write','--check'].includes(mode),'Use --write or --check');
  const reproduction=reproduceLedger();const fixtures=buildFixtures();const files=generatedFiles(fixtures);
  if(mode==='--write')mkdirSync(join(repo,outputDir),{recursive:true});
  for(const [name,content] of files) {
    const path=join(repo,outputDir,name);
    if(mode==='--write')writeFileSync(path,content);
    else assert.equal(readFileSync(path,'utf8'),content,'Fixture bytes differ: '+name);
  }
  return {mode,node:process.version,counts:validate(fixtures),reproduction,
    files:Object.fromEntries([...files].map(([path,bytes])=>[outputDir+'/'+path,sha(bytes)]))};
}
if(process.argv[1] && resolve(process.argv[1])===fileURLToPath(import.meta.url))
  console.log(JSON.stringify(run(process.argv[2]),null,2));
