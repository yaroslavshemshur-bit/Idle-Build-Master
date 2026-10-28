using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class HoldPurchaseButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool allowRepeat;
        public float delay=.45f,interval=.12f;
        public event Action Purchase;
        private bool held,repeated; private float next;
        private void Awake() => GetComponent<Button>().onClick.AddListener(Click);
        private void Click() { if(!repeated) Purchase?.Invoke(); repeated=false; }
        public void OnPointerDown(PointerEventData e) { if(e.button!=PointerEventData.InputButton.Left)return; held=true;repeated=false;next=Time.unscaledTime+delay; }
        public void OnPointerUp(PointerEventData e) { held=false; }
        public void OnPointerExit(PointerEventData e) { held=false; }
        private void OnDisable() { held=false;repeated=false; }
        private void Update() { if(held&&allowRepeat&&Time.unscaledTime>=next&&GetComponent<Button>().interactable) { repeated=true;next=Time.unscaledTime+interval;Purchase?.Invoke(); } }
    }
}
