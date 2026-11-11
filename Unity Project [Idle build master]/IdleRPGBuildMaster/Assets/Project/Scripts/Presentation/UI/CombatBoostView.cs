using System;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public interface ICombatBoostPort
    {
        long CombatBoostExpiresUtcTicks {get;}
        long CombatBoostUtcTicks {get;}
        bool CombatBoostBusy {get;}
        bool CombatBoostAdAvailable {get;}
        void StartCombatBoostAdvertisement();
    }

    public sealed class CombatBoostView:MonoBehaviour
    {
        HeroScreenView view;HeroScreenCatalog catalog;ICombatBoostPort port;IShopScreenPort ads;
        INoAdsStorePort billing;Func<bool> allowed;
        RectTransform action,overlay,card,header,damageRow,experienceRow;
        Button iconButton,watch,later,abandon,close;
        Image badge,watchVideo;TMP_Text timer,title,damage,experience,duration,status,watchText,laterText,abandonText;
        bool awaiting;float nextRefresh;Vector2 previousSize;string layoutKey;
        bool tutorialActive;
        public bool IsOpen=>overlay!=null&&overlay.gameObject.activeSelf;
        static string T(string suffix)=>GameLocalization.Text("boost."+suffix);

        public static CombatBoostView Ensure(HeroScreenView view,HeroScreenCatalog catalog)
        {
            var component=view.GetComponent<CombatBoostView>()??view.gameObject.AddComponent<CombatBoostView>();
            if(component.action==null){component.view=view;component.catalog=catalog;component.Build();}
            return component;
        }
        public void Bind(IHeroScreenPort source,Func<bool> canOpen)
        {
            port=source as ICombatBoostPort;ads=source as IShopScreenPort;billing=source as INoAdsStorePort;allowed=canOpen;
            action.gameObject.SetActive(port!=null&&!tutorialActive);
            if(port==null){Close();return;}
            Refresh();
            if(ads.ReadAdvertisements().Attempt is AdvertisementAttempt a&&a.Pending&&a.Placement==CombatBoostRules.Placement)Open();
        }
        internal void SetTutorialActive(bool active)
        {
            tutorialActive=active;
            action.gameObject.SetActive(port!=null&&!tutorialActive);
        }
        RectTransform Node(string name,Transform parent)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);return r;}
        Image Picture(string name,Transform parent,Sprite sprite,bool sliced=false)
        {
            var image=Node(name,parent).gameObject.AddComponent<Image>();image.sprite=sprite;
            image.type=sliced?Image.Type.Sliced:Image.Type.Simple;image.preserveAspect=!sliced;image.raycastTarget=false;return image;
        }
        TMP_Text Text(string name,Transform parent,int size,bool heading=false)
        {
            var text=Node(name,parent).gameObject.AddComponent<TextMeshProUGUI>();
            text.font=catalog.font;text.fontSize=size;text.color=new Color32(18,25,61,255);
            text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;
            text.enableAutoSizing=true;text.fontSizeMin=24;text.fontSizeMax=size;
            DisplayTypography.Apply(text,heading);return text;
        }
        Button Button(string name,Transform parent,Sprite sprite,Action pressed,out TMP_Text caption)
        {
            var image=Picture(name,parent,sprite,true);image.raycastTarget=true;
            var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;
            button.navigation=new Navigation{mode=Navigation.Mode.None};button.onClick.AddListener(()=>pressed());
            caption=Text("Label",image.transform,44,true);LowerWindowLayout.Bounds(caption.rectTransform,.06f,.06f,.94f,.94f);
            return button;
        }
        static Sprite Skin(string name)=>Resources.Load<Sprite>("InfoPopup/"+name);
        static void Top(RectTransform r,float x,float y,float w,float h)
        {r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
        void Build()
        {
            var parent=view.panel.parent;
            action=Node("CombatBoostAction",parent);
            var hit=Picture("HitTarget",action,null);hit.color=Color.clear;hit.raycastTarget=true;
            iconButton=hit.gameObject.AddComponent<Button>();iconButton.navigation=new Navigation{mode=Navigation.Mode.None};
            var art=Picture("FlamingSword",hit.transform,Resources.Load<Sprite>("CombatBoost/FlamingSword"));
            LowerWindowLayout.Bounds(art.rectTransform,.075f,.075f,.925f,.925f);iconButton.targetGraphic=art;
            var colors=iconButton.colors;colors.normalColor=colors.highlightedColor=colors.disabledColor=Color.white;
            colors.pressedColor=new Color(.85f,.85f,.85f);iconButton.colors=colors;
            iconButton.onClick.AddListener(Open);
            badge=Picture("RewardedVideo",hit.transform,Resources.Load<Sprite>("OfflineRewardB/RewardedVideo"));
            LowerWindowLayout.Bounds(badge.rectTransform,.64f,.055f,.96f,.375f);
            var timerFace=Picture("Timer",action,catalog.Sprite("shop.wallet_chip"),true);
            timer=Text("Countdown",timerFace.transform,30,true);timer.color=Color.white;
            timer.textWrappingMode=TextWrappingModes.NoWrap;
            LowerWindowLayout.Bounds(timer.rectTransform,.04f,.02f,.96f,.98f);
            overlay=Node("CombatBoostOffer",parent);LowerWindowLayout.Bounds(overlay,0,0,1,1);
            var shade=overlay.gameObject.AddComponent<Image>();shade.color=new Color(0,0,0,.65f);
            var outside=overlay.gameObject.AddComponent<Button>();outside.targetGraphic=shade;outside.transition=Selectable.Transition.None;
            outside.onClick.AddListener(Close);CanvasDimmer.Ensure(shade);
            card=Picture("Card",overlay,Skin("panel_cream"),true).rectTransform;
            card.GetComponent<Image>().raycastTarget=true;card.gameObject.AddComponent<InformationPopupSurface>();
            header=Picture("Header",card,Skin("header_blue"),true).rectTransform;
            title=Text("Title",header,56,true);title.color=Color.white;
            close=Button("Close",header,Skin("button_close"),Close,out var unused);unused.gameObject.SetActive(false);
            damageRow=Benefit("Damage",HeroPrimaryParameters.Icon(1,true),out damage);
            experienceRow=Benefit("Experience",catalog.Sprite("exp"),out experience);
            duration=Text("Duration",card,44,true);status=Text("Status",card,32);
            later=Button("Later",card,catalog.Sprite("shop.button_outline"),Close,out laterText);
            watch=Button("Watch",card,Skin("button_gold"),Activate,out watchText);
            watchVideo=Picture("Video",watch.transform,Resources.Load<Sprite>("OfflineRewardB/RewardedVideo"));
            LowerWindowLayout.Bounds(watchVideo.rectTransform,.05f,.20f,.24f,.80f);
            abandon=Button("Abandon",card,catalog.Sprite("shop.button_outline"),()=>ads?.AbandonAd(),out abandonText);
            overlay.gameObject.SetActive(false);
        }
        RectTransform Benefit(string name,Sprite icon,out TMP_Text label)
        {
            var row=Picture(name,card,Skin("parameters_panel"),true).rectTransform;
            var picture=Picture("Icon",row,icon);LowerWindowLayout.Bounds(picture.rectTransform,.04f,.14f,.17f,.86f);
            label=Text("Effect",row,46,true);label.alignment=TextAlignmentOptions.MidlineLeft;
            LowerWindowLayout.Bounds(label.rectTransform,.21f,.08f,.96f,.92f);return row;
        }
        public void Open()
        {
            if(port==null||tutorialActive||allowed!=null&&!allowed())return;
            Refresh();if(port.CombatBoostExpiresUtcTicks>port.CombatBoostUtcTicks)return;
            overlay.gameObject.SetActive(true);overlay.SetAsLastSibling();layoutKey=null;Refresh();
        }
        public void Close(){if(overlay!=null)overlay.gameObject.SetActive(false);}
        void Activate()
        {
            if(port==null||tutorialActive||allowed!=null&&!allowed())return;
            var a=ads.ReadAdvertisements().Attempt;
            if(a!=null&&a.Pending&&a.Placement==CombatBoostRules.Placement)ads.CheckAd();
            else if(!ads.ReadAdvertisements().Pending&&!port.CombatBoostBusy&&port.CombatBoostAdAvailable&&port.CombatBoostExpiresUtcTicks<=port.CombatBoostUtcTicks)
            {awaiting=true;watch.interactable=false;port.StartCombatBoostAdvertisement();}
            Refresh();
        }
        void Update()
        {
            if(IsOpen&&Keyboard.current?.escapeKey.wasPressedThisFrame==true)Close();
            if(port!=null&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.15f;Refresh();}
        }
        void LateUpdate()
        {
            if(action==null||port==null)return;
            var parent=(RectTransform)action.parent;float scale=parent.rect.width/1206;
            var panelTop=parent.InverseTransformPoint(view.panel.TransformPoint(new Vector2(view.panel.rect.xMin,view.panel.rect.yMax)));
            action.anchorMin=action.anchorMax=action.pivot=Vector2.zero;
            action.anchoredPosition=new Vector2(28*scale,panelTop.y-parent.rect.yMin+10*scale);
            action.sizeDelta=new Vector2(132,164)*scale;
            var hit=(RectTransform)iconButton.transform;hit.anchorMin=hit.anchorMax=hit.pivot=Vector2.zero;
            hit.anchoredPosition=new Vector2(0,32)*scale;hit.sizeDelta=new Vector2(132,132)*scale;
            var chip=(RectTransform)timer.transform.parent;chip.anchorMin=chip.anchorMax=chip.pivot=Vector2.zero;
            chip.anchoredPosition=new Vector2(10,0)*scale;chip.sizeDelta=new Vector2(112,32)*scale;timer.fontSizeMin=timer.fontSizeMax=30*scale;
            if(IsOpen&&previousSize!=overlay.rect.size){previousSize=overlay.rect.size;layoutKey=null;Refresh();}
        }
        void Refresh()
        {
            if(port==null)return;
            var state=ads.ReadAdvertisements();var attempt=state.Attempt;
            bool pending=attempt!=null&&attempt.Pending&&attempt.Placement==CombatBoostRules.Placement;
            long remaining=Math.Max(0,port.CombatBoostExpiresUtcTicks-port.CombatBoostUtcTicks);
            bool active=remaining>0;
            iconButton.interactable=!active&&(allowed==null||allowed());
            badge.gameObject.SetActive(billing?.OwnsNoAds!=true);
            timer.transform.parent.gameObject.SetActive(active);
            long seconds=(remaining+TimeSpan.TicksPerSecond-1)/TimeSpan.TicksPerSecond;
            timer.text=(seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
            if(pending)awaiting=true;
            if(active&&awaiting){awaiting=false;Close();}
            if(!IsOpen)return;
            title.text=T("title");damage.text=T("damage");experience.text=T("experience");duration.text=T("duration");
            bool noAds=billing?.OwnsNoAds==true;
            watchText.text=T(pending?"check":noAds?"activate":"watch");laterText.text=T("later");abandonText.text=T("abandon");
            watchVideo.gameObject.SetActive(!pending&&!noAds);
            LowerWindowLayout.Bounds(watchText.rectTransform,!pending&&!noAds ? .27f : .05f,.06f,.95f,.94f);
            watch.interactable=!active&&!port.CombatBoostBusy&&(pending||!state.Pending&&port.CombatBoostAdAvailable);
            abandon.gameObject.SetActive(pending&&attempt.CanAbandon);abandon.interactable=!port.CombatBoostBusy;
            string message=pending?T("checking"):active?T("active"):!port.CombatBoostAdAvailable?T("unavailable"):
                attempt?.Placement==CombatBoostRules.Placement&&attempt.State==AdvertisementState.Cancelled?T("cancelled"):
                attempt?.Placement==CombatBoostRules.Placement&&attempt.State==AdvertisementState.Failed?T("failed"):
                !string.IsNullOrEmpty(ads.AdError)?T("retry"):state.Pending?T("other.pending"):"";
            status.text=message;status.gameObject.SetActive(message.Length>0);
            string key=GameLocalization.Language+"|"+message+"|"+pending+"|"+noAds+"|"+abandon.gameObject.activeSelf;
            if(key==layoutKey)return;layoutKey=key;Reflow();
        }
        void Reflow()
        {
            float w=Mathf.Min(1040,overlay.rect.width*.84f),u=w/1000,pad=40*u,inner=w-2*pad;
            float row=Mathf.Max(112*u,Mathf.Max(damage.GetPreferredValues(damage.text,inner*.75f,Mathf.Infinity).y,
                experience.GetPreferredValues(experience.text,inner*.75f,Mathf.Infinity).y)+24*u);
            float statusHeight=status.gameObject.activeSelf?Mathf.Max(64*u,status.GetPreferredValues(status.text,inner,Mathf.Infinity).y+16*u):0;
            float extra=abandon.gameObject.activeSelf?80*u:0,h=112*u+28*u+row*2+16*u+64*u+statusHeight+24*u+108*u+34*u+extra;
            float fit=Mathf.Min(1,overlay.rect.height*.84f/Mathf.Max(1,h));
            card.anchorMin=card.anchorMax=card.pivot=new Vector2(.5f,.5f);card.anchoredPosition=Vector2.zero;card.sizeDelta=new Vector2(w,h);card.localScale=Vector3.one*fit;
            Top(header,0,0,w,112*u);Top(title.rectTransform,40*u,12*u,w-160*u,88*u);Top((RectTransform)close.transform,w-96*u,19*u,74*u,74*u);
            float y=140*u;Top(damageRow,pad,y,inner,row);y+=row+16*u;Top(experienceRow,pad,y,inner,row);y+=row;
            Top(duration.rectTransform,pad,y,inner,64*u);y+=64*u;Top(status.rectTransform,pad,y,inner,statusHeight);y+=statusHeight+24*u;
            Top((RectTransform)later.transform,pad,y,inner*.35f,108*u);Top((RectTransform)watch.transform,pad+inner*.38f,y,inner*.62f,108*u);
            Top((RectTransform)abandon.transform,pad,y+120*u,inner,64*u);
            foreach(var image in card.GetComponentsInChildren<Image>(true))if(image.type==Image.Type.Sliced)image.pixelsPerUnitMultiplier=1/Mathf.Max(.1f,u);
        }
        void OnDisable()=>Close();
        void OnDestroy()
        {
            foreach(var root in new[]{action,overlay})if(root!=null)
            {if(UnityEngine.Application.isPlaying)Destroy(root.gameObject);else DestroyImmediate(root.gameObject);}
        }
    }
}
