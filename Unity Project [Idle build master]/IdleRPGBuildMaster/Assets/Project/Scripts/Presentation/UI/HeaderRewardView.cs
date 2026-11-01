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
        public Sprite clock,crystal;
        public TMP_Text label;
        IRewardsScreenPort port;HeroScreenView view;HeroScreenCatalog catalog;Func<bool> allowed;
        public static int ClaimKind(AccountRewards r)=>r.LoginEligible&&!r.LoginClaimed?1:r.ActiveCompleted&&!r.ActiveClaimed?2:0;
        public static bool Done(AccountRewards r)=>r.LoginClaimed&&r.ActiveClaimed;
        public static string Countdown(long ticks)
        {long seconds=Math.Max(0,AccountRewards.RequiredTicks-Math.Max(0,ticks)+TimeSpan.TicksPerSecond-1)/TimeSpan.TicksPerSecond;return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");}
        static string T(string ru,string en)=>GameLocalization.Language=="ru"?ru:en;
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
            return new InformationContent(T("Ежедневные награды","Daily rewards"),body,crystal);
        }
        void Update()=>Refresh();
        public void Refresh()
        {
            if(port==null)return;var r=port.ReadRewards();bool ready=ClaimKind(r)!=0,done=Done(r);
            icon.rectTransform.localScale=Vector3.one*.8f;icon.gameObject.SetActive(!done);icon.sprite=ready?crystal:clock;
            label.gameObject.SetActive(!ready);label.text=done?"✓":Countdown((port as IRewardsProgressPort)?.DisplayActiveTicks??r.ActiveTicks);
            label.fontSizeMax=done?72:40;
            label.color=done?new Color(.08f,.48f,.12f):catalog.ink;
            label.rectTransform.anchorMin=done?Vector2.zero:new Vector2(0,.05f);label.rectTransform.anchorMax=done?Vector2.one:new Vector2(1,.36f);
            icon.rectTransform.anchorMin=ready?new Vector2(.18f,.18f):new Vector2(.32f,.40f);icon.rectTransform.anchorMax=ready?new Vector2(.82f,.82f):new Vector2(.68f,.88f);
        }
    }
}
