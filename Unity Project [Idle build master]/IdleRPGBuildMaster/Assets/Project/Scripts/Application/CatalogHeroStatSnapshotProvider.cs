using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    // Compiles passive Power, equipped-item and procedural-affix modifiers into the shared stat graph.
    // Triggered and timed effects require the action/effect handlers and are never silently treated as passive.
    public sealed class CatalogHeroStatSnapshotProvider : IHeroStatSnapshotProvider
    {
        private readonly ContentCatalog _catalog;
        private readonly BalanceCatalog _balance;

        public CatalogHeroStatSnapshotProvider(ContentCatalog catalog, BalanceCatalog balance)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
        }

        public DerivedStats Resolve(GameState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            return Resolve(state.Run, state.Combat,state.Account);
        }

        public DerivedStats Resolve(RunState run, CombatState combat,AccountState account=null) => Resolver(run, combat,account).ResolveDerived();

        public GameNumber ResolvePrimary(RunState run, CombatState combat, PrimaryStatKind stat,AccountState account=null) =>
            Resolver(run, combat,account).Resolve((CombatStat)(int)stat);

        public IReadOnlyList<PrimaryParameterData> ReadPrimaryParameters(RunState run,CombatState combat,AccountState account=null)
        {
            var sources=new List<HeroStatSource>();
            var resolver=Resolver(run,combat,account,sources);
            var result=new List<PrimaryParameterData>();
            var baseline=PrimaryStatProgression.Resolve(run,_balance,account);
            var values=new[]{baseline.Strength,baseline.Vitality,baseline.Agility,baseline.Dexterity};
            for(int i=0;i<4;i++)
            {
                var selected=new List<HeroStatSource>();
                foreach(var source in sources)if(source.Modifier.Target==(CombatStat)i)selected.Add(source);
                result.Add(new PrimaryParameterData((PrimaryStatKind)i,resolver.Resolve((CombatStat)i),values[i],selected.AsReadOnly()));
            }
            return result.AsReadOnly();
        }

        private CombatStatResolver Resolver(RunState run, CombatState combat,AccountState account,List<HeroStatSource> sources=null)
        {
            if (run == null || combat == null) throw new ArgumentNullException();
            var modifiers = new List<StatModifier>();
            if(account!=null)for(int i=0;i<4;i++){int start=modifiers.Count;string id=ShopCatalog.Products[i];modifiers.Add(new StatModifier((CombatStat)i,StatModifierKind.Multiplier,account.ShopCatalog.StatFactor(account.Shop.Level(id))));Trace(sources,"shop",id,modifiers,start);}
            modifiers.Add(new StatModifier(CombatStat.Vitality,StatModifierKind.Multiplier,CollectionRules.FactorNumber(account,CollectionBonus.Vitality)));
            Trace(sources,"collections","",modifiers,modifiers.Count-1);
            if(sources!=null)for(int i=0;i<4;i++)
            {
                string suffix=ResetRules.StatSuffix((PrimaryStatKind)i);
                foreach(var id in new[]{suffix,"amp."+suffix})
                    if(ResetRules.Level(account,id)>0)sources.Add(new HeroStatSource("reset","reset.upgrade."+id+".name",
                        new StatModifier((CombatStat)i,StatModifierKind.Flat,GameNumber.Zero),ResetRules.Level(account,id)));
            }
            var powers = new List<ContentId>(run.OwnedPowers);
            powers.Sort();
            foreach (var powerId in powers)
            {
                if (!_catalog.Powers.TryGetValue(powerId, out var power))
                    throw new InvalidOperationException("Unknown owned Power: " + powerId);
                int start=modifiers.Count;
                var conditions=new List<string>();
                AddPassive(power.EffectIds, modifiers, combat,conditions);
                Trace(sources,"power",powerId.Value,modifiers,start,conditions);
            }
            var itemIds = new List<ulong>(run.EquippedItems.Values);
            itemIds.Sort();
            ProceduralGearGenerator gear = null;
            foreach (var id in itemIds)
            {
                ItemInstanceState item = null;
                foreach (var candidate in run.Inventory)
                    if (candidate.InstanceId == id) { item = candidate; break; }
                if (item == null || !_catalog.Items.TryGetValue(item.DefinitionId, out var definition))
                    throw new InvalidOperationException("Equipped item is absent from inventory or catalog.");
                int start=modifiers.Count;
                var conditions=new List<string>();
                AddPassive(definition.EffectIds, modifiers, combat,conditions);
                Trace(sources,"equipment",definition.Id.Value,modifiers,start,conditions);
                if (item.Procedural)
                {
                    gear = gear ?? new ProceduralGearGenerator(_catalog, _balance);
                    foreach (var affixId in item.AffixIds)
                    {
                        start=modifiers.Count;
                        modifiers.Add(gear.ResolveAffix(affixId, item.ItemLevel));
                        Trace(sources,"equipment",definition.Id.Value,modifiers,start);
                    }
                }
            }
            foreach (var active in combat.Effects)
                if (IsHeroOwned(combat, active.OwnerActorId))
                {
                    var effect = _catalog.Effects[active.DefinitionId];
                    if (effect.Operation != EffectOperation.ModifyStat || active.Stacks <= 0)
                        throw new NotSupportedException("Timed hero effect has no stat evaluator: " + effect.Id);
                    int start=modifiers.Count;
                    for (int i = 0; i < active.Stacks; i++)
                        modifiers.Add(new StatModifier(effect.StatTarget, effect.StatKind,
                            effect.Magnitude, effect.SourceStat));
                    Trace(sources,"effect",effect.Id.Value,modifiers,start,condition:"while_active");
                }
            return new CombatStatResolver(PrimaryStatProgression.Resolve(run, _balance,account),
                _balance, modifiers);
        }

        private static void Trace(List<HeroStatSource> sources,string category,string id,List<StatModifier> modifiers,int start,List<string> conditions=null,string condition="always")
        {
            if(sources==null)return;
            for(int i=start;i<modifiers.Count;i++)
                if(modifiers[i].Kind!=StatModifierKind.Multiplier||modifiers[i].Amount!=GameNumber.One)
                    sources.Add(new HeroStatSource(category,id,modifiers[i],condition:conditions==null?condition:conditions[i-start]));
        }

        private void AddPassive(IReadOnlyList<ContentId> effectIds, List<StatModifier> modifiers, CombatState combat,List<string> conditions)
        {
            foreach (var id in effectIds)
            {
                var effect = _catalog.Effects[id];
                if (effect.Trigger != EffectTrigger.Passive) continue;
                if (effect.Operation != EffectOperation.ModifyStat || effect.Probability != 1d)
                    throw new NotSupportedException("Unsupported passive effect operation: " + id);
                var magnitude = effect.Magnitude;
                if (effect.Basis == EffectBasis.PrimaryMissingHp)
                {
                    ActorState target = null;
                    foreach (var actor in combat.Actors)
                        if (!actor.IsHero && actor.Life == ActorLifeState.Alive &&
                            (target == null || actor.DistanceFromHero < target.DistanceFromHero ||
                             actor.DistanceFromHero == target.DistanceFromHero && actor.InstanceId < target.InstanceId)) target = actor;
                    var missing = target == null ? GameNumber.Zero : GameNumber.Max(GameNumber.Zero,
                        GameNumber.Min(GameNumber.One, GameNumber.One.Subtract(target.Hp.Divide(target.MaxHp))));
                    magnitude = GameNumber.One.Add(magnitude.Multiply(missing));
                }
                modifiers.Add(new StatModifier(effect.StatTarget, effect.StatKind,
                    magnitude, effect.SourceStat));
                conditions.Add(effect.Basis==EffectBasis.PrimaryMissingHp?"primary_missing_hp":"always");
            }
        }

        private static bool IsHeroOwned(CombatState combat, ulong actorId)
        {
            foreach (var actor in combat.Actors)
                if (actor.InstanceId == actorId) return actor.IsHero;
            throw new InvalidOperationException("Effect owner is absent from combat.");
        }
    }
}
