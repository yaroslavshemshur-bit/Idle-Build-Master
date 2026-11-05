using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Buffers.Binary;

namespace Bots;

// Deliberately restricted Unity text-asset reader, NOT a general YAML implementation.
// Unknown gameplay fields/types and unsupported YAML fail closed rather than use defaults.
internal static class AssetReader
{
    public static readonly SortedSet<string> AuthoredDefaults = new(StringComparer.Ordinal);
    record Line(int Indent, string Text);
    static readonly HashSet<string> UnityMetadata = new(StringComparer.Ordinal)
    {"m_ObjectHideFlags","m_CorrespondingSourceObject","m_PrefabInstance","m_PrefabAsset","m_GameObject","m_Enabled","m_EditorHideFlags","m_Script","m_Name","m_EditorClassIdentifier"};
    public static T Load<T>(string path) where T : new()
        => Parse<T>(File.ReadAllText(path));
    public static T Parse<T>(string source) where T : new()
    {
        var lines = source.Split('\n').Select(x=>x.TrimEnd('\r')).Where(x => x.StartsWith("  ") && !UnityMetadata.Contains(x.TrimStart().Split(':')[0]))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => new Line(x.Length - x.TrimStart().Length, x.Trim())).ToList();
        int i = 0;
        var node = Map(lines, ref i, 2);
        if (i != lines.Count) throw new FormatException("Unconsumed asset input");
        return (T)Bind(typeof(T), node);
    }
    static Dictionary<string, object> Map(List<Line> lines, ref int i, int indent)
    {
        var map = new Dictionary<string, object>(StringComparer.Ordinal);
        while (i < lines.Count && lines[i].Indent == indent && !lines[i].Text.StartsWith("- "))
        {
            var text = lines[i++].Text;
            int colon = text.IndexOf(':');
            if (colon < 1) throw new FormatException("Expected mapping: " + text);
            string key = text[..colon], tail = text[(colon + 1)..].Trim();
            object value = tail;
            if (tail.Length == 0 && i < lines.Count)
            {
                if (lines[i].Indent == indent && lines[i].Text.StartsWith("- ")) value = Sequence(lines, ref i, indent);
                else if (lines[i].Indent > indent) value = Map(lines, ref i, lines[i].Indent);
            }
            if (!map.TryAdd(key, value)) throw new FormatException("Duplicate field " + key);
        }
        return map;
    }
    static List<object> Sequence(List<Line> lines, ref int i, int indent)
    {
        var list = new List<object>();
        while (i < lines.Count && lines[i].Indent == indent && lines[i].Text.StartsWith("- "))
        {
            var text = lines[i].Text[2..];
            if (text.Contains(':'))
            {
                lines[i] = new Line(indent + 2, text);
                list.Add(Map(lines, ref i, indent + 2));
            }
            else { list.Add(text); i++; }
        }
        return list;
    }
    static object Bind(Type type, object node)
    {
        if (node is string flow && flow.StartsWith('{') && flow.EndsWith('}'))
        {
            var fields = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var pair in flow[1..^1].Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = pair.IndexOf(':');
                if (colon < 1 || pair.Contains('{') || pair.Contains('[')) throw new FormatException("Unsupported flow mapping");
                fields.Add(pair[..colon].Trim(), pair[(colon + 1)..].Trim());
            }
            node = fields;
        }
        if (type.IsArray || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)))
        {
            var element = type.IsArray ? type.GetElementType() : type.GetGenericArguments()[0];
            List<object> values;
            if (node is List<object> sequence) values = sequence;
            else if (node is string inline && inline.StartsWith('[') && inline.EndsWith(']'))
                values = inline[1..^1].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => (object)x.Trim()).ToList();
            else if (node is string hex && element == typeof(int) && hex.Length % 8 == 0)
            {
                var bytes = Convert.FromHexString(hex); values = new();
                for (int j = 0; j < bytes.Length; j += 4) values.Add(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(j, 4)).ToString(CultureInfo.InvariantCulture));
            }
            else throw new FormatException("Unsupported array: " + node);
            var result = Array.CreateInstance(element, values.Count);
            for (int j = 0; j < values.Count; j++) result.SetValue(Bind(element, values[j]), j);
            if (type.IsArray) return result;
            var list = (IList)Activator.CreateInstance(type); foreach (var item in result) list.Add(item); return list;
        }
        if (node is Dictionary<string, object> map)
        {
            var instance = Activator.CreateInstance(type);
            var fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Where(f => f.IsPublic || f.GetCustomAttribute<UnityEngine.SerializeField>() != null)
                .Where(f => f.Name != "name").ToDictionary(f => f.Name);
            foreach (var key in map.Keys) if (!fields.ContainsKey(key)) throw new FormatException("Unknown field " + type.Name + "." + key);
            foreach (var field in fields.Values)
            {
                if (!map.TryGetValue(field.Name, out var value))
                {
                    string key = type.Name + "." + field.Name;
                    if (key == "AffixRecord.multiplier" || key == "EnemyRecord.passiveEffectIds" || key == "EnemyRecord.onHitEffectIds") { AuthoredDefaults.Add(key); continue; }
                    throw new FormatException("Missing field " + key);
                }
                field.SetValue(instance, Bind(field.FieldType, value));
            }
            return instance;
        }
        var scalar = (string)node;
        if (scalar.StartsWith('"') && scalar.EndsWith('"')) scalar = System.Text.Json.JsonSerializer.Deserialize<string>(scalar);
        if (scalar.StartsWith('\'') && scalar.EndsWith('\'')) scalar = scalar[1..^1].Replace("''", "'");
        if (type == typeof(string)) return scalar;
        if (type == typeof(bool)) return scalar switch { "0" => false, "1" => true, _ => throw new FormatException("Invalid bool") };
        if (type.IsEnum)
        {
            var value = Enum.ToObject(type, int.Parse(scalar, CultureInfo.InvariantCulture));
            if (!Enum.IsDefined(type, value)) throw new FormatException("Unknown enum " + type.Name + ":" + scalar);
            return value;
        }
        return Convert.ChangeType(scalar, type, CultureInfo.InvariantCulture);
    }
}
