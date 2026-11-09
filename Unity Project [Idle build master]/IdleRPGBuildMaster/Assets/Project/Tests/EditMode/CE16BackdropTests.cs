using System;
using System.Reflection;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class CE16BackdropTests
    {
        static void Call(object target,string name)=>target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,null);
        [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(9)]
        public void BindAndRefreshFollowCurrentRunLocationRatherThanBrowsedWorld(int location)
        {
            var f=new CE12Fixture();
            var root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");
            var host=new GameObject("BackdropIntegration");host.SetActive(false);
            var h=root.GetComponentInChildren<HeroScreenPresenter>(true);
            try
            {
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
                var camera=new GameObject("Camera");camera.transform.SetParent(root.transform,false);h.worldCamera=camera.AddComponent<Camera>();h.worldCamera.orthographic=true;
                var actors=new GameObject("Actors");actors.transform.SetParent(root.transform,false);h.worldRoot=actors.transform;
                var background=new GameObject("Backdrop");background.transform.SetParent(root.transform,false);h.backdrop=background.AddComponent<SpriteRenderer>();h.backdrop.sprite=h.catalog.Backdrop("location-01");
                var game=host.AddComponent<GameRoot>();CE12Fixture.Set(game,"Content",f.Catalog);CE12Fixture.Set(game,"Balance",f.Balance);
                var state=f.State(location);
                if(location==9)
                {
                    state.Account.DiscoveredStages.Remove(state.Run.SelectedStageId);
                    CE12Fixture.Set(state.Run,"SelectedStageId",EndlessContent.StageId);
                    state.Account.DiscoveredStages.Add(EndlessContent.StageId);
                    var ruins=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/ContentExpansion/location09_background.png");
                    Assert.That(ruins,Is.Not.Null);
                    Assert.That(h.catalog.Backdrop(EndlessContent.LocationId.Value),Is.SameAs(ruins));
                }
                CE12Fixture.Set(game,"Session",new GameSession(state,f.Catalog));game.ConfigureGameplay(new WeightedPowerOfferPolicy(f.Catalog,f.Balance));
                Call(h,"Awake");Call(h.view.reset,"Awake");Call(h.view.world,"Awake");Call(h.view.collections,"Awake");
                var port=(IHeroScreenPort)Activator.CreateInstance(typeof(IHeroScreenPort).Assembly.GetType("IBM.Presentation.UI.HeroScreenPort"),new object[]{game});h.Bind(port);
                Assert.That(h.backdrop.sprite,Is.SameAs(h.catalog.Backdrop("location-0"+location)),"Initial bind must select restored location without opening Powers.");
                h.OpenWorld();h.view.world.OpenLocation("location-01");Call(h,"Refresh");
                Assert.That(h.backdrop.sprite,Is.SameAs(h.catalog.Backdrop("location-0"+location)),"Browsing must not change the battle background.");
                CE12Fixture.Set(game,"Session",new GameSession(f.State(2),f.Catalog));Call(h,"Refresh");
                Assert.That(h.backdrop.sprite,Is.SameAs(h.catalog.Backdrop("location-02")),"Ordinary refresh must follow a changed current location.");
                var reset=f.State();reset=new GameState(reset.Account,new RunState("backdrop-reset-run",f.Catalog.StartingStageId),reset.Combat,reset.Versions,reset.Random,reset.Offline);CE12Fixture.Set(game,"Session",new GameSession(reset,f.Catalog));Call(h,"Refresh");
                Assert.That(h.backdrop.sprite,Is.SameAs(h.catalog.Backdrop("location-01")),"New run restores the original location art.");
            }
            finally{Call(h.view.resetFlow,"OnDisable");PrefabUtility.UnloadPrefabContents(root);UnityEngine.Object.DestroyImmediate(host);}
        }
    }
}
