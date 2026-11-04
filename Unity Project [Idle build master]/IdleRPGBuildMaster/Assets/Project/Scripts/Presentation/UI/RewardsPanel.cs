using System;
using System.Globalization;
using System.Text;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public interface IRewardsScreenPort
    {AccountRewards ReadRewards();string RewardsError {get;}bool RewardsBusy {get;}void ClaimDaily(int kind);void CheckRewardTime();}
    public sealed class RewardsPanel:MonoBehaviour
    {
        HeroScreenView view;HeroScreenCatalog catalog;IRewardsScreenPort port;
        RectTransform overlay,card;TMP_Text heading,body,openLabel,dailyLabel,achievementsLabel,retryLabel;
        readonly Button[] claims=new Button[2];readonly TMP_Text[] claimLabels=new TMP_Text[2];
        Button retry;bool achievements;
        static string T(string ru,string en)=>GameLocalization.LegacyText(ru,en);
        static RectTransform Node(string name,Transform parent)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);return r;}
        static void Place(RectTransform r,float x,float y,float w,float h)
        {r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
        static void Fill(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        TMP_Text Text(Transform parent,int size)
        {var t=Node("Label",parent).gameObject.AddComponent<TextMeshProUGUI>();t.font=catalog.bodyFont??catalog.font;t.fontSize=size;t.color=catalog.ink;t.raycastTarget=false;Fill(t.rectTransform);return t;}
        Button Button(Transform parent,string skin,Action action,out TMP_Text label)
        {var r=Node("RewardsButton",parent);var im=r.gameObject.AddComponent<Image>();im.sprite=Resources.Load<Sprite>("InfoPopup/"+skin);im.type=Image.Type.Sliced;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=im;b.onClick.AddListener(()=>action());label=Text(r,36);label.alignment=TextAlignmentOptions.Center;return b;}
        public static RewardsPanel Ensure(HeroScreenView view,HeroScreenCatalog catalog)
        {var p=view.GetComponent<RewardsPanel>();if(p==null){p=view.gameObject.AddComponent<RewardsPanel>();p.Build(view,catalog);}return p;}
        public void Bind(IRewardsScreenPort source){port=source;}
        public void Open(){overlay.gameObject.SetActive(true);overlay.SetAsLastSibling();Refresh();}
        void Build(HeroScreenView owner,HeroScreenCatalog skin)
        {
            view=owner;catalog=skin;
            // Use an ordinary scroll-content row; the header's right side already owns both wallets.
            var open=Button(view.panel.Find("Viewport/Content"),"button_gold",()=>{if(port!=null){overlay.gameObject.SetActive(true);overlay.SetAsLastSibling();Refresh();}},out openLabel);
            open.gameObject.name="OpenRewards";open.gameObject.AddComponent<LayoutElement>().preferredHeight=80;open.transform.SetAsFirstSibling();
            if(view.GetComponent<UnifiedCombatHeaderLayout>()!=null)open.gameObject.SetActive(false);
            overlay=Node("RewardsOverlay",view.dialog.transform.parent);Fill(overlay);var shade=overlay.gameObject.AddComponent<Image>();shade.color=new Color(0,0,0,.65f);
            CanvasDimmer.Ensure(shade);
            card=Node("RewardsCard",overlay);card.anchorMin=new Vector2(.05f,.15f);card.anchorMax=new Vector2(.95f,.85f);card.offsetMin=card.offsetMax=Vector2.zero;
            var bg=card.gameObject.AddComponent<Image>();bg.sprite=Resources.Load<Sprite>("InfoPopup/panel_cream");bg.type=Image.Type.Sliced;
            heading=Text(card,48);Place(heading.rectTransform,35,25,750,75);
            var close=Button(card,"button_close",()=>overlay.gameObject.SetActive(false),out var closeText);closeText.text="";
            var cr=(RectTransform)close.transform;cr.anchorMin=cr.anchorMax=new Vector2(1,1);cr.pivot=new Vector2(1,1);cr.anchoredPosition=new Vector2(-25,-25);cr.sizeDelta=new Vector2(70,70);
            var daily=Button(card,"button_gold",()=>{achievements=false;Refresh();},out dailyLabel);Place((RectTransform)daily.transform,35,115,440,80);
            var achievement=Button(card,"button_gold",()=>{achievements=true;Refresh();},out achievementsLabel);Place((RectTransform)achievement.transform,490,115,440,80);
            var viewport=Node("RewardsViewport",card);viewport.anchorMin=new Vector2(0,0);viewport.anchorMax=new Vector2(1,1);viewport.offsetMin=new Vector2(35,350);viewport.offsetMax=new Vector2(-35,-220);
            viewport.gameObject.AddComponent<RectMask2D>();var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;
            var content=Node("Content",viewport);content.anchorMin=new Vector2(0,1);content.anchorMax=new Vector2(1,1);content.pivot=new Vector2(.5f,1);content.sizeDelta=new Vector2(0,1000);
            body=Text(content,36);body.alignment=TextAlignmentOptions.TopLeft;
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
            for(int i=0;i<2;i++){int kind=i+1;claims[i]=Button(card,"button_gold",()=>port?.ClaimDaily(kind),out claimLabels[i]);var r=(RectTransform)claims[i].transform;r.anchorMin=r.anchorMax=new Vector2(.5f,0);r.pivot=new Vector2(.5f,0);r.anchoredPosition=new Vector2(0,220-i*95);r.sizeDelta=new Vector2(760,80);}
            retry=Button(card,"button_gold",()=>port?.CheckRewardTime(),out retryLabel);var rr=(RectTransform)retry.transform;rr.anchorMin=rr.anchorMax=new Vector2(.5f,0);rr.pivot=new Vector2(.5f,0);rr.anchoredPosition=new Vector2(0,25);rr.sizeDelta=new Vector2(760,80);
            overlay.gameObject.SetActive(false);
        }
        void Update(){openLabel.text=T("Награды","Rewards");if(overlay.gameObject.activeSelf)Refresh();}
        void OnDestroy(){if(overlay!=null){if(UnityEngine.Application.isPlaying)Destroy(overlay.gameObject);else DestroyImmediate(overlay.gameObject);}}
        void Refresh()
        {
            if(port==null)return;var r=port.ReadRewards();
            heading.text=T("Награды","Rewards")+" • "+r.Balance.ToString(CultureInfo.InvariantCulture)+" ♦";
            dailyLabel.text=T("Ежедневные","Daily");achievementsLabel.text=T("Достижения","Achievements");retryLabel.text=port.RewardsBusy?T("Проверяем время…","Checking time…"):T("Проверить время","Check time");retry.interactable=!port.RewardsBusy;
            var text=new StringBuilder();
            if(achievements)
            {
                Line(text,T("Положительные ресеты","Positive resets"),r.PositiveResets,r.PaidResets,AccountRewards.StandardThresholds,AccountRewards.StandardAmounts);
                Line(text,T("Забеги с победой над боссом","Runs with a boss victory"),r.BossRuns,r.PaidBosses,AccountRewards.StandardThresholds,AccountRewards.StandardAmounts);
                Line(text,T("Активные дни","Active days"),r.ActiveDays,r.PaidDays,AccountRewards.DayThresholds,AccountRewards.DayAmounts);
                Line(text,T("Полученные уровни коллекций","Claimed collection tiers"),r.CollectionTiers,r.PaidCollections,AccountRewards.CollectionThresholds,AccountRewards.StandardAmounts);
            }
            else
            {
                long seconds=r.ActiveTicks/TimeSpan.TicksPerSecond;
                text.AppendLine(T("День UTC: ","UTC day: ")+(r.Period??"—"));
                text.AppendLine(T("Активный вход: 5 ♦","Active login: 5 ♦"));
                text.AppendLine(T("Активность: ","Activity: ")+(seconds/60)+":"+(seconds%60).ToString("D2")+" / 15:00 • 15 ♦");
                text.AppendLine(T("Награды и незавершённые минуты истекают в 00:00 UTC.","Rewards and incomplete minutes expire at 00:00 UTC."));
                text.AppendLine(ErrorText(port.RewardsError));
            }
            body.text=text.ToString();body.rectTransform.parent.GetComponent<RectTransform>().SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Math.Max(650,body.preferredHeight+20));
            for(int i=0;i<2;i++){bool claimed=i==0?r.LoginClaimed:r.ActiveClaimed,eligible=i==0?r.LoginEligible:r.ActiveCompleted;claims[i].gameObject.SetActive(!achievements);claimLabels[i].text=claimed?T("Получено","Claimed"):(eligible?T("Забрать","Claim"):T("Недоступно","Unavailable"))+" • "+(i==0?5:15)+" ♦";claims[i].interactable=eligible&&!claimed&&!port.RewardsBusy;}
            retry.gameObject.SetActive(!achievements);
        }
        static void Line(StringBuilder b,string name,long count,long paid,long[] thresholds,long[] amounts)
        {b.AppendLine(name+": "+count);for(int i=0;i<thresholds.Length;i++)b.Append(thresholds[i]+" → "+amounts[i]+" ♦"+(paid>=thresholds[i]?" ✓":"")+"   ");b.AppendLine();b.AppendLine();}
        static string ErrorText(string error)
        {
            if(string.IsNullOrEmpty(error))return T("Для получения проверяется время через интернет.","Claiming verifies time online.");
            if(error=="SaveUnavailable")return T("Ошибка сохранения. Повторите проверку; незаписанные минуты могут быть потеряны.","Save failed. Retry; unsaved minutes may be lost.");
            if(error=="NetworkRequired")return T("Для получения ежедневной награды подключитесь к интернету.","Connect to the internet to claim daily rewards.");
            if(error=="TimeServiceUnavailable"||error=="TimeEndpointUnavailable")return T("Сервис времени недоступен. Повторите проверку позже.","Time service unavailable. Try again later.");
            return T("Ошибка проверки времени. Повторите проверку.","Time verification failed. Retry.");
        }
    }
}
