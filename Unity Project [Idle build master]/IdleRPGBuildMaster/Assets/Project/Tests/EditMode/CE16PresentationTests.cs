using System;
using System.Linq;
using IBM.Authoring;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class CE16PresentationTests
    {
        const string Root = "Assets/Project/Content/Authoring/Presentation/";
        static T Load<T>(string name) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(Root+name+".asset");
        static GameContentAsset Content => AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
        [Test] public void AllHundredPowersUseTheSameExplicitIconsInChoiceAndBrowser()
        {
            var choice=Load<PowerPresentationCatalog>("PowerChoicePresentation");
            var browser=Load<PowerPresentationCatalog>("PowersBrowserPresentation");
            Assert.That(Content.powers.Length,Is.EqualTo(100));
            Assert.That(choice.entries.Select(e=>e.powerId).Distinct().Count(),Is.EqualTo(100));
            Assert.That(browser.entries.Select(e=>e.powerId).Distinct().Count(),Is.EqualTo(100));
            foreach(var power in Content.powers)
            {
                Assert.That(choice.Find(power.id),Is.Not.Null,power.id);
                Assert.That(choice.Find(power.id).icon,Is.Not.Null,power.id);
                Assert.That(browser.Find(power.id).icon,Is.SameAs(choice.Find(power.id).icon),power.id);
                Assert.That(choice.Find(power.id).icon,Is.Not.SameAs(choice.fallbackIcon),power.id);
            }
        }
        [Test] public void EveryProductionEnemyHasExactBattleAndPortraitBindings()
        {
            var hero=Load<HeroScreenCatalog>("HeroScreenCatalog");var world=Load<WorldScreenCatalog>("WorldScreenCatalog");
            Assert.That(Content.enemies.Length,Is.GreaterThanOrEqualTo(1154));
            foreach(var enemy in Content.enemies)
            {
                Assert.That(hero.Sprite(enemy.id),Is.Not.Null,enemy.id);
                Assert.That(world.art.Any(a=>a.id=="portrait."+enemy.id&&a.sprite!=null),Is.True,enemy.id);
                var visible=hero.VisibleBounds(hero.Sprite(enemy.id));Assert.That(visible.width,Is.GreaterThan(0));Assert.That(visible.height,Is.GreaterThan(0));
            }
            Assert.That(hero.entries.GroupBy(e=>e.id).All(g=>g.Count()==1),Is.True);
            Assert.That(world.art.GroupBy(e=>e.id).All(g=>g.Count()==1),Is.True);
        }
        [TestCase("location-02")] [TestCase("location-03")] [TestCase("location-04")]
        public void EachExpansionLocationHasDistinctRoleSilhouettesAndAnAuthoredBackground(string location)
        {
            var hero=Load<HeroScreenCatalog>("HeroScreenCatalog");var world=Load<WorldScreenCatalog>("WorldScreenCatalog");
            var ids=Content.enemies.Where(e=>e.id.StartsWith(location+".slot-",StringComparison.Ordinal)).Select(e=>e.id).ToArray();
            Assert.That(ids.Select(hero.Sprite).Distinct().Count(),Is.GreaterThanOrEqualTo(3));
            Assert.That(hero.Backdrop(location),Is.Not.Null);Assert.That(hero.Backdrop(location),Is.Not.SameAs(hero.backdrop));
            Assert.That(world.LocationThumbnail(location),Is.Not.Null);Assert.That(world.LocationThumbnail(location),Is.Not.SameAs(hero.backdrop));
            Assert.That(AssetDatabase.GetAssetPath(world.LocationThumbnail(location)),Does.Contain("thumbnail"));
            Assert.That(hero.ActorTint(ids[0]),Is.Not.EqualTo(Color.white));
            Assert.That(hero.ActorTint("location-01.slot-001.grunt-1"),Is.EqualTo(Color.white));
        }
        [TestCase("location-02.quarry-overseer")] [TestCase("location-03.raider-captain")] [TestCase("location-04.citadel-warden")]
        public void BossesUseDedicatedSpritesWithVisibleBounds(string id)
        {
            var hero=Load<HeroScreenCatalog>("HeroScreenCatalog");var sprite=hero.Sprite(id);
            Assert.That(sprite,Is.Not.Null);
            Assert.That(Content.enemies.Where(e=>e.id!=id).Select(e=>hero.Sprite(e.id)),Has.No.Member(sprite),
                "A boss must have its own battle illustration.");
            Assert.That(hero.actorBounds.Any(a=>a.sprite==sprite&&a.local.width>0),Is.True);
            Assert.That(hero.ActorTint(id),Is.EqualTo(Color.white));
            var portrait=Load<WorldScreenCatalog>("WorldScreenCatalog").EnemyPortrait(id);
            var crop=Resources.Load<CombatParticipantArt>("CombatParticipant/ArtBounds").Bounds(portrait);
            Assert.That(crop.width,Is.GreaterThan(0).And.LessThanOrEqualTo(1));Assert.That(crop.height,Is.GreaterThan(0).And.LessThanOrEqualTo(1));
            Assert.That(crop.xMin,Is.GreaterThanOrEqualTo(0));Assert.That(crop.yMax,Is.LessThanOrEqualTo(1));
        }
        [Test] public void ExpansionEnemyFamiliesHaveMatchingBodiesPortraitsAndValidImportedBounds()
        {
            var hero = Load<HeroScreenCatalog>("HeroScreenCatalog");
            var world = Load<WorldScreenCatalog>("WorldScreenCatalog");
            var entries = world.art.ToDictionary(entry => entry.id);
            var portraitBounds = Resources.Load<CombatParticipantArt>("CombatParticipant/ArtBounds");
            // CE16 authored the three expansion families. Later locations use their
            // own art pipeline and are checked by the all-enemies binding test above.
            var enemies = Content.enemies.Where(e => e.id.StartsWith("location-02.", StringComparison.Ordinal) ||
                e.id.StartsWith("location-03.", StringComparison.Ordinal) ||
                e.id.StartsWith("location-04.", StringComparison.Ordinal)).ToArray();
            Assert.That(enemies.Length, Is.EqualTo(913));
            foreach (var enemy in enemies)
            {
                var id = enemy.id;
                var parts = id.Split('.');
                string location = parts[0].Substring("location-".Length);
                string family = parts.Length == 2 ? "boss" + int.Parse(location)
                    : "l" + location + "_" + parts[2].Substring(0, parts[2].LastIndexOf('-')).Replace('-', '_');
                var body = hero.Sprite(id);
                var face = world.EnemyPortrait(id);
                Assert.That(body.name, Is.EqualTo("enemy_" + family), id);
                Assert.That(face.name, Is.EqualTo("portrait_" + family), id);
                Assert.That(world.Sprite(id), Is.SameAs(body), id);
                foreach (var entry in new[] { entries[id], entries["portrait." + id] })
                {
                    var sprite = entry.sprite;
                    var crop = entry.visiblePixels;
                    Assert.That(world.VisiblePixels(sprite), Is.EqualTo(crop), id);
                    Assert.That(crop.width, Is.GreaterThan(0), id);
                    Assert.That(crop.height, Is.GreaterThan(0), id);
                    Assert.That(crop.xMin, Is.GreaterThanOrEqualTo(sprite.rect.xMin), id);
                    Assert.That(crop.yMin, Is.GreaterThanOrEqualTo(sprite.rect.yMin), id);
                    Assert.That(crop.xMax, Is.LessThanOrEqualTo(Mathf.Min(sprite.rect.xMax, sprite.texture.width)), id);
                    Assert.That(crop.yMax, Is.LessThanOrEqualTo(Mathf.Min(sprite.rect.yMax, sprite.texture.height)), id);
                }
                var local = hero.VisibleBounds(body);
                var bodyPixels = entries[id].visiblePixels;
                Assert.That(local.x * body.pixelsPerUnit + body.pivot.x, Is.EqualTo(bodyPixels.x).Within(.01f), id);
                Assert.That(local.y * body.pixelsPerUnit + body.pivot.y, Is.EqualTo(bodyPixels.y).Within(.01f), id);
                Assert.That(local.width * body.pixelsPerUnit, Is.EqualTo(bodyPixels.width).Within(.01f), id);
                Assert.That(local.height * body.pixelsPerUnit, Is.EqualTo(bodyPixels.height).Within(.01f), id);
                var pixels = entries["portrait." + id].visiblePixels;
                var normalized = portraitBounds.Bounds(face);
                Assert.That(normalized.x * face.rect.width, Is.EqualTo(pixels.x).Within(.01f), id);
                Assert.That(normalized.y * face.rect.height, Is.EqualTo(pixels.y).Within(.01f), id);
                Assert.That(normalized.width * face.rect.width, Is.EqualTo(pixels.width).Within(.01f), id);
                Assert.That(normalized.height * face.rect.height, Is.EqualTo(pixels.height).Within(.01f), id);
            }
        }
        [TestCase("quarry-sigil","C006")] [TestCase("scout-charm","C007")] [TestCase("warden-heart","C008")]
        public void NamedItemCollectionsAndWorldUseOneImageAndEveryEffectHasAnIcon(string id,string collection)
        {
            var equipment=Load<EquipmentScreenCatalog>("EquipmentScreenCatalog");var collections=Load<CollectionsCatalog>("CollectionsCatalog");
            var world=Load<WorldScreenCatalog>("WorldScreenCatalog");var icon=equipment.ItemSprite(id);
            Assert.That(icon,Is.Not.Null);Assert.That(collections.Icon(collection),Is.SameAs(icon));Assert.That(world.Sprite(id),Is.SameAs(icon));
            foreach(var effect in Content.items.Single(i=>i.id==id).effectIds)Assert.That(equipment.EffectSprite(effect),Is.Not.Null,effect);
        }
        [Test] public void TimedStatusesHaveIconsInsteadOfExperienceFallback()
        {
            var hero=Load<HeroScreenCatalog>("HeroScreenCatalog");
            foreach(var id in new[]{"P013.str","P016.as","P016.ev","P020.debuff","P021.as"})
            {Assert.That(hero.Sprite(id),Is.Not.Null,id);Assert.That(hero.Sprite(id),Is.Not.SameAs(hero.Sprite("exp")),id);}
        }
        [UnityEngine.TestTools.UnityTest] public System.Collections.IEnumerator ModalRaycastsBlockAutoAndClosingRestoresItsHitTarget()
        {
            var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            var eventObject=new GameObject("IsolatedRaycastEvents");
            var cameraObject=new GameObject("IsolatedRaycastCamera");
            var target=new RenderTexture(360,780,24);
            try
            {
                var events=eventObject.AddComponent<UnityEngine.EventSystems.EventSystem>();
                // Render a real portrait canvas at mouse coordinates that fit on the host display.
                // Rendering also assigns Graphic.depth when the editor Game view is not visible.
                var camera=cameraObject.AddComponent<Camera>();
                camera.enabled=false;camera.orthographic=true;camera.targetTexture=target;
                var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=camera;canvas.planeDistance=10;
                var view=root.GetComponentInChildren<HeroScreenView>(true);var layout=view.GetComponent<UnifiedCombatHeaderLayout>();
                var raycaster=root.GetComponent<UnityEngine.UI.GraphicRaycaster>();
                Canvas.ForceUpdateCanvases();layout.Apply();Canvas.ForceUpdateCanvases();
                foreach(var modal in new[]{view.settings.transform,view.dialog.transform})
                {
                    modal.gameObject.SetActive(true);modal.SetAsLastSibling();
                    if(modal==view.settings.transform)view.settings.Reflow();
                    layout.Apply();Canvas.ForceUpdateCanvases();yield return null;
                    Canvas.ForceUpdateCanvases();camera.Render();
                    var pointer=new UnityEngine.EventSystems.PointerEventData(events){position=RectTransformUtility.WorldToScreenPoint(camera,layout.auto.TransformPoint(layout.auto.rect.center))};
                    Assert.That(camera.pixelRect.Contains(pointer.position),Is.True,"AUTO centre must be inside the rendered portrait.");
                    var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();raycaster.Raycast(pointer,hits);
                    Assert.That(hits.Count,Is.GreaterThan(0),"point="+pointer.position+" screen="+Screen.width+"x"+Screen.height+" canvas="+canvas.pixelRect+" auto="+layout.auto.rect+" registered="+UnityEngine.UI.GraphicRegistry.GetGraphicsForCanvas(canvas).Count);Assert.That(hits[0].gameObject.transform.IsChildOf(modal),Is.True,hits[0].gameObject.name);
                    modal.gameObject.SetActive(false);layout.Apply();Canvas.ForceUpdateCanvases();yield return null;Canvas.ForceUpdateCanvases();camera.Render();hits.Clear();raycaster.Raycast(pointer,hits);
                    Assert.That(hits.Count,Is.GreaterThan(0));Assert.That(hits[0].gameObject.transform.IsChildOf(layout.auto),Is.True,hits[0].gameObject.name);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(eventObject);
                UnityEngine.Object.DestroyImmediate(cameraObject);
                target.Release();UnityEngine.Object.DestroyImmediate(target);
            }
        }
        [TestCase(1206,2622)] [TestCase(1080,1800)]
        public void HeaderLayoutKeepsAutoBelowOpenedModalWithoutMovingOrDisablingIt(int width,int height)
        {
            var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            try
            {
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)root.transform).sizeDelta=new Vector2(width,height);
                var view=root.GetComponentInChildren<HeroScreenView>(true);var layout=view.GetComponent<UnifiedCombatHeaderLayout>();
                Canvas.ForceUpdateCanvases();layout.Apply();var position=layout.auto.anchoredPosition;
                foreach(var modal in new[]{view.settings.transform,view.dialog.transform})
                {
                    modal.gameObject.SetActive(true);modal.SetAsLastSibling();
                    for(int i=0;i<10;i++)layout.Apply();
                    var common=layout.auto.parent;
                    while(!modal.IsChildOf(common))common=common.parent;
                    Transform autoBranch=layout.auto,modalBranch=modal;
                    while(autoBranch.parent!=common)autoBranch=autoBranch.parent;
                    while(modalBranch.parent!=common)modalBranch=modalBranch.parent;
                    Assert.That(autoBranch.GetSiblingIndex(),Is.LessThan(modalBranch.GetSiblingIndex()));
                    Assert.That(layout.auto.anchoredPosition,Is.EqualTo(position));Assert.That(layout.auto.gameObject.activeSelf,Is.True);
                    modal.gameObject.SetActive(false);
                }
                layout.Apply();Assert.That(layout.auto.GetSiblingIndex(),Is.GreaterThan(view.panel.GetSiblingIndex()));
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
