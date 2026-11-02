// Sample actual Play frames and mixed audio without changing simulation or preferences.
if (!UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Play is required.");
var samples = new System.Collections.Generic.List<double>();
var audioSamples = new float[1024];
double peak = 0;
int lastFrame = -1;
double start = UnityEditor.EditorApplication.timeSinceStartup;
var destination = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath,
    "../../../Docs/ContentExpansion/Evidence/CE22/initial-runtime-sample.json"));
UnityEditor.EditorApplication.CallbackFunction tick = null;
tick = () => {
    if (UnityEngine.Time.frameCount != lastFrame && UnityEditor.EditorApplication.isPlaying)
    {
        lastFrame = UnityEngine.Time.frameCount;
        samples.Add(UnityEngine.Time.unscaledDeltaTime * 1000d);
        UnityEngine.AudioListener.GetOutputData(audioSamples, 0);
        foreach (float value in audioSamples) peak = System.Math.Max(peak, System.Math.Abs(value));
    }
    if (samples.Count < 300 && UnityEditor.EditorApplication.isPlaying && UnityEditor.EditorApplication.timeSinceStartup - start < 20) return;
    UnityEditor.EditorApplication.update -= tick;
    samples.Sort();
    var culture = System.Globalization.CultureInfo.InvariantCulture;
    string text = "{\"context\":\"Editor Play, initial production scene, unscaled delta sampled once per observed frame; CPU/render split not measured\",\"frames\":" + samples.Count
        + ",\"medianMs\":" + (samples.Count == 0 ? "null" : samples[samples.Count / 2].ToString(culture))
        + ",\"p95Ms\":" + (samples.Count == 0 ? "null" : samples[(int)((samples.Count - 1) * .95)].ToString(culture))
        + ",\"mixedAudioPeak\":" + peak.ToString(culture) + "}";
    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destination));
    System.IO.File.WriteAllText(destination, text);
};
UnityEditor.EditorApplication.update += tick;
return new { sampling = true, destination };
