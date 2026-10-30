using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class CombatPhaseCard:MonoBehaviour
    {
        public Image disc;
        public TMP_Text number,title,description;
        public LayoutElement size;
        public void Reflow(float width)
        {float textWidth=Mathf.Max(80,width-150);size.preferredHeight=Mathf.Max(130,title.GetPreferredValues(title.text,textWidth,Mathf.Infinity).y+description.GetPreferredValues(description.text,textWidth,Mathf.Infinity).y+36);}
    }
}
