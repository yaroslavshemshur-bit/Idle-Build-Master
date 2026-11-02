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
        void Play() { if (isActiveAndEnabled && button != null && button.IsInteractable() && audioManager != null) audioManager.Play("ui.click"); }
        public void OnPointerDown(PointerEventData data) { if (data.button == PointerEventData.InputButton.Left) Play(); }
        public void OnSubmit(BaseEventData data) { Play(); }
    }
}
