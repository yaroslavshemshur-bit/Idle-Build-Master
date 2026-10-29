using UnityEngine;
using UnityEngine.EventSystems;
namespace IBM.Presentation.UI
{
    // A newly arriving drop must never turn a pointer-down on A into a decision on B.
    public sealed class EquipmentDecisionGuard:MonoBehaviour,IPointerDownHandler
    {
        public EquipmentSwapPresenter owner;
        int version;bool pressed;
        public void OnPointerDown(PointerEventData data)
        {if(data.button==PointerEventData.InputButton.Left){version=owner.BindingVersion;pressed=true;}}
        public bool Accept()
        {bool valid=!pressed||version==owner.BindingVersion;pressed=false;return valid;}
        void OnDisable(){pressed=false;}
    }
}
