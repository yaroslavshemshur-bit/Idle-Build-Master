using System.Collections.Generic;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IBM.Tests.EditMode
{
    public sealed class SafeAreaDimmingTests
    {
        GameObject root;HeroScreenView view;HeroScreenCatalog catalog;RectTransform canvas,safe;
        [SetUp]public void Setup()
        {
            root=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");
            root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            root.transform.localScale=Vector3.one;canvas=(RectTransform)root.transform;
            canvas.sizeDelta=new Vector2(1206,2622);
            view=root.GetComponentInChildren<HeroScreenView>(true);
            catalog=root.GetComponentInChildren<HeroScreenPresenter>(true).catalog;
            safe=(RectTransform)view.transform.parent;
            Insets(.05f,.025f,.95f,.935f);
        }
        [TearDown]public void Cleanup()=>PrefabUtility.UnloadPrefabContents(root);
        void Insets(float left,float bottom,float right,float top)
        {LowerWindowLayout.Bounds(safe,left,bottom,right,top);Canvas.ForceUpdateCanvases();}
        static Vector3[] Corners(RectTransform rect){var c=new Vector3[4];rect.GetWorldCorners(c);return c;}
        static void Same(Vector3[] a,Vector3[] b)
        {for(int i=0;i<4;i++)Assert.That(Vector3.Distance(a[i],b[i]),Is.LessThan(.02f));}
        void Full(RectTransform dimmer)
        {CanvasDimmer.Fit(dimmer);Same(Corners(dimmer),Corners(canvas));}

        [TestCase(false,2622)][TestCase(true,2622)][TestCase(false,2144)][TestCase(true,2144)]
        public void MapAndCollectionsCoverCanvasAboveNavigationWithoutMovingWindow(bool map,int height)
        {
            canvas.sizeDelta=new Vector2(1206,height);
            view.world.gameObject.SetActive(map);view.collections.gameObject.SetActive(!map);
            LowerWindowLayout.Apply(view);Canvas.ForceUpdateCanvases();
            var window=(RectTransform)(map?view.world.transform:view.collections.transform);
            var original=Corners(window);var nav=Corners((RectTransform)view.tabs[0].transform);
            var shade=window.parent.Find("BattleShade").GetComponent<RectTransform>();
            var color=shade.GetComponent<Image>().color;
            foreach(var inset in new[]{new Vector4(.05f,.025f,.95f,.935f),new Vector4(.02f,.08f,.91f,.97f)})
            {
                Insets(inset.x,inset.y,inset.z,inset.w);LowerWindowLayout.Apply(view);Canvas.ForceUpdateCanvases();
                var bounds=Corners(shade);var all=Corners(canvas);var panel=Corners(window);
                Assert.That(bounds[0].x,Is.EqualTo(all[0].x).Within(.02f));
                Assert.That(bounds[2].x,Is.EqualTo(all[2].x).Within(.02f));
                Assert.That(bounds[2].y,Is.EqualTo(all[2].y).Within(.02f));
                Assert.That(bounds[0].y,Is.EqualTo(panel[0].y).Within(.02f));
                Assert.That(bounds[0].y,Is.EqualTo(Corners((RectTransform)view.tabs[0].transform)[1].y).Within(.02f));
                Assert.That(shade.GetComponent<Image>().color,Is.EqualTo(color));
            }
            Insets(.05f,.025f,.95f,.935f);LowerWindowLayout.Apply(view);Canvas.ForceUpdateCanvases();
            Same(Corners(window),original);Same(Corners((RectTransform)view.tabs[0].transform),nav);
            view.world.gameObject.SetActive(false);view.collections.gameObject.SetActive(false);LowerWindowLayout.Apply(view);
            Assert.That(shade.gameObject.activeSelf,Is.False);
        }

        [TestCase(2622)][TestCase(2144)]
        public void FullModalBackdropsLeaveTheirContentAndParentsInsideSafeArea(int height)
        {
            canvas.sizeDelta=new Vector2(1206,height);Canvas.ForceUpdateCanvases();
            var shop=ShopPanel.Ensure(view,catalog);shop.OpenStore();
            foreach(var overlay in new[]{shop.confirmation,shop.offlineWindow,shop.storefront})
            {
                var owner=overlay.GetComponent<Image>();var card=(RectTransform)overlay.Find("Card");
                var original=Corners(card);var ownerBounds=Corners(overlay);var color=owner.color;
                var dimmer=CanvasDimmer.Ensure(owner);
                Full((RectTransform)dimmer.transform);
                Same(Corners(card),original);Same(Corners(overlay),ownerBounds);
                Assert.That(owner.enabled,Is.False,"One shade only, without doubled opacity");
                Assert.That(dimmer.GetComponent<Image>().color,Is.EqualTo(color));
                Assert.That(dimmer.GetComponent<Image>().raycastTarget,Is.EqualTo(owner.raycastTarget));
                CanvasDimmer.Ensure(owner);Assert.That(overlay.GetComponentsInChildren<CanvasDimmer>(true).Length,Is.EqualTo(1));
            }
            var rewards=RewardsPanel.Ensure(view,catalog);rewards.Open();
            var rewardShade=view.dialog.transform.parent.Find("RewardsOverlay/CanvasDimmer").GetComponent<RectTransform>();
            Full(rewardShade);
            // Bounds follow live inset/Canvas changes, while content still follows Safe Area.
            Insets(.1f,.02f,.92f,.9f);canvas.sizeDelta=new Vector2(1206,height+200);Canvas.ForceUpdateCanvases();
            Full(rewardShade);
            var shopShade=shop.offlineWindow.Find("CanvasDimmer").GetComponent<RectTransform>();Full(shopShade);
        }

        [Test]
        public void InformationBackdropKeepsOutsideCloseHandlerAcrossReopenAndResize()
        {
            var popup=InformationPopup.Ensure(view,catalog);
            popup.Show("safe-area",()=>new InformationContent("Title","Body"));
            var dimmer=popup.transform.Find("CanvasDimmer").GetComponent<RectTransform>();Full(dimmer);
            var card=Corners(popup.Card);
            Assert.That(dimmer.gameObject.activeSelf,Is.True);
            var handler=ExecuteEvents.GetEventHandler<IPointerClickHandler>(dimmer.gameObject);
            Assert.That(handler,Is.SameAs(popup.gameObject));
            handler.GetComponent<Button>().onClick.Invoke();Assert.That(popup.Data,Is.Null);
            popup.Show("reopen",()=>new InformationContent("Title","Body"));
            Assert.That(dimmer.gameObject.activeSelf,Is.True);Full(dimmer);Same(Corners(popup.Card),card);
            Assert.That(popup.GetComponentsInChildren<CanvasDimmer>(true).Length,Is.EqualTo(1));
        }
    }
}
