using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed partial class ResetUpgradeIntegrationTests
    {
        static string Parameter(InformationContent content,string key)=>content.Parameters.Single(p=>p.Key==GameLocalization.Text(key)).Value;
        [TestCase("ru")][TestCase("en")]
        public void ApprovedExamplesShowRealPricesEffectsAndTerminalState(string language)
        {
            WithResetHero((hero,port)=>{
                GameLocalization.SetLanguage(language);
                var snapshot=port.session.ReadResetScreen();
                var exp=ResetScreenProjection.Information(snapshot,"exp",0,hero.view.reset.catalog);
                Assert.That(Parameter(exp,"r05.current"),Is.EqualTo("×1"));
                Assert.That(Parameter(exp,"r05.after"),Is.EqualTo("×2"));
                Assert.That(Parameter(exp,"r05.price"),Is.EqualTo("10"));
                var equipment=ResetScreenProjection.Information(snapshot,"equipment",0,hero.view.reset.catalog);
                Assert.That(Parameter(equipment,"r05.current"),Is.EqualTo("0%"));
                Assert.That(Parameter(equipment,"r05.after"),Is.EqualTo("2%"));
                Assert.That(Parameter(equipment,"r05.price"),Is.EqualTo(UiNumber.Format(GameNumber.FromInt64(1000))));
                var state=port.session.CaptureAtSafePoint();state.Account.ResetUpgrades[new ContentId("choices")]=4;
                snapshot=new GameSession(state,content).ReadResetScreen();
                var maximum=ResetScreenProjection.Information(snapshot,"choices",0,hero.view.reset.catalog);
                Assert.That(Parameter(maximum,"r05.current"),Is.EqualTo("7"));
                Assert.That(Parameter(maximum,"r05.status"),Is.EqualTo(GameLocalization.Text("r05.maximum")));
                Assert.That(maximum.Parameters.Any(p=>p.Key==GameLocalization.Text("r05.after")||p.Key==GameLocalization.Text("r05.price")),Is.False);
            });
        }
        [Test] public void LockedPoorAndPartialBatchHaveHonestReadOnlyPreviews()
        {
            var state=State(150);state.Account.DefeatedBosses.Clear();var session=new GameSession(state,content);
            var before=Encode(session);var snapshot=session.ReadResetScreen();
            var partial=ResetScreenProjection.Information(snapshot,"exp",1,null);
            Assert.That(Parameter(partial,"r05.batch"),Is.EqualTo("4"));
            Assert.That(Parameter(partial,"r05.price"),Is.EqualTo("150"));
            Assert.That(Parameter(partial,"r05.after.level"),Is.EqualTo(string.Format(GameLocalization.Text("r05.level"),4)));
            var locked=ResetScreenProjection.Information(snapshot,"compression",0,null);
            Assert.That(locked,Is.Null);
            Assert.That(Encode(session),Is.EqualTo(before));
            ExecuteSettled(session,Buy(session,"exp",10));snapshot=session.ReadResetScreen();before=Encode(session);
            var poor=ResetScreenProjection.Information(snapshot,"exp",2,null);
            Assert.That(Parameter(poor,"r05.status"),Is.EqualTo(GameLocalization.Text("r05.insufficient")));
            Assert.That(Parameter(poor,"r05.batch"),Is.EqualTo("1"));
            Assert.That(Parameter(poor,"r05.price"),Is.EqualTo("160"));
            Assert.That(Encode(session),Is.EqualTo(before));
        }
        [TestCase(0)][TestCase(1)][TestCase(100)]
        public void AmplifierPreviewUsesActualPurchasedGrowthAndInvalidatesOnStatPurchase(long purchases)
        {
            var state=State();var stat=PrimaryStatKind.Strength;
            state.Run.PurchasedStats[PrimaryStatProgression.Id(stat)]=purchases;
            Set(state.Run, "Exp", PrimaryStatProgression.Cost(stat, purchases + 1, balance));
            state.Account.ResetUpgrades[new ContentId("amp.str")]=2;
            var session=new GameSession(state,content);var before=Encode(session);var snapshot=session.ReadResetScreen();
            var row=snapshot.Upgrades.Single(r=>r.Definition.Id=="amp.str");
            Assert.That(row.DisplayCurrent.Kind,Is.EqualTo(ResetEffectKind.Multiplier));
            Assert.That(row.StatPurchases,Is.EqualTo(purchases));
            var info=ResetScreenProjection.Information(snapshot,"amp.str",0,null);
            var projected=ResetScreenProjection.Build(snapshot).Upgrades.Single(r=>r.Id=="amp.str");
            var culture=UiNumber.Culture(GameLocalization.Language);
            Assert.That(Parameter(info,"stat.purchase.power"),Is.EqualTo("a="+0.0198.ToString(culture)));
            Assert.That(projected.Current,Is.EqualTo(Parameter(info,"r05.current")));
            if(purchases>1)
            {
                var baseGrowth=GameNumber.FromInt64(purchases);
                Assert.That(baseGrowth.Multiply(row.DisplayCurrent.Value),Is.EqualTo(ResetRules.Growth(purchases,stat,state.Account)));
                var next=State();next.Account.ResetUpgrades[new ContentId("amp.str")]=2+row.PreviewCounts[0];
                Assert.That(baseGrowth.Multiply(row.DisplayNext[0].Value),Is.EqualTo(ResetRules.Growth(purchases,stat,next.Account)));
                Assert.That(projected.Current,Is.Not.EqualTo(projected.Quotes[0].Next));
            }
            else Assert.That(row.DisplayCurrent.Value,Is.EqualTo(GameNumber.One));
            Assert.That(Encode(session),Is.EqualTo(before));
            var purchase = new BuyStatUpgradeCommand("buy-primary", session.ReadView().Revision, stat);
            Assert.That(ExecuteSettled(session, purchase, purchaseBalance: balance).Status, Is.EqualTo(CommandStatus.Applied));
            var refreshed = session.ReadResetScreen();
            Assert.That(refreshed.Context, Is.Not.EqualTo(snapshot.Context));
            Assert.That(refreshed.Upgrades.Single(r => r.Definition.Id == "amp.str").StatPurchases, Is.EqualTo(purchases + 1));
        }
        [TestCase("choices",4,"7")][TestCase("compression",9,"1")]
        [TestCase("equipment",40,"80%")][TestCase("overkill",299,"95%")][TestCase("limit",98,"99")]
        public void EveryFiniteUpgradeHasExactMaximumAndNoNextPurchase(string id,int cap,string effect)
        {
            var state=State();state.Account.ResetUpgrades[new ContentId(id)]=cap;
            if(id=="limit")state.Account.ResetUpgrades[new ContentId("overkill")]=1;
            var snapshot=new GameSession(state,content).ReadResetScreen();
            foreach(int mode in new[]{0,1,2})
            {
                var info=ResetScreenProjection.Information(snapshot,id,mode,null);
                Assert.That(Parameter(info,"r05.current"),Is.EqualTo(effect));
                Assert.That(Parameter(info,"r05.status"),Is.EqualTo(GameLocalization.Text("r05.maximum")));
                Assert.That(info.Parameters.Any(p=>p.Key==GameLocalization.Text("r05.after")||p.Key==GameLocalization.Text("r05.preview")),Is.False);
                Assert.That(ResetScreenProjection.Build(snapshot).Upgrades.Single(r=>r.Id==id).Quotes[mode].Available,Is.False);
            }
        }
        [TestCase(680,"ru")][TestCase(1128,"ru")][TestCase(680,"en")][TestCase(1128,"en")]
        public void LockedRowsShowFullWidthConditionAndSuppressDetails(int width,string language)
        {
            WithResetHero((hero,port)=>{
                GameLocalization.SetLanguage(language);var state=State(0);state.Account.DefeatedBosses.Clear();
                state.Account.CollectionClaims.Clear();state.Account.ResetUpgrades[new ContentId("choices")]=4;
                port.session=new GameSession(state,content);hero.SelectTab(3);var panel=hero.view.reset;
                ((RectTransform)panel.transform).sizeDelta=new Vector2(width+78,900);panel.RefreshFromPort();panel.Reflow();
                foreach(var row in panel.Rows)
                {
                    Assert.That(row.buy.interactable,Is.False);
                    if(!string.IsNullOrEmpty(row.Data.ConditionKey))
                    {
                        var condition=row.transform.Find("UnlockCondition").GetComponent<TMP_Text>();
                        Assert.That(condition.text,Is.EqualTo(GameLocalization.Text(row.Data.ConditionKey)));
                        Assert.That(condition.rectTransform.rect.width,Is.GreaterThan(((RectTransform)row.transform).rect.width*.85f));
                        Assert.That(row.effectBack.gameObject.activeSelf||row.buy.gameObject.activeSelf||row.info.gameObject.activeSelf,Is.False);
                        condition.ForceMeshUpdate(true,true);
                        Assert.That(condition.isTextOverflowing,Is.False,row.Data.Id);
                        Call(row,"Awake");row.info.onClick.Invoke();
                        Assert.That(hero.view.dialog.activeSelf,Is.False);
                        continue;
                    }
                    Assert.That(row.info.interactable,Is.True);
                    Assert.That(row.price.text,Is.Not.Empty,row.Data.Id);
                    foreach(var text in new[]{row.title,row.description,row.level,row.effect,row.price})
                    {text.ForceMeshUpdate(true,true);Assert.That(text.isTextOverflowing,Is.False,row.Data.Id+" "+text.name+" "+language);}
                }
            });
        }
        [TestCase("ru")][TestCase("en")]
        public void EveryUpgradeOpensOwnLiveR02WithoutBuyingOrChangingScroll(string language)
        {
            WithResetHero((hero,port)=>{
                GameLocalization.SetLanguage(language);hero.SelectTab(3);var panel=hero.view.reset;panel.Reflow();
                panel.scroll.verticalNormalizedPosition=.37f;var before=Encode(port.session);
                foreach(var row in panel.Rows)
                {
                    if(!string.IsNullOrEmpty(row.Data.ConditionKey))continue;
                    Call(row,"Awake");panel.Refresh();row.info.onClick.Invoke();
                    var popup=InformationPopup.Ensure(hero.view,hero.catalog);
                    Assert.That(popup.Data.Title,Is.EqualTo(GameLocalization.Text(row.Data.NameKey)));
                    Assert.That(popup.Data.Description,Does.StartWith(GameLocalization.Text(row.Data.DescriptionKey)));
                    Assert.That(row.description.text,Is.EqualTo(GameLocalization.Text("r05.short."+row.Data.Id)));
                    Assert.That(row.description.text.Length,Is.LessThan(GameLocalization.Text(row.Data.DescriptionKey).Length));
                    Assert.That(row.transform.Find("InformationGlyph"),Is.Not.Null);
                    string all=popup.Data.Title+popup.Data.Description+string.Join(" ",popup.Data.Parameters.Select(p=>p.Key+" "+p.Value));
                    foreach(string technical in new[]{"C002","N^","a=","0.98^","0.9^","авторск","authored","reset.upgrade.","r05."})Assert.That(all,Does.Not.Contain(technical));
                    popup.Close();Assert.That(hero.SelectedTab,Is.EqualTo(3));
                    Assert.That(panel.scroll.verticalNormalizedPosition,Is.EqualTo(.37f).Within(.01));
                }
                Assert.That(port.commands,Is.Zero);Assert.That(Encode(port.session),Is.EqualTo(before));
            });
        }
        [Test] public void OpenUpgradeRefreshesAfterPurchaseLanguageModeReopenAndRunChange()
        {
            WithResetHero((hero,port)=>{
                hero.SelectTab(3);var panel=hero.view.reset;foreach(var row in panel.Rows)Call(row,"Awake");panel.Refresh();
                LowerWindowLayout.Bounds((RectTransform)hero.view.dialog.transform,.05f,.35f,.95f,.65f);Canvas.ForceUpdateCanvases();
                panel.Rows[0].info.onClick.Invoke();var popup=InformationPopup.Ensure(hero.view,hero.catalog);
                Assert.That(Parameter(popup.Data,"r05.current"),Is.EqualTo("×1"));
                Assert.That(popup.Content.rect.height,Is.GreaterThan(popup.Viewport.rect.height));
                popup.Scroll.verticalNormalizedPosition=.4f;
                Assert.That(port.session.Execute(Buy(port.session,"exp")).Status,Is.EqualTo(CommandStatus.Applied));
                Call(hero,"Refresh");
                popup.RefreshContent();Assert.That(Parameter(popup.Data,"r05.current"),Is.EqualTo("×2"));
                Assert.That(popup.Scroll.verticalNormalizedPosition,Is.EqualTo(.4f).Within(.01));
                panel.SelectMode(1);GameLocalization.SetLanguage("ru");popup.RefreshContent();
                Assert.That(popup.Data.Title,Is.EqualTo(GameLocalization.Text("reset.upgrade.exp.name")));
                Assert.That(Parameter(popup.Data,"r05.batch"),Is.EqualTo("10"));
                panel.Rows.Single(r=>r.Data.Id=="equipment").info.onClick.Invoke();
                Assert.That(popup.Data.Title,Is.EqualTo(GameLocalization.Text("reset.upgrade.equipment.name")));
                Assert.That(Parameter(popup.Data,"r05.current"),Is.EqualTo("0%"));
                Assert.That(popup.Scroll.verticalNormalizedPosition,Is.EqualTo(1).Within(.01));
                port.session.Execute(new StartNewRunCommand("r05-new",port.session.ReadView().Revision,"r05-next",99,DateTime.UtcNow));
                Call(hero,"Refresh");
                popup.RefreshContent();Assert.That(hero.view.dialog.activeSelf,Is.False);
                Assert.That(port.commands,Is.Zero);
            });
        }
        [TestCase(1206,2622,"ru",false)][TestCase(1206,2622,"en",true)]
        [TestCase(1080,1920,"ru",true)][TestCase(1080,1920,"en",false)]
        public void CompactRealRowsAndR02FitTargetCanvasAndSafeArea(int width,int height,string language,bool inset)
        {
            WithResetHero((hero,port)=>{
                GameLocalization.SetLanguage(language);
                var root=hero.GetComponentInParent<Canvas>();((RectTransform)root.transform).sizeDelta=new Vector2(1206,height*1206f/width);
                if(inset)LowerWindowLayout.Bounds((RectTransform)hero.view.transform.parent,.02f,.04f,.98f,.96f);
                hero.SelectTab(3);Canvas.ForceUpdateCanvases();var panel=hero.view.reset;panel.Refresh();panel.Reflow();
                foreach(var row in panel.Rows)
                {
                    if(!string.IsNullOrEmpty(row.Data.ConditionKey))continue;
                    foreach(var text in new[]{row.title,row.description,row.level,row.effect,row.price})
                    {
                        text.ForceMeshUpdate(true,true);
                        Assert.That(text.isTextOverflowing,Is.False,row.Data.Id+" "+text.name+" "+language);
                    }
                    Call(row,"Awake");panel.Refresh();row.info.onClick.Invoke();
                    var popup=InformationPopup.Ensure(hero.view,hero.catalog);popup.RefreshContent();
                    Assert.That(popup.Card.rect.height,Is.LessThanOrEqualTo(((RectTransform)hero.view.dialog.transform).rect.height*.89f));
                    Assert.That(popup.Footer.rect.height,Is.GreaterThan(40));popup.Close();
                    var info=RectTransformUtility.CalculateRelativeRectTransformBounds(row.transform,row.info.transform);
                    var buy=RectTransformUtility.CalculateRelativeRectTransformBounds(row.transform,row.buy.transform);
                    Assert.That(info.max.x<=buy.min.x+.1f||info.min.y>=buy.max.y-.1f,Is.True,"Information and purchase hit areas overlap");
                }
                panel.scroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();
                var last=RectTransformUtility.CalculateRelativeRectTransformBounds(panel.scroll.viewport,panel.Rows.Last().transform);
                Assert.That(last.min.y,Is.EqualTo(panel.scroll.viewport.rect.yMin).Within(1));
                Assert.That(port.commands,Is.Zero);
            });
        }
    }
}
