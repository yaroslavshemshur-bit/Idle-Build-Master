using UnityEngine;
using UnityEngine.EventSystems;
namespace IBM.Presentation.UI
{
    public sealed class PowerChoiceInputGuard:MonoBehaviour,IPointerDownHandler
    {
        public PowerChoicePanelPresenter owner;
        int version;bool pressed;
        public void OnPointerDown(PointerEventData data)
        {if(data.button==PointerEventData.InputButton.Left){version=owner.InputVersion;pressed=true;}}
        public bool Accept(){bool valid=!pressed||version==owner.InputVersion;pressed=false;return valid;}
        void OnDisable(){pressed=false;}
    }
}
