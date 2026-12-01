using System;
using System.Globalization;
using IBM.Domain;

namespace IBM.Application
{
    internal static class PetEggRewards
    {
        internal static PetRarity RollRarity(PetEggDropTable table, int chapter, double rarityFactor, IRandomStream random)
        {
            double common = table.BaseRarityWeight(chapter, PetRarity.Common);
            double rareWeight = (1 - common) * rarityFactor;
            double draw = random.NextUnitDouble() * Math.Max(1, rareWeight) - Math.Max(0, 1 - rareWeight);
            if (draw < 0) return PetRarity.Common;
            for (PetRarity rarity = PetRarity.Uncommon; rarity < PetRarity.Legendary; rarity++)
            {
                draw -= table.BaseRarityWeight(chapter, rarity) * rarityFactor;
                if (draw < 0) return rarity;
            }
            return PetRarity.Legendary;
        }

        internal static void Offline(PetAccountState pets, PetEggDropTable table, int chapter, long kills, IRandomStream random)
        {
            if (kills == 0) return;
            double chance = Chance(pets, table, chapter, false);
            double rarity = RarityFactor(pets);
            if (chance <= 0) return;
            // Geometric gaps skip misses while preserving the distribution of independent rolls.
            double logMiss = Math.Log(1 - chance);
            while (kills > 0)
            {
                double gap = chance >= 1 ? 0 : Math.Floor(Math.Log(1 - random.NextUnitDouble()) / logMiss);
                if (gap >= kills) break;
                pets.GrantEgg(RollRarity(table, chapter, rarity, random));
                kills -= (long)gap + 1;
            }
        }

        internal static double Chance(PetAccountState pets, PetEggDropTable table, int chapter, bool boss) =>
            Math.Min(1, table.BaseChance(chapter, boss) * (pets.PassiveBonuses?.Factor(PetStat.EggDrop).ToBoundedDouble() ?? 1));

        internal static double RarityFactor(PetAccountState pets) =>
            pets.PassiveBonuses?.Factor(PetStat.EggRarity).ToBoundedDouble() ?? 1;
    }

    public sealed partial class GameSession
    {
        private int PetChapter(GameState state, StageDefinition stage)
        {
            if (EndlessContent.IsStage(stage.Id)) return _petCatalog.EggDrop.Chapters;
            if (state.Run.SeasonId != null)
            {
                var rules = ActiveRuleset(state.Run);
                int chapter = 1;
                foreach (var id in rules.RouteStageIds)
                {
                    if (_catalog.Stages[id].LocationId == stage.LocationId) break;
                    if (_catalog.Stages[id].IsBossStage) chapter++;
                }
                return Math.Min(chapter, _petCatalog.EggDrop.Chapters);
            }
            for (int i = 0; i < _catalog.CampaignLocations.Count; i++)
                if (_catalog.CampaignLocations[i].Id == stage.LocationId) return Math.Min(i + 1, _petCatalog.EggDrop.Chapters);
            throw new InvalidOperationException("Egg drop stage is outside the run.");
        }

        private void CreditPetKills(GameState draft)
        {
            if (_petCatalog == null || string.IsNullOrEmpty(draft.Combat.EncounterId.Value)) return;
            var combat = draft.Combat;
            Pcg32 random = null;
            foreach (var actor in combat.Actors)
            {
                if (actor.IsHero || actor.Life != ActorLifeState.Dead) continue;
                combat.PetCreditedEnemies ??= new System.Collections.Generic.HashSet<ulong>();
                if (!combat.PetCreditedEnemies.Add(actor.InstanceId)) continue;
                var stage = _catalog.Stages[draft.Run.SelectedStageId];
                int chapter = PetChapter(draft, stage);
                bool boss = EndlessContent.IsStage(stage.Id)
                    ? EndlessProgression.IsBossFloor(actor.EndlessLevel)
                    : stage.IsBossStage && (combat.Actors.Count == 2 ||
                      _catalog.Enemies[actor.DefinitionId].BossRollCount > 0 ||
                      !string.IsNullOrEmpty(_catalog.Enemies[actor.DefinitionId].BehaviorId.Value));
                var pets = draft.Account.Pets;
                var battle = combat.PetBattle ??= new PetBattleState();
                battle.KillCount = checked(battle.KillCount + 1);
                long time = combat.Time.Microseconds;
                if (!combat.Active && battle.VictoryAt < 0) battle.VictoryAt = time;
                var exp = battle.ExperienceBonus(pets, time);
                var linked = PetBattleState.Passive(pets, combat);
                if (linked != null && !ReferenceEquals(linked, pets.PassiveBonuses))
                    exp = exp.Multiply(linked.Factor(PetStat.Experience).Divide(pets.PassiveBonuses.Factor(PetStat.Experience)));
                if (exp != GameNumber.One)
                {
                    battle.KillExperience ??= new System.Collections.Generic.Dictionary<ulong, GameNumber>();
                    battle.KillExperience.Add(actor.InstanceId, exp);
                }
                random ??= PetDropStream(draft);
                var table = pets.Mode.DropTable(_petCatalog);
                var passive = PetBattleState.Passive(pets, combat);
                double chance = Math.Min(1, table.BaseChance(chapter, boss) *
                    (passive?.Factor(PetStat.EggDrop).ToBoundedDouble() ?? 1));
                double rarityFactor = passive?.Factor(PetStat.EggRarity).ToBoundedDouble() ?? 1;
                if (pets.Mode.Allows(PetModeFeatures.StandardEggDrops) && random.NextUnitDouble() < chance)
                {
                    var rarity = PetEggRewards.RollRarity(table, chapter, rarityFactor, random);
                    foreach (var ability in battle.Abilities)
                        if (rarity < PetRarity.Legendary && ability.Definition.HandlerId.Value == "fortunes_favor" &&
                            PetBattleState.TryRoll(pets, ability, time, random))
                            rarity = (PetRarity)Math.Min((int)PetRarity.Legendary, (int)rarity + ability.Param("raritySteps"));
                    pets.GrantEgg(rarity);
                    foreach (var ability in battle.Abilities)
                        if (ability.Definition.HandlerId.Value == "double_fortune" &&
                            PetBattleState.TryRoll(pets, ability, time, random))
                            GrantAbilityEggs(pets, table, chapter, rarityFactor, random, ability.Param("extraEggs"));
                }
                if (!boss)
                    foreach (var ability in battle.Abilities)
                        if (ability.Definition.HandlerId.Value == "crystal_conjuration" &&
                            draft.Account.Rewards.Balance <= long.MaxValue - ability.Param("crystals") &&
                            PetBattleState.TryRoll(pets, ability, time, random))
                            draft.Account.Rewards.Balance = AccountRewards.Credit(draft.Account.Rewards.Balance, ability.Param("crystals"));
            }
            if (random != null) draft.Account.Pets.DropRandom = new RngStreamState { State = random.State, Increment = random.Increment };
        }

        private Pcg32 PetDropStream(GameState draft)
        {
            var random = draft.Account.Pets.DropRandom;
            return random == null ? CreatePetRandom(draft.Random.RootSeed, "pets.drop") :
                Pcg32.Restore(random.State, random.Increment);
        }

        private static void GrantAbilityEggs(PetAccountState pets, PetEggDropTable table, int chapter,
            double rarityFactor, IRandomStream random, int quantity)
        {
            // This origin is terminal. Bonus eggs go directly to the account grant.
            for (int i = 0; i < quantity; i++)
                pets.GrantEgg(PetEggRewards.RollRarity(table, chapter, rarityFactor, random));
        }

        private void CreditAstralFortune(GameState draft, StageDefinition stage, int endlessDepth)
        {
            if (_petCatalog == null || draft.Combat.PetBattle == null ||
                !stage.IsBossStage && !EndlessProgression.IsBossFloor(endlessDepth)) return;
            Pcg32 random = null;
            var pets = draft.Account.Pets;
            long time = draft.Combat.PetBattle.VictoryAt >= 0 ? draft.Combat.PetBattle.VictoryAt : draft.Combat.Time.Microseconds;
            foreach (var ability in draft.Combat.PetBattle.Abilities)
            {
                if (ability.Definition.HandlerId.Value != "astral_fortune" || ability.ReadyAt > time) continue;
                random ??= PetDropStream(draft);
                if (!PetBattleState.TryRoll(pets, ability, time, random)) continue;
                double factor = PetBattleState.Passive(pets, draft.Combat, time)?.Factor(PetStat.EggRarity).ToBoundedDouble() ?? 1;
                GrantAbilityEggs(pets, pets.Mode.DropTable(_petCatalog), PetChapter(draft, stage), factor, random, ability.Param("extraEggs"));
            }
            if (random != null) pets.DropRandom = new RngStreamState { State = random.State, Increment = random.Increment };
        }

        private static GameNumber PetKillExtraExperience(CombatState combat, ulong actor, GameNumber baseAward) =>
            combat.PetBattle?.KillExperience != null && combat.PetBattle.KillExperience.TryGetValue(actor, out var factor)
                ? baseAward.Multiply(factor.Subtract(GameNumber.One)) : GameNumber.Zero;

        private static Pcg32 CreatePetRandom(ulong seed, string stream) =>
            new Pcg32(RandomSeeds.Derive(seed, stream), RandomSeeds.Derive(seed, stream + ".sequence"));

        private void GrantPetMilestone(GameState draft, string mode, int depth)
        {
            if (_petCatalog == null) return;
            foreach (var milestone in _petCatalog.Milestones)
                if (milestone.Mode == mode && milestone.Depth == depth)
                    draft.Account.Pets.GrantMilestone(milestone);
        }

        private void GrantOfflineEggs(GameState draft, GameState frozen, OfflineTraversalPlan traversal,
            OfflineCalculation farming, ContentId stageId, EncounterDefinition encounter, decimal efficiency, BalanceCatalog balance,
            decimal remainingCap, TimeSpan absence)
        {
            if (_petCatalog == null || !frozen.Account.Pets.Mode.Allows(PetModeFeatures.StandardEggDrops)) return;
            var random = CreatePetRandom(frozen.Random.RootSeed, draft.Offline.LastOperationId + ".pets");
            var table = frozen.Account.Pets.Mode.DropTable(_petCatalog);
            var pets = draft.Account.Pets;
            var kills = new long[table.Chapters + 1];
            foreach (var candidate in traversal.CompletedCandidates)
                kills[PetChapter(frozen, _catalog.Stages[candidate.StageId])] += candidate.EnemyIds.Count;

            if (encounter != null && !_catalog.Stages[stageId].IsBossStage && encounter.EnemyIds.Count <= 3 &&
                (!EndlessContent.IsStage(stageId) || !EndlessProgression.IsBossFloor(draft.Run.EndlessCleared)))
            {
                decimal budget = Math.Max(0, remainingCap - traversal.ConsumedEnemySeconds);
                var reducedAbsence = absence - TimeSpan.FromSeconds(traversal.ConsumedEnemySeconds);
                decimal residual = decimal.Parse(frozen.Offline.Residual, NumberStyles.Float, CultureInfo.InvariantCulture);
                long clears = traversal.ConsumedEnemySeconds == 0 ? farming.VirtualClears :
                    OfflineCalculator.Calculate(reducedAbsence, residual, efficiency, balance, budget).VirtualClears;
                kills[PetChapter(frozen, _catalog.Stages[stageId])] += checked(clears * encounter.EnemyIds.Count);
            }
            for (int chapter = 1; chapter < kills.Length; chapter++)
                PetEggRewards.Offline(pets, table, chapter, kills[chapter], random);
        }
    }
}
