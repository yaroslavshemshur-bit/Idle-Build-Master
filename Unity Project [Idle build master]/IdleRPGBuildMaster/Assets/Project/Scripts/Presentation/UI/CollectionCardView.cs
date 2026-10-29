using System;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class CollectionCardView : MonoBehaviour
    {
        public Image icon,fill;
        public TMP_Text title,state,progress,reward,claimText;
        public Button inspect,claim;
        public CollectionData Data {get;private set;}
        public event Action<string> Inspect;
        public event Action<string,int> Claim;
        float baseHeight=210;
        CollectionClaimGuard claimGuard;
        void Awake()
        {
            claimGuard=claim.gameObject.AddComponent<CollectionClaimGuard>();
            if(Data!=null)claimGuard.Bind(Data.Definition.Id+":"+(Data.Claimed+1));
            inspect.onClick.AddListener(()=>Inspect?.Invoke(Data.Definition.Id));
            claim.onClick.AddListener(()=>{if(Data!=null&&Data.Available>0&&claimGuard.Consume())Claim?.Invoke(Data.Definition.Id,Data.Claimed+1);});
        }
        public void Bind(CollectionsCatalog catalog,CollectionData data)
        {
            Data=data;baseHeight=catalog.rowHeight;var d=data.Definition;title.text=GameLocalization.Text(d.Id);icon.sprite=catalog.Icon(d.Id);icon.color=d.Unique&&data.Earned==0?new Color(.38f,.38f,.38f):Color.white;
            claimGuard?.Bind(d.Id+":"+(data.Claimed+1));
            state.text=d.Unique?CollectionsPanelPresenter.T(data.Earned==0?"notfound":data.Complete?"received":"found"):
                CollectionsPanelPresenter.T("earned")+" "+data.Earned+" / "+d.Thresholds.Count+"  ·  "+CollectionsPanelPresenter.T("claimed")+" "+data.Claimed;
            if(d.Unique)state.text+="\n"+CollectionsPanelPresenter.T(data.HasCopy?"copy.yes":"copy.no");
            if(!data.SourceImplemented)state.text=CollectionsPanelPresenter.T("notfound")+"\n"+CollectionsPanelPresenter.T("source.unavailable");
            int tier=data.Available>0?data.Claimed+1:Math.Min(data.Earned+1,d.Thresholds.Count);
            long threshold=d.Thresholds[tier-1];fill.fillAmount=(float)Math.Min(1,(double)data.Counter/threshold);
            fill.color=data.Available>0?new Color(.22f,.78f,.12f):new Color(.10f,.62f,1);
            progress.text=data.Complete?CollectionsPanelPresenter.T("complete"):Math.Min(data.Counter,threshold).ToString("N0")+" / "+threshold.ToString("N0");
            reward.text=(data.Complete?CollectionsPanelPresenter.T("received"):data.Available>0?CollectionsPanelPresenter.T("tier.reward")+" "+tier:CollectionsPanelPresenter.T("next"))+"\n"+
                (data.Complete?CollectionsPanelPresenter.TrackReward(data):CollectionsPanelPresenter.Reward(d,tier));
            claim.gameObject.SetActive(data.Available>0);claimText.text=CollectionsPanelPresenter.T("claim");
            claim.interactable=data.Available>0;
            Reflow();
        }
        float width;
        void LateUpdate(){if(Mathf.Abs(((RectTransform)transform).rect.width-width)>1)Reflow();}
        void Reflow()
        {
            width=((RectTransform)transform).rect.width;if(width<1||Data==null)return;
            float height=Mathf.Max(baseHeight,title.GetPreferredValues(title.text,width*.581f,0).y/.295f+8,
                state.GetPreferredValues(state.text,width*.426f,0).y/.39f+8,reward.GetPreferredValues(reward.text,width*.365f,0).y/.63f+8);
            GetComponent<LayoutElement>().preferredHeight=height;
        }
    }
}
