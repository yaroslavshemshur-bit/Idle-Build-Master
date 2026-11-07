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
        private const float DetailSpacing = 12;
        public void Bind(string name,string number,Sprite sprite,Color tint)
        {label.text=name;value.text=number;icon.sprite=sprite;icon.gameObject.SetActive(sprite!=null);background.color=tint;}
        public void UseDetailLayout(bool interactive = false)
        {
            var body = new GameObject("CardBody", typeof(RectTransform), typeof(LayoutElement), typeof(VerticalLayoutGroup));
            body.transform.SetParent(transform, false);
            body.GetComponent<LayoutElement>().flexibleWidth = 1;
            var stack = body.GetComponent<VerticalLayoutGroup>();
            stack.spacing = DetailSpacing;
            stack.childControlWidth = stack.childControlHeight = true;
            stack.childForceExpandHeight = false;

            var heading = new GameObject("Heading", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            heading.transform.SetParent(body.transform, false);
            var line = heading.GetComponent<HorizontalLayoutGroup>();
            line.spacing = DetailSpacing;
            line.childAlignment = TextAnchor.MiddleLeft;
            line.childControlWidth = line.childControlHeight = true;
            line.childForceExpandWidth = line.childForceExpandHeight = false;
            icon.transform.SetParent(heading.transform, false);
            label.transform.SetParent(heading.transform, false);
            labelSize.preferredWidth = 0;
            labelSize.flexibleWidth = 1;
            label.fontStyle = FontStyles.Bold;

            value.transform.SetParent(body.transform, false);
            value.fontStyle = FontStyles.Normal;
            value.alignment = TextAlignmentOptions.TopLeft;
            value.fontSize = 40;
            valueSize.preferredWidth = 0;
            button.enabled = interactive;
            background.raycastTarget = interactive;
        }
        public void ReflowDetail(float width)
        {
            var padding = GetComponent<HorizontalLayoutGroup>().padding;
            float textWidth = Mathf.Max(1, width - padding.horizontal);
            bool showIcon = icon.gameObject.activeSelf;
            float titleWidth = Mathf.Max(1, textWidth - (showIcon ? iconSize.preferredWidth + DetailSpacing : 0));
            float titleHeight = label.GetPreferredValues(label.text, titleWidth, Mathf.Infinity).y;
            size.preferredHeight = padding.vertical + DetailSpacing +
                Mathf.Max(titleHeight, showIcon ? iconSize.preferredHeight : 0) +
                value.GetPreferredValues(value.text, textWidth, Mathf.Infinity).y;
        }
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
