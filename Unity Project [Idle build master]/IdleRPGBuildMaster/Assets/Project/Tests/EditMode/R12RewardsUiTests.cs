using System;
using System.Reflection;
using IBM.Application;
using IBM.Presentation.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Tests.EditMode
{
    public sealed class R12RewardsUiTests
    {
        sealed class Port:IRewardsScreenPort
        {
            public int Claims;
            public AccountRewards ReadRewards()=>new AccountRewards{Balance=long.MaxValue,LoginEligible=true,ActiveCompleted=true,ActiveTicks=AccountRewards.RequiredTicks,ActiveDays=1};
            public string RewardsError=>"NetworkRequired";public bool RewardsBusy=>false;
            public void ClaimDaily(int kind)=>Claims|=kind;public void CheckRewardTime(){}
        }
        static T Field<T>(object owner,string name)=>(T)owner.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(owner);
        [TestCase("ru")][TestCase("en")] public void OfflineAndServiceErrorsHaveDistinctMessages(string language)
        {
            string previous=GameLocalization.Language,preference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");bool had=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);
            try
            {
                GameLocalization.SetLanguage(language);
                var method=typeof(RewardsPanel).GetMethod("ErrorText",BindingFlags.Static|BindingFlags.NonPublic);
                string offline=(string)method.Invoke(null,new object[]{"NetworkRequired"});
                string service=(string)method.Invoke(null,new object[]{"TimeServiceUnavailable"});
                Assert.That(offline,Does.Contain(language=="ru"?"подключитесь к интернету":"Connect to the internet"));
                Assert.That(service,Does.Contain(language=="ru"?"Сервис времени недоступен":"Time service unavailable"));
                Assert.That(service,Is.Not.EqualTo(offline));
                Assert.That(method.Invoke(null,new object[]{"TimeEndpointUnavailable"}),Is.EqualTo(service));
            }
            finally{GameLocalization.SetLanguage(previous);if(had)PlayerPrefs.SetString(GameLocalization.PreferenceKey,preference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);}
        }
        [TestCase(1206,2622)][TestCase(1080,1920)]
        public void RewardsEntryKeepsWalletsAndSeparateClaims(int width,int height)
        {
            var root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            try
            {
                root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)root.transform).sizeDelta=new Vector2(1206,height*(1206f/width));
                var view=root.GetComponentInChildren<HeroScreenView>(true);var presenter=root.GetComponentInChildren<HeroScreenPresenter>(true);
                var panel=RewardsPanel.Ensure(view,presenter.catalog);var port=new Port();panel.Bind(port);LowerWindowLayout.Apply(view);Canvas.ForceUpdateCanvases();
                var entry=view.panel.Find("Viewport/Content/OpenRewards");Assert.That(entry,Is.Not.Null);Assert.That(entry.GetSiblingIndex(),Is.Zero);Assert.That(entry.gameObject.activeSelf,Is.False);
                Assert.That(view.panel.Find("CrystalWallet").gameObject.activeSelf,Is.True);Assert.That(view.panel.Find("ExpWallet").gameObject.activeSelf,Is.True);
                entry.GetComponent<Button>().onClick.Invoke();Assert.That(Field<TMP_Text>(panel,"heading").text,Does.Contain("9223372036854775807"));
                var claims=Field<Button[]>(panel,"claims");Assert.That(claims.Length,Is.EqualTo(2));foreach(var claim in claims){Assert.That(claim.interactable,Is.True);claim.onClick.Invoke();}Assert.That(port.Claims,Is.EqualTo(3));
                Field<TMP_Text>(panel,"achievementsLabel").GetComponentInParent<Button>().onClick.Invoke();foreach(var claim in claims)Assert.That(claim.gameObject.activeSelf,Is.False);
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
