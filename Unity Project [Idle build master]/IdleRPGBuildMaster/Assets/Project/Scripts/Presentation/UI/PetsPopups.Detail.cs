using System;
using System.Linq;
using System.Text.RegularExpressions;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;

namespace IBM.Presentation.UI
{
    internal sealed partial class PetsPopups
    {
        private (float, float) DetailSize()
        {
            if (!Account.Instances.TryGetValue(route.Id, out var pet)) return (.75f, .48f);
            if (pet.AbilityId != default || pet.Traits.Count != 0) return (.75f, .78f);
            bool extra = route.Page == Page.Reward || Catalog.Pets[pet.DefinitionId].Bonuses.Count > 1;
            return (.75f, ContentHeight(extra ? 1242 : 940));
        }

        private void BuildDetail()
        {
            if (!Account.Instances.TryGetValue(route.Id, out var instance))
            {
                heading.text = T("Питомец", "Pet");
                feedback.text = T("Питомец больше недоступен", "Pet is no longer available");
                return;
            }
            var pet = Catalog.Pets[instance.DefinitionId];
            bool reward = route.Page == Page.Reward;
            heading.text = reward ? T("Новый питомец!", "New pet!") : PetName(pet);
            float contentBottom = BodyY(FooterActionBottom + FooterActionHeight + 16);
            var content = Scroll(contentBottom, .985f, out _);
            float y = 0;
            float artHeight = card.rect.width * .40f;
            var artPanel = Line(content, ref y, artHeight, softMask);
            var color = RarityColors[(int)pet.Rarity - 1];
            artPanel.GetComponent<UnityEngine.UI.Image>().color = WarmSurface;
            var rarityFrame = Panel(artPanel, softFrame, "Rarity frame", 0, 0, 1, 1, color);
            rarityFrame.GetComponent<UnityEngine.UI.Image>().pixelsPerUnitMultiplier = 1.65f;
            if (reward)
            {
                var aura = Picture(artPanel, RewardGlow(), "Rarity glow", .04f, .015f, .96f, .985f);
                aura.preserveAspect = false;
                aura.color = Color.Lerp(color, new Color(1f, .77f, .27f), pet.Rarity == PetRarity.Legendary ? .34f : 0);
                aura.color = new Color(aura.color.r, aura.color.g, aura.color.b, .86f);
            }
            Picture(artPanel, window.PetArt(instance.DefinitionId).World, "Full pet art", .04f, .045f, .96f, .955f);
            if (reward)
            {
                var petName = Line(content, ref y, 76);
                Label(petName, PetName(pet), 52, .035f, 0, .965f, 1);
            }
            var rarity = Line(content, ref y, 104);
            var badge = Panel(rarity, inset, "Rarity", .21f, .49f, .79f, .98f);
            Label(badge, Rarity(pet.Rarity), BodyText, .02f, 0, .98f, 1, color);
            Label(rarity, Specialization(pet.Specialization), 38, .04f, 0, .96f, .47f);
            if (reward)
            {
                var progress = Line(content, ref y, 63, inset);
                Picture(progress, window.petBonusIcon, "Nursery", .045f, .10f, .13f, .90f);
                Label(progress, T("Прогресс питомника +1", "Nursery progress +1"), 38, .13f, 0, .95f, 1, Green);
            }

            if (pet.Bonuses.Count > 0 || instance.HasOptionalBonus)
            {
                Section(content, ref y, T("Характеристики", "Stats"));
                foreach (var stat in pet.Bonuses) DetailStat(content, ref y, stat, false);
                if (instance.HasOptionalBonus && pet.OptionalBonus.HasValue)
                    DetailStat(content, ref y, pet.OptionalBonus.Value, false);
            }
            if (instance.Traits.Count > 0)
            {
                Section(content, ref y, T("Дополнительные свойства", "Traits"));
                foreach (var id in instance.Traits)
                {
                    var trait = Catalog.Traits[id];
                    var list = pet.Rarity == PetRarity.Epic ? trait.Epic : trait.Legendary;
                    var row = Line(content, ref y, 60 + 68 * list.Count, inset);
                    float titleArea = 60f / (60 + 68 * list.Count);
                    Label(row, Local(trait.NameKey, Humanize(id.Value)), BodyText, .035f, 1 - titleArea, .965f, 1,
                        Ink, TextAlignmentOptions.MidlineLeft);
                    for (int i = 0; i < list.Count; i++)
                    {
                        float bottom = (list.Count - i - 1) * (1 - titleArea) / list.Count;
                        var values = Node("Trait effect", row, .01f, bottom, .99f, bottom + (1 - titleArea) / list.Count);
                        StatContents(values, list[i], true);
                    }
                }
            }
            if (Catalog.Abilities.TryGetValue(instance.AbilityId, out var ability))
            {
                Section(content, ref y, T("Активная способность", "Active ability"));
                string description = AbilityDescription(ability);
                string cd = Delta(ability.CooldownSeconds, PetScreenQuery.CooldownSeconds(Account, ability), T(" сек.", " sec"));
                string name = Local(ability.NameKey, Humanize(ability.Id.Value));
                const float textWidth = .73f;
                var measure = Label(content, description, 39, 0, 0, 1, 1, prose: true);
                float width = content.rect.width * .98f * textWidth;
                float descriptionHeight = measure.GetPreferredValues(description, width, 10000).y + 12;
                measure.font = window.shared.font;
                measure.fontSize = 43;
                float titleHeight = Mathf.Max(67, measure.GetPreferredValues(name, width, 10000).y + 12);
                string cooldown = T("Перезарядка: ", "Cooldown: ") + cd;
                measure.fontSize = 36;
                float cooldownHeight = Mathf.Max(58, measure.GetPreferredValues(cooldown, width, 10000).y + 10);
                float h = titleHeight + descriptionHeight + cooldownHeight + 18;
                measure.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(measure.gameObject);
                var region = Line(content, ref y, h, inset);
                Picture(region, AbilityIcon(ability), "Ability icon", .024f, Mathf.Max(0, 1 - 144 / h), .209f, 1 - 12 / h);
                Label(region, name, 43, .235f, 1 - (titleHeight + 8) / h, .965f, 1 - 8 / h, Ink, TextAlignmentOptions.MidlineLeft);
                Label(region, description, 39, .235f, (cooldownHeight + 9) / h, .965f, 1 - (titleHeight + 8) / h, Ink, TextAlignmentOptions.TopLeft, true);
                Label(region, cooldown, 36, .235f, 9 / h, .965f, (cooldownHeight + 9) / h, Ink, TextAlignmentOptions.MidlineLeft);
            }
            content.sizeDelta = new Vector2(0, y + 12);
            int equipped = EquippedSlot(instance.Id);
            Footer(reward ? T("Отлично!", "Great!") :
                equipped >= 0 ? T("Снять", "Unequip") : T("Экипировать", "Equip"),
                reward ? (Action)(() => Back()) : () => ChangeEquipment(instance.Id));
        }

        private string AbilityDescription(PetAbilityDefinition ability)
        {
            string pattern = Local(ability.NameKey + ".description", "");
            if (pattern.Length == 0)
            {
                pattern = string.Join("\n", ability.Parameters.Select(p => Humanize(p.Key) + ": {" + p.Key + "}"));
                if (ability.DurationSeconds > 0) pattern += "\n" + T("Длительность: ", "Duration: ") + "{duration}";
            }
            return Regex.Replace(pattern, @"\{(\w+)\}([ \u00a0]+(?:сек\.|sec\.|HP\b|ОЗ\b))?", match =>
            {
                var key = match.Groups[1].Value;
                if (key == "duration") return Number(ability.DurationSeconds) + JoinUnits(T(" сек.", " sec"));
                if (!ability.Parameters.TryGetValue(key, out int basis)) return match.Value;
                bool bp = key.EndsWith("Bp", StringComparison.Ordinal);
                double divisor = bp ? 100 : 1;
                string unit = bp ? key == "criticalChanceBonusBp" ? T(" п.п.", " pp") : "%" : "";
                return Delta(basis / divisor, PetScreenQuery.AbilityParameter(Account, ability, key) / divisor, unit + match.Groups[2].Value);
            });
        }

        private Sprite AbilityIcon(PetAbilityDefinition ability) =>
            Skin("PetsUI/Abilities/" + ability.Id.Value) ?? window.lightningIcon;

        private static string Delta(double basis, double effective, string suffix)
        {
            string units = JoinUnits(suffix);
            return Number(basis) + units + (Math.Abs(basis - effective) < .00001 ? "" :
                " → <color=#217813>" + Number(effective) + units + "</color>");
        }

        private RectTransform Line(RectTransform target, ref float y, float height, Sprite sprite = null)
        {
            var row = Panel(target, sprite, "Row", .01f, 1, .99f, 1, sprite ? null : (Color?)Color.clear);
            row.pivot = new Vector2(.5f, 1);
            row.anchoredPosition = new Vector2(0, -y);
            row.sizeDelta = new Vector2(0, height);
            y += height + 7;
            return row;
        }

        private void Section(RectTransform target, ref float y, string title)
        {
            var row = Line(target, ref y, 65);
            Label(row, title, SectionText, .015f, 0, .985f, 1, Ink, TextAlignmentOptions.MidlineLeft);
        }

        private void DetailStat(RectTransform target, ref float y, PetBonus value, bool trait) =>
            StatContents(Line(target, ref y, 82, inset), value, trait);

        private void StatContents(RectTransform row, PetBonus value, bool trait)
        {
            Picture(row, StatIcon(value.Stat), "Stat icon", .025f, .10f, .114f, .90f);
            Label(row, StatName(value.Stat), 38, .133f, .015f, .469f, .985f, Ink, TextAlignmentOptions.MidlineLeft, true);
            double effective = PetScreenQuery.BonusPercent(Account, value, trait);
            string baseValue = BonusValue(value.Stat, value.BasisPoints / 100d);
            bool points = value.Stat is PetStat.CriticalChance or PetStat.CriticalDamage;
            string comparisonBase = points ? "+" + Number(value.BasisPoints / 100d) : baseValue;
            string result = Math.Abs(effective - value.BasisPoints / 100d) < .00001 ? baseValue :
                comparisonBase + " → <color=#217813>" + BonusValue(value.Stat, effective) + "</color>";
            var label = Label(row, result, 36, .469f, 0, .975f, 1, Ink, TextAlignmentOptions.MidlineRight);
            label.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private int EquippedSlot(ulong id) =>
            Account.EquippedAt(0) == id ? 0 : Account.EquippedAt(1) == id ? 1 : -1;

        private void ChangeEquipment(ulong id)
        {
            int active = EquippedSlot(id);
            if (active >= 0)
            {
                if (Commit(PetAction.Unequip, active, id)) Render();
                return;
            }

            bool second = Account.LifetimeObtained >= Catalog.SecondPetLifetime;
            int empty = Account.EquippedAt(0) == 0 ? 0 : second && Account.EquippedAt(1) == 0 ? 1 : -1;
            if (empty >= 0)
            {
                if (Commit(PetAction.Equip, empty, id)) Render();
            }
            else Open(new Route(Page.Replace, id: id));
        }

        private void BuildReplace()
        {
            heading.text = T("Выбор слота", "Choose a slot");
            Label(body, T("Кого заменить?", "Which pet should be replaced?"), 47, .05f, .85f, .95f, .98f);
            int unlocked = Account.LifetimeObtained >= Catalog.SecondPetLifetime ? 2 : 1;
            for (int i = 0; i < unlocked; i++)
            {
                int slot = i;
                ulong oldId = Account.EquippedAt(i);
                float left = unlocked == 1 ? .25f : .02f + .50f * i;
                var option = Panel(body, inset, "Equipped slot", left, .075f, left + .46f, .82f);
                Label(option, T("Слот ", "Slot ") + (slot + 1), 37, .05f, .865f, .95f, .985f, Muted);
                if (Account.Instances.TryGetValue(oldId, out var old))
                {
                    Picture(option, window.PetArt(old.DefinitionId).World, "Equipped pet", .08f, .37f, .92f, .86f);
                    Label(option, PetName(Catalog.Pets[old.DefinitionId]), 42, .035f, .225f, .965f, .385f);
                }
                Button(option, gold, T("Заменить", "Replace"), .05f, .04f, .95f, .225f, () =>
                {
                    if (Account.EquippedAt(slot) != oldId)
                    {
                        Render();
                        feedback.text = T("Питомец в слоте изменился", "The pet in this slot changed");
                        return;
                    }
                    if (Commit(PetAction.Equip, slot, route.Id)) Back();
                });
            }
        }
    }
}
