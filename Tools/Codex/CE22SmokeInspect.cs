// Read-only runtime inspection; does not grant resources or skip progression.
var root = UnityEngine.Object.FindFirstObjectByType<IBM.Presentation.GameRoot>();
var presenter = UnityEngine.Object.FindFirstObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();
var audio = UnityEngine.Object.FindFirstObjectByType<IBM.Presentation.UI.GameAudioManager>();
return new {
    playing = UnityEditor.EditorApplication.isPlaying,
    scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
    root = root != null, session = root != null && root.Session != null,
    recoveryRequired = root != null && root.PersistenceRecoveryRequired,
    presenter = presenter != null, audio = audio != null,
    sources = audio == null ? 0 : audio.GetComponents<UnityEngine.AudioSource>().Length,
    listeners = UnityEngine.Object.FindObjectsByType<UnityEngine.AudioListener>(UnityEngine.FindObjectsSortMode.None).Length,
    isolatedDirectory = System.Environment.GetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY"),
    frames = UnityEngine.Time.frameCount,
    revision = root == null || root.Session == null ? 0 : root.Session.ReadView().Revision
};
