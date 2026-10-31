using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;

namespace IBM.Editor.UI
{
    // Prefab serialization can run unrelated ExecuteAlways layout components.
    // Keep all existing YAML documents byte-identical except the World reference and child slot.
    public static class WorldPrefabIsolation
    {
        static readonly Regex Documents=new Regex(@"(?ms)^--- !u![^\r\n]+.*?(?=^--- !u!|\z)");
        static string Id(string block)=>Regex.Match(block,@"&(-?\d+)").Groups[1].Value;
        static string WorldRect(IEnumerable<string> blocks)
        {
            string guid=AssetDatabase.AssetPathToGUID("Assets/Project/Prefabs/UI/World/WorldPanel.prefab");
            string instance=blocks.First(b=>b.StartsWith("--- !u!1001 ")&&b.Contains("m_SourcePrefab: {fileID: 100100000, guid: "+guid));
            return Id(blocks.First(b=>b.StartsWith("--- !u!224 ")&&b.Contains("m_PrefabInstance: {fileID: "+Id(instance)+"}")));
        }
        public static string Preserve(string before,string after)
        {
            var old=Documents.Matches(before).Cast<Match>().Select(m=>m.Value).ToArray();
            var newer=Documents.Matches(after).Cast<Match>().Select(m=>m.Value).ToArray();
            var map=old.ToDictionary(Id);string oldRect=WorldRect(old),newRect=WorldRect(newer);
            return Documents.Replace(after,m=>
            {
                string block=m.Value;if(!map.TryGetValue(Id(block),out var original))return block;
                if(original.Contains("IBM.Presentation.UI.HeroScreenView"))
                {
                    string world=Regex.Match(block,@"(?m)^  world: [^\r\n]*").Value;
                    if(world.Length==0)throw new InvalidOperationException("World view reference missing.");
                    return Regex.Replace(original,@"(?m)^  world: [^\r\n]*",world);
                }
                if(original.StartsWith("--- !u!224 ")&&original.Contains("  - {fileID: "+oldRect+"}"))
                    return original.Replace("  - {fileID: "+oldRect+"}","  - {fileID: "+newRect+"}");
                return original;
            });
        }
    }
}
