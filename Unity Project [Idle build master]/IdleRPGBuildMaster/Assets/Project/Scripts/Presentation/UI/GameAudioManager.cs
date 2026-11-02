using System.Collections.Generic;
using UnityEngine;

namespace IBM.Presentation.UI
{
    // Scene-root owned, never a global singleton. Simulation never waits for sound.
    [DisallowMultipleComponent]
    public sealed class GameAudioManager : MonoBehaviour
    {
        public AudioSource musicSource, soundSource;
        SettingsScreenCatalog catalog;
        UserSettingsService settings;
        readonly AudioSource[] voices = new AudioSource[AudioCueLimiter.VoiceCount];
        readonly List<AudioSource> ownedSources = new List<AudioSource>();
        readonly AudioCueLimiter limiter = new AudioCueLimiter();
        bool paused, unfocused;
        float soundVolume;
        AudioListener ownedListener;
        UiAudioBindings bindings;
        bool ownsBindings;
        public void Bind(SettingsScreenCatalog value, UserSettingsService preferences)
        {
            if (settings != null) settings.Changed -= Apply;
            StopEffects();
            if (UnityEngine.Application.isPlaying && ownedListener == null)
            {
                bool hasListener = false;
                foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                    if (listener.isActiveAndEnabled) { hasListener = true; break; }
                if (!hasListener) ownedListener = gameObject.AddComponent<AudioListener>();
            }
            catalog = value;
            settings = preferences;
            if (settings != null) settings.Changed += Apply;
            if (musicSource == null) musicSource = CreateSource();
            if (soundSource == null) soundSource = CreateSource();
            voices[0] = soundSource;
            for (int i = 1; i < voices.Length; i++)
                if (voices[i] == null) voices[i] = CreateSource();
            foreach (var source in voices) { source.playOnAwake = false; source.loop = false; source.spatialBlend = 0; }
            musicSource.loop = true; musicSource.playOnAwake = false; musicSource.spatialBlend = 0;
            musicSource.clip = catalog == null ? null : catalog.music;
            Apply();
            bindings = GetComponent<UiAudioBindings>();
            if (bindings == null) { bindings = gameObject.AddComponent<UiAudioBindings>(); ownsBindings = true; }
            bindings.Bind(this);
        }
        AudioSource CreateSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            ownedSources.Add(source);
            return source;
        }
        public void Play(string id)
        {
            if (!isActiveAndEnabled || paused || unfocused || settings == null || soundVolume <= 0) return;
            var clip = catalog == null ? null : catalog.Sound(id);
            if (clip == null) return;
            int slot = limiter.Acquire(id, Time.unscaledTimeAsDouble, clip.length);
            if (slot < 0 || voices[slot] == null) return;
            var source = voices[slot];
            source.Stop(); source.clip = clip; source.Play();
        }
        public void Apply()
        {
            if (settings == null) return;
            var value = settings.Current;
            soundVolume = value.sound;
            foreach (var source in voices) if (source != null) source.volume = value.sound;
            if (soundSource != null) soundSource.volume = value.sound;
            if (value.sound <= 0) StopEffects();
            if (musicSource == null) return;
            musicSource.volume = value.music;
            if (!isActiveAndEnabled || paused || unfocused || value.music <= 0) musicSource.Pause();
            else if (musicSource.clip != null && !musicSource.isPlaying) musicSource.Play();
        }
        void StopEffects()
        {
            foreach (var source in voices) if (source != null) source.Stop();
            limiter.Clear();
        }
        void OnApplicationPause(bool value) { paused = value; if (value) StopEffects(); Apply(); }
        void OnApplicationFocus(bool value) { unfocused = !value; if (!value) StopEffects(); Apply(); }
        void OnEnable() { Apply(); }
        void OnDisable() { StopEffects(); if (musicSource != null) musicSource.Pause(); }
        void OnDestroy()
        {
            if (settings != null) settings.Changed -= Apply;
            StopEffects();
            if (bindings != null)
            {
                bindings.Release(this);
                if (ownsBindings) { if (UnityEngine.Application.isPlaying) Destroy(bindings); else DestroyImmediate(bindings); }
                bindings = null;
            }
            if (ownedListener != null) { if (UnityEngine.Application.isPlaying) Destroy(ownedListener); else DestroyImmediate(ownedListener); }
            if (musicSource != null) musicSource.Stop();
            foreach (var source in ownedSources)
                if (source != null) { if (UnityEngine.Application.isPlaying) Destroy(source); else DestroyImmediate(source); }
            ownedSources.Clear();
        }
    }
}
