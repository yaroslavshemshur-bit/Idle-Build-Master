using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace IBM.Presentation.UI
{
    // Dynamic CJK glyphs are generated on demand from the bundled OFL source font.
    public static class LocalizationFontFallback
    {
        static TMP_FontAsset cjk;

        public static void Ensure(string language)
        {
            if (language != "zh-Hans" && language != "ja" && language != "ko") return;
            if (cjk == null)
            {
                var face = Resources.Load<Font>("NotoSansCJKsc-Regular");
                if (face == null)
                {
                    Debug.LogError("Missing bundled CJK localization font");
                    return;
                }
                cjk = TMP_FontAsset.CreateFontAsset(face, 56, 8, GlyphRenderMode.SDFAA,
                    2048, 2048, AtlasPopulationMode.Dynamic, true);
                cjk.name = "Noto Sans CJK SC Dynamic";
            }
            var fallbacks = TMP_Settings.fallbackFontAssets;
            if (fallbacks != null && !fallbacks.Contains(cjk)) fallbacks.Add(cjk);
        }
    }
}
