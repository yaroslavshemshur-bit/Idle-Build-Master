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
        Sprite claimButton;
        public Sprite ClaimButton=>claimButton!=null?claimButton:(claimButton=Resources.Load<Sprite>("InfoPopup/button_gold"));
        readonly Dictionary<string,Sprite> displayIcons=new Dictionary<string,Sprite>();
        public Sprite Icon(string id){foreach(var e in entries)if(e.id==id)return e.icon;return null;}
        // Crop data is authored against the source sprite. Platform packing or resizing
        // can change texture coordinates, so keep the imported sprite when they do not fit.
        internal static bool CanCrop(Sprite source,Rect crop)
        {
            if(source==null||source.packed||source.texture==null)return false;
            var rect=source.rect;
            return crop.width>0&&crop.height>0&&crop.xMin>=rect.xMin&&crop.yMin>=rect.yMin
                &&crop.xMax<=Mathf.Min(rect.xMax,source.texture.width)
                &&crop.yMax<=Mathf.Min(rect.yMax,source.texture.height);
        }
        public Sprite DisplayIcon(string id)
        {
            if(id!="C025"&&CollectionRules.Find(id)!=null)
            {
                var track=CollectionRules.Find(id);
                string mapped=track.Section=="world"?"C001":track.Section=="boss"?"C003":track.Section=="gear"?"C004":track.Section=="powers"?"C012":"C002";
                return DisplayIcon(mapped);
            }
            if(id==CollectionRules.SpendingId)return Resources.Load<Sprite>("CrystalStore/pouch");
            if(displayIcons.TryGetValue(id,out var cached)&&cached!=null)return cached;
            foreach(var e in entries)if(e.id==id)
            {
                if(!CanCrop(e.icon,e.visiblePixels))return e.icon;
                var sprite=Sprite.Create(e.icon.texture,e.visiblePixels,new Vector2(.5f,.5f),e.icon.pixelsPerUnit,0,SpriteMeshType.FullRect);
                sprite.name=e.id+" Visible Artwork";sprite.hideFlags=HideFlags.HideAndDontSave;
                displayIcons[id]=sprite;return sprite;
            }
            return null;
        }
        public Sprite BonusIcon(CollectionBonus bonus)
        {
            string stat=bonus==CollectionBonus.Strength?"str":bonus==CollectionBonus.Dexterity?"dex":bonus==CollectionBonus.Agility?"agi":bonus==CollectionBonus.Vitality?"vit":null;
            if(stat!=null)return shared.Sprite(stat);
            if(bonus==CollectionBonus.Crystals)return shared.Sprite("crystal");
            if(bonus==CollectionBonus.Exp)return exp;
            if(bonus==CollectionBonus.CarrySlot||bonus==CollectionBonus.PortableEquip||bonus==CollectionBonus.PowerUnlock)return portable;
            return info; // neutral achievement icon; do not mislabel derived stats as reset currency
        }

        void OnDisable(){foreach(var sprite in displayIcons.Values)if(sprite!=null){if(UnityEngine.Application.isPlaying)Destroy(sprite);else DestroyImmediate(sprite);}displayIcons.Clear();}
    }
}
