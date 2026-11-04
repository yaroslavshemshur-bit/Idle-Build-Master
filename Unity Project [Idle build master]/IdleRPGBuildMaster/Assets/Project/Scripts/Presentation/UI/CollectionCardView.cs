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
        public event Action<string,int> Claim;
        float baseHeight=210,width;
        CollectionClaimGuard inspectGuard,rewardGuard;
        Button rewardButton;
        Image rowFace,rewardFace;
        Sprite normalReward;
        Outline readyOutline;

        void Awake()=>EnsureButtons();

        void EnsureButtons()
        {
            if(rewardButton!=null)return;
            inspectGuard=inspect.gameObject.AddComponent<CollectionClaimGuard>();
            inspect.onClick.AddListener(()=>{if(Data!=null&&inspectGuard.Consume())Inspect?.Invoke(Data.Definition.Id);});
            rowFace=GetComponent<Image>();
            readyOutline=rowFace.gameObject.AddComponent<Outline>();
            readyOutline.effectColor=new Color32(209,148,48,255);
            readyOutline.effectDistance=new Vector2(3,-3);
            rewardFace=rewardPanel.GetComponent<Image>();
            normalReward=rewardFace.sprite;
            rewardButton=rewardPanel.gameObject.AddComponent<Button>();
            rewardButton.targetGraphic=rewardFace;
            rewardButton.transition=Selectable.Transition.None;
            rewardGuard=rewardPanel.gameObject.AddComponent<CollectionClaimGuard>();
            rewardButton.onClick.AddListener(()=>{
                if(Data!=null&&Data.Available>0&&rewardGuard.Consume())Claim?.Invoke(Data.Definition.Id,Data.Claimed+1);
            });
            rewardPanel.SetAsLastSibling();
        }

        public void Bind(CollectionsCatalog catalog,CollectionData data)
        {
            EnsureButtons();
            Data=data;baseHeight=catalog.rowHeight;var d=data.Definition;
            inspectGuard.Bind(d.Id);
            rewardGuard.Bind(d.Id+":"+(data.Claimed+1));
            bool ready=data.Available>0;
            rewardButton.interactable=ready;
            rewardFace.raycastTarget=ready;
            rewardFace.sprite=ready?catalog.ClaimButton:normalReward;
            readyOutline.enabled=ready;
            rowFace.color=ready?new Color32(255,233,165,255):Color.white;
            title.text=GameLocalization.Text(d.Id);icon.sprite=catalog.DisplayIcon(d.Id);
            icon.color=d.Unique&&data.Earned==0?new Color(.38f,.38f,.38f):Color.white;
            state.text=CollectionsPanelPresenter.ShortSource(d);
            if(!data.SourceImplemented)state.text=CollectionsPanelPresenter.T("source.unavailable");
            check.gameObject.SetActive(data.Complete);
            int tier=data.Available>0?data.Claimed+1:Math.Min(data.Earned+1,d.Thresholds.Count);
            long threshold=d.Thresholds[tier-1];
            bar.gameObject.SetActive(!d.Unique&&!data.Complete);
            bar.Set((float)Math.Min(1,(double)data.Counter/threshold),data.Available>0?catalog.progressGreen:catalog.progressBlue);
            progress.text=Math.Min(data.Counter,threshold).ToString("N0",UiNumber.Culture(GameLocalization.Language))+" / "+threshold.ToString("N0",UiNumber.Culture(GameLocalization.Language));
            if(data.Complete)state.text+=" · "+CollectionsPanelPresenter.T("claimed.short");
            rewardTitle.text=CollectionsPanelPresenter.T(data.Complete?"claimed.short":ready?"ready":d.Unique?"reward.short":"next");
            reward.text=data.Complete?CollectionsPanelPresenter.TrackValue(data):CollectionsPanelPresenter.RewardValue(d,tier);
            rewardIcon.sprite=catalog.BonusIcon(d.Rewards[tier-1].Bonus);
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
