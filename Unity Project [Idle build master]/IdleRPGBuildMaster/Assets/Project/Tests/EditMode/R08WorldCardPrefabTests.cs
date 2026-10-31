using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Tests.EditMode
{
    public sealed class R08WorldCardPrefabTests
    {
        const string Folder="Assets/Project/Prefabs/UI/World/R08/";
        static GameObject Load(string name)
        {var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+name+".prefab");Assert.That(asset,Is.Not.Null,name);return asset;}

        [TestCase("Current",true,false,false)]
        [TestCase("Completed",true,true,false)]
        [TestCase("Locked",false,false,true)]
        [TestCase("Available",true,false,false)]
        public void StateVariantsRetainSharedLayoutAndCorrectControls(string state,bool accessible,bool completed,bool locked)
        {
            var card=Load("WorldLocation"+state);var row=card.GetComponent<WorldRowView>();
            Assert.That(PrefabUtility.GetPrefabAssetType(card),Is.EqualTo(PrefabAssetType.Variant));
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(card).name,Is.EqualTo("WorldLocationCardLayout"));
            Assert.That(row.title,Is.Not.Null);Assert.That(row.description,Is.Not.Null);Assert.That(row.actionText,Is.Not.Null);Assert.That(row.guard,Is.Not.Null);
            Assert.That(row.action.interactable,Is.EqualTo(accessible));
            Assert.That(row.marker.gameObject.activeSelf,Is.EqualTo(locked));
            Assert.That(card.transform.Find("BossCheck").gameObject.activeSelf,Is.EqualTo(completed));
            Assert.That(card.transform.Find("WorldStatusCapsule").gameObject.activeSelf,Is.EqualTo(state=="Current"));
            Assert.That(card.transform.Find("ProgressTrack").gameObject.activeSelf,Is.EqualTo(!locked));
            Assert.That(row.selection.gameObject.activeSelf,Is.False,"Blue outline is driven by selection, not card availability.");
            if(completed)Assert.That(row.progress.fillAmount,Is.EqualTo(1));
            if(locked)Assert.That(row.description.text,Does.Contain("Победите босса"));
        }

        [Test] public void ThumbnailUsesHiddenRoundedStencilAndCoverCropWithoutBrownSocket()
        {
            var card=Load("WorldLocationCardLayout");var row=card.GetComponent<WorldRowView>();
            var mask=card.transform.Find("ThumbnailMask").GetComponent<Mask>();
            Assert.That(mask,Is.Not.Null);Assert.That(mask.showMaskGraphic,Is.False);
            Assert.That(mask.GetComponent<UiRoundedPanel>().radius,Is.EqualTo(20));
            Assert.That(row.illustration.transform.parent,Is.EqualTo(mask.transform));
            Assert.That(row.illustration.GetComponent<AspectRatioFitter>().aspectMode,Is.EqualTo(AspectRatioFitter.AspectMode.EnvelopeParent));
            Assert.That(card.transform.Find("ThumbnailSocket"),Is.Null);
        }

        [Test] public void EnemyIconReusesCollectionsBrownBackground()
        {
            var asset=Load("WorldDetailIcon");var icon=asset.GetComponent<WorldDetailIcon>();
            var image=asset.transform.Find("BrownBackground").GetComponent<Image>();
            Assert.That(AssetDatabase.GetAssetPath(image.sprite),Is.EqualTo("Assets/Project/Art/UI/Collections/Owner/Brown_Panel.png"));
            Assert.That(icon.icon.transform.parent,Is.EqualTo(image.transform));
            Assert.That(image.GetComponent<Mask>().showMaskGraphic,Is.True);
            Assert.That(icon.icon.rectTransform.anchorMin.x,Is.EqualTo(.10f));
            Assert.That(icon.icon.rectTransform.anchorMax.x,Is.EqualTo(.90f));
            Assert.That(icon.portraitVisiblePixels.width,Is.LessThan(icon.portraitSource.texture.width),"Use R07 visible artwork bounds, not the full PNG.");
            var instance=Object.Instantiate(asset);
            try
            {
                var view=instance.GetComponent<WorldDetailIcon>();view.ApplyPortraitCrop();
                Assert.That(view.icon.sprite.rect,Is.EqualTo(view.portraitVisiblePixels));
                Assert.That(view.icon.sprite.texture,Is.SameAs(view.portraitSource.texture));
            }
            finally{Object.DestroyImmediate(instance);}
            Assert.That(icon.caption,Is.Not.Null);
        }

        [Test] public void DetailHeaderAndBodyUseOneFullWidthOverlappingSprite()
        {
            var asset=Load("WorldDetailsShell");var image=asset.GetComponent<Image>();
            Assert.That(AssetDatabase.GetAssetPath(image.sprite),Does.EndWith("/World/details_panel_with_header.png"));
            Assert.That(image.type,Is.EqualTo(Image.Type.Sliced));
            Assert.That(asset.transform.Find("Header"),Is.Null,"No narrower inset strip on top of the body.");
        }

        [Test] public void StatusCapsuleUsesNativeRoundedLayersWithoutSettingsWhiteFrame()
        {
            var asset=Load("WorldStatusCapsule");var panel=asset.GetComponent<UiRoundedPanel>();
            Assert.That(panel.palette,Is.EqualTo(UiPanelPalette.Custom));Assert.That(panel.radius,Is.EqualTo(30.5f));
            Assert.That(panel.sprite,Is.Null);
            Assert.That(asset.transform.Find("Face").GetComponent<UiRoundedPanel>().palette,Is.EqualTo(UiPanelPalette.Custom));
            Assert.That(asset.transform.Find("Rim"),Is.Null);Assert.That(asset.transform.Find("Gloss"),Is.Null);
            Assert.That(asset.transform.Find("Caption"),Is.Not.Null);
        }

        [Test] public void BackUsesFullArrowGeometryAndButton()
        {
            var asset=Load("WorldBackButton");Assert.That(asset.GetComponent<Button>(),Is.Not.Null);
            Assert.That(asset.GetComponentInChildren<WorldNavigationSymbol>().kind,Is.EqualTo(WorldNavigationSymbolKind.BackArrow));
            Assert.That(asset.GetComponentsInChildren<TMPro.TMP_Text>(),Is.Empty,"Arrow cannot depend on a font glyph.");
        }

        [Test] public void CurrentMarkerUsesBlueLocationSymbol()
        {
            var symbol=Load("WorldCurrentLocationMarker").GetComponent<WorldNavigationSymbol>();
            Assert.That(symbol.kind,Is.EqualTo(WorldNavigationSymbolKind.CurrentLocation));Assert.That(symbol.raycastTarget,Is.False);
        }

        [Test] public void CardContentHasAtLeastFortyReferencePixelsOfOuterPadding()
        {
            var card=Load("WorldLocationCardLayout");var row=card.GetComponent<WorldRowView>();
            foreach(var name in new[]{"ThumbnailMask","ProgressTrack","Stages","WorldStatusCapsule","Title"})
            {
                var rect=(RectTransform)card.transform.Find(name);
                float left=rect.anchorMin.x*1120+rect.offsetMin.x,right=rect.anchorMax.x*1120+rect.offsetMax.x;
                float bottom=rect.anchorMin.y*260+rect.offsetMin.y,top=rect.anchorMax.y*260+rect.offsetMax.y;
                Assert.That(left,Is.GreaterThanOrEqualTo(40),name+" left");Assert.That(1120-right,Is.GreaterThanOrEqualTo(40),name+" right");
                Assert.That(bottom,Is.GreaterThanOrEqualTo(40),name+" bottom");Assert.That(260-top,Is.GreaterThanOrEqualTo(40),name+" top");
            }
        }
    }
}
