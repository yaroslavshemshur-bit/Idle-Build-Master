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
    }
}
