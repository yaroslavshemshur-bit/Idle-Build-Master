using System;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class PetProgressionTests
    {
        private ProductionCatalogBinding binding;
        private GameSession session;
        private DateTime now;
        private int operation;

        [SetUp]
        public void Initialize()
        {
            var fixture = new CE12Fixture();
            binding = new ProductionCatalogBinding(fixture.Asset,
                AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(CE12PublicationTests.BalancePath),
                pets: Resources.Load<TextAsset>("PetCatalog"));
            now = new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc);
            var state = GameSession.CreateFreshState(binding.Content, binding.Versions, "pets-test", 42, now);
            state.Account.Rewards.Balance = 10_000;
            CE12Fixture.Set(state.Account, "ResetPoints", GameNumber.FromInt64(1_000_000));
            session = binding.CreateSession(state, petUtcNow: () => now);
            operation = 0;
        }

        [Test]
        public void IncubationUpgradesPreserveElapsedTimeAndPaidSkipLeavesManualClaim()
        {
            ulong id = StartEgg(PetRarity.Epic);
            now = now.AddHours(1);
            AssertApplied(Send(PetAction.UpgradeNest));
            AssertApplied(Send(PetAction.UpgradeGlobal));
            Assert.That(session.PetIncubationRemaining(0).TotalSeconds, Is.EqualTo(23_184));
            Reload();
            Assert.That(session.PetIncubationRemaining(0).TotalSeconds, Is.EqualTo(23_184));
            AssertApplied(Send(PetAction.Skip, id: id));
            Assert.That(session.ReadPets().Nest(0).Occupied, Is.True);
            Assert.That(session.ReadPets().LifetimeObtained, Is.Zero);
            Assert.That(session.CaptureAtSafePoint().Account.Rewards.Balance, Is.EqualTo(10_000 - 1000 - 100 - 129));
            Assert.That(session.CaptureAtSafePoint().Account.ResetPoints, Is.EqualTo(GameNumber.Zero));
            Reload();
            var claim = Command(PetAction.Claim, id: id);
            AssertApplied(Persist(claim));
            Assert.That(Persist(claim).Status, Is.EqualTo(CommandStatus.AlreadyApplied));
            Reload();
            Assert.That(session.ReadPets().LifetimeObtained, Is.EqualTo(1));
            Assert.That(session.ReadPets().Instances.Values.Single().Traits.Count, Is.EqualTo(1));
        }

        [Test]
        public void VerifiedAdvertisementIsIdempotentAndCannotMoveToReplacementEgg()
        {
            ulong first = StartEgg(PetRarity.Epic);
            for (int receipt = 0; receipt < 3; receipt++)
            {
                string attempt = StartAdvertisement(first);
                var answer = ResolveAdvertisement(attempt);
                AssertApplied(Persist(answer));
                Assert.That(Persist(answer).Status, Is.EqualTo(CommandStatus.AlreadyApplied));
                Assert.That(Persist(ResolveAdvertisement(attempt)).Reason, Is.EqualTo("AdAlreadyResolved"));
            }
            Assert.That(session.PetIncubationRemaining(0), Is.EqualTo(TimeSpan.FromHours(5)));
            Assert.That(Persist(Advertisement(first)).Reason, Is.EqualTo("IncubationAdUnavailable"));
            AssertApplied(Send(PetAction.Skip, id: first));
            AssertApplied(Send(PetAction.Claim, id: first));

            ulong second = StartEgg(PetRarity.Uncommon);
            string stale = StartAdvertisement(second);
            now = now.AddHours(2);
            AssertApplied(Send(PetAction.Claim, id: second));
            ulong replacement = StartEgg(PetRarity.Uncommon);
            Reload();
            AssertApplied(Persist(ResolveAdvertisement(stale)));
            Assert.That(session.ReadPets().Nest(0).IncubationId, Is.EqualTo(replacement));
            Assert.That(session.ReadPets().Nest(0).AdsUsed, Is.Zero);
            Assert.That(session.PetIncubationRemaining(0), Is.EqualTo(TimeSpan.FromHours(2)));
        }

        [Test]
        public void ExchangeRetainsLifetimeAndHardResetClearsCollection()
        {
            for (int i = 0; i < 3; i++)
            {
                ulong id = StartEgg(PetRarity.Uncommon);
                now = now.AddHours(2);
                AssertApplied(Send(PetAction.Claim, id: id));
            }
            var ids = session.ReadPets().Instances.Keys.OrderBy(id => id).ToArray();
            AssertApplied(Send(PetAction.Equip, id: ids[0]));
            Assert.That(Persist(Command(PetAction.Exchange, selection: ids)).Reason, Is.EqualTo("InvalidPetExchange"));
            AssertApplied(Send(PetAction.Unequip, id: ids[0]));
            AssertApplied(Persist(Command(PetAction.Exchange, selection: ids)));
            Assert.That(session.ReadPets().EggCount(PetRarity.Rare), Is.EqualTo(1));
            Assert.That(session.ReadPets().LifetimeObtained, Is.EqualTo(3));

            AssertApplied(Persist(new StartNewRunCommand(Op(), Revision, "next-run", 65, now)));
            Reload();
            Assert.That(session.ReadPets().EggCount(PetRarity.Rare), Is.EqualTo(1));
            AssertApplied(session.HardReset(session.QuoteHardReset(), 73, now, RoundTrip));
            Reload();
            Assert.That(session.ReadPets().Unlocked, Is.False);
            Assert.That(session.ReadPets().LifetimeObtained, Is.Zero);
            Assert.That(session.ReadPets().EggCount(PetRarity.Rare), Is.Zero);
        }

        [Test]
        public void FailedSaveDoesNotPublishThePurchaseOrConsumeItsOperation()
        {
            var buy = Command(PetAction.BuyEgg, PetRarity.Uncommon);
            Assert.Throws<System.IO.IOException>(() => session.ExecutePersisted(buy,
                _ => throw new System.IO.IOException("test failure"), binding.Balance));
            Assert.That(session.ReadPets().Unlocked, Is.False);
            Assert.That(session.CaptureAtSafePoint().Account.Rewards.Balance, Is.EqualTo(10_000));
            AssertApplied(Persist(buy));
            Assert.That(session.ReadPets().EggCount(PetRarity.Uncommon), Is.EqualTo(1));
        }

        [Test]
        public void NoAdsUsesSameIncubationCreditAndKeepsManualClaim()
        {
            var state = session.CaptureAtSafePoint();
            CE12Fixture.Set(state.Account.Shop, "NoAdsOwned", true);
            session = binding.CreateSession(state, petUtcNow: () => now);
            ulong id = StartEgg(PetRarity.Uncommon);
            var command = new StartAdvertisementCommand(Op(), Revision, session.CurrentProfileId, session.CurrentRunId,
                id.ToString(), session.ReadAdvertisements().AttemptSequence, GameSession.PetIncubationAdPlacement,
                withoutVideo: true, utcTicks: now.Ticks);
            AssertApplied(Persist(command));
            Assert.That(Persist(command).Status, Is.EqualTo(CommandStatus.AlreadyApplied));
            Reload();
            Assert.That(session.ReadPets().Nest(0).AdsUsed, Is.EqualTo(1));
            Assert.That(session.ReadPets().LifetimeObtained, Is.Zero);
            Assert.That(session.PetIncubationRemaining(0), Is.EqualTo(TimeSpan.FromHours(1)));
        }

        private long Revision => session.ReadView().Revision;
        private string Op() => "pets-test-" + (++operation);
        private PetCommand Command(PetAction action, PetRarity rarity = default, ulong id = 0, ulong[] selection = null) =>
            new PetCommand(Op(), Revision, action, rarity, targetId: id, selectedPets: selection);
        private CommandResult Send(PetAction action, PetRarity rarity = default, ulong id = 0) =>
            Persist(Command(action, rarity, id));
        private CommandResult Persist(GameCommand command) => session.ExecutePersisted(command, RoundTrip, binding.Balance);
        private static void AssertApplied(CommandResult result) => Assert.That(result.Status, Is.EqualTo(CommandStatus.Applied), result.Reason);

        private ulong StartEgg(PetRarity rarity)
        {
            AssertApplied(Send(PetAction.BuyEgg, rarity));
            AssertApplied(Send(PetAction.StartIncubation, rarity));
            return session.ReadPets().Nest(0).IncubationId;
        }

        private StartAdvertisementCommand Advertisement(ulong incubationId) =>
            new StartAdvertisementCommand(Op(), Revision, session.CurrentProfileId, session.CurrentRunId, incubationId.ToString(),
                session.ReadAdvertisements().AttemptSequence, GameSession.PetIncubationAdPlacement, utcTicks: now.Ticks);

        private string StartAdvertisement(ulong id)
        {
            AssertApplied(Persist(Advertisement(id)));
            return session.ReadAdvertisements().Attempt.Id;
        }

        private AdvertisementCommand ResolveAdvertisement(string attempt) =>
            new AdvertisementCommand(Op(), Revision, attempt, AdvertisementAction.Resolve, AdvertisementOutcome.VerifiedSuccess, now.Ticks);

        private GameState Decode(GameState state) =>
            binding.Codec.Decode(binding.Codec.Encode(state, binding.Content), binding.Content, binding.Versions);

        private void RoundTrip(GameState state) => Decode(state);
        private void Reload() => session = binding.CreateSession(Decode(session.CaptureAtSafePoint()), petUtcNow: () => now);
    }
}
