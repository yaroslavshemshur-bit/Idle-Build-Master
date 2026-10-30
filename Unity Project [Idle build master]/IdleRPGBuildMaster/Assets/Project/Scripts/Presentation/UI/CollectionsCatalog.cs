using System;
using System.Collections.Generic;
using IBM.Application;
using UnityEngine;
namespace IBM.Presentation.UI
{
    [CreateAssetMenu(menuName="IBM/Presentation/Collections")]
    public sealed class CollectionsCatalog : ScriptableObject
    {
        [Serializable] public struct Entry {public string id;public Sprite icon;public Rect visiblePixels;}
        public HeroScreenCatalog shared;
        public Entry[] entries=Array.Empty<Entry>();
        public float rowHeight=210,rowSpacing=10;
        public Sprite panel,inset,brown,selected,normal,progressBack,progressBlue,progressGreen,check,info;
        public Sprite exp,vit,reset,portable;
        readonly Dictionary<string,Sprite> displayIcons=new Dictionary<string,Sprite>();
        public Sprite Icon(string id){foreach(var e in entries)if(e.id==id)return e.icon;return null;}
        // Crop only the display rect. Original PNGs, importers and other screens stay intact.
        public Sprite DisplayIcon(string id)
        {
            if(displayIcons.TryGetValue(id,out var cached)&&cached!=null)return cached;
            foreach(var e in entries)if(e.id==id)
            {
                if(e.icon==null||e.visiblePixels.width<=0)return e.icon;
                var sprite=Sprite.Create(e.icon.texture,e.visiblePixels,new Vector2(.5f,.5f),e.icon.pixelsPerUnit,0,SpriteMeshType.FullRect);
                sprite.name=e.id+" Visible Artwork";sprite.hideFlags=HideFlags.HideAndDontSave;
                displayIcons[id]=sprite;return sprite;
            }
            return null;
        }
        public Sprite BonusIcon(CollectionBonus bonus)=>bonus==CollectionBonus.Exp?exp:bonus==CollectionBonus.Vitality?vit:bonus==CollectionBonus.PortableEquip?portable:reset;
        void OnDisable(){foreach(var sprite in displayIcons.Values)if(sprite!=null){if(UnityEngine.Application.isPlaying)Destroy(sprite);else DestroyImmediate(sprite);}displayIcons.Clear();}
    }
}
