using UnityEngine;

namespace IBM.Presentation.UI
{
    // Two independently controlled channels. Missing authored clips remain silent.
    public sealed class GameAudioManager:MonoBehaviour
    {
        public AudioSource musicSource,soundSource;
        SettingsScreenCatalog catalog;UserSettingsService settings;
        public void Bind(SettingsScreenCatalog value,UserSettingsService preferences)
        {
            if(settings!=null)settings.Changed-=Apply;
            catalog=value;settings=preferences;settings.Changed+=Apply;Apply();
            musicSource.loop=true;musicSource.playOnAwake=false;soundSource.playOnAwake=false;
            musicSource.clip=catalog.music;
            if(musicSource.clip!=null&&!musicSource.isPlaying)musicSource.Play();
        }
        public void Play(string id){var clip=catalog==null?null:catalog.Sound(id);if(clip!=null&&soundSource!=null)soundSource.PlayOneShot(clip);}
        public void Apply(){if(settings==null)return;var s=settings.Current;musicSource.volume=s.music;soundSource.volume=s.sound;}
        void OnDestroy(){if(settings!=null)settings.Changed-=Apply;}
    }
}
