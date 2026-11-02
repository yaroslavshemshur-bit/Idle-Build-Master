using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class CE16StatusBadgeTests
    {
        [TestCase(450)] [TestCase(1080)] [TestCase(1206)]
        public void StatusIconsRemainReadableAndSeparatedInsideActorHud(int screenWidth)
        {
            var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/ActorHud.prefab"));
            try
            {
                var hud=go.GetComponent<ActorHudView>();float scale=screenWidth/1206f;
                Assert.That(hud.effectIcons.Length,Is.EqualTo(3),"HUD status slots are independent of the five transient stroke VFX budget.");
                var readiness=(RectTransform)hud.readiness.transform.parent;
                float previousRight=0;
                foreach(var icon in hud.effectIcons)
                {
                    var slot=(RectTransform)icon.transform.parent;
                    Assert.That(slot.rect.width,Is.EqualTo(slot.rect.height));
                    Assert.That(slot.rect.width*scale,Is.GreaterThanOrEqualTo(14),"Minimum badge size at the smallest reviewed window.");
                    Assert.That(icon.rectTransform.rect.width*scale,Is.GreaterThanOrEqualTo(13));
                    Assert.That(slot.anchoredPosition.x,Is.GreaterThanOrEqualTo(previousRight));
                    Assert.That(slot.anchoredPosition.x+slot.rect.width,Is.LessThanOrEqualTo(205));
                    Assert.That(-slot.anchoredPosition.y,Is.GreaterThanOrEqualTo(-readiness.anchoredPosition.y+readiness.rect.height+4));
                    Assert.That(-slot.anchoredPosition.y+slot.rect.height,Is.LessThanOrEqualTo(hud.compactRoot.rect.height));
                    previousRight=slot.anchoredPosition.x+slot.rect.width+5;
                }
                foreach(var count in hud.effectCounts)Assert.That(count.fontSize,Is.EqualTo(16));
            }
            finally{Object.DestroyImmediate(go);}
        }
    }
}
