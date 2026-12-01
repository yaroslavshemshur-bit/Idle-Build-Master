using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class PetsWindow : MonoBehaviour
    {
        [Serializable] public sealed class NestView
        {
            public RectTransform art;
            public Image egg, mark, statusIcon, statusBackground;
            public TMP_Text status;
            public Button card, action, upgrade;
            public GameObject plus;
            public Image[] pips;
        }

        public RectTransform panel, shade, inputBlocker, header, progress, bonuses, meadow, collectionHeader, filters, inventory, incubators;
        public RectTransform bonusContent, gridContent;
        public Button close, exchange, information, lockedSlot;
        public TMP_Text title, level, progressText, bonusTitle, collectionTitle, count, exchangeText, empty;
        public TMP_Text lockedSlotLabel;
        public GameObject lockedSlotTip;
        public Image progressFill, exchangeIcon;
        public ScrollRect bonusScroll, inventoryScroll;
        public Button[] filterButtons;
        public Image[] activePets, lawnPets, slotLocks, pedestals;
        public NestView[] nests;
        public GameObject nestDialog;
        public Button nestDialogClose;
        public TMP_Text nestDialogTitle, nestDialogMessage;
        public Button[] nestDialogChoices;
        public TMP_Text[] nestDialogLabels;
        public Image[] nestDialogIcons;
        public GameObject tileTemplate, bonusTemplate;
        public Sprite[] rarityTiles, eggSprites;
        public Sprite selectedFilter, idleFilter, portraitFallback, worldFallback, lockIcon, clockIcon, checkIcon,
            busyStatus, readyStatus, lightningIcon, emptyPip, filledPip, exchangeEnabled, exchangeDisabled,
            petBonusIcon, equipmentDropIcon, equipmentRarityIcon;
        public HeroScreenCatalog shared;

        private readonly List<(Image Frame, Image Portrait, Image Active)> tiles = new();
        private readonly List<GameObject> bonusTiles = new();
        private readonly Dictionary<ContentId, (Sprite Portrait, Sprite World)> art = new();
        private readonly ulong[] lawn = new ulong[8];
        private readonly System.Random lawnRandom = new();
        private List<PetInstance> visible = new();
        private IReadOnlyDictionary<ulong, PetInstance> instances;
        private PetCatalog catalog;
        private PetAccountState data;
        private PetRarity rarity;
        private Action<int, ulong> claim;
        private Func<int, PetRarity, bool> incubate;
        private Func<int, bool> upgrade;
        private readonly TimeSpan[] nestTimes = new TimeSpan[3];
        private long crystals;
        private enum NestDialogMode { Egg, Incubation, Upgrade }
        private NestDialogMode dialogMode;
        private int dialogSlot;
        private ulong dialogIncubation;
        private bool dialogRejected;
        private float rowHeight, columnWidth, gap;
        private long lastLifetime = -1;
        private string language;
        private ulong previousFirst, previousSecond;
        private float layoutWidth, layoutHeight, layoutAspect;
        private static readonly Color Gray = new(.53f, .43f, .36f);
        private static readonly Color InactiveInk = new(.39f, .29f, .23f);

        public void Open(PetCatalog content, PetAccountState state, Action<int, ulong> claimReady,
            Func<int, PetRarity, bool> startIncubation = null, Func<int, bool> upgradeNest = null)
        {
            catalog = content;
            claim = claimReady;
            incubate = startIncubation;
            upgrade = upgradeNest;
            data = state;
            instances = null;
            lastLifetime = -1;
            rarity = default;
            Array.Clear(lawn, 0, lawn.Length);
            int seen = 0;
            foreach (var instance in state.Instances.Values)
            {
                if (instance.Id == state.EquippedAt(0) || instance.Id == state.EquippedAt(1)) continue;
                int slot = seen < lawn.Length ? seen : lawnRandom.Next(seen + 1);
                if (slot < lawn.Length) lawn[slot] = instance.Id;
                seen++;
            }
            gameObject.SetActive(true);
            CloseNestDialog();
            lockedSlotTip.SetActive(false);
            RedrawLabels();
            RebuildInventory();
            bonusScroll.StopMovement();
            bonusScroll.horizontalNormalizedPosition = 0;
        }

        private void Awake()
        {
            lockedSlot.onClick.AddListener(() => lockedSlotTip.SetActive(!lockedSlotTip.activeSelf));
            for (int i = 0; i < filterButtons.Length; i++)
            {
                var value = (PetRarity)i;
                filterButtons[i].onClick.AddListener(() => { rarity = value; RebuildInventory(); });
            }
            for (int i = 0; i < nests.Length; i++)
            {
                int slot = i;
                nests[i].card.onClick.AddListener(() => ActOnNest(slot));
                nests[i].action.onClick.AddListener(() => ActOnNest(slot));
                nests[i].upgrade.onClick.AddListener(() =>
                {
                    if (CanUpgrade(data.Nest(slot))) ShowNestDialog(slot, NestDialogMode.Upgrade);
                });
            }
            nestDialogClose.onClick.AddListener(() => CloseNestDialog());
            for (int i = 0; i < nestDialogChoices.Length; i++)
            {
                int choice = i;
                nestDialogChoices[i].onClick.AddListener(() => ConfirmNestChoice(choice));
            }
            inventoryScroll.onValueChanged.AddListener(_ => DrawTiles());
        }

        public void Refresh(PetAccountState state, Func<int, TimeSpan> remaining, long crystalBalance = 0)
        {
            data = state;
            crystals = crystalBalance;
            if (language != GameLocalization.Language) RedrawLabels();
            if (lastLifetime != state.LifetimeObtained)
            {
                lastLifetime = state.LifetimeObtained;
                SetNursery(state.LifetimeObtained);
            }
            bool equipmentChanged = previousFirst != state.EquippedAt(0) || previousSecond != state.EquippedAt(1);
            if (!ReferenceEquals(instances, state.Instances)) RebuildInventory(resetScroll: false);
            else if (equipmentChanged) DrawTiles();
            if (equipmentChanged) RefreshExchange();
            previousFirst = state.EquippedAt(0);
            previousSecond = state.EquippedAt(1);
            DrawMeadow(state);
            for (int i = 0; i < nests.Length; i++)
            {
                nestTimes[i] = remaining(i);
                DrawNest(i, state.Nest(i), nestTimes[i]);
            }
            if (nestDialog.activeSelf) RefreshNestDialog();
        }

        private void RedrawLabels()
        {
            language = GameLocalization.Language;
            title.text = T("Питомцы", "Pets");
            bonusTitle.text = T("Бонусы питомника", "Nursery bonuses");
            collectionTitle.text = T("Коллекция питомцев", "Pet collection");
            exchangeText.text = T("Обмен", "Exchange");
            int unlockLevel = catalog.Nursery.First(row => row.Lifetime >= catalog.SecondPetLifetime).Level;
            lockedSlotLabel.text = T($"{unlockLevel}-й уровень питомника", $"Nursery level {unlockLevel}");
            lastLifetime = -1;
            UpdateEmpty();
        }

        private void SetNursery(long lifetime)
        {
            int reached = 0;
            long previous = 0;
            var values = new Dictionary<PetStat, int>();
            foreach (var row in catalog.Nursery)
            {
                if (row.Lifetime > lifetime) break;
                reached = row.Level;
                previous = row.Lifetime;
                values.TryGetValue(row.Bonus.Stat, out int total);
                values[row.Bonus.Stat] = total + row.Bonus.BasisPoints;
            }
            level.text = T("Питомник ур. ", "Nursery Lv. ") + reached;
            bool max = reached == catalog.Nursery.Count;
            long needed = max ? 1 : catalog.Nursery[reached].Lifetime - previous;
            long current = max ? 1 : lifetime - previous;
            progressFill.enabled = current > 0;
            LowerWindowLayout.Bounds(progressFill.rectTransform, .003f, .045f, Mathf.Lerp(.003f, .997f, (float)current / needed), .955f);
            progressText.text = max ? T("Макс.", "Max") : current + " / " + needed;

            int index = 0;
            if (values.Count == 0)
                Bonus(index++, null, T("Бонусы откроются на 1-м уровне", "Bonuses unlock at level 1"));
            foreach (var bonus in values)
            {
                var style = BonusStyle(bonus.Key);
                string amount = (bonus.Value / 100m).ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);
                string suffix = bonus.Key is PetStat.CriticalChance or PetStat.CriticalDamage ? T(" п.п.", " pp") : "%";
                string sign = bonus.Key == PetStat.CooldownReduction ? "−" : "+";
                var icon = bonus.Key switch
                {
                    PetStat.EquipmentDrop => equipmentDropIcon,
                    PetStat.EquipmentRarity => equipmentRarityIcon,
                    PetStat.EggDrop => eggSprites[0],
                    PetStat.EggRarity => eggSprites[2],
                    PetStat.BaseAmplification => petBonusIcon,
                    PetStat.CooldownReduction => clockIcon,
                    _ => shared.Sprite(style.Icon)
                };
                Bonus(index++, icon, style.Label + " <color=#167C10>" + sign + amount + suffix + "</color>");
            }
            for (int i = index; i < bonusTiles.Count; i++) bonusTiles[i].SetActive(false);
        }

        private void Bonus(int index, Sprite icon, string label)
        {
            if (index == bonusTiles.Count) bonusTiles.Add(Instantiate(bonusTemplate, bonusContent));
            var tile = bonusTiles[index];
            tile.SetActive(true);
            var image = tile.transform.GetChild(0).GetComponent<Image>();
            image.sprite = icon;
            image.gameObject.SetActive(icon);
            image.rectTransform.anchorMin = new Vector2(0, .15f);
            image.rectTransform.anchorMax = new Vector2(0, .85f);
            image.rectTransform.offsetMin = new Vector2(12, 0);
            image.rectTransform.offsetMax = new Vector2(65, 0);
            var text = tile.transform.GetChild(1).GetComponent<TMP_Text>();
            text.text = label;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(icon ? 74 : 15, 4);
            text.rectTransform.offsetMax = new Vector2(-15, -4);
            tile.GetComponent<LayoutElement>().preferredWidth = Mathf.Max(155, Mathf.Ceil(text.GetPreferredValues(label).x) + (icon ? 99 : 40));
        }

        private void RebuildInventory(bool resetScroll = true)
        {
            if (data == null) return;
            instances = data.Instances;
            visible = instances.Values.Where(instance => rarity == default || catalog.Pets[instance.DefinitionId].Rarity == rarity)
                .OrderByDescending(pet => catalog.Pets[pet.DefinitionId].Rarity).ThenByDescending(pet => pet.Id).ToList();
            count.text = instances.Count.ToString();
            RefreshExchange();
            for (int i = 0; i < filterButtons.Length; i++)
                filterButtons[i].image.sprite = (int)rarity == i ? selectedFilter : idleFilter;
            UpdateEmpty();
            ResizeContent();
            if (resetScroll)
            {
                inventoryScroll.StopMovement();
                inventoryScroll.verticalNormalizedPosition = 1;
            }
            DrawTiles();
        }

        private void RefreshExchange()
        {
            ulong first = data.EquippedAt(0);
            ulong second = data.EquippedAt(1);
            bool available = instances.Values.Where(pet => pet.Id != first && pet.Id != second)
                .GroupBy(pet => catalog.Pets[pet.DefinitionId].Rarity)
                .Any(group => group.Key >= PetRarity.Common && group.Key <= PetRarity.Legendary &&
                    group.Take(catalog.ExchangeCount).Count() == catalog.ExchangeCount);
            exchange.interactable = available;
            exchange.image.sprite = available ? exchangeEnabled : exchangeDisabled;
            exchangeText.color = available ? Color.white : InactiveInk;
            exchangeIcon.color = available ? Color.white : new Color(.61f, .57f, .53f);
        }

        private void UpdateEmpty()
        {
            if (data == null) return;
            empty.gameObject.SetActive(visible.Count == 0);
            empty.text = rarity == default ? T("Питомцев пока нет", "No pets yet") : T("Нет питомцев этой редкости", "No pets of this rarity");
        }

        private void ResizeContent()
        {
            var size = gridContent.sizeDelta;
            int rows = (visible.Count + 4) / 5;
            size.y = Mathf.Max(inventoryScroll.viewport.rect.height, rows * (rowHeight + gap) - gap);
            gridContent.sizeDelta = size;
            var position = gridContent.anchoredPosition;
            position.y = Mathf.Clamp(position.y, 0, Mathf.Max(0, size.y - inventoryScroll.viewport.rect.height));
            gridContent.anchoredPosition = position;
        }

        private void DrawTiles()
        {
            if (data == null || rowHeight <= 0 || columnWidth <= 0) return;
            int firstRow = Mathf.Max(0, Mathf.FloorToInt(gridContent.anchoredPosition.y / (rowHeight + gap)));
            int capacity = (Mathf.CeilToInt(inventoryScroll.viewport.rect.height / (rowHeight + gap)) + 2) * 5;
            int needed = Mathf.Min(capacity, Mathf.Max(0, visible.Count - firstRow * 5));
            while (tiles.Count < needed)
            {
                var obj = Instantiate(tileTemplate, gridContent);
                tiles.Add((obj.GetComponent<Image>(), obj.transform.GetChild(0).GetComponent<Image>(),
                    obj.transform.GetChild(1).GetComponent<Image>()));
            }
            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                bool show = i < needed;
                tile.Frame.gameObject.SetActive(show);
                if (!show) continue;
                int index = firstRow * 5 + i;
                var pet = visible[index];
                Place(tile.Frame.rectTransform, (index % 5) * (columnWidth + gap), (index / 5) * (rowHeight + gap), columnWidth, rowHeight);
                tile.Frame.name = "Pet " + pet.Id;
                tile.Frame.sprite = rarityTiles[(int)catalog.Pets[pet.DefinitionId].Rarity - 1];
                tile.Portrait.sprite = Art(pet.DefinitionId).Portrait;
                tile.Active.gameObject.SetActive(pet.Id == data.EquippedAt(0) || pet.Id == data.EquippedAt(1));
            }
        }

        private void DrawMeadow(PetAccountState state)
        {
            bool secondLocked = state.LifetimeObtained < catalog.SecondPetLifetime;
            lockedSlot.gameObject.SetActive(secondLocked);
            if (!secondLocked) lockedSlotTip.SetActive(false);
            for (int i = 0; i < activePets.Length; i++)
            {
                SetPet(activePets[i], state.EquippedAt(i));
                slotLocks[i].gameObject.SetActive(i == 1 && secondLocked);
            }
            for (int i = 0; i < lawn.Length; i++)
                SetPet(lawnPets[i], lawn[i] == state.EquippedAt(0) || lawn[i] == state.EquippedAt(1) ? 0 : lawn[i]);
        }

        private void SetPet(Image image, ulong id)
        {
            bool present = data.Instances.TryGetValue(id, out var pet);
            image.gameObject.SetActive(present);
            if (present) image.sprite = Art(pet.DefinitionId).World;
        }

        private (Sprite Portrait, Sprite World) Art(ContentId species)
        {
            if (!art.TryGetValue(species, out var pair))
            {
                string folder = species.Value.StartsWith("pet_", StringComparison.Ordinal) ? species.Value.Substring(4) : species.Value;
                var sprites = Resources.LoadAll<Sprite>("PetsUI/Species/" + folder);
                pair = (sprites.FirstOrDefault(sprite => sprite.name.EndsWith("_Portrait", StringComparison.Ordinal)) ?? portraitFallback,
                    sprites.FirstOrDefault(sprite => sprite.name.EndsWith("_Sprite", StringComparison.Ordinal)) ?? worldFallback);
                art.Add(species, pair);
            }
            return pair;
        }

        private void DrawNest(int index, PetNest nest, TimeSpan remaining)
        {
            var view = nests[index];
            bool ready = nest.Occupied && remaining <= TimeSpan.Zero;
            view.egg.gameObject.SetActive(nest.Occupied);
            if (nest.Occupied) view.egg.sprite = eggSprites[(int)nest.Egg - 1];
            view.mark.gameObject.SetActive(!nest.Unlocked);
            view.mark.sprite = lockIcon;
            view.plus.SetActive(nest.Unlocked && !nest.Occupied);
            view.status.text = !nest.Unlocked && index > 0
                ? string.Format(GameLocalization.Text("pets.incubator.defeatBoss", "Defeat boss {0}"), catalog.NestBosses[index - 1])
                : !nest.Unlocked ? T("Закрыто", "Locked")
                : !nest.Occupied ? T("Выбрать", "Choose")
                : ready ? GameLocalization.Text("collections.claim", "Claim") : FormatTime(remaining);
            view.statusBackground.sprite = ready ? readyStatus : busyStatus;
            view.statusBackground.enabled = nest.Unlocked;
            view.statusBackground.pixelsPerUnitMultiplier = ready ? 7.3f : 2.4f;
            LowerWindowLayout.Bounds(view.status.rectTransform, nest.Occupied ? .215f : .035f, .01f, .965f, .99f);
            view.status.color = nest.Unlocked ? Color.white : InactiveInk;
            view.statusIcon.sprite = ready ? checkIcon : lightningIcon;
            view.statusIcon.gameObject.SetActive(nest.Occupied);
            view.card.interactable = view.action.interactable = nest.Unlocked;
            view.upgrade.gameObject.SetActive(CanUpgrade(nest));

            for (int i = 0; i < view.pips.Length; i++)
            {
                bool filled = i < nest.UpgradeLevel;
                view.pips[i].sprite = filled ? filledPip : emptyPip;
                view.pips[i].color = filled ? Color.white : Gray;
            }
        }

        private bool CanUpgrade(PetNest nest) => nest.Unlocked && nest.UpgradeLevel < catalog.Incubation.LocalPrices.Count &&
            crystals >= catalog.Incubation.LocalPrices[nest.UpgradeLevel];

        private void ActOnNest(int slot)
        {
            var nest = data.Nest(slot);
            if (!nest.Unlocked) return;
            if (!nest.Occupied) ShowNestDialog(slot, NestDialogMode.Egg);
            else if (nestTimes[slot] > TimeSpan.Zero) ShowNestDialog(slot, NestDialogMode.Incubation);
            else claim?.Invoke(slot, nest.IncubationId);
        }

        private void ShowNestDialog(int slot, NestDialogMode mode)
        {
            dialogSlot = slot;
            dialogMode = mode;
            dialogIncubation = data.Nest(slot).IncubationId;
            dialogRejected = false;
            nestDialog.SetActive(true);
            RefreshNestDialog();
        }

        internal bool CloseNestDialog()
        {
            if (!nestDialog.activeSelf) return false;
            nestDialog.SetActive(false);
            return true;
        }

        private void RefreshNestDialog()
        {
            var nest = data.Nest(dialogSlot);
            if (!nest.Unlocked || (dialogMode == NestDialogMode.Egg && nest.Occupied) ||
                (dialogMode == NestDialogMode.Incubation && nest.IncubationId != dialogIncubation) ||
                (dialogMode == NestDialogMode.Upgrade && nest.UpgradeLevel >= catalog.Incubation.LocalPrices.Count))
            {
                CloseNestDialog();
                return;
            }

            switch (dialogMode)
            {
                case NestDialogMode.Egg:
                    nestDialogTitle.text = T("Выбор яйца", "Choose an egg");
                    nestDialogMessage.text = dialogRejected ? T("Не удалось начать инкубацию", "Could not start incubation") : "";
                    for (int i = 0; i < eggSprites.Length; i++)
                    {
                        long count = data.EggCount((PetRarity)(i + 1));
                        SetNestChoice(i, UiNumber.Exact(count, language), eggSprites[i], count > 0);
                    }
                    break;
                case NestDialogMode.Incubation:
                    nestDialogTitle.text = T("Инкубация", "Incubation");
                    bool ready = nestTimes[dialogSlot] <= TimeSpan.Zero;
                    nestDialogMessage.text = ready ? T("Инкубация завершена", "Incubation complete") : FormatTime(nestTimes[dialogSlot]);
                    SetNestChoice(0, GameLocalization.Text("collections.claim", "Claim"), checkIcon, ready, ready);
                    break;
                case NestDialogMode.Upgrade:
                    nestDialogTitle.text = T("Улучшение гнезда", "Nest upgrade");
                    nestDialogMessage.text = dialogRejected ? T("Не удалось улучшить гнездо", "Could not upgrade the nest") :
                        T("Уровень ", "Level ") + nest.UpgradeLevel + " / " + catalog.Incubation.LocalPrices.Count;
                    int price = catalog.Incubation.LocalPrices[nest.UpgradeLevel];
                    SetNestChoice(0, T("Улучшить", "Upgrade") + " · " + UiNumber.Exact(price, language), shared.Sprite("crystal"), CanUpgrade(nest));
                    break;
            }
            if (dialogMode != NestDialogMode.Egg)
                for (int i = 1; i < nestDialogChoices.Length; i++) nestDialogChoices[i].gameObject.SetActive(false);
        }

        private void SetNestChoice(int index, string label, Sprite icon, bool enabled, bool visible = true)
        {
            var button = nestDialogChoices[index];
            button.gameObject.SetActive(visible);
            button.interactable = enabled;
            float left = .065f + index * .176f;
            bool multiple = dialogMode == NestDialogMode.Egg;
            LowerWindowLayout.Bounds((RectTransform)button.transform, multiple ? left : .28f,
                .11f, multiple ? left + .166f : .72f, .46f);
            nestDialogLabels[index].text = label;
            nestDialogIcons[index].sprite = icon;
        }

        private void ConfirmNestChoice(int choice)
        {
            if (!nestDialog.activeSelf || !nestDialogChoices[choice].isActiveAndEnabled || !nestDialogChoices[choice].interactable)
                return;
            if (dialogMode == NestDialogMode.Incubation)
            {
                claim?.Invoke(dialogSlot, dialogIncubation);
                return;
            }
            bool applied = dialogMode == NestDialogMode.Egg
                ? incubate?.Invoke(dialogSlot, (PetRarity)(choice + 1)) == true
                : upgrade?.Invoke(dialogSlot) == true;
            if (applied) CloseNestDialog();
            else
            {
                dialogRejected = true;
                RefreshNestDialog();
            }
        }


        private static string FormatTime(TimeSpan value)
        {
            var seconds = Math.Max(0, (long)Math.Ceiling(value.TotalSeconds));
            return seconds >= 3600 ? seconds / 3600 + T(" ч ", " h ") + (seconds / 60 % 60) + T(" м", " m") :
                seconds / 60 + T(" м ", " m ") + seconds % 60 + T(" с", " s");
        }

        public void Fit(float aspect)
        {
            float width = panel.rect.width;
            float height = panel.rect.height;
            if (width <= 0 || height <= 0) return;
            if (Mathf.Approximately(width, layoutWidth) && Mathf.Approximately(height, layoutHeight) &&
                Mathf.Approximately(aspect, layoutAspect)) return;
            (layoutWidth, layoutHeight, layoutAspect) = (width, height, aspect);
            float tall = Mathf.InverseLerp(16f / 9, 2622f / 1206, aspect);
            float verticalScale = Mathf.Min(1, height / (width * Mathf.Lerp(1.40f, 1.73f, tall)));
            float L(float compact, float longScreen) => Mathf.Lerp(compact, longScreen, tall) * width * verticalScale;
            Place(header, .029f * width, 0, .485f * width, L(.109f, .121f));
            Place((RectTransform)close.transform, width * (1 - Mathf.Lerp(.122f, .124f, tall)), L(.015f, .021f), .099f * width, L(.089f, .092f));
            Place(progress, .03f * width, L(.118f, .134f), .944f * width, L(.115f, .123f));
            Place(bonuses, .03f * width, L(.244f, .265f), .948f * width, L(.125f, .146f));
            Place(meadow, .019f * width, L(.389f, .430f), .962f * width, L(.202f, .275f));
            FitPedestals();
            Place(collectionHeader, .023f * width, L(.608f, .730f), .955f * width, L(.060f, .060f));
            Place(filters, .023f * width, L(.680f, .805f), .955f * width, L(.070f, .070f));
            float nestHeight = L(.250f, .250f);
            float nestTop = height - nestHeight - L(.032f, .036f);
            Place(incubators, .025f * width, nestTop, .95f * width, nestHeight);
            float gridTop = L(.770f, .900f);
            float gridHeight = nestTop - gridTop - L(.025f, .025f);
            Place(inventory, .026f * width, gridTop, .95f * width, gridHeight);
            gap = .008f * width;
            columnWidth = (inventoryScroll.viewport.rect.width - gap * 4) / 5;
            int rows = aspect >= 1.99f ? 3 : 2;
            float extraViewport = L(.292f, .295f) - nestHeight;
            rowHeight = (gridHeight - extraViewport - (rows - 1) * gap) / rows;
            ResizeContent();
            DrawTiles();
        }

        private void FitPedestals()
        {
            const float bottom = .075f;
            const float halfWidth = .115f;
            for (int i = 0; i < pedestals.Length; i++)
            {
                float x = i == 0 ? .35f : .65f;
                var pedestal = pedestals[i];
                var spriteSize = pedestal.sprite.rect.size;
                float height = Mathf.Min(.48f, 2 * halfWidth * meadow.rect.width / meadow.rect.height * spriteSize.y / spriteSize.x);
                float surface = bottom + .74f * height;
                LowerWindowLayout.Bounds(pedestal.rectTransform, x - halfWidth, bottom, x + halfWidth, bottom + height);
                LowerWindowLayout.Bounds(activePets[i].rectTransform, x - .092f, surface, x + .092f, Mathf.Min(.96f, surface + .55f));
                LowerWindowLayout.Bounds(slotLocks[i].rectTransform, x - .035f, surface, x + .035f, Mathf.Min(.96f, surface + .27f));
            }
        }

        private static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
        }

        internal static string T(string ru, string en) => GameLocalization.LegacyText(ru, en);

        private static (string Icon, string Label) BonusStyle(PetStat stat) => stat switch
        {
            PetStat.Strength => ("str", T("Сила", "Strength")),
            PetStat.Vitality => ("vit", T("Выносливость", "Vitality")),
            PetStat.Agility => ("agi", T("Ловкость", "Agility")),
            PetStat.Dexterity => ("dex", T("Точность рук", "Dexterity")),
            PetStat.MinDamage => ("derived.icon.Sword", T("Мин. урон", "Min damage")),
            PetStat.MaxDamage => ("derived.icon.Sword", T("Макс. урон", "Max damage")),
            PetStat.MaxHp => ("derived.icon.Heart", T("Здоровье", "Max HP")),
            PetStat.Block => ("derived.icon.Shield", T("Блок", "Block")),
            PetStat.Accuracy => ("derived.icon.Accuracy", T("Точность", "Accuracy")),
            PetStat.Evasion => ("derived.icon.Evasion", T("Уклонение", "Evasion")),
            PetStat.AttackSpeedRating => ("derived.icon.AttackSpeed", T("Рейтинг скорости", "Speed rating")),
            PetStat.Regeneration => ("derived.icon.Regen", T("Регенерация", "Regeneration")),
            PetStat.CriticalChance => ("derived.icon.Sword", T("Шанс крита", "Crit chance")),
            PetStat.CriticalDamage => ("derived.icon.Sword", T("Урон крита", "Crit damage")),
            PetStat.Experience => ("exp", T("Опыт", "EXP")),
            PetStat.EquipmentDrop => ("armor", T("Находка предметов", "Gear drop")),
            PetStat.EquipmentRarity => ("armor", T("Редкость предметов", "Gear rarity")),
            PetStat.EggDrop => ("collection", T("Находка яиц", "Egg drop")),
            PetStat.EggRarity => ("collection", T("Редкость яиц", "Egg rarity")),
            PetStat.BaseAmplification => ("collection", T("Бонусы питомцев", "Pet bonuses")),
            PetStat.TraitAmplification => ("wardrobe.stat", T("Сила черт", "Trait strength")),
            PetStat.AbilityAmplification => ("hud.lightning", T("Сила способностей", "Ability strength")),
            PetStat.CooldownReduction => ("hud.lightning", T("Перезарядка", "Cooldown")),
            _ => ("wardrobe.stat", stat.ToString())
        };
    }
}
