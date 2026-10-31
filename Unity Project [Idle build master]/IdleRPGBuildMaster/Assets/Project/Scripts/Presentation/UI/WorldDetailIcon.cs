using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class WorldDetailIcon:MonoBehaviour
    {
        public Image icon;public TMP_Text caption;
        // Optional R08 presentation crop, using the same visible-pixel bounds as R07.
        // Legacy icons leave these fields empty and keep their existing rendering.
        public Sprite portraitSource;
        public Rect portraitVisiblePixels;
        Sprite displayPortrait;
        void OnEnable(){ApplyPortraitCrop();}
        void OnDisable(){ReleasePortrait();}
        public void ApplyPortraitCrop()
        {
            if(icon==null||portraitSource==null||portraitVisiblePixels.width<=0||portraitVisiblePixels.height<=0)return;
            if(displayPortrait!=null)return;
            displayPortrait=Sprite.Create(portraitSource.texture,portraitVisiblePixels,new Vector2(.5f,.5f),portraitSource.pixelsPerUnit,0,SpriteMeshType.FullRect);
            displayPortrait.name=portraitSource.name+" Visible Artwork";
            displayPortrait.hideFlags=HideFlags.HideAndDontSave;
            icon.sprite=displayPortrait;
        }
        void ReleasePortrait()
        {
            if(displayPortrait==null)return;
            if(icon!=null&&icon.sprite==displayPortrait)icon.sprite=portraitSource;
            if(UnityEngine.Application.isPlaying)Destroy(displayPortrait);else DestroyImmediate(displayPortrait);
            displayPortrait=null;
        }
    }
}
