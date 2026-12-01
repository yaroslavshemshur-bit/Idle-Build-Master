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
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Tests.EditMode
{
    public sealed class HeroStatSeparationTests
    {
        [Test] public void PrimaryPopupKeepsSourcesSeparateAndExplainsExponent()
        {
            var catalog=ScriptableObject.CreateInstance<HeroScreenCatalog>();
            try
            {
                var two=GameNumber.FromInt64(2);
                var three=GameNumber.FromInt64(3);
                var modifierTwo=new StatModifier(CombatStat.Strength,StatModifierKind.Multiplier,two);
                var modifierThree=new StatModifier(CombatStat.Strength,StatModifierKind.Multiplier,three);
                var sources=new[]{
                    new HeroStatSource("power","P001",modifierTwo),
                    new HeroStatSource("power","P001",modifierTwo),
                    new HeroStatSource("equipment","I001",modifierThree),
                    new HeroStatSource("power","P002",modifierTwo,condition:"primary_missing_hp")};
                var data=new HeroScreenData();
                Set(data,"PrimaryParameters",new[]{new PrimaryParameterData(PrimaryStatKind.Strength,two,two,sources)});
                Set(data,"Purchases",new[]{new PurchaseData(PrimaryStatKind.Strength,GameNumber.Zero,GameNumber.Zero,GameNumber.Zero,0,false)});
                var information=HeroScreenPresenter.PrimaryParameterInformation(data,0,catalog);var rows=information.Parameters;
                Assert.That(information.Description,Does.Contain(GameLocalization.Text("stat.purchase.note")));
                Assert.That(rows.Count(row=>row.Value=="×4"),Is.EqualTo(1));
                Assert.That(rows.Count(row=>row.Value=="×3"),Is.EqualTo(1));
                Assert.That(rows.Count(row=>row.Value=="×2"),Is.EqualTo(1));
                Assert.That(rows.Count(row=>row.Value.Contains("×24")),Is.EqualTo(1));
            }
            finally { UnityEngine.Object.DestroyImmediate(catalog); }
        }
        ContentCatalog content;BalanceCatalog balance;VersionStamp versions;
        GameObject root;string language;
        static void Set(object obj,string key,object value)=>obj.GetType().GetProperty(key).SetValue(obj,value);
        [SetUp] public void Setup()
        {
            language=GameLocalization.Language;
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            var authored=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            content=authored.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,authored.contentVersion);
        }
        [TearDown] public void Cleanup(){if(root!=null)UnityEngine.Object.DestroyImmediate(root);GameLocalization.SetLanguage(language);}
        GameState State()
        {
            var run=new RunState("r03",content.StartingStageId);Set(run,"Exp",GameNumber.FromInt64(10000));
            var account=new AccountState("r03");account.DiscoveredStages.Add(content.StartingStageId);
            var state=new GameState(account,run,new CombatState(),versions,SessionRandomState.Create(19),new OfflineAccountingState());
            return new GameState(account,run,new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat,versions,state.Random,state.Offline);
        }
        void Bonuses(GameState state)
        {
            for(int i=0;i<4;i++)
            {
                string suffix=ResetRules.StatSuffix((PrimaryStatKind)i);
                state.Account.ResetUpgrades[new ContentId(suffix)]=2;
                state.Account.ResetUpgrades[new ContentId("amp."+suffix)]=30;
            }
            state.Account.CollectionClaims[new ContentId("C005")]=1;
            state.Account.CollectionCounters[new ContentId("C005")]=1;
            state.Account.Rewards.CollectionTiers=1;state.Account.Rewards.PaidCollections=1;state.Account.Rewards.Balance=10; // Keep the R12 receipt coherent with the synthetic claim.
            var power=content.Powers.Values.First(p=>p.EffectIds.Any(id=>content.Effects[id].Trigger==EffectTrigger.Passive&&
                content.Effects[id].Operation==EffectOperation.ModifyStat&&(int)content.Effects[id].StatTarget<4&&content.Effects[id].StatKind==StatModifierKind.Multiplier));
            state.Run.OwnedPowers.Add(power.Id);
            state.Account.UnlockedPowers.Add(power.Id);
            state.Run.Inventory.Add(new ItemInstanceState{InstanceId=100,DefinitionId=new ContentId("procedural-weapon"),ItemLevel=70,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{new ContentId("affix.strength")}});
            state.Run.EquippedItems["Weapon"]=100;state.Run.NextItemSequence=101;
            var timedPower=new ContentId("P013");
            state.Run.OwnedPowers.Add(timedPower);
            state.Account.UnlockedPowers.Add(timedPower);
            var prepared=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            var hero=prepared.Actors.Single(a=>a.IsHero);
            var lifetime=new EffectLifetimeController(content,2);
            Set(state,"Combat",lifetime.Apply(prepared,new ContentId("P013.str"),hero.InstanceId,hero.InstanceId));
        }
        HeroScreenData Read(GameState state,int mode=1)=>new GameSession(state,content).ReadHeroScreen(balance,mode);
        static GameNumber[] Primary(PrimaryAttributes p)=>new[]{p.Strength,p.Vitality,p.Agility,p.Dexterity};
        [TestCase(0)][TestCase(1)][TestCase(2)][TestCase(3)]
        public void NoInvestmentIsZeroEvenWithStartingValuesAndBonuses(int stat)
        {
            var state=State();Bonuses(state);var data=Read(state);
            Assert.That(data.Purchases[stat].Value,Is.EqualTo(GameNumber.Zero));
            Assert.That(data.Purchases[stat].Gain,Is.EqualTo(GameNumber.One));
            Assert.That(data.PrimaryParameters[stat].Value.CompareTo(GameNumber.Zero),Is.GreaterThan(0));
        }
        [TestCase(1,0)][TestCase(10,0)][TestCase(0,0)]
        [TestCase(1,1)][TestCase(10,1)][TestCase(0,1)]
        [TestCase(1,2)][TestCase(10,2)][TestCase(0,2)]
        [TestCase(1,3)][TestCase(10,3)][TestCase(0,3)]
        public void PurchaseModesDebitOriginalQuoteAndUpdateBothProjections(int mode,int index)
        {
            var state=State();Bonuses(state);state.Run.PurchasedStats[PrimaryStatProgression.Id((PrimaryStatKind)index)]=3;
            var actor=state.Combat.Actors.Single(a=>a.IsHero);
            actor.Hp=actor.MaxHp=new CatalogHeroStatSnapshotProvider(content,balance).Resolve(state).MaxHp;
            var session=new GameSession(state,content);var quote=session.ReadHeroScreen(balance,mode).Purchases[index];
            Assert.That(quote.Gain,Is.EqualTo(GameNumber.FromInt64(quote.Count)));
            Assert.That(quote.Value,Is.EqualTo(GameNumber.FromInt64(3)));
            // R10.3: display values are estimates. The click resolves a fresh canonical quote.
            long exactCount=mode==0?StatPurchaseQuote.Affordable(quote.Stat,3,state.Run.Exp,balance):quote.Count;
            var exactCost=StatPurchaseQuote.TotalCost(quote.Stat,3,exactCount,balance);
            if(mode==1)Assert.That(quote.Cost,Is.EqualTo(exactCost));
            else Assert.That(quote.Cost.Coefficient.Sign,Is.Positive);
            if(mode==0)Assert.That(StatPurchaseQuote.TotalCost(quote.Stat,3,exactCount+1,balance).CompareTo(state.Run.Exp),Is.Positive);
            var transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(content,balance),new RelativeCombatClockAdjustment(balance,0,1));
            var result=session.Execute(new BuyStatUpgradeCommand("buy",session.ReadView().Revision,quote.Stat,exactCount),primaryStatTransition:transition,purchaseBalance:balance);
            Assert.That(result.Status,Is.EqualTo(CommandStatus.Applied),result.Reason);
            var after=session.ReadHeroScreen(balance,mode);var snapshot=session.CaptureAtSafePoint();
            Assert.That(after.Purchases[index].Value,Is.EqualTo(GameNumber.FromInt64(3+exactCount)));
            Assert.That(snapshot.Run.Exp,Is.EqualTo(state.Run.Exp.Subtract(exactCost)));
            Assert.That(after.PrimaryParameters[index].Value,Is.EqualTo(new CatalogHeroStatSnapshotProvider(content,balance).ResolvePrimary(snapshot.Run,snapshot.Combat,quote.Stat,snapshot.Account)));
            var codec=new UnityJsonSaveCodec();var restored=new GameSession(codec.Decode(codec.Encode(snapshot,content),content,versions),content).ReadHeroScreen(balance,mode);
            Assert.That(restored.Purchases[index].Value,Is.EqualTo(after.Purchases[index].Value));
            Assert.That(restored.PrimaryParameters[index].Value,Is.EqualTo(after.PrimaryParameters[index].Value));
        }
        [Test] public void MaxWithoutExpAndCounterLimitHaveZeroGain()
        {
            var state=State();Set(state.Run,"Exp",GameNumber.Zero);
            foreach(var p in Read(state,0).Purchases){Assert.That(p.Gain,Is.EqualTo(GameNumber.Zero));Assert.That(p.Affordable,Is.False);}
            state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)]=long.MaxValue;
            foreach(var mode in new[]{0,1,10})Assert.That(Read(state,mode).Purchases[0].Count,Is.Zero);
        }
        [Test] public void ModifiersLeavePurchasesUnchangedAndTotalsMatchR20WithoutMutation()
        {
            var state=State();for(int i=0;i<4;i++)state.Run.PurchasedStats[PrimaryStatProgression.Id((PrimaryStatKind)i)]=100;
            var before=Read(state,10);Bonuses(state);var session=new GameSession(state,content);var codec=new UnityJsonSaveCodec();var bytes=codec.Encode(session.CaptureAtSafePoint(),content);
            var after=session.ReadHeroScreen(balance,10);var participant=Primary(after.Actors.Single(a=>a.Hero).Participant.Primary.Value);
            for(int i=0;i<4;i++)
            {
                Assert.That(after.Purchases[i].Value,Is.EqualTo(before.Purchases[i].Value));Assert.That(after.Purchases[i].Gain,Is.EqualTo(before.Purchases[i].Gain));
                Assert.That(after.PrimaryParameters[i].Value,Is.EqualTo(participant[i]));
                Assert.That(after.PrimaryParameters[i].Value.CompareTo(before.PrimaryParameters[i].Value),Is.GreaterThan(0));
            }
            Assert.That(after.PrimaryParameters.SelectMany(p=>p.Sources).Select(s=>s.Category),Is.SupersetOf(new[]{"reset","collections","power","equipment","effect"}));
            Assert.That(codec.Encode(session.CaptureAtSafePoint(),content),Is.EqualTo(bytes));
            var prior=after.PrimaryParameters.Select(p=>p.Value).ToArray();state.Combat.Effects.Clear();var expired=Read(state);
            Assert.That(expired.PrimaryParameters.SelectMany(p=>p.Sources).Any(s=>s.Category=="effect"),Is.False);
            Assert.That(expired.PrimaryParameters.Select(p=>p.Value),Is.Not.EqualTo(prior));
            Assert.That(after.PrimaryParameters.SelectMany(p=>p.Sources).Any(s=>s.Category=="effect"),Is.True,"prior snapshot stays immutable");
        }
        HeroScreenPresenter View(GameState state,int width=1206,int height=2622,bool inset=false)
        {
            root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;root.transform.localScale=Vector3.one;
            ((RectTransform)root.transform).sizeDelta=new Vector2(1206,height*1206f/width);
            var hero=root.GetComponentInChildren<HeroScreenPresenter>(true);hero.combatFeedback=null;hero.settingsRuntime=null;
            typeof(HeroScreenPresenter).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hero,null);
            if(inset)LowerWindowLayout.Bounds((RectTransform)hero.view.transform.parent,.02f,.04f,.98f,.96f);
            hero.Bind(new Port(()=>Read(state)));Canvas.ForceUpdateCanvases();return hero;
        }
        sealed class Port:IHeroScreenPort
        {
            readonly Func<HeroScreenData> read;public Port(Func<HeroScreenData> read){this.read=read;}
            public HeroScreenData Read(int mode)=>read();public CommandResult Buy(PrimaryStatKind stat,long count)=>throw new NotSupportedException();
            public CommandResult AutoPush(bool value)=>throw new NotSupportedException();public CommandResult Choose(string id)=>throw new NotSupportedException();
        }
        [TestCase("ru")][TestCase("en")]
        public void InformationExplainsPurchaseAndShowsLiveModifierSources(string lang)
        {
            GameLocalization.SetLanguage(lang);var state=State();Bonuses(state);var hero=View(state);
            hero.ShowStatInformation(0,false);var popup=hero.view.dialog.GetComponent<InformationPopup>();
            Assert.That(popup.Data.Description,Does.Contain(GameLocalization.Text("r03.purchased.info")));
            Assert.That(popup.Data.Parameters[0].Value,Is.EqualTo("0"));popup.Close();
            int index=Read(state).PrimaryParameters.ToList().FindIndex(p=>p.Sources.Any(s=>s.Category=="effect"));
            hero.view.primaryInfo[index].onClick.Invoke();
            Assert.That(popup.Data.Description,Does.Contain(GameLocalization.Text("r03.total.info")));
            Assert.That(popup.Data.Parameters.Any(p=>p.Key.StartsWith(GameLocalization.Text("r03.source.effect"))&&p.Value.StartsWith("×")),Is.True);
            state.Combat.Effects.Clear();hero.Bind(new Port(()=>Read(state)));popup.RefreshContent();
            Assert.That(popup.Data.Parameters.Any(p=>p.Key.StartsWith(GameLocalization.Text("r03.source.effect"))),Is.False);
            Assert.That(hero.view.primaryValues[index].text,Is.EqualTo(UiNumber.Format(Read(state).PrimaryParameters[index].Value)));
        }
        [TestCase(1206,2622,"ru",false)][TestCase(1206,2622,"en",true)]
        [TestCase(1080,1920,"ru",true)][TestCase(1080,1920,"en",false)]
        public void ContentReflowsIntoSevenRowsAndKeepsR01Geometry(int width,int height,string lang,bool inset)
        {
            GameLocalization.SetLanguage(lang);var state=State();foreach(PrimaryStatKind stat in Enum.GetValues(typeof(PrimaryStatKind)))state.Run.PurchasedStats[PrimaryStatProgression.Id(stat)]=long.MaxValue;
            Bonuses(state);var hero=View(state,width,height,inset);var view=hero.view;
            Assert.That(view.panel.anchorMin,Is.EqualTo(new Vector2(0,LowerWindowLayout.Bottom)));Assert.That(view.panel.anchorMax,Is.EqualTo(new Vector2(1,LowerWindowLayout.Top)));
            var content=view.derivedContent.transform;Assert.That(content.childCount,Is.EqualTo(14));
            for(int i=0;i<4;i++)
            {
                Assert.That(content.GetChild(i).name,Is.EqualTo("PrimaryParameter_"+i));
                var icon=content.GetChild(i).Find("StatIcon").GetComponent<Image>();
                Assert.That(icon.color,Is.EqualTo(Color.white));Assert.That(icon.preserveAspect,Is.True);Assert.That(icon.sprite,Is.SameAs(HeroPrimaryParameters.Icon(i,false)));Assert.That(icon.sprite,Is.Not.Null);
                var text=view.primaryValues[i];text.ForceMeshUpdate();Assert.That(text.isTextTruncated,Is.False);Assert.That(text.preferredWidth,Is.LessThanOrEqualTo(text.rectTransform.rect.width+1));
                Assert.That(view.primaryInfo[i].GetComponentInChildren<UiCatalogLabel>().key,Is.EqualTo("r03.primary."+i));
            }
            var grid=content.GetComponent<GridLayoutGroup>();Assert.That(grid.startAxis,Is.EqualTo(GridLayoutGroup.Axis.Horizontal));
            Assert.That(grid.cellSize.y*7+grid.spacing.y*6,Is.EqualTo(((RectTransform)content).rect.height).Within(.1));
            Assert.That(view.derivedValues[8].text, Is.EqualTo("0%"));
            Assert.That(view.derivedValues[9].text, Is.EqualTo("200%"));
            foreach (int index in new[] { 8, 9 })
            {
                var icon = view.derivedInfo[index].transform.Find("StatIcon").GetComponent<Image>();
                Assert.That(icon.sprite, Is.Not.Null);
                Assert.That(icon.sprite, Is.SameAs(HeroPrimaryParameters.Icon(index, true)));
            }
            var scroll=view.panel.GetComponentInChildren<ScrollRect>();Assert.That(scroll.content.rect.height,Is.GreaterThan(scroll.viewport.rect.height));
            scroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();Assert.That(scroll.verticalNormalizedPosition,Is.EqualTo(0).Within(.01));
        }
    }
}
