var profile=UnityEditor.SessionState.GetString("IBM.IterationPreview.LastProfile","");
if(!System.IO.Directory.Exists(profile))throw new System.Exception("Missing review profile");
typeof(IBM.Editor.IterationTestWindow).GetMethod("EnterPlay",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).Invoke(null,new object[]{profile});
return profile;
