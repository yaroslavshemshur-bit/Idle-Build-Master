using System;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class CollectionCardView : MonoBehaviour
    {
        public Image icon,rewardIcon,check;
        public TMP_Text title,state,progress,reward,rewardTitle;
        public Button inspect;
        public CollectionProgressView bar;
        public RectTransform socket,rewardPanel;
        public CollectionData Data {get;private set;}
        public event Action<string> Inspect;
        float baseHeight=210,width;
        CollectionClaimGuard inspectGuard;
        void Awake(){inspectGuard=inspect.gameObject.AddComponent<CollectionClaimGuard>();if(Data!=null)inspectGuard.Bind(Data.Definition.Id);inspect.onClick.AddListener(()=>{if(Data!=null&&inspectGuard.Consume())Inspect?.Invoke(Data.Definition.Id);});}
        public void Bind(CollectionsCatalog catalog,CollectionData data)
        {
            Data=data;baseHeight=catalog.rowHeight;var d=data.Definition;
            inspectGuard?.Bind(d.Id);
            title.text=GameLocalization.Text(d.Id);icon.sprite=catalog.DisplayIcon(d.Id);
            icon.color=d.Unique&&data.Earned==0?new Color(.38f,.38f,.38f):Color.white;
            state.text=d.Unique?CollectionsPanelPresenter.T(data.Earned==0?"notfound":data.Complete?"received":"found"):
                CollectionsPanelPresenter.T("earned")+" "+data.Earned+" / "+d.Thresholds.Count+" · "+CollectionsPanelPresenter.T("claimed")+" "+data.Claimed;
            if(d.Unique)state.text+="\n"+CollectionsPanelPresenter.T(data.HasCopy?"copy.yes":"copy.no");
            if(!data.SourceImplemented)state.text=CollectionsPanelPresenter.T("notfound")+"\n"+CollectionsPanelPresenter.T("source.unavailable");
            check.gameObject.SetActive(data.Complete||d.Unique&&data.Earned>0);
            int tier=data.Available>0?data.Claimed+1:Math.Min(data.Earned+1,d.Thresholds.Count);
            long threshold=d.Thresholds[tier-1];
            bar.gameObject.SetActive(!d.Unique&&!data.Complete);
            bar.Set((float)Math.Min(1,(double)data.Counter/threshold),data.Available>0?catalog.progressGreen:catalog.progressBlue);
            progress.text=Math.Min(data.Counter,threshold).ToString("N0")+" / "+threshold.ToString("N0");
            if(data.Complete&&!d.Unique)state.text=CollectionsPanelPresenter.T("complete");
            rewardTitle.text=data.Complete?CollectionsPanelPresenter.T("received"):data.Available>0?CollectionsPanelPresenter.T("tier.reward")+" "+tier:CollectionsPanelPresenter.T("next");
            reward.text=data.Complete?CollectionsPanelPresenter.TrackReward(data):CollectionsPanelPresenter.Reward(d,tier);
            rewardIcon.sprite=catalog.BonusIcon(d.Bonus);
            Reflow();
        }
        void LateUpdate(){if(Mathf.Abs(((RectTransform)transform).rect.width-width)>1)Reflow();}
        public void Reflow()
        {
            width=((RectTransform)transform).rect.width;if(width<1||Data==null)return;
            float left=width*.46f,right=width*.34f,content=left-24;
            float titleH=title.GetPreferredValues(title.text,content,0).y;
            float stateW=content-(check.gameObject.activeSelf?48:0);
            float stateH=state.GetPreferredValues(state.text,stateW,0).y;
            float rewardH=reward.GetPreferredValues(reward.text,Mathf.Max(50,right-114),0).y;
            float rewardTitleH=rewardTitle.GetPreferredValues(rewardTitle.text,right-36,0).y;
            float h=Mathf.Max(baseHeight,titleH+stateH+(bar.gameObject.activeSelf?88:36),rewardTitleH+Mathf.Max(66,rewardH)+48);
            GetComponent<LayoutElement>().preferredHeight=h;
            float iconSize=Mathf.Min(width*.15f,h-32);Top(socket,16,16,iconSize,iconSize);
            float x=width*.174f;
            Top(title.rectTransform,x,10,content,titleH);
            Top(state.rectTransform,x+(check.gameObject.activeSelf?48:0),titleH+20,stateW,stateH);
            Top(check.rectTransform,x,titleH+25,38,38);
            Top((RectTransform)bar.transform,x,h-56,content,44);
            Top(rewardPanel,width*.65f,12,right,h-24);
            Top(rewardTitle.rectTransform,18,14,right-36,rewardTitleH);
            float ry=28+rewardTitleH,remaining=h-24-ry-12;
            Top(rewardIcon.rectTransform,18,ry+Mathf.Max(0,(remaining-66)/2),66,66);
            Top(reward.rectTransform,100,ry,right-114,remaining);
        }
        static void Top(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    }
}
