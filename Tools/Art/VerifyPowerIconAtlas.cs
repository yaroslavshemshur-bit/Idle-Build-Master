// Execute with Unity Pipeline eval_file in idle Edit Mode. ASTC checks geometry only;
// RGBA32 additionally checks pixel equality. No scenes or assets are edited.
{
    var atlas = AssetDatabase.LoadAssetAtPath<UnityEngine.U2D.SpriteAtlas>("Assets/Project/Art/UI/Atlases/PowerIcons.spriteatlas");
    var format = UnityEditor.U2D.SpriteAtlasExtensions.GetPlatformSettings(atlas, "Android").format;
    bool comparePixels = format == TextureImporterFormat.RGBA32;
    if (!comparePixels && format != TextureImporterFormat.ASTC_4x4) throw new System.Exception("Unsupported verification format " + format);
    var output = System.IO.Path.GetFullPath(comparePixels ? "../../Builds/PowerIconOptimization-Nov06" : "../../Builds/PowerIconASTC-Nov07");
    System.IO.Directory.CreateDirectory(output);
    var objects = new System.Collections.Generic.List<UnityEngine.Object>();
    try
    {
        var paths = System.IO.Directory.GetFiles("Assets/Project/Art/UI/ContentExpansion", "power_*.png")
            .Concat(System.IO.Directory.GetFiles("Assets/Project/Art/UI/PowerIcons", "power_*.png")).OrderBy(p => p).ToArray();
        if (paths.Length != 79 || atlas.spriteCount != 79) throw new System.Exception("Expected exactly 79 sprites");
        var pixelCache = new System.Collections.Generic.Dictionary<Texture2D, Color32[]>();
        System.Func<Texture2D, Color32[]> read = texture =>
        {
            if (pixelCache.TryGetValue(texture, out var cached)) return cached;
            var rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(texture, rt); RenderTexture.active = rt;
                var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, true);
                try { copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); copy.Apply(); cached = copy.GetPixels32(); }
                finally { UnityEngine.Object.DestroyImmediate(copy); }
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt); }
            pixelCache[texture] = cached; return cached;
        };
        long originalBytes = 0, visiblePixels = 0; int geometryCases = 0;
        var pages = new System.Collections.Generic.HashSet<Texture2D>();
        var rows = new System.Collections.Generic.List<object>();
        var go = new GameObject("Power icon geometry verification", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
        go.hideFlags = HideFlags.HideAndDontSave; objects.Add(go);
        var image = go.GetComponent<UnityEngine.UI.Image>(); image.type = UnityEngine.UI.Image.Type.Simple; image.useSpriteMesh = false;
        var populate = typeof(UnityEngine.UI.Image).GetMethod("OnPopulateMesh", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(UnityEngine.UI.VertexHelper) }, null);
        foreach (var path in paths)
        {
            var source = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            var sourceTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var packed = atlas.GetSprite(source.name); objects.Add(packed);
            if (packed == null || !packed.packed || packed.packingRotation != SpritePackingRotation.None || packed.rect != source.rect || packed.pivot != source.pivot || packed.pixelsPerUnit != source.pixelsPerUnit)
                throw new System.Exception("Sprite identity/geometry changed: " + path);
            if (packed.texture.format != (comparePixels ? TextureFormat.RGBA32 : TextureFormat.ASTC_4x4) || packed.texture.mipmapCount != 1) throw new System.Exception("Unexpected atlas format");
            originalBytes += (long)sourceTexture.width * sourceTexture.height * 4;
            pages.Add(packed.texture);
            var bounds = packed.textureRect; var offset = packed.textureRectOffset;
            float shiftX = bounds.x - offset.x, shiftY = bounds.y - offset.y;
            int dx = Mathf.RoundToInt(shiftX), dy = Mathf.RoundToInt(shiftY);
            if (Mathf.Abs(dx - shiftX) > .002f || Mathf.Abs(dy - shiftY) > .002f) throw new System.Exception("Resampled pixels: " + path);
            int count = 0;
            if (comparePixels)
            {
                var before = read(sourceTexture); var after = read(packed.texture);
                for (int y = 0; y < sourceTexture.height; y++) for (int x = 0; x < sourceTexture.width; x++)
                {
                    var pixel = before[y * sourceTexture.width + x]; if (pixel.a == 0) continue;
                    int ax = x + dx, ay = y + dy;
                    if (ax < 0 || ay < 0 || ax >= packed.texture.width || ay >= packed.texture.height || !pixel.Equals(after[ay * packed.texture.width + ax]))
                        throw new System.Exception("Visible pixel changed at " + path + " " + x + "," + y + " before=" + pixel + " after=" + (ax >= 0 && ay >= 0 && ax < packed.texture.width && ay < packed.texture.height ? after[ay * packed.texture.width + ax].ToString() : "outside") + " rect=" + bounds + " offset=" + offset + " shift=" + dx + "," + dy);
                    count++;
                }
            }
            visiblePixels += count;
            foreach (var size in new[] { new Vector2(64, 64), new Vector2(191, 127), new Vector2(250, 250) })
            foreach (bool preserve in new[] { false, true })
            {
                image.rectTransform.sizeDelta = size; image.sprite = packed; image.preserveAspect = preserve;
                float width = size.x, height = size.y;
                if (preserve) { float aspect = packed.rect.width / packed.rect.height; if (width / height > aspect) width = height * aspect; else height = width / aspect; }
                var origin = new Vector2(-width * .5f, -height * .5f);
                using (var vh = new UnityEngine.UI.VertexHelper())
                {
                    populate.Invoke(image, new object[] { vh });
                    for (int n = 0; n < vh.currentVertCount; n++)
                    {
                        var v = new UnityEngine.UIVertex(); vh.PopulateUIVertex(ref v, n);
                        var originalPixel = new Vector2((v.position.x - origin.x) / width * source.rect.width, (v.position.y - origin.y) / height * source.rect.height);
                        var atlasPixel = new Vector2(v.uv0.x * packed.texture.width - dx, v.uv0.y * packed.texture.height - dy);
                        if ((originalPixel - atlasPixel).sqrMagnitude > .0001f) throw new System.Exception("UI scale/offset changed: " + path);
                    }
                }
                geometryCases++;
            }
            rows.Add(new { path, logical = source.rect.ToString(), stored = bounds.ToString(), offset = offset.ToString(), visiblePixels = comparePixels ? (int?)count : null });
        }
        var result = new { success = true, target = EditorUserBuildSettings.activeBuildTarget.ToString(), icons = paths.Length,
            pixelComparisonPerformed = comparePixels, visiblePixels = comparePixels ? (long?)visiblePixels : null, geometryCases,
            originalBytes, atlasBytes = pages.Sum(p => (long)p.width * p.height * (comparePixels ? 4 : 1)), pages = pages.Select(p => new { p.width, p.height, format = p.format.ToString() }).ToArray(), rows };
        System.IO.File.WriteAllText(System.IO.Path.Combine(output, "AtlasVerification.json"), Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
    }
    catch (System.Exception ex)
    {
        System.IO.File.WriteAllText(System.IO.Path.Combine(output, "AtlasVerification.json"), Newtonsoft.Json.JsonConvert.SerializeObject(new { success = false, error = ex.ToString() }, Newtonsoft.Json.Formatting.Indented));
        Debug.LogException(ex);
    }
    finally { foreach (var obj in objects) if (obj != null) UnityEngine.Object.DestroyImmediate(obj); }
}
return "Verification finished. See the format-specific AtlasVerification.json under Builds/PowerIconOptimization-Nov06 (RGBA32) or Builds/PowerIconASTC-Nov07 (ASTC).";
