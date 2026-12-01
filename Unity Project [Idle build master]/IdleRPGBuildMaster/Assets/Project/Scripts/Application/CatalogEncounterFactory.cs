using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class PreparedCatalogEncounter
    {
        public CombatState Combat { get; }
        public BossCycleController BossCycle { get; }
        public RngStreamState GenerationRandom { get; set; }
        public PreparedCatalogEncounter(CombatState combat, BossCycleController bossCycle)
        { Combat = combat; BossCycle = bossCycle; }
    }

    // Translates the next authored reward slot into durable actors and attack events.
    public sealed class CatalogEncounterFactory
    {
        private readonly ContentCatalog _content;
        private readonly BalanceCatalog _balance;
        private readonly int _attackPriority;
        private readonly int _bossPriority;
        private readonly ContentId[] _endlessModels;

        public CatalogEncounterFactory(ContentCatalog content, BalanceCatalog balance,
            int attackPriority, int bossPriority)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            _attackPriority = attackPriority;
            _bossPriority = bossPriority;
            _endlessModels = _content.Enemies.Values.Where(enemy => !EndlessContent.IsEnemy(enemy.Id) && string.IsNullOrEmpty(enemy.SeasonalSource.Value))
                .Select(enemy => enemy.Id).OrderBy(id => id).ToArray();
        }

        public PreparedCatalogEncounter Prepare(GameState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var stage = _content.Stages[state.Run.SelectedStageId];
            var generation = Pcg32.Restore(state.Random.Combat.State, state.Random.Combat.Increment);
            ContentId encounterId;
            if (EndlessContent.IsStage(stage.Id)) encounterId = EndlessProgression.Encounter(state, _content, generation);
            else if (stage.IsBossStage || state.Run.CompletedStages.Contains(stage.Id))
                encounterId = stage.EncounterIds[stage.IsBossStage ? 0 : stage.EncounterIds.Count - 1];
            else
            {
                state.Run.StageRequiredClears.TryGetValue(stage.Id, out long clears);
                int required=StageTraversal.Required(state.Run,stage,state.Account);
                if (clears < 0 || clears >= required)
                    throw new InvalidOperationException("Stage clear count is outside its authored profile.");
                encounterId = stage.EncounterIds[StageTraversal.SourceIndex(stage,required,clears)];
            }
            var encounter = _content.Encounters[encounterId];
            // Resolve the new encounter without modifiers belonging to the previous enemy.
            var opening = new CombatState { Time = state.Combat.Time, PetBattle = state.Combat.PetBattle?.Carry() };
            PetBattleState.Sync(opening, state.Account.Pets);
            var heroStats = new CatalogHeroStatSnapshotProvider(_content, _balance).Resolve(state.Run, opening, state.Account);
            var actors = new List<ActorState>();
            GameNumber heroHp = heroStats.MaxHp;
            foreach (var previous in state.Combat.Actors)
                if (previous.IsHero && previous.Life == ActorLifeState.Alive)
                    heroHp = GameNumber.Min(previous.Hp, heroStats.MaxHp);
            actors.Add(new ActorState { InstanceId = 1, DefinitionId = new ContentId("hero"), IsHero = true,
                Life = ActorLifeState.Alive, Hp = heroHp, MaxHp = heroStats.MaxHp });
            var enemies = new CatalogEnemyStatsProvider(_content, _balance);
            BossCycleController boss = null;
            for (int i = 0; i < encounter.EnemyIds.Count; i++)
            {
                var definition = _content.Enemies[encounter.EnemyIds[i]];
                ulong actorId = checked((ulong)i + 2);
                var actor = new ActorState { InstanceId = actorId, DefinitionId = definition.Id,
                    Life = ActorLifeState.Alive, IsHero = false, DistanceFromHero = definition.DistanceFromHero };
                if (EndlessContent.IsStage(stage.Id))
                {
                    actor.EndlessLevel = state.Run.EndlessLevel;
                    actor.VisualDefinitionId = _endlessModels[(int)generation.NextBounded((uint)_endlessModels.Length)];
                    actor.ExtraPowers = EnemyPowerRules.RollEndless(_content, actor.EndlessLevel, generation);
                }
                if(stage.IsBossStage){
                    if(state.Run.BossPowerRolls.TryGetValue(definition.Id,out var fixedRoll))actor.ExtraPowers=(ContentId[])fixedRoll.Clone();
                    else actor.ExtraPowers=EnemyPowerRules.Roll(_content,definition,generation);
                }
                actor.MaxHp = enemies.Resolve(actor).MaxHp;
                actor.Hp = actor.MaxHp;
                actors.Add(actor);
                if (!string.IsNullOrEmpty(definition.BehaviorId.Value))
                {
                    if (boss != null || !_content.BossCycles.TryGetValue(definition.BehaviorId, out var cycle))
                        throw new InvalidOperationException("Encounter has an unknown or duplicate Boss cycle.");
                    boss = new BossCycleController(cycle, actorId, _bossPriority);
                }
            }
            var combat = new CombatState(encounterId, state.Combat.Time, actors) {
                Collections=new CollectionCombatRecord {StartedAt=state.Combat.Time.Microseconds}, StartHp = heroStats.MaxHp };
            combat.PetBattle = opening.PetBattle;
            if (state.Run.OwnedPowers.Contains(new ContentId("N03"))) ReviewPowers.StartCover(combat.Actors[0],combat.Time);
            if (state.Run.OwnedPowers.Contains(new ContentId("N72")))
            {
                var hero = combat.Actors[0];
                hero.PowerAmounts[ReviewPowers.Plate] = hero.MaxHp.Multiply(GameNumber.Create(15, -2));
                hero.PowerCounters[ReviewPowers.PlateUntil] = combat.Time.Add(SimDuration.FromSeconds(5)).Microseconds;
            }
            combat.FeastExpiries.AddRange(state.Run.FeastExpiries);
            var stats = new CatalogCombatStatsProvider(state.Run, _content, _balance, enemies,state.Account);
            combat = CombatTimeline.StartOrdinaryAttacks(combat, stats, _attackPriority);
            if (HasEncounterInitiative(state.Run))
            {
                var scheduler = SimulationScheduler.Restore(combat.Time, combat.NextScheduleSequence,
                    combat.PendingEvents);
                scheduler.SuspendPending(e => e.Kind == ScheduledEventKind.Attack && e.Owner.Value == 1);
                var hero = combat.Actors[0];
                hero.AttackClockRevision = checked(hero.AttackClockRevision + 1);
                hero.NextAttackAt = combat.Time;
                scheduler.Schedule(combat.Time, _attackPriority, ScheduledEventKind.Attack,
                    new InstanceId(hero.InstanceId), hero.AttackClockRevision, hero.DefinitionId);
                combat.NextScheduleSequence = scheduler.NextSequence;
                combat.PendingEvents.Clear();
                combat.PendingEvents.AddRange(scheduler.CapturePending());
            }
            if (boss != null) combat = boss.Initialize(combat);
            return new PreparedCatalogEncounter(combat, boss) { GenerationRandom = new RngStreamState { State = generation.State, Increment = generation.Increment } };
        }

        private bool HasEncounterInitiative(RunState run)
        {
            foreach (var powerId in run.OwnedPowers)
                foreach (var effectId in _content.Powers[powerId].EffectIds)
                {
                    var effect = _content.Effects[effectId];
                    if (effect.Trigger == EffectTrigger.OnEncounterStart &&
                        effect.Operation == EffectOperation.RepeatAttack)
                        return true;
                }
            return false;
        }
    }
}
