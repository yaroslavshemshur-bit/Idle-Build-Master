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
        void LateUpdate(){ArrangeCaption();}
        void OnEnable(){ApplyPortraitCrop();}
        void OnDisable(){ReleasePortrait();}
        public void ApplyPortraitCrop()
        {
            if(icon==null||portraitSource==null)return;
            if(!CollectionsCatalog.CanCrop(portraitSource,portraitVisiblePixels)){icon.sprite=portraitSource;return;}
            if(displayPortrait!=null)return;
            displayPortrait=Sprite.Create(portraitSource.texture,portraitVisiblePixels,new Vector2(.5f,.5f),portraitSource.pixelsPerUnit,0,SpriteMeshType.FullRect);
            displayPortrait.name=portraitSource.name+" Visible Artwork";
            displayPortrait.hideFlags=HideFlags.HideAndDontSave;
            icon.sprite=displayPortrait;
        }
        public void SetSource(Sprite source,Rect pixels)
        {
            if(portraitSource==source&&portraitVisiblePixels==pixels&&displayPortrait!=null){icon.sprite=displayPortrait;return;}
            ReleasePortrait();portraitSource=source;portraitVisiblePixels=pixels;
            icon.sprite=source;ApplyPortraitCrop();
        }
        public float CaptionHeight(float width)=>Mathf.Max(32,caption.GetPreferredValues(caption.text,width,float.PositiveInfinity).y);
        public void ArrangeCaption()
        {
            if(portraitSource==null||icon==null||caption==null)return;
            var root=(RectTransform)transform;float need=CaptionHeight(Mathf.Max(100,root.rect.width));
            var text=caption.rectTransform;text.anchorMin=Vector2.zero;text.anchorMax=new Vector2(1,0);text.offsetMin=Vector2.zero;text.offsetMax=new Vector2(0,need);
            var frame=(RectTransform)icon.transform.parent;frame.anchorMin=new Vector2(.105f,0);frame.anchorMax=new Vector2(.895f,1);frame.offsetMin=new Vector2(0,need+8);frame.offsetMax=Vector2.zero;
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
