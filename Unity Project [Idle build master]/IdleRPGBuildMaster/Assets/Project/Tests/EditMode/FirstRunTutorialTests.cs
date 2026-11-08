using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using NUnit.Framework;
using static IBM.Tests.EditMode.CE12Fixture;

namespace IBM.Tests.EditMode
{
    public sealed class FirstRunTutorialTests
    {
        [Test]
        public void ProductionStarterDrawAlwaysIncludesGiantForEnrolledProfiles()
        {
            var fixture = new CE12Fixture();
            var milestone = Id("location-01.starter-choice");
            var policy = new WeightedPowerOfferPolicy(fixture.Catalog, fixture.Balance);
            bool sawUnenrolledOfferWithoutGiant = false;
            for (ulong seed = 1; seed <= 24; seed++)
            {
                var state = fixture.State();
                state.Run.TriggeredMilestones.Add(milestone);
                state.Run.PendingPowerChoiceMilestones.Add(milestone);
                Set(state, "Random", SessionRandomState.Create(seed));
                var ordinary = fixture.Binding.CreateSession(state).GenerateNextPowerOffer(policy);
                sawUnenrolledOfferWithoutGiant |= !ordinary.Options.Contains(GameSession.TutorialPower);
                state.Account.Tutorial = TutorialProgress.Enabled;
                var session = fixture.Binding.CreateSession(state);
                var guided = session.GenerateNextPowerOffer(policy);
                Assert.That(guided.Options.Count, Is.EqualTo(ordinary.Options.Count), $"seed {seed}");
                Assert.That(guided.Options, Does.Contain(GameSession.TutorialPower), $"seed {seed}");
                Assert.That(session.ReadTutorial().Power, Is.True, $"seed {seed}");
            }
            Assert.That(sawUnenrolledOfferWithoutGiant, Is.True);
        }

        [Test]
        public void StarterOfferRequiresGiantOnlyForEnrolledProfile()
        {
            var fixture = new CE12Fixture();
            var state = fixture.State();
            var offer = fixture.Catalog.Locations.Values.SelectMany(location => location.Milestones)
                .Where(milestone => milestone.FixedOfferOptions.Contains(GameSession.TutorialPower))
                .OrderBy(milestone => milestone.Point).First();
            state.Run.PendingPowerChoiceMilestones.Add(offer.Id);
            state.Run.PendingPowerOffer.AddRange(offer.FixedOfferOptions);
            Set(state.Run, "ActivePowerOfferMilestoneId", offer.Id);
            var alternative = offer.FixedOfferOptions.First(id => id != GameSession.TutorialPower);
            var existing = new GameSession(state, fixture.Catalog);
            Assert.That(existing.Execute(new ChoosePowerCommand("existing", existing.ReadView().Revision, alternative)).Status,
                Is.EqualTo(CommandStatus.Applied));

            state.Account.Tutorial = TutorialProgress.Enabled;
            var enrolled = new GameSession(state, fixture.Catalog);
            Assert.That(enrolled.ReadTutorial().Power, Is.True);
            Assert.That(enrolled.Execute(new ChoosePowerCommand("wrong", enrolled.ReadView().Revision, alternative)).Reason,
                Is.EqualTo("TutorialPowerRequired"));
            Assert.That(enrolled.Execute(new ChoosePowerCommand("giant", enrolled.ReadView().Revision, GameSession.TutorialPower)).Status,
                Is.EqualTo(CommandStatus.Applied));
            Assert.That(fixture.Reload(enrolled.CaptureAtSafePoint()).Account.Tutorial,
                Is.EqualTo(TutorialProgress.Enabled | TutorialProgress.Power));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FarmStartsOnlyAfterTheFirstWinOnStageFour(bool autoPush)
        {
            var fixture = new CE12Fixture();
            var state = StateOnStageFour(fixture, 0);
            Set(state.Run, "AutoPush", autoPush);
            fixture.Prepare(state);
            Set(state.Combat, "Time", new SimTime(20_000_000));
            Assert.That(fixture.Binding.CreateSession(state).ReadTutorial().Farm, Is.False);
            var session = fixture.Binding.CreateSession(fixture.Cleared(state));
            Assert.That(session.ReadTutorial().Farm, Is.False);
            Assert.That(session.ResolveEncounterClear(fixture.Rewards).Applied, Is.True);
            Assert.That(session.ReadTutorial().Farm, Is.True);
            Assert.That(session.ReadTutorial().StrengthShop, Is.False);
            Assert.That(session.ReadRewards().Balance, Is.Zero);
        }

        [Test]
        public void FifthWinGrantsCrystalsOnceAndOnlyTheStrengthPurchaseCompletesTheLesson()
        {
            var fixture = new CE12Fixture();
            var state = StateOnStageFour(fixture, 4);
            state.Account.Tutorial = TutorialProgress.Enabled | TutorialProgress.FarmStarted;
            state.Account.Rewards.Balance = 10;
            Set(state.Run, "AutoPush", false);
            var session = fixture.Binding.CreateSession(state);
            var auto = new SetAutoPushCommand("resume", session.ReadView().Revision, true);
            Assert.That(session.ReadTutorial().StrengthShop, Is.False);
            Assert.That(session.AdvancesTutorial(auto), Is.True);
            Assert.Throws<IOException>(() => session.ExecutePersisted(auto, _ => throw new IOException(), fixture.Balance));
            Assert.That(session.ReadTutorial().StrengthShop, Is.False);
            Assert.That(session.QuoteShop("str").Balance, Is.EqualTo(10));

            Assert.That(session.Execute(auto).Status, Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.Execute(auto).Status, Is.EqualTo(CommandStatus.AlreadyApplied));
            Assert.That(session.Execute(new SetAutoPushCommand("enable-again", session.ReadView().Revision, true)).Status,
                Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ReadTutorial().StrengthShop, Is.False);
            Assert.That(session.QuoteShop("str").Balance, Is.EqualTo(10));
            session = fixture.Binding.CreateSession(fixture.Cleared(fixture.Prepare(session.CaptureAtSafePoint())));
            Assert.That(session.ResolveEncounterClear(fixture.Rewards).Applied, Is.True);
            Assert.That(session.ResolveEncounterClear(fixture.Rewards).Applied, Is.False);
            session = fixture.Binding.CreateSession(fixture.Reload(session.CaptureAtSafePoint()));
            var strength = session.QuoteShop("str");
            Assert.That(strength.Balance, Is.EqualTo(60));
            Assert.That(strength.Price, Is.EqualTo(50));
            Assert.That(session.ReadTutorial().StrengthShop, Is.True);

            var other = new PurchaseShopCommand("offline", session.ReadView().Revision, session.QuoteShop("offline"));
            Assert.That(session.Execute(other).Status, Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ReadTutorial().StrengthShop, Is.True);
            var purchase = new PurchaseShopCommand("strength", session.ReadView().Revision, session.QuoteShop("str"));
            Assert.Throws<IOException>(() => session.ExecutePersisted(purchase, _ => throw new IOException(),
                fixture.Balance, fixture.Transition));
            Assert.That(session.ReadTutorial().StrengthShop, Is.True);
            Assert.That(session.QuoteShop("str").Balance, Is.EqualTo(50));
            Assert.That(session.Execute(purchase, fixture.Transition).Status, Is.EqualTo(CommandStatus.Applied));
            session = fixture.Binding.CreateSession(fixture.Reload(session.CaptureAtSafePoint()));
            Assert.That(session.ReadTutorial().StrengthShop, Is.False);
            Assert.That(session.ReadTutorial().Has(TutorialProgress.StrengthShop), Is.True);
            Assert.That(session.ReadShop().Strength, Is.EqualTo(1));
            Assert.That(session.QuoteShop("str").Balance, Is.Zero);
        }

        [TestCase(1)]
        [TestCase(5)]
        public void FifthWinCreditsEarlyBuyersWithoutOpeningTheShopLesson(int strengthLevel)
        {
            var fixture = new CE12Fixture();
            var state = StateOnStageFour(fixture, 4);
            state.Account.Tutorial |= TutorialProgress.Farm;
            state.Account.Shop.Strength = strengthLevel;
            var session = fixture.Binding.CreateSession(fixture.Cleared(fixture.Prepare(state)));
            Assert.That(session.ResolveEncounterClear(fixture.Rewards).Applied, Is.True);
            Assert.That(session.QuoteShop("str").Balance, Is.EqualTo(50));
            Assert.That(session.ReadTutorial().StrengthShop, Is.False);
            Assert.That(session.ReadTutorial().Has(TutorialProgress.StrengthShop), Is.True);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FirstLocationGrantsExactlyTheStarterAndNormalPowerChoices(bool firstRun)
        {
            var fixture = new CE12Fixture();
            var location = fixture.Catalog.Locations[Id("location-01")];
            var choices = Enumerable.Range(0, location.ProgressStageCount)
                .SelectMany(index =>
                {
                    int slots = fixture.Catalog.Stages[location.StageIds[index]].EncounterIds.Count;
                    return LocationProgression.CrossedSourceSlots(location, index, slots, 0, slots, firstRun);
                })
                .Where(milestone => milestone.Kind == ProgressMilestoneKind.PowerChoice)
                .Select(milestone => milestone.Id);
            Assert.That(choices, Is.EqualTo(new[]{Id("location-01.starter-choice"), Id("location-01.normal-choice")}));
        }

        static GameState StateOnStageFour(CE12Fixture fixture, long clears)
        {
            var state = fixture.State();
            state.Account.Tutorial = TutorialProgress.Enabled;
            var stages = fixture.Catalog.Locations[Id("location-01")].StageIds;
            foreach (var stage in stages.Take(3))
            {
                int required = fixture.Catalog.Stages[stage].BaseRequiredEncounters;
                state.Run.StageRequiredClears[stage] = required;
                state.Run.StageEncounterRequirements[stage] = required;
                state.Run.CompletedStages.Add(stage);
                state.Run.CompletedStageOrder.Add(stage);
                state.Account.DiscoveredStages.Add(stage);
            }
            var fourth = stages[3];
            Set(state.Run, "SelectedStageId", fourth);
            state.Account.DiscoveredStages.Add(fourth);
            state.Run.StageEncounterRequirements[fourth] = fixture.Catalog.Stages[fourth].BaseRequiredEncounters;
            if (clears > 0) state.Run.StageRequiredClears[fourth] = clears;
            return state;
        }

        [Test]
        public void FirstResetPointsWaitForReceiptAndAcknowledgementNeverSpendsThem()
        {
            var fixture = new CE12Fixture();
            var state = fixture.State();
            state.Account.Tutorial = TutorialProgress.Enabled;
            Set(state.Account, "ResetUnlocked", true);
            Set(state.Run, "HighestResetDepth", 50);
            var session = new GameSession(state, fixture.Catalog);
            Assert.That(session.Execute(fixture.Reset(session), purchaseBalance: fixture.Balance).Status,
                Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ReadTutorial().Points, Is.False);
            var receipt = session.ReadResetResult(fixture.Balance).Receipt;
            Assert.That(session.Execute(new AcknowledgeResetResultCommand("continue", session.ReadView().Revision, receipt.OperationId)).Status,
                Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ReadTutorial().Points, Is.True);
            var balance = session.ReadResetScreen().Balance;
            var understood = new AcknowledgeTutorialCommand("understood", session.ReadView().Revision, TutorialProgress.Points);
            Assert.Throws<IOException>(() => session.ExecutePersisted(understood, _ => throw new IOException(), fixture.Balance));
            Assert.That(session.ReadTutorial().Points, Is.True);
            Assert.That(session.Execute(understood).Status, Is.EqualTo(CommandStatus.Applied));
            var restored = new GameSession(fixture.Reload(session.CaptureAtSafePoint()), fixture.Catalog, fixture.Binding.ResetTuning);
            Assert.That(restored.ReadTutorial().Points, Is.False);
            Assert.That(restored.ReadResetScreen().Balance, Is.EqualTo(balance));
        }
    }
}
