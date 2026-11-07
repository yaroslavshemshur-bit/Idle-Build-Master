if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)throw new System.Exception("Editor already playing");
typeof(IBM.Editor.IterationTestWindow).GetMethod("StartScenario",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).Invoke(null,new object[]{null});
return "isolated clean profile queued";
