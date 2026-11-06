using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Tests.EditMode
{
    public sealed class R14CarryUiTests
    {
        sealed class Store:ISaveStore
        {public bool Fail;public List<byte[]> Bytes=new List<byte[]>();public IReadOnlyList<byte[]> ReadCandidatesNewestFirst()=>Bytes.AsEnumerable().Reverse().ToArray();public void Commit(byte[] bytes){if(Fail)throw new IOException();Bytes.Add(bytes);}}
        [TestCase("ru",1206,2622)][TestCase("en",1080,1920)]
        public void RealPreparationSelectsOnlyAfterSaveAndUsesShopConfirmation(string language,int width,int height)
        {
            string previous=GameLocalization.Language;bool had=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);string preference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");var go=new GameObject("R14 isolated UI");go.SetActive(false);
            try
            {
                GameLocalization.SetLanguage(language);var b=R10Fixture.Balance();var c=R10Fixture.Content(b);var state=R10Fixture.State(c,GameNumber.Zero);R10Fixture.Set(state.Account,"ResetUnlocked",true);R10Fixture.Set(state.Run,"HighestResetDepth",50);state.Account.Shop.Carry=1;state.Account.Rewards.Balance=3000;
                state.Account.CollectionClaims[new ContentId("C002")]=3;state.Account.CollectionCounters[new ContentId("C002")]=100;state.Account.Rewards.CollectionTiers=3;state.Account.Rewards.PaidCollections=3;
                state.Run.Inventory.Add(new ItemInstanceState{InstanceId=1,DefinitionId=new ContentId("procedural-head"),ItemLevel=10,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{new ContentId("affix.vitality")}});state.Run.EquippedItems["Head"]=1;state.Run.NextItemSequence=2;
                var game=go.AddComponent<GameRoot>();R10Fixture.Set(game,"Session",new GameSession(state,c));R10Fixture.Set(game,"Content",c);R10Fixture.Set(game,"Balance",b);var store=new Store();typeof(GameRoot).GetField("_saves",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(game,new SaveCoordinator(new UnityJsonSaveCodec(),store,c,R10Fixture.Versions));R10Fixture.TickSave(game,0);game.InitializeAdvertisements();
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)root.transform).sizeDelta=new Vector2(1206,height*1206f/width);
                var hero=root.GetComponentInChildren<HeroScreenPresenter>(true);hero.settingsRuntime=null;hero.combatFeedback=null;typeof(HeroScreenPresenter).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hero,null);
                var port=(IHeroScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});hero.Bind(port);var flow=hero.view.resetFlow;Assert.That(flow.OpenPreparation(),Is.True);
                flow.SetCarryItem(state.Run.RunId,1,true);Assert.That(flow.Data.CarrySelected,Is.EqualTo(new ulong[]{1}));
                var row=flow.equipmentSlots.Single(s=>s.name.text.Contains(GameLocalization.Text("equipment.slot.Head")));Assert.That(row.chance.text,Does.Contain("100%"));Assert.That(row.checkmark.gameObject.activeSelf,Is.True);
                flow.Back();flow.OpenPreparation();Assert.That(flow.Data.CarrySelected.Count,Is.EqualTo(1));Assert.That(flow.carryAd.interactable,Is.True);
                flow.carryBuy.onClick.Invoke();var shop=hero.view.GetComponent<ShopPanel>();Assert.That(shop.confirmation.gameObject.activeSelf,Is.True);Assert.That(shop.confirmLabel.text,Does.Contain("2000"));shop.Confirm();flow.RefreshFromPort();Assert.That(flow.Data.CarryCapacity,Is.EqualTo(2));Assert.That(flow.Data.CarrySelected.Count,Is.EqualTo(1));
                Assert.That(store.Bytes,Is.Empty);R10Fixture.TickSave(game,5);var codec=new UnityJsonSaveCodec();var saved=codec.Decode(store.Bytes.Last(),c,R10Fixture.Versions);Assert.That(saved.Run.CarrySelection.Contains(1),Is.True);Assert.That(saved.Account.Shop.Carry,Is.EqualTo(2));Assert.That(saved.Account.Rewards.Balance,Is.EqualTo(1000));
                flow.carryAd.onClick.Invoke();
                Assert.That(game.ReadConfirmedAdvertisements().Attempt.State,Is.EqualTo(AdvertisementState.Succeeded));
                Assert.That(game.Session.CaptureAtSafePoint().Run.TemporaryCarry,Is.True);
                flow.Reflow();Assert.That(flow.scroll.content.rect.height,Is.GreaterThan(flow.scroll.viewport.rect.height));Assert.That(game.ResetConfirmationPaused,Is.False);
                GameLocalization.SetLanguage(language=="ru"?"en":"ru");flow.RefreshFromPort();Assert.That(flow.carryStatus.text,Does.Contain(language=="ru"?"Guaranteed carryover":"Гарантированный перенос"));Assert.That(GameLocalization.Text("reset.upgrade.equipment.description"),Does.Contain("80%").And.Contain("40"));
            }
            finally{PrefabUtility.UnloadPrefabContents(root);UnityEngine.Object.DestroyImmediate(go);GameLocalization.SetLanguage(previous);if(had)PlayerPrefs.SetString(GameLocalization.PreferenceKey,preference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);}
        }
    }
}
