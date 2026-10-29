using System;
using System.Collections.Generic;
using UnityEngine;

namespace IBM.Presentation.UI
{
    // Presentation preference: never stored in run/account state or used as a content ID.
    public static class GameLocalization
    {
        public const string PreferenceKey = "IBM.Language";
        public const string DefaultLanguage = "en";
        public static readonly string[] SupportedLanguages = { "ru", "en" };
        [Serializable] public sealed class Entry { public string key; public string text; }
        [Serializable] public sealed class Table { public Entry[] entries; }
        private static readonly Dictionary<string, Dictionary<string, string>> tables = new Dictionary<string, Dictionary<string, string>>();
        private static string language;
        public static event Action Changed;
        public static string Language
        {
            get
            {
                if(language!=null)return language;
                string saved=PlayerPrefs.GetString(PreferenceKey,"");
                language=InitialLanguage(saved,UnityEngine.Application.systemLanguage);
                if(string.IsNullOrEmpty(saved)&&UnityEngine.Application.isPlaying)
                {PlayerPrefs.SetString(PreferenceKey,language);PlayerPrefs.Save();}
                return language;
            }
        }
        public static string Normalize(string value) => value == "ru" ? "ru" : DefaultLanguage;
        public static string InitialLanguage(string saved,SystemLanguage device)=>string.IsNullOrEmpty(saved)?device==SystemLanguage.Russian?"ru":"en":Normalize(saved);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { language = null; tables.Clear(); Changed = null; }

        public static void SetLanguage(string value)
        {
            value = Normalize(value);
            bool changed=Language!=value;
            language = value;
            PlayerPrefs.SetString(PreferenceKey, value);
            PlayerPrefs.Save();
            if(changed)Changed?.Invoke();
        }

        public static Dictionary<string, string> ReadTable(string code)
        {
            var asset = Resources.Load<TextAsset>("Localization/" + code);
            if (asset == null) throw new InvalidOperationException("Missing localization table: " + code);
            var table = JsonUtility.FromJson<Table>(asset.text);
            if (table?.entries == null) throw new InvalidOperationException("Invalid localization table: " + code);
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in table.entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.key) || entry.text == null || result.ContainsKey(entry.key))
                    throw new InvalidOperationException("Invalid or duplicate localization key in " + code + ": " + entry?.key);
                result.Add(entry.key, entry.text);
            }
            return result;
        }

        private static Dictionary<string, string> GetTable(string code)
        {
            if (!tables.TryGetValue(code, out var table)) tables.Add(code, table = ReadTable(code));
            return table;
        }

        public static string Text(string key, string fallback = null)
        {
            if (key == null) return fallback ?? "";
            if (GetTable(Language).TryGetValue(key, out var text)) return text;
            if (Language != "en" && GetTable("en").TryGetValue(key, out text)) return text;
            return fallback ?? key;
        }
    }
}
