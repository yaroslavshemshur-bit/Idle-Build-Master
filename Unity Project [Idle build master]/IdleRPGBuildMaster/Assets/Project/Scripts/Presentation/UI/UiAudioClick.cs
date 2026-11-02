using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    [DisallowMultipleComponent]
    public sealed class UiAudioClick : MonoBehaviour, IPointerDownHandler, ISubmitHandler
    {
        Selectable button;
        GameAudioManager audioManager;
        public void Bind(Selectable control, GameAudioManager manager) { button = control; audioManager = manager; }
        public bool CanRespond => isActiveAndEnabled && button != null && button.isActiveAndEnabled && button.IsInteractable() && audioManager != null;
        void Play() { if (CanRespond) audioManager.Play("ui.click"); }
        public void OnPointerDown(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) Play(); }
        public void OnSubmit(BaseEventData data) { Play(); }
    }
}
