using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace IBM.Presentation.UI
{
    public sealed class CombatHeaderView:MonoBehaviour
    {
        public Button collections;
        public TMP_Text collectionsLabel;
        public GameObject collectionsBadge;
        public Image autoIcon;
        public Sprite autoOn,autoOff,complete,pending;
        public RectTransform dotsRoot;
        public Image dotTemplate;
        readonly System.Collections.Generic.List<Image> dots=new System.Collections.Generic.List<Image>();
        public static string StageLabel(string prefix,string location,int stage)
        {if(location=="location-09")return "e-"+stage;int number;return prefix+" "+(int.TryParse(LocationNumber(location),out number)?number.ToString():location)+"-"+stage;}
        static string LocationNumber(string id)
        {
            int index = id?.LastIndexOf("location-", System.StringComparison.Ordinal) ?? -1;
            return index < 0 ? id : id.Substring(index + "location-".Length);
        }
        public void Refresh(int required,long cleared,bool on)
        {
            autoIcon.sprite=on?autoOn:autoOff;
            required=Mathf.Max(0,required);
            while(dots.Count<required){var dot=Instantiate(dotTemplate,dotsRoot);dot.name="Group"+(dots.Count+1);dots.Add(dot);}
            for(int i=0;i<dots.Count;i++)
            {
                var dot=dots[i];dot.gameObject.SetActive(i<required);if(i>=required)continue;
                dot.sprite=i<cleared?complete:pending;dot.color=Color.white;
                var r=dot.rectTransform;r.anchorMin=r.anchorMax=new Vector2((i+.5f)/required,.5f);
                r.anchoredPosition=Vector2.zero;r.sizeDelta=Vector2.one*Mathf.Min(dotsRoot.rect.height,Mathf.Clamp(dotsRoot.rect.width/required-6,4,44));
            }
        }
    }
}
