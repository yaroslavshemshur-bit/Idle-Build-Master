using System;
using System.IO;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class HardResetTests
    {
        static readonly DateTime Now=new DateTime(2026,11,11,11,0,0,DateTimeKind.Utc);
        CE12Fixture fixture;
        [SetUp] public void SetUp()=>fixture=new CE12Fixture();
        CreditVerifiedCrystalPurchaseCommand Purchase(GameSession session,string id,long amount,string profile=null)=>
            new CreditVerifiedCrystalPurchaseCommand(session.ReadView().Revision,
                new VerifiedCrystalPurchase(profile??session.CurrentProfileId,id,amount));

        [Test] public void ResetRestoresSpentPaidCrystalsAndNoAdsThroughARealSaveReload()
        {
            var state=fixture.State(2,"P001");
            CE12Fixture.Set(state.Account.Shop,"NoAdsOwned",true);
            CE12Fixture.Set(state.Account,"ResetPoints",GameNumber.FromInt64(900));
            state.Account.Rewards.Balance=75;
            state.Account.Rewards.Period=AccountRewards.Day(Now.Ticks);
            state.Account.Rewards.LoginEligible=state.Account.Rewards.LoginClaimed=true;
            state.Account.Rewards.DeveloperGiftClaimed=true;
            var session=fixture.Binding.CreateSession(state);
            string directory=Path.Combine(Path.GetTempPath(),"ibm-hard-reset-"+Guid.NewGuid().ToString("N"));
            try
            {
                var store=new FileSaveStore(directory);
                var saves=fixture.Binding.CreateSaves(store);
                Assert.That(session.ExecutePersisted(Purchase(session,"store:B",200),saves.SaveSnapshot,fixture.Balance).Status,Is.EqualTo(CommandStatus.Applied));
                Assert.That(session.ExecutePersisted(Purchase(session,"store:A",1000),saves.SaveSnapshot,fixture.Balance).Status,Is.EqualTo(CommandStatus.Applied));
                var shop=new PurchaseShopCommand("use-crystals",session.ReadView().Revision,session.QuoteShop("rare"));
                Assert.That(session.ExecutePersisted(shop,saves.SaveSnapshot,fixture.Balance).Status,Is.EqualTo(CommandStatus.Applied));
                Assert.That(session.ReadRewards().Balance,Is.EqualTo(1175));
                session=fixture.Binding.CreateSession(fixture.Binding.CreateSaves(store).RestoreOrThrow());

                var quote=session.QuoteHardReset();
                Assert.That(quote.PaidCrystals,Is.EqualTo(1200));
                Assert.That(session.HardReset(quote,11,Now,saves.SaveSnapshot).Status,Is.EqualTo(CommandStatus.Applied));
                var restarted=fixture.Binding.CreateSession(fixture.Binding.CreateSaves(store).RestoreOrThrow());
                var fresh=restarted.CaptureAtSafePoint();
                Assert.That(fresh.Account.ProfileId,Is.EqualTo(state.Account.ProfileId));
                Assert.That(fresh.Run.RunId,Is.Not.EqualTo(state.Run.RunId));
                Assert.That(fresh.Run.SelectedStageId,Is.EqualTo(fixture.Catalog.StartingStageId));
                Assert.That(fresh.Run.OwnedPowers,Is.Empty);
                Assert.That(fresh.Account.ResetPoints,Is.EqualTo(GameNumber.Zero));
                Assert.That(fresh.Account.Shop.Rare,Is.Zero);
                Assert.That(fresh.Account.Shop.NoAdsOwned,Is.True);
                Assert.That(fresh.Account.Rewards.CrystalsSpent,Is.Zero);
                Assert.That(fresh.Account.Rewards.Balance,Is.EqualTo(1200));
                Assert.That(fresh.Account.Rewards.LoginClaimed&&fresh.Account.Rewards.DeveloperGiftClaimed,Is.True);
                Assert.That(restarted.Execute(Purchase(restarted,"store:B",200)).Reason,Is.EqualTo("PurchaseAlreadyCredited"));
                Assert.That(restarted.HardReset(quote,22,Now,_=>Assert.Fail("Stale reset wrote a save")).Reason,Is.EqualTo("StaleHardReset"));
                Assert.That(restarted.HardReset(restarted.QuoteHardReset(),33,Now,saves.SaveSnapshot).Status,Is.EqualTo(CommandStatus.Applied));
                Assert.That(restarted.ReadRewards().Balance,Is.EqualTo(1200));
            }
            finally
            {
                if(Directory.Exists(directory))
                {
                    foreach(string file in Directory.GetFiles(directory))File.Delete(file);
                    Directory.Delete(directory);
                }
            }
        }

        [Test] public void ChangedReturnAmountAndWriteFailureCannotWipeProgress()
        {
            var state=fixture.State(2);
            state.Account.Rewards.Balance=75;
            var session=fixture.Binding.CreateSession(state);
            var stale=session.QuoteHardReset();
            Assert.That(session.Execute(Purchase(session,"wrong-profile",10,"other")).Reason,Is.EqualTo("PurchaseMismatch"));
            Assert.That(session.Execute(Purchase(session,"store:pack",100)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.HardReset(stale,11,Now,_=>Assert.Fail("Outdated quote wrote a save")).Reason,Is.EqualTo("StaleHardReset"));
            var fresh=session.QuoteHardReset();
            Assert.Throws<IOException>(()=>session.HardReset(fresh,12,Now,_=>throw new IOException("test")));
            Assert.That(session.CurrentRunId,Is.EqualTo(state.Run.RunId));
            Assert.That(session.ReadRewards().Balance,Is.EqualTo(175));
            Assert.That(session.QuoteHardReset().PaidCrystals,Is.EqualTo(100));
        }

        [Test] public void AllThreeBundleBonusesAndPaidCrystalsSurviveResetAndReload()
        {
            var state=fixture.State();
            var session=fixture.Binding.CreateSession(state);
            var baseline=session.CaptureAtSafePoint();
            var encounter=fixture.Catalog.Encounters[fixture.Catalog.Stages[baseline.Run.SelectedStageId].EncounterIds[0]];
            GameNumber Strength(GameState s)=>fixture.Hero.ResolvePrimary(s.Run,s.Combat,PrimaryStatKind.Strength,s.Account);
            GameNumber Exp(GameState s)=>fixture.Rewards.Resolve(encounter,s,new Pcg32(1,2)).ExpGranted;
            var expected=GameNumber.FromInt64(9);
            foreach(var bundle in StoreBundle.All)
            {
                var purchase=VerifiedCrystalPurchase.ForBundle(session.CurrentProfileId,bundle.ProductId+"-tx",bundle.ProductId);
                Assert.That(session.ExecutePersisted(new CreditVerifiedCrystalPurchaseCommand(session.ReadView().Revision,purchase),
                    s=>fixture.Reload(s),fixture.Balance).Status,Is.EqualTo(CommandStatus.Applied));
                Assert.That(session.Execute(new CreditVerifiedCrystalPurchaseCommand(session.ReadView().Revision,purchase)).Reason,
                    Is.EqualTo("PurchaseAlreadyCredited"));
            }
            var bought=session.CaptureAtSafePoint();
            Assert.That(Strength(bought),Is.EqualTo(Strength(baseline).Multiply(expected)));
            Assert.That(Exp(bought),Is.EqualTo(Exp(baseline).Multiply(expected)));
            var otherTransaction=VerifiedCrystalPurchase.ForBundle(session.CurrentProfileId,"different",StoreBundle.All[0].ProductId);
            Assert.That(session.Execute(new CreditVerifiedCrystalPurchaseCommand(session.ReadView().Revision,otherTransaction)).Reason,Is.EqualTo("BundleAlreadyOwned"));
            var shop=new PurchaseShopCommand("spend-bundle-crystals",session.ReadView().Revision,session.QuoteShop("rare"));
            Assert.That(session.Execute(shop).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ReadRewards().Balance,Is.EqualTo(3400));
            Assert.That(session.QuoteHardReset().PaidCrystals,Is.EqualTo(3500));
            GameState reloaded=null;
            Assert.That(session.HardReset(session.QuoteHardReset(),88,Now,s=>reloaded=fixture.Reload(s)).Status,Is.EqualTo(CommandStatus.Applied));
            var restarted=fixture.Binding.CreateSession(reloaded);
            Assert.That(restarted.ReadRewards().Balance,Is.EqualTo(3500));
            foreach(var bundle in StoreBundle.All)Assert.That(restarted.OwnsBundle(bundle.ProductId),Is.True);
            Assert.That(Strength(reloaded),Is.EqualTo(Strength(baseline).Multiply(expected)));
            Assert.That(Exp(reloaded),Is.EqualTo(Exp(baseline).Multiply(expected)));
        }

        [Test] public void EveryGooglePlayCrystalPackCanRepeatButAReplayedTokenCannotCreditAgain()
        {
            var session=fixture.Binding.CreateSession(fixture.State());
            long expected=0;
            Assert.That(StoreCrystalPack.All.Count,Is.EqualTo(5));
            foreach(var pack in StoreCrystalPack.All)
            {
                Assert.That(StoreCrystalPack.Find(pack.ProductId),Is.SameAs(pack));
                for(int purchaseNumber=0;purchaseNumber<2;purchaseNumber++)
                {
                    string token="GooglePlay:"+pack.ProductId+":"+purchaseNumber;
                    var purchase=new VerifiedCrystalPurchase(session.CurrentProfileId,token,pack.Crystals);
                    var command=new CreditVerifiedCrystalPurchaseCommand(session.ReadView().Revision,purchase);
                    Assert.That(session.ExecutePersisted(command,s=>fixture.Reload(s),fixture.Balance).Status,Is.EqualTo(CommandStatus.Applied));
                    expected+=pack.Crystals;
                    Assert.That(session.Execute(new CreditVerifiedCrystalPurchaseCommand(session.ReadView().Revision,purchase)).Reason,
                        Is.EqualTo("PurchaseAlreadyCredited"));
                    Assert.That(session.ReadRewards().Balance,Is.EqualTo(expected));
                }
            }
            Assert.That(session.QuoteHardReset().PaidCrystals,Is.EqualTo(expected));
        }
    }
}
