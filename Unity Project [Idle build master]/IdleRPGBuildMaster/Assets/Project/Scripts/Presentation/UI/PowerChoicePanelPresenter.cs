using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class PowerChoicePanelPresenter : MonoBehaviour
    {
        public PowerChoiceCatalog catalog;
        public RectTransform heading;
        public TMP_Text title;
        public ScrollRect scroll;
        public PowerChoiceCardView[] cards;
        public IReadOnlyList<PowerChoiceCardData> Data { get; private set; }
        public string SelectedId { get; private set; }
        // Local selection only. A production adapter must own final acceptance.
        public event Action<string> SelectionChanged;
        bool dirty=true;
        Vector2 lastSize;
        void Awake()
        {for(int i=0;i<cards.Length;i++){int index=i;cards[i].button.onClick.AddListener(()=>Select(index));}}
        void OnEnable(){GameLocalization.Changed+=Refresh;Refresh();}
        void OnDisable(){GameLocalization.Changed-=Refresh;}
        public void Bind(IReadOnlyList<PowerChoiceCardData> data)
        {
            if(data!=null)
            {
                if(data.Count<1||data.Count>cards.Length)throw new ArgumentException("Expected one to three Power cards.");
                var copy=new PowerChoiceCardData[data.Count];var ids=new HashSet<string>(StringComparer.Ordinal);
                for(int i=0;i<data.Count;i++)
                {if(data[i]==null||!ids.Add(data[i].Id))throw new ArgumentException("Power card IDs must be unique.");copy[i]=data[i];}
                Data=Array.AsReadOnly(copy);
            }
            else Data=null;
            SelectedId=null;
            for(int i=0;i<cards.Length;i++)
            {bool active=Data!=null&&i<Data.Count;cards[i].gameObject.SetActive(active);cards[i].Bind(catalog,active?Data[i]:null);}
            Refresh();scroll.verticalNormalizedPosition=1;
        }
        void Select(int index)
        {
            if(Data==null||index>=Data.Count)return;
            string id=Data[index].Id;if(SelectedId==id)return;
            SelectedId=id;foreach(var card in cards)card.SetSelected(card.Data?.Id==id);
            SelectionChanged?.Invoke(id);
        }
        public void Refresh()
        {
            if(catalog==null)return;
            title.text=GameLocalization.Text("power.choice.title");
            foreach(var card in cards)card.RefreshText();dirty=true;
        }
        public void Invalidate(){dirty=true;}
        void LateUpdate(){Reflow();}
        public void Reflow()
        {
            var size=((RectTransform)transform).rect.size;
            if(catalog==null||size.x<=0||size.y<=0||!dirty&&(size-lastSize).sqrMagnitude<.01f)return;
            dirty=false;lastSize=size;
            float p=catalog.panelPadding,width=size.x-2*p;
            Top(heading,p,0,Mathf.Min(width,820),catalog.headerHeight);
            float top=catalog.headerHeight+catalog.spacing;
            Top(scroll.viewport,p,top,width,Mathf.Max(40,size.y-top-p));
            float y=0;
            foreach(var card in cards)
            {
                if(!card.gameObject.activeSelf)continue;
                float h=card.MeasureHeight(width);Top((RectTransform)card.transform,0,y,width,h);card.Arrange(width,h);
                y+=h+catalog.spacing;
            }
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(0,y-catalog.spacing));
        }
        static void Top(RectTransform rect,float x,float y,float width,float height)
        {rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(width,height);}
    }
}
