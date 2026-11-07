using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    [DefaultExecutionOrder(1000)]
    internal sealed class TutorialOverlay : MonoBehaviour
    {
        TutorialShade shade;
        RectTransform card, titleMark, divider;
        Image cardBackground;
        static readonly Color CardInk = new Color32(71, 40, 24, 255);
        TMP_Text title, body;
        Button acknowledge;
        TMP_Text acknowledgeLabel;
        Action onAcknowledge;
        EventSystem navigation;
        bool originalNavigation;
        bool bottom, abovePanel;
        float lastWidth, lastHeight;
        string lastTitle, lastBody, lastAcknowledgement;
        internal RectTransform Arena { get; private set; }

        internal static TutorialOverlay Create(HeroScreenView view, HeroScreenCatalog catalog)
        {
            var root = Node("FirstRunTutorial", view.transform);
            Stretch(root);
            var overlay = root.gameObject.AddComponent<TutorialOverlay>();
            overlay.Arena = Node("ArenaBounds", root);
            LowerWindowLayout.Bounds(overlay.Arena, 0, LowerWindowLayout.Top, 1, 1);
            var mask = Node("BlackMask", root).gameObject;
            mask.AddComponent<CanvasRenderer>();
            overlay.shade = mask.AddComponent<TutorialShade>();
            Stretch(overlay.shade.rectTransform);
            overlay.shade.color = new Color(0, 0, 0, .68f);
            overlay.card = Node("CoachMark", root);
            overlay.cardBackground = overlay.card.gameObject.AddComponent<Image>();
            overlay.cardBackground.sprite = view.reset?.catalog?.rewardBackground ??
                Resources.Load<Sprite>("InfoPopup/panel_cream");
            overlay.cardBackground.type = overlay.cardBackground.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            if (overlay.cardBackground.sprite == null) overlay.cardBackground.color = new Color32(250, 233, 205, 255);
            var shadow = overlay.card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .22f);
            shadow.effectDistance = new Vector2(0, -5);
            overlay.titleMark = Node("TitleMark", overlay.card);
            var star = overlay.titleMark.gameObject.AddComponent<UiGlyphGraphic>();
            star.glyph = UiGlyph.Sparkle;
            star.color = new Color32(188, 111, 31, 255);
            star.raycastTarget = false;
            overlay.title = Label("Title", overlay.card, catalog.font);
            overlay.title.fontStyle = FontStyles.Bold;
            overlay.divider = Node("Divider", overlay.card);
            var rule = overlay.divider.gameObject.AddComponent<Image>();
            rule.color = new Color32(210, 157, 83, 150);
            rule.raycastTarget = false;
            overlay.body = Label("Body", overlay.card, catalog.bodyFont ?? catalog.font);
            var action = Node("Understood", overlay.card);
            var actionImage = action.gameObject.AddComponent<Image>();
            actionImage.sprite = Resources.Load<Sprite>("InfoPopup/button_gold");
            actionImage.type = actionImage.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            if (actionImage.sprite == null) actionImage.color = new Color(1f, .77f, .24f);
            overlay.acknowledge = action.gameObject.AddComponent<Button>();
            overlay.acknowledge.targetGraphic = actionImage;
            overlay.acknowledge.onClick.AddListener(() => overlay.onAcknowledge?.Invoke());
            overlay.acknowledgeLabel = Label("Label", action, catalog.font);
            overlay.acknowledgeLabel.alignment = TextAlignmentOptions.Center;
            Stretch(overlay.acknowledgeLabel.rectTransform);
            root.gameObject.SetActive(false);
            return overlay;
        }

        internal void Show(string heading, string copy, List<RectTransform> revealed, List<RectTransform> allowed,
            List<RectTransform> covered, bool atBottom, bool overPanel, string confirmation, Action confirm)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (transform.GetSiblingIndex() != transform.parent.childCount - 1)
                transform.SetAsLastSibling();
            shade.Targets(revealed, allowed, covered);
            bool hasConfirmation = !string.IsNullOrEmpty(confirmation);
            acknowledge.gameObject.SetActive(hasConfirmation);
            onAcknowledge = hasConfirmation ? confirm : null;
            if (lastTitle != heading || lastBody != copy || lastAcknowledgement != confirmation ||
                bottom != atBottom || abovePanel != overPanel)
            {
                lastTitle = title.text = heading;
                lastBody = body.text = copy;
                lastAcknowledgement = acknowledgeLabel.text = confirmation ?? "";
                bottom = atBottom;
                abovePanel = overPanel;
                LayoutCard();
            }
            LockNavigation();
        }

        internal void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
            UnlockNavigation();
        }

        void LateUpdate()
        {
            var bounds = ((RectTransform)transform).rect;
            if (bounds.width != lastWidth || bounds.height != lastHeight) LayoutCard();
            shade.RefreshGeometry();
            LockNavigation();
        }

        void LockNavigation()
        {
            var current = EventSystem.current;
            if (current == null || navigation == current) return;
            UnlockNavigation();
            navigation = current;
            originalNavigation = navigation.sendNavigationEvents;
            navigation.SetSelectedGameObject(null);
            navigation.sendNavigationEvents = false;
        }

        void UnlockNavigation()
        {
            if (navigation != null) navigation.sendNavigationEvents = originalNavigation;
            navigation = null;
        }

        void OnDisable() => UnlockNavigation();

        void LayoutCard()
        {
            var root = ((RectTransform)transform).rect;
            lastWidth = root.width;
            lastHeight = root.height;
            if (lastWidth <= 0) return;
            float scale = lastWidth / 1206f;
            float width = lastWidth * (bottom || abovePanel ? .93f : .81f);
            float padding = 31 * scale;
            float inner = width - 2 * padding;
            float markSize = 38 * scale;
            float titleInset = markSize + 14 * scale;
            title.fontSize = 44 * scale;
            body.fontSize = 39 * scale;
            acknowledgeLabel.fontSize = 41 * scale;
            float titleHeight = title.GetPreferredValues(title.text, inner - titleInset, 0).y + 4 * scale;
            float bodyHeight = body.GetPreferredValues(body.text, inner, 0).y + 6 * scale;
            float gap = 18 * scale;
            float actionHeight = acknowledge.gameObject.activeSelf ? 107 * scale : 0;
            float height = 2 * padding + titleHeight + gap + bodyHeight + actionHeight;
            card.anchorMin = card.anchorMax = bottom ? new Vector2(.035f, .017f) :
                abovePanel ? new Vector2(.035f, .53f) : new Vector2(.035f, .905f);
            card.pivot = bottom || abovePanel ? Vector2.zero : new Vector2(0, 1);
            card.anchoredPosition = Vector2.zero;
            card.sizeDelta = new Vector2(width, height);
            Place(titleMark, padding, padding + 5 * scale, markSize, markSize);
            Place(title.rectTransform, padding + titleInset, padding, inner - titleInset, titleHeight);
            Place(divider, padding, padding + titleHeight + 5 * scale, inner, 2 * scale);
            Place(body.rectTransform, padding, padding + titleHeight + gap, inner, bodyHeight);
            if (actionHeight > 0)
                Place((RectTransform)acknowledge.transform, width * .49f, height - padding - 83 * scale,
                    width * .45f, 83 * scale);
            cardBackground.pixelsPerUnitMultiplier = 1.42f / scale;
        }

        static RectTransform Node(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        static TMP_Text Label(string name, Transform parent, TMP_FontAsset font)
        {
            var label = Node(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.color = CardInk;
            label.alignment = TextAlignmentOptions.TopLeft;
            label.raycastTarget = false;
            return label;
        }

        static void Place(RectTransform rect, float x, float top, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -top);
            rect.sizeDelta = new Vector2(width, height);
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }

    // The black mesh and the input gate use separate rectangles. A lit arena or
    // reward strip can be visible without permitting unrelated pointer events.
    internal sealed class TutorialShade : MaskableGraphic
    {
        readonly List<Rect> holes = new List<Rect>();
        readonly List<Rect> covers = new List<Rect>();
        readonly List<Rect> nextHoles = new List<Rect>();
        readonly List<Rect> nextCovers = new List<Rect>();
        readonly List<float> xs = new List<float>();
        readonly List<float> ys = new List<float>();
        readonly Vector3[] corners = new Vector3[4];
        List<RectTransform> revealed, allowed, covered;

        internal void Targets(List<RectTransform> visible, List<RectTransform> input, List<RectTransform> obscured)
        {
            revealed = visible;
            allowed = input;
            covered = obscured;
            RefreshGeometry();
        }

        public override bool Raycast(Vector2 screenPoint, Camera camera)
        {
            if (!base.Raycast(screenPoint, camera)) return false;
            if (allowed != null)
                foreach (var target in allowed)
                    if (target != null && target.gameObject.activeInHierarchy &&
                        RectTransformUtility.RectangleContainsScreenPoint(target, screenPoint, camera))
                        return false;
            return true;
        }

        internal void RefreshGeometry()
        {
            Collect(revealed, nextHoles);
            Collect(covered, nextCovers);
            if (Same(holes, nextHoles) && Same(covers, nextCovers)) return;
            holes.Clear();
            holes.AddRange(nextHoles);
            covers.Clear();
            covers.AddRange(nextCovers);
            SetVerticesDirty();
        }

        void Collect(List<RectTransform> targets, List<Rect> output)
        {
            output.Clear();
            if (targets == null) return;
            var bounds = rectTransform.rect;
            foreach (var target in targets)
            {
                if (target == null || !target.gameObject.activeInHierarchy) continue;
                target.GetWorldCorners(corners);
                var min = rectTransform.InverseTransformPoint(corners[0]);
                var max = rectTransform.InverseTransformPoint(corners[2]);
                var rect = Rect.MinMaxRect(Mathf.Max(min.x, bounds.xMin), Mathf.Max(min.y, bounds.yMin),
                    Mathf.Min(max.x, bounds.xMax), Mathf.Min(max.y, bounds.yMax));
                if (rect.width > 0 && rect.height > 0) output.Add(rect);
            }
        }

        static bool Same(List<Rect> a, List<Rect> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var bounds = rectTransform.rect;
            xs.Clear();
            ys.Clear();
            Grid(bounds);
            foreach (var hole in holes) Grid(hole);
            foreach (var cover in covers) Grid(cover);
            xs.Sort();
            ys.Sort();
            for (int i = 1; i < xs.Count; i++)
            for (int j = 1; j < ys.Count; j++)
            {
                if (xs[i] <= xs[i - 1] || ys[j] <= ys[j - 1]) continue;
                var cell = Rect.MinMaxRect(xs[i - 1], ys[j - 1], xs[i], ys[j]);
                if (Contains(holes, cell.center) && !Contains(covers, cell.center)) continue;
                int index = vertices.currentVertCount;
                vertices.AddVert(new Vector3(cell.xMin, cell.yMin), color, Vector2.zero);
                vertices.AddVert(new Vector3(cell.xMin, cell.yMax), color, Vector2.zero);
                vertices.AddVert(new Vector3(cell.xMax, cell.yMax), color, Vector2.zero);
                vertices.AddVert(new Vector3(cell.xMax, cell.yMin), color, Vector2.zero);
                vertices.AddTriangle(index, index + 1, index + 2);
                vertices.AddTriangle(index, index + 2, index + 3);
            }
        }

        void Grid(Rect rect)
        {
            xs.Add(rect.xMin);
            xs.Add(rect.xMax);
            ys.Add(rect.yMin);
            ys.Add(rect.yMax);
        }

        static bool Contains(List<Rect> rectangles, Vector2 point)
        {
            foreach (var rect in rectangles) if (rect.Contains(point)) return true;
            return false;
        }
    }
}
