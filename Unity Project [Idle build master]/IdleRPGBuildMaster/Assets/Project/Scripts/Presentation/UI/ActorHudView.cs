using TMPro;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class ActorHudView : MonoBehaviour
    {
        public RectTransform compactRoot;
        public TMP_Text title,hp,effects,damage;
        public Image health,readiness;
        public GameObject target;
        public Button inspect;
        public Image[] effectIcons;
        public TMP_Text[] effectCounts;
        public void EnsureEffectSlots(int count)
        {
            if(effectIcons==null||effectIcons.Length==0||effectIcons.Length>=count)return;
            int old=effectIcons.Length;
            System.Array.Resize(ref effectIcons,count);System.Array.Resize(ref effectCounts,count);
            for(int i=old;i<count;i++)
            {
                var template=effectIcons[0].transform.parent;
                var clone=Instantiate(template.gameObject,template.parent);
                clone.name="Effect"+i;
                effectIcons[i]=clone.GetComponentsInChildren<Image>(true).First(x=>x.transform!=clone.transform);
                effectCounts[i]=clone.GetComponentInChildren<TMP_Text>(true);
            }
            for(int i=0;i<count;i++)
                ((RectTransform)effectIcons[i].transform.parent).anchoredPosition=new Vector2(28+i*45,-33);
        }
    }
}
