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
            float available=Mathf.Max(60,width-40-(icon.gameObject.activeSelf?64:0));
            labelSize.preferredWidth=available*.63f;valueSize.preferredWidth=available*.37f;
            size.preferredHeight=Mathf.Max(68,Mathf.Max(label.GetPreferredValues(label.text,labelSize.preferredWidth,Mathf.Infinity).y,
                value.GetPreferredValues(value.text,valueSize.preferredWidth,Mathf.Infinity).y)+24);
        }
    }
}
