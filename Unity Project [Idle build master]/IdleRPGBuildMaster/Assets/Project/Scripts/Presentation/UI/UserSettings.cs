using System;
using UnityEngine;

namespace IBM.Presentation.UI
{
    [Serializable] public sealed class UserSettings
    {
        public int version=1;
        public float music=.6f,sound=.8f;
        public bool vibration=true,shake=false,reduceFlashes=true,reducedNumbers=true;
        public UserSettings Copy()=>(UserSettings)MemberwiseClone();
    }
    public interface IUserSettingsStore { string Read(); void Write(string json); }
    public sealed class PlayerPrefsSettingsStore:IUserSettingsStore
    {
        public const string Key="IBM.Presentation.Settings.v1";
        public string Read()=>PlayerPrefs.GetString(Key,"");
        public void Write(string json){PlayerPrefs.SetString(Key,json);PlayerPrefs.Save();}
    }
    // Presentation preferences have no dependency on GameSession or game saves.
    public sealed class UserSettingsService
    {
        readonly IUserSettingsStore store;
        UserSettings current;
        public event Action Changed;
        public UserSettings Current=>current.Copy();
        public UserSettingsService(IUserSettingsStore source,UserSettings defaults)
        {
            store=source??throw new ArgumentNullException(nameof(source));current=defaults.Copy();
            string json=store.Read();
            if(!string.IsNullOrEmpty(json))
            {try{var value=defaults.Copy();JsonUtility.FromJsonOverwrite(json,value);if(value.version==1)current=value;}catch(ArgumentException){}}
            current.music=Volume(current.music,defaults.music);current.sound=Volume(current.sound,defaults.sound);
        }
        static float Volume(float value,float fallback)=>float.IsNaN(value)||float.IsInfinity(value)?fallback:Mathf.Clamp01(value);
        public void Update(Action<UserSettings> change)
        {
            var next=current.Copy();change(next);next.music=Volume(next.music,current.music);next.sound=Volume(next.sound,current.sound);
            if(JsonUtility.ToJson(next)==JsonUtility.ToJson(current))return;
            current=next;store.Write(JsonUtility.ToJson(current));Changed?.Invoke();
        }
    }
}
