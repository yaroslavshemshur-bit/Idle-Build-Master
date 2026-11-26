using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using IBM.Domain;

namespace IBM.Application
{
    // Identity is part of the run, rather than inferred from the current calendar or stage name.
    public sealed class RunRulesetDefinition
    {
        public const string StandardId = "run.standard";
        public const string StandardScope = "progress.standard";
        public string Id { get; }
        public string Revision { get; }
        public string ProgressScopeId { get; }
        public string SeasonId { get; }
        public string MechanicalHash { get; }
        public IReadOnlyList<ContentId> RouteStageIds { get; }
        public ContentId StartingStageId { get; }
        public DateTime? EntryOpensUtc { get; }
        public DateTime? EntryClosesUtc { get; }

        public RunRulesetDefinition(string id, string revision, string scope, ContentId startingStage,
            string seasonId = null, DateTime? opensUtc = null, DateTime? closesUtc = null,
            IEnumerable<ContentId> routeStageIds = null)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(revision) ||
                string.IsNullOrWhiteSpace(scope) || string.IsNullOrWhiteSpace(startingStage.Value) ||
                id.Contains("\n") || revision.Contains("\n"))
                throw new ArgumentException("Ruleset identity, revision, scope and starting stage are required.");
            if (seasonId == null && (opensUtc.HasValue || closesUtc.HasValue) ||
                seasonId != null && (string.IsNullOrWhiteSpace(seasonId) || !opensUtc.HasValue || !closesUtc.HasValue ||
                    opensUtc.Value.Kind != DateTimeKind.Utc || closesUtc.Value.Kind != DateTimeKind.Utc ||
                    opensUtc.Value >= closesUtc.Value))
                throw new ArgumentException("Seasonal entry requires an explicit UTC window and season ID.");
            Id = id; Revision = revision; ProgressScopeId = scope; StartingStageId = startingStage;
            SeasonId = seasonId; EntryOpensUtc = opensUtc; EntryClosesUtc = closesUtc;
            var route=new List<ContentId>(routeStageIds??new[]{startingStage});
            if(route.Count==0||route[0]!=startingStage)throw new ArgumentException("Run route must start at its starting stage.");
            var unique=new HashSet<ContentId>();
            foreach(var stage in route)
                if(string.IsNullOrWhiteSpace(stage.Value)||!unique.Add(stage))
                    throw new ArgumentException("Run route contains a missing or duplicate stage.");
            RouteStageIds=route.AsReadOnly();
            var canonical=new StringBuilder(id).Append('\n').Append(revision).Append('\n').Append(scope).Append('\n')
                .Append(seasonId??"").Append('\n');
            foreach(var stage in route)canonical.Append(stage.Value).Append('\n');
            using(var sha=SHA256.Create())MechanicalHash=BitConverter.ToString(sha.ComputeHash(
                Encoding.UTF8.GetBytes(canonical.ToString()))).Replace("-","").ToLowerInvariant();
        }

        public bool EntryOpenAt(DateTime confirmedUtc) => SeasonId == null ||
            confirmedUtc.Kind == DateTimeKind.Utc && confirmedUtc >= EntryOpensUtc.Value && confirmedUtc < EntryClosesUtc.Value;
    }

    // A resolved, immutable registry. Seasonal versions stay addressable while their runs are supported.
    public sealed class RunRulesetCatalog
    {
        private readonly Dictionary<string, RunRulesetDefinition> definitions = new Dictionary<string, RunRulesetDefinition>(StringComparer.Ordinal);
        public RunRulesetDefinition Standard { get; }
        public IReadOnlyList<RunRulesetDefinition> All
        {
            get
            {
                var all=new List<RunRulesetDefinition>(definitions.Values);
                all.Sort((a,b)=>
                {
                    int order=StringComparer.Ordinal.Compare(a.Id,b.Id);
                    return order!=0?order:StringComparer.Ordinal.Compare(a.Revision,b.Revision);
                });
                return all.AsReadOnly();
            }
        }
        public RunRulesetCatalog(ContentCatalog content, IEnumerable<RunRulesetDefinition> additional = null)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            Standard = new RunRulesetDefinition(RunRulesetDefinition.StandardId, "1", RunRulesetDefinition.StandardScope, content.StartingStageId);
            definitions.Add(Key(Standard.Id, Standard.Revision), Standard);
            if (additional == null) return;
            var seasons = new HashSet<string>(StringComparer.Ordinal);
            foreach (var definition in additional)
            {
                if (definition == null || definition.Id == Standard.Id || !content.Stages.ContainsKey(definition.StartingStageId) ||
                    definitions.ContainsKey(Key(definition.Id, definition.Revision)))
                    throw new ArgumentException("Invalid or duplicate run ruleset.", nameof(additional));
                foreach(var stage in definition.RouteStageIds)
                    if(!content.Stages.ContainsKey(stage))throw new ArgumentException("Run route references an unknown stage.",nameof(additional));
                definitions.Add(Key(definition.Id, definition.Revision), definition);
                if (definition.SeasonId != null && !seasons.Add(definition.SeasonId))
                    throw new ArgumentException("A season must resolve to one immutable ruleset revision.", nameof(additional));
            }
            var events = new List<RunRulesetDefinition>();
            foreach (var definition in definitions.Values) if (definition.SeasonId != null) events.Add(definition);
            events.Sort((a, b) => a.EntryOpensUtc.Value.CompareTo(b.EntryOpensUtc.Value));
            for (int i = 1; i < events.Count; i++)
                if (events[i].EntryOpensUtc < events[i - 1].EntryClosesUtc)
                    throw new ArgumentException("Seasonal entry windows overlap.", nameof(additional));
        }
        private static string Key(string id, string revision) => id + "\n" + revision;
        public bool TryResolve(string id, string revision, out RunRulesetDefinition definition) =>
            definitions.TryGetValue(Key(id, revision), out definition);
    }

    public sealed class RunOptionView
    {
        public string RulesetId { get; }
        public string Revision { get; }
        public string SeasonId { get; }
        public bool Available { get; }
        public string Reason { get; }
        internal RunOptionView(RunRulesetDefinition definition,bool available,string reason)
        {RulesetId=definition.Id;Revision=definition.Revision;SeasonId=definition.SeasonId;Available=available;Reason=reason;}
    }

    public sealed partial class GameSession
    {
        public IReadOnlyList<RunOptionView> ReadRunOptions()
        {
            DateTime? confirmed=null;
            bool timeRequested=false;
            var options=new List<RunOptionView>();
            foreach(var definition in _runRulesets.All)
            {
                string reason=null;
                if(definition.SeasonId!=null)
                {
                    if(_state.Account.CompletedRunCount==0)reason="FirstResetRequired";
                    else
                    {
                        if(!timeRequested){confirmed=_confirmedUtc?.Invoke();timeRequested=true;}
                        if(!confirmed.HasValue||confirmed.Value.Kind!=DateTimeKind.Utc)reason="ConfirmedTimeUnavailable";
                        else if(!definition.EntryOpenAt(confirmed.Value))reason="EntryClosed";
                        else if(_state.Account.Seasons.TryGetValue(definition.SeasonId,out var season) &&
                            season.RulesetRevision!=definition.Revision)reason="SeasonRevisionConflict";
                    }
                }
                options.Add(new RunOptionView(definition,reason==null,reason));
            }
            return options.AsReadOnly();
        }
    }
}
