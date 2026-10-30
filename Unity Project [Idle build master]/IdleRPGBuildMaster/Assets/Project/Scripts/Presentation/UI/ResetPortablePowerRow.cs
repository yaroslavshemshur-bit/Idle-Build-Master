using System;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class ResetPortablePowerRow:MonoBehaviour
    {
        public Image icon,background,checkmark,selectionBox;
        public TMP_Text title;
        public Button toggle,info;
        public string Id {get;private set;}
        public event Action<string> ToggleRequested,InfoRequested;
        ResetPurchaseGuard toggleGuard,infoGuard;bool wired;
        void Awake()=>Wire();
        void Wire()
        {
            if(wired||toggle==null||info==null)return;wired=true;
            toggleGuard=toggle.GetComponent<ResetPurchaseGuard>()??toggle.gameObject.AddComponent<ResetPurchaseGuard>();
            infoGuard=info.GetComponent<ResetPurchaseGuard>()??info.gameObject.AddComponent<ResetPurchaseGuard>();
            toggle.onClick.AddListener(()=>{if(toggle.interactable&&toggleGuard.Consume())ToggleRequested?.Invoke(Id);});
            info.onClick.AddListener(()=>{if(info.interactable&&infoGuard.Consume())InfoRequested?.Invoke(Id);});
        }
        public void Bind(PowerDescriptionData data,PowerChoiceCatalog style,bool selected,bool canSelect,string context)
        {
            Wire();Id=data.Id;title.text=GameLocalization.Text(data.Id);icon.sprite=style.IconFor(data.Id,true);
            if(checkmark!=null)checkmark.gameObject.SetActive(selected);toggle.interactable=canSelect||selected;info.interactable=true;
            selectionBox.color=selected?new Color(.85f,1,.8f):Color.white;
            background.color=selected?new Color(.82f,1,.8f):Color.white;
            toggleGuard.Bind(context+":"+Id+":"+selected);infoGuard.Bind(context+":"+Id);
        }
        public float Arrange(float width)
        {
            const float padding=24,gap=20,iconSize=112,control=96;
            float infoX=width-padding-control,checkX=infoX-gap-control,titleX=padding+iconSize+gap;
            float titleWidth=Mathf.Max(60,checkX-gap-titleX);
            float height=Mathf.Max(160,title.GetPreferredValues(title.text,titleWidth,0).y+32);
            Place(icon.rectTransform,padding,(height-iconSize)/2,iconSize,iconSize);
            Place(title.rectTransform,titleX,16,titleWidth,height-32);
            Place(selectionBox.rectTransform,checkX,(height-control)/2,control,control);
            Place((RectTransform)info.transform,infoX,(height-control)/2,control,control);
            Place((RectTransform)toggle.transform,0,0,infoX-gap,height);
            return height;
        }
        static void Place(RectTransform rect,float x,float y,float width,float height)
        {rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(width,height);}
    }
}
