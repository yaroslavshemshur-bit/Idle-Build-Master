using System;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    internal static class RewardNotification
    {
        public static void Set(Transform parent,string name,bool visible,float diameter)
        {
            if(parent==null)return;
            var badge=parent.Find(name) as RectTransform;
            if(badge==null)
            {
                if(!visible)return;
                badge=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
                badge.SetParent(parent,false);
                badge.anchorMin=badge.anchorMax=badge.pivot=Vector2.one;
                badge.anchoredPosition=new Vector2(-3,-3);
                badge.sizeDelta=new Vector2(diameter,diameter);
                var circle=badge.gameObject.AddComponent<UiRoundedPanel>();
                circle.radius=diameter/2;
                circle.color=new Color(.95f,.12f,.14f);
                circle.raycastTarget=false;
            }
            badge.gameObject.SetActive(visible);
        }
    }

    public interface IRewardsProgressPort {long DisplayActiveTicks {get;}}
    public sealed class HeaderRewardView:MonoBehaviour
    {
        public Button button;
        public Image icon;
        public Graphic completionIcon;
        public Sprite clock,crystal,activityIcon;
        float nextRefresh;
        public TMP_Text label;
        IRewardsScreenPort port;HeroScreenView view;HeroScreenCatalog catalog;Func<bool> allowed;
        public static int ClaimKind(AccountRewards r)=>r.ActiveCompleted&&!r.ActivityRewardClaimed?3:0;
        public static bool Done(AccountRewards r)=>r.ActivityRewardClaimed;
        public static string Countdown(long ticks)
        {long seconds=Math.Max(0,AccountRewards.RequiredTicks-Math.Max(0,ticks)+TimeSpan.TicksPerSecond-1)/TimeSpan.TicksPerSecond;return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");}
        static string T(string ru,string en)=>GameLocalization.LegacyText(ru,en);
        public void Bind(HeroScreenView owner,HeroScreenCatalog skin,IRewardsScreenPort source,Func<bool> canOpen)
        {view=owner;catalog=skin;port=source;allowed=canOpen;button.onClick.RemoveListener(Click);button.onClick.AddListener(Click);Refresh();}
        public void Click()
        {
            if(port==null||allowed!=null&&!allowed())return;
            int kind=ClaimKind(port.ReadRewards());
            if(kind!=0&&!port.RewardsBusy&&string.IsNullOrEmpty(port.RewardsError)){port.ClaimDaily(kind);return;}
            InformationPopup.Ensure(view,catalog).Show("daily:header",Information);
            if(!port.RewardsBusy&&!string.IsNullOrEmpty(port.RewardsError))port.CheckRewardTime();
        }
        public InformationContent Information()
        {
            var r=port.ReadRewards();string body;
            if(Done(r))body=T("Награды на сегодня получены. Возвращайтесь завтра!","Today's rewards have been collected. Come back tomorrow!");
            else if(!string.IsNullOrEmpty(port.RewardsError))body=T("Не удалось проверить награду. Проверьте подключение к интернету и попробуйте ещё раз.","We couldn't check your reward. Check your internet connection and try again.");
            else body=T("Заходите каждый день и проводите в игре 15 минут, чтобы получать кристаллы. Время считается, пока игра открыта и активна.\n\nДо награды: ","Visit every day and spend 15 minutes in the game to earn crystals. Time counts while the game is open and active.\n\nTime remaining: ")+Countdown((port as IRewardsProgressPort)?.DisplayActiveTicks??r.ActiveTicks);
            return new InformationContent(T("Ежедневные награды","Daily rewards")+" • 15 ♦",body,crystal);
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
        void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .2f;
            Refresh();
        }
        public void Refresh()
        {
            if(port==null)return;var r=port.ReadRewards();bool ready=ClaimKind(r)!=0,done=Done(r);
            RewardNotification.Set(button.transform,"OnlineRewardNotification",ready&&!port.RewardsBusy&&string.IsNullOrEmpty(port.RewardsError),22);
            if(!(completionIcon is RewardCompletionCheck))EnsureCompletionIcon();
            completionIcon.gameObject.SetActive(done);
            if (activityIcon)
            {
                bool showTime = !ready && !done;
                icon.sprite = showTime ? activityIcon : crystal;
                icon.gameObject.SetActive(true);
                icon.rectTransform.localScale = Vector3.one;
                icon.rectTransform.anchorMin = showTime ? new Vector2(.18f,.39f) : new Vector2(.20f,.20f);
                icon.rectTransform.anchorMax = showTime ? new Vector2(.82f,.93f) : new Vector2(.80f,.80f);
                label.gameObject.SetActive(showTime);
                if (showTime)
                {
                    var countdown = Countdown((port as IRewardsProgressPort)?.DisplayActiveTicks ?? r.ActiveTicks);
                    if (label.text != countdown) label.text = countdown;
                }
                return;
            }
            icon.rectTransform.localScale=Vector3.one*.8f;icon.gameObject.SetActive(true);icon.sprite=ready||done?crystal:clock;
            label.gameObject.SetActive(!ready&&!done);label.text=done?"":Countdown((port as IRewardsProgressPort)?.DisplayActiveTicks??r.ActiveTicks);
            label.fontSizeMax=done?72:40;
            label.color=done?new Color(.08f,.48f,.12f):catalog.ink;
            label.rectTransform.anchorMin=done?Vector2.zero:new Vector2(.06f,.14f);label.rectTransform.anchorMax=done?Vector2.one:new Vector2(.94f,.45f);
            label.rectTransform.offsetMin=label.rectTransform.offsetMax=Vector2.zero;
            label.alignment=TextAlignmentOptions.Center;
            icon.rectTransform.anchorMin=ready||done?new Vector2(.18f,.18f):new Vector2(.32f,.45f);icon.rectTransform.anchorMax=ready||done?new Vector2(.82f,.82f):new Vector2(.68f,.88f);
        }
    }
}
