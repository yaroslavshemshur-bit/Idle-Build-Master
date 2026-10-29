using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class WorldRowView:MonoBehaviour
    {
        public Image background,illustration,progress,selection,marker;
        public TMP_Text title,status,description,actionText;
        public Button action;
        public ResetPurchaseGuard guard;
        public string Id {get;private set;}
        public event Action<string> Clicked;
        void Awake(){action.onClick.AddListener(()=>{if(guard.Consume())Clicked?.Invoke(Id);});}
        public void Bind(string id,string context){Id=id;guard.Bind(context+"|"+id);}
    }
}
