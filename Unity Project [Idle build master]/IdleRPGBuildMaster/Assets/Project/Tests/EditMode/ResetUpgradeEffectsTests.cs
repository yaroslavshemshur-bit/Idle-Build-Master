using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed partial class ResetUpgradeIntegrationTests
    {
        [TestCase(0)][TestCase(4)][TestCase(8)][TestCase(9)]
        [TestCase(16)][TestCase(17)][TestCase(32)]
        public void ExpCurveMatchesRewardAndUpgradeScreen(int level)
        {
            var state=State();
            state.Account.ResetUpgrades[new ContentId("exp")]=level;
            var expected=GameNumber.FromInt64(1L+level);
            var session=new GameSession(state,content);
            var row=session.ReadResetScreen().Upgrades.Single(u=>u.Definition.Id=="exp");
            Assert.That(ResetRules.ExpFactor(state.Account),Is.EqualTo(expected));
            Assert.That(row.Current.Value,Is.EqualTo(expected));
            Assert.That(ResetRules.ExpFactor(level),Is.EqualTo(expected));
        }

        [Test] public void LateExpLevelsAddConstantIncomeAndSupportMaximumLevel()
        {
            var increment=ResetRules.ExpFactor(17).Subtract(ResetRules.ExpFactor(16));
            Assert.That(ResetRules.ExpFactor(33).Subtract(ResetRules.ExpFactor(32)),Is.EqualTo(increment));
            Assert.That(ResetRules.ExpFactor(int.MaxValue).CompareTo(ResetRules.ExpFactor(33)),Is.GreaterThan(0));
            Assert.Throws<ArgumentOutOfRangeException>(()=>ResetRules.ExpFactor(-1));
        }

        [Test] public void ExpRepriceKeepsPreviousWalletAndLevelsThroughProductionCodec()
        {
            var source=State(37);
            var version=new VersionStamp(7,4,2,Pcg32.AlgorithmVersion,"content-expansion-v1");
            var state=new GameState(source.Account,source.Run,source.Combat,version,source.Random,source.Offline);
            state.Account.ResetUpgrades[new ContentId("exp")]=8;
            Set(state.Account,"ResetTuningHash","f4887269399e7b40db41fa792d61fb6537da030d5c3e74c8f14cb87258447aee");
            var codec=new UnityJsonSaveCodec(expectedResetTuningHash:ResetTuning.Baseline.Hash);
            var restored=codec.Decode(codec.Encode(state,content),content,version);
            Assert.That(restored.RequiresVerifiedMigration,Is.True);
            Assert.That(restored.Account.ResetPoints,Is.EqualTo(GameNumber.FromInt64(37)));
            Assert.That(ResetRules.ExpFactor(new GameSession(restored,content).CaptureAtSafePoint().Account),Is.EqualTo(GameNumber.FromInt64(9)));
            Set(state.Account,"ResetTuningHash","unrecognized");
            Assert.Throws<IncompatibleSaveException>(()=>codec.Decode(codec.Encode(state,content),content,version));
        }

        CatalogGameplayLoop Loop(GameSession s)=>new CatalogGameplayLoop(s,content,balance,new NearestCombatTargetPolicy(),
            new WeightedPowerOfferPolicy(content,balance),new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance)),
            HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,0,1,2,3,1000);
        [Test] public void DownedPurchaseMultipliesOnlyTheBaseRecoveryAndRoundTrips()
        {
            var state=State();var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            var hero=combat.Actors[0];hero.Life=ActorLifeState.Downed;hero.Hp=hero.MaxHp.Divide(GameNumber.FromInt64(4));
            hero.RegenAnchorHp=hero.Hp;combat.PendingEvents.Clear();Set(combat,"DownedAttackPolicy",HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive);
            state=new GameState(state.Account,state.Run,combat,versions,state.Random,state.Offline);var s=new GameSession(state,content);
            var transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(content,balance),new RelativeCombatClockAdjustment(balance,0,1));
            Assert.That(s.Execute(Buy(s,"regen"),transition,balance).Status,Is.EqualTo(CommandStatus.Applied));
            var next=s.CaptureAtSafePoint();Assert.That(next.Combat.Actors[0].Life,Is.EqualTo(ActorLifeState.Downed));
            Assert.That(next.Combat.Actors[0].Hp,Is.EqualTo(hero.Hp));var revive=next.Combat.PendingEvents.Single(e=>e.Kind==ScheduledEventKind.Revive);
            var stats=new CatalogHeroStatSnapshotProvider(content,balance).Resolve(next);
            var rate=CombatMath.DeathRegenerationPerSecond(stats,balance).Multiply(GameNumber.FromInt64(2)).Add(GameNumber.FromInt64(100));
            double seconds=hero.MaxHp.Subtract(hero.Hp).Divide(rate).ToBoundedDouble();
            Assert.That(revive.Due.Microseconds/1e6,Is.EqualTo(seconds).Within(1e-6));
            var loaded=new GameSession(new UnityJsonSaveCodec().Decode(Encode(s),content,versions),content);
            var after=Loop(loaded).Advance(new SimDuration(revive.Due.Microseconds));
            Assert.That(after.Combat.Actors[0].Life,Is.EqualTo(ActorLifeState.Alive));
        }
        [Test] public void ChoosableChangesFutureNormalOffersButNeverSavedOrFixedOffers()
        {
            var state=State();state.Account.UnlockedPowers.UnionWith(content.Powers.Keys);
            var normal=content.Locations.Values.SelectMany(l=>l.Milestones).First(m=>m.Kind==ProgressMilestoneKind.PowerChoice&&m.FixedOfferOptions.Count==0);
            state.Run.TriggeredMilestones.Add(normal.Id);state.Run.PendingPowerChoiceMilestones.Add(normal.Id);
            var s=new GameSession(state,content);s.Execute(Buy(s,"choices",10));
            var result=s.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(content,balance));Assert.That(result.Options.Count,Is.EqualTo(5),"Budget buys two levels: 500 + 500000");
            var bytes=Encode(s);var again=s.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(content,balance));Assert.That(again.Generated,Is.False);Assert.That(Encode(s),Is.EqualTo(bytes));
            state=State();state.Account.UnlockedPowers.UnionWith(content.Powers.Keys);state.Account.ResetUpgrades[new ContentId("choices")]=4;
            var fixedOffer=content.Locations.Values.SelectMany(l=>l.Milestones).First(m=>m.Kind==ProgressMilestoneKind.PowerChoice&&m.FixedOfferOptions.Count>0);
            state.Run.TriggeredMilestones.Add(fixedOffer.Id);state.Run.PendingPowerChoiceMilestones.Add(fixedOffer.Id);
            Assert.That(new GameSession(state,content).GenerateNextPowerOffer(new WeightedPowerOfferPolicy(content,balance)).Options.Count,Is.EqualTo(fixedOffer.FixedOfferOptions.Count));
        }
        [Test] public void EmptyFixedCreditDoesNotBlockLaterActionableCreditOrCodec()
        {
            var state=State();state.Account.UnlockedPowers.UnionWith(content.Powers.Keys);
            var credits=content.Locations.Values.SelectMany(l=>l.Milestones).Where(m=>m.Kind==ProgressMilestoneKind.PowerChoice).ToList();
            var first=credits.First(m=>m.FixedOfferOptions.Count>0);var next=credits.First(m=>m.FixedOfferOptions.Count==0);
            state.Run.OwnedPowers.UnionWith(first.FixedOfferOptions);
            foreach(var m in new[]{first,next}){state.Run.TriggeredMilestones.Add(m.Id);state.Run.PendingPowerChoiceMilestones.Add(m.Id);}
            var s=new GameSession(state,content);Assert.That(s.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(content,balance)).MilestoneId,Is.EqualTo(next.Id));
            s=new GameSession(new UnityJsonSaveCodec().Decode(Encode(s),content,versions),content);
            Assert.That(s.Execute(new ChoosePowerCommand("choose-later",s.ReadView().Revision,s.CaptureAtSafePoint().Run.PendingPowerOffer[0])).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.CaptureAtSafePoint().Run.PendingPowerChoiceMilestones,Is.EqualTo(new[]{first.Id}));
        }
        [Test] public void ResetPurchasesRejectMandatoryChoiceAndOfflineAndProjectionIsReadOnly()
        {
            var state=State();var s=new GameSession(state,content);var before=Encode(s);var data=s.ReadResetScreen();
            Assert.That(data.Upgrades.Count,Is.EqualTo(17));Assert.That(s.ReadResetScreen(),Is.SameAs(data));Assert.That(Encode(s),Is.EqualTo(before));
            Set(state.Offline,"Suspended",true);s=new GameSession(state,content);
            Assert.That(s.Execute(Buy(s,"exp")).Reason,Is.EqualTo("OfflineSettlementRequired"));
            state=State();state.Run.PendingPowerOffer.Add(content.Powers.Keys.First());s=new GameSession(state,content);
            Assert.That(s.Execute(Buy(s,"exp")).Reason,Is.EqualTo("PendingPowerChoice"));
        }
        [Test] public void OverkillMitigatesOnceUsesNearestOrderAndDoesNotGenerateAttacks()
        {
            var stats=CombatMath.Baseline(new PrimaryAttributes(GameNumber.One,GameNumber.One,GameNumber.One,GameNumber.One),balance);
            var combat=new CombatState(new ContentId("packet-test"),new SimTime(123),new[]{
                new ActorState{InstanceId=1,IsHero=true,Life=ActorLifeState.Alive,Hp=stats.MaxHp,MaxHp=stats.MaxHp},
                new ActorState{InstanceId=2,Life=ActorLifeState.Alive,Hp=GameNumber.FromInt64(100),MaxHp=GameNumber.FromInt64(100),DistanceFromHero=2},
                new ActorState{InstanceId=3,Life=ActorLifeState.Alive,Hp=GameNumber.FromInt64(100),MaxHp=GameNumber.FromInt64(100),DistanceFromHero=1}});
            var provider=new FixedStats(new DerivedStats(GameNumber.One,GameNumber.One,GameNumber.FromInt64(100),GameNumber.FromInt64(100),GameNumber.One,GameNumber.One,GameNumber.Zero,1));
            var facts=new List<CombatVitalFact>();var left=OverkillDamage.Apply(combat,GameNumber.FromInt64(1000),provider,new NearestCombatTargetPolicy(),balance,.5,facts);
            // Block reference=100: 1000 -> 500, excess 400 * .5 -> 200 -> 100 exact lethal.
            Assert.That(combat.Actors[2].Life,Is.EqualTo(ActorLifeState.Dead));Assert.That(combat.Actors[1].Life,Is.EqualTo(ActorLifeState.Dead));
            Assert.That(left.IsZero,Is.True);Assert.That(combat.Active,Is.False);Assert.That(facts.Select(x=>x.ActorId),Is.EqualTo(new ulong[]{3,2}));
            Assert.That(combat.PendingEvents,Is.Empty);
            Assert.That(facts.All(x=>x.Origin==CombatEventOrigin.Overkill),Is.True);
        }
        sealed class FixedStats:ICombatStatsProvider{readonly DerivedStats stats;public FixedStats(DerivedStats v){stats=v;}public DerivedStats Resolve(ActorState actor)=>stats;}
        GameSession StrongSession(bool autoPush=true,int limit=0,int stageIndex=1,int clears=0)
        {
            var state=State();state.Account.ResetUpgrades[new ContentId("overkill")]=299;state.Account.ResetUpgrades[new ContentId("limit")]=limit;
            state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)]=1000000000;
            state.Account.UnlockedPowers.UnionWith(content.Powers.Keys);var loc=content.Locations.Values.First();
            var stage=content.Stages[loc.StageIds[stageIndex]];state=new GameState(state.Account,new RunState("strong",stage.Id),new CombatState(),versions,state.Random,state.Offline);
            state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)]=1000000000;Set(state.Run,"AutoPush",autoPush);
            for(int i=0;i<stageIndex;i++){var prior=content.Stages[loc.StageIds[i]];state.Run.StageRequiredClears[prior.Id]=prior.BaseRequiredEncounters;state.Run.CompletedStages.Add(prior.Id);state.Run.CompletedStageOrder.Add(prior.Id);}
            if(clears>0)state.Run.StageRequiredClears[stage.Id]=clears;
            return new GameSession(state,content);
        }
        [TestCase(true,0,2)] [TestCase(true,2,4)] [TestCase(false,5,1)]
        public void RealOverkillCrossesOnlyBudgetedOrdinaryBattlesWithOnceOnlyRewards(bool auto,int limit,int count)
        {
            var s=StrongSession(auto,limit);var loop=Loop(s);CombatTimelineResult result=null;
            for(int i=0;i<15;i++){result=loop.Advance(SimDuration.FromSeconds(1));if(s.CaptureAtSafePoint().Run.StageRequiredClears.Count>0)break;}
            var state=s.CaptureAtSafePoint();Assert.That(state.Run.StageRequiredClears[content.Locations.Values.First().StageIds[1]],Is.EqualTo(count));
            Assert.That(CollectionRules.Counter(state.Account,"W1"),Is.EqualTo(count));Assert.That(state.Run.Exp.CompareTo(GameNumber.Zero),Is.GreaterThan(0));
            Assert.That(result.OverkillPacket.IsZero,Is.True,"No packet escapes the synchronous transaction");
            var loaded=new GameSession(new UnityJsonSaveCodec().Decode(Encode(s),content,versions),content);Assert.That(loaded.CaptureAtSafePoint().Run.Exp,Is.EqualTo(state.Run.Exp));
        }
        [Test] public void OverkillStopsAtActionableChoiceAndBossAndDiscardsRemainder()
        {
            // First authored choice at P=2; start at clear 1 to cross it immediately.
            var s=StrongSession(true,98,0,1);var loop=Loop(s);
            for(int i=0;i<15&&s.CaptureAtSafePoint().Run.PendingPowerOffer.Count==0;i++)loop.Advance(SimDuration.FromSeconds(1));
            Assert.That(s.CaptureAtSafePoint().Run.StageRequiredClears[content.StartingStageId],Is.EqualTo(2));Assert.That(s.CaptureAtSafePoint().Run.PendingPowerOffer.Count,Is.GreaterThan(0));
            // The last ordinary profile enters the mandatory boss, with no damage or reward for it.
            s=StrongSession(true,98,9,9);loop=Loop(s);for(int i=0;i<15;i++){loop.Advance(SimDuration.FromSeconds(1));if(content.Stages[s.CaptureAtSafePoint().Run.SelectedStageId].IsBossStage)break;}
            var state=s.CaptureAtSafePoint();Assert.That(content.Stages[state.Run.SelectedStageId].IsBossStage,Is.True);
            Assert.That(state.Run.CompletedStages.Contains(state.Run.SelectedStageId),Is.False);Assert.That(CollectionRules.Counter(state.Account,"B1"),Is.Zero);
        }
        [Test] public void RewardUsesCreditedRunRecordAndCurrentCollectionsDoNotIncreaseRp()
        {
            var state=State(0);Set(state.Run,"HighestResetDepth",49);Assert.That(ResetRules.Reward(state),Is.EqualTo(GameNumber.Zero));
            Set(state.Run,"HighestResetDepth",50);Assert.That(ResetRules.Reward(state),Is.EqualTo(GameNumber.FromInt64(10)));
            Set(state.Run,"HighestResetDepth",100);state.Account.CollectionCounters[new ContentId("B1")]=100;
            Assert.That(ResetRules.Reward(state),Is.EqualTo(GameNumber.FromInt64(100)),"Unclaimed rewards are excluded");
            state.Account.CollectionClaims[new ContentId("B1")]=1;Assert.That(ResetRules.Reward(state),Is.EqualTo(GameNumber.FromInt64(100)));
            // Selection alone never credits current-run depth.
            state=State(0);Set(state.Run,"SelectedStageId",content.Locations.Values.First().StageIds[7]);
            Assert.That(new GameSession(state,content).ReadResetScreen().Reward.IsZero,Is.True);
        }
        [TestCase("02", 0, 0, 1, false, TestName = "FirstClearOfStageTwoProjectsOneResetPoint")]
        [TestCase("02", 7, 1, 2, false, TestName = "EighthClearOfStageTwoProjectsTwoResetPoints")]
        [TestCase("07", 9, 9, 10, true, TestName = "StageSevenClearUnlocksAndPaysTenResetPoints")]
        public void EarlyResetRewardTracksClearsAndUnlocksAtTheStartOfStageEight(
            string stageNumber, int priorClears, int previousReward, int newReward, bool opensReset)
        {
            var state = State(0);
            Set(state.Account, "ResetUnlocked", false);
            Set(state.Account, "CompletedRunCount", 0L);
            state.Account.DefeatedBosses.Clear();
            var stage = content.Stages[new ContentId("location-01.stage-" + stageNumber)];
            Set(state.Run, "SelectedStageId", stage.Id);
            Set(state.Run, "AutoPush", true);
            if (priorClears > 0) state.Run.StageRequiredClears[stage.Id] = priorClears;
            var session = new GameSession(state, content);
            Assert.That(session.ReadResetScreen().CanReset, Is.False);
            Assert.That(session.ReadResetScreen().Reward, Is.EqualTo(GameNumber.FromInt64(previousReward)));

            session.BeginEncounter(new CatalogEncounterFactory(content, balance, 0, 1).Prepare(session.CaptureAtSafePoint()).Combat);
            state = session.CaptureAtSafePoint();
            foreach (var actor in state.Combat.Actors.Where(a => !a.IsHero))
            {
                actor.Life = ActorLifeState.Dead;
                actor.Hp = GameNumber.Zero;
            }
            Set(state.Combat, "Active", false);
            session = new GameSession(state, content);
            var policy = new CatalogEncounterRewardPolicy(content, new ProceduralGearGenerator(content, balance));
            Assert.That(session.ResolveEncounterClear(policy).StageCompleted, Is.EqualTo(opensReset));

            state = session.CaptureAtSafePoint();
            Assert.That(session.ReadResetScreen().CanReset, Is.EqualTo(opensReset));
            Assert.That(session.ReadResetScreen().Reward, Is.EqualTo(GameNumber.FromInt64(newReward)));
            Assert.That(state.Account.ResetPoints, Is.EqualTo(GameNumber.Zero));
            if (!opensReset) return;

            Assert.That(state.Run.SelectedStageId, Is.EqualTo(new ContentId("location-01.stage-08")));
            Assert.That(state.Run.StageRequiredClears.ContainsKey(state.Run.SelectedStageId), Is.False);
            var preparation = session.ReadResetPreparation(balance);
            var command = new ConfirmResetCommand("first-reset", session.ReadView().Revision, state.Run.RunId,
                preparation.ContextId, Array.Empty<ContentId>(), "next-run", 55, new DateTime(2026, 11, 8, 0, 0, 0, DateTimeKind.Utc));
            Assert.That(session.Execute(command, purchaseBalance: balance).Status, Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.CaptureAtSafePoint().Account.ResetPoints, Is.EqualTo(GameNumber.FromInt64(10)));
        }

        [Test, Category("PowerChoiceStage05")] public void CompressedClearPaysFinalProfileOnceCrossesMilestonesAndPersistsRequirement()
        {
            var state=State(0);var location=content.Locations.Values.First();var stage=content.Stages[location.StageIds[7]];
            state=new GameState(state.Account,new RunState("compressed-run",stage.Id),new CombatState(),versions,state.Random,state.Offline);
            state.Account.ResetUpgrades[new ContentId("compression")]=9;
            var s=new GameSession(state,content);s.BeginEncounter(new CatalogEncounterFactory(content,balance,0,1).Prepare(s.CaptureAtSafePoint()).Combat);
            state=s.CaptureAtSafePoint();Assert.That(state.Combat.EncounterId,Is.EqualTo(stage.EncounterIds[9]));Assert.That(state.Run.StageEncounterRequirements[stage.Id],Is.EqualTo(1));
            foreach(var actor in state.Combat.Actors)if(!actor.IsHero){actor.Life=ActorLifeState.Dead;actor.Hp=GameNumber.Zero;}
            Set(state.Combat,"Active",false);s=new GameSession(state,content);
            var policy=new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance));
            var expected=policy.Resolve(content.Encounters[stage.EncounterIds[9]],state,Pcg32.Restore(state.Random.Loot.State,state.Random.Loot.Increment)).ExpGranted;
            var clear=s.ResolveEncounterClear(policy);Assert.That(clear.StageCompleted,Is.True);Assert.That(clear.ExpGranted,Is.EqualTo(expected));
            state=s.CaptureAtSafePoint();Assert.That(state.Run.StageRequiredClears[stage.Id],Is.EqualTo(1));Assert.That(CollectionRules.Counter(state.Account,"W1"),Is.EqualTo(1));
            Assert.That(state.Account.ResetUnlocked,Is.True);Assert.That(state.Run.HighestResetDepth,Is.EqualTo(56));
            Assert.That(state.Run.PendingPowerChoiceMilestones.Contains(new ContentId("location-01.normal-choice")),Is.False);
            Assert.That(state.Account.UnlockedPowers.Contains(new ContentId("P008")),Is.True);
            var loaded=new UnityJsonSaveCodec().Decode(Encode(s),content,versions);Assert.That(loaded.Run.StageEncounterRequirements[stage.Id],Is.EqualTo(1));
            Assert.That(s.ResolveEncounterClear(policy).Applied,Is.False);
        }
        [Test] public void ExactLethalDirectAttackHasNoTransfer()
        {
            var value=GameNumber.FromInt64(100);var stats=new FixedStats(new DerivedStats(value,value,value,GameNumber.Zero,GameNumber.One,GameNumber.One,GameNumber.Zero,1));
            var combat=new CombatState(new ContentId("exact-test"),new SimTime(0),new[]{
                new ActorState{InstanceId=1,IsHero=true,Life=ActorLifeState.Alive,Hp=value,MaxHp=value},
                new ActorState{InstanceId=2,Life=ActorLifeState.Alive,Hp=value,MaxHp=value,DistanceFromHero=1},
                new ActorState{InstanceId=3,Life=ActorLifeState.Alive,Hp=value,MaxHp=value,DistanceFromHero=2}});
            combat=CombatTimeline.StartOrdinaryAttacks(combat,stats,0);var state=State();state.Account.ResetUpgrades[new ContentId("overkill")]=299;
            var result=CombatTimeline.Advance(combat,state.Random,new SimTime(1000000),1,stats,new NearestCombatTargetPolicy(),balance,0,1,HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,account:state.Account,ordinaryEncounter:true);
            Assert.That(result.Attacks[0].Result.Hit,Is.True);Assert.That(result.Combat.Actors[1].Life,Is.EqualTo(ActorLifeState.Dead));
            Assert.That(result.Combat.Actors[2].Hp,Is.EqualTo(value));Assert.That(result.OverkillPacket.IsZero,Is.True);
        }
        [Test] public void UnsupportedSubMicrosecondRecoveryDoesNotSpendOrRevive()
        {
            var state=State();Set(state.Account,"ResetPoints",GameNumber.Create(1,1000));
            var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            combat.Actors[0].Life=ActorLifeState.Downed;combat.Actors[0].Hp=GameNumber.Zero;combat.PendingEvents.Clear();
            state=new GameState(state.Account,state.Run,combat,versions,state.Random,state.Offline);var s=new GameSession(state,content);var bytes=Encode(s);
            var transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(content,balance),new RelativeCombatClockAdjustment(balance,0,1));
            Assert.That(ExecuteSettled(s,Buy(s,"regen",0),transition,balance).Reason,Is.EqualTo("RecoveryPrecisionUnsupported"));Assert.That(Encode(s),Is.EqualTo(bytes));
        }
        [Test] public void NormalOffersExcludeZeroWeightsAndEmptyWeightedCreditsRemainDormantWithoutRng()
        {
            var source=UnityEditor.AssetDatabase.LoadAssetAtPath<IBM.Authoring.BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset");
            var copy=UnityEngine.Object.Instantiate(source);
            try
            {
                var so=new UnityEditor.SerializedObject(copy);var parameters=so.FindProperty("parameters");
                for(int i=0;i<parameters.arraySize;i++)
                {var p=parameters.GetArrayElementAtIndex(i);if(p.FindPropertyRelative("id").stringValue.StartsWith("power.offer.weight.",StringComparison.Ordinal))p.FindPropertyRelative("coefficient").stringValue="0";}
                so.ApplyModifiedPropertiesWithoutUndo();var weighted=new WeightedPowerOfferPolicy(content,copy.Compile());
                var state=State();state.Account.UnlockedPowers.UnionWith(content.Powers.Keys);state.Account.ResetUpgrades[new ContentId("choices")]=4;
                var milestone=content.Locations.Values.SelectMany(l=>l.Milestones).First(m=>m.Kind==ProgressMilestoneKind.PowerChoice&&m.FixedOfferOptions.Count==0);
                state.Run.TriggeredMilestones.Add(milestone.Id);state.Run.PendingPowerChoiceMilestones.Add(milestone.Id);var s=new GameSession(state,content);var bytes=Encode(s);
                Assert.That(s.GenerateNextPowerOffer(weighted).Generated,Is.False);Assert.That(Encode(s),Is.EqualTo(bytes));
                for(int i=0;i<parameters.arraySize;i++){var p=parameters.GetArrayElementAtIndex(i);if(p.FindPropertyRelative("id").stringValue=="power.offer.weight.P001")p.FindPropertyRelative("coefficient").stringValue="1";}
                so.ApplyModifiedPropertiesWithoutUndo();weighted=new WeightedPowerOfferPolicy(content,copy.Compile());
                Assert.That(s.GenerateNextPowerOffer(weighted).Options,Is.EqualTo(new[]{new ContentId("P001")}));
            }finally{UnityEngine.Object.DestroyImmediate(copy);}
        }
    }
}
