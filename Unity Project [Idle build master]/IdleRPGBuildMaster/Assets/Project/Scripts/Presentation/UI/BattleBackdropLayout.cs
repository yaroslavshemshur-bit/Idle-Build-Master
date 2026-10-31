using UnityEngine;
namespace IBM.Presentation.UI
{
    [ExecuteAlways,RequireComponent(typeof(SpriteRenderer))]
    public sealed class BattleBackdropLayout:MonoBehaviour
    {
        public Camera worldCamera;
        public RectTransform safeArea;
        [Range(0,1)] public float panelTop=.525f;
        SpriteRenderer body;readonly Vector3[] corners=new Vector3[4];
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
        }
    }
}
