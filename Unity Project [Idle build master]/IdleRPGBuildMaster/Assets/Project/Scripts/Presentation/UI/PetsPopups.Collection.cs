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
    internal sealed partial class PetsPopups
    {
        private readonly List<ulong> selectedPets = new();
        private PetRarity selectedEgg;
        private bool nurseryBonuses;

        private void ResetSelection()
        {
            if (route.Page == Page.Exchange) selectedPets.Clear();
            if (route.Page is Page.Egg or Page.EggStock)
            {
                selectedEgg = default;
                for (int i = 1; i <= window.eggSprites.Length; i++)
                    if (Account.EggCount((PetRarity)i) > 0)
                    {
                        selectedEgg = (PetRarity)i;
                        break;
                    }
            }
            if (route.Page == Page.Nursery) nurseryBonuses = false;
        }

        private void BuildEggs()
        {
            bool stock = route.Page == Page.EggStock;
            if (stock && selectedEgg == default) selectedEgg = PetRarity.Common;
            heading.text = stock ? T("Запасы яиц", "Egg inventory") : T("Выбор яйца", "Choose an egg");
            Label(body, stock ? T("Свободные яйца", "Available eggs") : T("Выберите яйцо для инкубации", "Choose an egg to incubate"),
                SectionText, .03f, .83f, .97f, .98f);
            var details = Panel(body, inset, "Egg details", .02f, BodyY(FooterActionBottom + FooterActionHeight + 26), .98f, .495f);
            var name = Label(details, "", 46, .02f, .52f, .98f, .98f);
            var timeIcon = Picture(details, window.clockIcon, "Clock", .095f, .075f, .176f, .466f);
            var duration = Label(details, "", BodyText, .191f, .04f, .98f, .49f, Ink, TextAlignmentOptions.MidlineLeft);
            var start = stock ? Footer(T("Закрыть", "Close"), () => Back())
                : Footer(T("Начать инкубацию", "Start incubation"), () =>
                {
                    if (selectedEgg != default && Commit(PetAction.StartIncubation, route.Slot, egg: selectedEgg)) Back();
                });
            var rims = new Image[window.eggSprites.Length];
            var eggs = new Image[rims.Length];
            var buttons = new Button[rims.Length];
            var counts = new TMP_Text[rims.Length];
            float halfTileHeight = body.rect.width * .184f / Mathf.Max(1, body.rect.height) / 2;
            if (!eggCountMaterial)
            {
                eggCountMaterial = new Material(window.shared.font.material) { name = "Egg count outline" };
                eggCountMaterial.EnableKeyword("OUTLINE_ON");
                eggCountMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, .17f);
                eggCountMaterial.SetColor(ShaderUtilities.ID_OutlineColor, new Color(.12f,.07f,.08f));
            }
            for (int i = 0; i < rims.Length; i++)
            {
                int index = i;
                var rarity = (PetRarity)(i + 1);
                float x = .02f + i * .194f;
                var rim = Panel(body, softFrame, "Selection",
                    x, .69f - halfTileHeight, x + .184f, .69f + halfTileHeight);
                rims[i] = rim.GetComponent<Image>();
                rims[i].pixelsPerUnitMultiplier = 1.22f;
                rims[i].color = new Color(.08f,.43f,.94f);
                var choice = Button(rim, window.rarityTiles[i], "", .048f, .048f, .952f, .952f, () =>
                {
                    selectedEgg = (PetRarity)(index + 1);
                    tick?.Invoke();
                });
                choice.button.image.pixelsPerUnitMultiplier = 3;
                buttons[i] = choice.button;
                var tile = (RectTransform)choice.button.transform;
                eggs[i] = Picture(tile, window.eggSprites[i], EggName(rarity), .085f, .09f, .915f, .96f);
                counts[i] = Label(tile, "", 42, .045f, .028f, .95f, .40f, Color.white, TextAlignmentOptions.MidlineRight);
                counts[i].fontSharedMaterial = eggCountMaterial;
                counts[i].UpdateMeshPadding();
                counts[i].textWrappingMode = TextWrappingModes.NoWrap;
            }
            tick = () =>
            {
                for (int i = 0; i < rims.Length; i++)
                {
                    var rarity = (PetRarity)(i + 1);
                    long count = Account.EggCount(rarity);
                    buttons[i].interactable = stock || count > 0;
                    eggs[i].color = count > 0 ? Color.white : new Color(.59f,.53f,.46f,.78f);
                    counts[i].text = "×" + UiNumber.Exact(count, GameLocalization.Language);
                    rims[i].enabled = rarity == selectedEgg;
                }
                if (stock)
                {
                    name.text = EggName(selectedEgg);
                    LowerWindowLayout.Bounds(name.rectTransform, .02f, .05f, .98f, .98f);
                    timeIcon.enabled = false;
                    return;
                }
                var nest = Account.Nest(route.Slot);
                bool selected = selectedEgg != default && Account.EggCount(selectedEgg) > 0;
                start.button.interactable = nest.Unlocked && !nest.Occupied && selected;
                name.text = selected ? EggName(selectedEgg) : T("Нет доступных яиц", "No eggs available");
                LowerWindowLayout.Bounds(name.rectTransform, .02f, selected ? .52f : .05f, .98f, .98f);
                timeIcon.enabled = selected;
                duration.text = selected ? T("Время инкубации: ", "Incubation time: ") +
                    DurationLabel(PetScreenQuery.IncubationDuration(Catalog, Account, route.Slot, selectedEgg)) : "";
            };
            tick();
        }

        private sealed class ExchangeTile
        {
            internal Button Button;
            internal Image Portrait, Mark;
            internal TMP_Text Plus;
            internal ulong Id;
        }

        private ExchangeTile CreateExchangeTile(RectTransform parent, Action<ulong> click)
        {
            var tile = new ExchangeTile();
            var control = Button(parent, inset, "", 0, 0, 1, 1, () => click(tile.Id));
            tile.Button = control.button;
            var rect = (RectTransform)control.button.transform;
            tile.Portrait = Picture(rect, null, "Portrait", .09f, .07f, .91f, .93f);
            tile.Mark = Picture(rect, window.checkIcon, "Selected", .69f, .68f, .98f, .98f);
            tile.Plus = Label(rect, "+", 83, 0, 0, 1, 1, Muted);
            return tile;
        }

        private void ShowExchangeTile(ExchangeTile tile, ulong id, bool mark, bool enabled, bool slot)
        {
            tile.Id = id;
            bool present = Account.Instances.TryGetValue(id, out var pet);
            tile.Button.image.sprite = present ? window.rarityTiles[(int)Catalog.Pets[pet.DefinitionId].Rarity - 1] : surface;
            tile.Button.image.type = Image.Type.Sliced;
            tile.Button.image.pixelsPerUnitMultiplier = present ? 3 : 1.65f;
            var theme = tile.Button.colors;
            theme.normalColor = present ? Color.white : WarmSurface;
            theme.highlightedColor = theme.normalColor;
            theme.selectedColor = theme.normalColor;
            theme.disabledColor = present ? new Color(.60f,.57f,.54f) : WarmSurface;
            tile.Button.colors = theme;
            tile.Button.interactable = enabled;
            tile.Portrait.gameObject.SetActive(present);
            if (present) tile.Portrait.sprite = window.PetArt(pet.DefinitionId).Portrait;
            tile.Portrait.color = enabled ? Color.white : new Color(.64f,.60f,.56f,.72f);
            tile.Mark.gameObject.SetActive(mark);
            tile.Plus.gameObject.SetActive(slot && !present);
        }

        private void BuildExchange()
        {
            heading.text = T("Обмен питомцев", "Pet exchange");
            var description = Label(body, T("Обменяйте трёх питомцев одной редкости на яйцо следующей редкости",
                "Exchange three pets of the same rarity for an egg of the next rarity"), BodyText, .035f, .85f, .965f, .994f);
            var top = Panel(body, inset, "Exchange result", .015f, .549f, .985f, .844f);
            var resultEgg = Picture(top, window.eggSprites[0], "Result egg", .16f, .045f, .36f, .335f);
            var result = Label(top, "", 43, .38f, .025f, .97f, .35f, Ink, TextAlignmentOptions.MidlineLeft);
            var arrow = Picture(top, window.shared.Sprite("shop.icon_arrow"), "Result arrow", .452f, .323f, .548f, .542f);
            arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, -90);
            var band = Panel(body, blueButton, "Selection heading", .015f, .476f, .985f, .536f);
            Label(band, T("Выберите питомцев", "Choose pets"), BodyText, .030f, 0, .79f, 1, Color.white, TextAlignmentOptions.MidlineLeft);
            var count = Label(band, "", 43, .79f, 0, .966f, 1, Color.white, TextAlignmentOptions.MidlineRight);
            var empty = Label(body, T("Нет питомцев для обмена", "No pets available for exchange"), 38, .07f, .185f, .93f, .45f);
            var grid = Scroll(BodyY(FooterActionBottom + FooterActionHeight + 16), .461f, out var scroll);
            Canvas.ForceUpdateCanvases();
            float gap = 9;
            float tileSize = (scroll.viewport.rect.width - 4 * gap) / 5;
            float stride = tileSize + gap;
            var offered = new List<PetInstance>();
            var pool = new List<ExchangeTile>();
            IReadOnlyDictionary<ulong, PetInstance> previous = null;
            ulong first = ulong.MaxValue, second = ulong.MaxValue;
            var slots = new ExchangeTile[Catalog.ExchangeCount];
            var perform = Footer(T("Обменять", "Exchange"), () =>
            {
                if (selectedPets.Count != Catalog.ExchangeCount) return;
                var exchanged = Catalog.Pets[Account.Instances[selectedPets[0]].DefinitionId].Rarity;
                if (!Commit(PetAction.Exchange, ids: selectedPets.ToArray())) return;
                selectedPets.Clear();
                tick?.Invoke();
                feedback.color = Green;
                feedback.text = T("Получено: ", "Received: ") + EggName(ExchangeEgg(exchanged));
            });

            void SetSelection(ulong id)
            {
                if (id == 0) return;
                if (!selectedPets.Remove(id))
                {
                    if (selectedPets.Count == Catalog.ExchangeCount || !offered.Any(pet => pet.Id == id)) return;
                    if (selectedPets.Count != 0 && Catalog.Pets[Account.Instances[selectedPets[0]].DefinitionId].Rarity !=
                        Catalog.Pets[Account.Instances[id].DefinitionId].Rarity) return;
                    selectedPets.Add(id);
                }
                feedback.text = "";
                feedback.color = ErrorColor;
                tick?.Invoke();
            }

            for (int i = 0; i < slots.Length; i++)
            {
                float x = .15f + .263f * i;
                slots[i] = CreateExchangeTile(top, SetSelection);
                var rect = (RectTransform)slots[i].Button.transform;
                float halfSlotHeight = top.rect.width * .175f / Mathf.Max(1, top.rect.height) / 2;
                LowerWindowLayout.Bounds(rect, x, .745f - halfSlotHeight, x + .175f, .745f + halfSlotHeight);
            }

            void DrawGrid()
            {
                int firstRow = Mathf.Max(0, Mathf.FloorToInt(grid.anchoredPosition.y / Mathf.Max(1, stride)));
                int start = firstRow * 5;
                int visible = Mathf.Min(Mathf.Max(0, offered.Count - start),
                    (Mathf.CeilToInt(scroll.viewport.rect.height / Mathf.Max(1, stride)) + 2) * 5);
                var selectedRarity = selectedPets.Count == 0 ? default : Catalog.Pets[Account.Instances[selectedPets[0]].DefinitionId].Rarity;
                while (pool.Count < visible) pool.Add(CreateExchangeTile(grid, SetSelection));
                for (int i = 0; i < pool.Count; i++)
                {
                    var tile = pool[i];
                    tile.Button.gameObject.SetActive(i < visible);
                    if (i >= visible) continue;
                    int index = start + i;
                    var pet = offered[index];
                    bool picked = selectedPets.Contains(pet.Id);
                    bool canPick = selectedPets.Count < Catalog.ExchangeCount &&
                        (selectedRarity == default || Catalog.Pets[pet.DefinitionId].Rarity == selectedRarity);
                    var rect = (RectTransform)tile.Button.transform;
                    rect.pivot = rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
                    rect.anchoredPosition = new Vector2((index % 5) * stride, -(index / 5) * stride);
                    rect.sizeDelta = new Vector2(tileSize, tileSize);
                    ShowExchangeTile(tile, pet.Id, picked, picked || canPick, false);
                }
            }

            scroll.onValueChanged.AddListener(_ => DrawGrid());
            tick = () =>
            {
                if (!ReferenceEquals(previous, Account.Instances) || first != Account.EquippedAt(0) || second != Account.EquippedAt(1))
                {
                    previous = Account.Instances;
                    first = Account.EquippedAt(0);
                    second = Account.EquippedAt(1);
                    offered = previous.Values.Where(pet => pet.Id != first && pet.Id != second &&
                        Catalog.Pets[pet.DefinitionId].Rarity != PetRarity.Unique)
                        .OrderByDescending(pet => Catalog.Pets[pet.DefinitionId].Rarity)
                        .ThenByDescending(pet => pet.Id).ToList();
                    selectedPets.RemoveAll(id => !offered.Any(pet => pet.Id == id));
                    float height = Mathf.Max(scroll.viewport.rect.height, ((offered.Count + 4) / 5) * stride - gap);
                    grid.sizeDelta = new Vector2(0, height);
                    grid.anchoredPosition = new Vector2(0, Mathf.Clamp(grid.anchoredPosition.y, 0, height - scroll.viewport.rect.height));
                }
                count.text = selectedPets.Count + "/" + Catalog.ExchangeCount;
                bool picked = selectedPets.Count != 0;
                var source = picked ? Catalog.Pets[Account.Instances[selectedPets[0]].DefinitionId].Rarity : default;
                var outcome = picked ? ExchangeEgg(source) : default;
                description.text = source == PetRarity.Legendary
                    ? T("Три легендарных питомца дают легендарное яйцо", "Three Legendary pets yield a Legendary egg")
                    : T("Обменяйте трёх питомцев одной редкости на яйцо следующей редкости",
                        "Exchange three pets of the same rarity for an egg of the next rarity");
                resultEgg.sprite = window.eggSprites[picked ? (int)outcome - 1 : 0];
                resultEgg.color = picked ? Color.white : new Color(.44f,.38f,.32f,.52f);
                result.text = picked ? EggName(outcome) : T("Выберите питомцев", "Choose pets");
                for (int i = 0; i < slots.Length; i++)
                    ShowExchangeTile(slots[i], i < selectedPets.Count ? selectedPets[i] : 0, false, i < selectedPets.Count, true);
                empty.gameObject.SetActive(offered.Count == 0);
                perform.button.interactable = selectedPets.Count == Catalog.ExchangeCount;
                DrawGrid();
            };
            tick();
        }

        private static PetRarity ExchangeEgg(PetRarity rarity) => rarity == PetRarity.Legendary ? rarity : rarity + 1;
    }
}
