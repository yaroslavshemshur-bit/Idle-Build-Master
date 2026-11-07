using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEditor.Build;

namespace IBM.Editor
{
    public sealed class AndroidLauncherIcon : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 1001;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var launcher = Path.Combine(path, "launcher");
            if (!Directory.Exists(launcher)) launcher = Path.Combine(path, "..", "launcher");
            var iconPath = Path.Combine(launcher, "src", "main", "res", "mipmap-anydpi-v26", "app_icon.xml");
            if (!File.Exists(iconPath)) throw new BuildFailedException("Unity's Android adaptive launcher icon is missing.");

            var icon = new XmlDocument();
            icon.Load(iconPath);
            var background = (XmlElement)icon.SelectSingleNode("/adaptive-icon/background");
            var foreground = (XmlElement)icon.SelectSingleNode("/adaptive-icon/foreground");
            const string android = "http://schemas.android.com/apk/res/android";
            var artwork = foreground.SelectSingleNode("inset") is XmlElement existing
                ? existing.GetAttribute("drawable", android)
                : background.GetAttribute("drawable", android);
            if (!artwork.StartsWith("@")) throw new BuildFailedException("Unity's Android launcher artwork is missing.");

            // Keep the original bitmap. A 19.45% inset fits it inside the
            // central 66 dp of the 108 dp Android adaptive foreground.
            background.RemoveAll();
            var shape = icon.CreateElement("shape");
            var fill = icon.CreateElement("solid");
            fill.SetAttribute("color", android, "#700C20");
            shape.AppendChild(fill);
            background.AppendChild(shape);
            foreground.RemoveAll();
            var inset = icon.CreateElement("inset");
            inset.SetAttribute("drawable", android, artwork);
            inset.SetAttribute("inset", android, "19.45%");
            foreground.AppendChild(inset);
            icon.Save(iconPath);
        }
    }
}
