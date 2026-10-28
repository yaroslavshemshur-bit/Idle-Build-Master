using UnityEngine;

namespace IBM.Presentation.UI
{
    // Keep the same top-aligned world backdrop in Edit Mode and Play Mode.
    [ExecuteAlways, RequireComponent(typeof(SpriteRenderer))]
    public sealed class BattleBackdropLayout : MonoBehaviour
    {
        public Camera worldCamera;
        [Range(.4f,1f)] public float coveredScreenHeight=.56f;
        [Range(1f,1.5f)] public float framingZoom=1.12f;
        private void OnEnable()=>Apply();
        private void LateUpdate()=>Apply();
        public void Apply()
        {
            var renderer=GetComponent<SpriteRenderer>();
            if(worldCamera==null||renderer.sprite==null||!worldCamera.orthographic)return;
            float height=worldCamera.orthographicSize*2;
            var bounds=renderer.sprite.bounds;
            float scale=Mathf.Max(height*worldCamera.aspect/bounds.size.x,height*coveredScreenHeight/bounds.size.y)*framingZoom;
            transform.localScale=Vector3.one*scale;
            transform.position=new Vector3(worldCamera.transform.position.x-bounds.center.x*scale,
                worldCamera.transform.position.y+height*.5f-bounds.max.y*scale,1);
        }
    }
}
