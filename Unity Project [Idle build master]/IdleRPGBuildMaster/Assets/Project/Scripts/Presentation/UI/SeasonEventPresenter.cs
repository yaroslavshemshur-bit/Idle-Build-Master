using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using TMPro;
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
        Button shortcut, standardShortcut;
        TMP_Text standardShortcutText;
        TMP_Text shortcutText;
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
        }

        void Update()
        {
            if (catalog == null || port == null) return;
            RefreshStandardShortcut();
            if (!hero.view.reset.gameObject.activeInHierarchy && !(window && window.isActiveAndEnabled)) return;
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
                bool inWindow = utc.HasValue && season.OpensUtc <= utc && utc < season.ClosesUtc;
                if (!season.CurrentRun && !season.Entry.Available && !inWindow &&
                    !(window && window.isActiveAndEnabled && selectedId == season.Entry.SeasonId)) continue;
                var theme = catalog.themes.FirstOrDefault(candidate => season.Entry.SeasonId.StartsWith(candidate.eventId + ".", StringComparison.Ordinal));
                if (theme != null) seasons.Add(new Season { Content = season, Theme = theme });
            }
            var defaultSeason = seasons.FirstOrDefault(x => x.Content.Entry.Available) ??
                seasons.FirstOrDefault(x => x.Content.CurrentRun) ?? seasons.FirstOrDefault();
            RefreshShortcut(defaultSeason);
            if (!window || !window.isActiveAndEnabled) return;
            var selected = seasons.FirstOrDefault(x => x.Content.Entry.SeasonId == selectedId);
            if (selected == null) { window.Close(); return; }
            UpdateData(selected, utc);
            window.Render(data);
            window.otherSeason.gameObject.SetActive(seasons.Count > 1);
        }

        void RefreshStandardShortcut()
        {
            var flow = hero.view.resetFlow;
            bool seasonalDestination = flow.isActiveAndEnabled && flow.Phase == ResetFlowPhase.Preparation &&
                flow.NextRulesetId != RunRulesetDefinition.StandardId;
            if (seasonalDestination && standardShortcut == null)
            {
                var option = flow.RunOptions.FirstOrDefault(x => x.SeasonId == null && x.Available);
                var theme = shortcutTheme ?? catalog.themes.FirstOrDefault();
                if (option == null || theme == null) return;
                standardShortcut = Instantiate(theme.entry, flow.heading);
                standardShortcutText = standardShortcut.GetComponentInChildren<TMP_Text>();
                standardShortcut.onClick.AddListener(() =>
                {
                    var standard = flow.RunOptions.FirstOrDefault(x => x.SeasonId == null && x.Available);
                    if (standard != null) flow.SelectNextRuleset(standard.RulesetId, standard.Revision);
                });
            }
            if (standardShortcut == null) return;
            standardShortcut.gameObject.SetActive(seasonalDestination);
            if (seasonalDestination) standardShortcutText.text = SeasonEventWindow.T("standard");
        }

        void RefreshShortcut(Season season)
        {
            if (season == null)
            {
                if (shortcut != null) shortcut.gameObject.SetActive(false);
                return;
            }
            if (shortcutTheme != season.Theme)
            {
                if (shortcut != null) Destroy(shortcut.gameObject);
                shortcutTheme = season.Theme;
                shortcut = Instantiate(season.Theme.entry, hero.view.reset.heading);
                shortcutText = shortcut.GetComponentInChildren<TMP_Text>();
                shortcut.onClick.AddListener(OpenDefault);
            }
            shortcutText.text = SeasonEventWindow.T("entry");
            shortcut.gameObject.SetActive(true);
        }

        void OpenDefault()
        {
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
                var safe = hero.view.GetComponentInChildren<SafeAreaRoot>(true);
                if (safe == null) safe = hero.view.GetComponentInParent<SafeAreaRoot>();
                if (safe == null) return;
                window = Instantiate(season.Theme.window, safe.transform);
                windowTheme = season.Theme;
            }
            selectedId = season.Content.Entry.SeasonId;
            lastDepth = -1;
            UpdateData(season, port.ConfirmedSeasonUtc);
            window.transform.SetAsLastSibling();
            EventSystem.current?.SetSelectedGameObject(null);
            window.Open(data, Prepare, Switch);
            window.otherSeason.gameObject.SetActive(seasons.Count > 1);
        }

        void Switch()
        {
            Refresh();
            int index = seasons.FindIndex(x => x.Content.Entry.SeasonId == selectedId);
            if (seasons.Count > 1) Open(seasons[(index + 1) % seasons.Count]);
        }

        void Prepare()
        {
            Refresh();
            var entry = seasons.FirstOrDefault(x => x.Content.Entry.SeasonId == selectedId)?.Content.Entry;
            var flow = hero.view.resetFlow;
            if (entry?.Available != true || flow == null || !flow.OpenPreparation()) return;
            if (flow.SelectNextRuleset(entry.RulesetId, entry.Revision)) window.Close();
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
                    StageCount = season.RouteStageIds.Count,
                    Depth = season.HighestOnlineDepth,
                    Goal = season.Rewards.Count == 0 ? 0 : season.Rewards.Max(x => x.RequiredDepth),
                    Milestones = season.Rewards.GroupBy(x => new { x.MilestoneId, x.RequiredDepth })
                        .OrderBy(x => x.Key.RequiredDepth).Select(group =>
                        {
                            var rewards = group.Select(reward => Card(theme, season, reward)).ToArray();
                            return new SeasonMilestone
                            {
                                Threshold = group.Key.RequiredDepth,
                                Processed = rewards.All(x => x.Processed),
                                Rewards = rewards
                            };
                        }).ToArray()
                };
            }
            data.Stage = season.CurrentStage;
            data.SeasonYear = seasons.Count > 1 ? season.OpensUtc?.Year : null;
            data.Status = season.Entry.Available ? "open" : season.Entry.Reason switch
            {
                "FirstResetRequired" => "first",
                "ConfirmedTimeUnavailable" => "timeUnavailable",
                _ => season.CurrentRun ? "closedActive" : "closed"
            };
            var until = season.ClosesUtc - utc;
            data.Remaining = until > TimeSpan.Zero && season.OpensUtc <= utc ? until : null;
        }

        static SeasonRewardCardData Card(SeasonEventPresentation theme, SeasonContentView season, SeasonRewardDefinition reward)
        {
            bool processed = season.ProcessedRewards.ContainsKey(SeasonProgressState.RewardKey(reward.MilestoneId, reward.RewardId));
            Sprite icon = reward.Kind == SeasonRewardKind.Crystals ? theme.crystals :
                theme.rewardArt.FirstOrDefault(x => x.contentId == reward.TargetId.Value)?.icon ?? theme.fallbackReward;
            return new SeasonRewardCardData
            {
                Label = reward.Kind switch
                {
                    SeasonRewardKind.Crystals => string.Format(SeasonEventWindow.T("crystals"), reward.Amount),
                    SeasonRewardKind.Power => SeasonEventWindow.PowerRewardLabel(GameLocalization.Text(reward.TargetId.Value)),
                    _ => GameLocalization.Text(reward.TargetId.Value)
                },
                Icon = icon,
                Premium = reward.Kind == SeasonRewardKind.Skin,
                Processed = processed
            };
        }
    }
}
