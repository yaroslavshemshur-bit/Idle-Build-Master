using System;
using System.Collections.Generic;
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
using UnityEngine.EventSystems;

namespace IBM.Tests.EditMode
{
    public sealed partial class PowerChoiceIntegrationTests
    {
        ContentCatalog content;BalanceCatalog balance;VersionStamp versions;
        string originalLanguage,originalPreference;bool hadLanguage;
        [SetUp] public void Setup()
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            content=Compile(asset);versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,asset.contentVersion);
            hadLanguage=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);originalPreference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");originalLanguage=GameLocalization.Language;
        }
        [TearDown] public void RestoreLanguage()
        {
            GameLocalization.SetLanguage(originalLanguage);
            if(hadLanguage)PlayerPrefs.SetString(GameLocalization.PreferenceKey,originalPreference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);
            PlayerPrefs.Save();
        }
        ContentCatalog Compile(GameContentAsset asset)=>asset.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
        GameState State(int count=3,string runId="choice-run",string milestone="location-01.normal-choice")
        {
            var account=new AccountState("power-choice-test");account.DiscoveredStages.Add(content.StartingStageId);
            account.UnlockedPowers.UnionWith(content.Powers.Keys);
            var run=new RunState(runId,content.StartingStageId);
            var mark=new ContentId(milestone);run.TriggeredMilestones.Add(mark);run.PendingPowerChoiceMilestones.Add(mark);
            run.PendingPowerOffer.AddRange(content.Powers.Keys.OrderBy(x=>x).Take(count));
            typeof(RunState).GetProperty("ActivePowerOfferMilestoneId").SetValue(run,mark);
            return new GameState(account,run,new CombatState(),versions,SessionRandomState.Create(55),new OfflineAccountingState());
        }
        static void Call(object value,string method)=>value.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(value,null);
        static void Set(object value,string property,object data)=>value.GetType().GetProperty(property).SetValue(value,data);
        byte[] Encode(GameSession session)=>new UnityJsonSaveCodec().Encode(session.CaptureAtSafePoint(),content);
        ChoosePowerCommand Command(GameSession session,string id,string operation="choice",string context=null)=>
            new ChoosePowerCommand(operation,session.ReadView().Revision,new ContentId(id),context??session.ReadHeroScreen(balance,1).PowerOfferContext);
        [TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)][TestCase(6)][TestCase(7)]
        public void SavedOfferProjectsOneToSevenRealCandidatesWithoutMutation(int count)
        {
            var session=new GameSession(State(count),content);var before=Encode(session);
            var data=session.ReadHeroScreen(balance,1);
            Assert.That(data.PowerCandidates.Select(x=>x.Id),Is.EqualTo(data.PowerOffer));Assert.That(data.PowerCandidates.Count,Is.EqualTo(count));
            Assert.That(data.PowerOfferPoint,Is.EqualTo(73));
            var codec=new UnityJsonSaveCodec();var loaded=new GameSession(codec.Decode(before,content,versions),content);
            Assert.That(loaded.ReadHeroScreen(balance,1).PowerOfferContext,Is.EqualTo(data.PowerOfferContext));
            Assert.That(loaded.ReadHeroScreen(balance,1).PowerOffer,Is.EqualTo(data.PowerOffer));Assert.That(Encode(session),Is.EqualTo(before));
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/PowerChoice/PowerChoicePanel.prefab");
            try
            {
                var panel=root.GetComponent<PowerChoicePanelPresenter>();panel.BindOffer(data);
                Assert.That(panel.cards.Count(x=>x.gameObject.activeSelf),Is.EqualTo(count));
                Assert.That(panel.confirm.interactable,Is.False);Assert.That(panel.SelectedId,Is.Null);
                panel.cards[count-1].button.onClick.Invoke();Assert.That(panel.SelectedId,Is.EqualTo(data.PowerOffer[count-1]));
                Assert.That(Encode(session),Is.EqualTo(before),"Selection must not grant a Power, including the single candidate.");
                panel.Bind(null);Assert.That(panel.cards.Any(x=>x.gameObject.activeSelf),Is.False);Assert.That(panel.confirm.gameObject.activeSelf,Is.False);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        [Test] public void AllRealPowersHaveLocalizedContentAndDedicatedSOPresentation()
        {
            var session=new GameSession(State(),content);
            var catalog=AssetDatabase.LoadAssetAtPath<PowerPresentationCatalog>("Assets/Project/Content/Authoring/Presentation/PowerChoicePresentation.asset");catalog.Validate();
            foreach(var language in new[]{"ru","en"})
            {
                GameLocalization.SetLanguage(language);var table=GameLocalization.ReadTable(language);
                foreach(var id in content.Powers.Keys)
                {
                    var power=session.ReadPowerDescription(id.Value);var card=catalog.Project(power);
                    var index=int.Parse(id.Value.Substring(1));Assert.That(card.Level,Is.EqualTo(1));
                    Assert.That(card.Tier,Is.EqualTo(index<26?1:2+(index-26)/15));
                    var arts=new[]{5,6,19,11,23,16,21,13,24,17,14,20,16,22,25};
                    var iconId=index<26?id.Value:"P"+arts[(index-26)%15].ToString("000");
                    var folder=int.Parse(iconId.Substring(1))<=10?"PowerIcons":"ContentExpansion";
                    var expected=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/"+folder+"/power_"+iconId+".png");
                    Assert.That(expected,Is.Not.Null);Assert.That(catalog.IconFor(id.Value),Is.SameAs(expected));
                    Assert.That(table.ContainsKey(id.Value),Is.True);
                    foreach(var effect in power.Effects)Assert.That(table.ContainsKey(effect.Id.Value+".format"),Is.True);
                    string description=card.Description;
                    Assert.That(description,Does.Not.Contain("{"));Assert.That(description,Does.Not.Contain("preview"));Assert.That(description,Does.Not.Contain(".format"));
                }
            }
        }
        [Test] public void EffectNumbersAndExpDescriptionsFollowActualGameSO()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            var copy=UnityEngine.Object.Instantiate(source);
            try
            {
                var effect=copy.effects.Single(x=>x.id=="P005.stun");effect.probability=.37;effect.durationSeconds=2.5;effect.cooldownSeconds=4;
                copy.effects.Single(x=>x.id=="P001.strength").magnitude.coefficient="17000000";
                copy.powerExpModifiers.Single(x=>x.powerId=="P009").multiplier.coefficient="9000000";
                var session=new GameSession(State(),Compile(copy));GameLocalization.SetLanguage("en");
                Assert.That(PowerDescriptionText.Format(session.ReadPowerDescription("P005")),Does.Contain("37%").And.Contain("2.5s").And.Contain("4s"));
                Assert.That(PowerDescriptionText.Format(session.ReadPowerDescription("P001")),Does.Contain("×17"));
                Assert.That(PowerDescriptionText.Format(session.ReadPowerDescription("P009")),Does.Contain("EXP income ×9"));
            }
            finally{UnityEngine.Object.DestroyImmediate(copy);}
        }
        [Test] public void PresentationSetsAreSwappableWithFallbackAndNoMechanicalChange()
        {
            var asset=AssetDatabase.LoadAssetAtPath<PowerPresentationCatalog>("Assets/Project/Content/Authoring/Presentation/PowerChoicePresentation.asset");
            var copy=UnityEngine.Object.Instantiate(asset);var session=new GameSession(State(),content);var before=Encode(session);
            try
            {
                var icon=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset").Sprite("exp");
                copy.entries=new[]{new PowerPresentationCatalog.Entry{powerId="P001",icon=icon,style=4,displayedLevel=12}};copy.Validate();
                var power=session.ReadPowerDescription("P001");var card=copy.Project(power);
                Assert.That(copy.IconFor("P001"),Is.SameAs(icon));Assert.That(card.Tier,Is.EqualTo(4));Assert.That(card.Level,Is.EqualTo(12));
                Assert.That(copy.IconFor("P002"),Is.SameAs(copy.fallbackIcon));Assert.That(copy.Project(session.ReadPowerDescription("P002")).Tier,Is.EqualTo(1));
                Assert.That(asset.Project(power).Level,Is.EqualTo(1));Assert.That(Encode(session),Is.EqualTo(before));
                copy.entries=new[]{copy.entries[0],copy.entries[0]};Assert.Throws<InvalidOperationException>(()=>copy.Validate());
            }
            finally{UnityEngine.Object.DestroyImmediate(copy);}
        }
        [Test] public void ChoiceIsAtomicAndDuplicateCommandsGrantOnlyOnce()
        {
            var session=new GameSession(State(),content);var command=Command(session,"P001");
            Assert.That(session.Execute(command).Status,Is.EqualTo(CommandStatus.Applied));var once=Encode(session);
            Assert.That(session.Execute(command).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            Assert.That(session.Execute(Command(session,"P001","second",command.ExpectedOfferContext)).Status,Is.EqualTo(CommandStatus.Rejected));
            Assert.That(Encode(session),Is.EqualTo(once));Assert.That(session.ReadHeroScreen(balance,1).OwnedPowers,Is.EqualTo(new[]{"P001"}));
            var codec=new UnityJsonSaveCodec();var loaded=codec.Decode(once,content,versions);
            Assert.That(loaded.Run.OwnedPowers,Does.Contain(new ContentId("P001")));Assert.That(loaded.Run.PendingPowerOffer,Is.Empty);
        }
        [Test] public void OldRunMilestoneOrCandidateSetCannotChooseOverlappingPower()
        {
            string context=new GameSession(State(),content).ReadHeroScreen(balance,1).PowerOfferContext;
            foreach(var state in new[]{State(runId:"new-run"),State(milestone:"location-01.special-choice"),State(7)})
            {
                var session=new GameSession(state,content);var before=Encode(session);
                Assert.That(session.Execute(Command(session,"P001",context:context)).Reason,Is.EqualTo("StalePowerOffer"));Assert.That(Encode(session),Is.EqualTo(before));
            }
            var current=new GameSession(State(),content);
            Assert.That(current.Execute(Command(current,"P010")).Reason,Is.EqualTo("PowerNotOffered"));
        }
        [Test] public void OfferAndLiveChoiceDoNotPauseCombatAndVitalityTransitionKeepsHpRatio()
        {
            var session=new GameSession(State(4),content);
            var loop=new CatalogGameplayLoop(session,content,balance,new NearestCombatTargetPolicy(),new WeightedPowerOfferPolicy(content,balance),
                new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance)),HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,0,1,2,3,10000);
            string context=session.ReadHeroScreen(balance,1).PowerOfferContext;
            loop.Advance(SimDuration.FromSeconds(.1));long before=session.CombatMicroseconds;
            Assert.That(before,Is.GreaterThan(0));Assert.That(session.ReadHeroScreen(balance,1).PowerOfferContext,Is.EqualTo(context));
            var hero=session.CaptureAtSafePoint().Combat.Actors.Single(x=>x.IsHero);
            var transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(content,balance),new RelativeCombatClockAdjustment(balance,0,1));
            Assert.That(session.Execute(Command(session,"P004",context:context),transition).Status,Is.EqualTo(CommandStatus.Applied));
            var after=session.CaptureAtSafePoint().Combat.Actors.Single(x=>x.IsHero);
            var snapshot=session.CaptureAtSafePoint();
            var expected=new CatalogHeroStatSnapshotProvider(content,balance).Resolve(snapshot.Run,snapshot.Combat,snapshot.Account).MaxHp;
            Assert.That(after.MaxHp,Is.EqualTo(expected));Assert.That(after.MaxHp.CompareTo(hero.MaxHp),Is.GreaterThan(0));
            Assert.That(after.Hp.Divide(after.MaxHp).ToBoundedDouble(),Is.EqualTo(hero.Hp.Divide(hero.MaxHp).ToBoundedDouble()).Within(.00001));
            loop.Advance(SimDuration.FromSeconds(.1));Assert.That(session.CombatMicroseconds,Is.GreaterThan(before));
        }
        sealed class FailedTransition:IEquipmentTransitionPolicy
        {public void Apply(GameState before,GameState after,string slot)=>throw new InvalidOperationException("Injected transition failure");}
        [Test] public void FailedChoiceTransitionDoesNotConsumeOfferOrGrantPower()
        {
            var source=State();var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(source).Combat;
            var session=new GameSession(new GameState(source.Account,source.Run,combat,versions,source.Random,source.Offline),content);var before=Encode(session);
            Assert.Throws<InvalidOperationException>(()=>session.Execute(Command(session,"P001"),new FailedTransition()));Assert.That(Encode(session),Is.EqualTo(before));
        }
        sealed class Port:IHeroScreenPort,IContextualPowerChoicePort,IPowersBrowserScreenPort
        {
            public GameSession session;public BalanceCatalog balance;public int calls,saves;public bool reject;
            public HeroScreenData Read(int mode)=>session.ReadHeroScreen(balance,mode);
            public PowersBrowserScreenData ReadPowersBrowser()=>session.ReadPowersBrowser();
            public CommandResult Buy(PrimaryStatKind stat,long count)=>throw new InvalidOperationException("Choice must block purchases.");
            public CommandResult AutoPush(bool value)=>throw new InvalidOperationException("Choice must block Auto Push.");
            public CommandResult Choose(string id)=>throw new InvalidOperationException("Use saved offer context.");
            public CommandResult Choose(string context,string id)
            {
                calls++;
                if(reject)return new CommandResult(CommandStatus.Rejected,session.ReadView().Revision,"InjectedFailure");
                var result=session.Execute(new ChoosePowerCommand(Guid.NewGuid().ToString(),session.ReadView().Revision,new ContentId(id),context));
                if(result.Status==CommandStatus.Applied)saves++;return result;
            }
        }
        void WithHero(Action<HeroScreenPresenter,Port> action)
        {
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");
            try
            {
                var hero=root.GetComponentInChildren<HeroScreenPresenter>(true);hero.combatFeedback=null;hero.settingsRuntime=null;
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
                ((RectTransform)root.transform).sizeDelta=new Vector2(1206,2622);
                root.transform.localScale=Vector3.one;
                Call(hero,"Awake");var port=new Port{session=new GameSession(State(),content),balance=balance};hero.Bind(port);action(hero,port);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        [Test] public void DeferredOfferPreservesSelectionAndUsesOnlySeparateConfirmation()
        {
            WithHero((hero,port)=>
            {
                var panel=hero.view.powerChoice;Assert.That(panel.gameObject.activeSelf,Is.True);Assert.That(hero.view.dialog.activeSelf,Is.False);
                panel.cards[1].button.onClick.Invoke();string id=panel.SelectedId;
                hero.view.tabs[0].onClick.Invoke();Call(hero,"Refresh");Assert.That(panel.gameObject.activeSelf,Is.False);
                hero.view.tabs[2].onClick.Invoke();
                Assert.That(panel.gameObject.activeSelf,Is.True);Assert.That(hero.view.powersBrowser.gameObject.activeSelf,Is.False);Assert.That(port.calls,Is.Zero);
                // A changing state revision must not count as a new offer.
                port.session.Execute(new SetAutoPushCommand("tick",port.session.ReadView().Revision,true));Call(hero,"Refresh");
                GameLocalization.SetLanguage(GameLocalization.Language=="ru"?"en":"ru");Call(hero,"RefreshLanguage");
                Assert.That(panel.SelectedId,Is.EqualTo(id));Assert.That(panel.confirm.interactable,Is.True);
                panel.confirm.onClick.Invoke();panel.confirm.onClick.Invoke();
                Assert.That(port.calls,Is.EqualTo(1));Assert.That(port.saves,Is.EqualTo(1));Assert.That(port.Read(1).OwnedPowers,Is.EqualTo(new[]{id}));
                Assert.That(panel.gameObject.activeSelf,Is.False);Assert.That(hero.view.panel.gameObject.activeSelf,Is.True);
            });
        }
        [Test] public void InfoReturnsToSameSelectionAndViewStateRestoresOnlyMatchingOffer()
        {
            WithHero((hero,port)=>
            {
                var panel=hero.view.powerChoice;panel.cards[1].button.onClick.Invoke();string id=panel.SelectedId;
                panel.Reflow();panel.scroll.verticalNormalizedPosition=.35f;panel.cards[0].info.onClick.Invoke();
                Assert.That(hero.view.dialog.activeSelf,Is.True);Assert.That(hero.view.dialogConfirm.gameObject.activeSelf,Is.False);
                Assert.That(hero.view.powerInfo.gameObject.activeSelf,Is.True);
                Assert.That(hero.view.powerInfo.icon.sprite,Is.SameAs(panel.catalog.presentation.IconFor(panel.Data[0].Id)));
                Assert.That(hero.view.dialogBody.gameObject.activeSelf,Is.False);
                GameLocalization.SetLanguage(GameLocalization.Language=="ru"?"en":"ru");Call(hero,"RefreshLanguage");panel.Reflow();
                Assert.That(hero.view.dialogBody.text,Is.EqualTo(panel.Data[0].Description));
                Assert.That(hero.view.powerInfo.body.text,Does.Contain(panel.Data[0].Description));
                var saved=JsonUtility.FromJson<GameplayViewState>(JsonUtility.ToJson(hero.CaptureView()));
                hero.view.dialogClose.onClick.Invoke();Assert.That(panel.SelectedId,Is.EqualTo(id));Assert.That(panel.scroll.verticalNormalizedPosition,Is.EqualTo(.35f).Within(.01));
                hero.Bind(port);hero.RestoreView(saved);Assert.That(panel.SelectedId,Is.EqualTo(id));Assert.That(hero.view.dialog.activeSelf,Is.True);
                port.session=new GameSession(State(runId:"different-run"),content);hero.Bind(port);hero.RestoreView(saved);
                Assert.That(panel.SelectedId,Is.Null);Assert.That(hero.view.dialog.activeSelf,Is.False);Assert.That(port.calls,Is.Zero);
            });
        }
        [Test] public void PointerRebindAndFreshReadRejectStaleConfirmationAndAllowFailureRetry()
        {
            WithHero((hero,port)=>
            {
                var panel=hero.view.powerChoice;panel.cards[0].button.onClick.Invoke();
                var guard=panel.confirm.GetComponent<PowerChoiceInputGuard>();guard.OnPointerDown(new PointerEventData(null){button=PointerEventData.InputButton.Left});
                panel.SelectId("P002");panel.confirm.onClick.Invoke();Assert.That(port.calls,Is.Zero);
                port.session=new GameSession(State(7),content);panel.confirm.onClick.Invoke();Assert.That(port.calls,Is.Zero);Assert.That(panel.SelectedId,Is.Null);
                panel.cards[0].button.onClick.Invoke();port.reject=true;panel.confirm.onClick.Invoke();
                Assert.That(panel.error.gameObject.activeSelf,Is.True);Assert.That(panel.confirm.interactable,Is.True);Assert.That(port.saves,Is.Zero);
                port.reject=false;panel.confirm.onClick.Invoke();Assert.That(port.saves,Is.EqualTo(1));
            });
        }
        [Test] public void CombatTickProjectionDoesNotRebindTheOpenChoice()
        {
            WithHero((hero,port)=>
            {
                var panel=hero.view.powerChoice;panel.cards[0].button.onClick.Invoke();panel.Reflow();
                string id=panel.SelectedId;int version=panel.InputVersion;
                var session=new GameSession(State(),content);
                var loop=new CatalogGameplayLoop(session,content,balance,new NearestCombatTargetPolicy(),new WeightedPowerOfferPolicy(content,balance),
                    new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance)),HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,0,1,2,3,10000);
                loop.Advance(SimDuration.FromSeconds(.1));var first=session.ReadHeroScreen(balance,1);long before=session.CombatMicroseconds;
                loop.Advance(SimDuration.FromSeconds(2));var second=session.ReadHeroScreen(balance,1);
                Assert.That(session.CombatMicroseconds,Is.GreaterThan(before));Assert.That(second.PowerOfferContext,Is.EqualTo(first.PowerOfferContext));
                foreach(var data in new[]{first,second})
                {
                    typeof(HeroScreenPresenter).GetField("model",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(hero,data);
                    Call(hero,"PowerChoice");Assert.That(panel.SelectedId,Is.EqualTo(id));Assert.That(panel.InputVersion,Is.EqualTo(version));
                }
            });
        }
        [TestCase(1206,1122,"ru")][TestCase(1206,918,"en")][TestCase(680,825,"ru")][TestCase(680,825,"en")]
        public void SevenCandidateGeometryKeepsConfirmationOutsideScrollAndLastCardReachable(int width,int height,string language)
        {
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/PowerChoice/PowerChoicePanel.prefab");
            try
            {
                GameLocalization.SetLanguage(language);var rect=(RectTransform)root.transform;
                rect.anchorMin=rect.anchorMax=Vector2.zero;rect.sizeDelta=new Vector2(width,height);rect.localScale=Vector3.one;
                var panel=root.GetComponent<PowerChoicePanelPresenter>();panel.BindOffer(new GameSession(State(7),content).ReadHeroScreen(balance,1));
                panel.SelectId("P005");panel.Reflow();
                Assert.That(panel.scroll.viewport.rect.height,Is.GreaterThan(100));
                var confirm=(RectTransform)panel.confirm.transform;
                Assert.That(panel.scroll.viewport.anchoredPosition.y-panel.scroll.viewport.rect.height,Is.GreaterThan(confirm.anchoredPosition.y));
                Assert.That(confirm.anchoredPosition.y-confirm.rect.height,Is.GreaterThanOrEqualTo(-height));
                panel.scroll.verticalNormalizedPosition=0;
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(panel.scroll.viewport,panel.cards[6].transform);
                Assert.That(bounds.min.y,Is.EqualTo(panel.scroll.viewport.rect.yMin).Within(1));
                Assert.That(panel.confirmText.text,Is.EqualTo(GameLocalization.Text("power.choice.confirm")));
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
    }
}
