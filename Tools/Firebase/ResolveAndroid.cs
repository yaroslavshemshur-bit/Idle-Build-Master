using System.IO;
using UnityEditor;

public static class FirebaseAndroidDependencies
{
    public static string Start()
    {
        // Asynchronous resolution leaves the Editor command queue free while Gradle downloads.
        GooglePlayServices.PlayServicesResolver.Resolve(null, true, success => {
            Directory.CreateDirectory("../../Tools/Firebase/artifacts");
            File.WriteAllText("../../Tools/Firebase/artifacts/android-resolution.txt", success ? "Succeeded" : "Failed");
        });
        return "Android dependency resolution started";
    }
}
