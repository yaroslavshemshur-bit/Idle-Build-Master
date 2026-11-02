using UnityEngine;
namespace IBM.Presentation.UI
{
    [ExecuteAlways,RequireComponent(typeof(SpriteRenderer))]
    public sealed class BattleBackdropLayout:MonoBehaviour
    {
        public Camera worldCamera;
        public RectTransform safeArea;
        [Range(0,1)] public float panelTop=.525f;
        SpriteRenderer body,underlay;readonly Vector3[] corners=new Vector3[4];
        void OnEnable(){body=GetComponent<SpriteRenderer>();Apply();}
        void LateUpdate()=>Apply();
        public void Apply()
        {
            if(body==null)body=GetComponent<SpriteRenderer>();
            if(worldCamera==null||body.sprite==null||!worldCamera.orthographic)return;
            var viewport=worldCamera.pixelRect;float bottom=viewport.y+viewport.height*panelTop;
            if(safeArea!=null)
            {
                safeArea.GetWorldCorners(corners);var canvas=safeArea.GetComponentInParent<Canvas>();
                var camera=canvas!=null&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
                var a=RectTransformUtility.WorldToScreenPoint(camera,corners[0]);var b=RectTransformUtility.WorldToScreenPoint(camera,corners[2]);
                bottom=a.y+(b.y-a.y)*panelTop;
                if(safeArea.GetComponentInChildren<UnifiedCombatHeaderLayout>(true)!=null)bottom-=UnifiedCombatHeaderLayout.LowerInset*(b.x-a.x)/1206;
            }
            var bounds=body.sprite.bounds;var cover=CombatComposition.Cover(viewport,bottom,bounds.size.x/bounds.size.y);
            float scale=cover.width/worldCamera.pixelWidth*(2*worldCamera.orthographicSize*worldCamera.aspect)/bounds.size.x;
            var p=worldCamera.ScreenToWorldPoint(new Vector3(cover.center.x,cover.yMin,-worldCamera.transform.position.z));
            transform.localScale=Vector3.one*scale;
            transform.position=new Vector3(p.x-bounds.center.x*scale,p.y-bounds.min.y*scale,1);
            if(!UnityEngine.Application.isPlaying)return;
            if(underlay==null)
            {
                underlay=new GameObject("Terrain beneath menus").AddComponent<SpriteRenderer>();
                underlay.transform.SetParent(transform,false);
                underlay.flipY=true;
                underlay.sortingLayerID=body.sortingLayerID;
                underlay.sortingOrder=body.sortingOrder-1;
            }
            underlay.sprite=body.sprite;
            // Meet the same terrain pixels along the lower edge, including the rounded panel corners.
            float lowerHeight=Mathf.Max(1,bottom-viewport.yMin)/cover.height;
            underlay.transform.localScale=new Vector3(1,lowerHeight,1);
            underlay.transform.localPosition=new Vector3(0,bounds.min.y*(1+lowerHeight),0);
        }
    }
}
