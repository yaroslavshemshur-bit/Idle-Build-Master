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
            if (!Account.Instances.TryGetValue(route.Id, out var pet)) return (.70f, .48f);
            if (pet.AbilityId != default || pet.Traits.Count != 0) return (.70f, .77f);
            float ratio = overlay.rect.width / Mathf.Max(overlay.rect.height, 1);
            bool extra = route.Page == Page.Reward || Catalog.Pets[pet.DefinitionId].Bonuses.Count > 1;
            return (.70f, Mathf.Clamp((extra ? 1.00f : .90f) * ratio, .40f, .61f));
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
            bool compact = pet.AbilityId == default && instance.Traits.Count == 0;
            float contentBottom = compact ? .185f : .133f;
            var content = Scroll(contentBottom, .985f, out _);
            float y = 0;
            float artHeight = card.rect.width * .46f;
            var artPanel = Line(content, ref y, artHeight, inset);
            var color = RarityColors[(int)pet.Rarity - 1];
            artPanel.GetComponent<UnityEngine.UI.Image>().color = Color.Lerp(Color.white, color, .15f);
            if (reward)
            {
                var aura = Picture(artPanel, RewardGlow(), "Rarity glow", .09f, -.05f, .91f, 1.05f);
                aura.preserveAspect = false;
                aura.color = new Color(color.r, color.g, color.b, .65f);
            }
            Picture(artPanel, window.PetArt(instance.DefinitionId).World, "Full pet art", .04f, .045f, .96f, .955f);
            if (reward)
            {
                var petName = Line(content, ref y, 57);
                Label(petName, PetName(pet), 42, .04f, 0, .96f, 1);
            }
            var rarity = Line(content, ref y, 82);
            var badge = Panel(rarity, inset, "Rarity", .26f, .51f, .74f, .98f);
            Label(badge, Rarity(pet.Rarity), 31, .02f, 0, .98f, 1, color);
            Label(rarity, Specialization(pet.Specialization), 30, .04f, 0, .96f, .47f);
            if (reward)
            {
                var progress = Line(content, ref y, 54, inset);
                Label(progress, T("Прогресс питомника +1", "Nursery progress +1"), 29, .02f, 0, .98f, 1, Green);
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
                    var row = Line(content, ref y, 53 + 48 * list.Count, inset);
                    float titleArea = 53f / (53 + 48 * list.Count);
                    Label(row, Local(trait.NameKey, Humanize(id.Value)), 31, .035f, 1 - titleArea, .965f, 1,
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
                var measure = Label(content, description, 31, 0, 0, 1, 1);
                float h = Mathf.Max(180, measure.GetPreferredValues(description, card.rect.width * .66f, 10000).y + 125);
                UnityEngine.Object.Destroy(measure.gameObject);
                var region = Line(content, ref y, h, inset);
                Picture(region, AbilityIcon(ability), "Ability icon", .03f, .55f, .22f, .96f);
                Label(region, name, 36, .25f, 1 - 62 / h, .97f, .99f, Ink, TextAlignmentOptions.MidlineLeft);
                Label(region, description, 31, .25f, 54 / h, .97f, 1 - 64 / h, Ink, TextAlignmentOptions.TopLeft);
                Label(region, T("Перезарядка: ", "Cooldown: ") + cd, 30, .25f, 0, .97f, 52 / h, Ink, TextAlignmentOptions.MidlineLeft);
            }
            content.sizeDelta = new Vector2(0, y + 12);
            int equipped = EquippedSlot(instance.Id);
            var primary = Button(body, gold, reward ? T("Отлично!", "Great!") :
                equipped >= 0 ? T("Снять", "Unequip") : T("Экипировать", "Equip"),
                .13f, .051f, .87f, contentBottom - .012f, reward ? (Action)(() => Back()) : () => ChangeEquipment(instance.Id));
            primary.text.fontSize = 38;
        }

        private string AbilityDescription(PetAbilityDefinition ability)
        {
            string pattern = Local(ability.NameKey + ".description", "");
            if (pattern.Length == 0)
            {
                pattern = string.Join("\n", ability.Parameters.Select(p => Humanize(p.Key) + ": {" + p.Key + "}"));
                if (ability.DurationSeconds > 0) pattern += "\n" + T("Длительность: ", "Duration: ") + "{duration}";
            }
            return Regex.Replace(pattern, @"\{(\w+)\}", match =>
            {
                var key = match.Groups[1].Value;
                if (key == "duration") return Number(ability.DurationSeconds) + T(" сек.", " sec");
                if (!ability.Parameters.TryGetValue(key, out int basis)) return match.Value;
                bool bp = key.EndsWith("Bp", StringComparison.Ordinal);
                double divisor = bp ? 100 : 1;
                string unit = bp ? key == "criticalChanceBonusBp" ? T(" п.п.", " pp") : "%" : "";
                return Delta(basis / divisor, PetScreenQuery.AbilityParameter(Account, ability, key) / divisor, unit);
            });
        }

        private Sprite AbilityIcon(PetAbilityDefinition ability) =>
            Skin("PetsUI/Abilities/" + ability.Id.Value) ?? window.lightningIcon;

        private static string Delta(double basis, double effective, string suffix) =>
            Number(basis) + suffix + (Math.Abs(basis - effective) < .00001 ? "" :
                " → <color=#217813>" + Number(effective) + suffix + "</color>");

        private static RectTransform Line(RectTransform target, ref float y, float height, Sprite sprite = null)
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
            var row = Line(target, ref y, 49);
            Label(row, title, 35, .015f, 0, .985f, 1, Ink, TextAlignmentOptions.MidlineLeft);
        }

        private void DetailStat(RectTransform target, ref float y, PetBonus value, bool trait) =>
            StatContents(Line(target, ref y, 63, inset), value, trait);

        private void StatContents(RectTransform row, PetBonus value, bool trait)
        {
            Picture(row, StatIcon(value.Stat), "Stat icon", .025f, .15f, .103f, .85f);
            Label(row, StatName(value.Stat), 29, .125f, .015f, .54f, .985f, Ink, TextAlignmentOptions.MidlineLeft);
            double effective = PetScreenQuery.BonusPercent(Account, value, trait);
            string baseValue = BonusValue(value.Stat, value.BasisPoints / 100d);
            bool points = value.Stat is PetStat.CriticalChance or PetStat.CriticalDamage;
            string comparisonBase = points ? "+" + Number(value.BasisPoints / 100d) : baseValue;
            string result = Math.Abs(effective - value.BasisPoints / 100d) < .00001 ? baseValue :
                comparisonBase + " → <color=#217813>" + BonusValue(value.Stat, effective) + "</color>";
            var label = Label(row, result, 27, .54f, 0, .97f, 1, Ink, TextAlignmentOptions.MidlineRight);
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
            Label(body, T("Кого заменить?", "Which pet should be replaced?"), 38, .05f, .78f, .95f, .97f);
            int unlocked = Account.LifetimeObtained >= Catalog.SecondPetLifetime ? 2 : 1;
            for (int i = 0; i < unlocked; i++)
            {
                int slot = i;
                ulong oldId = Account.EquippedAt(i);
                float left = unlocked == 1 ? .25f : .02f + .50f * i;
                var option = Panel(body, inset, "Equipped slot", left, .075f, left + .46f, .77f);
                if (Account.Instances.TryGetValue(oldId, out var old))
                {
                    Picture(option, window.PetArt(old.DefinitionId).World, "Equipped pet", .08f, .33f, .92f, .96f);
                    Label(option, PetName(Catalog.Pets[old.DefinitionId]), 30, .04f, .23f, .96f, .37f);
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
