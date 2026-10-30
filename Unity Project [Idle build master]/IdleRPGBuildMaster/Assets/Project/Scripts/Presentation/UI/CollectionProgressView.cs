using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class CollectionProgressView : MonoBehaviour
    {
        public Image fill;
        Sprite source,sliced;
        public void Set(float fraction,Sprite sprite)
        {
            if(source!=sprite||sliced==null)
            {
                Release();source=sprite;
                if(sprite!=null){var r=sprite.rect;float b=Mathf.Min(8,r.height*.4f);
                    sliced=Sprite.Create(sprite.texture,r,new Vector2(.5f,.5f),sprite.pixelsPerUnit,0,SpriteMeshType.FullRect,new Vector4(b,b,b,b));
                    sliced.name="Collection progress fixed caps";sliced.hideFlags=HideFlags.HideAndDontSave;}
                fill.sprite=sliced;fill.type=Image.Type.Sliced;fill.pixelsPerUnitMultiplier=.625f;
            }
            fraction=Mathf.Clamp01(fraction);fill.gameObject.SetActive(fraction>0);
            fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=new Vector2(fraction,1);
            fill.rectTransform.offsetMin=fill.rectTransform.offsetMax=Vector2.zero;
        }
        void Release(){if(sliced!=null){if(UnityEngine.Application.isPlaying)Destroy(sliced);else DestroyImmediate(sliced);}sliced=null;}
        void OnDestroy()=>Release();
    }
}
