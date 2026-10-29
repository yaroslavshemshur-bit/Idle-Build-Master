using UnityEngine;

namespace IBM.Presentation.UI
{
    public static class AndroidHaptics
    {
        // A short system-defined pulse. Respects Android's own haptic setting and
        // needs no VIBRATE permission, custom manifest or guessed application ID.
        public static void Pulse()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                var activity=player.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread",new AndroidJavaRunnable(()=>
                {
                    try
                    {
                        using(var window=activity.Call<AndroidJavaObject>("getWindow"))
                        using(var view=window.Call<AndroidJavaObject>("getDecorView"))
                        using(var constants=new AndroidJavaClass("android.view.HapticFeedbackConstants"))
                            view.Call<bool>("performHapticFeedback",constants.GetStatic<int>("VIRTUAL_KEY"));
                    }
                    catch(AndroidJavaException e){Debug.LogWarning("Haptic feedback unavailable: "+e.Message);}
                    finally{activity.Dispose();}
                }));
            }
#endif
        }
    }
}
