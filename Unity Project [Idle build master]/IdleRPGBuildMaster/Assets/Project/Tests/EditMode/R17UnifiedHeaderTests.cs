using System;
using System.Linq;
using IBM.Application;
using IBM.Presentation;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Tests.EditMode
{
    public sealed class R17UnifiedHeaderTests
    {
        sealed class Port:IRewardsScreenPort,IRewardsProgressPort
        {
            public AccountRewards rewards=new AccountRewards();public int claim;public bool busy;
            public AccountRewards ReadRewards()=>rewards;
            public string RewardsError=>null;public bool RewardsBusy=>busy;
            public long DisplayActiveTicks=>rewards.ActiveTicks;
            public void ClaimDaily(int kind){claim=kind;busy=true;}
            public void CheckRewardTime(){}
        }
        [TestCase(1206,2340)][TestCase(1080,1800)][TestCase(1206,2622)][TestCase(1080,1680)]
        public void AuthoredControlsStaySquareAndAutoTouchesNativeWindow(int w,int h)
        {
            var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            try
            {
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)root.transform).sizeDelta=new Vector2(w,h);
                var v=root.GetComponentInChildren<HeroScreenView>(true);var layout=v.GetComponent<UnifiedCombatHeaderLayout>();Assert.That(layout,Is.Not.Null);
                var shell=(RectTransform)v.transform;LowerWindowLayout.Bounds((RectTransform)shell.parent,0,0,1,1);Canvas.ForceUpdateCanvases();layout.Apply();LowerWindowLayout.Apply(v);Canvas.ForceUpdateCanvases();
                foreach(var r in new[]{layout.settings,layout.collections,layout.reward})Assert.That(r.rect.width,Is.EqualTo(r.rect.height).Within(.01));
                Assert.That(layout.plaque.anchoredPosition.y,Is.EqualTo(layout.settings.anchoredPosition.y).Within(.01));
                Assert.That(layout.auto.rect.width,Is.GreaterThan(layout.auto.rect.height*2));
                float panelTop=(1-LowerWindowLayout.Top)*shell.rect.height-v.panel.offsetMax.y;
                Assert.That(-layout.auto.anchoredPosition.y+layout.auto.rect.height-panelTop,Is.EqualTo(2*shell.rect.width/1206).Within(.01));
                Assert.That(v.worldButton.gameObject.activeSelf,Is.False);Assert.That(v.stageButton.gameObject.activeSelf,Is.False);
                Assert.That(v.stage.transform.parent,Is.EqualTo(v.locationButton.transform));Assert.That(v.expButton.transform.parent.name,Is.EqualTo("PurchasePanel"));
                Assert.That(v.autoPushButton.transform.parent,Is.EqualTo(v.transform));
                Assert.That(v.autoPushButton.transform.GetSiblingIndex(),Is.GreaterThan(v.panel.GetSiblingIndex()));
                v.stage.text="\u042d\u0442\u0430\u043f 3-2";v.stage.ForceMeshUpdate(true,true);Assert.That(v.stage.textInfo.characterCount,Is.GreaterThan(0));
                Assert.That(v.stage.textInfo.characterInfo.Count(c=>c.isVisible),Is.GreaterThanOrEqualTo(7));
                Assert.That(v.autoPush.gameObject.activeSelf,Is.True);Assert.That(v.autoPushState.gameObject.activeSelf,Is.True);
                foreach(var text in new[]{v.autoPush,v.autoPushState}){text.ForceMeshUpdate(true,true);Assert.That(text.textInfo.characterInfo.Count(c=>c.isVisible),Is.GreaterThanOrEqualTo(2));}
                Assert.That(v.panel.localScale,Is.EqualTo(Vector3.one));
                Assert.That(v.GetComponentsInChildren<UnityEngine.UI.Button>(true).Count(b=>b.name=="TopCollections"&&b.gameObject.activeSelf),Is.EqualTo(1));
                Assert.That(layout.settings.rect.width,Is.EqualTo(.8f*Mathf.Min(shell.rect.width*.155f,(shell.rect.height*.218f-42*shell.rect.width/1206)/3)).Within(.01));
                Assert.That(layout.plaque.rect.width/shell.rect.width,Is.EqualTo(.60f).Within(.001));
                Assert.That(v.location.fontSizeMax,Is.GreaterThanOrEqualTo(64));Assert.That(v.stage.fontSize,Is.GreaterThanOrEqualTo(44));
                Assert.That(v.multiplier.fontSizeMin,Is.GreaterThanOrEqualTo(40));
                Assert.That(layout.auto.Find("PanelSeam").gameObject.activeSelf,Is.False);
                Assert.That(layout.auto.GetComponent<UnityEngine.UI.Image>().color.a,Is.Zero);
                Assert.That(layout.settings.Find("R17Icon").localScale.x,Is.EqualTo(.8f));
                Assert.That(layout.collections.Find("R17Icon").localScale.x,Is.EqualTo(.8f));
                Assert.That(v.GetComponent<HeaderRewardView>().icon.rectTransform.localScale.x,Is.EqualTo(.8f));
                var background=v.panel.GetComponent<UnityEngine.UI.Image>();Assert.That(background.overrideSprite.name,Is.EqualTo(IntegratedPanelMesh.SpriteName));
                using(var mesh=new UnityEngine.UI.VertexHelper())
                {
                    background.GetType().GetMethod("OnPopulateMesh",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,new[]{typeof(UnityEngine.UI.VertexHelper)},null).Invoke(background,new object[]{mesh});
                    v.panel.GetComponent<IntegratedPanelMesh>().ModifyMesh(mesh);
                    float top=float.MinValue;var vertex=new UnityEngine.UIVertex();for(int i=0;i<mesh.currentVertCount;i++){mesh.PopulateUIVertex(ref vertex,i);top=Mathf.Max(top,vertex.position.y);}
                    Assert.That(top,Is.EqualTo(background.GetPixelAdjustedRect().yMax+65/(background.pixelsPerUnit*background.pixelsPerUnitMultiplier)).Within(.01));
                }
                v.combatHeader.Refresh(10,3,true);foreach(var dot in v.combatHeader.dotsRoot.GetComponentsInChildren<UnityEngine.UI.Image>())Assert.That(dot.rectTransform.rect.width,Is.GreaterThan(30));
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test] public void HeaderClaimsActivityOnlyAndCheckmarkUsesConfirmedRights()
        {
            var r=new AccountRewards{LoginEligible=true};Assert.That(HeaderRewardView.ClaimKind(r),Is.Zero);
            r.LoginClaimed=true;Assert.That(HeaderRewardView.ClaimKind(r),Is.Zero);Assert.That(HeaderRewardView.Done(r),Is.False);
            r.ActiveTicks=AccountRewards.RequiredTicks;Assert.That(HeaderRewardView.ClaimKind(r),Is.Zero,"Timer reaching zero alone is not claim authority");
            r.ActiveCompleted=true;Assert.That(HeaderRewardView.ClaimKind(r),Is.EqualTo(3));
            r.ActiveClaimed=true;Assert.That(HeaderRewardView.Done(r),Is.False,"Shop advertisement does not claim activity");r.ActivityRewardClaimed=true;Assert.That(HeaderRewardView.Done(r),Is.True);Assert.That(HeaderRewardView.ClaimKind(r),Is.Zero);
            r=new AccountRewards{LoginEligible=true};Assert.That(HeaderRewardView.Done(r),Is.False);Assert.That(HeaderRewardView.ClaimKind(r),Is.Zero);
        }
        [TestCase(0,"15:00")][TestCase(1,"15:00")][TestCase(10000000,"14:59")][TestCase(8999999999,"00:01")][TestCase(9000000000,"00:00")]
        public void CountdownRoundsUp(long ticks,string text)=>Assert.That(HeaderRewardView.Countdown(ticks),Is.EqualTo(text));
        [Test] public void DailyRewardResetCountdownRoundsUpAndRestartsAtUtcMidnight()
        {
            long midnight=new DateTime(2026,11,8,0,0,0,DateTimeKind.Utc).Ticks;
            Assert.That(RewardsRuntime.DailyResetSeconds(midnight-1),Is.EqualTo(1));
            Assert.That(RewardsRuntime.DailyResetSeconds(midnight),Is.EqualTo(86400));
            Assert.That(RewardsRuntime.DailyResetSeconds(midnight+TimeSpan.TicksPerSecond),Is.EqualTo(86399));
        }
        [Test] public void DisplayInterpolationCannotCrossDayOrAwardExtraTime()
        {
            long from=new DateTime(2026,11,1,12,0,0,DateTimeKind.Utc).Ticks;string day=AccountRewards.Day(from);
            Assert.That(RewardsRuntime.DisplayTicks(0,day,from,from+12*TimeSpan.TicksPerSecond),Is.EqualTo(12*TimeSpan.TicksPerSecond));
            Assert.That(RewardsRuntime.DisplayTicks(100,day,from,from-1),Is.EqualTo(100));
            Assert.That(RewardsRuntime.DisplayTicks(100,day,from,from+TimeSpan.TicksPerDay),Is.EqualTo(100));
            Assert.That(RewardsRuntime.DisplayTicks(AccountRewards.RequiredTicks-1,day,from,from+100),Is.EqualTo(AccountRewards.RequiredTicks));
        }
        [Test] public void HeaderUsesExistingPopupAndDoesNotRepeatBusyClaim()
        {
            var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            try
            {
                var v=root.GetComponentInChildren<HeroScreenView>(true);var p=root.GetComponentInChildren<HeroScreenPresenter>(true);var header=v.GetComponent<HeaderRewardView>();var port=new Port();header.Bind(v,p.catalog,port,()=>true);
                header.Click();Assert.That(v.dialog.GetComponent<InformationPopup>(),Is.Not.Null);Assert.That(port.claim,Is.Zero);
                port.rewards.LoginEligible=true;header.Click();Assert.That(port.claim,Is.Zero);
                port.rewards.ActiveCompleted=true;header.Refresh();
                var badge=header.button.transform.Find("OnlineRewardNotification");
                Assert.That(badge.gameObject.activeSelf,Is.True);
                Assert.That(badge.GetComponent<Graphic>().raycastTarget,Is.False);
                header.Click();Assert.That(port.claim,Is.EqualTo(3));port.claim=0;header.Click();Assert.That(port.claim,Is.Zero);
                port.rewards.LoginClaimed=port.rewards.ActiveClaimed=port.rewards.ActivityRewardClaimed=true;header.Refresh();Assert.That(header.label.gameObject.activeSelf,Is.False);Assert.That(header.icon.gameObject.activeSelf,Is.True);
                Assert.That(header.icon.sprite,Is.EqualTo(header.crystal));Assert.That(header.completionIcon.gameObject.activeSelf,Is.True);
                Assert.That(badge.gameObject.activeSelf,Is.False);
                Assert.That(header.completionIcon,Is.TypeOf<RewardCompletionCheck>());Assert.That(header.completionIcon.color.g,Is.GreaterThan(header.completionIcon.color.r));Assert.That(header.completionIcon.raycastTarget,Is.False);
                header.Bind(v,p.catalog,port,()=>true);Assert.That(header.button.transform.GetComponentsInChildren<RewardCompletionCheck>(true).Count(i=>i.name=="CompletionCheck"),Is.EqualTo(1));
                port.rewards=new AccountRewards();header.Refresh();Assert.That(header.completionIcon.gameObject.activeSelf,Is.False);Assert.That(header.label.gameObject.activeSelf,Is.True);
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
