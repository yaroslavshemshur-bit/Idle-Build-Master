using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class SeasonEventWindow : MonoBehaviour, UnityEngine.EventSystems.ICancelHandler
    {
        public Button closeButton, startButton, previousButton, nextButton, otherSeason;
        public TMP_Text title, subtitle, description, countdownTitle, countdown, stage, progressTitle,
            progressValue, startText, footer, otherSeasonText;
        public ScrollRect rewards;
        public Image progressFill, rail, railFill;
        public SeasonMilestoneItem milestonePrefab;
        public RectTransform milestoneList;

        readonly List<SeasonMilestoneItem> items = new();
        IReadOnlyList<SeasonMilestone> milestones;
        const float VisibleRewardColumns = 5.28f;
        float step;
        bool hasStartAction;
        static SeasonEventWindow active;
        static int cancelFrame = -1;
        public static bool BlocksCancel => active != null || cancelFrame == Time.frameCount;

        public void Open(SeasonWindowData data, Action start, Action switchSeason = null)
        {
            startButton.onClick.RemoveAllListeners();
            otherSeason.onClick.RemoveAllListeners();
            hasStartAction = start != null;
            if (hasStartAction) startButton.onClick.AddListener(() => start());
            if (switchSeason != null) otherSeason.onClick.AddListener(() => switchSeason());
            otherSeason.gameObject.SetActive(switchSeason != null);
            gameObject.SetActive(true);
            startButton.gameObject.SetActive(true);
            rewards.StopMovement();
            Render(data, true);
            Canvas.ForceUpdateCanvases();
            Reflow();
            rewards.horizontalNormalizedPosition = 0;
            UpdateArrows();
        }

        void Awake()
        {
            closeButton.onClick.AddListener(Close);
            previousButton.onClick.AddListener(() => Scroll(-1));
            nextButton.onClick.AddListener(() => Scroll(1));
            rewards.onValueChanged.AddListener(_ => UpdateArrows());
        }

        void OnEnable() => active = this;
        void OnDisable() { if (active == this) active = null; }

        void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true) OnCancel(null);
        }

        public void OnCancel(UnityEngine.EventSystems.BaseEventData eventData)
        {
            cancelFrame = Time.frameCount;
            Close();
            eventData?.Use();
        }

        public void Close()
        {
            startButton.onClick.RemoveAllListeners();
            otherSeason.onClick.RemoveAllListeners();
            gameObject.SetActive(false);
        }

        public void Render(SeasonWindowData data, bool rebuild = false)
        {
            title.text = data.Title;
            subtitle.text = data.SeasonYear.HasValue ? $"{data.Subtitle} · {data.SeasonYear}" : data.Subtitle;
            description.text = data.Description;
            stage.text = data.Stage > 0
                ? string.Format(T("stage"), data.Stage, data.StageCount)
                : string.Format(T("route"), data.StageCount);
            countdownTitle.text = data.Remaining.HasValue ? T(data.Status == "upcoming" ? "opens" : "ends") : "";
            var countdownRect = countdown.rectTransform;
            countdownRect.anchorMin = new Vector2(data.Remaining.HasValue ? .659f : .227f, countdownRect.anchorMin.y);
            countdown.text = data.Remaining.HasValue ? FormatTime(data.Remaining.Value) : T(data.Status == "closedActive" ? "closed" : data.Status);
            progressTitle.text = T(data.CountsBattles ? "battles" : "progress");
            progressValue.text = $"{data.Depth} / {data.Goal}";
            startText.text = hasStartAction && data.Status == "open" ? T("start") : T(data.Status == "closedActive" ? "closed" : data.Status);
            footer.text = T(data.Status == "open" ? (hasStartAction ? "hint" : "entryInfo") : data.Status);
            otherSeasonText.text = T("switch");
            startButton.interactable = hasStartAction && data.Status == "open";
            Fill(progressFill.rectTransform, data.Goal > 0 ? (float)data.Depth / data.Goal : 0);

            if (rebuild || !ReferenceEquals(milestones, data.Milestones))
            {
                milestones = data.Milestones;
                for (int i = 0; i < milestones.Count; i++)
                {
                    if (i == items.Count) items.Add(Instantiate(milestonePrefab, milestoneList));
                    items[i].gameObject.SetActive(true);
                    items[i].Bind(milestones[i]);
                }
                for (int i = milestones.Count; i < items.Count; i++) items[i].gameObject.SetActive(false);
                step = 0;
                Reflow();
            }
        }

        void LateUpdate()
        {
            if (Mathf.Abs(step - rewards.viewport.rect.width / VisibleRewardColumns) > .05f) Reflow();
        }

        void Reflow()
        {
            if (milestones == null || rewards.viewport.rect.width <= 0) return;
            float position = rewards.horizontalNormalizedPosition;
            step = rewards.viewport.rect.width / VisibleRewardColumns;
            float width = 0;
            for (int i = 0; i < milestones.Count; i++)
            {
                float column = step * Mathf.Max(1, milestones[i].Rewards.Count);
                var item = (RectTransform)items[i].transform;
                item.anchoredPosition = new Vector2(width, 0);
                item.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, column);
                width += column;
            }
            rewards.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(width, rewards.viewport.rect.width));
            int lastProcessed = -1;
            for (int i = 0; i < milestones.Count && milestones[i].Processed; i++) lastProcessed = i;
            rail.gameObject.SetActive(milestones.Count > 1);
            if (milestones.Count > 1)
            {
                var first = (RectTransform)items[0].transform;
                var last = (RectTransform)items[milestones.Count - 1].transform;
                float start = first.rect.width / 2 - step * .34f;
                float end = last.anchoredPosition.x + last.rect.width / 2;
                SetRail(rail.rectTransform, start, end);
                railFill.gameObject.SetActive(lastProcessed >= 0);
                if (lastProcessed >= 0)
                {
                    var processed = (RectTransform)items[lastProcessed].transform;
                    SetRail(railFill.rectTransform, start, processed.anchoredPosition.x + processed.rect.width / 2);
                }
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(rewards.content);
            rewards.horizontalNormalizedPosition = Mathf.Clamp01(position);
            UpdateArrows();
        }

        static void SetRail(RectTransform rect, float start, float end)
        {
            rect.anchoredPosition = new Vector2(start, 0);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, end - start);
        }

        void Scroll(int direction)
        {
            float hidden = rewards.content.rect.width - rewards.viewport.rect.width;
            if (hidden <= 0) return;
            rewards.StopMovement();
            rewards.horizontalNormalizedPosition = Mathf.Clamp01(rewards.horizontalNormalizedPosition + direction * step * 2 / hidden);
        }

        void UpdateArrows()
        {
            bool overflowing = rewards.content.rect.width > rewards.viewport.rect.width + 1;
            previousButton.gameObject.SetActive(overflowing && rewards.horizontalNormalizedPosition > .005f);
            nextButton.gameObject.SetActive(overflowing && rewards.horizontalNormalizedPosition < .995f);
        }

        static void Fill(RectTransform rect, float fraction)
        {
            rect.gameObject.SetActive(fraction > 0);
            rect.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1);
        }

        internal static string FormatTime(TimeSpan left)
        {
            if (left.TotalDays >= 1) return string.Format(T("time.days"), (int)left.TotalDays, left.Hours);
            if (left.TotalHours >= 1) return string.Format(T("time.hours"), (int)left.TotalHours, left.Minutes);
            return string.Format(T("time.minutes"), Mathf.Max(1, Mathf.CeilToInt((float)left.TotalMinutes)));
        }

        public static string PowerRewardLabel(string name) =>
            $"{T("newPower")}\n<color=#81EAFF>{name}</color>";

        public static string T(string key) => GameLocalization.Text("season.window." + key);
    }

    public sealed class SeasonWindowData
    {
        public string Title, Subtitle, Description, Status;
        public TimeSpan? Remaining;
        public int? SeasonYear;
        public int Stage, StageCount, Depth, Goal;
        public bool CountsBattles;
        public IReadOnlyList<SeasonMilestone> Milestones;
    }

    public sealed class SeasonMilestone
    {
        public int Threshold;
        public bool Processed;
        public IReadOnlyList<SeasonRewardCardData> Rewards;
    }

    public sealed class SeasonRewardCardData
    {
        public string Label;
        public Sprite Icon;
        public bool Premium, Processed;
    }
}
