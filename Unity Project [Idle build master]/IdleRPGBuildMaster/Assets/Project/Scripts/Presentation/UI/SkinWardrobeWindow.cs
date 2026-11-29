using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class SkinWardrobeWindow : MonoBehaviour, ICancelHandler
    {
        public Button closeButton, equipButton;
        public TMP_Text heading, ownedCount, totalsTitle, totalsHint, emptyTotals, skinName,
            emptyBonuses, unlockTitle, requirement, equipLabel, collectionTitle, feedback;
        public Image artwork;
        public RectTransform hall;
        public ScrollRect collection, totalsScroll, detailsScroll;
        public GridLayoutGroup grid;
        public SkinWardrobeCard cardPrefab;
        public SkinBonusTile totalPrefab, detailPrefab;
        public HeroScreenCatalog art;

        readonly List<SkinWardrobeCard> cards = new();
        readonly List<SkinBonusTile> totals = new(), details = new();
        SkinWardrobeData data;
        Action<ContentId> viewed, equip;
        ContentId selected;
        string signature;
        float gridWidth, bonusWidth, detailsHeight;
        static SkinWardrobeWindow active;
        static int cancelFrame = -1;
        public static bool BlocksCancel => active != null || cancelFrame == Time.frameCount;
        public ContentId Selected => selected;

        void Awake()
        {
            closeButton.onClick.AddListener(Close);
            equipButton.onClick.AddListener(() =>
            {
                if (equipButton.interactable) equip?.Invoke(selected);
            });
        }

        void OnEnable() => active = this;
        void OnDisable() { if (active == this) active = null; }

        public void Open(SkinWardrobeData snapshot, Action<ContentId> onViewed, Action<ContentId> onEquip)
        {
            viewed = onViewed;
            equip = onEquip;
            selected = snapshot.Equipped;
            signature = null;
            gameObject.SetActive(true);
            ShowFeedback(null);
            Refresh(snapshot);
            Canvas.ForceUpdateCanvases();
            Reflow();
            collection.verticalNormalizedPosition = 1;
            detailsScroll.verticalNormalizedPosition = 1;
            totalsScroll.horizontalNormalizedPosition = 0;
            if (snapshot.Skins.Any(s => s.Id == selected && s.Unseen)) viewed?.Invoke(selected);
        }

        public void Close()
        {
            viewed = null;
            equip = null;
            signature = null;
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) OnCancel(null);
        }

        public void OnCancel(BaseEventData eventData)
        {
            cancelFrame = Time.frameCount;
            Close();
            eventData?.Use();
        }

        public void Refresh(SkinWardrobeData snapshot)
        {
            string next = GameLocalization.Language + "|" + snapshot.Equipped + "|" +
                string.Join("|", snapshot.Skins.Select(s => $"{s.Id}:{s.Owned}:{s.Unseen}:{BonusKey(s.Bonuses)}")) +
                "|" + BonusKey(snapshot.Totals);
            if (signature == next) return;
            signature = next;
            data = snapshot;
            if (!data.Skins.Any(s => s.Id == selected)) selected = data.Equipped;
            heading.text = T("title");
            totalsTitle.text = T("totals");
            totalsHint.text = T("totalsHint");
            collectionTitle.text = T("collection");
            ownedCount.text = string.Format(T("count"), data.Skins.Count(s => s.Owned), data.Skins.Count);
            emptyTotals.text = T("noTotals");
            emptyTotals.gameObject.SetActive(data.Totals.Count == 0);
            int bonusCount = BindBonuses(data.Totals, totalsScroll.content, totalPrefab, totals);
            totalsScroll.horizontal = bonusCount > 3;
            if (!totalsScroll.horizontal)
            {
                totalsScroll.StopMovement();
                totalsScroll.horizontalNormalizedPosition = 0;
            }
            Reflow();
            RenderSelection(true);
        }

        public void Select(ContentId id)
        {
            var skin = data.Skins.FirstOrDefault(s => s.Id == id);
            if (skin == null) return;
            selected = id;
            ShowFeedback(null);
            RenderSelection(false);
            detailsScroll.verticalNormalizedPosition = 1;
            if (skin.Unseen) viewed?.Invoke(id);
        }

        public void ShowFeedback(string reason)
        {
            feedback.text = reason == null ? "" : T("saveFailed");
            feedback.gameObject.SetActive(reason != null);
        }

        void RenderSelection(bool refreshCards)
        {
            var chosen = data.Skins.FirstOrDefault(s => s.Id == selected) ?? SkinWardrobeData.DefaultHero;
            var source = data.Skins;
            for (int i = 0; i < source.Count; i++)
            {
                if (i == cards.Count)
                {
                    var card = Instantiate(cardPrefab, collection.content);
                    card.Clicked += Select;
                    cards.Add(card);
                }
                var skin = source[i];
                if (refreshCards || cards[i].Id != skin.Id)
                    cards[i].gameObject.SetActive(true);
                cards[i].Bind(skin, Sprite(skin.Id), Name(skin.Id), selected, data.Equipped);
            }
            for (int i = source.Count; i < cards.Count; i++) cards[i].gameObject.SetActive(false);

            artwork.sprite = Sprite(chosen.Id);
            FitHero();
            skinName.text = Name(chosen.Id);
            emptyBonuses.text = T("noBonus");
            emptyBonuses.gameObject.SetActive(chosen.Bonuses.Count == 0);
            BindBonuses(chosen.Bonuses, detailsScroll.content, detailPrefab, details);
            Reflow();
            unlockTitle.text = T("requirement");
            unlockTitle.transform.parent.gameObject.SetActive(!chosen.Owned);
            requirement.text = T(chosen.UnlockKey ?? "unannounced");
            requirement.gameObject.SetActive(!chosen.Owned);
            equipButton.gameObject.SetActive(chosen.Owned);
            equipButton.interactable = chosen.Owned && chosen.Id != data.Equipped && equip != null;
            equipLabel.text = T(chosen.Id == data.Equipped ? "equipped" : "equip");
        }

        Sprite Sprite(ContentId id) => art.Sprite(id.Value ?? "hero") ?? art.Sprite("hero");
        static string Name(ContentId id) => id.Value == null ? T("default") : GameLocalization.Text("wardrobe.name." + id.Value,
            GameLocalization.Text(id.Value));

        int BindBonuses(IReadOnlyDictionary<CombatStat, GameNumber> values, RectTransform parent,
            SkinBonusTile prefab, List<SkinBonusTile> pool)
        {
            bool combined = values.TryGetValue(CombatStat.MinDamage, out var min) &&
                values.TryGetValue(CombatStat.MaxDamage, out var max) && min == max;
            int count = 0;
            foreach (var entry in values.OrderBy(p => Order(p.Key)).ThenBy(p => p.Key))
            {
                if (combined && entry.Key == CombatStat.MaxDamage) continue;
                if (count == pool.Count) pool.Add(Instantiate(prefab, parent));
                var tile = pool[count++];
                var key = entry.Key;
                tile.gameObject.SetActive(true);
                tile.icon.sprite = BonusIcon(key);
                tile.icon.enabled = tile.icon.sprite != null;
                tile.icon.rectTransform.localScale = Vector3.one * BonusIconScale(key, prefab == totalPrefab);
                tile.title.text = T(combined && key == CombatStat.MinDamage ? "stat.damage" : "stat." + key);
                tile.value.text = entry.Value.ToBoundedDouble().ToString("+0.##%;-0.##%;0%", UiNumber.Culture(GameLocalization.Language));
            }
            for (int i = count; i < pool.Count; i++) pool[i].gameObject.SetActive(false);
            LayoutRebuilder.MarkLayoutForRebuild(parent);
            return count;
        }

        Sprite BonusIcon(CombatStat stat) => stat switch
        {
            CombatStat.MinDamage or CombatStat.MaxDamage => art.Sprite("wardrobe.damage"),
            CombatStat.MaxHp or CombatStat.RegenPerSecond => art.Sprite("wardrobe.heart"),
            CombatStat.ExperienceMultiplier => art.Sprite("wardrobe.exp"),
            CombatStat.Strength => art.Sprite("str"),
            CombatStat.Vitality => art.Sprite("vit"),
            CombatStat.Agility => art.Sprite("agi"),
            CombatStat.Dexterity => art.Sprite("dex"),
            _ => art.Sprite("wardrobe.stat")
        };

        static float BonusIconScale(CombatStat stat, bool total) => stat switch
        {
            CombatStat.MinDamage or CombatStat.MaxDamage => total ? .87f : .73f,
            CombatStat.MaxHp or CombatStat.RegenPerSecond => total ? .92f : .84f,
            CombatStat.ExperienceMultiplier => total ? 1.09f : 1.04f,
            _ => .86f
        };

        static int Order(CombatStat stat) => stat is CombatStat.MinDamage or CombatStat.MaxDamage ? 0
            : stat == CombatStat.MaxHp ? 1 : stat == CombatStat.ExperienceMultiplier ? 2 : 3;

        void LateUpdate()
        {
            if (Mathf.Abs(collection.viewport.rect.width - gridWidth) > .1f ||
                Mathf.Abs(totalsScroll.viewport.rect.width - bonusWidth) > .1f ||
                Mathf.Abs(detailsScroll.viewport.rect.height - detailsHeight) > .1f) Reflow();
            FitHero();
        }

        void Reflow()
        {
            gridWidth = collection.viewport.rect.width;
            bonusWidth = totalsScroll.viewport.rect.width;
            detailsHeight = detailsScroll.viewport.rect.height;
            if (gridWidth > 0)
            {
                float gutter = gridWidth * .018f;
                float width = (gridWidth - 2 * gutter) / 3;
                grid.cellSize = new Vector2(width, width * 560 / 512);
                grid.spacing = new Vector2(gutter, gutter * 1.10f);
            }
            foreach (var tile in totals)
                tile.GetComponent<LayoutElement>().preferredWidth = Mathf.Max(1, (bonusWidth - 16) / 3);
            float rowHeight = Mathf.Clamp((detailsHeight - 16) / 3, 38, 90);
            foreach (var tile in details) tile.GetComponent<LayoutElement>().preferredHeight = rowHeight;
        }

        void FitHero()
        {
            if (artwork.sprite == null || hall.rect.width <= 0) return;
            var size = artwork.sprite.rect.size;
            float cropHeight = ((RectTransform)hall.parent).rect.height;
            float visibleTop = (hall.rect.height + cropHeight) * .5f;
            float visibleBottom = (hall.rect.height - cropHeight) * .5f;
            float foot = Mathf.Max(hall.rect.height * .113f, visibleBottom + hall.rect.height * .06f);
            var rect = artwork.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.50f, foot / hall.rect.height);
            float height = Mathf.Min(hall.rect.height * .828f, visibleTop - foot - hall.rect.height * .022f);
            float scale = Mathf.Min(hall.rect.width * .92f / size.x, Mathf.Max(1, height) / size.y);
            var target = size * scale;
            if ((artwork.rectTransform.sizeDelta - target).sqrMagnitude > .01f)
                artwork.rectTransform.sizeDelta = target;
        }

        static string BonusKey(IReadOnlyDictionary<CombatStat, GameNumber> values) =>
            string.Join(",", values.OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value));

        public static string T(string key) => GameLocalization.Text("wardrobe." + key);
    }
}
