using System;
using System.Reflection;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEngine;

public static class StoreCaptureRestore
{
    public static object Main()
    {
        const string p="IBM.StoreCapture.";
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop capture Play Mode first.");
        if(!SessionState.GetBool(p+"Active",false))return new {restored=false,reason="No capture session"};
        Environment.SetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY",SessionState.GetBool(p+"HadOverride",false)?SessionState.GetString(p+"Override",""):null);
        string original=SessionState.GetString(p+"Language","");
        if(SessionState.GetBool(p+"HadLanguage",false)){GameLocalization.SetLanguage(original);PlayerPrefs.SetString(GameLocalization.PreferenceKey,original);}
        else {GameLocalization.SetLanguage(GameLocalization.DefaultLanguage);PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);}
        string profile=SessionState.GetString(p+"Profile","");
        if(profile.Length>0)PlayerPrefs.DeleteKey("IBM.GameplayView.v1."+Hash128.Compute(profile));
        PlayerPrefs.Save();
        var gv=EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView"));
        gv.GetType().GetProperty("selectedSizeIndex",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).SetValue(gv,SessionState.GetInt(p+"GameSize",0));
        gv.Repaint();
        SessionState.EraseBool(p+"Active");
        return new {restored=true,profileRetained=profile,playing=EditorApplication.isPlaying,saveOverride=Environment.GetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY")};
    }
}

