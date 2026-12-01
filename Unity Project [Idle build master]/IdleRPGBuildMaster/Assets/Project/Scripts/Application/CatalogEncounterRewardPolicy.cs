using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public interface IProceduralItemGenerator
    {
        ItemInstanceState Generate(ContentId itemDefinitionId, RewardRollDefinition roll,
            IRandomStream lootRandom);
    }

    // Chance groups are independent and ordered as authored. Zero/one chance consumes no chance roll;
    // a one-entry table consumes no selection roll. Every other roll uses only the Loot stream.
    public sealed class CatalogEncounterRewardPolicy : IEncounterRewardPolicy
    {
        private readonly ContentCatalog _catalog;
        private readonly IProceduralItemGenerator _procedural;

        public CatalogEncounterRewardPolicy(ContentCatalog catalog, IProceduralItemGenerator procedural = null)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _procedural = procedural;
        }

        public EncounterRewardPlan Resolve(EncounterDefinition encounter, GameState snapshot, IRandomStream lootRandom) =>
            Resolve(encounter,snapshot,lootRandom,0);

        internal EncounterRewardPlan Resolve(EncounterDefinition encounter,GameState snapshot,IRandomStream lootRandom,int minimumItems,
            PetEquipmentLoot petLoot = null)
        {
            if (encounter == null || snapshot == null || lootRandom == null)
                throw new ArgumentNullException("Reward encounter, state and RNG are required.");
            if (!_catalog.Encounters.ContainsKey(encounter.Id))
                throw new InvalidOperationException("Reward encounter is absent from the active catalog.");
            var exp = ComputeExp(encounter,snapshot,_catalog);
            bool fastVictory = ReviewPowers.FastVictory(snapshot);
            if (fastVictory) exp = exp.Multiply(GameNumber.Create(18, -1));
            var items = new List<ItemInstanceState>();
            int baseItemCount = 0;
            if (!_catalog.RewardProfiles.TryGetValue(encounter.Id, out var profile))
            {
                if (!string.IsNullOrEmpty(encounter.LootTableId.Value))
                    throw new InvalidOperationException("Encounter loot has no authored reward profile.");
                return new EncounterRewardPlan(exp, items);
            }
            int depth = EndlessProgression.RewardDepth(encounter, snapshot);
            RewardRollDefinition standardGear=null;
            var petBonuses = snapshot.Offline.Suspended ? snapshot.Account.Pets.PassiveBonuses :
                PetBattleState.Passive(snapshot.Account.Pets, snapshot.Combat, petLoot?.Time);
            double dropFactor = petBonuses?.Factor(PetStat.EquipmentDrop).ToBoundedDouble() ?? 1;
            double rarityFactor = petBonuses?.Factor(PetStat.EquipmentRarity).ToBoundedDouble() ?? 1;
            var saleExp=exp.Divide(GameNumber.FromInt64(encounter.EnemyIds.Count));
            foreach (var authored in profile.Rolls)
            {
                var group = depth == 0 ? authored : new RewardRollDefinition(authored.LootTableId, authored.Chance,
                    authored.RollCount, EndlessContent.EconomyLevel(depth, _catalog.Balance), authored.Procedural, authored.RarityWeights);
                if(group.Procedural&&standardGear==null)standardGear=group;
                for (int i = 0; i < group.RollCount; i++)
                {
                    double chance = fastVictory ? Math.Min(1d, group.Chance * 2d) : group.Chance;
                    if (group.Procedural) chance = Math.Min(1, chance * dropFactor);
                    if (chance <= 0) continue;
                    if (chance < 1 && lootRandom.NextUnitDouble() >= chance) continue;
                    var origin = group.Procedural && group.Chance < 1
                        ? PetEquipmentOrigin.Standard : PetEquipmentOrigin.Guaranteed;
                    Grant(group, lootRandom, origin);
                    int extra = petLoot != null ? petLoot.ExtraItems(origin) : 0;
                    for (int copy = 0; copy < extra; copy++)
                        Grant(group, petLoot.Random, PetEquipmentOrigin.Ability);
                }
            }
            if(baseItemCount<minimumItems&&standardGear==null)
                throw new InvalidOperationException("First-run stage reward requires a standard gear roll.");
            while(baseItemCount<minimumItems)Grant(standardGear, lootRandom, PetEquipmentOrigin.Guaranteed);
            return new EncounterRewardPlan(exp, items, baseItemCount);

            void Grant(RewardRollDefinition group, IRandomStream random, PetEquipmentOrigin origin)
            {
                var itemId=Select(_catalog.LootTables[group.LootTableId],random);
                ItemInstanceState item;
                if(group.Procedural)
                {
                    if(_procedural==null)throw new NotSupportedException("Procedural reward group has no item generator.");
                    item=_procedural is ProceduralGearGenerator gear?gear.Generate(itemId,group,random,snapshot.Account.Shop,rarityFactor,
                        petLoot != null && origin == PetEquipmentOrigin.Standard ? rarity => petLoot.Upgrade(rarity, origin) : null):
                        _procedural.Generate(itemId,group,random);
                    if(item==null||(item.DefinitionId!=itemId&&!(CollectionRules.IsNamedItem(item.DefinitionId)&&_catalog.Items.ContainsKey(item.DefinitionId)))||item.ItemLevel!=group.ItemLevel)
                        throw new InvalidOperationException("Procedural item generator returned a foreign item.");
                }
                else item=new ItemInstanceState{DefinitionId=itemId,ItemLevel=group.ItemLevel};
                // A drop is worth one original enemy's share of the encounter's EXP at award time.
                item.SaleExp=saleExp;
                items.Add(item);
                if (origin != PetEquipmentOrigin.Ability) baseItemCount++;
            }
        }

        internal static GameNumber ComputeExp(EncounterDefinition encounter, GameState snapshot, ContentCatalog catalog,int? previewEndlessDepth=null)
        {
            var exp = encounter.ExpBudget;
            int depth = previewEndlessDepth??EndlessProgression.RewardDepth(encounter, snapshot);
            if (depth != 0)
            {
                var level = GameNumber.FromInt64(EndlessContent.EconomyLevel(depth, catalog.Balance));
                var baseline = GameNumber.FromInt64(EndlessContent.CampaignItemLevel);
                exp = exp.Multiply(level.Multiply(level)).Divide(baseline.Multiply(baseline));
            }
            exp=exp.Multiply(CollectionRules.FactorNumber(snapshot.Account,CollectionBonus.Exp));
            exp=exp.Multiply(ResetRules.ExpFactor(snapshot.Account));
            exp=exp.Multiply(ProgressExpRules.Factor(snapshot.Account));
            exp=exp.Multiply(snapshot.Account.Shop.BundleMultiplier);
            exp=exp.Multiply(EquipmentAffixRules.ExpFactor(snapshot.Run,catalog,snapshot.Account));
            exp=exp.Multiply(snapshot.Account.SkinBonuses.Factor(snapshot.Account.Skins,CombatStat.ExperienceMultiplier));
            if (snapshot.Account.Pets.PassiveBonuses is { } pets) exp = exp.Multiply(pets.Factor(PetStat.Experience));
            var owned = new List<ContentId>(snapshot.Run.OwnedPowers);
            owned.Sort();
            foreach (var power in owned)
                if (catalog.PowerExpModifiers.TryGetValue(power, out var modifier))
                    exp = exp.Multiply(modifier.Multiplier);
            // Offline virtual clears are a separate reward, without the combat boost.
            if(!snapshot.Offline.Suspended)exp=exp.Multiply(CombatBoostRules.Factor(snapshot.Account));
            return exp;
        }

        private static ContentId Select(LootTableDefinition table, IRandomStream random)
        {
            if (table.Entries.Count == 1) return table.Entries[0].ItemId;
            double sum = 0;
            foreach (var entry in table.Entries) sum += entry.Weight;
            if (double.IsInfinity(sum) || sum <= 0)
                throw new InvalidOperationException("Loot-table weight sum is invalid.");
            double draw = random.NextUnitDouble() * sum;
            foreach (var entry in table.Entries)
            {
                draw -= entry.Weight;
                if (draw < 0) return entry.ItemId;
            }
            return table.Entries[table.Entries.Count - 1].ItemId;
        }
    }
}
