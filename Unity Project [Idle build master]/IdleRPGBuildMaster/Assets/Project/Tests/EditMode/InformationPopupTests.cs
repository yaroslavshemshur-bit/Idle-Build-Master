using System;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Tests.EditMode
{
    public sealed class InformationPopupTests
    {
        GameObject root;HeroScreenPresenter hero;HeroScreenView view;string language;
        [SetUp] public void SetUp()
        {
            language=GameLocalization.Language;
            root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;root.transform.localScale=Vector3.one;
            ((RectTransform)root.transform).sizeDelta=new Vector2(1206,2622);
            hero=root.GetComponentInChildren<HeroScreenPresenter>(true);view=hero.view;
            hero.combatFeedback=null;hero.settingsRuntime=null;
            typeof(HeroScreenPresenter).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hero,null);
            Canvas.ForceUpdateCanvases();
        }
        [TearDown] public void TearDown(){UnityEngine.Object.DestroyImmediate(root);GameLocalization.SetLanguage(language);}
        InformationPopup Popup()=>InformationPopup.Ensure(view,hero.catalog);
        static void Set(object o,string name,object value)=>o.GetType().GetProperty(name).SetValue(o,value);
        static void Model(HeroScreenPresenter h,HeroScreenData data)=>typeof(HeroScreenPresenter).GetField("model",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(h,data);
        [Test, Category("R105FormattingTests")] public void WeaponCardAndInspectionDisplayFractionalAttacksPerSecond()
        {
            GameLocalization.SetLanguage("ru");
            var gear=AssetDatabase.LoadAssetAtPath<EquipmentScreenCatalog>("Assets/Project/Content/Authoring/Presentation/EquipmentScreenCatalog.asset");
            var prefab=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/EquipmentScreen/EquipmentCard.prefab");
            try
            {
                var card=prefab.GetComponent<EquipmentCardView>();
                var item=new EquippedItemData("Weapon","procedural-weapon",1,17,ItemRarity.Legendary,true,
                    new[]{new EquipmentStatData(CombatStat.AttackFrequency,GameNumber.Create(45,-3))},Array.Empty<string>());
                card.Bind(gear,gear.slots.Single(x=>x.id=="Weapon"),item);
                Assert.That(card.statValues[0].text,Is.EqualTo("+0,045"));
                Popup().Show("weapon",card.Information);
                Assert.That(Popup().Data.Parameters.Last().Value,Is.EqualTo("+0,045"));
            }
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
        }
        [Test, Category("R105FormattingTests")] public void AttackSpeedFormulaLocalizesItsCoefficients()
        {
            GameLocalization.SetLanguage("ru");
            var balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            var primary=new PrimaryAttributes(GameNumber.One,GameNumber.One,GameNumber.One,GameNumber.One);
            var bonus=new StatModifier(CombatStat.AttackFrequency,StatModifierKind.Flat,GameNumber.Create(45,-3));
            var resolver=new CombatStatResolver(primary,balance,new[]{bonus});
            var formulas=new string[8];
            formulas[7]=resolver.DescribeFrequency(out var scale,out var frequency);
            var data=new HeroScreenData();
            Set(data,"DerivedFormulas",formulas);
            Set(data,"AttackSpeedRatingScale",scale);
            Set(data,"FlatAttackFrequency",frequency);
            Set(data,"StatSources",Array.Empty<HeroStatSource>());
            Model(hero,data);

            hero.ShowStatInformation(7,true);

            var formula=Popup().Data.Parameters.Single(x=>x.Key==GameLocalization.Text("stat.formula")).Value;
            Assert.That(formula,Does.Contain("log₂(2 ×"));
            Assert.That(formula,Does.EndWith("+ 0,045"));
        }
        [TestCase(1206,2622,"ru",false)][TestCase(1080,1920,"en",false)]
        [TestCase(1206,2622,"en",true)][TestCase(1080,1920,"ru",true)]
        public void LongContentFitsSafeAreaAndLeavesCloseControlsOutsideScroll(int width,int height,string lang,bool inset)
        {
            GameLocalization.SetLanguage(lang);
            ((RectTransform)root.transform).sizeDelta=new Vector2(1206,height*1206f/width);
            if(inset)LowerWindowLayout.Bounds((RectTransform)view.transform.parent,.02f,.04f,.98f,.96f);
            Canvas.ForceUpdateCanvases();
            var content=new InformationContent(string.Join(" ",Enumerable.Repeat("Очень длинный заголовок Long title",12)),string.Join("\n",Enumerable.Repeat("Длинное описание Long description with wrapping",35)),null){Source=new string('W',150)};
            for(int i=0;i<12;i++)content.Add("Длинный параметр Long parameter "+i,"1234567890 / 9876543210");
            var popup=Popup();popup.Show("long",()=>content);Canvas.ForceUpdateCanvases();popup.RefreshContent();
            Assert.That(popup.Card.rect.width,Is.LessThanOrEqualTo(((RectTransform)view.dialog.transform).rect.width));
            Assert.That(popup.Card.rect.height,Is.LessThanOrEqualTo(((RectTransform)view.dialog.transform).rect.height*.89f));
            Assert.That(popup.Content.rect.height,Is.GreaterThan(popup.Viewport.rect.height));
            var corners=new Vector3[4];popup.Viewport.GetWorldCorners(corners);float viewportBottom=corners[0].y;
            popup.Footer.GetWorldCorners(corners);Assert.That(corners[1].y,Is.LessThan(viewportBottom));
            Assert.That(popup.GetComponentsInChildren<TMP_Text>().All(t=>t.overflowMode!=TextOverflowModes.Ellipsis&&t.overflowMode!=TextOverflowModes.Truncate),Is.True);
            popup.Scroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();
            Assert.That(popup.Scroll.verticalNormalizedPosition,Is.EqualTo(0).Within(.001));
        }
        [Test] public void ReopenResetsOldDataAndScrollWhileLiveUpdatePreservesPosition()
        {
            var popup=Popup();var content=new InformationContent("First",new string('W',3000),hero.catalog.Sprite("str")){Source="source"};content.Add("key","value");
            popup.Show("one",()=>content);popup.Scroll.verticalNormalizedPosition=.4f;
            content.Description+=" changed";popup.RefreshContent();Assert.That(popup.Scroll.verticalNormalizedPosition,Is.EqualTo(.4f).Within(.01));
            popup.Close();Assert.That(view.dialog.activeSelf,Is.False);Assert.That(popup.Data,Is.Null);
            popup.Show("two",()=>new InformationContent("Second","Short"));
            Assert.That(popup.Data.Source,Is.Null);Assert.That(popup.Data.Parameters,Is.Empty);Assert.That(popup.Content.anchoredPosition.y,Is.EqualTo(0).Within(.01));
            Assert.That(view.dialogTitle.text,Is.EqualTo("Second"));
            Assert.That(popup.transform.Find("InformationPopup/Body/BodyViewport/Content/ParametersPanel").gameObject.activeSelf,Is.False);
        }
        [Test] public void EffectExpirationDoesNotSwitchToAnotherApplicationAndNeverCommandsGameplay()
        {
            var first=new EffectData("P005.stun",1,1.2,12,100,2,"hero");
            var actor=new ActorState{InstanceId=7};
            var data=new HeroScreenData();Set(data,"EncounterId","encounter");Set(data,"EncounterActive",true);Set(data,"PowerOffer",new string[0]);
            Set(data,"Actors",new[]{new ActorData(actor,false,0,new System.Collections.Generic.List<EffectData>{first})});Model(hero,data);
            hero.ShowEffectInformation(7,first);var popup=Popup();
            Assert.That(popup.Data.Parameters[1].Value,Does.Contain(1.2.ToString("0.0",UiNumber.Culture(GameLocalization.Language))));
            Set(data,"Actors",new[]{new ActorData(actor,false,0,new System.Collections.Generic.List<EffectData>{new EffectData("P005.stun",1,.6,12,100,2,"hero")})});popup.RefreshContent();
            Assert.That(popup.Data.Parameters[1].Value,Does.Contain(0.6.ToString("0.0",UiNumber.Culture(GameLocalization.Language))));
            var other=new EffectData("P005.stun",1,9,13,200,9,"hero");
            Set(data,"Actors",new[]{new ActorData(actor,false,0,new System.Collections.Generic.List<EffectData>{other})});popup.RefreshContent();
            Assert.That(popup.Data.Parameters[1].Value,Is.EqualTo(GameLocalization.Text("info.ended")));
            Assert.That(popup.Data.Parameters[0].Value,Does.Contain(2.0.ToString("0.#",UiNumber.Culture(GameLocalization.Language))+GameLocalization.Text("seconds.short")));
            Assert.That(view.dialog.activeSelf,Is.True);
        }
        [Test] public void CloseRoutesOnlyClosePopupAndConsumeCancel()
        {
            var popup=Popup();foreach(var path in new[]{"InformationPopup/Header/Close","InformationPopup/Body/Acknowledge",""})
            {
                popup.Show("x",()=>new InformationContent("Title","Body"));
                (path==""?popup.GetComponent<Button>():popup.transform.Find(path).GetComponent<Button>()).onClick.Invoke();
                Assert.That(view.dialog.activeSelf,Is.False);Assert.That(InformationPopup.BlocksCancel,Is.True);
            }
        }
        [Test] public void ConfirmationRunsOnlyFromTheActionButton()
        {
            var popup=Popup();
            int confirmations=0;
            void Show()=>popup.Show("reset:refund",()=>new InformationContent("Title","Body"),
                ()=>confirmations++,"reset.refund.action");
            Show();
            popup.transform.Find("InformationPopup/Header/Close").GetComponent<Button>().onClick.Invoke();
            Show();
            popup.GetComponent<Button>().onClick.Invoke();
            Assert.That(confirmations,Is.Zero);

            Show();
            var action=popup.transform.Find("InformationPopup/Body/Acknowledge");
            Assert.That(action.Find("Label").GetComponent<TMP_Text>().text,Is.EqualTo(GameLocalization.Text("reset.refund.action")));
            action.GetComponent<Button>().onClick.Invoke();
            action.GetComponent<Button>().onClick.Invoke();
            Assert.That(confirmations,Is.EqualTo(1));
            Assert.That(view.dialog.activeSelf,Is.False);
        }
        [Test] public void ApprovedHeaderUsesFullTransparentAssetAndTwentyPixelOverlap()
        {
            var popup=Popup();popup.Show("x",()=>new InformationContent("Title","Body"));
            var header=popup.transform.Find("InformationPopup/Header").GetComponent<Image>();
            var body=popup.transform.Find("InformationPopup/Body").GetComponent<RectTransform>();
            Assert.That(header.sprite.rect.size,Is.EqualTo(new Vector2(711,127)));
            Assert.That(header.rectTransform.rect.height+body.anchoredPosition.y,Is.EqualTo(20*popup.Card.rect.width/711).Within(.01));
        }
        [Test] public void InteriorClickDoesNotBubbleToDismissButton()
        {
            var popup=Popup();popup.Show("x",()=>new InformationContent("Title","Body"));
            var eventData=new UnityEngine.EventSystems.PointerEventData(null);
            UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(popup.transform.Find("InformationPopup/Body").gameObject,eventData,UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            Assert.That(view.dialog.activeSelf,Is.True);
        }
        [Test] public void EffectProjectionCopiesActualIdentityDurationAndSourceWithoutChangingSave()
        {
            var balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            var authored=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            var catalog=authored.Compile(new System.Collections.Generic.HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            var versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,authored.contentVersion);
            var actor=new ActorState{InstanceId=1,IsHero=true,DefinitionId=new ContentId("hero"),Hp=GameNumber.FromInt64(100),MaxHp=GameNumber.FromInt64(100)};
            var enemy=new ActorState{InstanceId=2,DefinitionId=catalog.Enemies.Keys.First(),Hp=GameNumber.FromInt64(100),MaxHp=GameNumber.FromInt64(100)};
            var combat=new CombatState(new ContentId("info-encounter"),new SimTime(3000000),new[]{actor,enemy});
            combat=new EffectLifetimeController(catalog,2).Apply(combat,new ContentId("P005.stun"),1,2);
            var state=new GameState(new AccountState("info-account"),new RunState("info-run",catalog.StartingStageId),combat,versions,SessionRandomState.Create(19),new OfflineAccountingState());
            var session=new GameSession(state,catalog);var codec=new UnityJsonSaveCodec();var before=codec.Encode(session.CaptureAtSafePoint(),catalog);
            var screen=session.ReadHeroScreen(balance,1);var effect=screen.Actors.Single(a=>!a.Hero).Effects.Single();
            Assert.That(screen.EncounterId,Is.EqualTo("info-encounter"));Assert.That(effect.InstanceId,Is.EqualTo(combat.Effects[0].InstanceId));
            Assert.That(effect.CreatedAt,Is.EqualTo(3000000));Assert.That(effect.SourceId,Is.EqualTo("hero"));
            Assert.That(effect.Duration,Is.EqualTo(catalog.Effects[new ContentId("P005.stun")].Duration.Microseconds/1000000d));
            Assert.That(codec.Encode(session.CaptureAtSafePoint(),catalog),Is.EqualTo(before));
        }
    }
}
