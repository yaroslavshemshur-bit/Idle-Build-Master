using System;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IBM.Tests.EditMode
{
    public sealed class NovemberManagementReviewTests
    {
        sealed class Store:ISaveStore
        {
            public System.Collections.Generic.IReadOnlyList<byte[]> ReadCandidatesNewestFirst()=>Array.Empty<byte[]>();
            public void Commit(byte[] bytes){}
        }
        [Test]
        public void CarryCheckboxRejectsSelectionChangedAfterPointerDown()
        {
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");
            var host=new GameObject("Management isolated carry");host.SetActive(false);
            var events=new GameObject("Management events",typeof(EventSystem));
            try
            {
                var balance=R10Fixture.Balance();var content=R10Fixture.Content(balance);
                var state=R10Fixture.State(content,GameNumber.Zero);
                R10Fixture.Set(state.Account,"ResetUnlocked",true);R10Fixture.Set(state.Run,"HighestResetDepth",50);
                state.Account.Shop.Carry=1;
                state.Run.Inventory.Add(new ItemInstanceState{InstanceId=1,DefinitionId=new ContentId("procedural-head"),ItemLevel=10,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{new ContentId("affix.vitality")}});
                state.Run.EquippedItems["Head"]=1;state.Run.NextItemSequence=2;
                var game=host.AddComponent<GameRoot>();R10Fixture.Set(game,"Session",new GameSession(state,content));R10Fixture.Set(game,"Content",content);R10Fixture.Set(game,"Balance",balance);
                typeof(GameRoot).GetField("_saves",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(game,new SaveCoordinator(new UnityJsonSaveCodec(),new Store(),content,R10Fixture.Versions));R10Fixture.TickSave(game,0);
                game.InitializeAdvertisements();
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
                ((RectTransform)root.transform).sizeDelta=new Vector2(1206,2622);
                var hero=root.GetComponentInChildren<HeroScreenPresenter>(true);hero.settingsRuntime=null;hero.combatFeedback=null;
                typeof(HeroScreenPresenter).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hero,null);
                var port=(IHeroScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});
                hero.Bind(port);var flow=hero.view.resetFlow;Assert.That(flow.OpenPreparation(),Is.True);
                var row=flow.equipmentSlots.Single(s=>s.selectionBox.gameObject.activeSelf);
                var checkbox=row.selectionBox.GetComponent<Button>();
                var pointer=new PointerEventData(events.GetComponent<EventSystem>());
                ExecuteEvents.Execute(checkbox.gameObject,pointer,ExecuteEvents.pointerDownHandler);
                // Another input changes the selection while this pointer remains held.
                flow.SetCarryItem(state.Run.RunId,1,true);
                Assert.That(flow.Data.CarrySelected.Contains(1UL),Is.True);
                ExecuteEvents.Execute(checkbox.gameObject,pointer,ExecuteEvents.pointerUpHandler);
                checkbox.onClick.Invoke();
                Assert.That(flow.Data.CarrySelected.Contains(1UL),Is.True,"The old press must not toggle the newly bound selection.");
                ExecuteEvents.Execute(checkbox.gameObject,pointer,ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(checkbox.gameObject,pointer,ExecuteEvents.pointerUpHandler);
                checkbox.onClick.Invoke();
                Assert.That(flow.Data.CarrySelected.Contains(1UL),Is.False,"A fresh press can deselect.");
                checkbox.onClick.Invoke();
                Assert.That(flow.Data.CarrySelected.Contains(1UL),Is.True,"Keyboard/submit can select.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
                UnityEngine.Object.DestroyImmediate(host);UnityEngine.Object.DestroyImmediate(events);
            }
        }
    }
}
