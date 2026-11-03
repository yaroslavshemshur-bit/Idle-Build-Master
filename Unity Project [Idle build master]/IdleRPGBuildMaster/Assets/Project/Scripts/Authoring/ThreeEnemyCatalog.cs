using System;
using System.Collections.Generic;
using System.Linq;

namespace IBM.Authoring
{
    // Publication overlay over CE03/CE12. Preserve original enemy definitions
    // so a verified predecessor's active fight can finish with its original stats.
    public static class ThreeEnemyCatalog
    {
        public static void Apply(GameContentAsset asset)
        {
            var enemies=asset.enemies.ToDictionary(x=>x.id,StringComparer.Ordinal);
            string Role(string id)
            {
                var enemy=enemies[id];
                if(enemy.tags!=null&&enemy.tags.Length>0)return enemy.tags[0];
                string name=id.Substring(id.LastIndexOf('.')+1);
                return name.Substring(0,name.LastIndexOf('-'));
            }
            foreach(var encounter in asset.encounters)
            {
                if(encounter.enemyIds.Length<=3)continue;
                var original=encounter.enemyIds;
                var selected=new List<int>();
                // Prefer defining threat roles when four different roles compete
                // for three places; basic enemies remain in the other encounters.
                foreach(string role in new[]{"elite-armored","armored","fast","swarm","runt","guard","archer","grunt","basic"})
                {
                    int index=Array.FindIndex(original,id=>Role(id)==role);
                    if(index>=0&&selected.Count<3)selected.Add(index);
                }
                for(int index=0;index<original.Length&&selected.Count<3;index++)
                    if(!selected.Contains(index))selected.Add(index);
                encounter.enemyIds=selected.OrderBy(i=>i).Select(i=>original[i]).ToArray();
            }
        }
    }
}
