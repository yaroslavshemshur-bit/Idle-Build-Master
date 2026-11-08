using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Tests.EditMode
{
    public sealed partial class PowersBrowserIntegrationTests
    {
        [TestCase(0,"ru")][TestCase(0,"en")][TestCase(7,"ru")][TestCase(7,"en")]
        public void R04HeaderCountsCurrentRunInBothTabsAndIgnoresPresentationLevels(int owned,string language)
        {
            WithPanel((panel,port)=>
            {
                GameLocalization.SetLanguage(language);
                string expected=GameLocalization.Text("powers.browser.title")+" · "+owned;
                foreach(int tab in new[]{0,1})
                {
                    panel.SelectTab(tab);panel.Refresh();panel.Reflow();
                    Assert.That(panel.title.text,Is.EqualTo(expected));
                    Assert.That(panel.Data.Library.Count,Is.EqualTo(79));
                }
                var presentation=UnityEngine.Object.Instantiate(panel.catalog.cardStyle.presentation);
                try
                {
                    presentation.entries=new[]{new PowerPresentationCatalog.Entry{powerId="P001",style=1,displayedLevel=99,icon=presentation.fallbackIcon}};
                    panel.Bind(PowersBrowserData.Project(port.ReadPowersBrowser(),presentation));panel.Refresh();
                    Assert.That(panel.title.text,Is.EqualTo(expected));
                    if(owned>0)Assert.That(panel.Data.Current.First(p=>p.Id=="P001").Level,Is.EqualTo(99));
                }
                finally{UnityEngine.Object.DestroyImmediate(presentation);}
            },owned);
        }
        [Test, Category("PowerChoiceStage05")] public void R04OnlyAvailableOffersLightPowersAndChoicesAndResetRefreshWithoutReopening()
        {
            WithHero((hero,port)=>
            {
                var view=hero.view;var dot=view.navigationBadges[(int)GameplayPanel.Powers];
                Assert.That(dot.transform.parent,Is.SameAs(view.tabs[(int)GameplayPanel.Powers].transform));
                Assert.That(dot.GetComponent<Image>().sprite,Is.EqualTo(hero.catalog.Sprite("owner.red")));
                Assert.That(dot.activeSelf,Is.False);
                // Existing unrelated notification retains its own owner and state.
                var collectionDot=view.navigationBadges[(int)GameplayPanel.Collections];collectionDot.SetActive(true);
                var state=port.session.CaptureAtSafePoint();state.Account.UnlockedPowers.UnionWith(content.Powers.Keys);
                var marks=content.Locations.Values.SelectMany(l=>l.Milestones).Where(m=>m.Kind==ProgressMilestoneKind.PowerChoice).Take(2).ToArray();
                foreach(var mark in marks){state.Run.TriggeredMilestones.Add(mark.Id);state.Run.PendingPowerChoiceMilestones.Add(mark.Id);}
                port.session=new GameSession(state,content);Call(hero,"Refresh");
                Assert.That(dot.activeSelf,Is.False,"Dormant choice credit or new library unlock is not an available offer.");
                Assert.That(collectionDot.activeSelf,Is.True);
                hero.OpenPowersBrowser();hero.view.powersBrowser.SelectTab(1);
                for(int i=0;i<2;i++)
                {
                    port.session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(content,balance));Call(hero,"Refresh");
                    Assert.That(view.powerChoice.gameObject.activeSelf,Is.False);
                    hero.SelectTab((int)GameplayPanel.Powers);
                    Assert.That(dot.activeSelf,Is.True);Assert.That(view.powerChoice.gameObject.activeSelf,Is.True);
                    view.powerChoice.cards[0].button.onClick.Invoke();view.powerChoice.confirm.onClick.Invoke();
                    Assert.That(dot.activeSelf,Is.EqualTo(port.Read(1).PowerOffer.Count>0));
                    Assert.That(view.powersBrowser.title.text,Is.EqualTo(GameLocalization.Text("powers.browser.title")+" · "+(i+2)));
                    Assert.That(collectionDot.activeSelf,Is.True);
                }
                Assert.That(dot.activeSelf,Is.False);Assert.That(view.powersBrowser.ActiveTab,Is.EqualTo(1));
                Assert.That(view.powerNew.activeSelf,Is.False);Assert.That(view.powerCount.transform.parent.gameObject.activeSelf,Is.False);
                state=port.session.CaptureAtSafePoint();
                var remaining=content.Locations.Values.SelectMany(l=>l.Milestones).First(m=>m.Kind==ProgressMilestoneKind.PowerChoice&&m.FixedOfferOptions.Count==0&&!marks.Any(old=>old.Id==m.Id));
                state.Run.TriggeredMilestones.Add(remaining.Id);state.Run.PendingPowerChoiceMilestones.Add(remaining.Id);port.session=new GameSession(state,content);
                port.session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(content,balance));Call(hero,"Refresh");
                Assert.That(dot.activeSelf,Is.True,"Reset must clear an already lit notification.");
                Assert.That(port.session.Execute(new StartNewRunCommand("r04-reset",port.session.ReadView().Revision,"r04-new-run",77,DateTime.UtcNow)).Status,Is.EqualTo(CommandStatus.Applied));
                Call(hero,"Refresh");
                Assert.That(view.powersBrowser.title.text,Is.EqualTo(GameLocalization.Text("powers.browser.title")+" · 0"));
                Assert.That(dot.activeSelf,Is.False);Assert.That(collectionDot.activeSelf,Is.True);
            });
        }
        [Test] public void R04HeaderAndNotificationRefreshKeepInformationPopupAndTabSwitching()
        {
            WithHero((hero,port)=>
            {
                hero.OpenPowersBrowser();var panel=hero.view.powersBrowser;
                hero.ShowStatInformation(0,false);var popup=hero.view.dialog.GetComponent<InformationPopup>();var key=popup.Data.Title;
                var state=port.session.CaptureAtSafePoint();state.Run.OwnedPowers.Add(new ContentId("P002"));port.session=new GameSession(state,content);
                Call(hero,"Refresh");popup.RefreshContent();
                Assert.That(hero.view.dialog.activeSelf,Is.True);Assert.That(popup.Data.Title,Is.EqualTo(key));
                Assert.That(panel.title.text,Is.EqualTo(GameLocalization.Text("powers.browser.title")+" · 2"));
                popup.Close();panel.libraryTab.onClick.Invoke();Assert.That(panel.ActiveTab,Is.EqualTo(1));
                panel.currentTab.onClick.Invoke();Assert.That(panel.ActiveTab,Is.Zero);
            });
        }
        [TestCase(1206,2622,"ru",false)][TestCase(1206,2622,"en",true)]
        [TestCase(1080,1920,"ru",true)][TestCase(1080,1920,"en",false)]
        public void R04HeaderAndTabsFitR01SafeAreaAndKeepScrollAccessible(int width,int height,string language,bool inset)
        {
            WithHero((hero,port)=>
            {
                GameLocalization.SetLanguage(language);
                var canvas=hero.GetComponentInParent<Canvas>();((RectTransform)canvas.transform).sizeDelta=new Vector2(1206,height*1206f/width);
                if(inset)LowerWindowLayout.Bounds((RectTransform)hero.view.transform.parent,.02f,.04f,.98f,.96f);
                var panel=hero.view.powersBrowser;hero.OpenPowersBrowser();panel.SelectTab(1);panel.Refresh();
                // Only exercise this window: loaded nested prefab contents prohibit unrelated reparenting.
                LowerWindowLayout.Window((RectTransform)panel.transform);Canvas.ForceUpdateCanvases();panel.Reflow();Canvas.ForceUpdateCanvases();
                var rect=(RectTransform)panel.transform;
                Assert.That(rect.anchorMin,Is.EqualTo(new Vector2(0,LowerWindowLayout.Bottom)));Assert.That(rect.anchorMax,Is.EqualTo(new Vector2(1,LowerWindowLayout.Top)));
                panel.title.ForceMeshUpdate(true,true);Assert.That(panel.title.isTextOverflowing,Is.False);Assert.That(panel.title.isTextTruncated,Is.False);
                Assert.That(panel.title.text,Is.EqualTo(GameLocalization.Text("powers.browser.title")+" · 1"));
                Assert.That(panel.currentText.text,Is.EqualTo(GameLocalization.Text("powers.browser.current")));
                Assert.That(panel.libraryText.text,Is.EqualTo(GameLocalization.Text("powers.browser.library")));
                Assert.That(((RectTransform)panel.currentTab.transform).rect.height,Is.EqualTo(panel.catalog.tabHeight));
                Assert.That(panel.catalog.tabHeight,Is.EqualTo(96));
                var left=(RectTransform)panel.currentTab.transform;var right=(RectTransform)panel.libraryTab.transform;
                Assert.That(left.rect.width,Is.EqualTo(right.rect.width).Within(.01));
                Assert.That(right.anchoredPosition.x-left.anchoredPosition.x-left.rect.width,Is.EqualTo(panel.catalog.tabSpacing).Within(.01));
                foreach(int tab in new[]{0,1})
                {
                    (tab==0?panel.currentTab:panel.libraryTab).onClick.Invoke();panel.Reflow();
                    var active=tab==0?panel.currentTab:panel.libraryTab;var inactive=tab==0?panel.libraryTab:panel.currentTab;
                    Assert.That(UnityEditor.AssetDatabase.GetAssetPath(active.image.sprite),Does.EndWith("Settings/Owner/settings_segment_selected.png"));
                    Assert.That(UnityEditor.AssetDatabase.GetAssetPath(inactive.image.sprite),Does.EndWith("Settings/Owner/settings_segment_unselected.png"));
                    Assert.That(active.image.type,Is.EqualTo(Image.Type.Sliced));Assert.That(inactive.image.type,Is.EqualTo(Image.Type.Sliced));
                    Assert.That(active.image.pixelsPerUnitMultiplier,Is.EqualTo(1));Assert.That(inactive.image.pixelsPerUnitMultiplier,Is.EqualTo(2));
                    Assert.That((tab==0?panel.currentText:panel.libraryText).color,Is.EqualTo(Color.white));
                    Assert.That((tab==0?panel.libraryText:panel.currentText).color,Is.EqualTo(panel.catalog.cardStyle.ink));
                    foreach(var label in new[]{panel.currentText,panel.libraryText})
                    {label.ForceMeshUpdate(true,true);Assert.That(label.isTextOverflowing,Is.False);Assert.That(label.isTextTruncated,Is.False);}
                }
                Assert.That(panel.scroll.viewport.rect.height,Is.GreaterThan(50));panel.scroll.verticalNormalizedPosition=0;panel.Reflow();
                Assert.That(panel.scroll.verticalNormalizedPosition,Is.EqualTo(0).Within(.01));
            });
        }
    }
}
