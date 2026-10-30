using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class CombatPhaseCard:MonoBehaviour
    {
        public Image disc;
        public TMP_Text number,title,description,arrow;
        public LayoutElement size;
        public void Reflow(float width)
        {float textWidth=Mathf.Max(80,width-168);size.preferredHeight=Mathf.Max(190,title.GetPreferredValues(title.text,textWidth,Mathf.Infinity).y+description.GetPreferredValues(description.text,textWidth,Mathf.Infinity).y+48);}
    }
}
