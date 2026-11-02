using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace IBM.Presentation.UI
{
    public static class DisplayTypography
    {
        static TMP_FontAsset display;
        static Material outlined;

        public static void Apply(TMP_Text label, bool stroke)
        {
            if (label == null) return;
            if (display == null)
            {
                var face = Resources.Load<Font>("AlegreyaSans-ExtraBold");
                if (face == null) return;
                display = TMP_FontAsset.CreateFontAsset(face, 56, 8, GlyphRenderMode.SDFAA,
                    1024, 1024, AtlasPopulationMode.Dynamic, true);
                display.name = "Alegreya Sans ExtraBold";
                outlined = new Material(display.material) { name = "Alegreya warm outline" };
                outlined.SetFloat(ShaderUtilities.ID_OutlineWidth, .135f);
                outlined.SetColor(ShaderUtilities.ID_OutlineColor, new Color(.18f,.12f,.17f,1));
            }
            if (label.font != display) label.font = display;
            var material = stroke ? outlined : display.material;
            if (label.fontSharedMaterial != material) label.fontSharedMaterial = material;
        }
    }
}
