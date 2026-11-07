using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    [DefaultExecutionOrder(-200)]
    public sealed class InformationPopup:MonoBehaviour,ICancelHandler
    {
        public static int CancelFrame {get;private set;}=-1;
        public static bool BlocksCancel => CancelFrame==Time.frameCount ||
            (current!=null&&current.isActiveAndEnabled&&current.provider!=null);
        static InformationPopup current;
        HeroScreenView owner;HeroScreenCatalog catalog;
        RectTransform card,cream,header,content,viewport,footer,iconRect,descriptionRect,rowsRect,sourceRect;
        CanvasDimmer dimmer;
        TMP_Text title,description,section,sourceLabel,sourceValue,okay;
        Image icon;ScrollRect scroll,titleScroll;
        readonly List<TMP_Text> rowNames=new List<TMP_Text>(),rowValues=new List<TMP_Text>();
        readonly List<Image> dividers=new List<Image>();
        Func<InformationContent> provider;
        string identity,signature,confirmLabelKey;
        Action confirm;
        Vector2 size;
        InformationContent data;
        CombatParticipantView participantView;
        Func<InformationContent> returnProvider;
        string returnIdentity;
        float returnPosition;
        public CombatParticipantView ParticipantView=>participantView;
        public bool IsParticipantContext=>data?.Participant!=null||returnProvider!=null;
        public InformationContent Data=>data;
        public ScrollRect Scroll=>scroll;
        public RectTransform Card=>card;
        public RectTransform Content=>content;
        public RectTransform Viewport=>viewport;
        public RectTransform Footer=>footer;
        public static InformationPopup Ensure(HeroScreenView view,HeroScreenCatalog source)
        {
            var popup=view.dialog.GetComponent<InformationPopup>();
            if(popup==null){popup=view.dialog.AddComponent<InformationPopup>();popup.Build(view,source);}
            return popup;
        }
        static Sprite Skin(string id)=>Resources.Load<Sprite>("InfoPopup/"+id);
        static RectTransform Node(string name,Transform parent)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.localScale=Vector3.one;return r;}
        static Image Art(string name,Transform parent,string skin)
        {var im=Node(name,parent).gameObject.AddComponent<Image>();im.sprite=Skin(skin);im.type=Image.Type.Sliced;im.raycastTarget=false;return im;}
        TMP_Text Text(string name,Transform parent,float fontSize,bool bold=false)
        {
            var t=Node(name,parent).gameObject.AddComponent<TextMeshProUGUI>();t.font=bold?catalog.font:catalog.bodyFont??catalog.font;
            t.fontSize=fontSize;t.color=catalog.ink;t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.Normal;
            t.overflowMode=TextOverflowModes.Overflow;return t;
        }
        static void Place(RectTransform r,float x,float y,float w,float h)
        {r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
        static void Fill(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        Button Button(string name,Transform parent,string skin,Action action)
        {var image=Art(name,parent,skin);image.raycastTarget=true;var b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;b.onClick.AddListener(()=>action());return b;}
        ScrollRect Scroller(RectTransform area,out RectTransform child)
        {
            var hit=area.gameObject.AddComponent<Image>();hit.color=Color.clear;area.gameObject.AddComponent<RectMask2D>();
            child=Node("Content",area);var s=area.gameObject.AddComponent<ScrollRect>();s.viewport=area;s.content=child;
            s.horizontal=false;s.movementType=ScrollRect.MovementType.Clamped;s.scrollSensitivity=45;return s;
        }
        void Build(HeroScreenView view,HeroScreenCatalog source)
        {
            owner=view;catalog=source;
            // Keep legacy fields/callbacks for view-state compatibility, but render information in one shared surface.
            var blocker=GetComponent<Image>();blocker.color=new Color(0,0,0,.55f);blocker.raycastTarget=true;
            var outside=GetComponent<Button>()??gameObject.AddComponent<Button>();outside.targetGraphic=blocker;outside.transition=Selectable.Transition.None;
            outside.onClick.AddListener(Close);
            dimmer=CanvasDimmer.Ensure(blocker);
            card=Node("InformationPopup",transform);
            card.gameObject.AddComponent<InformationPopupSurface>();
            var headerArt=Art("Header",card,"header_blue");header=headerArt.rectTransform;headerArt.raycastTarget=true;
            var bodyArt=Art("Body",card,"panel_cream");cream=bodyArt.rectTransform;bodyArt.raycastTarget=true;
            var headerInfo=Art("Information",header,"icon_info");Place(headerInfo.rectTransform,36,28,72,72);
            var titleArea=Node("TitleViewport",header);titleScroll=Scroller(titleArea,out var titleContent);
            title=Text("Title",titleContent,60,true);title.color=Color.white;title.enableAutoSizing=true;title.fontSizeMin=42;title.fontSizeMax=60;
            var close=Button("Close",header,"button_close",Close);Place((RectTransform)close.transform,0,0,83,83);
            viewport=Node("BodyViewport",cream);scroll=Scroller(viewport,out content);
            iconRect=Art("IconSocket",content,"icon_socket").rectTransform;
            icon=Art("ElementIcon",iconRect,"icon_info");icon.type=Image.Type.Simple;icon.preserveAspect=true;
            description=Text("Description",content,42,true);descriptionRect=description.rectTransform;
            description.enableAutoSizing=true;description.fontSizeMin=34;description.fontSizeMax=42;
            section=Text("Parameters",content,38,true);
            rowsRect=Art("ParametersPanel",content,"parameters_panel").rectTransform;
            sourceRect=Art("Source",content,"source_row").rectTransform;
            sourceLabel=Text("Label",sourceRect,34);sourceValue=Text("Value",sourceRect,34,true);
            footer=(RectTransform)Button("Acknowledge",cream,"button_gold",ConfirmOrClose).transform;
            okay=Text("Label",footer,48,true);okay.alignment=TextAlignmentOptions.Center;Fill(okay.rectTransform);
        }
        public void Show(string key,Func<InformationContent> read,Action action=null,string labelKey=null)
        {
            confirm=action;confirmLabelKey=labelKey;
            returnProvider=null;returnIdentity=null;
            bool changed=identity!=key||provider==null;identity=key;provider=read;current=this;
            foreach(Transform child in transform)child.gameObject.SetActive(child==card||child==dimmer.transform);
            gameObject.SetActive(true);transform.SetAsLastSibling();RefreshContent();
            if(changed){participantView?.ResetScroll();scroll.StopMovement();scroll.verticalNormalizedPosition=1;content.anchoredPosition=Vector2.zero;
                titleScroll.StopMovement();titleScroll.verticalNormalizedPosition=1;titleScroll.content.anchoredPosition=Vector2.zero;}
        }
        public void Push(string key,Func<InformationContent> read)
        {
            var back=provider;var backKey=identity;float y=participantView!=null?participantView.content.anchoredPosition.y:0;
            Show(key,read);returnProvider=back;returnIdentity=backKey;returnPosition=y;
        }
        void ConfirmOrClose()
        {
            var action=confirm;
            Close();
            action?.Invoke();
        }
        public void Close()
        {
            if(provider==null)return;CancelFrame=Time.frameCount;
            if(returnProvider!=null)
            {
                var back=returnProvider;var key=returnIdentity;float y=returnPosition;Show(key,back);
                if(participantView!=null)participantView.RestoreScroll(y);return;
            }
            Clear();owner.dialogClose.onClick.Invoke();
        }
        public void OnCancel(BaseEventData e){Close();e?.Use();}
        void Clear(){confirm=null;confirmLabelKey=null;provider=null;returnProvider=null;returnIdentity=null;identity=null;signature=null;data=null;if(current==this)current=null;}
        void OnDisable()=>Clear();
        void Update()
        {
            if(provider==null)return;
            if(Keyboard.current?.escapeKey.wasPressedThisFrame==true){Close();return;}
            RefreshContent();
        }
        public void RefreshContent()
        {
            if(provider==null)return;var next=provider();if(next==null){Close();return;}data=next;
            if(next.Participant!=null)
            {
                if(participantView==null)
                {
                    participantView=Instantiate(Resources.Load<CombatParticipantView>("CombatParticipant/Window"),transform);
                    participantView.Initialize(catalog,owner.world?.catalog,Close);
                }
                card.gameObject.SetActive(false);participantView.gameObject.SetActive(true);participantView.Bind(next.Participant);
                owner.dialogTitle.text=next.Title;owner.dialogBody.text=next.Description;return;
            }
            if(participantView!=null)participantView.gameObject.SetActive(false);card.gameObject.SetActive(true);
            var key=GameLocalization.Language+"|"+confirmLabelKey+"|"+next.Title+"|"+next.Description+"|"+next.Source+"|"+next.Icon+"|"+next.IconScale;
            foreach(var row in next.Parameters)key+="|"+row.Key+":"+row.Value;
            var rect=((RectTransform)transform).rect;
            if(signature==key&&size==rect.size)return;signature=key;size=rect.size;
            float position=scroll.verticalNormalizedPosition,titlePosition=titleScroll.verticalNormalizedPosition;
            title.text=next.Title;description.text=next.Description;icon.sprite=next.Icon??Skin("icon_info");
            owner.dialogTitle.text=next.Title;owner.dialogBody.text=next.Description;
            section.text=GameLocalization.Text("info.parameters");sourceLabel.text=GameLocalization.Text("info.source");
            sourceValue.text=next.Source??"";okay.text=GameLocalization.Text(confirmLabelKey??"info.okay");
            while(rowNames.Count<next.Parameters.Count)
            {rowNames.Add(Text("Name",rowsRect,34));rowValues.Add(Text("Value",rowsRect,34,true));dividers.Add(Art("Divider",rowsRect,"parameter_divider"));}
            for(int i=0;i<rowNames.Count;i++)
            {bool active=i<next.Parameters.Count;rowNames[i].gameObject.SetActive(active);rowValues[i].gameObject.SetActive(active);dividers[i].gameObject.SetActive(active&&i>0);
             if(active){rowNames[i].text=next.Parameters[i].Key;rowValues[i].text=next.Parameters[i].Value;}}
            Layout(rect);scroll.verticalNormalizedPosition=position;titleScroll.verticalNormalizedPosition=titlePosition;
        }
        float Height(TMP_Text t,float width,float minimum=0)
        {return Mathf.Max(minimum,t.GetPreferredValues(t.text,Mathf.Max(1,width),Mathf.Infinity).y+8);}
        void Layout(Rect rect)
        {
            float w=Mathf.Min(1080,rect.width*.90f),scale=w/711f,pad=32*scale,inner=w-2*pad;
            foreach(var image in card.GetComponentsInChildren<Image>(true))if(image.type==Image.Type.Sliced)image.pixelsPerUnitMultiplier=1/scale;
            float headerHeight=Mathf.Max(127*scale,Mathf.Min(rect.height*.23f,Height(title,w-220*scale)+36*scale));
            float titleH=Height(title,w-220*scale);
            Place(header,0,0,w,headerHeight);
            Place((RectTransform)header.GetChild(0),32*scale,25*scale,72*scale,72*scale);
            Place(titleScroll.viewport,125*scale,18*scale,w-230*scale,headerHeight-36*scale);
            Place(titleScroll.content,0,0,w-230*scale,Mathf.Max(titleH,headerHeight-36*scale));Fill(title.rectTransform);
            Place((RectTransform)header.GetChild(2),w-100*scale,22*scale,78*scale,78*scale);
            float iconSize=180*scale,descWidth=inner-iconSize-24*scale;
            // Try the readable minimum before adding height; TMP then selects the largest fitting size.
            description.enableAutoSizing=false;description.fontSize=description.fontSizeMin;
            float introH=Mathf.Max(iconSize,Height(description,descWidth));description.enableAutoSizing=true;
            float glyphSize=(iconSize-24*scale)*Mathf.Clamp(data.IconScale,.1f,1),glyphInset=(iconSize-glyphSize)/2;
            Place(iconRect,0,0,iconSize,iconSize);Place(icon.rectTransform,glyphInset,glyphInset,glyphSize,glyphSize);
            Place(descriptionRect,iconSize+24*scale,0,descWidth,introH);
            float y=introH+22*scale;
            bool hasRows=data.Parameters.Count>0;section.gameObject.SetActive(hasRows);rowsRect.gameObject.SetActive(hasRows);
            if(hasRows)
            {
                float sh=Height(section,inner);Place(section.rectTransform,0,y,inner,sh);y+=sh+8*scale;
                float rowY=14*scale,rowWidth=inner-40*scale,nameWidth=rowWidth*.56f,valueWidth=rowWidth*.40f;
                for(int i=0;i<data.Parameters.Count;i++)
                {
                    float rh=Mathf.Max(Height(rowNames[i],nameWidth),Height(rowValues[i],valueWidth))+22*scale;
                    Place(rowNames[i].rectTransform,20*scale,rowY+10*scale,nameWidth,rh-20*scale);
                    Place(rowValues[i].rectTransform,inner-20*scale-valueWidth,rowY+10*scale,valueWidth,rh-20*scale);rowValues[i].alignment=TextAlignmentOptions.TopRight;
                    Place(dividers[i].rectTransform,20*scale,rowY,inner-40*scale,2*scale);rowY+=rh;
                }
                Place(rowsRect,0,y,inner,rowY+14*scale);y+=rowY+34*scale;
            }
            bool hasSource=!string.IsNullOrEmpty(data.Source);sourceRect.gameObject.SetActive(hasSource);
            if(hasSource)
            {
                float sh=Mathf.Max(Height(sourceLabel,inner*.30f),Height(sourceValue,inner*.57f))+24*scale;
                Place(sourceRect,0,y,inner,sh);Place(sourceLabel.rectTransform,16*scale,12*scale,inner*.30f,sh-24*scale);
                Place(sourceValue.rectTransform,inner*.37f,12*scale,inner*.57f,sh-24*scale);sourceValue.alignment=TextAlignmentOptions.TopRight;y+=sh+20*scale;
            }
            float overlap=20*scale,buttonH=100*scale,bottom=24*scale,top=34*scale;
            float h=Mathf.Min(rect.height*.88f,headerHeight-overlap+top+y+buttonH+bottom+18*scale);
            Place(card,(rect.width-w)/2,(rect.height-h)/2,w,h);
            float bodyH=h-headerHeight+overlap;Place(cream,0,headerHeight-overlap,w,bodyH);
            float viewH=Mathf.Max(40,bodyH-top-buttonH-bottom-18*scale);
            Place(viewport,pad,top,inner,viewH);Place(content,0,0,inner,y);
            Place(footer,w*.18f,bodyH-bottom-buttonH,w*.64f,buttonH);
        }
    }
}
