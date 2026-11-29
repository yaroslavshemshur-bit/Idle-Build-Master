using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public interface IHeroRevivePort
    {
        string ReviveTarget { get; }
        bool ReviveAvailable { get; }
        void StartReviveAdvertisement();
    }

    public sealed partial class HeroScreenPresenter
    {
        Button reviveButton;
        RectTransform reviveHitTarget;
        Image reviveArtwork;
        TMP_Text reviveRecovery;
        string displayedReviveTarget;

        void RenderRewardedRevive()
        {
            ActorBinding hero=null;
            foreach(var actor in actors.Values)if(actor.data.Hero){hero=actor;break;}
            var revivePort=port as IHeroRevivePort;
            string target=revivePort?.ReviveTarget;
            bool recovering=revivePort!=null && hero!=null && hero.data.Life==ActorLifeState.Downed &&
                hero.data.Hp.CompareTo(hero.data.MaxHp)<0 && hero.hud.compactRoot!=null;
            if(!recovering)
            {
                displayedReviveTarget=null;
                if(reviveButton!=null)reviveButton.gameObject.SetActive(false);
                if(reviveRecovery!=null)reviveRecovery.gameObject.SetActive(false);
                return;
            }
            if(reviveButton==null)
            {
                var sprite=Resources.Load<Sprite>("RewardedRevive/HeartWings");
                if(sprite==null)return;
                var root=new GameObject("RewardedRevive",typeof(RectTransform),typeof(Image),typeof(Button));
                reviveHitTarget=root.GetComponent<RectTransform>();
                // A fixed, generous hit target; only the child artwork floats.
                var hit=root.GetComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
                reviveButton=root.GetComponent<Button>();
                var artwork=new GameObject("HeartWings",typeof(RectTransform),typeof(Image));
                reviveArtwork=artwork.GetComponent<Image>();reviveArtwork.rectTransform.SetParent(reviveHitTarget,false);
                reviveArtwork.rectTransform.anchorMin=Vector2.zero;reviveArtwork.rectTransform.anchorMax=Vector2.one;
                reviveArtwork.rectTransform.sizeDelta=Vector2.zero;reviveArtwork.sprite=sprite;
                reviveArtwork.preserveAspect=true;reviveArtwork.raycastTarget=false;
                reviveButton.targetGraphic=reviveArtwork;
                var colors=reviveButton.colors;colors.normalColor=Color.white;colors.highlightedColor=Color.white;
                colors.pressedColor=new Color(.85f,.85f,.85f,1);colors.disabledColor=new Color(.5f,.5f,.5f,.5f);
                reviveButton.colors=colors;reviveButton.navigation=new Navigation{mode=Navigation.Mode.None};
                reviveButton.onClick.AddListener(ClickRewardedRevive);
                reviveRecovery=Instantiate(hero.hud.title);
                reviveRecovery.name="ReviveRecovery";reviveRecovery.raycastTarget=false;
                var localized=reviveRecovery.GetComponent<UiCatalogLabel>();
                if(localized!=null){localized.catalog=catalog;localized.key="recovering";}
                reviveRecovery.alignment=TextAlignmentOptions.Center;reviveRecovery.enableAutoSizing=false;
                reviveRecovery.fontSize=26;reviveRecovery.textWrappingMode=TextWrappingModes.NoWrap;
                reviveRecovery.color=Color.white;reviveRecovery.outlineColor=new Color32(55,41,28,255);reviveRecovery.outlineWidth=.18f;
            }
            var parent=hero.hud.compactRoot;
            if(reviveHitTarget.parent!=parent)reviveHitTarget.SetParent(parent,false);
            if(reviveRecovery.transform.parent!=parent)reviveRecovery.rectTransform.SetParent(parent,false);
            reviveHitTarget.anchorMin=reviveHitTarget.anchorMax=new Vector2(.5f,1);
            reviveHitTarget.pivot=new Vector2(.5f,.5f);reviveHitTarget.sizeDelta=new Vector2(180,164);
            // The health bar is offset 14 reference pixels from CompactHud's center.
            reviveHitTarget.anchoredPosition=new Vector2(14,140);
            var header = view.GetComponent<UnifiedCombatHeaderLayout>();
            if (header && header.wardrobe && header.chest && header.chest.gameObject.activeInHierarchy)
            {
                var chestCorner = parent.InverseTransformPoint(header.chest.TransformPoint(header.chest.rect.max));
                var chestBottom = parent.InverseTransformPoint(header.chest.TransformPoint(header.chest.rect.min)).y;
                var center = reviveHitTarget.localPosition;
                if (center.y + reviveHitTarget.rect.yMax > chestBottom && center.y + reviveHitTarget.rect.yMin < chestCorner.y)
                {
                    float overlap = chestCorner.x - (center.x + reviveHitTarget.rect.xMin);
                    if (overlap > 0) reviveHitTarget.anchoredPosition += Vector2.right * (overlap + 12);
                }
            }
            var label=reviveRecovery.rectTransform;label.anchorMin=label.anchorMax=new Vector2(.5f,1);
            label.pivot=new Vector2(.5f,.5f);label.sizeDelta=new Vector2(300,38);label.anchoredPosition=new Vector2(14,34);
            reviveRecovery.text=catalog.Text("recovering");reviveRecovery.gameObject.SetActive(true);
            reviveButton.gameObject.SetActive(target!=null);displayedReviveTarget=target;
            reviveButton.interactable=target!=null && revivePort.ReviveAvailable && !InputBusy();
            reviveArtwork.rectTransform.anchoredPosition=new Vector2(0,5*Mathf.Sin(Time.unscaledTime*Mathf.PI*2/2.4f));
        }

        void ClickRewardedRevive()
        {
            var revivePort=port as IHeroRevivePort;
            // Recheck the authoritative death; a stale rendered button is not enough.
            if(InputBusy() || revivePort==null || !revivePort.ReviveAvailable || displayedReviveTarget==null ||
                displayedReviveTarget!=revivePort.ReviveTarget)return;
            reviveButton.interactable=false;
            revivePort.StartReviveAdvertisement();
            Refresh();
        }
    }
}
