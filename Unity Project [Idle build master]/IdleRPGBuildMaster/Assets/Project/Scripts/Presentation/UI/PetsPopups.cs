using System;
using System.Collections.Generic;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    internal sealed partial class PetsPopups
    {
        internal delegate CommandResult Submit(PetAction action, int slot, ulong id, PetRarity egg, IEnumerable<ulong> selected);
        private enum Page { Pet, Reward, Replace, Exchange, Egg, EggStock, Incubation, Upgrade, Nursery }
        private readonly struct Route
        {
            internal readonly Page Page;
            internal readonly int Slot;
            internal readonly ulong Id;
            internal Route(Page page, int slot = 0, ulong id = 0) => (Page, Slot, Id) = (page, slot, id);
        }

        private static readonly Color Ink = new(.15f, .095f, .16f);
        private static readonly Color Muted = new(.50f, .37f, .29f);
        private static readonly Color Green = new(.12f, .47f, .07f);
        private static readonly Color ErrorColor = new(.65f, .15f, .13f);
        private static readonly Color WarmSurface = new(1f, .957f, .905f);
        private static readonly Color WarmStripe = new(.96f, .884f, .794f, .47f);
        private static readonly Color ButtonDisabled = new(.84f, .80f, .75f);
        private const float CaptionText = 34;
        private const float BodyText = 40;
        private const float SectionText = 47;
        private const float ActionText = 48;
        private const float FooterActionHeight = 86;
        private const float FooterActionBottom = 42;
        private static readonly Color[] RarityColors =
        {
            new(.44f,.46f,.52f), new(.24f,.56f,.23f), new(.16f,.45f,.76f),
            new(.54f,.26f,.70f), new(.65f,.42f,.08f), new(.68f,.23f,.24f)
        };

        private readonly PetsWindow window;
        private readonly Submit submit;
        private readonly Action<ulong> advertise;
        private readonly Func<ulong, (bool Available, bool Busy, string Error)> adState;
        private readonly Stack<Route> parents = new();
        private readonly RectTransform overlay, dimmer, card;
        private readonly Sprite cream, inset, blue, blueButton, gold, info, closeSprite, barTrack, barFill, scrollSkin;
        private readonly Sprite surface, softFrame, softMask;
        private Material eggCountMaterial;
        private Texture2D glowTexture;
        private Sprite glow;
        private RectTransform body;
        private TMP_Text heading, feedback;
        private Route route;
        private bool sending;
        private string shownLanguage;
        private Action tick;
        private Vector2 lastViewport;

        internal PetsPopups(PetsWindow owner, Submit command, Action<ulong> playAd,
            Func<ulong, (bool Available, bool Busy, string Error)> readAd)
        {
            window = owner;
            submit = command;
            advertise = playAd;
            adState = readAd;
            cream = Skin("InfoPopup/panel_cream");
            inset = Skin("InfoPopup/parameters_panel");
            blue = Skin("InfoPopup/header_blue");
            blueButton = owner.selectedFilter;
            gold = Skin("CombatParticipant/Sprites/button_gold_flat");
            info = Skin("InfoPopup/icon_info");
            closeSprite = Skin("InfoPopup/button_close");
            barTrack = owner.shared.Sprite("combat.back");
            barFill = owner.shared.Sprite("combat.hp");
            scrollSkin = Skin("CombatParticipant/Sprites/scroll_thumb");
            surface = Skin("CombatParticipant/Sprites/card_surface");
            softFrame = Skin("CombatParticipant/Sprites/rounded_frame");
            softMask = Skin("CombatParticipant/Sprites/rounded_mask");
            overlay = Node("Pets modal input blocker", (RectTransform)owner.transform, 0, 0, 1, 1);
            dimmer = Node("Backdrop", overlay, 0, 0, 1, 1);
            var shade = Paint(dimmer, null, new Color(0, 0, 0, .60f));
            shade.raycastTarget = true;
            card = Node("Pets popup", overlay, .08f, .20f, .92f, .80f);
            Paint(card, cream).raycastTarget = true;
            overlay.gameObject.SetActive(false);
        }

        private PetAccountState Account => window.Account;
        private PetCatalog Catalog => window.PetContent;
        internal bool Visible => overlay.gameObject.activeSelf;
        private static string T(string ru, string en) => PetsWindow.T(ru, en);
        private static Sprite Skin(string path) => Resources.Load<Sprite>(path);
        private static string Local(string key, string fallback) => GameLocalization.Text(key, fallback);
        private static string Number(double value) => value.ToString("0.##", UiNumber.Culture(GameLocalization.Language));

        internal void Pet(ulong id, bool reward = false)
        {
            if (Account.Instances.ContainsKey(id)) Open(new Route(reward ? Page.Reward : Page.Pet, id: id));
        }
        internal void EggStock()
        {
            Open(new Route(Page.EggStock));
            if (Account.HasUnseenEggs) Commit(PetAction.AcknowledgeEggs);
        }
        internal void Eggs(int slot) => Open(new Route(Page.Egg, slot));
        internal void Incubation(int slot)
        {
            var nest = Account.Nest(slot);
            if (nest.Occupied && window.NestTime(slot) > TimeSpan.Zero)
                Open(new Route(Page.Incubation, slot, nest.IncubationId));
        }
        internal void Upgrade(int slot) => Open(new Route(Page.Upgrade, slot));
        internal void Nursery() => Open(new Route(Page.Nursery));
        internal void Exchange() => Open(new Route(Page.Exchange));

        private void Open(Route next)
        {
            if (Visible) parents.Push(route);
            route = next;
            ResetSelection();
            overlay.gameObject.SetActive(true);
            overlay.SetAsLastSibling();
            CanvasDimmer.Fit(dimmer);
            Render();
        }

        internal bool Back()
        {
            if (!Visible) return false;
            if (parents.TryPop(out route))
            {
                if (route.Page == Page.Incubation && !ValidIncubation()) return Back();
                Render();
                return true;
            }
            Dismiss();
            return true;
        }

        internal void Dismiss()
        {
            parents.Clear();
            overlay.gameObject.SetActive(false);
            tick = null;
        }

        internal void Dispose()
        {
            if (eggCountMaterial) UnityEngine.Object.Destroy(eggCountMaterial);
            if (glow) UnityEngine.Object.Destroy(glow);
            if (glowTexture) UnityEngine.Object.Destroy(glowTexture);
        }

        private Sprite RewardGlow()
        {
            if (glow) return glow;
            const int side = 64;
            glowTexture = new Texture2D(side, side, TextureFormat.RGBA32, false);
            var pixels = new Color32[side * side];
            for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                float radius = new Vector2((x + .5f) / side - .5f, (y + .5f) / side - .5f).magnitude * 2;
                pixels[y * side + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Pow(Mathf.Clamp01(1 - radius), 1.7f)));
            }
            glowTexture.SetPixels32(pixels);
            glowTexture.wrapMode = TextureWrapMode.Clamp;
            glowTexture.Apply(false, true);
            glow = Sprite.Create(glowTexture, new Rect(0, 0, side, side), new Vector2(.5f, .5f));
            return glow;
        }

        internal void Refresh()
        {
            if (!Visible || sending) return;
            CanvasDimmer.Fit(dimmer);
            if (route.Page == Page.Incubation && !ValidIncubation())
            {
                Back();
                return;
            }
            if (shownLanguage != GameLocalization.Language || lastViewport != overlay.rect.size) Render();
            else tick?.Invoke();
        }

        private bool ValidIncubation() => Account.Nest(route.Slot).IncubationId == route.Id &&
            route.Id != 0 && window.NestTime(route.Slot) > TimeSpan.Zero;

        private bool Commit(PetAction action, int slot = 0, ulong id = 0, PetRarity egg = default,
            IEnumerable<ulong> ids = null)
        {
            if (sending || submit == null) return false;
            sending = true;
            CommandResult result;
            try { result = submit(action, slot, id, egg, ids); }
            finally { sending = false; }
            if (result.Status == CommandStatus.Applied)
            {
                feedback.text = "";
                return true;
            }
            tick?.Invoke();
            feedback.color = ErrorColor;
            feedback.text = result.Reason switch
            {
                "InsufficientCrystals" => T("Недостаточно кристаллов", "Not enough crystals"),
                "EggUnavailable" => T("Яйцо недоступно", "Egg unavailable"),
                "SaveUnavailable" => T("Сохранение недоступно", "Save unavailable"),
                _ => T("Действие недоступно. Данные обновлены.", "Action unavailable. Data refreshed.")
            };
            return false;
        }

        private void Render()
        {
            shownLanguage = GameLocalization.Language;
            lastViewport = overlay.rect.size;
            tick = null;
            if (body)
            {
                foreach (Transform child in card)
                {
                    child.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(child.gameObject);
                }
            }
            var size = route.Page switch
            {
                Page.Egg or Page.EggStock => (.84f, ContentHeight(826)), Page.Incubation => (.84f, ContentHeight(1152)),
                Page.Upgrade => (.81f, ContentHeight(1037)), Page.Replace => (.75f, ContentHeight(749)),
                Page.Pet or Page.Reward => DetailSize(), _ => (.85f, .76f)
            };
            boxWidth = size.Item1;
            boxHeight = size.Item2;
            LowerWindowLayout.Bounds(card, .5f - boxWidth / 2, .5f - boxHeight / 2,
                .5f + boxWidth / 2, .5f + boxHeight / 2);
            float headerHeight = Mathf.Clamp(card.rect.width * .144f, 100, 136) / Mathf.Max(1, card.rect.height);
            var header = Panel(card, blue, "Header", 0, 1 - headerHeight, 1, 1);
            Picture(header, info, "Information", .025f, .16f, .102f, .84f);
            heading = Label(header, "", 61, .12f, .04f, .87f, .96f, Color.white, TextAlignmentOptions.MidlineLeft);
            heading.enableAutoSizing = true;
            heading.fontSizeMin = 52;
            heading.fontSizeMax = 61;
            heading.textWrappingMode = TextWrappingModes.NoWrap;
            var close = Button(header, closeSprite, "", .89f, .09f, .98f, .91f, () => Back());
            close.button.image.type = Image.Type.Simple;
            close.button.image.preserveAspect = true;
            body = Node("Popup content", card, .025f, .022f, .975f, 1 - headerHeight - .015f);
            feedback = Label(body, "", 29, .03f, 0, .97f, 38 / Mathf.Max(1, body.rect.height), ErrorColor);
            switch (route.Page)
            {
                case Page.Pet: case Page.Reward: BuildDetail(); break;
                case Page.Replace: BuildReplace(); break;
                case Page.Exchange: BuildExchange(); break;
                case Page.Egg: case Page.EggStock: BuildEggs(); break;
                case Page.Incubation: BuildIncubation(); break;
                case Page.Upgrade: BuildUpgrade(); break;
                case Page.Nursery: BuildNursery(); break;
            }
            feedback.transform.SetAsLastSibling();
        }

        private float boxWidth, boxHeight;

        private float ContentHeight(float designHeight)
        {
            // Compact forms have fixed content budgets at the reference UI width.
            const float referenceWidth = 1080;
            return Mathf.Min(.88f, designHeight * overlay.rect.width / (referenceWidth * Mathf.Max(1, overlay.rect.height)));
        }

        private static RectTransform Node(string name, RectTransform parent, float x, float y, float right, float top)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            LowerWindowLayout.Bounds(rect, x, y, right, top);
            return rect;
        }
        private static Image Paint(RectTransform rect, Sprite sprite, Color? tint = null)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite && sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            image.color = tint ?? Color.white;
            image.raycastTarget = false;
            return image;
        }
        private RectTransform Panel(RectTransform parent, Sprite sprite, string name, float x, float y, float right, float top, Color? tint = null)
        {
            var rect = Node(name, parent, x, y, right, top);
            bool nested = sprite == inset;
            var image = Paint(rect, nested ? surface : sprite, tint ?? (nested ? WarmSurface : null));
            if (nested) image.pixelsPerUnitMultiplier = 1.7f;
            return rect;
        }
        private static Image Picture(RectTransform parent, Sprite sprite, string name, float x, float y, float right, float top)
        {
            var rect = Node(name, parent, x, y, right, top);
            var image = Paint(rect, sprite);
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            return image;
        }
        private TMP_Text Label(RectTransform parent, string value, float size, float x, float y, float right, float top,
            Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.Center, bool prose = false)
        {
            var text = Node("Text", parent, x, y, right, top).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = prose ? window.shared.bodyFont ?? window.shared.font : window.shared.font;
            text.fontSize = size;
            text.text = value;
            text.color = color ?? Ink;
            text.alignment = align;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            return text;
        }
        private (Button button, TMP_Text text) Button(RectTransform parent, Sprite sprite, string value,
            float x, float y, float right, float top, Action action, Color? color = null)
        {
            bool styled = sprite == gold || sprite == blueButton || sprite == inset;
            var rect = Panel(parent, styled ? surface : sprite, "Button", x, y, right, top);
            var image = rect.GetComponent<Image>();
            if (styled) image.pixelsPerUnitMultiplier = 1.85f;
            if (sprite == gold || sprite == blueButton) rect.gameObject.AddComponent<PetsPopupButtonDepth>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            Color tint = sprite == gold ? new Color(1f, .79f, .20f) :
                sprite == blueButton ? new Color(.18f, .43f, .81f) : sprite == inset ? WarmSurface : Color.white;
            colors.normalColor = tint;
            colors.highlightedColor = Color.Lerp(tint, Color.white, .13f);
            colors.selectedColor = tint;
            colors.pressedColor = Color.Lerp(tint, Ink, .15f);
            colors.disabledColor = styled ? ButtonDisabled : new Color(.55f, .51f, .48f);
            colors.fadeDuration = 0;
            button.colors = colors;
            button.onClick.AddListener(() => action());
            return (button, Label(rect, value, ActionText, .035f, 0, .965f, 1, color));
        }

        private float BodyY(float pixels) => pixels / Mathf.Max(1, body.rect.height);

        private static string JoinUnits(string suffix) => suffix.Replace(' ', '\u00a0');

        private (Button button, TMP_Text text) Footer(string label, Action action) =>
            Button(body, gold, label, .135f, BodyY(FooterActionBottom), .865f,
                BodyY(FooterActionBottom + FooterActionHeight), action);
        private RectTransform Scroll(float bottom, float top, out ScrollRect scroll)
        {
            var container = Node("Scroll region", body, .015f, bottom, .985f, top);
            var viewport = Panel(container, null, "Viewport", 0, 0, .965f, 1, Color.clear);
            viewport.GetComponent<Image>().raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Node("Scroll content", viewport, 0, 1, 1, 1);
            content.pivot = new Vector2(.5f, 1);
            scroll = container.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var track = Panel(container, inset, "Scroll track", .973f, 0, 1, 1);
            var thumb = Panel(track, scrollSkin, "Handle", .15f, 0, .85f, 1);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.targetGraphic = thumb.GetComponent<Image>();
            track.GetComponent<Image>().raycastTarget = true;
            bar.handleRect = thumb;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }
        private RectTransform Progress(RectTransform area, float x, float y, float right, float top)
        {
            var track = Panel(area, barTrack, "Progress", x, y, right, top);
            track.GetComponent<Image>().pixelsPerUnitMultiplier = .54f;
            var fill = Panel(track, barFill, "Fill", .005f, .06f, .995f, .94f);
            fill.GetComponent<Image>().pixelsPerUnitMultiplier = .48f;
            return fill;
        }
        private static void Fill(RectTransform bar, double fraction)
        {
            float amount = (float)Math.Max(0, Math.Min(1, fraction));
            LowerWindowLayout.Bounds(bar, .005f, .06f, .005f + .99f * amount, .94f);
            bar.gameObject.SetActive(amount > 0);
        }

        private static string PetName(PetDefinition pet) => Local(pet.NameKey, Humanize(pet.Id.Value, "pet_"));
        private static string Humanize(string key, string prefix = "") =>
            System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
                (prefix.Length > 0 && key.StartsWith(prefix, StringComparison.Ordinal) ? key.Substring(prefix.Length) : key).Replace('_', ' '));
        private static string Rarity(PetRarity rarity) => rarity switch
        {
            PetRarity.Common => T("Обычный", "Common"), PetRarity.Uncommon => T("Необычный", "Uncommon"),
            PetRarity.Rare => T("Редкий", "Rare"), PetRarity.Epic => T("Эпический", "Epic"),
            PetRarity.Legendary => T("Легендарный", "Legendary"), _ => T("Уникальный", "Unique")
        };
        internal static string EggName(PetRarity rarity) => rarity switch
        {
            PetRarity.Common => T("Обычное яйцо", "Common egg"), PetRarity.Uncommon => T("Необычное яйцо", "Uncommon egg"),
            PetRarity.Rare => T("Редкое яйцо", "Rare egg"), PetRarity.Epic => T("Эпическое яйцо", "Epic egg"),
            _ => T("Легендарное яйцо", "Legendary egg")
        };
        private static string Specialization(PetSpecialization spec) => spec switch
        {
            PetSpecialization.Attack => T("Атакующий", "Attack"), PetSpecialization.Defense => T("Защитный", "Defense"),
            PetSpecialization.Support => T("Поддержка", "Support"), _ => T("Экономика", "Economy")
        };

        private string BonusValue(PetStat stat, double value)
        {
            bool points = stat is PetStat.CriticalChance or PetStat.CriticalDamage;
            return (stat == PetStat.CooldownReduction ? "−" : "+") + Number(value) + (points ? JoinUnits(T(" п.п.", " pp")) : "%");
        }
        private static string StatName(PetStat stat) => stat switch
        {
            PetStat.BaseAmplification => T("Характеристики питомцев", "Pet stats"),
            PetStat.TraitAmplification => T("Дополнительные свойства", "Pet traits"),
            PetStat.AbilityAmplification => T("Эффективность способностей", "Ability effectiveness"),
            PetStat.CooldownReduction => T("Перезарядка способностей", "Ability cooldown"),
            _ => PetsWindow.BonusStyle(stat).Label
        };
        private Sprite StatIcon(PetStat stat) => stat switch
        {
            PetStat.CriticalChance => window.shared.Sprite("derived.icon.Accuracy"),
            PetStat.CriticalDamage => window.shared.Sprite("wardrobe.damage"),
            _ => window.NurseryIcon(stat)
        };
    }
}
