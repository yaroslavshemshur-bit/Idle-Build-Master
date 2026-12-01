using System;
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
        private void BuildIncubation()
        {
            int slot = route.Slot;
            ulong incubationId = route.Id;
            var shownNest = Account.Nest(slot);
            var tuning = Catalog.Incubation;
            heading.text = NestName(slot);
            var summary = Panel(body, inset, "Incubation progress", .015f, .65f, .985f, .99f);
            NestArt(summary, shownNest.Egg, .025f, .17f, .42f, .93f);
            var eggLabel = Panel(summary, inset, "Egg name", .43f, .735f, .97f, .94f);
            Label(eggLabel, EggName(shownNest.Egg), 35, .03f, 0, .97f, 1);
            Label(summary, T("До вылупления осталось", "Time until hatching"), 31, .43f, .51f, .97f, .73f);
            var clockBox = Panel(summary, blueButton, "Countdown", .47f, .245f, .94f, .50f);
            Picture(clockBox, window.clockIcon, "Clock", .05f, .14f, .23f, .86f);
            var clock = Label(clockBox, "", 37, .23f, 0, .98f, 1, Color.white);
            var progress = Progress(summary, .04f, .07f, .96f, .185f);
            var acceleration = Panel(body, inset, "Acceleration", .015f, .315f, .985f, .632f);
            Label(acceleration, T("Ускорение инкубации", "Speed up incubation"), 38, .025f, .744f, .975f, .98f, Ink, TextAlignmentOptions.MidlineLeft);
            var ad = Panel(acceleration, inset, "Rewarded ad", .018f, .379f, .982f, .738f);
            var skip = Panel(acceleration, inset, "Complete now", .018f, .025f, .982f, .365f, new Color(.98f,.96f,.93f));
            Picture(ad, Skin("OfflineRewardB/RewardedVideo"), "Rewarded video", .025f, .15f, .154f, .85f);
            Picture(skip, window.lightningIcon, "Speed up", .025f, .13f, .154f, .87f);
            Label(ad, T("Сократить на ", "Reduce by ") + DurationLabel(TimeSpan.FromSeconds(tuning.AdSeconds)),
                29, .171f, .48f, .655f, .985f, Ink, TextAlignmentOptions.MidlineLeft);
            var adsLeft = Label(ad, "", 27, .171f, .035f, .655f, .48f, Muted, TextAlignmentOptions.MidlineLeft);
            Label(skip, T("Завершить сейчас", "Complete now"), 30, .171f, .03f, .655f, .97f, Ink, TextAlignmentOptions.MidlineLeft);
            var adButton = Button(ad, blueButton, T("Реклама", "Watch ad"), .674f, .15f, .972f, .85f, () =>
            {
                var adInfo = adState?.Invoke(incubationId) ?? default;
                if (!ValidIncubation() || !adInfo.Available || adInfo.Busy || Account.Nest(slot).AdsUsed >= tuning.MaxAds) return;
                advertise?.Invoke(incubationId);
                tick?.Invoke();
            }, Color.white);
            var skipButton = Button(skip, gold, "", .674f, .15f, .972f, .85f, () =>
            {
                if (ValidIncubation() && Commit(PetAction.Skip, slot, incubationId)) Back();
            });
            Picture((RectTransform)skipButton.button.transform, window.shared.Sprite("crystal"), "Crystal", .06f, .10f, .29f, .90f);
            LowerWindowLayout.Bounds(skipButton.text.rectTransform, .31f, 0, .97f, 1);
            var local = Panel(body, inset, "Local upgrade", .015f, .058f, .985f, .297f);
            Label(local, T("Уровень инкубатора", "Incubator level"), 35, .025f, .68f, .78f, .98f, Ink, TextAlignmentOptions.MidlineLeft);
            var localLevel = Label(local, "", 32, .78f, .68f, .975f, .98f);
            var pips = Pips(local, .04f, .36f, .375f, .64f);
            var effect = Label(local, "", 28, .035f, .035f, .65f, .38f, Ink, TextAlignmentOptions.MidlineLeft);
            var upgrade = Button(local, blueButton, T("Улучшить", "Upgrade"), .668f, .12f, .971f, .53f,
                () => Upgrade(slot), Color.white);
            var badge = Picture((RectTransform)upgrade.button.transform, window.nests[slot].upgrade.image.sprite, "Affordable", .84f, .57f, 1.04f, 1.12f);
            var maxLabel = Label(local, T("Макс. уровень", "Max level"), 28, .67f, .12f, .97f, .53f, Muted);

            tick = () =>
            {
                var nest = Account.Nest(slot);
                var remaining = window.NestTime(slot);
                var duration = PetScreenQuery.IncubationDuration(Catalog, Account, slot, nest.Egg);
                var availability = adState?.Invoke(incubationId) ?? default;
                clock.text = PetsWindow.FormatTime(remaining);
                Fill(progress, 1 - remaining.TotalSeconds / Math.Max(.001, duration.TotalSeconds));
                int left = Math.Max(0, tuning.MaxAds - nest.AdsUsed);
                adsLeft.text = T("Доступно: ", "Available: ") + left + "/" + tuning.MaxAds;
                adButton.button.interactable = left > 0 && availability.Available && !availability.Busy;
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
            Label(plate, NestName(slot), 37, .02f, 0, .98f, 1);
            var levels = Panel(body, inset, "Level change", .12f, .51f, .88f, .601f);
            var level = Label(levels, "", 37, .02f, 0, .98f, 1);
            var pips = Pips(body, .26f, .42f, .74f, .505f);
            var effects = Panel(body, inset, "Upgrade effect", .026f, .193f, .974f, .407f);
            Label(effects, T("Сокращение времени инкубации", "Incubation time reduction"), 35, .025f, .61f, .975f, .975f);
            var change = Label(effects, "", 52, .025f, .28f, .975f, .65f);
            Label(effects, T("Действует на текущие и будущие инкубации", "Applies to current and future incubations"),
                28, .025f, .015f, .975f, .28f, Muted);
            var buy = Button(body, gold, "", .15f, .055f, .85f, .169f, () =>
            {
                if (Commit(PetAction.UpgradeNest, slot))
                {
                    feedback.text = "";
                    tick?.Invoke();
                }
            });
            var priceIcon = Picture((RectTransform)buy.button.transform, window.shared.Sprite("crystal"), "Crystal", .07f, .12f, .22f, .88f);
            LowerWindowLayout.Bounds(buy.text.rectTransform, .23f, .01f, .97f, .99f);
            var maximum = Label(body, T("Макс. уровень", "Max level"), 38, .15f, .055f, .85f, .169f, Green);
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
                buy.text.color = buy.button.interactable ? Ink : ErrorColor;
                buy.text.text = T("Улучшить", "Upgrade") + "   " + UiNumber.Exact(cost, GameLocalization.Language);
            };
            tick();
        }

        private string NestName(int slot) => T("Инкубатор №", "Incubator #") + (slot + 1);
        private string Reduction(int level) => "−" + Number(Catalog.Incubation.LocalReductionBp * level / 100d) + "%";
        private static string DurationLabel(TimeSpan duration) =>
            duration.Ticks % TimeSpan.TicksPerHour == 0 && duration > TimeSpan.Zero
                ? Number(duration.TotalHours) + T(" ч", " h") : PetsWindow.FormatTime(duration);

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
            Label(summary, T("Уровень ", "Level ") + level + " / " + max, 39, .03f, .63f, .968f, .98f, Ink, TextAlignmentOptions.MidlineLeft);
            var progress = Progress(summary, .033f, .29f, .97f, .59f);
            long start = level == 0 ? 0 : Catalog.Nursery[level - 1].Lifetime;
            long span = level == max ? 1 : Catalog.Nursery[level].Lifetime - start;
            Fill(progress, level == max ? 1 : (double)(lifetime - start) / span);
            Label(progress.parent as RectTransform, level == max ? T("Макс. уровень", "Max level") :
                (lifetime - start) + " / " + span, 31, .03f, 0, .97f, 1, Color.white);
            Label(summary, level == max ? T("Питомник достиг максимального уровня", "The nursery is at max level")
                : T("Получайте питомцев для повышения уровня", "Collect pets to increase your nursery level"),
                27, .015f, .012f, .985f, .29f, Muted);
            void Tab(bool bonuses)
            {
                if (nurseryBonuses == bonuses) return;
                nurseryBonuses = bonuses;
                Render();
            }
            Button(body, nurseryBonuses ? inset : blueButton, T("Награды за уровни", "Level rewards"),
                .018f, .742f, .485f, .805f, () => Tab(false), nurseryBonuses ? Ink : Color.white).text.fontSize = 31;
            Button(body, nurseryBonuses ? blueButton : inset, T("Текущие бонусы", "Current bonuses"),
                .515f, .742f, .982f, .805f, () => Tab(true), nurseryBonuses ? Color.white : Ink).text.fontSize = 31;

            var content = Scroll(.025f, .726f, out var scroll);
            float y = 0;
            if (nurseryBonuses)
            {
                foreach (var group in Catalog.Nursery.Take(level).GroupBy(row => row.Category).OrderBy(group => group.Key))
                {
                    var title = Line(content, ref y, 53, inset);
                    string name = group.Key switch
                    {
                        PetNurseryCategory.Hero => T("Бонусы героя", "Hero bonuses"),
                        PetNurseryCategory.Pet => T("Бонусы питомцев", "Pet bonuses"),
                        _ => T("Бонусы добычи", "Loot bonuses")
                    };
                    Label(title, name, 34, .03f, 0, .97f, 1, Ink, TextAlignmentOptions.MidlineLeft);
                    int rowIndex = 0;
                    foreach (var bonus in group.GroupBy(row => row.Bonus.Stat))
                    {
                        var row = Line(content, ref y, 59, inset);
                        if (rowIndex++ % 2 == 0) row.GetComponent<Image>().color = new Color(1,1,1,.63f);
                        NurseryStat(row, bonus.Key, bonus.Sum(item => item.Bonus.BasisPoints), false);
                    }
                }
                if (level == 0)
                {
                    var row = Line(content, ref y, 100);
                    Label(row, T("Бонусы откроются на первом уровне", "Bonuses unlock at level one"), 36, 0, 0, 1, 1, Muted);
                }
            }
            else
            {
                float target = 0;
                int next = Math.Min(level + 1, max);
                foreach (var reward in Catalog.Nursery)
                {
                    bool secondSlot = reward.Lifetime == Catalog.SecondPetLifetime;
                    bool upcoming = next == reward.Level && level < max;
                    if (next == reward.Level) target = y;
                    var row = Line(content, ref y, secondSlot ? 118 : 80, inset);
                    if (upcoming) row.GetComponent<Image>().color = new Color(1, .91f, .63f);
                    var badge = Panel(row, cream, "Reward level", .022f, .14f, .133f, .86f, upcoming ? new Color(1,.86f,.49f) : Color.white);
                    Label(badge, reward.Level.ToString(), 35, .01f, 0, .99f, 1);
                    var actual = Node("Reward bonus", row, .16f, secondSlot ? .51f : 0, .88f, 1);
                    NurseryStat(actual, reward.Bonus.Stat, reward.Bonus.BasisPoints, true);
                    if (secondSlot)
                    {
                        Picture(row, window.petBonusIcon, "Second pet", .18f, .05f, .248f, .47f);
                        Label(row, "+", 30, .23f, .02f, .278f, .33f, Green);
                        Label(row, T("Второй активный питомец", "Second active pet"), 29, .28f, .04f, .87f, .48f,
                            Ink, TextAlignmentOptions.MidlineLeft);
                    }
                    Picture(row, reward.Level <= level ? window.checkIcon : window.lockIcon, "Reward state", .901f, .23f, .978f, .77f);
                }
                content.sizeDelta = new Vector2(0, y);
                Canvas.ForceUpdateCanvases();
                float range = Mathf.Max(0, y - scroll.viewport.rect.height);
                scroll.verticalNormalizedPosition = range > 0 ? 1 - Mathf.Clamp01((target - 86) / range) : 1;
            }
            content.sizeDelta = new Vector2(0, y);
        }

        private void NurseryStat(RectTransform row, PetStat stat, int basisPoints, bool compact)
        {
            Picture(row, StatIcon(stat), "Bonus icon", .023f, .14f, compact ? .14f : .102f, .86f);
            Label(row, StatName(stat), 29, compact ? .165f : .127f, .01f, .745f, .99f, Ink, TextAlignmentOptions.MidlineLeft);
            Label(row, BonusValue(stat, basisPoints / 100d), 31, .748f, 0, .973f, 1, Green, TextAlignmentOptions.MidlineRight);
        }
    }
}
