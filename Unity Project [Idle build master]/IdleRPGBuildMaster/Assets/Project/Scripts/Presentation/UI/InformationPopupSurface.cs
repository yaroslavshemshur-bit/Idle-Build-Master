using UnityEngine;
using UnityEngine.EventSystems;

namespace IBM.Presentation.UI
{
    // Consume clicks on the card so only the exposed dimmer closes the popup.
    public sealed class InformationPopupSurface:MonoBehaviour,IPointerClickHandler
    {
        public void OnPointerClick(PointerEventData data){data.Use();}
    }
}
