using System;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public interface IDeveloperGiftPort
    {
        AccountRewards ReadRewards();
        CommandResult ClaimDeveloperGift();
    }

    public sealed class DeveloperPopup : MonoBehaviour
    {
        HeroScreenView view;
        HeroScreenCatalog skin;
        IDeveloperGiftPort port;
        ShopPanel shop;
        Func<bool> canOpen;
        RectTransform overlay, card, heading, footer, content;
        ScrollRect scroll;
        Button entry, gift, discord, support;
        LayoutElement entryLayout;
        TMP_Text entryText, title, giftText, discordText, supportText, status;
        readonly TMP_Text[] paragraphs = new TMP_Text[5];
        GameObject entryBadge, hudBadge;
        bool? claimed;
        float nextRefresh, oldWidth, oldHeight;
        public bool IsOpen => overlay != null && overlay.gameObject.activeInHierarchy;

        static string T(string key) => GameLocalization.Text("developer." + key);

        public static DeveloperPopup Ensure(HeroScreenView view, HeroScreenCatalog skin)
        {
            var popup = view.GetComponent<DeveloperPopup>() ?? view.gameObject.AddComponent<DeveloperPopup>();
            popup.view = view;
            popup.skin = skin;
            if (popup.entry == null && view.settings != null) popup.Build();
            return popup;
        }

        public void Bind(IDeveloperGiftPort value, ShopPanel store, Func<bool> allowed)
        {
            port = value;
            shop = store;
            canOpen = allowed;
            claimed = null;
            Close();
            Refresh();
        }

        void Build()
        {
            var settings = view.settings;
            settings.developerPopup = this;
            var accountHeading = settings.sections[0].heading.transform;
            entry = MakeButton("DeveloperEntry", accountHeading, out entryText);
            entryLayout = entry.gameObject.AddComponent<LayoutElement>();
            entryLayout.flexibleWidth = 0;
            entryLayout.minWidth = 0;
            Icon(entry.transform, "DeveloperPopup/heart", .025f, .15f, .18f, .85f);
            Bounds(entryText.rectTransform, .19f, .05f, .97f, .95f);
            entry.onClick.AddListener(Open);
            entryBadge = Badge(entry.transform);
            hudBadge = Badge(view.settingsButton.transform);

            overlay = Node("DeveloperPopup", settings.transform);
            Bounds(overlay, 0, 0, 1, 1);
            var dimmer = overlay.gameObject.AddComponent<Image>();
            dimmer.color = new Color(0, 0, 0, .65f);
            CanvasDimmer.Ensure(dimmer);
            card = Node("Card", overlay);
            var panel = card.gameObject.AddComponent<Image>();
            panel.sprite = Resources.Load<Sprite>("InfoPopup/panel_cream");
            panel.type = Image.Type.Sliced;
            heading = Node("Heading", card);
            var header = heading.gameObject.AddComponent<Image>();
            header.sprite = Resources.Load<Sprite>("InfoPopup/header_blue");
            header.type = Image.Type.Sliced;
            Icon(heading, "DeveloperPopup/heart", .025f, .13f, .14f, .87f);
            title = Label(heading, 52);
            title.color = Color.white;
            title.fontStyle = FontStyles.Bold;
            Bounds(title.rectTransform, .16f, .08f, .87f, .92f);
            var close = Instantiate(settings.closeCross, heading);
            close.name = "CloseDeveloper";
            Bounds((RectTransform)close.transform, .885f, .16f, .98f, .84f);
            close.onClick.RemoveAllListeners();
            close.onClick.AddListener(Close);

            var viewport = Node("Viewport", card);
            viewport.gameObject.AddComponent<RectMask2D>();
            var touch = viewport.gameObject.AddComponent<Image>();
            touch.color = Color.clear;
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            content = Node("Text", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlHeight = layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            for (int i = 0; i < paragraphs.Length; i++)
            {
                Transform parent = content;
                if (i == 2)
                {
                    var inset = Node("UpcomingUpdate", content);
                    var image = inset.gameObject.AddComponent<UiRoundedPanel>();
                    image.color = new Color32(255, 228, 176, 255);
                    var insetLayout = inset.gameObject.AddComponent<VerticalLayoutGroup>();
                    insetLayout.padding = new RectOffset(18, 18, 12, 12);
                    insetLayout.childControlWidth = insetLayout.childControlHeight = true;
                    insetLayout.childForceExpandHeight = false;
                    parent = inset;
                }
                paragraphs[i] = Label(parent, 34);
                paragraphs[i].alignment = TextAlignmentOptions.TopLeft;
                paragraphs[i].enableAutoSizing = false;
                paragraphs[i].textWrappingMode = TextWrappingModes.Normal;
            }

            footer = Node("Actions", card);
            gift = MakeButton("Gift", footer, out giftText);
            Icon(gift.transform, "CrystalStore/pouch", .035f, .08f, .22f, .92f);
            Bounds(giftText.rectTransform, .23f, .05f, .97f, .95f);
            gift.onClick.AddListener(Claim);
            discord = MakeButton("Discord", footer, out discordText, true);
            discord.image.color = new Color(.65f, .60f, 1);
            discordText.color = Color.white;
            Icon(discord.transform, "DeveloperPopup/discord", .04f, .15f, .16f, .85f);
            Bounds(discordText.rectTransform, .18f, .05f, .97f, .95f);
            discord.onClick.AddListener(OpenDiscord);
            support = MakeButton("Support", footer, out supportText);
            support.onClick.AddListener(() =>
            {
                if (canOpen != null && !canOpen()) return;
                Close();
                settings.Close();
                shop.OpenBundles();
            });
            status = Label(footer, 26);
            status.color = new Color(.65f, .16f, .10f);
            status.textWrappingMode = TextWrappingModes.Normal;
            overlay.gameObject.SetActive(false);
            RefreshText();
            ReflowEntry();
        }

        public void ReflowEntry()
        {
            if (entry == null) return;
            float scale = view.settings.Scale;
            entryLayout.preferredWidth = 540 * scale;
            entryLayout.preferredHeight = 82 * scale;
            entryText.fontSizeMax = 40 * scale;
            entryText.fontSizeMin = 25 * scale;
            var caption = view.settings.sections[0].heading.transform.Find("Caption").GetComponent<TMP_Text>();
            caption.enableAutoSizing = true;
            caption.fontSizeMax = view.settings.catalog.headingSize * scale;
            caption.fontSizeMin = 26 * scale;
            caption.textWrappingMode = TextWrappingModes.NoWrap;
        }

        void Reflow()
        {
            var parent = (RectTransform)overlay.parent;
            float width = Mathf.Min(1200, parent.rect.width * .95f);
            float scale = width / 1206;
            card.anchorMin = card.anchorMax = new Vector2(.5f, .5f);
            card.sizeDelta = new Vector2(width, parent.rect.height * .80f);
            card.anchoredPosition = Vector2.zero;
            heading.anchorMin = new Vector2(0, 1);
            heading.anchorMax = Vector2.one;
            heading.pivot = new Vector2(.5f, 1);
            heading.sizeDelta = new Vector2(0, 132 * scale);
            heading.anchoredPosition = Vector2.zero;
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = Vector2.right;
            footer.pivot = new Vector2(.5f, 0);
            footer.sizeDelta = new Vector2(0, 320 * scale);
            footer.anchoredPosition = Vector2.zero;
            Bounds(scroll.viewport, 0, 0, 1, 1);
            scroll.viewport.offsetMin = new Vector2(38, 330) * scale;
            scroll.viewport.offsetMax = new Vector2(-38, -150) * scale;
            content.GetComponent<VerticalLayoutGroup>().spacing = 28 * scale;
            foreach (var paragraph in paragraphs) paragraph.fontSize = 46 * scale;
            title.fontSizeMax = 60 * scale;
            title.fontSizeMin = 28 * scale;
            Bounds((RectTransform)gift.transform, .24f, .72f, .76f, .97f);
            Bounds((RectTransform)discord.transform, .045f, .41f, .955f, .68f);
            Bounds((RectTransform)support.transform, .045f, .10f, .955f, .37f);
            Bounds(status.rectTransform, .04f, .005f, .96f, .095f);
            foreach (var label in new[] { giftText, discordText, supportText })
            {
                label.fontSizeMax = 38 * scale;
                label.fontSizeMin = 24 * scale;
            }
            status.fontSizeMax = 26 * scale;
            status.fontSizeMin = 20 * scale;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float height = Mathf.Min(parent.rect.height * .80f, LayoutUtility.GetPreferredHeight(content) + 500 * scale);
            card.sizeDelta = new Vector2(width, height);
        }

        public void Open()
        {
            if (port == null || canOpen != null && !canOpen()) return;
            status.text = "";
            overlay.gameObject.SetActive(true);
            overlay.SetAsLastSibling();
            RefreshText();
            Refresh();
            Reflow();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }

        public void Close()
        {
            if (overlay != null) overlay.gameObject.SetActive(false);
        }

        void Claim()
        {
            if (port == null || canOpen != null && !canOpen()) return;
            try
            {
                var result = port.ClaimDeveloperGift();
                status.text = result.Status == CommandStatus.Rejected ? T("claim.failed") : "";
            }
            catch (SaveRecoveryRequiredException)
            {
                status.text = GameLocalization.Text("developer.recovery.required");
            }
            Refresh();
        }

        void OpenDiscord()
        {
            string url = view.settings.catalog.discordInviteUrl;
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                status.text = T("discord.pending");
                return;
            }
            UnityEngine.Application.OpenURL(uri.AbsoluteUri);
        }

        void RefreshText()
        {
            if (entry == null) return;
            entryText.text = title.text = T("title");
            for (int i = 0; i < paragraphs.Length; i++) paragraphs[i].text = T("paragraph." + i);
            discordText.text = T("discord");
            supportText.text = T("support");
            claimed = null;
            Refresh();
            ReflowEntry();
            if (IsOpen) Reflow();
        }

        void Refresh()
        {
            if (entry == null) return;
            bool received = port?.ReadRewards().DeveloperGiftClaimed == true;
            bool available = port != null;
            entry.interactable = available;
            if (claimed == received && gift.interactable == (available && !received)) return;
            claimed = received;
            entryBadge.SetActive(available && !received);
            hudBadge.SetActive(available && !received);
            gift.interactable = available && !received;
            giftText.text = T(received ? "received" : "gift");
            gift.image.color = received ? new Color(.75f, .75f, .75f) : new Color(.55f, 1, .25f);
        }

        void OnEnable() => GameLocalization.Changed += RefreshText;
        void OnDisable() => GameLocalization.Changed -= RefreshText;

        void Update()
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + .25f;
                Refresh();
            }
            if (!IsOpen) return;
            var size = ((RectTransform)overlay.parent).rect.size;
            if (size.x == oldWidth && size.y == oldHeight) return;
            oldWidth = size.x;
            oldHeight = size.y;
            Reflow();
        }

        static RectTransform Node(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        static void Bounds(RectTransform rect, float left, float bottom, float right, float top) =>
            LowerWindowLayout.Bounds(rect, left, bottom, right, top);

        TMP_Text Label(Transform parent, float size)
        {
            var label = Node("Label", parent).gameObject.AddComponent<TextMeshProUGUI>();
            Bounds(label.rectTransform, 0, 0, 1, 1);
            label.font = skin.bodyFont ?? skin.font;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size * .65f;
            label.enableAutoSizing = true;
            label.color = skin.ink;
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Center;
            return label;
        }

        Button MakeButton(string name, Transform parent, out TMP_Text label, bool blue = false)
        {
            var rect = Node(name, parent);
            Image image;
            if (blue)
            {
                var panel = rect.gameObject.AddComponent<UiRoundedPanel>();
                panel.palette = UiPanelPalette.Blue;
                image = panel;
            }
            else
            {
                image = rect.gameObject.AddComponent<Image>();
                image.sprite = Resources.Load<Sprite>("InfoPopup/button_gold");
                image.type = Image.Type.Sliced;
            }
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            label = Label(rect, 38);
            label.fontStyle = FontStyles.Bold;
            return button;
        }

        static void Icon(Transform parent, string path, float left, float bottom, float right, float top)
        {
            var image = Node("Icon", parent).gameObject.AddComponent<Image>();
            image.sprite = Resources.Load<Sprite>(path);
            image.preserveAspect = true;
            image.raycastTarget = false;
            Bounds(image.rectTransform, left, bottom, right, top);
        }

        static GameObject Badge(Transform parent)
        {
            var rect = Node("DeveloperGiftNotification", parent);
            Bounds(rect, .84f, .77f, 1.03f, 1.03f);
            var aspect = rect.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            aspect.aspectRatio = 1;
            var dot = rect.gameObject.AddComponent<UiRoundedPanel>();
            dot.palette = UiPanelPalette.Red;
            dot.radius = 100;
            dot.raycastTarget = false;
            return rect.gameObject;
        }
    }
}
