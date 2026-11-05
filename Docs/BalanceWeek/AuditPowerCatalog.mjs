import fs from 'node:fs';
import path from 'node:path';

const assets = 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project';
const raw = fs.readFileSync(path.join(assets, 'Content/Authoring/GameContent.asset'), 'utf8').replaceAll('\r\n','\n');
const items = (section) => {
  const found = raw.match(new RegExp('^  ' + section + ':\\n([\\s\\S]*?)(?=^  \\w+:|$(?![\\s\\S]))','m'));
  if (!found) throw Error(section);
  return new Map([...found[1].matchAll(/^  - id: ([^\n]+)\n([\s\S]*?)(?=^  - id: |$(?![\s\S]))/gm)].map(m => [m[1].trim(),m[2]]));
};
const effects = items('effects'), powers = items('powers');
const field = (record, key) => record.match(new RegExp('^\\s+' + key + ': (.+)$','m'))?.[1];
const triggers = 'Passive OnAttack OnHit OnMiss OnCrit OnKill OnDamageDealt OnIncomingAttack OnHitTaken OnBlock OnEvade OnDamageTaken OnDeath OnRevive OnEncounterStart OnEnemyDeath OnEncounterWin'.split(' ');
const operations = 'ModifyStat DealDamage Heal ApplyStatus DelayAttack RepeatAttack IgnoreBlock Revive SpawnEnemy ModifyReward RedirectAttack'.split(' ');
const stats = 'STR VIT AGI DEX MinDamage MaxDamage MaxHP Block Accuracy Evasion SpeedRating Regen'.split(' ');
const recipient = ['Legacy','Hero','HitTarget','IncomingSource','PrimaryEnemy'];
const basis = ['Authored','PrimaryMissingHp','ResolvedDamage','RecipientMitigatedDamage','MaxDamage'];
const value = e => Number(field(e,'coefficient')) * 10 ** Number(field(e,'exponent'));
const describe = e => [triggers[field(e,'trigger')], operations[field(e,'operation')], recipient[field(e,'recipient')], basis[field(e,'basis')], Number(field(e,'operation'))===0 ? stats[field(e,'statTarget')] + '/' + ['flat','multiply','convert'][field(e,'statKind')] + (field(e,'statKind')==='2' ? ' from '+stats[field(e,'sourceStat')] : '') : '', Number(value(e).toPrecision(8)), 'p='+field(e,'probability'),'duration='+field(e,'durationSeconds'),'cd='+field(e,'cooldownSeconds')].filter(x=>x!=='').join(' ');
const expSection = raw.split('  powerExpModifiers:\n')[1].split('  affixes:\n')[0];
const xp = new Map([...expSection.matchAll(/- powerId: (P\d+)\s+multiplier:\s+coefficient: (\d+)\s+exponent: ([-\d]+)/g)].map(m => [m[1], Number(m[2]) * 10 ** Number(m[3])]));
const rows = [], arts = new Map(), bundles=new Map();
for (const [id,record] of powers) {
  const ids=[...record.matchAll(/^    - ([^\n]+)/gm)].map(m=>m[1].trim());
  const descriptors=ids.map(k=>describe(effects.get(k)));
  const signature = ids.map(k=>effects.get(k).trim()).sort().join('|');
  bundles.set(signature,[...(bundles.get(signature)??[]),id]);
  if (+id.slice(1)>=26) {
    const e=effects.get(id+'.art').trim();
    arts.set(e,[...(arts.get(e)??[]),id]);
  }
  rows.push([id, ids.join(' + '), descriptors.join(' | '), xp.get(id) ?? 1]);
}
if(rows.length!==100) throw Error('Unexpected catalog size');
const csv = rows => rows.map(row=>row.map(x=>'"'+String(x).replaceAll('"','""')+'"').join(',')).join('\n')+'\n';
fs.writeFileSync('Docs/BalanceWeek/PowerCatalog100.csv', csv([['power','effect_ids','authored_effects','reward_exp_multiplier'],...rows]));
for (const [key,ids] of arts) console.log(ids.join('/'),describe('    ' + key));
console.log('Distinct whole bundles',bundles.size,'distinct arts',arts.size);
if (process.argv.includes('--candidates')) {
  const dir='Tools/Bots/results/power-cost-audit'; fs.mkdirSync(dir,{recursive:true});
  for (const [variant, template] of [['base',null],['accuracy','P018.as'],['speed','P018.as']]) {
    let catalog=raw;
    if(template) for(const id of ['P013','P020']) {
      const key=id+'.audit-cost';
      let effect=effects.get(template);
      if(variant==='accuracy') effect=effect.replace('statTarget: 10','statTarget: 8');
      catalog=catalog.replace('  powers:\n','  - id: '+key+'\n'+effect+'  powers:\n');
      const marker='  - id: '+id+'\n    effectIds:\n';
      if(!catalog.includes(marker)) throw Error(id);
      catalog=catalog.replace(marker,marker+'    - '+key+'\n');
    }
    fs.writeFileSync(path.join(dir,variant+'.asset'),catalog);
  }
}

