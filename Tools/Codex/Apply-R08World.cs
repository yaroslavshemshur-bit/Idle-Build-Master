using System.IO;
using UnityEditor;

public static class R08WorldAuthoring
{
    public static string Apply()
    {
        IBM.Editor.UI.WorldScreenBuilder.Build();
        return "R08_WORLD_BUILT_WITH_ISOLATED_UIROOT";
    }
}
