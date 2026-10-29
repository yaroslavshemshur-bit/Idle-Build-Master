using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    // Candidate-only read-only detail inside the existing full-screen modal blocker.
    public sealed class PowerChoiceInfoView:MonoBehaviour
    {
        public ScrollRect scroll;
        public Image icon;
        public TMP_Text body;
        string id,text;float width;
        public void Bind(PowerChoiceCatalog catalog,PowerChoiceCardData data)
        {
            var next=GameLocalization.Text("power.choice.level")+" "+data.Level+"\n"+
                GameLocalization.Text("power.choice.candidate")+"\n\n"+data.Description;
            icon.sprite=catalog.IconFor(data.IconId,true);
            bool changed=id!=data.Id;float position=changed?1:scroll.verticalNormalizedPosition;
            float available=Mathf.Max(80,scroll.viewport.rect.width-24);
            if(changed||text!=next||Mathf.Abs(width-available)>.1f)
            {
                id=data.Id;text=next;width=available;body.text=next;
                body.GetComponent<LayoutElement>().preferredHeight=body.GetPreferredValues(next,available,10000).y+16;
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                scroll.verticalNormalizedPosition=position;
            }
        }
    }
}
