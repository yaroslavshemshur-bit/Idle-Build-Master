using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace IBM.Editor
{
    // Apply at Gradle generation so the Firebase Java provider also starts with the intended policy.
    public sealed class FirebaseAndroidBuildPolicy : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 1000;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src/main/AndroidManifest.xml");
            var document = new XmlDocument(); document.Load(manifest);
            var application = document.SelectSingleNode("/manifest/application");
            const string android = "http://schemas.android.com/apk/res/android";
            foreach (var setting in new[] {
                ("firebase_analytics_collection_enabled", "false"),
                ("firebase_crashlytics_collection_enabled", "true"),
                ("google_analytics_adid_collection_enabled", "false"),
                ("google_analytics_default_allow_ad_personalization_signals", "false") })
            {
                XmlElement element = null;
                foreach (XmlNode child in application.ChildNodes)
                    if (child is XmlElement candidate && candidate.Name == "meta-data" && candidate.GetAttribute("name", android) == setting.Item1)
                    { element = candidate; break; }
                if (element == null) { element = document.CreateElement("meta-data"); application.AppendChild(element); }
                element.SetAttribute("name", android, setting.Item1); element.SetAttribute("value", android, setting.Item2);
            }
            document.Save(manifest);
        }
    }
}
