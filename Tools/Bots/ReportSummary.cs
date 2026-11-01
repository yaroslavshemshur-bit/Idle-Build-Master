using System.Text;
using System.Text.Json;

namespace Bots;
internal static class ReportSummary
{
    sealed record Run(string Group, bool Confirmed, bool Completed, Dictionary<string, long> Milestones);
    static readonly HashSet<string> Stops = new(StringComparer.Ordinal)
    { "authored_world_complete", "virtual_limit", "action_limit", "event_limit", "step_limit", "error", "cancelled", "wall_limit", "command_rejected", "scheduler_fault", "cannot_advance" };

    public static string Render(string[] files)
    {
        if (files.Length == 0) throw new ArgumentException("summarize report.json ...");
        // Validate the whole batch before publishing any success-looking summary.
        var runs = files.Select((file, index) => Read(file, index)).ToArray();
        var output = new StringBuilder();
        output.AppendLine($"All reports: total={runs.Length}, completedHorizonOrWorld={runs.Count(x => x.Completed)}, interrupted={runs.Count(x => !x.Completed)}");
        foreach (var group in runs.GroupBy(x => x.Group))
        {
            output.AppendLine($"{group.Key}: total={group.Count()}, completedHorizonOrWorld={group.Count(x => x.Completed)}, interrupted={group.Count(x => !x.Completed)}, provenance={(group.First().Confirmed ? "confirmed" : "incomplete; isolated report")}, observationsUnknown={group.Count(x => x.Milestones == null)}");
            var targets = group.Where(x => x.Milestones != null).SelectMany(x => x.Milestones.Keys).Distinct().Order(StringComparer.Ordinal);
            foreach (var target in targets)
            {
                var values = group.Where(x => x.Milestones != null && x.Milestones.ContainsKey(target)).Select(x => x.Milestones[target] / 1e6).Order().ToArray();
                double median = (values[(values.Length - 1) / 2] + values[values.Length / 2]) / 2;
                output.AppendLine($"  {target}: reached={values.Length}/{group.Count()}, unknownOrCensored={group.Count() - values.Length}, conditional median={median}, range=[{values[0]},{values[^1]}] seconds; missing targets excluded");
            }
        }
        return output.ToString();
    }

    static Run Read(string file, int index)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file));
            var root = document.RootElement;
            RejectDuplicates(root);
            var configNode = Object(root.GetProperty("config"));
            if (typeof(Config).GetProperties().Any(p => !Present(configNode, p.Name, out _)))
                throw new FormatException("Report configuration is incomplete; defaults cannot reconstruct an experiment");
            var config = JsonSerializer.Deserialize<Config>(configNode.GetRawText(), new JsonSerializerOptions(Program.Json)
            { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow });
            config.Validate();
            if (config.PowerPriority == null || config.PowerPriority.Any(string.IsNullOrWhiteSpace)) throw new FormatException("Invalid PowerPriority");
            var provenance = Object(root.GetProperty("provenance"));
            string sourceHash = OptionalHash(provenance, "sourceHash");
            var result = Object(root.GetProperty("result"));
            string stop = result.GetProperty("Stop").GetString();
            if (stop == null || !Stops.Contains(stop)) throw new FormatException("Unknown result.Stop");
            bool completed = stop is "authored_world_complete" or "virtual_limit";
            string digest = OptionalHash(root, "deterministicDigest");
            var milestones = new Dictionary<string, long>(StringComparer.Ordinal);
            if (Present(result, "Milestones", out var observations))
            {
                foreach (var item in Object(observations).EnumerateObject())
                {
                    if (string.IsNullOrWhiteSpace(item.Name) || !item.Value.TryGetInt64(out long time) || time < 0)
                        throw new FormatException("Invalid milestone timestamp");
                    milestones.Add(item.Name, time);
                }
            }
            else milestones = null;
            if (completed && (milestones == null || digest == null)) throw new FormatException("Completed report requires Milestones and deterministicDigest");
            if (Present(result, "VirtualMicroseconds", out var elapsed))
            {
                if (!elapsed.TryGetInt64(out long time) || time < 0 || (milestones != null && milestones.Values.Any(x => x > time)))
                    throw new FormatException("Invalid virtual observation time");
            }
            else if (completed || milestones?.Count > 0) throw new FormatException("Observed/completed report requires virtual time");

            // Watchdog checkpoints use a different envelope. Normalize only explicit fields;
            // a missing catalog/version never inherits one from another run.
            JsonElement data = root;
            bool partialEnvelope = !Present(root, "dataHashes", out _) && Present(root, "partialDataProvenance", out data);
            if (!partialEnvelope) data = root;
            Object(data);
            string hashesKey = partialEnvelope ? "Hashes" : "dataHashes";
            string versionsKey = partialEnvelope ? "Versions" : "versions";
            string content = OptionalHash(data, "contentHash"), balance = OptionalHash(data, "balanceHash");
            bool hasHashes = Present(data, hashesKey, out var hashes), hasVersions = Present(data, versionsKey, out var versions);
            if (hasHashes)
                foreach (var p in Object(hashes).EnumerateObject())
                    if (string.IsNullOrWhiteSpace(p.Name) || OptionalHash(hashes, p.Name) == null) throw new FormatException("Invalid data hash");
            bool completeVersions = false;
            if (hasVersions)
            {
                Object(versions);
                completeVersions = true;
                foreach (string key in new[] { "Schema", "Rules", "Numeric", "Rng" })
                {
                    if (!Present(versions, key, out var number)) { completeVersions = false; continue; }
                    if (!number.TryGetInt32(out int n) || n <= 0) throw new FormatException("Invalid version " + key);
                }
                if (!Present(versions, "Content", out var version)) completeVersions = false;
                else if (version.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(version.GetString())) throw new FormatException("Invalid content version");
            }
            string[] requiredAssets = { "Content/Authoring/GameContent.asset", "Content/Authoring/Tuning/BalanceTuning.asset", "Resources/ResetBalanceTuning.asset", "Resources/ShopCatalog.asset" };
            bool confirmed = sourceHash != null && hasHashes && requiredAssets.All(x => Present(hashes, Engine.Assets + x, out _)) && completeVersions && content != null && balance != null;
            string signature = JsonSerializer.Serialize(config with { Seed = 0 }, Program.Compact) + sourceHash;
            string group = config.Strategy + "/incomplete-report-" + (index + 1);
            if (confirmed) group = config.Strategy + "/" + Program.Hash(signature + Canonical(hashes) + Canonical(versions) + content + balance)[..12];
            return new Run(group, confirmed, completed, milestones);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or ArgumentException)
        { throw new FormatException($"Invalid report '{file}': {ex.Message}", ex); }
    }
    static JsonElement Object(JsonElement node) => node.ValueKind == JsonValueKind.Object ? node : throw new FormatException("Expected JSON object");
    static bool Present(JsonElement node, string key, out JsonElement value) => node.TryGetProperty(key, out value) && value.ValueKind != JsonValueKind.Null;
    static string OptionalHash(JsonElement node, string key)
    {
        if (!Present(node, key, out var value)) return null;
        if (value.ValueKind != JsonValueKind.String) throw new FormatException("Invalid hash " + key);
        string hash = value.GetString();
        if (hash.Length != 64 || !hash.All(Uri.IsHexDigit)) throw new FormatException("Invalid hash " + key);
        return hash.ToUpperInvariant();
    }
    static string Canonical(JsonElement node) => node.ValueKind == JsonValueKind.Object
        ? "{" + string.Join(",", node.EnumerateObject().OrderBy(x => x.Name, StringComparer.Ordinal).Select(x => JsonSerializer.Serialize(x.Name) + ":" + Canonical(x.Value))) + "}"
        : node.GetRawText();
    static void RejectDuplicates(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in node.EnumerateObject()) { if (!seen.Add(p.Name)) throw new FormatException("Duplicate field " + p.Name); RejectDuplicates(p.Value); }
        }
        else if (node.ValueKind == JsonValueKind.Array) foreach (var item in node.EnumerateArray()) RejectDuplicates(item);
    }
}
