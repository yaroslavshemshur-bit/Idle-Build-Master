using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class CombatParticipantRow:MonoBehaviour
    {
        public Image background,icon;
        public TMP_Text label,value;
        public LayoutElement size,iconSize,labelSize,valueSize;
        public Button button;
        public void Bind(string name,string number,Sprite sprite,Color tint)
        {label.text=name;value.text=number;icon.sprite=sprite;icon.gameObject.SetActive(sprite!=null);background.color=tint;}
        public void Reflow(float width)
        {
            float available=Mathf.Max(60,width-32-20-(icon.gameObject.activeSelf?iconSize.preferredWidth+20:0));
            value.fontSize=48;
            float desired=value.GetPreferredValues(value.text,Mathf.Infinity,Mathf.Infinity).x;
            valueSize.preferredWidth=Mathf.Clamp(desired+4,available*.32f,available*.49f);
            labelSize.preferredWidth=available-valueSize.preferredWidth;
            FitValue(valueSize.preferredWidth,48,38);
            size.preferredHeight=Mathf.Max(icon.gameObject.activeSelf?iconSize.preferredHeight+32:90,Mathf.Max(label.GetPreferredValues(label.text,labelSize.preferredWidth,Mathf.Infinity).y,
                value.GetPreferredValues(value.text,valueSize.preferredWidth,Mathf.Infinity).y)+32);
        }
        public void FitValue(float width,float maximum,float minimum)
        {
            value.fontSize=maximum;
            float preferred=value.GetPreferredValues(value.text,Mathf.Infinity,Mathf.Infinity).x;
            if(preferred>width)value.fontSize=Mathf.Max(minimum,maximum*width/preferred);
        }
    }
}
