if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)throw new System.Exception("Editor already playing");
UnityEditor.SessionState.SetString("DeveloperReview.Language",IBM.Presentation.UI.GameLocalization.Language);
typeof(IBM.Editor.IterationTestWindow).GetMethod("StartScenario",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).Invoke(null,new object[]{null});
return "isolated clean profile queued";
