using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using UnityEngine;

namespace IBM.Presentation.UI
{
    public sealed partial class HeroScreenPresenter
    {
        enum Guide { None, Stats, Equipment, Power, Farm, Auto, Reset, Points, StrengthShop }

        GameRoot tutorialRoot;
        TutorialOverlay tutorialOverlay;
        Guide guide;
        bool guideScreenOpened, resetPreviewShown;
        string tutorialRun;
        readonly List<RectTransform> tutorialVisible = new List<RectTransform>();
        readonly List<RectTransform> tutorialInput = new List<RectTransform>();
        readonly List<RectTransform> tutorialCovered = new List<RectTransform>();

        internal void BindTutorial(GameRoot root)
        {
            UnbindTutorial();
            if (root?.Session == null || !root.Session.ReadTutorial().Has(TutorialProgress.Enabled)) return;
            tutorialRoot = root;
            tutorialOverlay = TutorialOverlay.Create(view, catalog);
            root.CombatPresented += TutorialCombatAdvanced;
            Refresh();
        }

        void UnbindTutorial()
        {
            if (tutorialRoot == null) return;
            tutorialRoot.CombatPresented -= TutorialCombatAdvanced;
            ChangeGuide(Guide.None);
            if (tutorialOverlay != null) Destroy(tutorialOverlay.gameObject);
            tutorialRoot = null;
            tutorialOverlay = null;
        }

        void TutorialCombatAdvanced(CombatTimelineResult result)
        {
            if (!isActiveAndEnabled || tutorialRoot == null || guide != Guide.None) return;
            var facts = tutorialRoot.Session.ReadTutorial();
            if (facts.Stats || facts.Equipment || facts.Power || facts.Farm || facts.Reset || facts.Points || facts.StrengthShop)
                Refresh();
        }

        void UpdateTutorial()
        {
            if (tutorialRoot == null || model == null) return;
            if (tutorialRoot.PersistenceRecoveryRequired)
            {
                ChangeGuide(Guide.None);
                return;
            }

            var facts = tutorialRoot.Session.ReadTutorial();
            if (tutorialRun != model.RunId)
            {
                tutorialRun = model.RunId;
                resetPreviewShown = false;
                ChangeGuide(Guide.None);
            }

            switch (guide)
            {
                case Guide.Stats when facts.Has(TutorialProgress.Stats):
                case Guide.Equipment when facts.Has(TutorialProgress.Equipment):
                case Guide.Power when facts.Has(TutorialProgress.Power):
                case Guide.Auto when facts.Has(TutorialProgress.Farm):
                case Guide.Points when facts.Has(TutorialProgress.Points):
                case Guide.StrengthShop when facts.Has(TutorialProgress.StrengthShop):
                    ChangeGuide(Guide.None);
                    break;
                case Guide.Farm when facts.ResumeFarm:
                    ChangeGuide(Guide.Auto);
                    break;
                case Guide.Farm when model.PowerOffer.Count > 0:
                    if (WorldOpen) CloseWorld();
                    ChangeGuide(Guide.None);
                    break;
                case Guide.Reset when resetPreviewShown && view.resetFlow.Phase == ResetFlowPhase.Closed:
                    if (tutorialRoot.AcknowledgeTutorial(TutorialProgress.Reset).Status == CommandStatus.Applied)
                        ChangeGuide(Guide.None);
                    return;
            }

            if (guide != Guide.None)
            {
                UpdateTutorialPause();
                return;
            }
            if (InputBusy() || view.resetFlow?.Phase == ResetFlowPhase.Result) return;

            if (facts.StrengthShop && shop != null)
                ChangeGuide(Guide.StrengthShop);
            else if (facts.ResumeFarm)
            {
                ChangeGuide(Guide.Auto);
                ShowPanel(GameplayPanel.Hero);
            }
            else if (facts.Stats && view.purchases != null &&
                (mode == 1 ? model : tutorialRoot.Session.ReadHeroHud(tutorialRoot.Balance, 1)).Purchases.Any(p => p.Affordable))
            {
                mode = 1;
                model = tutorialRoot.Session.ReadHeroHud(tutorialRoot.Balance, mode);
                ChangeGuide(Guide.Stats);
                ShowPanel(GameplayPanel.Hero);
                var scroll = view.panel.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
                if (scroll != null) scroll.verticalNormalizedPosition = 1;
            }
            else if (facts.Power && view.powerChoice != null)
                ChangeGuide(Guide.Power);
            else if (model.PowerOffer.Count > 0) return;
            else if (facts.Equipment && view.equipmentSwap != null)
                ChangeGuide(Guide.Equipment);
            else if (facts.Farm && view.world != null)
                ChangeGuide(Guide.Farm);
            else if (facts.Reset && view.resetFlow != null && view.reset?.Snapshot?.CanReset == true)
                ChangeGuide(Guide.Reset);
            else if (facts.Points && view.reset != null)
                ChangeGuide(Guide.Points);
            UpdateTutorialPause();
        }

        void ChangeGuide(Guide next)
        {
            if (guide == next) return;
            if (next != Guide.None) CloseTutorialObstructions();
            if (guide == Guide.StrengthShop || next == Guide.StrengthShop)
                shop?.SetConfirmationBackdropVisible(next != Guide.StrengthShop);
            guide = next;
            guideScreenOpened = false;
            view.GetComponent<CombatBoostView>()?.SetTutorialActive(next != Guide.None);
            tutorialRoot.TutorialFarmRoute = next == Guide.Farm;
            UpdateTutorialPause();
            if (next == Guide.None)
            {
                tutorialOverlay?.Hide();
                tutorialRoot.NotifyTutorialCard(null);
            }
        }

        void CloseTutorialObstructions()
        {
            if (view.resetFlow?.Phase == ResetFlowPhase.Preparation || view.resetFlow?.Phase == ResetFlowPhase.Confirmation)
                view.resetFlow.Back();
            if (WorldOpen) CloseWorld();
            CloseEquipmentInspection();
            powerInfoId = null;
            SetPowerInfo(false);
            view.dialog.SetActive(false);
            settingsOpen = false;
            if (view.settings?.gameObject.activeSelf == true) view.settings.Close();
            shop?.CloseOverlays();
            view.GetComponent<CombatBoostView>()?.Close();
            view.GetComponent<DeveloperPopup>()?.Close();
            view.GetComponent<RewardsPanel>()?.Close();
        }

        void OpenTutorialScreenFromTab(GameplayPanel panel)
        {
            switch (guide)
            {
                case Guide.Equipment when panel == GameplayPanel.Equipment:
                case Guide.Power when panel == GameplayPanel.Powers:
                case Guide.StrengthShop when panel == GameplayPanel.Shop:
                case Guide.Reset when panel == GameplayPanel.Reset:
                case Guide.Points when panel == GameplayPanel.Reset:
                    guideScreenOpened = true;
                    break;
            }
        }

        void UpdateTutorialPause()
        {
            if (tutorialRoot == null) return;
            bool preparation = guide == Guide.Reset && view.resetFlow?.Phase == ResetFlowPhase.Preparation;
            if (preparation) resetPreviewShown = true;
            tutorialRoot.TutorialCombatPaused = guide == Guide.Stats || guide == Guide.Equipment || preparation;
        }

        void OpenTutorialStages()
        {
            if (guide != Guide.Farm) return;
            var first = tutorialRoot.Content.Stages[tutorialRoot.Content.StartingStageId];
            view.world.OpenLocation(first.LocationId.Value);
            view.world.stagesScroll.verticalNormalizedPosition = 1;
            view.world.detailsScroll.verticalNormalizedPosition = 1;
        }

        PowerChoiceCardView TutorialPowerCard() =>
            view.powerChoice.cards.FirstOrDefault(card => card.Data?.Id == GameSession.TutorialPower.Value);

        void RevealTutorialPower()
        {
            var card = TutorialPowerCard();
            if (card == null) return;
            view.powerChoice.Reflow();
            Canvas.ForceUpdateCanvases();
            var scroll = view.powerChoice.scroll;
            var content = scroll.content;
            var bounds = (RectTransform)card.transform;
            var top = content.InverseTransformPoint(bounds.TransformPoint(new Vector2(0, bounds.rect.yMax))).y;
            float overflow = content.rect.height - scroll.viewport.rect.height;
            if (overflow > 0) scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((content.rect.yMax - top) / overflow);
        }

        void AcknowledgePointsTutorial()
        {
            var result = tutorialRoot.AcknowledgeTutorial(TutorialProgress.Points);
            Result(result);
        }

        void RenderTutorial()
        {
            if (tutorialOverlay == null) return;
            if (guide == Guide.None || view.dialog.activeSelf)
            {
                tutorialOverlay.Hide();
                tutorialRoot.NotifyTutorialCard(null);
                return;
            }
            tutorialVisible.Clear();
            tutorialInput.Clear();
            tutorialCovered.Clear();
            string key;
            bool bottom = false, overPanel = false, acknowledge = false;
            switch (guide)
            {
                case Guide.Stats:
                    key = "stats";
                    RevealArena();
                    Reveal(view.purchases[0].GetComponentInParent<UnityEngine.UI.ScrollRect>()?.content.Find("PurchasePanel") as RectTransform);
                    foreach (var purchase in view.purchases) Allow(purchase);
                    foreach (var info in view.statInfo) Allow(info);
                    break;
                case Guide.Equipment:
                    RevealArena();
                    if (guideScreenOpened && view.equipmentSwap.gameObject.activeSelf)
                    {
                        key = "equipment.decision";
                        Reveal((RectTransform)view.equipmentSwap.transform);
                        Cover(view.equipmentSwap.equipment);
                        Allow(view.equipmentSwap.equip);
                        Allow(view.equipmentSwap.sell);
                        Allow(view.equipmentSwap.currentCard.inspect);
                        Allow(view.equipmentSwap.newCard.inspect);
                    }
                    else
                    {
                        key = "equipment";
                        Target(view.tabs[(int)GameplayPanel.Equipment]);
                    }
                    break;
                case Guide.Power:
                    if (!guideScreenOpened || !choiceDialog || !view.powerChoice.gameObject.activeSelf)
                    {
                        key = "power.open";
                        Target(view.tabs[(int)GameplayPanel.Powers]);
                        break;
                    }
                    var card = TutorialPowerCard();
                    if (view.powerChoice.SelectedId == GameSession.TutorialPower.Value)
                    {
                        key = "power.confirm";
                        if (card != null) Reveal((RectTransform)card.transform);
                        Target(view.powerChoice.confirm);
                    }
                    else
                    {
                        key = "power";
                        if (card != null) { Reveal((RectTransform)card.transform); Allow(card.button); }
                    }
                    break;
                case Guide.Farm:
                    if (!WorldOpen)
                    {
                        key = "farm";
                        Target(view.locationButton);
                        Allow(view.stageButton);
                    }
                    else
                    {
                        bottom = true;
                        string first = tutorialRoot.Content.StartingStageId.Value;
                        if (view.world.SelectedStageId == first)
                        {
                            key = "farm.confirm";
                            Reveal(view.world.detailsTitle.GetComponentInParent<UnityEngine.UI.LayoutElement>()?.transform as RectTransform);
                            Target(view.world.farm);
                        }
                        else
                        {
                            key = "farm.stage";
                            var row = view.world.StageRows.FirstOrDefault(item => item.Id == first);
                            if (row != null) { Reveal((RectTransform)row.transform); Allow(row.action); }
                        }
                    }
                    break;
                case Guide.Auto:
                    key = "farm.auto";
                    Target(view.autoPushButton);
                    break;
                case Guide.StrengthShop:
                    if (guideScreenOpened && shop.IsStrengthConfirmationOpen)
                    {
                        key = "strength_shop.confirm";
                        Reveal((RectTransform)shop.confirm.transform.parent);
                        Allow(shop.confirm);
                    }
                    else if (guideScreenOpened && shop.window.gameObject.activeSelf)
                    {
                        key = "strength_shop.buy";
                        Reveal((RectTransform)shop.walletButton.transform);
                        Reveal((RectTransform)shop.StrengthUpgradeButton.transform.parent);
                        Allow(shop.StrengthUpgradeButton);
                    }
                    else
                    {
                        key = "strength_shop";
                        Target(view.tabs[4]);
                    }
                    break;
                case Guide.Reset:
                    if (guideScreenOpened && view.resetFlow.Phase == ResetFlowPhase.Preparation)
                    {
                        key = "reset.preview";
                        overPanel = true;
                        Reveal(view.resetFlow.card);
                        tutorialInput.Add(view.resetFlow.card);
                    }
                    else if (guideScreenOpened && SelectedTab == (int)GameplayPanel.Reset)
                    {
                        key = "reset.prepare";
                        Reveal(view.reset.footer);
                        Allow(view.reset.rewardInfo);
                        Allow(view.reset.prepare);
                    }
                    else
                    {
                        key = "reset";
                        Target(view.tabs[(int)GameplayPanel.Reset]);
                    }
                    break;
                case Guide.Points:
                    if (guideScreenOpened && SelectedTab == (int)GameplayPanel.Reset)
                    {
                        key = "points.spend";
                        acknowledge = true;
                        Reveal((RectTransform)view.reset.transform);
                    }
                    else
                    {
                        key = "points";
                        Target(view.tabs[(int)GameplayPanel.Reset]);
                    }
                    break;
                default: return;
            }
            var title = GameLocalization.Text("tutorial." + key + ".title");
            var body = GameLocalization.Text("tutorial." + key + ".body")
                .Replace("{gear}", GameLocalization.Text("tab.1"))
                .Replace("{upgrades}", ShopPanel.T("Улучшения", "Upgrades"))
                .Replace("{strength}", GameLocalization.Text("r03.primary.0"))
                .Replace("{powers}", GameLocalization.Text("tab.2"))
                .Replace("{power}", GameLocalization.Text(GameSession.TutorialPower.Value))
                .Replace("{confirm}", GameLocalization.Text("power.choice.confirm"))
                .Replace("{farm}", GameLocalization.Text("world.farm"))
                .Replace("{reset}", GameLocalization.Text("tab.3"))
                .Replace("{prepare}", GameLocalization.Text("reset.prepare"));
            tutorialOverlay.Show(title, body, tutorialVisible, tutorialInput, tutorialCovered, bottom, overPanel,
                acknowledge ? GameLocalization.Text("tutorial.understood") : null, AcknowledgePointsTutorial);
            if (tutorialOverlay.gameObject.activeInHierarchy) tutorialRoot.NotifyTutorialCard(key);
        }

        void RevealArena()
        {
            Reveal(tutorialOverlay.Arena);
            var header = view.GetComponent<UnifiedCombatHeaderLayout>();
            if (header != null)
            {
                Cover(header.settings);
                Cover(header.collections);
                Cover(header.reward);
                Cover(header.chest);
                Cover(header.wardrobe);
                Cover(header.pets);
                Cover(header.season);
            }
            else
            {
                Cover(view.settingsButton);
                Cover(view.worldButton);
            }
            Cover(view.autoPushButton);
        }

        void Reveal(RectTransform target) { if (target != null) tutorialVisible.Add(target); }
        void Cover(Component target) { if (target != null) tutorialCovered.Add((RectTransform)target.transform); }
        void Allow(Component target) { if (target != null) tutorialInput.Add((RectTransform)target.transform); }
        void Target(Component target)
        {
            if (target == null) return;
            Reveal((RectTransform)target.transform);
            Allow(target);
        }
    }
}
