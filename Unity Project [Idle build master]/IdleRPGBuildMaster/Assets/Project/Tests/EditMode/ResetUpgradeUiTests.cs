using System;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
namespace IBM.Tests.EditMode
{
    public sealed partial class ResetUpgradeIntegrationTests
    {
        sealed class ResetPort:IHeroScreenPort,IResetScreenPort
        {
            public GameSession session;public BalanceCatalog balance;public int commands;
            public HeroScreenData Read(int mode)=>session.ReadHeroScreen(balance,mode);
            public ResetScreenSnapshot ReadResetScreen()=>session.ReadResetScreen();
            public CommandResult PurchaseResetUpgrade(string run,string id,int batch,int level)
            {commands++;return session.Execute(new PurchaseResetUpgradeCommand(Guid.NewGuid().ToString("N"),session.ReadView().Revision,run,id,batch,level),purchaseBalance:balance);}
            public CommandResult Buy(PrimaryStatKind stat,long count)=>throw new InvalidOperationException("Unexpected stat purchase.");
            public CommandResult AutoPush(bool value)=>throw new InvalidOperationException("Unexpected Auto Push change.");
            public CommandResult Choose(string id)=>session.Execute(new ChoosePowerCommand(Guid.NewGuid().ToString("N"),session.ReadView().Revision,new ContentId(id)));
        }
        static void Call(object target,string name)=>target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,null);
        void WithResetHero(Action<HeroScreenPresenter,ResetPort> action)
        {
            string old=GameLocalization.Language,preference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");bool had=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");
            try
            {
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;root.transform.localScale=Vector3.one;((RectTransform)root.transform).sizeDelta=new Vector2(1206,2622);
                var hero=root.GetComponentInChildren<HeroScreenPresenter>(true);hero.combatFeedback=null;hero.settingsRuntime=null;
                Call(hero,"Awake");Call(hero.view.reset,"Awake");
                var port=new ResetPort{session=new GameSession(State(),content),balance=balance};hero.Bind(port);action(hero,port);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);GameLocalization.SetLanguage(old);
                if(had)PlayerPrefs.SetString(GameLocalization.PreferenceKey,preference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);PlayerPrefs.Save();
            }
        }
        [Test] public void ProductionBottomResetShowsRealEconomyAndSendsStablePurchaseIdBatch()
        {
            WithResetHero((hero,port)=>
            {
                hero.view.tabs[3].onClick.Invoke();var panel=hero.view.reset;panel.Reflow();
                Assert.That(hero.SelectedTab,Is.EqualTo(3));Assert.That(panel.gameObject.activeSelf,Is.True);Assert.That(panel.Rows.Count,Is.EqualTo(17));
                Assert.That(panel.Data.Balance,Is.EqualTo(UiNumber.Format(port.session.ReadResetScreen().Balance)));
                Assert.That(panel.Rows.Select(x=>x.Data.Id),Is.EqualTo(ResetRules.All.Select(x=>x.Id)));
                panel.modeButtons[1].onClick.Invoke();Assert.That(panel.Batch,Is.EqualTo(10));
                foreach(var row in panel.Rows)Call(row,"Awake");
                panel.Refresh();panel.Rows[0].buy.onClick.Invoke();
                Assert.That(ResetRules.Level(port.session.CaptureAtSafePoint().Account,"exp"),Is.EqualTo(10));Assert.That(port.commands,Is.EqualTo(1));
                Assert.That(hero.ShowResetPreview(panel.Data),Is.False);Assert.That(panel.ModeIndex,Is.EqualTo(1));
            });
        }
        [Test] public void ResetContextSurvivesTicksPurchasesLanguageNavigationAndCodecViewRestore()
        {
            WithResetHero((hero,port)=>
            {
                hero.SelectTab(3);var panel=hero.view.reset;panel.SelectMode(2);panel.Reflow();panel.scroll.verticalNormalizedPosition=.4f;
                var rows=panel.Rows.ToArray();var before=panel.Data;Loop(port.session).Advance(SimDuration.FromSeconds(.1));Call(hero,"Refresh");panel.Reflow();
                Assert.That(panel.Data,Is.SameAs(before));Assert.That(panel.Rows,Is.EqualTo(rows));Assert.That(panel.ModeIndex,Is.EqualTo(2));Assert.That(panel.scroll.verticalNormalizedPosition,Is.EqualTo(.4f).Within(.01));
                port.session.Execute(Buy(port.session,"exp"));Call(hero,"Refresh");panel.Reflow();
                Assert.That(panel.ModeIndex,Is.EqualTo(2));Assert.That(panel.scroll.verticalNormalizedPosition,Is.EqualTo(.4f).Within(.01));
                foreach(string lang in new[]{"ru","en"}){GameLocalization.SetLanguage(lang);panel.Refresh();panel.Reflow();Assert.That(panel.ModeIndex,Is.EqualTo(2));}
                hero.SelectTab(0);hero.SelectTab(3);Assert.That(panel.ModeIndex,Is.EqualTo(2));
                var view=JsonUtility.FromJson<GameplayViewState>(JsonUtility.ToJson(hero.CaptureView()));
                port.session=new GameSession(new UnityJsonSaveCodec().Decode(Encode(port.session),content,versions),content);hero.Bind(port);hero.RestoreView(view);panel.Reflow();
                Assert.That(hero.SelectedTab,Is.EqualTo(3));Assert.That(panel.ModeIndex,Is.EqualTo(2));Assert.That(panel.scroll.verticalNormalizedPosition,Is.EqualTo(view.resetScroll).Within(.01));
                port.session.Execute(new StartNewRunCommand("ui-next",port.session.ReadView().Revision,"ui-new-run",99,DateTime.UtcNow));Call(hero,"Refresh");
                Assert.That(panel.ModeIndex,Is.Zero);hero.RestoreView(view);Assert.That(panel.ModeIndex,Is.Zero);
            });
        }
        [Test] public void PrepareIsReadOnlyAndPendingChoiceDoesNotBlockThePreparationRoute()
        {
            WithResetHero((hero,port)=>
            {
                hero.SelectTab(3);var panel=hero.view.reset;var bytes=Encode(port.session);
                panel.prepare.onClick.Invoke();Assert.That(hero.view.dialog.activeSelf,Is.True);Assert.That(hero.view.dialogBody.text,Is.EqualTo(GameLocalization.Text("reset.preparation.pending")));
                Assert.That(Encode(port.session),Is.EqualTo(bytes));int prepares=0;hero.ResetPreparationRequested+=()=>prepares++;
                panel.prepare.onClick.Invoke();Assert.That(prepares,Is.EqualTo(1));Assert.That(Encode(port.session),Is.EqualTo(bytes));
                var state=port.session.CaptureAtSafePoint();var milestone=content.Locations.Values.SelectMany(l=>l.Milestones).First(m=>m.Kind==ProgressMilestoneKind.PowerChoice);
                state.Account.UnlockedPowers.UnionWith(milestone.FixedOfferOptions);state.Run.TriggeredMilestones.Add(milestone.Id);state.Run.PendingPowerChoiceMilestones.Add(milestone.Id);
                state.Run.PendingPowerOffer.Add(milestone.FixedOfferOptions[0]);Set(state.Run,"ActivePowerOfferMilestoneId",milestone.Id);port.session=new GameSession(state,content);Call(hero,"Refresh");
                panel.prepare.onClick.Invoke();hero.SelectTab(3);Assert.That(prepares,Is.EqualTo(2));
                Assert.That(port.session.ReadHeroScreen(balance,1).PowerOffer.Count,Is.EqualTo(1));
                Assert.That(panel.gameObject.activeSelf,Is.True);Assert.That(port.commands,Is.Zero);
            });
        }
        [Test] public void PointerGuardRejectsSnapshotOrBatchRebindBeforeClick()
        {
            var obj=new GameObject("reset-guard");try
            {
                var guard=obj.AddComponent<ResetPurchaseGuard>();guard.Bind("run:exp:level0:batch1");guard.OnPointerDown(null);guard.Bind("run:exp:level1:batch1");
                Assert.That(guard.Consume(),Is.False);guard.OnPointerDown(null);Assert.That(guard.Consume(),Is.True);
                guard.OnPointerDown(null);guard.Bind("run:exp:level1:batch10");Assert.That(guard.Consume(),Is.False);
            }finally{UnityEngine.Object.DestroyImmediate(obj);}
        }
        [TestCase(1206,1180,"ru")] [TestCase(1206,940,"en")] [TestCase(680,825,"ru")] [TestCase(680,825,"en")]
        public void ResetRealDataGeometryHasScrollableLastRowAndPermanentScrollbar(int width,int height,string language)
        {
            WithResetHero((hero,port)=>
            {
                hero.SelectTab(3);var panel=hero.view.reset;GameLocalization.SetLanguage(language);((RectTransform)panel.transform).sizeDelta=new Vector2(width,height);panel.Refresh();panel.Reflow();
                Assert.That(panel.scroll.viewport.rect.height,Is.GreaterThan(40));Assert.That(((RectTransform)panel.scroll.verticalScrollbar.transform).rect.width,Is.EqualTo(48));
                Assert.That(panel.scroll.verticalScrollbarVisibility,Is.EqualTo(ScrollRect.ScrollbarVisibility.Permanent));panel.scroll.verticalNormalizedPosition=0;
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(panel.scroll.viewport,panel.Rows[panel.Rows.Count-1].transform);
                Assert.That(bounds.min.y,Is.EqualTo(panel.scroll.viewport.rect.yMin).Within(1));Assert.That(panel.prepare.transform.parent,Is.Not.SameAs(panel.scroll.content));
                Assert.That(panel.Rows.All(x=>x.icon.sprite!=null&&x.priceIcon.sprite!=null),Is.True);Assert.That(port.commands,Is.Zero);
                var unlocked=panel.Rows.Where(row=>string.IsNullOrEmpty(row.Data.ConditionKey)).ToArray();
                var compactSize=new Vector2(72,72);
                Assert.That(unlocked.Where(row=>row.icon.rectTransform.rect.size==compactSize).Select(row=>row.Data.Id),
                    Is.EquivalentTo(new[]{"exp","item-stats"}));
                var regular=unlocked.Where(row=>row.Data.Id!="exp"&&row.Data.Id!="item-stats").ToArray();
                Assert.That(regular,Is.Not.Empty);
                foreach(var row in regular)
                {
                    bool narrow=((RectTransform)row.transform).rect.width<940;
                    Assert.That(row.icon.rectTransform.rect.size,Is.EqualTo(narrow?new Vector2(100,94):new Vector2(106,100)),row.Data.Id);
                }
                foreach(var row in unlocked)
                    Assert.That(((RectTransform)row.transform.Find("InformationGlyph")).rect.size,Is.EqualTo(new Vector2(28,28)),row.Data.Id);
            });
        }
        [Test] public void AuthoredTuningIsIndependentIdempotentValidatedAndChangesRealPriceAndEffect()
        {
            var asset=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Resources/ResetBalanceTuning.asset");Assert.That(asset,Is.Not.Null);
            var tuning=ResetTuning.Compile(asset.Compile());Assert.That(tuning.Hash,Is.EqualTo(ResetTuning.Compile(asset.Compile()).Hash));
            foreach(var row in tuning.Upgrades){var baseline=ResetTuning.Baseline.Find(row.Id);Assert.That(row.BasePrice,Is.EqualTo(baseline.BasePrice),row.Id);Assert.That(row.Ratio,Is.EqualTo(baseline.Ratio),row.Id);Assert.That(row.Cap,Is.EqualTo(baseline.Cap),row.Id);}
            var copy=UnityEngine.Object.Instantiate(asset);try
            {
                var so=new SerializedObject(copy);var parameters=so.FindProperty("parameters");
                for(int i=0;i<parameters.arraySize;i++)
                {var p=parameters.GetArrayElementAtIndex(i);string id=p.FindPropertyRelative("id").stringValue;if(id=="reset.price.exp"||id=="reset.effect.exp"){p.FindPropertyRelative("coefficient").stringValue="2";p.FindPropertyRelative("exponent").stringValue="0";}}
                so.ApplyModifiedPropertiesWithoutUndo();var changed=ResetTuning.Compile(copy.Compile());var state=State(2);var session=new GameSession(state,content,changed);
                Assert.That(session.Execute(Buy(session,"exp")).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(session.CaptureAtSafePoint().Account.ResetPoints.IsZero,Is.True);
                Assert.That(ResetRules.ExpFactor(session.CaptureAtSafePoint().Account),Is.EqualTo(GameNumber.FromInt64(2)));
                var decoded=new UnityJsonSaveCodec().Decode(Encode(session),content,versions);Assert.Throws<IncompatibleSaveException>(()=>new GameSession(decoded,content,tuning));
                Assert.That(new GameSession(decoded,content,changed).ReadResetScreen().Upgrades[0].Current.Value,Is.EqualTo(GameNumber.FromInt64(2)));
            }finally{UnityEngine.Object.DestroyImmediate(copy);}
        }
    }
}
