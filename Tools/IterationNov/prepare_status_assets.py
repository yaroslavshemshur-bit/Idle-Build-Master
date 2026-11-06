"""Reproducible status art bindings/localization/coverage. Run from repository root."""
import csv, json, re, shutil, uuid
from pathlib import Path

repo=Path.cwd()
assets=repo/'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project'
audit=repo/'Docs/IterationNov/StatusEffectsAudit'
generated=Path('C:/Users/Ya/.codex/generated_images/01a1b179-fb2e-7f62-8282-1b52fc5e0d7a')
art={
 'slow':('exec-b34b8bc5-2fd4-4dd2-9d31-78b919d34bef.png',['P016.as','P021.as','enemy.cast.slow']),
 'evasion_web':('exec-01d51414-56c5-457d-991a-982a4e70c0b2.png',['P016.ev']),
 'vitality_down':('exec-ee749b42-2582-4e6d-a28a-f8b8515e4ab7.png',['P020.debuff']),
 'focus':('exec-917b170a-f5f2-4cf7-ae52-6c23753275a3.png',['enemy.cast.focus']),
 'accuracy_down':('exec-84e8f6c9-b356-4c71-a00b-16098daf2ed1.png',['enemy.cast.weaken']),
}
folder=assets/'Art/UI/StatusIcons';folder.mkdir(exist_ok=True)
def meta(path,body):
 p=Path(str(path)+'.meta')
 if not p.exists():p.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n'+body,encoding='utf-8')
 return re.search(r'guid: (\w+)',p.read_text()).group(1)
meta(folder,'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n')
catalog=assets/'Content/Authoring/Presentation/HeroScreenCatalog.asset'
text=catalog.read_text(encoding='utf-8-sig')
text=re.sub(r'^  text: .*\n    sprite: .*\n','',text,flags=re.M)
for name,(source,ids) in art.items():
 dest=folder/(name+'.png');shutil.copyfile(generated/source,dest)
 guid=meta(dest,'TextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n    sRGBTexture: 1\n  textureSettings:\n    filterMode: 1\n    aniso: 1\n    wrapU: 1\n    wrapV: 1\n    wrapW: 1\n  maxTextureSize: 256\n  textureType: 8\n  spriteMode: 1\n  spritePixelsToUnits: 100\n  spriteMeshType: 0\n  alphaUsage: 1\n  alphaIsTransparency: 1\n  textureCompression: 1\n  compressionQuality: 50\n')
 for id in ids:
  entry='  - id: '+id+'\n    text: \n    sprite: {fileID: 21300000, guid: '+guid+', type: 3}\n'
  pattern=r'^  - id: '+re.escape(id)+r'\n.*?(?=^  - id: |^  [a-zA-Z]|\Z)'
  if re.search(pattern,text,re.S|re.M):text=re.sub(pattern,lambda _:entry,text,flags=re.S|re.M)
  else:text=text.replace('  entries:\n','  entries:\n'+entry,1)
catalog.write_text(text,encoding='utf-8')
# Keep all nine languages complete. Labels use a fixed key order below.
keys=['state.kind.Timed','state.kind.Charges','state.kind.Barrier','state.kind.UntilCondition','state.kind.PreparedAction',
 'state.disposition.Neutral','state.disposition.Buff','state.disposition.Debuff','state.target','state.deadline',
 'state.end.encounter','state.end.hit','state.end.aim','state.end.mirror','state.end.target','state.end.stance','state.end.absorbed',
 'state.end.next.hit','state.end.timers','state.end.payments','state.end.action','state.end.ransom','state.end.hits','state.end.cooldown',
 'state.weapon.light','state.weapon.heavy','state.fortify','state.exposed']
labels={
 'en':'Timed|Charges|Barrier|Conditional|Preparation|State|Buff|Debuff|Target|Deadline|Until encounter ends|Until hit taken|Until hit or target changes|Next connected hit redirects when ready|Until target changes|Until stance changes|Until absorbed or encounter ends|Next connected hit|Independent timers|Scheduled damage payments|Next action|While payment is affordable|Direct hits remaining|Cooldown|Light attack|Heavy attack|Fortified|Exposed',
 'ru':'Временный|Заряды|Барьер|Условное|Подготовка|Состояние|Усиление|Ослабление|Цель|Срок|До конца встречи|До входящего попадания|До попадания или смены цели|При готовности следующее попадание перенаправляется|До смены цели|До смены стойки|До поглощения или конца встречи|Следующее попадание|Независимые таймеры|Отложенные выплаты урона|Следующее действие|Пока хватает опыта на оплату|Осталось прямых попаданий|Перезарядка|Лёгкая атака|Тяжёлая атака|Укрепление|Уязвимость',
 'es':'Temporal|Cargas|Barrera|Condicional|Preparación|Estado|Mejora|Debilitación|Objetivo|Vencimiento|Hasta el fin del encuentro|Hasta recibir un impacto|Hasta acertar o cambiar de objetivo|Al estar listo redirige el siguiente impacto|Hasta cambiar de objetivo|Hasta cambiar de postura|Hasta absorberse o terminar el encuentro|Siguiente impacto|Temporizadores independientes|Pagos de daño aplazado|Siguiente acción|Mientras se pueda pagar|Impactos directos restantes|Recarga|Ataque ligero|Ataque pesado|Fortificado|Expuesto',
 'pt-BR':'Temporário|Cargas|Barreira|Condicional|Preparação|Estado|Bônus|Penalidade|Alvo|Prazo|Até o fim do encontro|Até sofrer um acerto|Até acertar ou mudar de alvo|Quando pronto redireciona o próximo acerto|Até mudar de alvo|Até mudar de postura|Até absorver ou terminar o encontro|Próximo acerto|Temporizadores independentes|Parcelas de dano adiado|Próxima ação|Enquanto puder pagar|Acertos diretos restantes|Recarga|Ataque leve|Ataque pesado|Fortificado|Exposto',
 'de':'Zeitbegrenzt|Ladungen|Barriere|Bedingt|Vorbereitung|Zustand|Verstärkung|Schwächung|Ziel|Ablauf|Bis Kampfende|Bis zum eingehenden Treffer|Bis Treffer oder Zielwechsel|Bereit: nächster Treffer wird umgeleitet|Bis Zielwechsel|Bis Haltungswechsel|Bis verbraucht oder Kampfende|Nächster Treffer|Unabhängige Timer|Aufgeschobene Schadensraten|Nächste Aktion|Solange bezahlbar|Verbleibende direkte Treffer|Abklingzeit|Leichter Angriff|Schwerer Angriff|Verstärkt|Verwundbar',
 'fr':'Temporaire|Charges|Barrière|Conditionnel|Préparation|État|Bonus|Malus|Cible|Échéance|Jusqu’à la fin du combat|Jusqu’au prochain coup reçu|Jusqu’à toucher ou changer de cible|Prêt : redirige le prochain coup reçu|Jusqu’au changement de cible|Jusqu’au changement de posture|Jusqu’à absorption ou fin du combat|Prochain coup réussi|Durées indépendantes|Dégâts différés programmés|Prochaine action|Tant que le paiement est possible|Coups directs restants|Recharge|Attaque légère|Attaque lourde|Fortifié|Vulnérable',
 'zh-Hans':'限时|层数|护盾|条件状态|准备|状态|增益|减益|目标|到期|持续至战斗结束|直到受到命中|直到命中或更换目标|就绪后重定向下一次命中|直到更换目标|直到切换姿态|直到耗尽或战斗结束|下次命中|独立计时|预定延迟伤害|下次行动|经验足够支付时|剩余直接命中次数|冷却|轻攻击|重攻击|强化防御|易伤',
 'ja':'時間制|チャージ|バリア|条件付き|準備|状態|強化|弱体|対象|期限|戦闘終了まで|被弾するまで|命中または対象変更まで|準備完了時、次の命中を反射|対象変更まで|構え変更まで|消費または戦闘終了まで|次の命中|個別タイマー|遅延ダメージの予定|次の行動|支払い可能な間|残り直接命中数|クールダウン|軽攻撃|重攻撃|防御強化|無防備',
 'ko':'시간제|충전|보호막|조건부|준비|상태|강화|약화|대상|만료|전투 종료까지|피격 시까지|명중 또는 대상 변경까지|준비 완료 시 다음 명중을 전환|대상 변경까지|태세 변경까지|소진 또는 전투 종료까지|다음 명중|독립 타이머|예약된 지연 피해|다음 행동|비용 지불이 가능할 때|남은 직접 명중|재사용 대기|가벼운 공격|강한 공격|방어 강화|취약'
}
extras={
 'en':['Deferred death pending','Ready'], 'ru':['Ожидается отложенная гибель','Готово'],
 'es':['Muerte aplazada pendiente','Listo'], 'pt-BR':['Morte adiada pendente','Pronto'],
 'de':['Aufgeschobener Tod droht','Bereit'], 'fr':['Mort différée imminente','Prêt'],
 'zh-Hans':['等待延迟死亡','就绪'], 'ja':['遅延死が待機中','準備完了'], 'ko':['지연된 죽음 대기 중','준비 완료']}
keys+=['state.fatal','state.ready']
more={
 'en':['Payments','Ticks remaining','Progress','Exact amount'], 'ru':['Выплаты','Осталось тиков','Прогресс','Точная величина'],
 'es':['Pagos','Pulsos restantes','Progreso','Cantidad exacta'], 'pt-BR':['Parcelas','Pulsos restantes','Progresso','Valor exato'],
 'de':['Raten','Verbleibende Ticks','Fortschritt','Exakter Wert'], 'fr':['Versements','Pulsations restantes','Progression','Valeur exacte'],
 'zh-Hans':['次数','剩余跳数','进度','精确数值'], 'ja':['支払い回数','残り回数','進行度','正確な値'], 'ko':['지급 횟수','남은 틱','진행도','정확한 수치']}
keys+=['state.payments','state.ticks','state.progress','state.exact']
stun={
 'en':'Ordinary attacks are temporarily disabled.', 'ru':'Обычные атаки временно недоступны.',
 'es':'Los ataques normales están temporalmente desactivados.', 'pt-BR':'Ataques normais estão temporariamente indisponíveis.',
 'de':'Normale Angriffe sind vorübergehend nicht verfügbar.', 'fr':'Les attaques normales sont temporairement indisponibles.',
 'zh-Hans':'暂时无法进行普通攻击。', 'ja':'通常攻撃が一時的に使用できません。', 'ko':'일시적으로 일반 공격을 사용할 수 없습니다.'}
keys+=['state.stun.description']
traits={
 'en':'Thorns|Reflects 10% of resolved hit damage, then applies the attacker’s protection. Clear Mind reduces this reflection by 75%.|Deflection|10% chance to turn a hero attack against the hero. Disabled by Silence or Clear Mind.|Opening stun|The first connected hit stuns the hero for 1 second; once per encounter.',
 'ru':'Шипы|Отражает 10% урона попадания, затем применяется защита атакующего. Ясный разум уменьшает это отражение на 75%.|Перенаправление|С шансом 10% обращает атаку героя против него самого. Не действует под Сайленсом или против Ясного разума.|Оглушающий удар|Первое попадание оглушает героя на 1 секунду; один раз за встречу.',
 'es':'Espinas|Refleja el 10% del daño resuelto; después se aplica la protección del atacante. Mente clara reduce este reflejo un 75%.|Desvío|10% de probabilidad de volver un ataque del héroe contra él. Silencio y Mente clara lo impiden.|Aturdimiento inicial|El primer impacto aturde al héroe durante 1 segundo, una vez por encuentro.',
 'pt-BR':'Espinhos|Reflete 10% do dano resolvido; depois aplica a proteção do atacante. Mente clara reduz este reflexo em 75%.|Desvio|10% de chance de voltar o ataque do herói contra ele. Silêncio e Mente clara impedem o efeito.|Atordoamento inicial|O primeiro acerto atordoa o herói por 1 segundo, uma vez por encontro.',
 'de':'Dornen|Reflektiert 10% des aufgelösten Trefferschadens, danach wirkt der Schutz des Angreifers. Klarer Geist reduziert dies um 75%.|Umlenkung|10% Chance, einen Heldenangriff gegen den Helden zu lenken. Schweigen und Klarer Geist verhindern dies.|Eröffnungsbetäubung|Der erste Treffer betäubt den Helden für 1 Sekunde, einmal pro Kampf.',
 'fr':'Épines|Renvoie 10% des dégâts résolus, puis applique la protection de l’attaquant. Esprit clair réduit ce renvoi de 75%.|Déviation|10% de chances de retourner une attaque du héros contre lui. Silence et Esprit clair empêchent cet effet.|Étourdissement initial|Le premier coup réussi étourdit le héros pendant 1 seconde, une fois par combat.',
 'zh-Hans':'荆棘|反弹结算伤害的10%，然后应用攻击者的防御。清晰心智使此反伤降低75%。|偏转|有10%概率将英雄的攻击转向英雄自身。沉默或清晰心智可阻止此效果。|首次眩晕|首次命中使英雄眩晕1秒，每场战斗一次。',
 'ja':'棘|確定した命中ダメージの10%を反射し、その後攻撃者の防御を適用します。明晰な心で反射が75%減少します。|偏向|10%の確率で英雄の攻撃を自身に向けます。沈黙または明晰な心で無効化されます。|初撃の気絶|最初の命中で英雄を1秒間気絶させます。戦闘ごとに1回。',
 'ko':'가시|확정된 명중 피해의 10%를 반사한 뒤 공격자의 방어를 적용합니다. 맑은 정신은 이 반사를 75% 줄입니다.|편향|10% 확률로 영웅의 공격을 자신에게 돌립니다. 침묵 또는 맑은 정신으로 차단됩니다.|첫 타격 기절|첫 명중 시 영웅을 1초간 기절시킵니다. 전투당 한 번.'}
keys+=['trait.thorns','trait.thorns.description','trait.deflect','trait.deflect.description','trait.stun-on-hit','trait.stun-on-hit.description']
for lang,values in labels.items():
 values+='|'+'|'.join(extras[lang]+more[lang]+[stun[lang]])+'|'+traits[lang]
 values=values.split('|');assert len(values)==len(keys),(lang,len(values))
 path=assets/'Resources/Localization'/f'{lang}.json'
 raw=path.read_text(encoding='utf-8-sig');existing={x['key'] for x in json.loads(raw)['entries']}
 entries=[{'key':k,'text':v} for k,v in zip(keys,values) if k not in existing]
 if entries:raw=raw.replace('"entries": [','"entries": [\n'+',\n'.join('    '+json.dumps(e,ensure_ascii=False) for e in entries)+',',1)
 path.write_text(raw,encoding='utf-8')
# Delete the superseded projection, keeping query small.
path=assets/'Scripts/Application/HeroScreenQuery.cs';raw=path.read_text(encoding='utf-8-sig')
raw=re.sub(r'                /\* Legacy projection replaced by ReadActiveStates\..*?                \*/\n','',raw,flags=re.S)
path.write_text(raw,encoding='utf-8')
print('Installed',len(art),'generated PNGs; localized',len(keys),'labels in',len(labels),'languages.')
