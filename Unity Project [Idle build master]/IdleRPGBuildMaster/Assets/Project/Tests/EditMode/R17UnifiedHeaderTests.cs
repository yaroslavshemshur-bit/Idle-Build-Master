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
        [TestCase(1080,1920,0)][TestCase(1080,2160,0)][TestCase(1080,2340,0)]
        [TestCase(1080,2400,0)][TestCase(1050,2160,124)]
        public void AuthoredControlsClearSideColumnsAndAutoTouchesNativeWindow(int w,int h,int topInset)
        {
            var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            try
            {
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)root.transform).sizeDelta=new Vector2(w,h);
                var v=root.GetComponentInChildren<HeroScreenView>(true);var layout=v.GetComponent<UnifiedCombatHeaderLayout>();Assert.That(layout,Is.Not.Null);
                var shell=(RectTransform)v.transform;LowerWindowLayout.Bounds((RectTransform)shell.parent,0,0,1,1);Canvas.ForceUpdateCanvases();layout.Apply();LowerWindowLayout.Apply(v);Canvas.ForceUpdateCanvases();
                if (topInset > 0)
                {
                    var safeArea = (RectTransform)shell.parent;
                    safeArea.offsetMax = new Vector2(0, -topInset);
                    Canvas.ForceUpdateCanvases();
                    layout.Apply();
                }
                foreach (var r in new[] { layout.settings, layout.collections, layout.wardrobe, layout.pets, layout.reward, layout.chest })
                {
                    Assert.That(r.rect.width, Is.EqualTo(layout.settings.rect.width).Within(.01));
                    Assert.That(r.rect.height / r.rect.width, Is.EqualTo(325f / 414f).Within(.001));
                    Assert.That(-r.anchoredPosition.y + r.rect.height, Is.LessThan(shell.rect.height * .27f));
                }
                Assert.That(layout.plaque.anchoredPosition.x + layout.plaque.rect.width / 2,
                    Is.EqualTo(shell.rect.width / 2).Within(.01));
                Assert.That(layout.season.anchoredPosition.x + layout.season.rect.width, Is.LessThan(layout.plaque.anchoredPosition.x));
                Assert.That(layout.plaque.anchoredPosition.x + layout.plaque.rect.width, Is.LessThan(layout.settings.anchoredPosition.x));
                Assert.That(layout.pets.GetComponent<Button>().interactable, Is.False);
                float heroHealthLine = (1 - LowerWindowLayout.Top) * shell.rect.height - .51f * shell.rect.width;
                Assert.That(-layout.chest.anchoredPosition.y + layout.chest.rect.height, Is.LessThan(heroHealthLine));
                var timer = v.GetComponent<HeaderRewardView>().label;
                timer.text = "14:59";
                timer.ForceMeshUpdate(true, true);
                Assert.That(timer.textInfo.characterInfo.Count(c => c.isVisible), Is.EqualTo(5));
                Assert.That(layout.auto.rect.width,Is.GreaterThan(layout.auto.rect.height*2));
                float panelTop=(1-LowerWindowLayout.Top)*shell.rect.height-v.panel.offsetMax.y;
                Assert.That(-layout.auto.anchoredPosition.y+layout.auto.rect.height-panelTop,Is.EqualTo(2*shell.rect.width/1206).Within(.01));
                Assert.That(v.worldButton.gameObject.activeSelf,Is.False);Assert.That(v.stageButton.gameObject.activeSelf,Is.False);
                Assert.That(v.stage.transform.parent,Is.EqualTo(v.combatHeader.stageProgress.transform));Assert.That(v.expButton.transform.parent.name,Is.EqualTo("PurchasePanel"));
                Assert.That(v.autoPushButton.transform.parent,Is.EqualTo(v.transform));
                Assert.That(v.autoPushButton.transform.GetSiblingIndex(),Is.GreaterThan(v.panel.GetSiblingIndex()));
                v.stage.text="\u042d\u0442\u0430\u043f 3-2";v.stage.ForceMeshUpdate(true,true);Assert.That(v.stage.textInfo.characterCount,Is.GreaterThan(0));
                Assert.That(v.stage.textInfo.characterInfo.Count(c=>c.isVisible),Is.GreaterThanOrEqualTo(7));
                Assert.That(v.autoPush.gameObject.activeSelf,Is.True);Assert.That(v.autoPushState.gameObject.activeSelf,Is.True);
                foreach(var text in new[]{v.autoPush,v.autoPushState}){text.ForceMeshUpdate(true,true);Assert.That(text.textInfo.characterInfo.Count(c=>c.isVisible),Is.GreaterThanOrEqualTo(2));}
                Assert.That(v.panel.localScale,Is.EqualTo(Vector3.one));
                Assert.That(v.GetComponentsInChildren<UnityEngine.UI.Button>(true).Count(b=>b.name=="TopCollections"&&b.gameObject.activeSelf),Is.EqualTo(1));
                Assert.That(v.locationButton.image.color.a, Is.Zero);
                Assert.That(v.combatHeader.stageProgress.panel.sprite.name, Is.EqualTo("HUD12_Stage_Panel"));
                Assert.That(v.multiplier.fontSizeMin,Is.GreaterThanOrEqualTo(40));
                Assert.That(layout.auto.Find("PanelSeam").gameObject.activeSelf,Is.False);
                Assert.That(layout.auto.GetComponent<UnityEngine.UI.Image>().color.a,Is.Zero);
                Assert.That(layout.settings.Find("MainHudIcon").GetComponent<Image>().sprite.name, Is.EqualTo("HUD02_Settings"));
                Assert.That(layout.collections.Find("MainHudIcon").GetComponent<Image>().sprite.name, Is.EqualTo("HUD03_Collections"));
                Assert.That(v.GetComponent<HeaderRewardView>().activityIcon.name, Is.EqualTo("HUD06_Timed_Crystal_Reward"));
                var background=v.panel.GetComponent<UnityEngine.UI.Image>();Assert.That(background.overrideSprite.name,Is.EqualTo(IntegratedPanelMesh.SpriteName));
                using(var mesh=new UnityEngine.UI.VertexHelper())
                {
                    background.GetType().GetMethod("OnPopulateMesh",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,new[]{typeof(UnityEngine.UI.VertexHelper)},null).Invoke(background,new object[]{mesh});
                    v.panel.GetComponent<IntegratedPanelMesh>().ModifyMesh(mesh);
                    float top=float.MinValue;var vertex=new UnityEngine.UIVertex();for(int i=0;i<mesh.currentVertCount;i++){mesh.PopulateUIVertex(ref vertex,i);top=Mathf.Max(top,vertex.position.y);}
                    Assert.That(top,Is.EqualTo(background.GetPixelAdjustedRect().yMax+65/(background.pixelsPerUnit*background.pixelsPerUnitMultiplier)).Within(.01));
                }
                v.location.text = "Сокровищница проклятых даров";
                v.location.ForceMeshUpdate();
                Assert.That(v.location.textInfo.characterInfo.Count(c => c.isVisible), Is.GreaterThan(20));
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        [Test]
        public void StageProgressReusesGeometryAndReflectsClearsAndBoss()
        {
            var root = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            try
            {
                var progress = root.GetComponentInChildren<StageProgressView>(true);
                ((RectTransform)progress.transform).sizeDelta = new Vector2(640, 130);
                progress.Render(7, 2, false, null);
                var dots = progress.markersRoot.GetComponentsInChildren<Image>();
                var lines = progress.connectorsRoot.GetComponentsInChildren<Image>();
                Assert.That(dots.Length, Is.EqualTo(7));
                Assert.That(lines.Length, Is.EqualTo(6));
                Assert.That(dots[2].sprite, Is.EqualTo(progress.inactive));
                Assert.That(lines[0].sprite, Is.EqualTo(progress.completedConnector));
                Assert.That(lines[1].sprite, Is.EqualTo(progress.inactiveConnector));
                var geometry = dots[2].rectTransform.rect;
                var anchor = dots[2].rectTransform.anchorMin;
                progress.Render(7, 3, false, null);
                Assert.That(dots[2].sprite, Is.EqualTo(progress.completed));
                Assert.That(dots[2].rectTransform.rect, Is.EqualTo(geometry));
                Assert.That(dots[2].rectTransform.anchorMin, Is.EqualTo(anchor));
                progress.Render(1, 0, true, null);
                Assert.That(dots[0].sprite, Is.EqualTo(progress.boss));
                Assert.That(dots[1].gameObject.activeSelf, Is.False);
                Assert.That(lines[0].gameObject.activeSelf, Is.False);
                progress.Render(7, 0, false, null);
                Assert.That(dots[6].sprite, Is.EqualTo(progress.inactive));
                Assert.That(progress.markersRoot.childCount, Is.EqualTo(7));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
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
