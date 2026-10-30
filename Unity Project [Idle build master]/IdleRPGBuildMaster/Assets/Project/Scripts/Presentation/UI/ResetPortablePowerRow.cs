using System;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class ResetPortablePowerRow:MonoBehaviour
    {
        public Image icon,background,checkmark;
        public TMP_Text title,mark;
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
            mark.text="";if(checkmark!=null)checkmark.gameObject.SetActive(selected);toggle.interactable=canSelect||selected;info.interactable=true;
            background.color=selected?new Color(.82f,1,.8f):Color.white;
            toggleGuard.Bind(context+":"+Id+":"+selected);infoGuard.Bind(context+":"+Id);
        }
    }
}
