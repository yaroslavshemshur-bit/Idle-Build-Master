using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation.UI;
using UnityEngine;

static class Program
{
    static int passed;
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);passed++;}
    static EquipmentStatData S(CombatStat stat,long value,StatModifierKind kind=StatModifierKind.Flat)=>
        new EquipmentStatData(stat,GameNumber.FromInt64(value),kind);
    static void Select(EquipmentIconFamily expected,string name,params EquipmentStatData[] stats)
    {Check(ProceduralEquipmentIconSelector.TrySelect(stats,out var actual)&&actual==expected,name);}
    static EquippedItemData Item(string slot,bool procedural,IReadOnlyList<EquipmentStatData> stats,string id="procedural-head")=>
        new EquippedItemData(slot,id,7,20,ItemRarity.Common,procedural,stats,Array.Empty<string>());
    static void Main(string[] args)
    {
        string repo=Path.GetFullPath(args[0]);
        Check(!ProceduralEquipmentIconSelector.TrySelect(null,out _),"null stats");
        Check(!ProceduralEquipmentIconSelector.TrySelect(Array.Empty<EquipmentStatData>(),out _),"empty stats");
        var families=new[]{EquipmentIconFamily.Attack,EquipmentIconFamily.Defense,EquipmentIconFamily.AttackSpeed,EquipmentIconFamily.Accuracy};
        var primary=new[]{CombatStat.Strength,CombatStat.Vitality,CombatStat.Agility,CombatStat.Dexterity};
        for(int i=0;i<4;i++)
        {
            Select(families[i],"primary family "+primary[i],S(primary[i],4));
            var values=primary.Select((s,n)=>S(s,n==i?21:20)).ToArray();
            Select(families[i],"dominant primary "+primary[i],values);
            Select(families[i],"primary outranks larger HP "+primary[i],S(CombatStat.MaxHp,100000),S(primary[i],1));
            Select(families[i],"percentage outranks flats "+primary[i],S(primary[(i+1)%4],999999),
                new EquipmentStatData(primary[i],GameNumber.Parse("102","-2"),StatModifierKind.Multiplier));
        }
        Select(EquipmentIconFamily.Attack,"block maps to strength",S(CombatStat.Block,9));
        Select(EquipmentIconFamily.Attack,"maximum damage maps to strength",S(CombatStat.MaxDamage,9));
        Select(EquipmentIconFamily.Accuracy,"minimum damage follows dex formula",S(CombatStat.MinDamage,9));
        Select(EquipmentIconFamily.Defense,"HP maps to vitality",S(CombatStat.MaxHp,9));
        Select(EquipmentIconFamily.Defense,"regen maps to vitality",S(CombatStat.RegenPerSecond,9));
        Select(EquipmentIconFamily.AttackSpeed,"evasion maps to agility",S(CombatStat.Evasion,9));
        Select(EquipmentIconFamily.AttackSpeed,"speed maps to agility",S(CombatStat.AttackSpeedRating,9));
        Select(EquipmentIconFamily.Accuracy,"accuracy maps to dex",S(CombatStat.Accuracy,9));
        Select(EquipmentIconFamily.Defense,"secondary fallback greatest value",S(CombatStat.Block,5),S(CombatStat.MaxHp,6));
        Select(EquipmentIconFamily.Attack,"secondary tie first",S(CombatStat.Block,6),S(CombatStat.MaxHp,6));
        Select(EquipmentIconFamily.Defense,"secondary reversed tie",S(CombatStat.MaxHp,6),S(CombatStat.Block,6));
        Select(EquipmentIconFamily.Accuracy,"primary tie first",S(CombatStat.Dexterity,6),S(CombatStat.Strength,6));
        Select(EquipmentIconFamily.Attack,"primary reversed tie",S(CombatStat.Strength,6),S(CombatStat.Dexterity,6));
        Select(EquipmentIconFamily.Defense,"greatest percentage",new EquipmentStatData(CombatStat.Strength,GameNumber.Parse("105","-2"),StatModifierKind.Multiplier),
            new EquipmentStatData(CombatStat.Vitality,GameNumber.Parse("11","-1"),StatModifierKind.Multiplier));
        Select(EquipmentIconFamily.AttackSpeed,"percentage tie first",S(CombatStat.Agility,2,StatModifierKind.Multiplier),S(CombatStat.Dexterity,2,StatModifierKind.Multiplier));
        Select(EquipmentIconFamily.Accuracy,"percentage reversed tie",S(CombatStat.Dexterity,2,StatModifierKind.Multiplier),S(CombatStat.Agility,2,StatModifierKind.Multiplier));
        Select(EquipmentIconFamily.Attack,"secondary percent outranks primary flat",S(CombatStat.Block,2,StatModifierKind.Multiplier),S(CombatStat.Vitality,500));
        Select(EquipmentIconFamily.Defense,"arbitrary precision dominance",new EquipmentStatData(CombatStat.Strength,GameNumber.Parse("1","300")),
            new EquipmentStatData(CombatStat.Vitality,GameNumber.Parse("2","300")));
        Check(!ProceduralEquipmentIconSelector.TrySelect(new[]{S((CombatStat)999,100)},out _),"unknown stat safe fallback");
        Select(EquipmentIconFamily.Accuracy,"unknown stat skipped",S((CombatStat)999,100),S(CombatStat.Dexterity,2));

        string project=Path.Combine(repo,"Unity Project [Idle build master]/IdleRPGBuildMaster");
        string art=Path.Combine(project,"Assets/Project/Art/UI/EquipmentIcons/ProceduralVariants");
        string asset=File.ReadAllText(Path.Combine(project,"Assets/Project/Content/Authoring/Presentation/EquipmentScreenCatalog.asset"));
        string final=Path.Combine(repo,"Docs/IterationNov/EquipmentIconConcepts/Final");
        var catalog=new EquipmentScreenCatalog();
        var icons=new List<EquipmentScreenCatalog.ProceduralIcon>();
        var hashes=new HashSet<string>();var guids=new HashSet<string>();
        var suffixes=new[]{"attack","defense","attack_speed","accuracy"};
        foreach(var slot in new[]{"Weapon","Head","Chest","Gloves","Boots","Accessory"})
        for(int i=0;i<4;i++)
        {
            string name=slot.ToLowerInvariant()+"_"+suffixes[i];
            string png=Path.Combine(art,name+".png");
            string meta=File.ReadAllText(png+".meta");
            string guid=Regex.Match(meta,@"(?m)^guid: (\w+)").Groups[1].Value;
            Check(guids.Add(guid),"unique GUID "+name);
            byte[] bytes=File.ReadAllBytes(png);
            Check(bytes.SequenceEqual(File.ReadAllBytes(Path.Combine(final,name+".png"))),"approved source bytes "+name);
            Check(hashes.Add(Convert.ToHexString(SHA256.HashData(bytes))),"distinct PNG "+name);
            Check(bytes[25]==6,"RGBA PNG "+name);
            Check(meta.Contains("spriteMode: 1")&&meta.Contains("alphaIsTransparency: 1")&&meta.Contains("enableMipMap: 0")&&
                meta.Contains("textureCompression: 0")&&meta.Contains("spriteMeshType: 1"),"UI importer settings "+name);
            string entry=@"- slot: "+slot+@"\s+family: "+i+@"\s+sprite: \{fileID: 21300000, guid: "+guid+@", type: 3\}";
            Check(Regex.Matches(asset,entry).Count==1,"actual serialized slot/family binding "+name);
            var sprite=new Sprite(name);
            icons.Add(new EquipmentScreenCatalog.ProceduralIcon{slot=slot,family=families[i],sprite=sprite});
        }
        catalog.proceduralIcons=icons.ToArray();
        var named=new Sprite("unique-original");var legacy=new Sprite("legacy-procedural");
        catalog.itemIcons=new[]{new EquipmentScreenCatalog.ContentIcon{id="unique",sprite=named},
            new EquipmentScreenCatalog.ContentIcon{id="procedural-head",sprite=legacy}};
        foreach(var icon in icons)
        {
            var selected=catalog.EquipmentSprite(Item(icon.slot,true,new[]{S(primary[(int)icon.family],10)}));
            Check(ReferenceEquals(selected,icon.sprite),"catalog dispatch "+icon.sprite.Name);
        }
        Check(ReferenceEquals(catalog.EquipmentSprite(Item("Head",false,new[]{S(CombatStat.Strength,10)},"unique")),named),"named art preserved despite stats");
        Check(ReferenceEquals(catalog.EquipmentSprite(Item("Head",true,Array.Empty<EquipmentStatData>())),legacy),"statless legacy fallback");
        Check(ReferenceEquals(catalog.EquipmentSprite(Item("UnknownSlot",true,new[]{S(CombatStat.Strength,10)})),legacy),"missing slot fallback");
        Check(catalog.EquipmentSprite(null)==null,"null item fallback");
        var before=new[]{S(CombatStat.Vitality,10),S(CombatStat.Strength,9)};
        var immutable=Item("Head",true,before);catalog.EquipmentSprite(immutable);
        Check(immutable.Stats[0].Stat==CombatStat.Vitality&&immutable.Stats[1].Stat==CombatStat.Strength,"selection does not reorder item stats");
        string ui=Path.Combine(project,"Assets/Project/Scripts/Presentation/UI");
        foreach(string file in new[]{"EquipmentCardView.cs","ResetPreparationPresenter.cs","ResetPreparationResult.cs","ShopPanel.Offline.cs"})
            Check(File.ReadAllText(Path.Combine(ui,file)).Contains("EquipmentSprite("),"view routes through shared selection "+file);
        Check(File.ReadAllText(Path.Combine(ui,"HeroScreenPort.cs")).Contains("IEquipmentScreenPort,IEquipmentPreviewPort,"),"offline projection port implemented");
        Check(Directory.GetFiles(art,"*.png").Length==24,"exactly 24 imported icons");
        Console.WriteLine($"PASS {passed} standalone policy/catalog/asset assertions; real Domain and Application compiled. Unity rendering/import not exercised (catalog engine types stubbed).");
    }
}
