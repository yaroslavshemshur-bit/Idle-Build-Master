// Evaluate after stopping Play, including on failure. Test files are retained for evidence.
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
    throw new System.InvalidOperationException("Stop Play before restoring the environment.");
System.Environment.SetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY",
    UnityEditor.SessionState.GetBool("IBM.CE22.HadOverride", false)
        ? UnityEditor.SessionState.GetString("IBM.CE22.PreviousOverride", "") : null);
foreach (var key in new[] { "IBM.GameplayView.v1", "IBM.Language" })
{
    if (UnityEditor.SessionState.GetBool("IBM.CE22.Had." + key, false))
        UnityEngine.PlayerPrefs.SetString(key, UnityEditor.SessionState.GetString("IBM.CE22.Value." + key, ""));
    else UnityEngine.PlayerPrefs.DeleteKey(key);
}
UnityEngine.PlayerPrefs.Save();
return new { restored = true, testDirectory = UnityEditor.SessionState.GetString("IBM.CE22.SmokeDirectory", "") };
