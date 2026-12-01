using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    internal sealed partial class PetsPopups
    {
        private void BuildIncubation()
        {
            int slot = route.Slot;
            ulong incubationId = route.Id;
            var shownNest = Account.Nest(slot);
            var tuning = Catalog.Incubation;
            heading.text = NestName(slot);
            var summary = Panel(body, inset, "Incubation progress", .015f, .65f, .985f, .99f);
            NestArt(summary, shownNest.Egg, .025f, .17f, .42f, .93f);
            Label(summary, EggName(shownNest.Egg), 43, .40f, .73f, .976f, .97f);
            Label(summary, T("До вылупления осталось", "Time until hatching"), CaptionText, .415f, .52f, .976f, .74f);
            var clockBox = Panel(summary, inset, "Countdown", .434f, .215f, .96f, .515f, new Color(.89f, .93f, .96f));
            Picture(clockBox, window.clockIcon, "Clock", .05f, .14f, .21f, .86f);
            var clock = Label(clockBox, "", 56, .225f, 0, .98f, 1, new Color(.14f, .25f, .38f));
            clock.textWrappingMode = TextWrappingModes.NoWrap;
            var progress = Progress(summary, .04f, .07f, .96f, .185f);
            var acceleration = Panel(body, inset, "Acceleration", .015f, .315f, .985f, .632f);
            Label(acceleration, T("Ускорение инкубации", "Speed up incubation"), SectionText, .028f, .765f, .975f, .985f, Ink, TextAlignmentOptions.MidlineLeft);
            var ad = Panel(acceleration, null, "Rewarded ad", .020f, .394f, .98f, .751f, WarmStripe);
            var skip = Panel(acceleration, null, "Complete now", .020f, .025f, .98f, .382f, Color.clear);
            Picture(ad, Skin("OfflineRewardB/RewardedVideo"), "Rewarded video", .025f, .15f, .154f, .85f);
            Picture(skip, window.lightningIcon, "Speed up", .025f, .13f, .154f, .87f);
            Label(ad, T("Сократить на ", "Reduce by ") + DurationLabel(TimeSpan.FromSeconds(tuning.AdSeconds)),
                BodyText, .162f, .46f, .647f, .995f, Ink, TextAlignmentOptions.MidlineLeft, true);
            var adsLeft = Label(ad, "", 32, .162f, .019f, .647f, .46f, Muted, TextAlignmentOptions.MidlineLeft, true);
            Label(skip, T("Завершить сейчас", "Complete now"), BodyText, .162f, .015f, .647f, .985f, Ink, TextAlignmentOptions.MidlineLeft, true);
            var adButton = Button(ad, blueButton, T("Реклама", "Watch ad"), .662f, .10f, .972f, .90f, () =>
            {
                var adInfo = adState?.Invoke(incubationId) ?? default;
                if (!ValidIncubation() || !adInfo.Available || adInfo.Busy || Account.Nest(slot).AdsUsed >= tuning.MaxAds) return;
                advertise?.Invoke(incubationId);
                tick?.Invoke();
            }, Color.white);
            adButton.text.fontSize = 39;
            var skipButton = Button(skip, gold, "", .662f, .10f, .972f, .90f, () =>
            {
                if (ValidIncubation() && Commit(PetAction.Skip, slot, incubationId)) Back();
            });
            GroupCrystalPrice(skipButton.button, skipButton.text);
            var local = Panel(body, inset, "Local upgrade", .015f, .058f, .985f, .297f);
            Label(local, T("Уровень инкубатора", "Incubator level"), 44, .025f, .68f, .78f, .98f, Ink, TextAlignmentOptions.MidlineLeft);
            var localLevel = Label(local, "", 44, .78f, .68f, .975f, .98f);
            var pips = Pips(local, .04f, .36f, .375f, .64f);
            var effect = Label(local, "", 35, .035f, .035f, .65f, .35f, Ink, TextAlignmentOptions.MidlineLeft, true);
            var upgrade = Button(local, blueButton, T("Улучшить", "Upgrade"), .668f, .12f, .971f, .53f,
                () => Upgrade(slot), Color.white);
            var badge = Picture((RectTransform)upgrade.button.transform, window.nests[slot].upgrade.image.sprite, "Affordable", .84f, .57f, 1.04f, 1.12f);
            upgrade.text.fontSize = 39;
            var maxLabel = Label(local, T("Макс. уровень", "Max level"), 37, .67f, .12f, .97f, .53f, Muted);

            tick = () =>
            {
                var nest = Account.Nest(slot);
                var remaining = window.NestTime(slot);
                var duration = PetScreenQuery.IncubationDuration(Catalog, Account, slot, nest.Egg);
                var availability = adState?.Invoke(incubationId) ?? default;
                clock.text = ClockLabel(remaining);
                Fill(progress, 1 - remaining.TotalSeconds / Math.Max(.001, duration.TotalSeconds));
                int left = Math.Max(0, tuning.MaxAds - nest.AdsUsed);
                adsLeft.text = T("Доступно: ", "Available: ") + left + "/" + tuning.MaxAds;
                adButton.button.interactable = left > 0 && availability.Available && !availability.Busy;
                adButton.text.color = adButton.button.interactable ? Color.white : Ink;
                adButton.text.text = availability.Busy ? T("Ожидание…", "Waiting…") : T("Реклама", "Watch ad");
                long price = PetScreenQuery.SkipPrice(Catalog, remaining);
                skipButton.button.interactable = remaining > TimeSpan.Zero && !availability.Busy && window.Crystals >= price;
                skipButton.text.text = UiNumber.Exact(price, GameLocalization.Language);
                skipButton.text.color = window.Crystals >= price ? Ink : ErrorColor;
                int total = tuning.LocalPrices.Count;
                localLevel.text = nest.UpgradeLevel + "/" + total;
                PaintPips(pips, nest.UpgradeLevel, false);
                effect.text = T("Сокращение времени: ", "Time reduction: ") + "<color=#217813>" + Reduction(nest.UpgradeLevel) + "</color>";
                bool max = nest.UpgradeLevel >= total;
                maxLabel.gameObject.SetActive(max);
                upgrade.button.gameObject.SetActive(!max);
                badge.gameObject.SetActive(!max && window.Crystals >= tuning.LocalPrices[nest.UpgradeLevel]);
                string adFailure = T("Награда за рекламу не подтверждена", "Ad reward not confirmed");
                if (availability.Error != null && feedback.text.Length == 0)
                    feedback.text = adFailure;
                else if (availability.Error == null && feedback.text == adFailure)
                    feedback.text = "";
            };
            tick();
        }

        private void BuildUpgrade()
        {
            int slot = route.Slot;
            heading.text = T("Улучшение инкубатора", "Incubator upgrade");
            NestArt(body, default, .26f, .707f, .74f, .995f);
            var plate = Panel(body, inset, "Incubator number", .25f, .612f, .75f, .703f);
            Label(plate, NestName(slot), 43, .02f, 0, .98f, 1);
            var levels = Panel(body, inset, "Level change", .09f, .504f, .91f, .603f);
            var level = Label(levels, "", 48, .02f, 0, .98f, 1);
            var pips = Pips(body, .26f, .42f, .74f, .505f);
            var effects = Panel(body, inset, "Upgrade effect", .026f, BodyY(FooterActionBottom + FooterActionHeight + 19), .974f, .407f);
            Label(effects, T("Сокращение времени инкубации", "Incubation time reduction"), 41, .025f, .70f, .975f, .98f);
            var change = Label(effects, "", 67, .025f, .225f, .975f, .70f);
            Label(effects, T("Действует на текущие и будущие инкубации", "Applies to current and future incubations"),
                34, .025f, .016f, .975f, .225f, Muted, prose: true);
            var buy = Footer("", () =>
            {
                if (Commit(PetAction.UpgradeNest, slot))
                {
                    feedback.text = "";
                    tick?.Invoke();
                }
            });
            buy.text.text = T("Улучшить", "Upgrade");
            var price = Label((RectTransform)buy.button.transform, "", ActionText, 0, 0, 1, 1);
            GroupCrystalPrice(buy.button, price, buy.text);
            var maximum = Label(body, T("Макс. уровень", "Max level"), 48, .15f, BodyY(FooterActionBottom),
                .85f, BodyY(FooterActionBottom + FooterActionHeight), Green);
            tick = () =>
            {
                int current = Account.Nest(slot).UpgradeLevel;
                int max = Catalog.Incubation.LocalPrices.Count;
                bool canUpgrade = current < max;
                level.text = T("Уровень ", "Level ") + current + (canUpgrade
                    ? " → <color=#217813>" + T("Уровень ", "Level ") + (current + 1) + "</color>"
                    : " / " + max);
                PaintPips(pips, current, canUpgrade);
                change.text = Reduction(current) + (canUpgrade ? " → <color=#217813>" + Reduction(current + 1) + "</color>" : "");
                buy.button.gameObject.SetActive(canUpgrade);
                maximum.gameObject.SetActive(!canUpgrade);
                if (!canUpgrade) return;
                int cost = Catalog.Incubation.LocalPrices[current];
                buy.button.interactable = window.Crystals >= cost;
                price.color = buy.button.interactable ? Ink : ErrorColor;
                price.text = UiNumber.Exact(cost, GameLocalization.Language);
            };
            tick();
        }

        private string NestName(int slot) => T("Инкубатор №", "Incubator #") + (slot + 1);
        private string Reduction(int level) => "−" + Number(Catalog.Incubation.LocalReductionBp * level / 100d) + "%";
        private static string DurationLabel(TimeSpan duration) =>
            duration.Ticks % TimeSpan.TicksPerHour == 0 && duration > TimeSpan.Zero
                ? Number(duration.TotalHours) + JoinUnits(T(" ч", " h")) : ClockLabel(duration);
        private static string ClockLabel(TimeSpan duration) =>
            Regex.Replace(PetsWindow.FormatTime(duration), @"(?<=\d) (?=(?:ч|м|с|h|m|s)\b)", "\u00a0");

        private void GroupCrystalPrice(Button button, TMP_Text price, TMP_Text action = null)
        {
            var row = Node("Centered crystal price", (RectTransform)button.transform, .04f, .055f, .96f, .945f);
            var flow = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            flow.spacing = 12;
            flow.childAlignment = TextAnchor.MiddleCenter;
            flow.childControlHeight = flow.childControlWidth = true;
            flow.childForceExpandHeight = true;
            flow.childForceExpandWidth = false;
            if (action)
            {
                action.rectTransform.SetParent(row, false);
                action.textWrappingMode = TextWrappingModes.NoWrap;
            }
            var crystal = Picture(row, window.shared.Sprite("crystal"), "Crystal", 0, 0, 1, 1);
            crystal.gameObject.AddComponent<LayoutElement>().preferredWidth = 47;
            price.rectTransform.SetParent(row, false);
            price.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private void NestArt(RectTransform parent, PetRarity egg, float x, float y, float right, float top)
        {
            var art = Node("Nest artwork", parent, x, y, right, top);
            var original = window.nests[0].art.Find("Nest base").GetComponent<Image>().sprite;
            Picture(art, original, "Nest", 0, 0, 1, .86f);
            if (egg == default) return;
            Picture(art, window.eggSprites[(int)egg - 1], "Egg", .28f, .26f, .72f, 1);
            var front = Node("Front rim mask", art, 0, 0, 1, .39f);
            front.gameObject.AddComponent<RectMask2D>();
            Picture(front, original, "Nest rim", 0, 0, 1, .86f / .39f);
        }

        private Image[] Pips(RectTransform parent, float x, float y, float right, float top)
        {
            var result = new Image[window.nests[0].pips.Length];
            float step = (right - x) / result.Length;
            for (int i = 0; i < result.Length; i++)
                result[i] = Picture(parent, window.emptyPip, "Level pip", x + i * step, y, x + (i + .64f) * step, top);
            return result;
        }

        private void PaintPips(Image[] images, int level, bool next)
        {
            for (int i = 0; i < images.Length; i++)
            {
                bool filled = i < level || next && i == level;
                images[i].sprite = filled ? window.filledPip : window.emptyPip;
                images[i].color = i < level ? Color.white : filled ? new Color(.9f,1,.34f,.72f) : Muted;
            }
        }

        private void BuildNursery()
        {
            heading.text = T("Развитие питомника", "Nursery progress");
            long lifetime = Account.LifetimeObtained;
            int level = Catalog.Nursery.Count(row => row.Lifetime <= lifetime);
            int max = Catalog.Nursery.Count;
            var summary = Panel(body, inset, "Nursery progress", .015f, .82f, .985f, .993f);
            Label(summary, T("Уровень ", "Level ") + level + " / " + max, 49, .03f, .63f, .968f, .98f, Ink, TextAlignmentOptions.MidlineLeft);
            var progress = Progress(summary, .033f, .29f, .97f, .59f);
            long start = level == 0 ? 0 : Catalog.Nursery[level - 1].Lifetime;
            long span = level == max ? 1 : Catalog.Nursery[level].Lifetime - start;
            Fill(progress, level == max ? 1 : (double)(lifetime - start) / span);
            Label(progress.parent as RectTransform, level == max ? T("Макс. уровень", "Max level") :
                (lifetime - start) + " / " + span, 41, .03f, 0, .97f, 1, Color.white);
            Label(summary, level == max ? T("Питомник достиг максимального уровня", "The nursery is at max level")
                : T("Получайте питомцев для повышения уровня", "Collect pets to increase your nursery level"),
                34, .015f, .012f, .985f, .29f, Muted, prose: true);
            void Tab(bool bonuses)
            {
                if (nurseryBonuses == bonuses) return;
                nurseryBonuses = bonuses;
                Render();
            }
            var rewardsTab = Button(body, nurseryBonuses ? inset : blueButton, T("Награды за уровни", "Level rewards"),
                .018f, .742f, .485f, .805f, () => Tab(false), nurseryBonuses ? Ink : Color.white);
            var bonusesTab = Button(body, nurseryBonuses ? blueButton : inset, T("Текущие бонусы", "Current bonuses"),
                .515f, .742f, .982f, .805f, () => Tab(true), nurseryBonuses ? Color.white : Ink);
            foreach (var label in new[] { rewardsTab.text, bonusesTab.text })
            {
                label.font = window.shared.bodyFont ?? window.shared.font;
                label.fontStyle = FontStyles.Bold;
                label.fontSize = 41;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                LowerWindowLayout.Bounds(label.rectTransform, .02f, 0, .98f, 1);
            }

            var content = Scroll(.025f, .726f, out var scroll);
            float y = 0;
            if (nurseryBonuses)
            {
                foreach (var group in Catalog.Nursery.Take(level).GroupBy(row => row.Category).OrderBy(group => group.Key))
                {
                    var title = Line(content, ref y, 66, inset);
                    string name = group.Key switch
                    {
                        PetNurseryCategory.Hero => T("Бонусы героя", "Hero bonuses"),
                        PetNurseryCategory.Pet => T("Бонусы питомцев", "Pet bonuses"),
                        _ => T("Бонусы добычи", "Loot bonuses")
                    };
                    Label(title, name, 43, .03f, 0, .97f, 1, Ink, TextAlignmentOptions.MidlineLeft);
                    int rowIndex = 0;
                    foreach (var bonus in group.GroupBy(row => row.Bonus.Stat))
                    {
                        var row = Line(content, ref y, 75);
                        if (rowIndex++ % 2 == 0) row.GetComponent<Image>().color = WarmStripe;
                        NurseryStat(row, bonus.Key, bonus.Sum(item => item.Bonus.BasisPoints), false);
                    }
                }
                if (level == 0)
                {
                    var row = Line(content, ref y, 100);
                    Label(row, T("Бонусы откроются на первом уровне", "Bonuses unlock at level one"), 43, 0, 0, 1, 1, Muted);
                }
            }
            else
            {
                var rowStarts = new List<float>(max);
                int next = Math.Min(level + 1, max);
                foreach (var reward in Catalog.Nursery)
                {
                    bool secondSlot = reward.Lifetime == Catalog.SecondPetLifetime;
                    bool upcoming = next == reward.Level && level < max;
                    rowStarts.Add(y);
                    var row = Line(content, ref y, secondSlot ? 183 : 96, inset);
                    if (upcoming) row.GetComponent<Image>().color = new Color(1, .91f, .63f);
                    var badge = Panel(row, inset, "Reward level", .022f, .14f, .133f, .86f, upcoming ? new Color(1,.86f,.49f) : null);
                    Label(badge, reward.Level.ToString(), 43, .01f, 0, .99f, 1);
                    var actual = Node("Reward bonus", row, .16f, secondSlot ? .44f : 0, .88f, 1);
                    NurseryStat(actual, reward.Bonus.Stat, reward.Bonus.BasisPoints, true);
                    if (secondSlot)
                    {
                        Picture(row, window.petBonusIcon, "Second pet", .18f, .05f, .248f, .47f);
                        Label(row, "+", 37, .23f, .02f, .278f, .33f, Green);
                        Label(row, T("Второй активный питомец", "Second active pet"), 38, .28f, .04f, .87f, .42f,
                            Ink, TextAlignmentOptions.MidlineLeft, true);
                    }
                    Picture(row, reward.Level <= level ? window.checkIcon : window.lockIcon, "Reward state", .895f, .19f, .98f, .81f);
                }
                content.sizeDelta = new Vector2(0, y);
                Canvas.ForceUpdateCanvases();
                float range = Mathf.Max(0, y - scroll.viewport.rect.height);
                float target = rowStarts[Mathf.Max(0, next - 2)];
                if (target > range)
                {
                    // Reserve only enough space after the last reward for an aligned initial view.
                    target = rowStarts.Find(startOfRow => startOfRow >= range);
                    y += target - range;
                    range = target;
                    content.sizeDelta = new Vector2(0, y);
                    Canvas.ForceUpdateCanvases();
                }
                scroll.verticalNormalizedPosition = range > 0 ? 1 - target / range : 1;
            }
            content.sizeDelta = new Vector2(0, y);
        }

        private void NurseryStat(RectTransform row, PetStat stat, int basisPoints, bool compact)
        {
            Picture(row, StatIcon(stat), "Bonus icon", .022f, .095f, compact ? .146f : .112f, .905f);
            float split = compact ? .700f : .795f;
            Label(row, StatName(stat), 39, compact ? .162f : .133f, .01f, split - .01f, .99f, Ink, TextAlignmentOptions.MidlineLeft, true);
            var value = Label(row, BonusValue(stat, basisPoints / 100d), 42, split, 0, .978f, 1,
                Green, TextAlignmentOptions.MidlineRight, true);
            value.fontStyle = FontStyles.Bold;
            value.textWrappingMode = TextWrappingModes.NoWrap;
        }
    }
}
