using System;
using UnityEngine;
namespace IBM.Presentation.UI
{
    [CreateAssetMenu(menuName="IBM/Presentation/World Screen Catalog")]
    public sealed class WorldScreenCatalog:ScriptableObject
    {
        [Serializable] public struct Art {public string id;public Sprite sprite;public Rect visiblePixels;}
        public HeroScreenCatalog shared;
        public Art[] art=Array.Empty<Art>();
        public Color completed=new Color(.2f,.65f,.24f),current=new Color(1,.81f,.38f),available=Color.white,
            locked=new Color(.65f,.65f,.67f),selected=new Color(.23f,.72f,1),boss=new Color(.95f,.6f,.61f);
        public float stageHeight=135,locationHeight=250,spacing=8,refreshSeconds=.2f;
        public Sprite Sprite(string id){id=HeroScreenCatalog.PresentationId(id);foreach(var entry in art)if(entry.id==id)return entry.sprite;return shared.Sprite(id);}
        public Sprite EnemyPortrait(string id)=>Sprite("portrait."+id)??Sprite(id);
        public Sprite LocationThumbnail(string id)=>Sprite("location.thumbnail."+id)??Sprite(id)??shared.Backdrop(id);
        public Sprite StageThumbnail(string id)=>Sprite("location.stage."+id)??LocationThumbnail(id);
        public Rect VisiblePixels(Sprite sprite){foreach(var entry in art)if(entry.sprite==sprite&&entry.visiblePixels.width>0)return entry.visiblePixels;return sprite!=null?sprite.rect:default;}
    }
}
