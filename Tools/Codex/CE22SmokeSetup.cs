// Evaluate in the Editor before Play. No actual player profile is read.
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
    throw new System.InvalidOperationException("Stop Play before smoke setup.");
var previous = System.Environment.GetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY");
UnityEditor.SessionState.SetBool("IBM.CE22.HadOverride", previous != null);
UnityEditor.SessionState.SetString("IBM.CE22.PreviousOverride", previous ?? "");
var root = System.IO.Path.GetFullPath(System.IO.Path.Combine(UnityEngine.Application.dataPath, "../../.."));
var directory = System.IO.Path.Combine(root, "Builds", "CE22-Smoke", System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
System.Environment.SetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY", directory);
UnityEditor.SessionState.SetString("IBM.CE22.SmokeDirectory", directory);
return new { directory, scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
    dirty = UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty };
