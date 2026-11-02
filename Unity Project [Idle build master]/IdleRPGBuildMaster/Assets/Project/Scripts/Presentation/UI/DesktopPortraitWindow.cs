using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class DesktopPortraitWindow : MonoBehaviour
    {
        public const float Aspect = 9f / 19.5f;
        public static Rect Viewport { get; private set; } = new Rect(0, 0, 1, 1);
        public bool editorPreview;
        private HeroScreenPresenter presenter;
        private CanvasScaler scaler;
        private Camera clearCamera;

        public static Vector2Int FitWindow(int availableWidth, int availableHeight)
        {
            float height = Mathf.Min(975, Mathf.Max(1, availableHeight), Mathf.Max(1, availableWidth) / Aspect);
            return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(height * Aspect)), Mathf.Max(1, Mathf.FloorToInt(height)));
        }

        public static Rect FitViewport(int width, int height)
        {
            if (width <= 0 || height <= 0) return new Rect(0, 0, 1, 1);
            float aspect = (float)width / height;
            if (aspect > Aspect) { float w = Aspect / aspect; return new Rect((1 - w) / 2, 0, w, 1); }
            float h = aspect / Aspect; return new Rect(0, (1 - h) / 2, 1, h);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetViewport() => Viewport = new Rect(0, 0, 1, 1);

        public void Initialize(HeroScreenPresenter value)
        {
            presenter = value;
            scaler = value.view.GetComponentInParent<CanvasScaler>();
            // The existing modal was authored directly under the overlay Canvas.
            // Keep it inside the same safe portrait area as the rest of the game.
            var safe = value.view.GetComponentInParent<SafeAreaRoot>();
            if (safe != null) value.view.dialog.transform.SetParent(safe.transform, false);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            // This small idle window should not render hundreds of frames per second.
            QualitySettings.vSyncCount = 0;
            UnityEngine.Application.targetFrameRate = 60;
            var work = Screen.mainWindowDisplayInfo.workArea;
            var size = FitWindow(work.width - 48, work.height - 96);
            Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
#endif
            Apply();
        }

        private void Update() => Apply();
        private void Apply()
        {
            if (presenter == null) return;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            bool active = true;
#else
            bool active = editorPreview;
#endif
            Viewport = active ? FitViewport(Screen.width, Screen.height) : new Rect(0, 0, 1, 1);
            presenter.worldCamera.rect = Viewport;
            if (scaler != null)
                scaler.referenceResolution = new Vector2(presenter.catalog.referenceResolution.x / Viewport.width,
                    presenter.catalog.referenceResolution.y / Viewport.height);
            if (active && clearCamera == null)
            {
                clearCamera = new GameObject("Portrait letterbox", typeof(Camera)).GetComponent<Camera>();
                clearCamera.transform.SetParent(transform, false);
                clearCamera.depth = presenter.worldCamera.depth - 1;
                clearCamera.cullingMask = 0;
                clearCamera.clearFlags = CameraClearFlags.SolidColor;
                clearCamera.backgroundColor = Color.black;
            }
            if (clearCamera != null) clearCamera.enabled = active;
        }

        private void OnDestroy()
        {
            Viewport = new Rect(0, 0, 1, 1);
            if (presenter != null && presenter.worldCamera != null) presenter.worldCamera.rect = Viewport;
            if (scaler != null && presenter != null) scaler.referenceResolution = presenter.catalog.referenceResolution;
        }
    }
}
