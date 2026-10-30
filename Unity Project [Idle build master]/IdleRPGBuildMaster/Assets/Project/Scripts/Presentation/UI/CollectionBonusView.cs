using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class CollectionBonusView : MonoBehaviour
    {
        public Image icon;
        public TMP_Text label;
        public LayoutElement layout;
        public void Bind(Sprite sprite,string text,float minimum=340)
        {
            icon.sprite=sprite;label.text=text;
            layout.preferredWidth=Mathf.Max(minimum,label.GetPreferredValues(text,Mathf.Infinity,Mathf.Infinity).x+112);
            layout.preferredHeight=104;
        }
    }
}
