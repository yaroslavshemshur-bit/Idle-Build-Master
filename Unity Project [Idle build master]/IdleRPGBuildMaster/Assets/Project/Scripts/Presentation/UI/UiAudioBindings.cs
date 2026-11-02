using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    // A root-local scan also covers pooled/dynamically-created controls. No event subscriptions.
    [DisallowMultipleComponent]
    public sealed class UiAudioBindings : MonoBehaviour
    {
        readonly List<Selectable> buttons = new List<Selectable>();
        readonly List<UiAudioClick> created = new List<UiAudioClick>();
        GameAudioManager audioManager;
        float nextScan;
        public void Bind(GameAudioManager manager) { audioManager = manager; Refresh(); }
        public void Refresh()
        {
            if (audioManager == null) return;
            for (int i = created.Count - 1; i >= 0; i--) if (created[i] == null) created.RemoveAt(i);
            GetComponentsInChildren(true, buttons);
            foreach (var button in buttons)
            {
                var cue = button.GetComponent<UiAudioClick>();
                if (cue == null) { cue = button.gameObject.AddComponent<UiAudioClick>(); created.Add(cue); }
                cue.Bind(button, audioManager);
            }
            buttons.Clear();
        }
        public void Release(GameAudioManager manager)
        {
            if (audioManager != manager) return;
            foreach (var cue in created)
                if (cue != null)
                {
                    cue.Bind(null, null);
                    if (UnityEngine.Application.isPlaying) Destroy(cue); else DestroyImmediate(cue);
                }
            created.Clear(); buttons.Clear(); audioManager = null;
        }
        void Update()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + .25f;
            Refresh();
        }
    }
}
