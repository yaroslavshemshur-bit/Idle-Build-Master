using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Tests.EditMode
{
    public sealed partial class PowerChoiceIntegrationTests
    {
        [TestCase(1206,2622,"ru",false)][TestCase(1206,2622,"en",true)]
        [TestCase(1080,1920,"ru",true)][TestCase(1080,1920,"en",false)]
        public void R19AllRealNamesAndTwoGoldActionsFitOriginalWindow(int width,int height,string language,bool safe)
        {
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/PowerChoice/PowerChoicePanel.prefab");
            try
            {
                GameLocalization.SetLanguage(language);var rect=(RectTransform)root.transform;
                float fraction=rect.anchorMax.y-rect.anchorMin.y;
                rect.anchorMin=rect.anchorMax=Vector2.zero;rect.sizeDelta=new Vector2(1206,height*1206f/width*fraction*(safe?.92f:1));
                root.AddComponent<Canvas>().renderMode=RenderMode.WorldSpace;root.transform.localScale=Vector3.one;
                var panel=root.GetComponent<PowerChoicePanelPresenter>();
                foreach(var id in content.Powers.Keys)
                {
                    var state=State(1);state.Account.DefeatedBosses.Add(EndlessContent.GateId);state.Run.PendingPowerOffer.Clear();state.Run.PendingPowerOffer.Add(id);
                    panel.BindOffer(new GameSession(state,content).ReadHeroScreen(balance,1));panel.Reflow();Canvas.ForceUpdateCanvases();
                    var card=panel.cards[0];card.title.ForceMeshUpdate(true,true);
                    Assert.That(card.title.textWrappingMode,Is.EqualTo(TextWrappingModes.NoWrap));
                    Assert.That(card.title.isTextOverflowing,Is.False,id.Value+" "+language);Assert.That(card.title.isTextTruncated,Is.False);
                    Assert.That(card.title.fontSize,Is.GreaterThanOrEqualTo(36-.01f));
                    var name=card.nameplate.rectTransform;var badge=card.levelBadge.rectTransform;
                    Assert.That(name.anchoredPosition.x+name.rect.width,Is.LessThanOrEqualTo(badge.anchoredPosition.x-panel.catalog.cardGap+.1f));
                    Assert.That(panel.context.gameObject.activeSelf,Is.False);Assert.That(panel.ownedScroll.gameObject.activeSelf,Is.False);
                    Assert.That(panel.confirm.interactable,Is.False);Assert.That(panel.myPowers.interactable,Is.True);
                    foreach(var action in new[]{panel.confirm,panel.myPowers})
                    {
                        Assert.That(action.image.sprite,Is.EqualTo(panel.catalog.shared.Sprite("owner.gold")));
                        Assert.That(action.image.type,Is.EqualTo(Image.Type.Sliced));
                        var actionRect=(RectTransform)action.transform;
                        Assert.That(actionRect.anchoredPosition.y-actionRect.rect.height,Is.GreaterThanOrEqualTo(-rect.rect.height-.1f));
                    }
                    var left=(RectTransform)panel.myPowers.transform;var right=(RectTransform)panel.confirm.transform;
                    Assert.That(left.rect.width,Is.EqualTo(right.rect.width).Within(.01));
                    Assert.That(left.anchoredPosition.x+left.rect.width,Is.LessThan(right.anchoredPosition.x));
                    foreach(var label in new[]{panel.myPowersText,panel.confirmText})
                    {label.ForceMeshUpdate(true,true);Assert.That(label.isTextOverflowing,Is.False);}
                    panel.SelectId(id.Value);Assert.That(panel.confirm.interactable,Is.True);Assert.That(card.selection.enabled,Is.True);
                    Assert.That(panel.confirmText.text,Is.EqualTo(GameLocalization.Text("power.choice.confirm")));
                    panel.SetBusy(true);Assert.That(panel.confirm.interactable,Is.False);Assert.That(panel.myPowers.interactable,Is.False);panel.SetBusy(false);
                }
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        [Test]
        public void PowerChoiceUsesTheSameJoinedAutoBackgroundAsHero()
        {
            WithHero((hero, port) =>
            {
                var view = hero.view;
                hero.SelectTab((int)GameplayPanel.Powers);
                Assert.That(view.powerChoice.gameObject.activeSelf, Is.True);
                LowerWindowLayout.Apply(view);
                var background = view.panel.GetComponent<Image>();
                var choice = (RectTransform)view.powerChoice.transform;

                Assert.That(background.overrideSprite.name, Is.EqualTo(IntegratedPanelMesh.SpriteName));
                Assert.That(choice.GetComponent<Image>().overrideSprite, Is.SameAs(background.overrideSprite));
                Assert.That(choice.GetComponent<IntegratedPanelMesh>(), Is.Not.Null);
                Assert.That(choice.anchorMin, Is.EqualTo(view.panel.anchorMin));
                Assert.That(choice.anchorMax, Is.EqualTo(view.panel.anchorMax));
                Assert.That(view.autoPushButton.transform.GetSiblingIndex(), Is.GreaterThan(choice.GetSiblingIndex()));
            });
        }

        [Test] public void R19ExtremeNameOverflowsRightWithoutGrowingPlateOrCrossingLevelWithItsBackground()
        {
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/PowerChoice/PowerChoicePanel.prefab");
            try
            {
                var panel=root.GetComponent<PowerChoicePanelPresenter>();var rect=(RectTransform)root.transform;
                rect.anchorMin=rect.anchorMax=Vector2.zero;rect.sizeDelta=new Vector2(1206,1122);
                root.AddComponent<Canvas>().renderMode=RenderMode.WorldSpace;
                panel.Bind(new[]{new PowerChoiceCardData("long",new string('W',150),"description","whirlwind",1,1)});panel.Reflow();Canvas.ForceUpdateCanvases();
                var card=panel.cards[0];card.title.ForceMeshUpdate(true,true);
                Assert.That(card.title.textInfo.lineCount,Is.EqualTo(1));Assert.That(card.nameplate.rectTransform.rect.height,Is.EqualTo(88));
                Assert.That(card.title.overflowMode,Is.EqualTo(TextOverflowModes.Overflow));Assert.That(card.title.fontSize,Is.EqualTo(36).Within(.1));
                Assert.That(card.title.preferredWidth,Is.GreaterThan(card.title.rectTransform.rect.width));
                var name=card.nameplate.rectTransform;var badge=card.levelBadge.rectTransform;
                Assert.That(name.anchoredPosition.x+name.rect.width,Is.LessThanOrEqualTo(badge.anchoredPosition.x-panel.catalog.cardGap+.1f));
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        [Test] public void R19MyPowersAndNavigationReturnToSameCandidateAndScroll()
        {
            WithHero((hero,port)=>
            {
                var state=port.session.CaptureAtSafePoint();state.Run.OwnedPowers.Add(new ContentId("P010"));port.session=new GameSession(state,content);hero.Bind(port);
                hero.SelectTab((int)GameplayPanel.Powers);
                var choice=hero.view.powerChoice;choice.cards[1].button.onClick.Invoke();var selected=choice.SelectedId;
                choice.Reflow();choice.scroll.verticalNormalizedPosition=.4f;float position=choice.scroll.verticalNormalizedPosition;
                choice.myPowers.onClick.Invoke();var browser=hero.view.powersBrowser;
                Assert.That(browser.gameObject.activeSelf,Is.True);Assert.That(choice.gameObject.activeSelf,Is.False);
                Assert.That(browser.ActiveTab,Is.Zero);Assert.That(browser.Data.Current.Single().Id,Is.EqualTo("P010"));
                Call(hero,"Refresh");Assert.That(browser.gameObject.activeSelf,Is.True);
                hero.view.tabs[0].onClick.Invoke();
                Assert.That(hero.view.panel.gameObject.activeSelf,Is.True);hero.view.tabs[2].onClick.Invoke();
                choice.myPowers.onClick.Invoke();
                browser.libraryTab.onClick.Invoke();Assert.That(browser.ActiveTab,Is.EqualTo(1));browser.close.onClick.Invoke();
                Assert.That(choice.gameObject.activeSelf,Is.True);Assert.That(choice.SelectedId,Is.EqualTo(selected));
                choice.Reflow();Assert.That(choice.scroll.verticalNormalizedPosition,Is.EqualTo(position).Within(.01));
                choice.cards[1].info.onClick.Invoke();var popup=hero.view.dialog.GetComponent<InformationPopup>();Assert.That(popup.Data,Is.Not.Null);
                popup.Close();Assert.That(choice.SelectedId,Is.EqualTo(selected));
                choice.myPowers.onClick.Invoke();hero.view.tabs[2].onClick.Invoke();Assert.That(choice.gameObject.activeSelf,Is.True);
                Assert.That(choice.SelectedId,Is.EqualTo(selected));Assert.That(port.calls,Is.Zero);
                choice.confirm.onClick.Invoke();choice.confirm.onClick.Invoke();
                Assert.That(port.calls,Is.EqualTo(1));Assert.That(port.saves,Is.EqualTo(1));
                Assert.That(hero.view.navigationBadges[2].activeSelf,Is.False);
                hero.view.tabs[2].onClick.Invoke();Assert.That(browser.gameObject.activeSelf,Is.True);
                Assert.That(browser.Data.Current.Count,Is.EqualTo(2));
            });
        }
        [Test, Category("PowerChoiceStage05")] public void R19NewOfferKeepsMyPowersOpenAndClearsOldSelectionOnReturn()
        {
            WithHero((hero,port)=>
            {
                hero.SelectTab((int)GameplayPanel.Powers);
                var panel=hero.view.powerChoice;panel.cards[0].button.onClick.Invoke();panel.myPowers.onClick.Invoke();
                Assert.That(hero.view.powersBrowser.gameObject.activeSelf,Is.True);
                var state=port.session.CaptureAtSafePoint();state.Run.PendingPowerOffer.Clear();state.Run.PendingPowerOffer.Add(new ContentId("P004"));
                port.session=new GameSession(state,content);Call(hero,"Refresh");
                Assert.That(panel.gameObject.activeSelf,Is.False);Assert.That(hero.view.powersBrowser.gameObject.activeSelf,Is.True);
                hero.view.powersBrowser.close.onClick.Invoke();
                Assert.That(panel.gameObject.activeSelf,Is.True);Assert.That(hero.view.powersBrowser.gameObject.activeSelf,Is.False);
                Assert.That(panel.SelectedId,Is.Null);Assert.That(panel.confirm.interactable,Is.False);Assert.That(hero.view.navigationBadges[2].activeSelf,Is.True);
                panel.myPowers.onClick.Invoke();port.session.Execute(new StartNewRunCommand("r19-reset",port.session.ReadView().Revision,"r19-new-run",77,DateTime.UtcNow));Call(hero,"Refresh");
                Assert.That(panel.gameObject.activeSelf,Is.False);Assert.That(hero.view.navigationBadges[2].activeSelf,Is.False);
            });
        }
    }
}
