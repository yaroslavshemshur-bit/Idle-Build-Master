using System;
using System.IO;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEngine;

public static class StoreCapturePrepare
{
    const string Prefix = "IBM.StoreCapture.";
    static ContentId Id(string value) => new ContentId(value);
    static void Set(object target, string name, object value) =>
        target.GetType().GetProperty(name, BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).SetValue(target,value);

    public static object Main()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Capture setup requires Edit Mode.");
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.isDirty || scene.path!="Assets/Scenes/HeroScreen.unity") throw new InvalidOperationException("Expected saved gameplay scene.");
        var prior=Environment.GetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY");
        SessionState.SetBool(Prefix+"HadOverride",prior!=null);
        SessionState.SetString(Prefix+"Override",prior??"");
        SessionState.SetBool(Prefix+"HadLanguage",PlayerPrefs.HasKey(GameLocalization.PreferenceKey));
        SessionState.SetString(Prefix+"Language",PlayerPrefs.GetString(GameLocalization.PreferenceKey,""));
        var gv=EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView"));
        var size=gv.GetType().GetProperty("selectedSizeIndex",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
        SessionState.SetInt(Prefix+"GameSize",(int)size.GetValue(gv));
        size.SetValue(gv,5);
        gv.Focus(); gv.Repaint();

        var binding=new ProductionCatalogBinding(
            AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset"),
            AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset"),
            ResetTuning.Compile(Resources.Load<BalanceTuningAsset>("ResetBalanceTuning").Compile()));
        Resources.Load<CollectionTuningAsset>("CollectionTuning").Apply();
        var catalog=binding.Content;
        var account=new AccountState("store-capture-"+Guid.NewGuid().ToString("N"));
        Set(account,"ResetTuning",binding.ResetTuning);
        Set(account,"ResetTuningHash",binding.ResetTuning.Hash);
        Set(account,"CompletedRunCount",3L);
        Set(account,"ResetUnlocked",true);
        Set(account,"HighestResetDepth",90);
        Set(account,"ResetPoints",GameNumber.FromInt64(175));
        account.Tutorial=(TutorialProgress)2047;
        account.Rewards.Balance=65;
        account.ResetUpgrades[Id("exp")]=2;
        account.ResetUpgrades[Id("item-stats")]=1;
        account.ResetUpgrades[Id("str")]=1;
        account.ResetUpgrades[Id("agi")]=1;
        account.DefeatedBosses.Add(Id("location-01.boss"));
        var stage=Id("location-02.stage-03");
        var run=new RunState("store-run-"+Guid.NewGuid().ToString("N"),stage);
        Set(run,"AutoPush",false);
        Set(run,"Exp",GameNumber.FromInt64(18420));
        Set(run,"HighestResetDepth",90);
        foreach(var id in catalog.Locations[Id("location-01")].StageIds.Concat(catalog.Locations[Id("location-02")].StageIds.Take(2))) {
            run.CompletedStages.Add(id);run.CompletedStageOrder.Add(id);account.DiscoveredStages.Add(id);
            if(!catalog.Stages[id].IsBossStage){run.StageRequiredClears[id]=10;run.StageEncounterRequirements[id]=10;}
        }
        account.DiscoveredStages.Add(stage);
        foreach(var location in catalog.Locations.Values) {
            var completed=location.StageIds.Take(location.ProgressStageCount).TakeWhile(id=>run.CompletedStages.Contains(id)).Count();
            foreach(var milestone in location.Milestones)
                if((long)milestone.Point*location.ProgressStageCount<=(long)completed*location.ProgressUnits)
                    run.TriggeredMilestones.Add(milestone.Id);
        }
        foreach(var p in new[]{"P001","P002","P005","P008"}) {run.OwnedPowers.Add(Id(p));account.UnlockedPowers.Add(Id(p));}
        foreach(var p in new[]{"P003","P004","P006","P007","P009","P010","P011","P012","P013"}) if(catalog.Powers.ContainsKey(Id(p)))account.UnlockedPowers.Add(Id(p));
        foreach(var kind in new[]{PrimaryStatKind.Strength,PrimaryStatKind.Vitality,PrimaryStatKind.Agility,PrimaryStatKind.Dexterity})
            run.PurchasedStats[PrimaryStatProgression.Id(kind)]=kind==PrimaryStatKind.Vitality?160:kind==PrimaryStatKind.Strength?105:75;
        var gen=new ProceduralGearGenerator(catalog,binding.Balance);
        var random=new Pcg32(20261111,17);
        var roll=new RewardRollDefinition(Id("store-visual-selection"),1,1,80,true,new double[]{1,1,1,1,1,1});
        ulong seq=1;
        foreach(var slot in new[]{"Weapon","Head","Chest","Gloves","Boots","Accessory"}) {
            var definition=catalog.Items.Values.First(d=>d.Id.Value.StartsWith("procedural-")&&d.Slot==slot);
            ItemInstanceState item=null;
            // Select legal generated drops for visual presentation; never modify authored values.
            for(int i=0;i<10000;i++){var candidate=gen.Generate(definition.Id,roll,random);if(candidate.DefinitionId==definition.Id && candidate.Rarity==(slot=="Weapon"||slot=="Chest"?ItemRarity.Epic:ItemRarity.Rare)){item=candidate;break;}}
            if(item==null)throw new InvalidOperationException("Could not select equipment.");
            item.InstanceId=seq++;item.SourceLocationId=Id("location-02");item.SaleExp=GameNumber.FromInt64(320);
            run.Inventory.Add(item);run.EquippedItems[slot]=item.InstanceId;
        }
        run.NextItemSequence=seq;
        var state=new GameState(account,run,new CombatState(),binding.Versions,SessionRandomState.Create(20261111),
            new OfflineAccountingState{AccountedThroughUtc=DateTime.UtcNow.ToString("O")});
        Set(state,"Combat",new CatalogEncounterFactory(catalog,binding.Balance,0,3).Prepare(state).Combat);
        var bytes=binding.Codec.Encode(state,catalog);
        binding.Codec.Decode(bytes,catalog,binding.Versions);
        var repo=Path.GetFullPath(Path.Combine(ApplicationPath(),"../../.."));
        var profile=Path.Combine(repo,"Builds","StoreCapture-Nov11",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(profile);
        new FileSaveStore(profile).Commit(bytes);
        SessionState.SetString(Prefix+"Profile",profile);
        Environment.SetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY",profile);
        GameLocalization.SetLanguage("en");
        SessionState.SetBool(Prefix+"Active",true);
        return new {profile,stage=stage.Value,powers=run.OwnedPowers.Select(p=>p.Value).ToArray(),equipment=run.Inventory.Select(i=>new{id=i.DefinitionId.Value,rarity=i.Rarity.ToString(),level=i.ItemLevel,affixes=i.AffixIds.Select(a=>a.Value).ToArray()}).ToArray(),screen=new{Screen.width,Screen.height},controlledProfile=true};
    }
    static string ApplicationPath()=>UnityEngine.Application.dataPath;
}

