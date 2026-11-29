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
        public static readonly string[] SupportedLanguages = { "ru", "en", "es", "pt-BR", "de", "fr", "zh-Hans", "ja", "ko" };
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
                LocalizationFontFallback.Ensure(language);
                return language;
            }
        }
        public static string Normalize(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return DefaultLanguage;
            foreach (string code in SupportedLanguages)
                if (string.Equals(code, value, StringComparison.OrdinalIgnoreCase)) return code;
            return DefaultLanguage;
        }
        public static string InitialLanguage(string saved,SystemLanguage device)
        {
            if (!string.IsNullOrEmpty(saved)) return Normalize(saved);
            switch (device)
            {
                case SystemLanguage.Russian: return "ru";
                case SystemLanguage.Spanish: return "es";
                case SystemLanguage.Portuguese: return "pt-BR";
                case SystemLanguage.German: return "de";
                case SystemLanguage.French: return "fr";
                case SystemLanguage.ChineseSimplified: return "zh-Hans";
                case SystemLanguage.Japanese: return "ja";
                case SystemLanguage.Korean: return "ko";
                default: return DefaultLanguage;
            }
        }
        public static string LanguageName(string code)
        {
            switch (Normalize(code))
            {
                case "ru": return "Русский";
                case "es": return "Español";
                case "pt-BR": return "Português (Brasil)";
                case "de": return "Deutsch";
                case "fr": return "Français";
                case "zh-Hans": return "简体中文";
                case "ja": return "日本語";
                case "ko": return "한국어";
                default: return "English";
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { language = null; tables.Clear(); Changed = null; }

        public static void SetLanguage(string value)
        {
            value = Normalize(value);
            bool changed=Language!=value;
            language = value;
            LocalizationFontFallback.Ensure(language);
            PlayerPrefs.SetString(PreferenceKey, value);
            PlayerPrefs.Save();
            if(changed)Changed?.Invoke();
        }

#if UNITY_EDITOR
        public static void SetPreviewLanguage(string value)
        {
            language = Normalize(value);
            LocalizationFontFallback.Ensure(language);
            Changed?.Invoke();
        }
#endif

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
            key = HeroScreenCatalog.PresentationId(key);
            if (GetTable(Language).TryGetValue(key, out var text)) return text;
            if (Language != "en" && GetTable("en").TryGetValue(key, out text)) return text;
            return fallback ?? key;
        }
        public static string LegacyText(string russian, string english) =>
            Text("legacy." + english, Language == "ru" ? russian : english);
    }
}
