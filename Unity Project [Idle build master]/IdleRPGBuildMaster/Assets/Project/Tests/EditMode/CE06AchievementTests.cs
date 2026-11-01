using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class CE06AchievementTests
    {
        private CE06Fixture f;
        private static ContentId Id(string id)=>CE06Fixture.Id(id);
        [SetUp] public void Setup()=>f=new CE06Fixture();
        [TearDown] public void Cleanup()=>f.Dispose();
        private byte[] Encode(GameState state)=>new UnityJsonSaveCodec().Encode(state,f.Catalog);
        private GameState Reload(GameState state)
        {var bytes=Encode(state);var loaded=new UnityJsonSaveCodec().Decode(bytes,f.Catalog,f.Versions);Assert.That(Encode(loaded),Is.EqualTo(bytes));return loaded;}
        [TestCase("P014",-1)][TestCase("P014",0)][TestCase("P014",1)]
        [TestCase("P015",-1)][TestCase("P015",0)][TestCase("P015",1)]
        [TestCase("P016",-1)][TestCase("P016",0)][TestCase("P016",1)]
        [TestCase("P017",-1)][TestCase("P017",0)][TestCase("P017",1)]
        [TestCase("P018",-1)][TestCase("P018",0)][TestCase("P018",1)]
        [TestCase("P019",-1)][TestCase("P019",0)][TestCase("P019",1)]
        public void EachApprovedThresholdUsesResolvedMetricAndUnlocksOnlyAtOrAboveBoundary(string id,int delta)
        {
            var state=f.State();f.Boundary(state,id,delta);
            var rule=PowerStatAchievementRules.Ce06.Single(r=>r.PowerId==Id(id));
            Assert.That(Math.Sign(f.Metric(state,rule.Stat).CompareTo(rule.Threshold)),Is.EqualTo(Math.Sign(delta)));
            var before=Encode(state);var eligible=f.Achievements.NewlyEligible(state);
            Assert.That(eligible.Contains(Id(id)),Is.EqualTo(delta>=0));Assert.That(Encode(state),Is.EqualTo(before),"Evaluation is read-only");
            var session=new GameSession(state,f.Catalog);var observed=session.ObserveStatAchievements(f.Achievements);
            var after=Reload(session.CaptureAtSafePoint());
            Assert.That(after.Account.UnlockedPowers.Contains(Id(id)),Is.EqualTo(delta>=0));
            Assert.That(after.Run.OwnedPowers,Is.Empty);Assert.That(after.Run.Exp,Is.EqualTo(state.Run.Exp));
            Assert.That(after.Random.Combat.State,Is.EqualTo(state.Random.Combat.State));Assert.That(after.Random.Offers.State,Is.EqualTo(state.Random.Offers.State));
            var once=Encode(after);var again=session.ObserveStatAchievements(f.Achievements);
            Assert.That(again.NewlyUnlocked,Is.Empty);Assert.That(again.Revision,Is.EqualTo(observed.Revision));Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(once));
        }
        [TestCase("P014")][TestCase("P015")][TestCase("P016")][TestCase("P017")][TestCase("P018")][TestCase("P019")]
        public void TemporaryCommittedPeakUnlocksPermanentlyBeforeExpiryAndSurvivesReload(string id)
        {
            var rule=PowerStatAchievementRules.Ce06.Single(r=>r.PowerId==Id(id));
            bool synthetic=rule.Stat==CombatStat.Agility||rule.Stat==CombatStat.Accuracy;
            if(synthetic){f.Dispose();f=new CE06Fixture(rule.Stat);}
            var state=f.State(synthetic?f.SyntheticPower:"P013");
            if(rule.Stat==CombatStat.Block)
            {
                CE06Fixture.Primary(state,PrimaryStatKind.Strength,id=="P018"?5000:50000);
                CE06Fixture.Primary(state,PrimaryStatKind.Vitality,id=="P018"?999:9999);
            }
            else
            {
                f.Boundary(state,id,-1);CE06Fixture.Primary(state,PrimaryStatKind.Vitality,10000);
            }
            var session=new GameSession(state,f.Catalog);session.ObserveStatAchievements(f.Achievements);
            state=session.CaptureAtSafePoint();Assert.That(state.Account.UnlockedPowers.Contains(Id(id)),Is.False);
            state=f.BattleFrom(state);state=f.Randomize(state,f.Seed(state,2));f.Schedule(state.Combat,state.Combat.Time,2);
            state=f.WithCombat(state,f.Advance(state,state.Combat.Time,1));
            Assert.That(state.Combat.Effects.Count,Is.EqualTo(1));Assert.That(f.Metric(state,rule.Stat).CompareTo(rule.Threshold),Is.GreaterThan(0));
            session=new GameSession(state,f.Catalog);Assert.That(session.ObserveStatAchievements(f.Achievements).NewlyUnlocked,Does.Contain(Id(id)));
            state=Reload(session.CaptureAtSafePoint());
            f.Schedule(state.Combat,new SimTime(100000000),state.Combat.Actors.Select(a=>a.InstanceId).ToArray());
            long expiry=state.Combat.Effects[0].ExpiresAt.Microseconds;
            state=f.WithCombat(state,f.Advance(state,new SimTime(expiry)));
            Assert.That(state.Combat.Effects,Is.Empty);Assert.That(f.Metric(state,rule.Stat).CompareTo(rule.Threshold),Is.LessThan(0));
            session=new GameSession(Reload(state),f.Catalog);var before=Encode(session.CaptureAtSafePoint());
            Assert.That(session.ObserveStatAchievements(f.Achievements).NewlyUnlocked,Is.Empty);
            Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(before));
            Assert.That(session.CaptureAtSafePoint().Account.UnlockedPowers.Contains(Id(id)),Is.True);
            Assert.That(session.CaptureAtSafePoint().Run.OwnedPowers.Contains(Id(id)),Is.False);
        }
        [TestCase("P014","P001",100)][TestCase("P015","P002",1000)][TestCase("P016","P002",100)]
        public void PassiveMultiplierCountsRatherThanOnlyPurchasedPrimary(string target,string owned,long raw)
        {
            var state=f.State(owned);var stat=target=="P014"?PrimaryStatKind.Strength:PrimaryStatKind.Agility;
            CE06Fixture.Primary(state,stat,raw);
            var rule=PowerStatAchievementRules.Ce06.Single(r=>r.PowerId==Id(target));
            var primary=PrimaryStatProgression.Resolve(state.Run,f.Balance);
            Assert.That((stat==PrimaryStatKind.Strength?primary.Strength:primary.Agility).CompareTo(rule.Threshold),Is.LessThan(0));
            var session=new GameSession(state,f.Catalog);Assert.That(session.ObserveStatAchievements(f.Achievements).NewlyUnlocked,Does.Contain(Id(target)));
            Assert.That(session.CaptureAtSafePoint().Run.OwnedPowers,Is.EquivalentTo(new[]{Id(owned)}));
        }
        [Test] public void EquippedProceduralAgilityCountsAndRemovingGearDoesNotRevokeUnlock()
        {
            var state=f.State();state.Run.Inventory.Add(new ItemInstanceState {InstanceId=1,DefinitionId=Id("procedural-accessory"),
                ItemLevel=5000,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{Id("affix.agility")},SourceLocationId=Id("location-01")});
            state.Run.PendingEquipment.Add(1);state.Run.NextItemSequence=2;
            var session=new GameSession(state,f.Catalog);
            Assert.That(session.Execute(new ResolveEquipmentCommand("equip",state.Revision,state.Run.RunId,1,false)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ObserveStatAchievements(f.Achievements).NewlyUnlocked,Does.Contain(Id("P016")));
            state=Reload(session.CaptureAtSafePoint());state.Run.EquippedItems.Clear();state.Run.Inventory.Clear();
            session=new GameSession(Reload(state),f.Catalog);Assert.That(session.ObserveStatAchievements(f.Achievements).NewlyUnlocked,Is.Empty);
            Assert.That(session.CaptureAtSafePoint().Account.UnlockedPowers.Contains(Id("P016")),Is.True);
        }
        [TestCase("P014")][TestCase("P015")][TestCase("P016")][TestCase("P017")][TestCase("P018")][TestCase("P019")]
        public void PermanentUnlockSurvivesRealResetWithoutOwnershipOrReplay(string target)
        {
            var state=f.State();f.Boundary(state,target);CE06Fixture.Set(state.Account,"ResetUnlocked",true);CE06Fixture.Set(state.Run,"HighestResetDepth",100);
            var session=new GameSession(state,f.Catalog);session.ObserveStatAchievements(f.Achievements);
            state=Reload(session.CaptureAtSafePoint());session=new GameSession(state,f.Catalog);
            var preparation=session.ReadResetPreparation(f.Balance);
            var command=new ConfirmResetCommand("achievement-reset",state.Revision,state.Run.RunId,preparation.ContextId,Array.Empty<ContentId>(),"ce06-next",606,new DateTime(2026,11,1,0,0,0,DateTimeKind.Utc));
            Assert.That(session.Execute(command,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.Execute(command,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            state=Reload(session.CaptureAtSafePoint());Assert.That(state.Account.UnlockedPowers.Contains(Id(target)),Is.True);Assert.That(state.Run.OwnedPowers,Is.Empty);
            session=new GameSession(state,f.Catalog);var before=Encode(state);
            Assert.That(session.ObserveStatAchievements(f.Achievements).NewlyUnlocked,Is.Empty);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(before));
            Assert.That(state.Run.PendingPowerOffer,Is.Empty);Assert.That(state.Run.PendingPowerChoiceMilestones,Is.Empty);
        }
        [TestCase("P014")][TestCase("P015")][TestCase("P016")][TestCase("P017")][TestCase("P018")][TestCase("P019")]
        public void PurchaseThenUnlockPreservesExistingOfferAndNoExtraGrantAfterLoad(string target)
        {
            var state=f.State();CE06Fixture.Set(state.Run,"Exp",GameNumber.Create(1,30));
            var oldCredit=Id("location-01.normal-choice");state.Run.TriggeredMilestones.Add(oldCredit);state.Run.PendingPowerChoiceMilestones.Add(oldCredit);
            var session=new GameSession(state,f.Catalog);var offers=new WeightedPowerOfferPolicy(f.Catalog,f.Balance);session.GenerateNextPowerOffer(offers);
            var fixedOffer=session.CaptureAtSafePoint().Run.PendingPowerOffer.ToArray();var random=session.CaptureAtSafePoint().Random.Offers.State;
            var desired=f.State();f.Boundary(desired,target);
            foreach(var stat in new[]{PrimaryStatKind.Strength,PrimaryStatKind.Vitality,PrimaryStatKind.Agility,PrimaryStatKind.Dexterity})
                if(desired.Run.PurchasedStats.TryGetValue(PrimaryStatProgression.Id(stat),out long count)&&count>0)
                    Assert.That(session.Execute(new BuyStatUpgradeCommand("buy-"+stat,session.ReadView().Revision,stat,count),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));
            var afterPurchase=session.CaptureAtSafePoint();Assert.That(afterPurchase.Account.UnlockedPowers.Contains(Id(target)),Is.False,"No production observer auto-binding in CE06");
            var unlocked=session.ObserveStatAchievements(f.Achievements);Assert.That(unlocked.NewlyUnlocked,Does.Contain(Id(target)));
            state=Reload(session.CaptureAtSafePoint());Assert.That(state.Run.PendingPowerOffer,Is.EqualTo(fixedOffer));Assert.That(state.Run.ActivePowerOfferMilestoneId,Is.EqualTo(oldCredit));
            Assert.That(state.Random.Offers.State,Is.EqualTo(random));Assert.That(state.Run.OwnedPowers,Is.Empty);Assert.That(state.Run.Exp,Is.EqualTo(afterPurchase.Run.Exp));
            session=new GameSession(state,f.Catalog);var bytes=Encode(state);session.GenerateNextPowerOffer(offers);
            Assert.That(session.ObserveStatAchievements(f.Achievements).NewlyUnlocked,Is.Empty);Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
        }
        [Test] public void FutureOfferUsesNewUnlocksWhileOldOfferConsumesOnlyOneCredit()
        {
            var state=f.State();foreach(var stat in new[]{PrimaryStatKind.Strength,PrimaryStatKind.Vitality,PrimaryStatKind.Agility,PrimaryStatKind.Dexterity})CE06Fixture.Primary(state,stat,100000);
            var old=Id("location-01.normal-choice");var next=Id("location-02.choice-depth-101");state.Run.TriggeredMilestones.UnionWith(new[]{old,next});state.Run.PendingPowerChoiceMilestones.AddRange(new[]{old,next});
            var session=new GameSession(state,f.Catalog);var offers=new WeightedPowerOfferPolicy(f.Catalog,f.Balance);session.GenerateNextPowerOffer(offers);var original=session.CaptureAtSafePoint().Run.PendingPowerOffer.ToArray();
            Assert.That(session.ObserveStatAchievements(f.Achievements).NewlyUnlocked,Is.EquivalentTo(CE06Fixture.PowerIds.Select(Id)));
            state=Reload(session.CaptureAtSafePoint());session=new GameSession(state,f.Catalog);
            Assert.That(session.Execute(new ChoosePowerCommand("choose-old",state.Revision,original[0])).Status,Is.EqualTo(CommandStatus.Applied));session.GenerateNextPowerOffer(offers);
            state=Reload(session.CaptureAtSafePoint());Assert.That(state.Run.PendingPowerOffer.Any(id=>CE06Fixture.PowerIds.Contains(id.Value)),Is.True);
            Assert.That(state.Run.ActivePowerOfferMilestoneId,Is.EqualTo(next));Assert.That(state.Run.PendingPowerChoiceMilestones,Is.EqualTo(new[]{next}));
            Assert.That(state.Run.OwnedPowers,Is.EquivalentTo(new[]{original[0]}));
        }
        [Test] public void DormantCreditBecomesEligibleWithoutNewCreditOrAutomaticOwnership()
        {
            var state=f.State("P001","P002","P003");var credit=Id("location-02.choice-depth-101");state.Run.TriggeredMilestones.Add(credit);state.Run.PendingPowerChoiceMilestones.Add(credit);
            var session=new GameSession(state,f.Catalog);var offers=new WeightedPowerOfferPolicy(f.Catalog,f.Balance);session.GenerateNextPowerOffer(offers);Assert.That(session.CaptureAtSafePoint().Run.PendingPowerOffer,Is.Empty);
            state=session.CaptureAtSafePoint();CE06Fixture.Primary(state,PrimaryStatKind.Agility,100);session=new GameSession(state,f.Catalog);
            Assert.That(session.ObserveStatAchievements(f.Achievements).NewlyUnlocked,Does.Contain(Id("P016")));session.GenerateNextPowerOffer(offers);
            state=Reload(session.CaptureAtSafePoint());Assert.That(state.Run.PendingPowerOffer,Is.EqualTo(new[]{Id("P016")}));Assert.That(state.Run.PendingPowerChoiceMilestones,Is.EqualTo(new[]{credit}));
            Assert.That(state.Run.OwnedPowers.Contains(Id("P016")),Is.False);
        }
        [Test] public void ResetAttemptWithFormedOfferIsRejectedWithoutRerollOrGrant()
        {
            var state=f.State();CE06Fixture.Set(state.Account,"ResetUnlocked",true);CE06Fixture.Set(state.Run,"HighestResetDepth",100);f.Boundary(state,"P014");
            var credit=Id("location-01.normal-choice");state.Run.TriggeredMilestones.Add(credit);state.Run.PendingPowerChoiceMilestones.Add(credit);
            var session=new GameSession(state,f.Catalog);session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(f.Catalog,f.Balance));session.ObserveStatAchievements(f.Achievements);
            state=session.CaptureAtSafePoint();var bytes=Encode(state);var preparation=session.ReadResetPreparation(f.Balance);
            var command=new ConfirmResetCommand("blocked-reset",state.Revision,state.Run.RunId,preparation.ContextId,Array.Empty<ContentId>(),"blocked-next",1,new DateTime(2026,11,1,0,0,0,DateTimeKind.Utc));
            var result=session.Execute(command,purchaseBalance:f.Balance);
            Assert.That(result.Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(result.Reason,Is.EqualTo("PendingPowerChoice"));
            Assert.That(Encode(Reload(session.CaptureAtSafePoint())),Is.EqualTo(bytes));Assert.That(session.CaptureAtSafePoint().Run.OwnedPowers,Is.Empty);
        }
        [Test] public void InFlightSnapshotCannotUnlockAndAnotherCatalogCannotPublishIntoSession()
        {
            var state=f.State();f.Boundary(state,"P014");CE06Fixture.Set(state.Combat,"IsResolving",true);
            Assert.Throws<InvalidOperationException>(()=>f.Achievements.NewlyEligible(state));var session=new GameSession(state,f.Catalog);
            Assert.Throws<InvalidOperationException>(()=>session.ObserveStatAchievements(f.Achievements));
            using(var other=new CE06Fixture())Assert.Throws<InvalidOperationException>(()=>new GameSession(f.State(),f.Catalog).ObserveStatAchievements(other.Achievements));
        }
        [TestCase("stat")][TestCase("threshold")]
        public void AchievementSelectorsAndThresholdsAffectHashAndRejectUnapprovedChange(string changed)
        {
            var key=Id("power.achievement."+changed+".P014");var parameters=f.Parameters.Select(p=>p.Key==key?new KeyValuePair<ContentId,BalanceValue>(key,new BalanceValue(p.Value.Kind,p.Value.Number.Add(GameNumber.One))):p).ToArray();
            var balance=new BalanceCatalog(f.Balance.Revision,parameters);var catalog=f.Compile(balance);
            Assert.That(catalog.MechanicalHash,Is.Not.EqualTo(f.Catalog.MechanicalHash));Assert.Throws<InvalidOperationException>(()=>new StatAchievementUnlockPolicy(catalog,balance));
        }
    }
}
