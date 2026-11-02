using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class PowerChoiceCardView : MonoBehaviour
    {
        public Image background,iconSocket,nameplate,descriptionBack,levelBadge,icon;
        public TMP_Text title,description,level;
        public Button button,info;
        public Outline selection;
        public bool browseMode;
        public PowerChoiceCardData Data { get; private set; }
        PowerChoiceCatalog catalog;

        public void Bind(PowerChoiceCatalog value,PowerChoiceCardData data)
        {
            catalog=value;Data=data;
            button.interactable=data!=null;
            button.enabled=!browseMode;background.raycastTarget=!browseMode;
            if(info!=null)
            {
                bool inspect=browseMode&&data?.Power!=null&&!data.Locked;
                info.onClick.RemoveListener(Inspect);
                if(inspect)info.onClick.AddListener(Inspect);
                info.gameObject.SetActive(data!=null&&(!browseMode||inspect));
                info.interactable=!browseMode||inspect;
            }
            DisplayTypography.Apply(title,!browseMode);DisplayTypography.Apply(level,false);
            nameplate.enabled=!browseMode;title.color=browseMode?value.ink:Color.white;
            if(data==null)return;
            var skin=catalog.Tier(data.Tier);
            background.sprite=skin.cardBase;iconSocket.sprite=skin.iconSocket;nameplate.sprite=skin.nameplate;
            descriptionBack.sprite=skin.description;levelBadge.sprite=skin.levelBadge;
            icon.sprite=catalog.IconFor(data.IconId,data.Power!=null);icon.enabled=icon.sprite!=null;
            RefreshText();SetSelected(false);
        }
        void Inspect()
        {
            var current=Data;
            if(current==null||current.Locked)return;
            var owner=GetComponentInParent<HeroScreenView>();
            if(owner!=null)InformationPopup.Ensure(owner,catalog.shared).Show("power:"+current.Id,
                ()=>new InformationContent(GameLocalization.Text(current.NameKey),current.Description,catalog.IconFor(current.IconId,true)));
        }
        public void RefreshText()
        {
            if(Data==null)return;
            title.text=GameLocalization.Text(Data.NameKey);
            description.text=Data.Summary;
            level.text=GameLocalization.Text("power.choice.level")+" "+Data.Level;
        }
        public void SetSelected(bool value){selection.enabled=value;}
        public float MeasureHeight(float width)
        {
            Metrics(width,out var socket,out var right,out var rightWidth,out var heading,out var body);
            float left=catalog.cardPadding*2+socket+(width<700?catalog.cardGap+52:0);
            return Mathf.Max(catalog.minimumCardHeight,left,catalog.cardPadding*2+heading+catalog.cardGap+body);
        }
        void Metrics(float width,out float socket,out float right,out float rightWidth,out float heading,out float body)
        {
            bool compact=width<700;
            float p=catalog.cardPadding;
            socket=Mathf.Min(browseMode?190:250,width*(compact?.23f:.215f));
            right=p+socket+catalog.cardGap;rightWidth=Mathf.Max(80,width-right-p);
            title.fontSize=compact?catalog.titleFontSize*.86f:catalog.titleFontSize;
            if(!browseMode)
            {
                title.enableAutoSizing=true;title.fontSizeMax=title.fontSize;
                title.fontSizeMin=Mathf.Min(36,title.fontSizeMax);
                title.textWrappingMode=TextWrappingModes.NoWrap;title.overflowMode=TextOverflowModes.Overflow;
            }
            else{title.enableAutoSizing=false;title.textWrappingMode=TextWrappingModes.Normal;}
            description.fontSize=compact?catalog.bodyFontSize*.88f:catalog.bodyFontSize;
            level.fontSize=compact?catalog.levelFontSize*.82f:catalog.levelFontSize;
            level.fontSizeMax=level.fontSize;
            float titleWidth=(compact?rightWidth:rightWidth-BadgeWidth(rightWidth)-catalog.cardGap)*.92f;
            heading=Mathf.Max(browseMode?60:compact?64:88,(title.GetPreferredValues(title.text,Mathf.Max(40,titleWidth),10000).y+8)/.84f);
            if(!browseMode)heading=compact?64:88;
            body=Mathf.Max(browseMode?98:130,(description.GetPreferredValues(description.text,Mathf.Max(40,rightWidth*.952f),10000).y+8)/.84f);
        }
        float BadgeWidth(float available)
        {return Mathf.Min(available*.5f,Mathf.Max(164,level.GetPreferredValues(level.text,10000,10000).x/.86f+10));}
        public void Arrange(float width,float height)
        {
            Metrics(width,out var socket,out var right,out var rightWidth,out var heading,out var body);
            bool compact=width<700;float p=catalog.cardPadding;
            float badgeWidth=BadgeWidth(rightWidth);
            Top(iconSocket.rectTransform,p,p,socket,socket);
            // The icon art owns its own inner rounding; the colored socket stays visible.
            var r=icon.rectTransform;r.anchorMin=new Vector2(.047f,.047f);r.anchorMax=new Vector2(.953f,.953f);r.offsetMin=r.offsetMax=Vector2.zero;
            float titleWidth=compact?rightWidth:browseMode?rightWidth-badgeWidth-catalog.cardGap:Mathf.Min(rightWidth-badgeWidth-catalog.cardGap,
                Mathf.Max(330,title.GetPreferredValues(title.text,10000,10000).x/.92f+8));
            Top(nameplate.rectTransform,right,p,titleWidth,heading);
            if(compact)Top(levelBadge.rectTransform,p,p+socket+catalog.cardGap,socket,52);
            else Top(levelBadge.rectTransform,width-p-badgeWidth,p+8,badgeWidth,Mathf.Min(78,heading-8));
            Top(descriptionBack.rectTransform,right,p+heading+catalog.cardGap,rightWidth,height-p*2-heading-catalog.cardGap);
            if(info!=null)Top((RectTransform)info.transform,p+socket-56,p+socket-56,56,56);
        }
        static void Top(RectTransform rect,float x,float y,float width,float height)
        {rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(width,height);}
    }
}
