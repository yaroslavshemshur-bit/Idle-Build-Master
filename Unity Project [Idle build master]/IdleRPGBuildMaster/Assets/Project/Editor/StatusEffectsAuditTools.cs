using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Presentation;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEngine;

namespace IBM.Editor
{
    // Explicit editor-only audit tools. Never installed in a player or normal game startup.
    [InitializeOnLoad]
    public static class StatusEffectsAuditTools
    {
        static StatusEffectsAuditTools()
        {
            EditorApplication.playModeStateChanged+=s=>{
                if(s!=PlayModeStateChange.EnteredEditMode||!SessionState.GetBool("IBM.StatusAudit.LanguageSaved",false))return;
                GameLocalization.SetLanguage(SessionState.GetString("IBM.StatusAudit.Language","en"));
                if(!SessionState.GetBool("IBM.StatusAudit.HadLanguage",false)){PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);PlayerPrefs.Save();}
                SessionState.EraseBool("IBM.StatusAudit.LanguageSaved");
            };
        }
        public static string ImportIcons()
        {
            foreach(var guid in AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/Project/Art/UI/StatusIcons"}))
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.maxTextureSize=256;importer.wrapMode=TextureWrapMode.Clamp;
                var defaults=importer.GetDefaultPlatformTextureSettings();defaults.maxTextureSize=256;importer.SetPlatformTextureSettings(defaults);
                var android=importer.GetPlatformTextureSettings("Android");android.overridden=true;android.maxTextureSize=256;android.format=TextureImporterFormat.ASTC_6x6;importer.SetPlatformTextureSettings(android);
                importer.SaveAndReimport();
            }
            return "Imported five status sprites, 256px, alpha, Android ASTC 6x6";
        }
        static string Output=>Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../../Docs/IterationNov/StatusEffectsAudit"));
        static void Set(object o,string p,object v)=>o.GetType().GetProperty(p).SetValue(o,v);
        static string Csv(object value)=>"\""+(value?.ToString()??"").Replace("\"","\"\"")+"\"";
        static string Classify(EffectDefinition d)
        {
            if(d.Duration.Microseconds>0)return "active status";
            if(new[]{"A02","A03","P024","N07"}.Contains(d.Id.Value.Split('.')[0])&&d.Operation!=EffectOperation.ModifyStat)return "charges";
            if(d.Trigger==EffectTrigger.Passive||d.Trigger==EffectTrigger.CombatCondition)
                return d.Basis!=EffectBasis.Authored||new[]{"N31","N32","N35","N44","N47","N52","N53","N66","N68","N69"}.Contains(d.Id.Value.Split('.')[0])?"conditional property":"permanent feature";
            if(new[]{EffectOperation.Cover,EffectOperation.SwitchStance,EffectOperation.PeriodicBarrier,EffectOperation.HeavySwing}.Contains(d.Operation))return "runtime state / prepared action";
            return "instant action";
        }
        public static string Export()
        {
            var root=UnityEngine.Object.FindAnyObjectByType<GameRoot>();
            BalanceCatalog balance=root?.Balance??AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            ContentCatalog catalog=root?.Content??AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset").Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            var shared=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            var powers=AssetDatabase.FindAssets("t:PowerPresentationCatalog").Select(g=>AssetDatabase.LoadAssetAtPath<PowerPresentationCatalog>(AssetDatabase.GUIDToAssetPath(g))).First();
            Directory.CreateDirectory(Output);
            string Owners(ContentId id)=>string.Join(";",catalog.Powers.Values.Where(p=>p.EffectIds.Contains(id)).Select(p=>p.Id.Value)
                .Concat(catalog.Items.Values.Where(p=>p.EffectIds.Contains(id)).Select(p=>p.Id.Value))
                .Concat(catalog.Enemies.Values.Where(p=>p.PassiveEffects.Contains(id)||p.OnHitEffects.Contains(id)).Select(p=>p.Id.Value)));
            using(var writer=new StreamWriter(Path.Combine(Output,"CoverageEffects.csv"),false,new System.Text.UTF8Encoding(true)))
            {
                writer.WriteLine("id,classification,owners,operation,trigger,icon,usage");
                foreach(var d in catalog.Effects.Values.OrderBy(d=>d.Id.Value))
                {
                    var icon=ActiveStatePresentation.FeatureIcon(d,shared,powers);
                    if(icon==null)throw new InvalidOperationException("Unmapped authored icon: "+d.Id);
                    writer.WriteLine(string.Join(",",new object[]{d.Id.Value,Classify(d),Owners(d.Id),d.Operation,d.Trigger,AssetDatabase.GetAssetPath(icon),d.Duration.Microseconds>0?"HUD / active effects / details":"Features / stat sources; runtime states projected separately"}.Select(Csv)));
                }
            }
            using(var writer=new StreamWriter(Path.Combine(Output,"CoveragePowers.csv"),false,new System.Text.UTF8Encoding(true)))
            {
                writer.WriteLine("id,effect_ids,classification,icon,runtime_states");
                foreach(var p in catalog.Powers.Values.OrderBy(p=>p.Id.Value))writer.WriteLine(string.Join(",",new object[]{p.Id.Value,string.Join(";",p.EffectIds.Select(x=>x.Value)),string.Join(";",p.EffectIds.Select(x=>Classify(catalog.Effects[x])).Distinct()),AssetDatabase.GetAssetPath(powers.Find(p.Id.Value)?.icon),string.Join(";",ActiveStatePresentation.Icons.Where(x=>x.Key.StartsWith("state.",StringComparison.Ordinal)&&x.Value==p.Id.Value).Select(x=>x.Key))}.Select(Csv)));
            }
            using(var writer=new StreamWriter(Path.Combine(Output,"CoverageRuntime.csv"),false,new System.Text.UTF8Encoding(true)))
            {
                writer.WriteLine("status_id,icon,usage");
                foreach(var pair in ActiveStatePresentation.Icons.OrderBy(p=>p.Key))
                {
                    var icon=ActiveStatePresentation.Icon(pair.Key,shared,powers);if(icon==null)throw new InvalidOperationException(pair.Key);
                    writer.WriteLine(string.Join(",",new object[]{pair.Key,AssetDatabase.GetAssetPath(icon),pair.Key.StartsWith("trait.",StringComparison.Ordinal)?"permanent feature; no HUD status":"ReadActiveStates; HUD / active effects / details"}.Select(Csv)));
                }
            }
            using(var writer=new StreamWriter(Path.Combine(Output,"CoverageEnemyTraits.csv"),false,new System.Text.UTF8Encoding(true)))
            {
                writer.WriteLine("enemy,tags,passives,on_hit,powers,boss_cycle");
                foreach(var e in catalog.Enemies.Values.OrderBy(e=>e.Id.Value))writer.WriteLine(string.Join(",",new object[]{e.Id.Value,string.Join(";",e.Tags),string.Join(";",e.PassiveEffects),string.Join(";",e.OnHitEffects),string.Join(";",e.PowerIds),e.BehaviorId.Value}.Select(Csv)));
            }
            var expected=File.ReadAllLines(Path.Combine(Output,"AuthoredEffects.csv")).Skip(1).Where(x=>x.Length>0).Select(x=>x.Split(',')[0]).OrderBy(x=>x).ToArray();
            if(!expected.SequenceEqual(catalog.Effects.Keys.Select(x=>x.Value).OrderBy(x=>x)))throw new InvalidOperationException("Audit snapshot differs from current catalog");
            return catalog.Effects.Count+" effects; "+catalog.Powers.Count+" powers; "+catalog.Enemies.Count+" enemies; no missing authored/runtime icons";
        }
        sealed class PreviewPort:IHeroScreenPort
        {
            public GameSession Session;public BalanceCatalog Balance;
            public HeroScreenData Read(int mode)=>Session.ReadHeroScreen(Balance,mode);
            public CommandResult Buy(PrimaryStatKind stat,long count)=>new CommandResult(CommandStatus.Rejected,0,"Preview");
            public CommandResult AutoPush(bool value)=>new CommandResult(CommandStatus.Rejected,0,"Preview");
            public CommandResult Choose(string id)=>new CommandResult(CommandStatus.Rejected,0,"Preview");
        }
        static PreviewPort preview;
        static GameState fixture;
        public static string Fixture(string language="ru",bool boss=false)
        {
            if(!EditorApplication.isPlaying||!(Environment.GetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY")??"").Contains("IBM-Editor-Nov-"))throw new InvalidOperationException("Start an isolated November scenario first");
            if(!SessionState.GetBool("IBM.StatusAudit.LanguageSaved",false)){
                SessionState.SetString("IBM.StatusAudit.Language",GameLocalization.Language);SessionState.SetBool("IBM.StatusAudit.HadLanguage",PlayerPrefs.HasKey(GameLocalization.PreferenceKey));SessionState.SetBool("IBM.StatusAudit.LanguageSaved",true);}
            var root=UnityEngine.Object.FindAnyObjectByType<GameRoot>();var presenter=UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();
            fixture=root.Session.CaptureAtSafePoint();fixture.Run.OwnedPowers.Clear();fixture.Run.PendingPowerOffer.Clear();fixture.Run.PendingPowerChoiceMilestones.Clear();
            Set(fixture.Run,"ActivePowerOfferMilestoneId",default(ContentId));
            fixture.Run.OwnedPowers.UnionWith(new[]{"A02","N06","N11","N42","N67","N64","P013"}.Select(x=>new ContentId(x)));
            var stage=root.Content.Stages.Values.First(s=>boss?s.IsBossStage:!s.IsBossStage&&s.EncounterIds.Any(id=>root.Content.Encounters[id].EnemyIds.Count==3));
            Set(fixture.Run,"SelectedStageId",stage.Id);Set(fixture,"Combat",new CatalogEncounterFactory(root.Content,root.Balance,0,1).Prepare(fixture).Combat);
            var c=fixture.Combat;Set(c,"Time",new SimTime(10000000));c.PendingEvents.Clear();
            var hero=c.Actors.Single(a=>a.IsHero);long now=c.Time.Microseconds;
            foreach(var actor in c.Actors)actor.NextAttackAt=c.Time.Add(SimDuration.FromSeconds(.5));
            Set(c,"Momentum",3);Set(c,"BloodBarrier",GameNumber.FromInt64(125));Set(c,"HealBarrier",GameNumber.FromInt64(80));Set(c,"GuardBarrier",GameNumber.FromInt64(40));
            c.FeastExpiries.AddRange(Enumerable.Range(0,5).Select(i=>now+20000000L+i*1000000L));
            c.DebtTicks.Add(now+1000000,GameNumber.FromInt64(15));c.DebtTicks.Add(now+2000000,GameNumber.FromInt64(10));c.DebtTicks.Add(now+3000000,GameNumber.FromInt64(10));
            for(int i=0;i<10;i++){long created=now-(9-i)*200000;c.Effects.Add(new EffectInstanceState{InstanceId=(ulong)i+1,DefinitionId=new ContentId("N67.fury"),OwnerActorId=hero.InstanceId,SourceActorId=hero.InstanceId,Stacks=1,CreatedAt=new SimTime(created),ExpiresAt=new SimTime(created+4000000)});}
            var enemy=c.Actors.First(a=>!a.IsHero);enemy.StunnedUntil=new SimTime(now+4000000);
            Set(enemy,"SilencedUntil",new SimTime(now+4000000));
            foreach(var id in new[]{"P016.as","P016.ev","P020.debuff","N02.breach"})c.Effects.Add(new EffectInstanceState{InstanceId=(ulong)c.Effects.Count+1,DefinitionId=new ContentId(id),OwnerActorId=enemy.InstanceId,SourceActorId=hero.InstanceId,Stacks=1,CreatedAt=new SimTime(now),ExpiresAt=new SimTime(now+10000000)});
            if(boss){var cycle=root.Content.BossCycles[root.Content.Enemies[enemy.DefinitionId].BehaviorId];c.Boss.PhaseId=cycle.FortifyPhaseId;}
            var stats=new CatalogCombatStatsProvider(fixture.Run,root.Content,root.Balance,new CatalogEnemyStatsProvider(root.Content,root.Balance),fixture.Account);
            foreach(var actor in c.Actors){var resolved=stats.Resolve(actor,c);actor.MaxHp=resolved.MaxHp;actor.Hp=resolved.MaxHp.Multiply(GameNumber.Create(6,-1));actor.RegenAnchorHp=actor.Hp;}
            Set(c,"BloodBarrier",hero.MaxHp.Multiply(GameNumber.Create(2,-1)));Set(c,"HealBarrier",hero.MaxHp.Multiply(GameNumber.Create(8,-2)));Set(c,"GuardBarrier",hero.MaxHp.Multiply(GameNumber.Create(1,-1)));
            Time.timeScale=0;GameLocalization.SetLanguage(language);
            preview=new PreviewPort{Balance=root.Balance,Session=new GameSession(fixture,root.Content)};presenter.Bind(preview);
            return "Detached test fixture: "+c.Actors.Count+" participants; hero statuses "+preview.Read(1).Actors.Single(a=>a.Hero).Effects.Count;
        }
        public static string Open(string id)
        {
            var p=UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>();var data=preview.Read(1);
            if(id=="hero")p.ShowActorInformation(data.Actors.Single(a=>a.Hero));
            else if(id=="enemy")p.ShowActorInformation(data.Actors.First(a=>!a.Hero));
            else{var actor=data.Actors.First(a=>a.Effects.Any(e=>e.Id==id));p.ShowEffectInformation(actor.Id,actor.Effects.First(e=>e.Id==id));}
            return "opened "+id;
        }
        public static string Advance(double seconds)
        {
            Set(fixture.Combat,"Time",fixture.Combat.Time.Add(SimDuration.FromSeconds(seconds)));
            preview.Session=new GameSession(fixture,UnityEngine.Object.FindAnyObjectByType<GameRoot>().Content);
            return "preview time "+fixture.Combat.Time.Microseconds;
        }
    }
}
