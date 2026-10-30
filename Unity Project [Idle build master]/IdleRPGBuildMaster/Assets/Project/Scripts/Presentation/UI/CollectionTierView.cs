using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class CollectionTierView : MonoBehaviour
    {
        public TMP_Text title,reward,state;
        public Image check;
        public LayoutElement layout;
        public void Bind(string heading,string value,string status,bool received,float width)
        {
            title.text=heading;reward.text=value;state.text=status;check.gameObject.SetActive(received);
            float left=Mathf.Max(80,width*.76f-24),right=Mathf.Max(40,width*.20f-12);
            float a=title.GetPreferredValues(heading,left,0).y,b=reward.GetPreferredValues(value,left,0).y;
            float h=Mathf.Max(104,Mathf.Max(a+b+26,state.GetPreferredValues(status,right,0).y+24));
            layout.preferredHeight=h;
            Top(title.rectTransform,12,10,left,a);Top(reward.rectTransform,12,14+a,left,b);
            Top(check.rectTransform,width*.77f,22,32,32);Top(state.rectTransform,width*.81f,12,right,h-24);
        }
        static void Top(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    }
}
