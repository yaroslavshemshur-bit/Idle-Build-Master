using System;
using System.Linq;
using System.Text;
using IBM.Application;
using IBM.Domain;
using NUnit.Framework;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class CE13ProgressTests
    {
        CE12Fixture f;
        static ContentId Id(string s)=>CE12Fixture.Id(s);
        [SetUp] public void Setup()=>f=new CE12Fixture();
        static GameNumber Factor(int tier)
        {
            if(tier==56)return CE12Fixture.N(160);
            var factor=GameNumber.One;
            for(int t=1;t<=tier;t++)factor=factor.Multiply(ProgressExpRules.TierFactor(t));
            return factor;
        }
        [Test] public void LaterDepthAwardsUseFixedRateAndSavedTierRecomputesWithoutNewAwards()
        {
            var growth=ProgressExpRules.TierFactor(14);
            Assert.That(growth.CompareTo(ProgressExpRules.TierFactor(13)),Is.GreaterThan(0));
            Assert.That(ProgressExpRules.TierFactor(15),Is.EqualTo(ProgressExpRules.TierFactor(14)));
            Assert.That(ProgressExpRules.TierFactor(56),Is.EqualTo(ProgressExpRules.TierFactor(14)));
            var state=f.State();
            CE12Fixture.Set(state.Account,"ProgressExpTier",56);
            CE12Fixture.Set(state.Account,"HighestResetDepth",560);
            state.Account.ResetUpgrades[Id("exp")]=16;
            var oldWallet=state.Account.ResetPoints;
            var restored=f.Reload(state);
            Assert.That(restored.Account.ProgressExpTier,Is.EqualTo(56));
            Assert.That(restored.Account.ResetPoints,Is.EqualTo(oldWallet));
            Assert.That(ProgressExpRules.Factor(restored.Account),Is.EqualTo(CE12Fixture.N(160)));
            Assert.That(ResetRules.ExpFactor(restored.Account),Is.EqualTo(ResetRules.ExpFactor(16)));
        }
        [TestCase(1)][TestCase(3)][TestCase(10)]
        public void ProductionFullRouteAwardsAll28TiersAfterOldFactorPayout(int required)
        {
            var s=f.State();if(required<10){s.Account.DefeatedBosses.Add(Id("location-02.boss"));s.Account.ResetUpgrades[Id("compression")]=10-required;}
            var session=f.Binding.CreateSession(s);var total=GameNumber.Zero;int awarded=0;
            for(int l=1;l<=4;l++)foreach(var stageId in f.Catalog.Locations[Id("location-0"+l)].StageIds){
                var stage=f.Catalog.Stages[stageId];int count=stage.IsBossStage?1:required;
                for(int c=1;c<=count;c++){
                    var before=session.CaptureAtSafePoint();Assert.That(before.Run.SelectedStageId,Is.EqualTo(stageId));
                    var prepared=new CatalogEncounterFactory(f.Catalog,f.Balance,0,3).Prepare(before);
                    var encounter=f.Catalog.Encounters[prepared.Combat.EncounterId];
                    var payout=encounter.ExpBudget.Multiply(Factor(awarded));
                    session.BeginEncounter(prepared.Combat,new EffectLifetimeController(f.Catalog,2));
                    session=f.Binding.CreateSession(f.Cleared(session.CaptureAtSafePoint()));
                    var result=session.ResolveEncounterClear(f.Rewards);Assert.That(result.ExpGranted,Is.EqualTo(payout),"Triggering payout uses only previous awards: "+encounter.Id);
                    total=total.Add(payout);s=session.CaptureAtSafePoint();Assert.That(s.Run.Exp,Is.EqualTo(total));
                    if(!stage.IsBossStage){int index=Array.IndexOf(f.Catalog.Locations[stage.LocationId].StageIds.ToArray(),stage.Id);int source=StageTraversal.SourceIndex(stage,required,c-1)+1;int depth=70*(l-1)+(int)Math.Floor(1+69*(index*10+source)/100d);awarded=Math.Max(awarded,Math.Min(28,depth/10));}
                    Assert.That(s.Account.ProgressExpTier,Is.EqualTo(awarded));Assert.That(ProgressExpRules.Factor(s.Account),Is.EqualTo(Factor(awarded)));
                    var bytes=f.Encode(s);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
                }
                s=f.Reload(session.CaptureAtSafePoint());session=f.Binding.CreateSession(s);
            }
            Assert.That(awarded,Is.EqualTo(28));Assert.That(s.Account.ProgressExpTier,Is.EqualTo(28));
            // Resolve pending choices via real commands before navigation/reset.
            var offers=new WeightedPowerOfferPolicy(f.Catalog,f.Balance);
            for(int i=0;i<40;i++){
                session.GenerateNextPowerOffer(offers);var view=session.CaptureAtSafePoint();if(view.Run.PendingPowerOffer.Count==0)break;
                Assert.That(session.Execute(new ChoosePowerCommand("choice-"+i,view.Revision,view.Run.PendingPowerOffer[0]),equipmentTransition:f.Transition,purchaseBalance:f.Balance,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));
            }
            s=session.CaptureAtSafePoint();var farm=new FarmStageCommand("farm",s.Revision,s.Run.RunId,s.Run.SelectedStageId.Value,Id("location-01.stage-01"));
            Assert.That(session.Execute(farm,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(session.Execute(farm,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            session=f.Binding.CreateSession(f.Cleared(session.CaptureAtSafePoint()));session.ResolveEncounterClear(f.Rewards);Assert.That(session.CaptureAtSafePoint().Account.ProgressExpTier,Is.EqualTo(28));
            var reset=f.Reset(session);Assert.That(session.Execute(reset,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(session.Execute(reset,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            s=f.Reload(session.CaptureAtSafePoint());Assert.That(s.Account.ProgressExpTier,Is.EqualTo(28));Assert.That(ProgressExpRules.Factor(s.Account),Is.EqualTo(Factor(28)));Assert.That(s.Run.Exp,Is.EqualTo(GameNumber.Zero));
            session=f.Binding.CreateSession(s);session.BeginEncounter(new CatalogEncounterFactory(f.Catalog,f.Balance,0,3).Prepare(s).Combat);
            session=f.Binding.CreateSession(f.Cleared(session.CaptureAtSafePoint()));var first=session.ResolveEncounterClear(f.Rewards);Assert.That(first.ExpGranted,Is.EqualTo(f.Catalog.Encounters[session.CaptureAtSafePoint().Combat.EncounterId].ExpBudget.Multiply(Factor(28))));
            Assert.That(session.CaptureAtSafePoint().Account.ProgressExpTier,Is.EqualTo(28));
        }
        [Test] public void CompressedClearCanAwardSeveralMissingTiersAtomicallyWithoutRetroactiveExp()
        {
            var s=f.BossReady(2);CE12Fixture.Set(s.Run,"SelectedStageId",Id("location-02.stage-10"));
            s.Run.CompletedStages.Remove(s.Run.SelectedStageId);s.Run.CompletedStageOrder.Remove(s.Run.SelectedStageId);s.Run.StageRequiredClears.Remove(s.Run.SelectedStageId);
            s.Run.StageEncounterRequirements[s.Run.SelectedStageId]=1;
            s.Account.CollectionCounters[Id("C006")]=1;
            var claiming=f.Binding.CreateSession(s);Assert.That(claiming.Execute(new ClaimCollectionCommand("setup-claim",s.Revision,"C006",1),purchaseBalance:f.Balance,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));s=claiming.CaptureAtSafePoint();
            CE12Fixture.Set(s.Account,"ProgressExpTier",7);s=f.Cleared(f.Prepare(s));var baseExp=f.Catalog.Encounters[s.Combat.EncounterId].ExpBudget;
            var session=f.Binding.CreateSession(s);var result=session.ResolveEncounterClear(f.Rewards);s=f.Reload(session.CaptureAtSafePoint());
            Assert.That(result.ExpGranted,Is.EqualTo(baseExp.Multiply(GameNumber.Parse("105","-2")).Multiply(Factor(7))));Assert.That(s.Account.ProgressExpTier,Is.EqualTo(14));Assert.That(ProgressExpRules.Factor(s.Account),Is.EqualTo(Factor(14)));
            session=f.Binding.CreateSession(s);var bytes=f.Encode(s);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
        }
        [TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)][TestCase(6)][TestCase(7)]
        [TestCase(8)][TestCase(9)][TestCase(10)][TestCase(11)][TestCase(12)][TestCase(13)][TestCase(14)]
        [TestCase(15)][TestCase(16)][TestCase(17)][TestCase(18)][TestCase(19)][TestCase(20)][TestCase(21)]
        [TestCase(22)][TestCase(23)][TestCase(24)][TestCase(25)][TestCase(26)][TestCase(27)][TestCase(28)]
        [TestCase(29)][TestCase(42)][TestCase(56)]
        public void EachApprovedTierFactorAndStrictRoundtrip(int tier)
        {
            double referenceWeight=Math.Log(1+Math.Min(tier,14)/100d);
            double totalWeight=Enumerable.Range(1,56).Sum(t=>Math.Log(1+Math.Min(t,14)/100d));
            Assert.That(ProgressExpRules.TierFactor(tier).ToBoundedDouble(),Is.EqualTo(Math.Pow(160,referenceWeight/totalWeight)).Within(1e-12));
            var s=f.State();CE12Fixture.Set(s.Account,"ProgressExpTier",tier);var bytes=f.Encode(s);s=f.Reload(s);
            var session=f.Binding.CreateSession(s);Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));Assert.That(ProgressExpRules.Factor(s.Account),Is.EqualTo(Factor(tier)));
        }
        [Serializable] sealed class Envelope {public string formatId,payloadChecksum,payloadJson;public int schemaVersion;}
        [TestCase(null)][TestCase("")][TestCase("-1")][TestCase("57")][TestCase("01")][TestCase("1.0")][TestCase(" 1")][TestCase("2147483648")]
        public void StrictCodecRejectsMissingInvalidOrNoncanonicalProgressTier(string value)
        {
            var e=JsonUtility.FromJson<Envelope>(Encoding.UTF8.GetString(f.Encode(f.State())));var dto=JsonUtility.FromJson<GameSnapshotDto>(e.payloadJson);dto.progressExpTier=value;e.payloadJson=JsonUtility.ToJson(dto);e.payloadChecksum=CE12PublicationTests.Sha(e.payloadJson);
            if(value==null){e.payloadJson=e.payloadJson.Replace("\"progressExpTier\":\"\",","");Assert.That(e.payloadJson,Does.Not.Contain("progressExpTier"));e.payloadChecksum=CE12PublicationTests.Sha(e.payloadJson);}
            if(string.IsNullOrEmpty(value))Assert.Throws<IncompatibleSaveException>(()=>f.Binding.Codec.Decode(Encoding.UTF8.GetBytes(JsonUtility.ToJson(e)),f.Catalog,f.Versions));
            else Assert.Throws<InvalidOperationException>(()=>f.Binding.Codec.Decode(Encoding.UTF8.GetBytes(JsonUtility.ToJson(e)),f.Catalog,f.Versions));
        }
        [TestCase(-1)][TestCase(57)] public void WriterRejectsInvalidProgressTier(int value)
        {var s=f.State();CE12Fixture.Set(s.Account,"ProgressExpTier",value);Assert.Throws<InvalidOperationException>(()=>f.Encode(s));}

        [Test] public void ClearFailureAfterAwardCalculationPublishesNeitherExpNorMarker()
        {
            var s=f.State();var stage=s.Run.SelectedStageId;s.Run.StageRequiredClears[stage]=9;s.Run.StageEncounterRequirements[stage]=10;
            // Stage2 crosses D10; earlier completed Stage1 is only a prerequisite, not an award.
            s.Run.CompletedStages.Add(stage);s.Run.CompletedStageOrder.Add(stage);s.Run.StageRequiredClears[stage]=10;
            CE12Fixture.Set(s.Run,"SelectedStageId",Id("location-01.stage-02"));s.Run.StageRequiredClears[s.Run.SelectedStageId]=9;s.Run.StageEncounterRequirements[s.Run.SelectedStageId]=10;
            s=f.Cleared(f.Prepare(s));CE12Fixture.Set(s,"Revision",long.MaxValue);var session=f.Binding.CreateSession(s);var bytes=f.Encode(session.CaptureAtSafePoint());
            Assert.Throws<OverflowException>(()=>session.ResolveEncounterClear(f.Rewards));Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
        }
        sealed class ReadOnlyCandidates:ISaveStore
        {
            public byte[][] Bytes;public int Writes;
            public System.Collections.Generic.IReadOnlyList<byte[]> ReadCandidatesNewestFirst()=>Bytes;
            public void Commit(byte[] bytes){Writes++;throw new Exception("Unexpected replacement write");}
        }
        [Test] public void PreProgressSchema7IsIncompatibleAndNeverFallsBackOrReplacesProfile()
        {
            var valid=f.Encode(f.State());var e=JsonUtility.FromJson<Envelope>(Encoding.UTF8.GetString(valid));var dto=JsonUtility.FromJson<GameSnapshotDto>(e.payloadJson);dto.progressExpTier=null;e.payloadJson=JsonUtility.ToJson(dto);e.payloadChecksum=CE12PublicationTests.Sha(e.payloadJson);
            e.payloadJson=e.payloadJson.Replace("\"progressExpTier\":\"\",","");Assert.That(e.payloadJson,Does.Not.Contain("progressExpTier"));e.payloadChecksum=CE12PublicationTests.Sha(e.payloadJson);
            var old=Encoding.UTF8.GetBytes(JsonUtility.ToJson(e));var store=new ReadOnlyCandidates{Bytes=new[]{old,valid}};var before=store.Bytes.Select(Convert.ToBase64String).ToArray();
            var saves=f.Binding.CreateSaves(store);Assert.Throws<IncompatibleSaveException>(()=>saves.RestoreOrThrow());Assert.That(saves.RecoveryRequired,Is.True);Assert.That(store.Writes,Is.Zero);Assert.That(store.Bytes.Select(Convert.ToBase64String),Is.EqualTo(before));
        }
        [Test] public void ProductionOfflineUsesFrozenProgressFactorWithoutNewAwardsOrDamageReplay()
        {
            var s=f.BossReady(1);CE12Fixture.Set(s.Run,"SelectedStageId",Id("location-01.stage-01"));CE12Fixture.Set(s.Run,"OfflineTargetStageId",s.Run.SelectedStageId);
            CE12Fixture.Set(s.Account,"ProgressExpTier",7);CE12Fixture.Set(s.Account,"CumulativeDamageTaken",CE12Fixture.N(12345));s=f.Prepare(s);
            var session=f.Binding.CreateSession(s);var at=new DateTime(2026,11,2,0,0,0,DateTimeKind.Utc);session.MarkOfflineDeparture(at);s=f.Reload(session.CaptureAtSafePoint());session=f.Binding.CreateSession(s);
            var result=session.SettleOfflineReturn(at.AddMinutes(5),f.Balance,f.Rewards);Assert.That(result.VirtualClears,Is.GreaterThan(0));
            var exp=GameNumber.Zero;var payout=f.Catalog.Encounters[f.Catalog.Stages[result.StageId].EncounterIds.Last()].ExpBudget.Multiply(Factor(7));for(long n=0;n<result.VirtualClears;n++)exp=exp.Add(payout);
            Assert.That(result.ExpGranted,Is.EqualTo(exp));var after=f.Reload(session.CaptureAtSafePoint());Assert.That(after.Account.ProgressExpTier,Is.EqualTo(7));Assert.That(after.Account.CumulativeDamageTaken,Is.EqualTo(s.Account.CumulativeDamageTaken));
            Assert.That(after.Combat.Time,Is.EqualTo(s.Combat.Time));Assert.That(after.Combat.PendingEvents,Is.EqualTo(s.Combat.PendingEvents));Assert.That(after.Random.Combat.State,Is.EqualTo(s.Random.Combat.State));
            var bytes=f.Encode(after);Assert.That(session.SettleOfflineReturn(at.AddMinutes(5),f.Balance,f.Rewards).Applied,Is.False);Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
        }

        [Test]
        public void OfflineTraversalPreservesRunChargeClocksAndResumesCombat()
        {
            var state = f.State();
            var stage = f.Catalog.Stages[state.Run.SelectedStageId];
            var combatTime = new SimTime(60_000_000);
            f.Strong(state);
            CE12Fixture.Set(state.Run, "AutoPush", true);
            CE12Fixture.Set(state.Combat, "Time", combatTime);
            state.Account.OnlineStageSourceFrontier[stage.Id] = stage.EncounterIds.Count;
            state.Run.RecentKills.Add(59_000_000);
            state.Run.FeastExpiries.Add(64_000_000);
            f.Prepare(state);

            var departure = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
            var session = f.Binding.CreateSession(state);
            session.MarkOfflineDeparture(departure);
            session = f.Binding.CreateSession(f.Reload(session.CaptureAtSafePoint()));

            GameState saved = null;
            session.SettleOfflineReturn(departure.AddMinutes(5), f.Balance, f.Rewards,
                persist: draft => saved = f.Reload(draft));

            Assert.That(saved.Run.StageRequiredClears[stage.Id], Is.GreaterThan(0));
            Assert.That(saved.Offline.Suspended, Is.False);
            Assert.That(saved.Combat.Active, Is.False);
            Assert.That(saved.Combat.Time, Is.EqualTo(combatTime));
            Assert.That(saved.Run.RecentKills, Is.EqualTo(state.Run.RecentKills));
            Assert.That(saved.Run.FeastExpiries, Is.EqualTo(state.Run.FeastExpiries));

            f.Loop(session).Advance(SimDuration.FromSeconds(1));
            Assert.That(session.CaptureAtSafePoint().Combat.Time.Microseconds, Is.GreaterThan(combatTime.Microseconds));
        }
    }
}
