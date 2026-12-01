using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class SeasonEventPresenter : MonoBehaviour
    {
        sealed class Season
        {
            public SeasonContentView Content;
            public SeasonEventPresentation Theme;
        }

        readonly List<Season> seasons = new();
        HeroScreenPresenter hero;
        ISeasonContentPort port;
        SeasonEventPresentationCatalog catalog;
        Button shortcut;
        SeasonHudButton hudButton;
        bool hudHasSeason;
        SafeAreaRoot safeArea;
        SeasonEventPresentation shortcutTheme;
        SeasonEventWindow window;
        SeasonEventPresentation windowTheme;
        SeasonWindowData data;
        string selectedId;
        string language;
        int lastDepth = -1, lastProcessed = -1;
        float nextRefresh;

        internal void Initialize(HeroScreenPresenter presenter, ISeasonContentPort source)
        {
            hero = presenter;
            port = source;
            catalog = Resources.Load<SeasonEventPresentationCatalog>("SeasonEventPresentations");
            safeArea = hero.view.GetComponentInParent<SafeAreaRoot>() ?? hero.view.GetComponentInChildren<SafeAreaRoot>(true);
            var layout = hero.view.GetComponent<UnifiedCombatHeaderLayout>();
            hudButton = layout && layout.season ? layout.season.GetComponent<SeasonHudButton>() : null;
            if (hudButton) hudButton.button.onClick.AddListener(OpenDefault);
        }

        void Update()
        {
            if (catalog == null || port == null || safeArea == null) return;
            if (hudButton) hudButton.SetVisible(hudHasSeason && hero.SeasonEntryVisible);
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 1;
            Refresh();
        }

        void Refresh()
        {
            var utc = port.ConfirmedSeasonUtc;
            var content = port.ReadSeasonContent();
            seasons.Clear();
            foreach (var season in content)
            {
                bool upcomingOrOpen = !utc.HasValue || season.ClosesUtc > utc;
                if (!season.CurrentRun && !upcomingOrOpen &&
                    !(window && window.isActiveAndEnabled && selectedId == season.Entry.SeasonId)) continue;
                var theme = catalog.themes.FirstOrDefault(candidate => season.Entry.SeasonId.StartsWith(candidate.eventId + ".", StringComparison.Ordinal));
                if (theme != null) seasons.Add(new Season { Content = season, Theme = theme });
            }
            var defaultSeason = seasons.FirstOrDefault(x => x.Content.Entry.Available) ??
                seasons.FirstOrDefault(x => x.Content.CurrentRun) ?? seasons.FirstOrDefault();
            RefreshShortcut(defaultSeason, utc);
            if (!window || !window.isActiveAndEnabled) return;
            var selected = seasons.FirstOrDefault(x => x.Content.Entry.SeasonId == selectedId);
            if (selected == null) { window.Close(); return; }
            UpdateData(selected, utc);
            window.Render(data);
            window.otherSeason.gameObject.SetActive(seasons.Count > 1);
        }

        void RefreshShortcut(Season season, DateTime? utc)
        {
            if (hudButton)
            {
                var emblem = season?.Theme.hudEntryIcon;
                hudHasSeason = emblem;
                if (hudHasSeason)
                {
                    var content = season.Content;
                    var title = GameLocalization.Text("season.hud.title");
                    var timer = !utc.HasValue ? SeasonEventWindow.T("timeUnavailable")
                        : content.OpensUtc > utc ? SeasonEventWindow.T("opens") + "\n" + SeasonEventWindow.FormatTime(content.OpensUtc.Value - utc.Value)
                        : content.ClosesUtc > utc ? SeasonEventWindow.FormatTime(content.ClosesUtc.Value - utc.Value)
                        : SeasonEventWindow.T("closed");
                    hudButton.Render(emblem, title, timer, hero.SeasonEntryVisible);
                }
                else hudButton.SetVisible(false);
                return;
            }
            if (season?.Theme.hudEntryIcon == null)
            {
                if (shortcut != null) shortcut.gameObject.SetActive(false);
                return;
            }
            if (shortcutTheme != season.Theme)
            {
                if (shortcut != null) Destroy(shortcut.gameObject);
                shortcutTheme = season.Theme;
                var entry = new GameObject("Season Event Bells", typeof(RectTransform), typeof(Image), typeof(Button));
                var rect = (RectTransform)entry.transform;
                rect.SetParent(hero.view.transform, false);
                rect.anchorMin = new Vector2(.027f, .925f);
                rect.anchorMax = new Vector2(.168f, .976f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var icon = entry.GetComponent<Image>();
                icon.sprite = season.Theme.hudEntryIcon;
                icon.preserveAspect = true;
                shortcut = entry.GetComponent<Button>();
                shortcut.targetGraphic = icon;
                shortcut.onClick.AddListener(OpenDefault);
            }
            shortcut.gameObject.SetActive(hero.SeasonEntryVisible);
        }

        void OpenDefault()
        {
            if (!hero.SeasonEntryVisible || SkinWardrobeWindow.BlocksCancel) return;
            Refresh();
            var season = seasons.FirstOrDefault(x => x.Content.Entry.Available) ??
                seasons.FirstOrDefault(x => x.Content.CurrentRun) ?? seasons.FirstOrDefault();
            if (season != null) Open(season);
        }

        void Open(Season season)
        {
            if (windowTheme != season.Theme)
            {
                if (window != null) Destroy(window.gameObject);
                if (safeArea == null) return;
                window = Instantiate(season.Theme.window, safeArea.transform);
                windowTheme = season.Theme;
            }
            selectedId = season.Content.Entry.SeasonId;
            lastDepth = -1;
            UpdateData(season, port.ConfirmedSeasonUtc);
            window.transform.SetAsLastSibling();
            EventSystem.current?.SetSelectedGameObject(null);
            window.Open(data, OpenResetPreparation, Switch);
            window.otherSeason.gameObject.SetActive(seasons.Count > 1);
        }

        void OpenResetPreparation()
        {
            Refresh();
            var entry=seasons.FirstOrDefault(x=>x.Content.Entry.SeasonId==selectedId)?.Content.Entry;
            var flow=hero.view.resetFlow;
            if(window && window.isActiveAndEnabled && entry?.Available==true && flow)
                flow.OpenPreparation(entry,window.Close);
        }

        void Switch()
        {
            Refresh();
            int index = seasons.FindIndex(x => x.Content.Entry.SeasonId == selectedId);
            if (seasons.Count > 1) Open(seasons[(index + 1) % seasons.Count]);
        }

        void UpdateData(Season selected, DateTime? utc)
        {
            var season = selected.Content;
            var theme = selected.Theme;
            if (lastDepth != season.HighestOnlineDepth || lastProcessed != season.ProcessedRewards.Count ||
                language != GameLocalization.Language)
            {
                lastDepth = season.HighestOnlineDepth;
                lastProcessed = season.ProcessedRewards.Count;
                language = GameLocalization.Language;
                data = new SeasonWindowData
                {
                    Title = GameLocalization.Text(theme.localizationPrefix + "title"),
                    Subtitle = GameLocalization.Text(theme.localizationPrefix + "subtitle"),
                    Description = GameLocalization.Text(theme.localizationPrefix + "description"),
                    StageCount = season.LocationCount,
                    Depth = season.HighestOnlineDepth,
                    Goal = season.GoalDepth,
                    Milestones = BuildMilestones(theme, season, season.HighestOnlineDepth)
                };
            }
            data.Stage = season.CurrentStage;
            data.SeasonYear = seasons.Count > 1 ? season.OpensUtc?.Year : null;
            bool opensLater = utc.HasValue && season.OpensUtc > utc;
            bool closed = utc.HasValue && season.ClosesUtc <= utc;
            data.Status = !utc.HasValue ? "timeUnavailable" : opensLater ? "upcoming" : closed
                ? (season.CurrentRun ? "closedActive" : "closed")
                : season.Entry.Available ? "open" : season.Entry.Reason == "FirstResetRequired" ? "first" : "closed";
            data.Remaining = !utc.HasValue || closed ? null :
                opensLater ? season.OpensUtc - utc : season.ClosesUtc - utc;
        }

        public static IReadOnlyList<SeasonMilestone> BuildMilestones(SeasonEventPresentation theme,
            SeasonContentView season, int depth)
        {
            if (season.StageMilestones.Count > 0)
            {
                var byDepth = season.Rewards.ToLookup(reward => reward.RequiredDepth);
                return season.StageMilestones.Select(threshold => new SeasonMilestone
                {
                    Threshold = threshold,
                    Processed = depth >= threshold,
                    Rewards = byDepth[threshold].Select(reward => Card(theme, season, reward)).ToArray()
                }).ToArray();
            }

            return season.Rewards.GroupBy(reward => new { reward.MilestoneId, reward.RequiredDepth })
                .OrderBy(group => group.Key.RequiredDepth).Select(group =>
                {
                    var cards = group.Select(reward => Card(theme, season, reward)).ToArray();
                    return new SeasonMilestone
                    {
                        Threshold = group.Key.RequiredDepth,
                        Processed = cards.All(card => card.Processed),
                        Rewards = cards
                    };
                }).ToArray();
        }

        static SeasonRewardCardData Card(SeasonEventPresentation theme, SeasonContentView season, SeasonRewardDefinition reward)
        {
            bool processed = season.ProcessedRewards.ContainsKey(SeasonProgressState.RewardKey(reward.MilestoneId, reward.RewardId));
            Sprite icon = reward.Kind == SeasonRewardKind.Crystals ? theme.crystals :
                reward.Kind == SeasonRewardKind.Egg ? Resources.Load<Sprite>("PetsUI/Eggs/Egg_" + reward.TargetId.Value) :
                theme.rewardArt.FirstOrDefault(x => x.contentId == reward.TargetId.Value)?.icon ?? theme.fallbackReward;
            return new SeasonRewardCardData
            {
                Label = reward.Kind switch
                {
                    SeasonRewardKind.Crystals => string.Format(SeasonEventWindow.T("crystals"), reward.Amount),
                    SeasonRewardKind.Egg => PetsPopups.EggName(Enum.Parse<PetRarity>(reward.TargetId.Value)),
                    SeasonRewardKind.Power => SeasonEventWindow.PowerRewardLabel(GameLocalization.Text(reward.TargetId.Value)),
                    SeasonRewardKind.Skin => GameLocalization.Text("wardrobe.name." + reward.TargetId.Value,
                        GameLocalization.Text(reward.TargetId.Value)),
                    _ => GameLocalization.Text(reward.TargetId.Value)
                },
                Icon = icon,
                Premium = reward.Kind == SeasonRewardKind.Skin,
                Processed = processed
            };
        }
    }
}
