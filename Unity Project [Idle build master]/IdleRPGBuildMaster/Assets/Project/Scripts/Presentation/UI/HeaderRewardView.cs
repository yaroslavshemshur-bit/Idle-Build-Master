using System;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public interface IRewardsProgressPort {long DisplayActiveTicks {get;}}
    public sealed class HeaderRewardView:MonoBehaviour
    {
        public Button button;
        public Image icon;
        public Graphic completionIcon;
        public Sprite clock,crystal;
        public TMP_Text label;
        IRewardsScreenPort port;HeroScreenView view;HeroScreenCatalog catalog;Func<bool> allowed;
        public static int ClaimKind(AccountRewards r)=>!r.LoginClaimed?1:!r.ActiveClaimed?2:0;
        public static bool Done(AccountRewards r)=>r.LoginClaimed&&r.ActiveClaimed;
        public static string Countdown(long ticks)
        {long seconds=Math.Max(0,AccountRewards.RequiredTicks-Math.Max(0,ticks)+TimeSpan.TicksPerSecond-1)/TimeSpan.TicksPerSecond;return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");}
        static string T(string ru,string en)=>GameLocalization.LegacyText(ru,en);
        public void Bind(HeroScreenView owner,HeroScreenCatalog skin,IRewardsScreenPort source,Func<bool> canOpen)
        {view=owner;catalog=skin;port=source;allowed=canOpen;button.onClick.RemoveListener(Click);button.onClick.AddListener(Click);Refresh();}
        public void Click()
        {
            if(port==null||allowed!=null&&!allowed())return;
            view.GetComponent<ShopPanel>()?.OpenStore();
            if(!port.RewardsBusy&&!string.IsNullOrEmpty(port.RewardsError))port.CheckRewardTime();
        }
        public InformationContent Information()
        {
            return new InformationContent(GameLocalization.Text("daily.title"),GameLocalization.Text("daily.utc"),crystal);
        }
        public void EnsureCompletionIcon()
        {
            if(!(completionIcon is RewardCompletionCheck))
            {
                if(completionIcon!=null)
                {
                    completionIcon.gameObject.SetActive(false);
                    if(UnityEngine.Application.isPlaying)Destroy(completionIcon.gameObject);else DestroyImmediate(completionIcon.gameObject);
                }
                completionIcon=new GameObject("CompletionCheck",typeof(RectTransform),typeof(RewardCompletionCheck)).GetComponent<RewardCompletionCheck>();
                completionIcon.transform.SetParent(icon.transform.parent,false);
            }
            completionIcon.color=new Color(.35f,.86f,.12f);completionIcon.raycastTarget=false;
            completionIcon.rectTransform.anchorMin=new Vector2(.24f,.20f);completionIcon.rectTransform.anchorMax=new Vector2(.86f,.82f);
            completionIcon.rectTransform.offsetMin=completionIcon.rectTransform.offsetMax=Vector2.zero;
            completionIcon.gameObject.SetActive(false);
        }
        void Update()=>Refresh();
        public void Refresh()
        {
            if(port==null)return;var r=port.ReadRewards();bool ready=ClaimKind(r)!=0,done=Done(r);
            if(!(completionIcon is RewardCompletionCheck))EnsureCompletionIcon();
            completionIcon.gameObject.SetActive(done);
            icon.rectTransform.localScale=Vector3.one*.8f;icon.gameObject.SetActive(true);icon.sprite=crystal;
            label.gameObject.SetActive(false);label.text=done?"":Countdown((port as IRewardsProgressPort)?.DisplayActiveTicks??r.ActiveTicks);
            label.fontSizeMax=done?72:40;
            label.color=done?new Color(.08f,.48f,.12f):catalog.ink;
            label.rectTransform.anchorMin=done?Vector2.zero:new Vector2(.06f,.14f);label.rectTransform.anchorMax=done?Vector2.one:new Vector2(.94f,.45f);
            label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
            label.alignment=TextAlignmentOptions.Center;
            icon.rectTransform.anchorMin=ready||done?new Vector2(.18f,.18f):new Vector2(.32f,.45f);icon.rectTransform.anchorMax=ready||done?new Vector2(.82f,.82f):new Vector2(.68f,.88f);
        }
    }
}
