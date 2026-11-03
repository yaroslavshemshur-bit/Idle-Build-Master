using System;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;

namespace IBM.Tests.EditMode
{
    public static class EnemyArtProfiles
    {
        // The development build receives only validated save bytes, never this test assembly.
        public static string Export(string directory, int location)
        {
            var fixture = new CE12Fixture();
            if (!fixture.Catalog.Locations.ContainsKey(CE12Fixture.Id("location-" + location.ToString("D2"))))
                throw new ArgumentOutOfRangeException(nameof(location));
            var variants = new[] { "group", "boss" };
            if (location == 1) variants = new[] { "single", "pair", "group", "boss", "action" };
            if (location >= 2 && location <= 4)
                variants = new[] { "pilot", "single", "pair", "group", "boss", "action", "fast", "swarm", "armored", "elite" };
            foreach (string kind in variants)
            {
                var state = fixture.BossReady(location, false);
                var stages = fixture.Catalog.Locations[CE12Fixture.Id("location-0" + location)].StageIds;
                var slots = from id in stages
                            let stage = fixture.Catalog.Stages[id]
                            where !stage.IsBossStage
                            from clear in Enumerable.Range(0, stage.BaseRequiredEncounters)
                            let encounter = fixture.Catalog.Encounters[stage.EncounterIds[StageTraversal.SourceIndex(stage, stage.BaseRequiredEncounters, clear)]]
                            select new { stage, clear, encounter };
                if (kind != "boss")
                {
                    var pilotId = CE12Fixture.Id(location == 2 ? "location-02.slot-001.basic-2" : location == 3 ? "location-03.slot-011.basic-2" : "location-04.slot-001.basic-3");
                    string role = kind == "elite" ? "elite-armored" : kind;
                    var slot = kind == "pilot" ? slots.First(x => x.encounter.EnemyIds.Contains(pilotId))
                        : kind == "single" ? slots.First(x => x.encounter.EnemyIds.Count == 1)
                        : kind == "pair" ? slots.First(x => x.encounter.EnemyIds.Count == 2)
                        : kind == "fast" || kind == "swarm" || kind == "armored" || kind == "elite"
                            ? slots.Where(x => x.encounter.EnemyIds.Any(id => id.Value.Contains("." + role + "-")))
                                   .OrderByDescending(x => x.encounter.EnemyIds.First().Value.Contains("." + role + "-")).First()
                        : slots.OrderByDescending(x => x.encounter.EnemyIds.Count)
                               .ThenByDescending(x => x.encounter.EnemyIds.Select(id => id.Value.Substring(id.Value.LastIndexOf('.') + 1).Split('-')[0]).Distinct().Count()).First();
                    CE12Fixture.Set(state.Run, "SelectedStageId", slot.stage.Id);
                    state.Run.CompletedStages.Remove(slot.stage.Id);
                    state.Run.CompletedStageOrder.Remove(slot.stage.Id);
                    state.Run.StageRequiredClears[slot.stage.Id] = slot.clear;
                    state.Run.StageEncounterRequirements[slot.stage.Id] = slot.stage.BaseRequiredEncounters;
                }
                state.Account.DiscoveredStages.UnionWith(stages);
                CE06Fixture.Primary(state, PrimaryStatKind.Vitality, 1000000000000000L);
                if (kind == "action") fixture.Strong(state);
                fixture.Prepare(state);
                byte[] bytes = fixture.Encode(state);
                fixture.Binding.Codec.Decode(bytes, fixture.Catalog, fixture.Versions);
                string target = Path.Combine(directory, "L" + location + "-" + kind);
                var store = new FileSaveStore(target);
                if (store.HasArtifacts)
                {
                    var existing = store.ReadCandidatesNewestFirst();
                    if (existing.Count != 1 || !existing[0].SequenceEqual(bytes))
                        throw new IOException("Showcase seed contains different data: " + target);
                }
                else store.Commit(bytes);
                UnityEngine.Debug.Log("[EnemyArt] " + target + " " + state.Combat.EncounterId + " " +
                    string.Join(", ", state.Combat.Actors.Select(a => a.DefinitionId.Value)));
            }
            return directory;
        }
    }
}
