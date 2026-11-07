using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class ResetUpgradeRowView : MonoBehaviour
    {
        public Image background,icon,effectBack,priceIcon,priceLock;
        public TMP_Text title,description,level,effect,price;
        public Button info,buy;
        public ResetUpgradeData Data { get; private set; }
        public event Action<ResetUpgradeRowView> Purchase,Inspect;
        ResetScreenCatalog catalog;
        int mode;
        bool requestsEnabled;
        ResetPurchaseGuard guard;
        RectTransform infoGlyph;
        TMP_Text condition;
        float openTitleSize;
        TextAlignmentOptions openTitleAlignment;
        const float LockPadding=20,LockGap=10,LockSize=32;
        const float CompactIconSize = 72;
        const float CompactIconInset = 12;
        bool Locked=>!string.IsNullOrEmpty(Data?.ConditionKey);
        void Awake()
        {
            guard=buy.GetComponent<ResetPurchaseGuard>()??buy.gameObject.AddComponent<ResetPurchaseGuard>();
            buy.onClick.AddListener(()=>{if(buy.interactable&&Data!=null&&guard.Consume())Purchase?.Invoke(this);});
            info.onClick.AddListener(()=>{if(Data!=null&&!Locked)Inspect?.Invoke(this);});
        }
        public void Bind(ResetScreenCatalog style,ResetUpgradeData data,int selectedMode,bool enabled,string context=null)
        {catalog=style;Data=data;mode=selectedMode;requestsEnabled=enabled;
            if(guard!=null)guard.Bind(context+":"+data?.Id+":"+data?.Level+":"+mode);Refresh();}
        public void Refresh()
        {
            if(catalog==null)return;
            if(openTitleSize<=0)
            {
                openTitleSize=title.fontSize;
                openTitleAlignment=title.alignment;
            }
            bool locked=Locked,maximum=Data?.IsMax==true;
            title.text=GameLocalization.Text(Data?.NameKey??"empty");
            title.fontSize=locked?34:openTitleSize;
            title.alignment=locked?TextAlignmentOptions.Center:openTitleAlignment;
            if(locked&&condition==null)
            {
                condition=Instantiate(title,transform);
                condition.name="UnlockCondition";
                condition.enableAutoSizing=false;
                condition.fontSize=46;
                condition.fontStyle=FontStyles.Bold;
                condition.raycastTarget=false;
            }
            if(condition!=null)
            {
                condition.gameObject.SetActive(locked);
                condition.text=locked?GameLocalization.Text(Data.ConditionKey):"";
                condition.color=catalog.ink;
            }
            description.text=Data==null?"":GameLocalization.Text("r05.short."+Data.Id,GameLocalization.Text(Data.DescriptionKey));
            level.text=Data==null?"":ResetScreenProjection.Level(Data.Level,Data.Limit);
            var quote=Data?.Quotes[mode];
            effect.text=Data==null?"":maximum?Data.Current:Data.Current+"  →  <color="+(locked?"#777777":"#188532")+">"+quote.Next+"</color>";
            price.text=maximum?GameLocalization.Text("reset.max"):quote?.Price??"";
            if(Data!=null&&!locked&&!maximum&&!quote.Available&&!quote.Pending)description.text+="\n"+GameLocalization.Text("r05.insufficient");
            price.textWrappingMode=TextWrappingModes.Normal;
            price.rectTransform.anchorMin=new Vector2(maximum ? .05f : .37f,.06f);price.rectTransform.anchorMax=new Vector2(.95f,.94f);
            background.color=locked?new Color(.92f,.91f,.89f):Color.white;
            icon.sprite=locked?catalog.locked:catalog.IconFor(Data?.IconId);icon.color=Color.white;
            priceIcon.sprite=catalog.points;priceIcon.gameObject.SetActive(!locked&&!maximum);
            priceLock.sprite=catalog.locked;priceLock.gameObject.SetActive(locked&&!maximum);
            priceLock.rectTransform.anchorMin=new Vector2(.055f,.10f);priceLock.rectTransform.anchorMax=new Vector2(.34f,.90f);
            buy.image.sprite=catalog.shared.Sprite(locked||maximum?"owner.mode":"owner.gold");
            buy.image.color=locked?new Color(.68f,.68f,.68f):Color.white;
            buy.interactable=Data!=null&&!locked&&!maximum&&quote.Available&&requestsEnabled;
            info.interactable=Data!=null&&!locked;
            description.gameObject.SetActive(!locked);
            level.gameObject.SetActive(!locked);
            effectBack.gameObject.SetActive(!locked);
            buy.gameObject.SetActive(!locked);
            info.gameObject.SetActive(!locked);
            if(infoGlyph==null)infoGlyph=transform.Find("InformationGlyph") as RectTransform;
            if(infoGlyph==null)
            {
                var glyph=new GameObject("InformationGlyph",typeof(RectTransform),typeof(UiGlyphGraphic));glyph.transform.SetParent(transform,false);
                var graphic=glyph.GetComponent<UiGlyphGraphic>();graphic.glyph=UiGlyph.Info;graphic.color=new Color(.25f,.5f,.85f);graphic.raycastTarget=false;
                infoGlyph=(RectTransform)glyph.transform;
            }
            Top(infoGlyph,84,8,28,28);
            infoGlyph.gameObject.SetActive(!locked);
            var muted=new Color(.30f,.32f,.35f);title.color=description.color=level.color=locked?muted:catalog.ink;
            effect.color=locked?muted:catalog.ink;price.color=catalog.ink;
        }
        float Height(TMP_Text text,float width)=>Mathf.Max(text.fontSize+4,text.GetPreferredValues(text.text,Mathf.Max(20,width),0).y);
        (float conditionHeight,float titleWidth,float titleHeight) LockedSize(float width)
        {
            float contentWidth=width-2*LockPadding;
            float titleWidth=Mathf.Min(contentWidth-LockSize-LockGap,title.GetPreferredValues(title.text).x+5);
            return (Height(condition,contentWidth)+6,titleWidth,Height(title,titleWidth)+4);
        }
        public float MeasureHeight(float width)
        {
            if(Locked)
            {
                var metrics=LockedSize(width);
                return 2*LockPadding+metrics.conditionHeight+LockGap+metrics.titleHeight;
            }
            if(width<940)
                return Mathf.Max(catalog.rowHeight,40+Height(title,width-130)+Height(level,width-130)+Height(description,width-130)+Mathf.Max(76,Height(effect,(width-44)*.57f*.92f)/.84f+2));
            float titleWidth=width-128-12-218-12-220-12-156-8;
            return Mathf.Max(catalog.rowHeight,24+Mathf.Max(Mathf.Max(Height(title,titleWidth),Height(level,156))+6+Height(description,width-128-12-218-12-220-12),Mathf.Max(Height(effect,220*.92f)/.84f+2,84)));
        }
        public void Arrange(float width,float height)
        {
            if(Locked)
            {
                var metrics=LockedSize(width);
                float titleY=LockPadding+metrics.conditionHeight+LockGap;
                float x=(width-LockSize-LockGap-metrics.titleWidth)/2;
                Top(condition.rectTransform,LockPadding,LockPadding,width-2*LockPadding,metrics.conditionHeight);
                Top(icon.rectTransform,x,titleY+(metrics.titleHeight-LockSize)/2,LockSize,LockSize);
                Top(title.rectTransform,x+LockSize+LockGap,titleY,metrics.titleWidth,metrics.titleHeight);
                return;
            }
            bool compactIcon=Data?.Id=="exp"||Data?.Id=="item-stats";
            if(width<940)
            {
                if(compactIcon)Top(icon.rectTransform,CompactIconInset,16,CompactIconSize,CompactIconSize);
                else Top(icon.rectTransform,8,10,100,94);
                float y=12,t=Height(title,width-130);Top(title.rectTransform,116,y,width-130,t);y+=t+3;
                t=Height(level,width-130);Top(level.rectTransform,116,y,width-130,t);y+=t+3;
                Top(description.rectTransform,116,y,width-130,Height(description,width-130));
                float w=(width-44)*.57f,h=Mathf.Max(76,Height(effect,w*.92f)/.84f+2);
                Top((RectTransform)info.transform,0,0,width,height-h-12);
                Top(effectBack.rectTransform,12,height-h-12,w,h);Top((RectTransform)buy.transform,w+24,height-h-12,width-w-36,h);
            }
            else
            {
                float buyX=width-12-218,effectX=buyX-12-220,levelX=effectX-12-156;
                float iconWidth=compactIcon?CompactIconSize:106,iconHeight=compactIcon?CompactIconSize:100;
                Top(icon.rectTransform,compactIcon?CompactIconInset:8,(height-iconHeight)/2,iconWidth,iconHeight);
                Top((RectTransform)info.transform,0,0,effectX-8,height);
                float t=Mathf.Max(Height(title,levelX-136),Height(level,156)),d=Height(description,effectX-140),y=(height-t-d-6)/2;
                Top(title.rectTransform,128,y,levelX-136,t);Top(level.rectTransform,levelX,y,156,t);
                Top(description.rectTransform,128,y+t+6,effectX-140,d);
                float h=Mathf.Max(70,Height(effect,220*.92f)/.84f+2);Top(effectBack.rectTransform,effectX,(height-h)/2,220,h);
                Top((RectTransform)buy.transform,buyX,(height-84)/2,218,84);
            }
        }
        static void Top(RectTransform r,float x,float y,float w,float h)
        {r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    }
}
