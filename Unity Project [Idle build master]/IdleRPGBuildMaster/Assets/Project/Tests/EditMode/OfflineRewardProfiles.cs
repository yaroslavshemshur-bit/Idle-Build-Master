using System;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;

namespace IBM.Tests.EditMode
{
    // Explicit Editor-only save fixture for inspecting the entry reward window in a development player.
    public static class OfflineRewardProfiles
    {
        public static string Export(string directory)
        {
            var fixture = new CE12Fixture();
            var state = fixture.State();
            var stage = fixture.Catalog.Stages[state.Run.SelectedStageId];
            state.Run.CompletedStages.Add(stage.Id);
            state.Run.CompletedStageOrder.Add(stage.Id);
            state.Run.StageRequiredClears[stage.Id] = stage.BaseRequiredEncounters;
            state.Run.StageEncounterRequirements[stage.Id] = stage.BaseRequiredEncounters;
            fixture.Prepare(state);

            var item = fixture.Catalog.Items.Values.Single(value => value.Id.Value == "hobgoblin-bulwark");
            var session = fixture.Binding.CreateSession(state);
            var departure = new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc);
            session.MarkOfflineDeparture(departure);
            var result = session.SettleOfflineReturn(departure.AddMinutes(2), fixture.Balance,
                new PreviewReward(item.Id, new ProceduralGearGenerator(fixture.Catalog, fixture.Balance)));
            if (result.ItemsGranted < 1 || result.ExpGranted.CompareTo(GameNumber.Zero) <= 0)
                throw new InvalidOperationException("Preview did not produce EXP and an item.");
            state = session.CaptureAtSafePoint();

            byte[] bytes = fixture.Encode(state);
            var loaded = fixture.Binding.Codec.Decode(bytes, fixture.Catalog, fixture.Versions);
            if (loaded.Account.Advertisements.Offer?.Batches.Sum(batch => batch.Items.Count) != 1)
                throw new InvalidOperationException("Offline reward fixture failed roundtrip validation.");
            var claimSession = fixture.Binding.CreateSession(loaded);
            var pending = claimSession.ReadAdvertisements().Offer;
            var claim = new ClaimOfflineRewardCommand("preview-claim", claimSession.ReadView().Revision, pending.Sequence);
            if (claimSession.Execute(claim).Status != CommandStatus.Applied)
                throw new InvalidOperationException("Offline reward fixture could not be claimed.");
            var claimed = fixture.Binding.Codec.Decode(fixture.Encode(claimSession.CaptureAtSafePoint()), fixture.Catalog, fixture.Versions);
            if (claimed.Account.Advertisements.Offer != null || claimed.Run.PendingEquipment.Count != 1 ||
                claimed.Run.Inventory.Count != 1 || claimed.Run.Exp.CompareTo(GameNumber.Zero) <= 0)
                throw new InvalidOperationException("Offline reward claim failed roundtrip validation.");

            var store = new FileSaveStore(directory);
            if (store.HasArtifacts)
                throw new IOException("Export directory already contains a save: " + directory);
            store.Commit(bytes);
            return directory;
        }

        private sealed class PreviewReward : IEncounterRewardPolicy
        {
            private readonly ContentId itemId;
            private readonly ProceduralGearGenerator generator;
            private readonly RewardRollDefinition roll = new RewardRollDefinition(
                new ContentId("location-01.named-elite"), 1, 1, 8, true, new[] { 1d, 0d, 0d, 0d, 0d, 0d });
            public PreviewReward(ContentId itemId, ProceduralGearGenerator generator)
            { this.itemId = itemId; this.generator = generator; }
            public EncounterRewardPlan Resolve(EncounterDefinition encounter, GameState snapshot, IRandomStream random) =>
                new EncounterRewardPlan(GameNumber.FromInt64(1200),
                    new[] { generator.Generate(itemId, roll, random, snapshot.Account.Shop) });
        }
    }
}
