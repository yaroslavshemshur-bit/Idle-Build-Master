using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class SettingsTests
    {
        sealed class Store:IUserSettingsStore{public string json;public int writes;public string Read()=>json;public void Write(string value){json=value;writes++;}}
        [Test] public void FirstOpenUsesApprovedDefaultsWithoutWriting()
        {var store=new Store();var service=new UserSettingsService(store,new UserSettings());var s=service.Current;Assert.That(s.music,Is.EqualTo(.6f));Assert.That(s.sound,Is.EqualTo(.8f));Assert.That(s.vibration&&s.reduceFlashes&&s.reducedNumbers,Is.True);Assert.That(s.shake,Is.False);Assert.That(store.writes,Is.Zero);}
        [Test] public void PreferencesPersistAndSnapshotsCannotMutateTheService()
        {var store=new Store();var service=new UserSettingsService(store,new UserSettings());service.Update(s=>{s.music=.23f;s.sound=.41f;s.shake=true;s.vibration=false;s.reduceFlashes=false;s.reducedNumbers=false;});var snapshot=service.Current;snapshot.music=0;Assert.That(service.Current.music,Is.EqualTo(.23f));var restored=new UserSettingsService(store,new UserSettings{music=1,sound=1});Assert.That(restored.Current.music,Is.EqualTo(.23f));Assert.That(restored.Current.sound,Is.EqualTo(.41f));Assert.That(restored.Current.shake,Is.True);Assert.That(restored.Current.vibration||restored.Current.reduceFlashes||restored.Current.reducedNumbers,Is.False);Assert.That(store.writes,Is.EqualTo(1));}
        [Test] public void UnchangedValuesDoNotSaveAndInvalidVolumesCannotEscape()
        {var store=new Store();var service=new UserSettingsService(store,new UserSettings());service.Update(s=>s.music=.6f);Assert.That(store.writes,Is.Zero);service.Update(s=>{s.music=float.NaN;s.sound=100;});Assert.That(service.Current.music,Is.EqualTo(.6f));Assert.That(service.Current.sound,Is.EqualTo(1));}
        [Test] public void ReducedNumbersSeparateTargetsDamageAndHealingAtHalfSecond()
        {var a=new DamageNumberAccumulator(.5);var shown=new List<string>();a.Shown+=(id,value,heal)=>shown.Add(id+":"+value.ToBoundedDouble()+":"+heal);a.Add(1,GameNumber.FromInt64(10),false,0,true);a.Add(1,GameNumber.FromInt64(7),true,.1,true);a.Add(1,GameNumber.FromInt64(20),false,.2,true);a.Add(2,GameNumber.FromInt64(9),false,.2,true);a.Tick(.499);Assert.That(shown,Is.Empty);a.Tick(.5);Assert.That(shown.Count,Is.EqualTo(1));Assert.That(shown[0],Is.EqualTo("1:30:False"));a.Tick(.7);Assert.That(shown.Count,Is.EqualTo(3));Assert.That(shown.Any(s=>s=="1:7:True"),Is.True);Assert.That(shown.Any(s=>s=="2:9:False"),Is.True);}
        [Test] public void DeathFlushesOnlyThatTargetAndDoesNotRepeat()
        {var a=new DamageNumberAccumulator(.5);var shown=new List<ulong>();a.Shown+=(id,v,h)=>shown.Add(id);a.Add(1,GameNumber.One,false,0,true);a.Add(1,GameNumber.One,true,0,true);a.Add(2,GameNumber.One,false,0,true);a.Flush(1);Assert.That(shown,Is.EqualTo(new ulong[]{1,1}));a.Flush(1);Assert.That(shown.Count,Is.EqualTo(2));a.Tick(.5);Assert.That(shown,Is.EqualTo(new ulong[]{1,1,2}));}
        [Test] public void FullNumbersAreImmediateAndResetDropsOldEncounterBuckets()
        {var a=new DamageNumberAccumulator(.5);int count=0;a.Shown+=(id,v,h)=>count++;a.Add(1,GameNumber.One,false,0,false);a.Add(1,GameNumber.One,false,.1,false);Assert.That(count,Is.EqualTo(2));a.Add(1,GameNumber.One,false,.2,true);a.Clear();a.Tick(1);Assert.That(count,Is.EqualTo(2));}
        [Test] public void FirstLaunchLanguageUsesDeviceThenEnglishAndPreservesChoice()
        {Assert.That(GameLocalization.InitialLanguage("",SystemLanguage.Russian),Is.EqualTo("ru"));Assert.That(GameLocalization.InitialLanguage("",SystemLanguage.German),Is.EqualTo("de"));Assert.That(GameLocalization.InitialLanguage("",SystemLanguage.ChineseSimplified),Is.EqualTo("zh-Hans"));Assert.That(GameLocalization.InitialLanguage("ru",SystemLanguage.English),Is.EqualTo("ru"));Assert.That(GameLocalization.InitialLanguage("en",SystemLanguage.Russian),Is.EqualTo("en"));CollectionAssert.AreEquivalent(GameLocalization.ReadTable("en").Keys,GameLocalization.ReadTable("ru").Keys);}
        [Test] public void UnconfiguredGoogleCannotReportSuccess()
        {using(var a=new GooglePlayAccountService(false)){a.Check();a.Connect();Assert.That(a.State,Is.EqualTo(AccountConnectionState.NotConfigured));Assert.That(a.Profile,Is.Null);}}
        [Test] public void SavedPrefabContainsRealControlsAndCatalogArt()
        {var root=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");var hero=root.GetComponentInChildren<HeroScreenPresenter>(true);var w=hero.view.settings;Assert.That(w,Is.Not.Null);Assert.That(w.volumes.Length,Is.EqualTo(2));Assert.That(w.toggles.Length,Is.EqualTo(3));Assert.That(w.scroll.content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>(),Is.Not.Null);Assert.That(w.catalog.art.Length,Is.EqualTo(30));Assert.That(w.catalog.googlePlayConfigured,Is.False);foreach(var image in w.catalog.art)Assert.That(image.sprite,Is.Not.Null,image.id);Assert.That(hero.settingsRuntime,Is.Not.Null);Assert.That(hero.combatFeedback,Is.Not.Null);}
    }
}
