using System;
using System.Collections.Generic;
using System.Reflection;
using IBM.Presentation.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Tests.EditMode
{
    public sealed class LowerWindowLayoutTests
    {
        static void WithView(int width, int height, bool insets, Action<HeroScreenView> test)
        {
            // A runtime-style clone, so nested prefab children can be reparented just as in a Player.
            var root = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                root.transform.localScale = Vector3.one;
                ((RectTransform)root.transform).sizeDelta = new Vector2(1206, height * (1206f / width));
                var view = root.GetComponentInChildren<HeroScreenView>(true);
                if (insets)
                    LowerWindowLayout.Bounds((RectTransform)view.transform.parent, .01f, .035f, .99f, .96f);
                LowerWindowLayout.Apply(view);
                Canvas.ForceUpdateCanvases();
                test(view);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void TutorialShadeFillsCanvasWhileTutorialContentStaysInSafeArea()
        {
            WithView(1080,2340,true,view =>
            {
                const BindingFlags methods=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic;
                var canvas=(RectTransform)view.GetComponentInParent<Canvas>().rootCanvas.transform;
                var safe=(RectTransform)view.transform.parent;
                LowerWindowLayout.Bounds(safe,.06f,.04f,.97f,.91f);
                var type=typeof(HeroScreenView).Assembly.GetType("IBM.Presentation.UI.TutorialOverlay",true);
                var catalog=view.GetComponentInParent<HeroScreenPresenter>().catalog;
                var overlay=(Component)type.GetMethod("Create",methods).Invoke(null,new object[]{view,catalog});
                type.GetMethod("Show",methods).Invoke(overlay,new object[]{"Guide","Continue",
                    null,null,null,false,false,null,null});
                var mask=(RectTransform)overlay.transform.Find("BlackMask");

                AssertBounds(mask,canvas);
                AssertBounds((RectTransform)overlay.transform,safe);

                canvas.sizeDelta=new Vector2(1280,2400);
                LowerWindowLayout.Bounds(safe,.03f,.08f,.94f,.98f);
                type.GetMethod("LateUpdate",methods).Invoke(overlay,null);
                AssertBounds(mask,canvas);
                AssertBounds((RectTransform)overlay.transform,safe);
            });

            void AssertBounds(RectTransform actual,RectTransform expected)
            {
                var a=new Vector3[4];
                var b=new Vector3[4];
                actual.GetWorldCorners(a);
                expected.GetWorldCorners(b);
                for(int i=0;i<a.Length;i++)Assert.That(Vector3.Distance(a[i],b[i]),Is.LessThan(.01f),actual.name);
            }
        }

        static RectTransform[] Windows(HeroScreenView v) => new[]
        {
            v.panel, (RectTransform)v.equipment.transform, (RectTransform)v.equipmentSwap.transform,
            (RectTransform)v.powersBrowser.transform, (RectTransform)v.reset.transform,
            v.resetFlow.card
        };

        static TMP_Text[] Titles(HeroScreenView v) => new[]
        {
            v.equipment.transform.Find("EquipmentHeader/Title").GetComponent<TMP_Text>(),
            v.equipmentSwap.title, v.powersBrowser.title, v.reset.title, v.resetFlow.title
        };

        static void SameSkin(Image target,Image reference)
        {
            Assert.That(target.sprite,Is.SameAs(reference.sprite),target.name);
            Assert.That(target.overrideSprite,Is.SameAs(reference.overrideSprite),target.name);
            Assert.That(target.mainTexture,Is.SameAs(reference.mainTexture),target.name);
            Assert.That(target.material,Is.SameAs(reference.material),target.name);
            Assert.That(target.color,Is.EqualTo(reference.color),target.name);
            Assert.That(target.type,Is.EqualTo(reference.type),target.name);
            Assert.That(target.pixelsPerUnitMultiplier,Is.EqualTo(reference.pixelsPerUnitMultiplier),target.name);
            Assert.That(target.preserveAspect,Is.EqualTo(reference.preserveAspect),target.name);
            Assert.That(target.fillCenter,Is.EqualTo(reference.fillCenter),target.name);
            Assert.That(target.useSpriteMesh,Is.EqualTo(reference.useSpriteMesh),target.name);
        }

        [TestCase(1206,2622)] [TestCase(1080,1920)]
        public void AllWindowBackgroundsAndHeadersFollowHeroAsSingleSkinSource(int width,int height)
        {
            WithView(width,height,false,v =>
            {
                var background=v.panel.GetComponent<Image>();
                var header=v.panel.Find("HeroHeader").GetComponent<Image>();
                // Change the instance, not the catalog: consumers must follow the actual Hero.
                background.pixelsPerUnitMultiplier=.93f;background.color=new Color(.9f,.8f,.7f,.95f);
                header.pixelsPerUnitMultiplier=1.17f;header.color=new Color(.8f,.9f,1,.9f);
                header.overrideSprite=background.sprite;
                var blockers=new List<bool>();foreach(var window in Windows(v))blockers.Add(window.GetComponent<Image>().raycastTarget);
                LowerWindowLayout.Apply(v);
                v.equipmentSwap.Invalidate();v.equipmentSwap.Reflow();
                v.resetFlow.Reflow();v.powersBrowser.Invalidate();v.powersBrowser.Reflow();
                v.reset.Invalidate();v.reset.Reflow();
                int i=0;foreach(var window in Windows(v))
                {
                    var image=window.GetComponent<Image>();SameSkin(image,background);
                    Assert.That(image.raycastTarget,Is.EqualTo(blockers[i++]),window.name);
                }
                foreach(var title in Titles(v))SameSkin(title.transform.parent.GetComponent<Image>(),header);
            });
        }

        static List<UIVertex> Vertices(Image image)
        {
            using(var helper=new VertexHelper())
            {
                image.GetType().GetMethod("OnPopulateMesh",BindingFlags.Instance|BindingFlags.NonPublic,
                    null,new[]{typeof(VertexHelper)},null).Invoke(image,new object[]{helper});
                var vertices=new List<UIVertex>();helper.GetUIVertexStream(vertices);return vertices;
            }
        }

        [TestCase(1206,2622,false)] [TestCase(1080,1920,false)]
        [TestCase(1206,2622,true)] [TestCase(1080,1920,true)]
        public void CandidateAndPreparationHeaderMeshMatchesHeroAtSamePlateSize(int width,int height,bool preparation)
        {
            WithView(width,height,false,v =>
            {
                var hero=v.panel.Find("HeroHeader").GetComponent<Image>();
                hero.pixelsPerUnitMultiplier=.91f; // catches a consumer still hardcoding .72
                LowerWindowLayout.Apply(v);
                var target=(preparation?v.resetFlow.heading:v.equipmentSwap.heading).GetComponent<Image>();
                // Width expansion is intentional; compare the Hero skin at that same width.
                hero.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,target.rectTransform.rect.width);
                var expected=Vertices(hero);var actual=Vertices(target);
                Assert.That(actual.Count,Is.GreaterThan(0));Assert.That(actual.Count,Is.EqualTo(expected.Count));
                for(int i=0;i<expected.Count;i++)
                {
                    Assert.That(Vector3.Distance(actual[i].position,expected[i].position),Is.LessThan(.01f));
                    Assert.That(actual[i].color,Is.EqualTo(expected[i].color));
                    Assert.That(Vector4.Distance(actual[i].uv0,expected[i].uv0),Is.LessThan(.0001f));
                }
            });
        }

        [TestCase(1206,2622,false)] [TestCase(1080,1920,false)]
        [TestCase(1206,2622,true)] [TestCase(1080,1920,true)]
        public void ProductionWindowsAndHeaderBaselinesMatchHero(int width, int height, bool insets)
        {
            WithView(width,height,insets,v =>
            {
                var reference = v.panel.Find("HeroHeader/HeroLabel").GetComponent<TMP_Text>();
                LowerWindowLayout.Apply(v);
                var left=new Vector3[4];
                ((RectTransform)v.tabs[0].transform).GetWorldCorners(left);
                var shopArea=(RectTransform)v.dialog.transform.parent;
                var halfWidth=Mathf.Min(shopArea.rect.width*.94f,shopArea.rect.height*.95f*404/794)*.5f;
                var shopLeft=shopArea.TransformPoint(shopArea.rect.center-Vector2.right*halfWidth);
                var shopRight=shopArea.TransformPoint(shopArea.rect.center+Vector2.right*halfWidth);
                foreach(var overlay in new[]{(RectTransform)v.world.transform,(RectTransform)v.collections.transform})
                {
                    var edges=new Vector3[4];overlay.GetWorldCorners(edges);
                    Assert.That(edges[0].x,Is.EqualTo(shopLeft.x).Within(.02f));
                    Assert.That(edges[0].y,Is.EqualTo(left[1].y).Within(.02f));
                    Assert.That(edges[2].x,Is.EqualTo(shopRight.x).Within(.02f));
                }
                var heroCorners = new Vector3[4]; v.panel.GetWorldCorners(heroCorners);
                var headerCorners = new Vector3[4]; ((RectTransform)reference.transform.parent).GetWorldCorners(headerCorners);
                var titleCorners = new Vector3[4]; reference.rectTransform.GetWorldCorners(titleCorners);
                foreach (var window in Windows(v))
                {
                    var corners = new Vector3[4]; window.GetWorldCorners(corners);
                    for (int i=0;i<4;i++) Assert.That(Vector3.Distance(corners[i],heroCorners[i]),Is.LessThan(.02f),window.name);
                }
                foreach (var title in Titles(v))
                {
                    var corners = new Vector3[4]; ((RectTransform)title.transform.parent).GetWorldCorners(corners);
                    Assert.That(corners[0].y,Is.EqualTo(headerCorners[0].y).Within(.02f),title.transform.parent.name);
                    Assert.That(corners[1].y,Is.EqualTo(headerCorners[1].y).Within(.02f));
                    title.rectTransform.GetWorldCorners(corners);
                    Assert.That(corners[0].x,Is.EqualTo(titleCorners[0].x).Within(.02f));
                    Assert.That(corners[0].y,Is.EqualTo(titleCorners[0].y).Within(.02f));
                    Assert.That(title.font,Is.SameAs(reference.font));
                    Assert.That(title.fontSizeMax,Is.EqualTo(reference.fontSizeMax));
                    Assert.That(title.textWrappingMode,Is.EqualTo(TextWrappingModes.NoWrap));
                }
                var backParent = v.world.back.transform.parent;
                LowerWindowLayout.Apply(v); LowerWindowLayout.Apply(v);
                Assert.That(v.collections.detailRoot.GetComponentsInChildren<Image>(true).Length,
                    Is.GreaterThan(0));
                Assert.That(v.collections.detailRoot.Find("R01Header").childCount,Is.EqualTo(2));
                Assert.That(v.world.back.transform.parent,Is.SameAs(backParent));
            });
        }

        [TestCase(1206,2622,"Сравнение экипировки")]
        [TestCase(1080,1920,"Equipment comparison")]
        [TestCase(1206,2622,"Подготовка к ресету")]
        [TestCase(1080,1920,"Permanent collection bonuses")]
        public void LongHeadingsExpandWithoutMovingLeftEdgeOrCoveringControls(int width,int height,string text)
        {
            WithView(width,height,false,v =>
            {
                var title = v.equipmentSwap.title;
                title.text = text;
                LowerWindowLayout.Apply(v);
                var header = v.equipmentSwap.heading;
                Assert.That(header.anchorMax.x,Is.InRange(.52f,.97001f));
                title.ForceMeshUpdate(true,true);
                Assert.That(title.isTextOverflowing,Is.False,text);
                var close = (RectTransform)v.world.close.transform;
                v.world.title.text = "1. Очень длинное название локации";
                LowerWindowLayout.Apply(v);
                Assert.That(((RectTransform)v.world.title.transform.parent).anchorMax.x,Is.LessThan(close.anchorMin.x));
            });
        }

        [TestCase(1206,2622)] [TestCase(1080,1920)]
        public void ReflowKeepsScrollBelowHeaderAndPreservesPositions(int width,int height)
        {
            WithView(width,height,false,v =>
            {
                v.powersBrowser.Reflow(); v.reset.Reflow(); v.equipmentSwap.Reflow(); v.resetFlow.Reflow();
                foreach (var scroll in new[]{v.powersBrowser.scroll,v.reset.scroll,v.equipmentSwap.scroll,v.resetFlow.scroll})
                {
                    Assert.That(scroll.viewport.rect.height,Is.GreaterThan(40),scroll.name);
                    var viewport = new Vector3[4]; scroll.viewport.GetWorldCorners(viewport);
                    var header = new Vector3[4]; ((RectTransform)v.panel.Find("HeroHeader")).GetWorldCorners(header);
                    Assert.That(viewport[1].y,Is.LessThan(header[0].y),scroll.name);
                    Assert.That(scroll.horizontal,Is.False);
                    var fitter=scroll.content.GetComponent<ContentSizeFitter>();if(fitter!=null)fitter.enabled=false;
                    scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,4000);
                    scroll.verticalNormalizedPosition=.35f;
                }
                LowerWindowLayout.Apply(v);
                foreach (var scroll in new[]{v.powersBrowser.scroll,v.reset.scroll,v.equipmentSwap.scroll,v.resetFlow.scroll})
                    Assert.That(scroll.verticalNormalizedPosition,Is.EqualTo(.35f).Within(.001f),scroll.name);
            });
        }

        [TestCase(1206,2622,"ru")] [TestCase(1080,1920,"ru")]
        [TestCase(1206,2622,"en")] [TestCase(1080,1920,"en")]
        public void CurrentLocalizedTitlesFitTheirRealReservedZones(int width,int height,string language)
        {
            string original=GameLocalization.Language,preference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");
            bool had=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);
            try
            {
                GameLocalization.SetLanguage(language);
                WithView(width,height,false,v =>
                {
                    var titles=Titles(v);
                    string[] keys={"tab.1","swap.title","powers.browser.title","tab.3","reset.flow.prepare.title",
                        "collections.title","collections.bonuses","world"};
                    for(int i=0;i<titles.Length;i++)titles[i].text=GameLocalization.Text(keys[i]);
                    LowerWindowLayout.Apply(v);
                    foreach(var title in titles)
                    {
                        title.ForceMeshUpdate(true,true);
                        Assert.That(title.isTextOverflowing,Is.False,language+": "+title.text);
                    }
                    foreach(string key in new[]{"C001","C002","C003","C004","C005","C006","C007","C008"})
                    {
                        v.collections.detailTitle.text=GameLocalization.Text(key);LowerWindowLayout.Apply(v);
                        v.collections.detailTitle.ForceMeshUpdate(true,true);
                        Assert.That(v.collections.detailTitle.isTextOverflowing,Is.False,language+": "+key);
                    }
                });
            }
            finally
            {
                GameLocalization.SetLanguage(original);
                if(had)PlayerPrefs.SetString(GameLocalization.PreferenceKey,preference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);
                PlayerPrefs.Save();
            }
        }

        [Test] public void ModalSurfacesAreExcludedAndDirectResetPreparationUsesStandardHeader()
        {
            WithView(1206,2622,false,v =>
            {
                var settings = v.settings.panel.anchorMin;
                var choice = ((RectTransform)v.powerChoice.transform).anchorMax;
                typeof(ResetPreparationPresenter).GetProperty("Phase").SetValue(v.resetFlow,ResetFlowPhase.Preparation);
                LowerWindowLayout.Apply(v); v.resetFlow.Reflow();
                Assert.That(v.settings.panel.anchorMin,Is.EqualTo(settings));
                Assert.That(((RectTransform)v.powerChoice.transform).anchorMax,Is.EqualTo(choice));
                Assert.That(v.resetFlow.heading.rect.height,Is.EqualTo(v.panel.rect.height*.125f).Within(.01f));
                Assert.That(v.resetFlow.heading.Find("R01Icon").gameObject.activeSelf,Is.True);
            });
        }
    }
}
