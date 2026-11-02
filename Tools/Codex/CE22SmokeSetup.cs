// Evaluate in the Editor before Play. No actual player profile is read.
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
    throw new System.InvalidOperationException("Stop Play before smoke setup.");
var previous = System.Environment.GetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY");
UnityEditor.SessionState.SetBool("IBM.CE22.HadOverride", previous != null);
UnityEditor.SessionState.SetString("IBM.CE22.PreviousOverride", previous ?? "");
foreach (var key in new[] { "IBM.GameplayView.v1", "IBM.Language" })
{
    UnityEditor.SessionState.SetBool("IBM.CE22.Had." + key, UnityEngine.PlayerPrefs.HasKey(key));
    UnityEditor.SessionState.SetString("IBM.CE22.Value." + key, UnityEngine.PlayerPrefs.GetString(key, ""));
}
var root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "../../.."));
var directory = System.IO.Path.Combine(root, "Builds", "CE22-Smoke", System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
System.Environment.SetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY", directory);
UnityEditor.SessionState.SetString("IBM.CE22.SmokeDirectory", directory);
return new { directory, scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
    dirty = UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty };
