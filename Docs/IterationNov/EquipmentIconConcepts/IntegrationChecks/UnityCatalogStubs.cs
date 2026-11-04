// Standalone policy/catalog checks only. These do not emulate a Unity import or UI render.
namespace UnityEngine
{
    public class ScriptableObject {}
    public class Sprite { public string Name; public Sprite(string name){Name=name;} }
    [System.AttributeUsage(System.AttributeTargets.Class)]
    public class CreateAssetMenuAttribute:System.Attribute { public string menuName; }
}
namespace IBM.Presentation.UI
{
    public class HeroScreenCatalog {}
    public static class GameLocalization { public static string Text(string key)=>key; }
}
