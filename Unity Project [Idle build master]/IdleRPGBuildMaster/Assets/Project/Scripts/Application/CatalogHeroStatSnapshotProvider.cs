using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    // Compiles passive Power, equipped-item and procedural-affix modifiers into the shared stat graph.
    // Triggered and timed effects require the action/effect handlers and are never silently treated as passive.
    public sealed class CatalogHeroStatSnapshotProvider : IHeroStatSnapshotProvider
    {
        private readonly StatMultiplierCache _multipliers = new StatMultiplierCache();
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

        internal CombatStatResolver CreateResolver(GameState state) => Resolver(state.Run, state.Combat, state.Account);

        public GameNumber ResolvePrimary(RunState run, CombatState combat, PrimaryStatKind stat,AccountState account=null) =>
            Resolver(run, combat,account).Resolve((CombatStat)(int)stat);

        public IReadOnlyList<PrimaryParameterData> ReadPrimaryParameters(RunState run, CombatState combat, AccountState account = null) =>
            ReadPrimaryParameters(run, combat, account, out _);

        internal IReadOnlyList<PrimaryParameterData> ReadPrimaryParameters(RunState run, CombatState combat,
            AccountState account, out CombatStatResolver resolver)
            => ReadPrimaryParameters(run,combat,account,out resolver,out _);
        internal IReadOnlyList<PrimaryParameterData> ReadPrimaryParameters(RunState run,CombatState combat,AccountState account,
            out CombatStatResolver resolver,out List<HeroStatSource> sources)
        {
            sources=new List<HeroStatSource>();
            resolver = Resolver(run, combat, account, sources, out var baseline);
            var result=new List<PrimaryParameterData>();
            var values=new[]{baseline.Strength,baseline.Vitality,baseline.Agility,baseline.Dexterity};
            for(int i=0;i<4;i++)
            {
                var selected=new List<HeroStatSource>();
                foreach(var source in sources)if(source.Modifier.Target==(CombatStat)i)selected.Add(source);
                run.PurchasedStats.TryGetValue(PrimaryStatProgression.Id((PrimaryStatKind)i),out long count);
                string suffix=ResetRules.StatSuffix((PrimaryStatKind)i);
                result.Add(new PrimaryParameterData((PrimaryStatKind)i,resolver.Resolve((CombatStat)i),values[i],selected.AsReadOnly(),
                    count,ResetRules.Growth(count,(PrimaryStatKind)i,account),GameNumber.FromInt64(1L+ResetRules.Level(account,suffix)),
                    ResetRules.AmplifierExponent(ResetRules.Level(account,"amp."+suffix),account?.ResetTuning)));
            }
            return result.AsReadOnly();
        }

        private CombatStatResolver Resolver(RunState run, CombatState combat, AccountState account) =>
            Resolver(run, combat, account, null, out _);

        private CombatStatResolver Resolver(RunState run, CombatState combat, AccountState account,
            List<HeroStatSource> sources, out PrimaryAttributes baseline)
        {
            if (run == null || combat == null) throw new ArgumentNullException();
            var modifiers = BuildModifiers(run, combat, account, sources, out _);
            AppendActive(modifiers, combat, sources, account);
            AppendCombatBoost(modifiers,account,sources);
            baseline = PrimaryStatProgression.Resolve(run, _balance, account);
            return new CombatStatResolver(baseline, _balance, modifiers, _multipliers, AttackRateFactor(run, combat,sources), hero: true);
        }

        // The timeline owns immutable copies of the run and account for one advance.
        // Missing-HP passives still evaluate against the current target on every resolution.
        internal Func<CombatState, CombatStatResolver> BindCombatBuild(RunState run, AccountState account)
        {
            var primary = PrimaryStatProgression.Resolve(run, _balance, account);
            var baseline = BuildModifiers(run, new CombatState(), account, null, out bool targetDependent);
            var inputs = new List<(ContentId definition, int stacks)>();
            CombatStatResolver cached = null;
            bool ownsMolt = run.OwnedPowers.Contains(new ContentId("N17"));
            int cachedMolts = 0;
            long petRevision = -1;
            return combat =>
            {
                long currentPetRevision = combat.PetBattle?.ModifierRevision ?? 0;
                if (currentPetRevision != petRevision) { petRevision = currentPetRevision; cached = null; }
                int currentMolts = ownsMolt ? combat.Molts : 0;
                if (currentMolts != cachedMolts) { cachedMolts = currentMolts; cached = null; }
                bool sealedPassive = combat.Actors.Exists(a => a.IsHero && !string.IsNullOrEmpty(a.SealedPassive.Value));
                bool canCache = !targetDependent && !sealedPassive;
                if (canCache)
                {
                    // Expiry timestamps and instance IDs do not affect stat values.
                    // Keep every ordered definition and stack count, including duplicates.
                    int count = 0;
                    foreach (var active in combat.Effects)
                    {
                        if (!IsHeroOwned(combat, active.OwnerActorId)) continue;
                        var input = (active.DefinitionId, active.Stacks);
                        if (count == inputs.Count) { inputs.Add(input); cached = null; }
                        else if (inputs[count] != input) { inputs[count] = input; cached = null; }
                        count++;
                    }
                    if (inputs.Count != count)
                    {
                        inputs.RemoveRange(count, inputs.Count - count);
                        cached = null;
                    }
                    if (cached != null) return cached;
                }
                cached = null;
                var modifiers = !canCache || currentMolts != 0 || combat.PetBattle?.Abilities.Count > 0
                    ? BuildModifiers(run, combat, account, null, out _) : new List<StatModifier>(baseline);
                AppendActive(modifiers, combat, null, account);
                AppendCombatBoost(modifiers,account);
                var resolver = new CombatStatResolver(primary, _balance, modifiers, _multipliers, AttackRateFactor(run, combat), hero: true);
                if (canCache) cached = resolver;
                return resolver;
            };
        }

        private double AttackRateFactor(RunState run, CombatState combat,List<HeroStatSource> sources=null)
        {
            double rate=1;
            void Factor(string category,string id,double factor)
            {
                rate*=factor;
                if(sources!=null&&factor!=1)sources.Add(new HeroStatSource(category,id,new StatModifier(CombatStat.AttackSpeedRating,StatModifierKind.Multiplier,ResetRules.FromDouble(factor)),condition:"frequency"));
            }
            var hero = combat.Actors.Find(actor => actor.IsHero);
            if (combat.Active && run.OwnedPowers.Contains(new ContentId("N85")) && !ReviewPowers.AfterLowStart(combat, hero))
                Factor("power", "N85", .5);
            if (run.OwnedPowers.Contains(new ContentId("N87")) && ReviewPowers.HasRhythm(combat, hero))
                Factor("power", "N87", 1.2);
            if(combat.Momentum>0)Factor("power","A02",1+combat.Momentum*_balance.Require(new ContentId("power.momentum.step.A02"),BalanceValueKind.Number).Number.ToBoundedDouble());
            foreach(var active in combat.Effects)
                if(IsHeroOwned(combat,active.OwnerActorId)&&_catalog.Effects[active.DefinitionId].Basis==EffectBasis.AttackFrequency)
                    Factor("effect",active.DefinitionId.Value,_catalog.Effects[active.DefinitionId].Magnitude.ToBoundedDouble());
            if(run.OwnedPowers.Contains(new ContentId("N32")))Factor("power","N32",1+(1-HpFraction(combat).ToBoundedDouble())*_balance.Require(new ContentId("power.tune.N32.frequency"),BalanceValueKind.Number).Number.ToBoundedDouble());
            if(run.OwnedPowers.Contains(new ContentId("P020"))&&_catalog.Powers.ContainsKey(new ContentId("A01")))
                Factor("power","P020",_balance.Require(new ContentId("power.tune.P020.frequency"),BalanceValueKind.Number).Number.ToBoundedDouble());
            return rate;
        }

        private static GameNumber HpFraction(CombatState combat)
        {
            var hero = combat.Actors.Find(a => a.IsHero);
            return hero == null || hero.MaxHp.IsZero ? GameNumber.One : hero.Hp.Divide(hero.MaxHp);
        }

        internal GameNumber ReserveMultiplier(RunState run)
        {
            if (run.Exp.IsZero) return GameNumber.One;
            const int purchasesAtCap = 500;
            var threshold = GameNumber.Zero;
            for (int i = 0; i < 4; i++)
            {
                var stat = (PrimaryStatKind)i;
                run.PurchasedStats.TryGetValue(PrimaryStatProgression.Id(stat), out long owned);
                if (owned > long.MaxValue - purchasesAtCap) continue;
                var cost = StatPurchaseQuote.TotalCost(stat, owned, purchasesAtCap, _balance);
                threshold = threshold.IsZero ? cost : GameNumber.Min(threshold, cost);
            }
            if (threshold.IsZero) return GameNumber.One;
            var cap = _catalog.Effects[new ContentId("N53.reserve")].Magnitude;
            if (run.Exp.CompareTo(threshold) >= 0) return cap;
            return GameNumber.One.Add(run.Exp.Divide(threshold).Multiply(cap.Subtract(GameNumber.One)));
        }

        private List<StatModifier> BuildModifiers(RunState run, CombatState combat, AccountState account,
            List<HeroStatSource> sources, out bool targetDependent)
        {
            targetDependent = false;
            var modifiers = new List<StatModifier>();
            var petBonuses = PetBattleState.Passive(account?.Pets, combat);
            AppendPetModifiers(petBonuses, modifiers, sources);
            AppendPetWindows(account?.Pets, combat, petBonuses, modifiers, sources);
            // Hero-only base; enemy regeneration continues to use the shared baseline.
            var heroRegen=new ContentId("combat.hero.regen.base");
            if(_balance.Contains(heroRegen))
                modifiers.Add(new StatModifier(CombatStat.RegenPerSecond,StatModifierKind.Flat,
                    _balance.Require(heroRegen,BalanceValueKind.Number).Number.Subtract(
                        _balance.Require(new ContentId("combat.regen.base"),BalanceValueKind.Number).Number)));

            if(account!=null)for(int i=0;i<4;i++){int start=modifiers.Count;string id=ShopCatalog.Products[i];modifiers.Add(new StatModifier((CombatStat)i,StatModifierKind.Multiplier,account.ShopCatalog.StatFactor(account.Shop.Level(id))));Trace(sources,"shop",id,modifiers,start);}
            if(account!=null&&account.Shop.BundleMultiplier!=GameNumber.One)
            {
                modifiers.Add(new StatModifier(CombatStat.Strength,StatModifierKind.Multiplier,account.Shop.BundleMultiplier));
                Trace(sources,"bundle","",modifiers,modifiers.Count-1);
            }
            if(account!=null)
                foreach(CombatStat stat in (CombatStat[])Enum.GetValues(typeof(CombatStat)))
                {
                    if(stat==CombatStat.ExperienceMultiplier||stat==CombatStat.AttackFrequency)continue;
                    var factor=account.SkinBonuses.Factor(account.Skins,stat);
                    if(factor==GameNumber.One)continue;
                    int start=modifiers.Count;
                    modifiers.Add(new StatModifier(stat,StatModifierKind.Multiplier,factor));
                    Trace(sources,"skins","owned",modifiers,start);
                }
            foreach(var bonus in new[]{CollectionBonus.Strength,CollectionBonus.Vitality,CollectionBonus.Agility,CollectionBonus.Dexterity,CollectionBonus.Accuracy,CollectionBonus.Block,CollectionBonus.Regen,CollectionBonus.Evasion,CollectionBonus.MaxDamage})
            {
                var stat=bonus==CollectionBonus.Regen?CombatStat.RegenPerSecond:(CombatStat)Enum.Parse(typeof(CombatStat),bonus.ToString());
                modifiers.Add(new StatModifier(stat,StatModifierKind.Multiplier,CollectionRules.FactorNumber(account,bonus)));
                Trace(sources,"collections","",modifiers,modifiers.Count-1);
            }
            for(int i=0;i<4;i++)
            {
                string suffix=ResetRules.StatSuffix((PrimaryStatKind)i);
                int start=modifiers.Count;
                modifiers.Add(new StatModifier((CombatStat)i,StatModifierKind.Multiplier,GameNumber.FromInt64(1L+ResetRules.Level(account,suffix))));
                Trace(sources,"reset","reset.upgrade."+suffix+".name",modifiers,start);
            }
            var powers = new List<ContentId>(run.OwnedPowers);
            powers.Sort();
            foreach (var powerId in powers)
            {
                if (!_catalog.Powers.TryGetValue(powerId, out var power))
                    throw new InvalidOperationException("Unknown owned Power: " + powerId);
                int start=modifiers.Count;
                AddReviewModifiers(powerId, run, combat, modifiers, ref targetDependent);
                Trace(sources,"power",powerId.Value,modifiers,start);
                start = modifiers.Count;
                if (powerId.Value == "N64")
                {
                    targetDependent = true;
                    int charges = combat.Actors.Count == 0 ? run.FeastExpiries.Count : combat.FeastExpiries.Count;
                    var vit = PrimaryStatProgression.Resolve(run,_balance,account).Vitality;
                    modifiers.Add(new StatModifier(CombatStat.Vitality,StatModifierKind.Flat,vit.Multiply(GameNumber.Create(15 * charges,-2))));
                    Trace(sources,"power",powerId.Value,modifiers,start);
                    start = modifiers.Count;
                }
                if (powerId.Value == "N17")
                {
                    modifiers.Add(new StatModifier(CombatStat.MaxHp,StatModifierKind.Multiplier,GameNumber.One.Subtract(_balance.Require(new ContentId("power.tune.N17.hp_loss"),BalanceValueKind.Number).Number.Multiply(GameNumber.FromInt64(combat.Molts)))));
                    Trace(sources,"power",powerId.Value,modifiers,start);
                    start = modifiers.Count;
                }
                if (powerId.Value == "N32" || powerId.Value == "N47")
                {
                    targetDependent = true;
                    var ratio = HpFraction(combat);
                    if (powerId.Value == "N32")
                        modifiers.Add(new StatModifier(CombatStat.Block, StatModifierKind.Multiplier, GameNumber.One.Add(ratio)));
                    else
                    {
                        var four = GameNumber.FromInt64(4);
                        modifiers.Add(new StatModifier(CombatStat.Strength, StatModifierKind.Multiplier, GameNumber.One.Add(four.Multiply(ratio))));
                        modifiers.Add(new StatModifier(CombatStat.Agility, StatModifierKind.Multiplier, GameNumber.One.Add(four.Multiply(GameNumber.One.Subtract(ratio)))));
                    }
                    Trace(sources,"power",powerId.Value,modifiers,start);
                    start = modifiers.Count;
                }
                if (powerId.Value == "N09" && combat.Stance != 0)
                {
                    modifiers.Add(new StatModifier(combat.Stance == 1 ? CombatStat.Block : CombatStat.Evasion, StatModifierKind.Multiplier, GameNumber.FromInt64(5)));
                    Trace(sources,"power",powerId.Value,modifiers,start);
                    start = modifiers.Count;
                }
                if (powerId.Value == "N09" || powerId.Value == "A02" || powerId.Value == "A03") targetDependent = true;
                if (powerId.Value == "A03" && combat.AimCharges > 0 &&
                    combat.Actors.Exists(actor => actor.InstanceId == combat.AimTarget && actor.Life == ActorLifeState.Alive))
                {
                    var step = _balance.Require(new ContentId("power.aim.step.A03"), BalanceValueKind.Number).Number;
                    modifiers.Add(new StatModifier(CombatStat.Accuracy, StatModifierKind.Multiplier,
                        GameNumber.One.Add(step.Multiply(GameNumber.FromInt64(combat.AimCharges)))));
                    Trace(sources,"power",powerId.Value,modifiers,start);
                    start = modifiers.Count;
                }
                var conditions=new List<string>();
                AddPassive(power.EffectIds, modifiers, combat,conditions,ref targetDependent, run, account);
                Trace(sources,"power",powerId.Value,modifiers,start,conditions);
            }
            var itemIds = new List<ulong>(run.EquippedItems.Values);
            itemIds.Sort();
            ProceduralGearGenerator gear = null;
            var gearPercent=new Dictionary<CombatStat,GameNumber>();
            foreach (var id in itemIds)
            {
                ItemInstanceState item = null;
                foreach (var candidate in run.Inventory)
                    if (candidate.InstanceId == id) { item = candidate; break; }
                if (item == null || !_catalog.Items.TryGetValue(item.DefinitionId, out var definition))
                    throw new InvalidOperationException("Equipped item is absent from inventory or catalog.");
                int start=modifiers.Count;
                var conditions=new List<string>();
                AddPassive(definition.EffectIds, modifiers, combat,conditions,ref targetDependent, run, account,
                    doubleNamedBonus: definition.EffectIds.Count != 0 && run.OwnedPowers.Contains(new ContentId("N66")));
                if (definition.Slot == "Weapon" && run.OwnedPowers.Contains(new ContentId("N35")))
                    for (int m = start; m < modifiers.Count; m++) modifiers[m] = ScaleWeaponBonus(modifiers[m], item.WeaponKills);
                Trace(sources,"equipment",definition.Id.Value,modifiers,start,conditions,instanceId:id);
                if (item.Procedural)
                {
                    gear = gear ?? new ProceduralGearGenerator(_catalog, _balance);
                    foreach (var affixId in item.AffixIds)
                    {
                        start=modifiers.Count;
                        var affix = EquipmentAffixRules.Amplify(gear.ResolveAffix(affixId, item.ItemLevel),account);
                        modifiers.Add(ScaleWeaponBonus(affix, definition.Slot == "Weapon" && run.OwnedPowers.Contains(new ContentId("N35")) ? item.WeaponKills : 0));
                        Trace(sources,"equipment",definition.Id.Value,modifiers,start,affix.Kind==StatModifierKind.Multiplier?new List<string>{"additive_gear"}:null,instanceId:id);
                        var added=modifiers[modifiers.Count-1];
                        if(added.Kind==StatModifierKind.Multiplier){gearPercent.TryGetValue(added.Target,out var bonus);gearPercent[added.Target]=bonus.Add(added.Amount.Subtract(GameNumber.One));modifiers.RemoveAt(modifiers.Count-1);}
                    }
                }
            }
            foreach(var bonus in gearPercent)modifiers.Add(new StatModifier(bonus.Key,StatModifierKind.Multiplier,GameNumber.One.Add(bonus.Value)));
            return modifiers;
        }

        private static void AppendPetModifiers(PetPassiveBonuses bonuses, List<StatModifier> modifiers, List<HeroStatSource> sources)
        {
            if (bonuses == null) return;
            for (int index = (int)PetStat.Strength; index <= (int)PetStat.DamageReduction; index++)
            {
                var stat = (PetStat)index;
                var target = stat switch
                {
                    PetStat.Regeneration => CombatStat.RegenPerSecond,
                    PetStat.CriticalChance => CombatStat.CriticalChance,
                    PetStat.CriticalDamage => CombatStat.CriticalDamage,
                    PetStat.DamageReduction => CombatStat.PetDamageReduction,
                    _ => (CombatStat)(index - 1)
                };
                var kind = stat >= PetStat.CriticalChance ? StatModifierKind.Flat : StatModifierKind.Multiplier;
                Add("nursery", bonuses.Nursery(stat));
                Add("pet", bonuses.Active(stat));
                void Add(string source, GameNumber value)
                {
                    if (value.IsZero) return;
                    modifiers.Add(new StatModifier(target, kind, kind == StatModifierKind.Flat ? value : GameNumber.One.Add(value)));
                    Trace(sources, source, "", modifiers, modifiers.Count - 1);
                }
            }
        }

        private static void AppendPetWindows(PetAccountState account, CombatState combat, PetPassiveBonuses passive,
            List<StatModifier> modifiers, List<HeroStatSource> sources)
        {
            if (combat.PetBattle == null || account?.Catalog == null) return;
            var chance = (passive?.Nursery(PetStat.CriticalChance) ?? GameNumber.Zero)
                .Add(passive?.Active(PetStat.CriticalChance) ?? GameNumber.Zero);
            long now = combat.Time.Microseconds;
            foreach (var ability in combat.PetBattle.Abilities)
                if (ability.Active(now) && ability.Definition.HandlerId.Value == "divine_critical")
                    chance = chance.Add(PetBattleState.Scaled(account, ability, "criticalChanceBonusBp"));
            foreach (var ability in combat.PetBattle.Abilities)
            {
                if (!ability.Active(now)) continue;
                int start = modifiers.Count;
                switch (ability.Definition.HandlerId.Value)
                {
                    case "limit_break":
                        var factor = GameNumber.One.Add(PetBattleState.Scaled(account, ability, "primaryStatBonusBp"));
                        for (int i = 0; i < 4; i++) modifiers.Add(new StatModifier((CombatStat)i, StatModifierKind.Multiplier, factor));
                        break;
                    case "divine_critical":
                        modifiers.Add(new StatModifier(CombatStat.CriticalChance, StatModifierKind.Flat,
                            PetBattleState.Scaled(account, ability, "criticalChanceBonusBp")));
                        break;
                    case "critical_overflow":
                        modifiers.Add(new StatModifier(CombatStat.CriticalDamage, StatModifierKind.Flat,
                            chance.Multiply(PetBattleState.Scaled(account, ability, "chanceToDamageConversionBp"))));
                        break;
                    case "perfect_guard":
                        var extra = ability.Factor("blockMultiplierBp").Subtract(GameNumber.One).Multiply(PetBattleState.Scale(account));
                        modifiers.Add(new StatModifier(CombatStat.Block, StatModifierKind.Multiplier, GameNumber.One.Add(extra)));
                        break;
                }
                Trace(sources, "pet_ability", ability.Definition.Id.Value, modifiers, start, instanceId: ability.InstanceId);
            }
        }

        private void AddReviewModifiers(ContentId power, RunState run, CombatState combat,
            List<StatModifier> modifiers, ref bool live)
        {
            void Multiply(CombatStat stat, GameNumber factor) =>
                modifiers.Add(new StatModifier(stat, StatModifierKind.Multiplier, factor));

            switch (power.Value)
            {
                case "N85":
                case "N87":
                case "N71":
                case "N72":
                case "N76":
                case "N84":
                    live = true;
                    var hero = combat.Actors.Find(actor => actor.IsHero);
                    long Counter(string key) => hero != null && hero.PowerCounters.TryGetValue(key, out var value) ? value : 0;
                    long stacks = Counter(ReviewPowers.HotSteel);
                    if (power.Value == "N71" && stacks > 0)
                        Multiply(CombatStat.MinDamage, GameNumber.One.Add(GameNumber.Create(2,-2).Multiply(GameNumber.FromInt64(stacks))));
                    if (power.Value == "N72" && hero != null && !ReviewPowers.PlateAmount(hero, combat.Time).IsZero)
                        Multiply(CombatStat.MaxDamage, GameNumber.FromInt64(2));
                    if (power.Value == "N76" && Counter(ReviewPowers.Inspiration) != 0)
                        for (int i = 0; i < 4; i++) Multiply((CombatStat)i, GameNumber.FromInt64(2));
                    if (power.Value == "N85" && ReviewPowers.AfterLowStart(combat, hero))
                        Multiply(CombatStat.Strength, GameNumber.FromInt64(2));
                    if (power.Value == "N84")
                        Multiply(CombatStat.Vitality, Counter(ReviewPowers.LostHealth) != 0 ? GameNumber.Create(2, -1) : GameNumber.FromInt64(20));
                    break;
                case "N80":
                    if (run.EquippedItems.Count < 6) break;
                    int shared = 15;
                    foreach (var item in run.Inventory)
                    {
                        if (!run.EquippedItems.ContainsValue(item.InstanceId)) continue;
                        int traits = 0;
                        if (item.Procedural)
                            foreach (var id in item.AffixIds)
                            {
                                int stat = (int)_catalog.Affixes[id].Target;
                                if (stat < 4) traits |= 1 << stat;
                            }
                        shared &= traits;
                        if (shared == 0) break;
                    }
                    int count = 0;
                    for (int i = 0; i < 4; i++) count += (shared >> i) & 1;
                    var setFactor = GameNumber.FromInt64(count >= 3 ? 5 : 3);
                    for (int i = 0; i < 4; i++)
                        if ((shared & (1 << i)) != 0) Multiply((CombatStat)i, setFactor);
                    break;
                case "N81":
                    if (run.EquippedItems.Count > 4) break;
                    Multiply(CombatStat.Agility, GameNumber.FromInt64(3));
                    Multiply(CombatStat.Dexterity, GameNumber.FromInt64(3));
                    break;
            }
        }

        internal const int WeaponKillCap = 500;

        internal static GameNumber WeaponBonusFactor(long kills) =>
            GameNumber.One.Add(GameNumber.FromInt64(Math.Min(kills, WeaponKillCap)).Multiply(GameNumber.Create(2, -2)));

        internal static StatModifier ScaleWeaponBonus(StatModifier modifier, long kills)
        {
            if (kills == 0) return modifier;
            var factor = WeaponBonusFactor(kills);
            var origin = modifier.Kind == StatModifierKind.Multiplier ? GameNumber.One : GameNumber.Zero;
            return new StatModifier(modifier.Target, modifier.Kind, origin.Add(modifier.Amount.Subtract(origin).Multiply(factor)), modifier.Source);
        }

        static void AppendCombatBoost(List<StatModifier> modifiers,AccountState account,List<HeroStatSource> sources=null)
        {
            int start=modifiers.Count;
            if(CombatBoostRules.Active(account))modifiers.Add(new StatModifier(CombatStat.MaxDamage,StatModifierKind.Multiplier,CombatBoostRules.Multiplier));
            Trace(sources,"effect","boost.title",modifiers,start,condition:"while_active");
        }

        private void AppendActive(List<StatModifier> modifiers, CombatState combat, List<HeroStatSource> sources, AccountState account)
        {
            int furyCharges = 0, deftHandCharges = 0;
            foreach (var active in combat.Effects)
                if (IsHeroOwned(combat, active.OwnerActorId))
                {
                    var effect = _catalog.Effects[active.DefinitionId];
                    if (effect.Id.Value == "N67.fury") { furyCharges += active.Stacks; continue; }
                    if (effect.Id.Value == EffectDefinition.DeftHandBuff) { deftHandCharges += active.Stacks; continue; }
                    if (effect.Basis is EffectBasis.AttackFrequency or EffectBasis.BlockAbsorption or EffectBasis.IncomingDamage) continue;
                    if (effect.Operation != EffectOperation.ModifyStat || active.Stacks <= 0)
                        throw new NotSupportedException("Timed hero effect has no stat evaluator: " + effect.Id);
                    int start=modifiers.Count;
                    bool combined = effect.Id.Value == EffectDefinition.KineticStrikeBuff;
                    var amount = combined ? effect.AdditiveMultiplier(active.Stacks) : effect.Magnitude;
                    var strength = PetPowerRules.Amplifiable(effect) ?
                        PetBattleState.Passive(account?.Pets, combat)?.Active(PetStat.PowerStrength) ?? GameNumber.Zero : GameNumber.Zero;
                    if (!strength.IsZero && combat.Actors.Exists(actor => actor.IsHero && actor.InstanceId == active.SourceActorId))
                    {
                        var baseline = effect.StatKind == StatModifierKind.Multiplier ? GameNumber.One : GameNumber.Zero;
                        amount = baseline.Add(amount.Subtract(baseline).Multiply(GameNumber.One.Add(strength)));
                    }
                    var modifier = combined || !strength.IsZero ? new StatModifier(effect.StatTarget, effect.StatKind, amount) : effect.AuthoredModifier;
                    int count = combined ? 1 : active.Stacks;
                    for (int i = 0; i < count; i++) modifiers.Add(modifier);
                    Trace(sources,"effect",effect.Id.Value,modifiers,start,condition:"while_active");
                }
            if (furyCharges > 0)
            {
                var gain = _catalog.Effects[new ContentId("N67.fury")].Magnitude.Subtract(GameNumber.One);
                var multiplier = GameNumber.One.Add(gain.Multiply(GameNumber.FromInt64(furyCharges)));
                modifiers.Add(new StatModifier(CombatStat.Strength,StatModifierKind.Multiplier,multiplier));
                Trace(sources,"effect","N67.fury",modifiers,modifiers.Count-1,condition:"while_active");
            }
            if (deftHandCharges > 0)
            {
                var effect = _catalog.Effects[new ContentId(EffectDefinition.DeftHandBuff)];
                modifiers.Add(new StatModifier(effect.StatTarget, effect.StatKind,
                    effect.AdditiveMultiplier(Math.Min(deftHandCharges, EffectDefinition.DeftHandStackLimit))));
                Trace(sources,"effect",EffectDefinition.DeftHandBuff,modifiers,modifiers.Count-1,condition:"while_active");
            }
        }

        private static void Trace(List<HeroStatSource> sources,string category,string id,List<StatModifier> modifiers,int start,List<string> conditions=null,string condition="always",ulong instanceId=0)
        {
            if(sources==null)return;
            for(int i=start;i<modifiers.Count;i++)
                if(modifiers[i].Kind!=StatModifierKind.Multiplier||modifiers[i].Amount!=GameNumber.One)
                    sources.Add(new HeroStatSource(category,id,modifiers[i],condition:conditions==null?condition:conditions[i-start],instanceId:instanceId));
        }

        private void AddPassive(IReadOnlyList<ContentId> effectIds, List<StatModifier> modifiers, CombatState combat,List<string> conditions,ref bool targetDependent,
            RunState run, AccountState account, bool doubleNamedBonus = false)
        {
            foreach (var id in effectIds)
            {
                var effect = _catalog.Effects[id];
                if(combat.Actors.Exists(a=>a.IsHero&&a.SealedPassive==id))continue;
                if (effect.Trigger != EffectTrigger.Passive) continue;
                if (effect.Operation == EffectOperation.ReservePrimaries)
                {
                    var multiplier = ReserveMultiplier(run);
                    for (int index = 0; index < 4; index++)
                    {
                        modifiers.Add(new StatModifier((CombatStat)index, StatModifierKind.Multiplier, multiplier));
                        conditions.Add("always");
                    }
                    continue;
                }
                if (effect.Operation == EffectOperation.BalancePrimaries)
                {
                    var baseline = PrimaryStatProgression.Resolve(run, _balance, account);
                    var values = new[] {baseline.Strength, baseline.Vitality, baseline.Agility, baseline.Dexterity};
                    var order = new[] {0, 1, 2, 3};
                    Array.Sort(order, (a, b) => values[a] == values[b] ? a.CompareTo(b) : values[a].CompareTo(values[b]));
                    modifiers.Add(new StatModifier((CombatStat)order[0], StatModifierKind.Flat, values[order[1]].Multiply(effect.Magnitude)));
                    conditions.Add("always");
                    continue;
                }
                if (effect.Operation != EffectOperation.ModifyStat || effect.Probability != 1d)
                    throw new NotSupportedException("Unsupported passive effect operation: " + id);
                var magnitude = effect.Magnitude;
                if (effect.Basis == EffectBasis.PrimaryMissingHp)
                {
                    targetDependent = true;
                    ActorState target = null;
                    foreach (var actor in combat.Actors)
                        if (!actor.IsHero && actor.Life == ActorLifeState.Alive &&
                            (target == null || actor.DistanceFromHero < target.DistanceFromHero ||
                             actor.DistanceFromHero == target.DistanceFromHero && actor.InstanceId < target.InstanceId)) target = actor;
                    var missing = target == null ? GameNumber.Zero : GameNumber.Max(GameNumber.Zero,
                        GameNumber.Min(GameNumber.One, GameNumber.One.Subtract(target.Hp.Divide(target.MaxHp))));
                    magnitude = GameNumber.One.Add(magnitude.Multiply(missing));
                }
                if (doubleNamedBonus)
                    magnitude = effect.StatKind == StatModifierKind.Multiplier ?
                        GameNumber.One.Add(magnitude.Subtract(GameNumber.One).Multiply(GameNumber.FromInt64(2))) :
                        magnitude.Multiply(GameNumber.FromInt64(2));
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
