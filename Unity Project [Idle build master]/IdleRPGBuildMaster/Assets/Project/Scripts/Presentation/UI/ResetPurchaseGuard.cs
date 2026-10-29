using UnityEngine;
using UnityEngine.EventSystems;
namespace IBM.Presentation.UI
{
    public sealed class ResetPurchaseGuard:MonoBehaviour,IPointerDownHandler,ICancelHandler
    {
        string context,pressed;
        bool armed;
        public void Bind(string value)=>context=value;
        public void OnPointerDown(PointerEventData data){pressed=context;armed=true;}
        public void OnCancel(BaseEventData data)=>armed=false;
        public bool Consume(){bool valid=!armed||pressed==context;armed=false;return valid;}
        void OnDisable()=>armed=false;
    }
}
