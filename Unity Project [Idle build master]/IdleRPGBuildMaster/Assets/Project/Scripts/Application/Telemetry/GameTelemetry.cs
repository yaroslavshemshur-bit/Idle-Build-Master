using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using IBM.Domain;

namespace IBM.Application.Telemetry
{
    public interface IGameTelemetryObserver { void OnCommitted(in GameFactBatch batch); }
    public sealed class NullObserver : IGameTelemetryObserver
    {
        public static readonly NullObserver Instance = new NullObserver();
        private NullObserver() { }
        public void OnCommitted(in GameFactBatch batch) { }
    }
    public enum GameFactKind { Command, CombatStep, EncounterStart, EncounterClear, PowerOffer, OfflineOffer, Eligibility, Overkill }
    // Values detached from the mutable simulation. No RNG or save graph is retained.
    public sealed class TelemetryFrame
    {
        static readonly IReadOnlyDictionary<string,GameNumber> EmptyAffixValues=new ReadOnlyDictionary<string,GameNumber>(new Dictionary<string,GameNumber>());
        public readonly string Profile, Run, Stage, Encounter, OfferId, Phase;
        public readonly string OfflineThroughUtc;
        public readonly long Revision, RunNo, Diamonds, SimMicroseconds;
        public readonly long WeaponKills;
        public readonly TutorialProgress Tutorial;
        public readonly VersionStamp Versions;
        public readonly int Depth, Location, Required, QueueSize,StageDepth,AccountDepth;
        public readonly int PendingEventsCount;
        public readonly bool Boss, Active, Downed, AutoPush, TemporaryCarry,StageCompleted,BossWonBefore,HasBossMechanic,WorldComplete;
        // CatalogGameplayLoop continues fighting with a pending Power offer.
        public bool ChoiceBlocksSimulation=>false;
        public readonly GameNumber Exp, Rp, EnemyHp, EnemyMax, HeroHp, HeroMax;
        public readonly IReadOnlyList<string> Powers, Options,Carried;
        public readonly string OfferSource;
        public readonly IReadOnlyDictionary<string, long> Purchases, ResetLevels;
        public readonly IReadOnlyList<ItemInstanceState> Gear;
        public readonly IReadOnlyDictionary<string, ulong> Slots;
        public readonly IReadOnlyList<CollectionTransition> Collections;
        public readonly double CollectionFactor;
        public readonly double ResetFactor,ProgressFactor,PowerFactor,BoostFactor,TotalFactor;
        public readonly int ProgressTier,AutoSell;
        public readonly bool Endless;
        public readonly int EndlessLevel,EndlessCleared,EndlessBest;
        public readonly double GearFactor;
        public readonly IReadOnlyDictionary<string,GameNumber> AffixValues;
        public readonly IReadOnlyList<PrimaryParameterData> Primary;
        public readonly DerivedStats Derived;
        public readonly ShopState Shop;
        public readonly AccountRewards Rewards;
        public readonly IReadOnlyDictionary<string,GameNumber> ResetEffects;
        public TelemetryFrame(GameState s, ContentCatalog catalog, bool full,bool checkpoint=true)
        {
            Profile=s.Account.ProfileId;Run=s.Run.RunId;Stage=EndlessProgression.Current(s.Run);Encounter=s.Combat.EncounterId.Value??"none";
            Endless=EndlessContent.IsStage(s.Run.SelectedStageId);EndlessLevel=s.Run.EndlessLevel;EndlessCleared=s.Run.EndlessCleared;EndlessBest=s.Account.EndlessBest;
            Versions=s.Versions;
            OfflineThroughUtc=s.Offline.AccountedThroughUtc;
            Revision=s.Revision;RunNo=s.Account.CompletedRunCount+1;Diamonds=s.Account.Rewards.Balance;
            Tutorial=s.Account.Tutorial;
            SimMicroseconds=s.Combat.Time.Microseconds;Depth=s.Run.HighestResetDepth;
            var stage=catalog.Stages[s.Run.SelectedStageId];Boss=stage.IsBossStage;
            WorldComplete=catalog.Stages.Values.Where(x=>x.IsBossStage).All(x=>s.Run.CompletedStages.Contains(x.Id));
            BossWonBefore=s.Account.DefeatedBosses.Contains(stage.Id);AccountDepth=s.Account.HighestResetDepth;
            foreach(var actor in s.Combat.Actors)if(!actor.IsHero&&catalog.Enemies.TryGetValue(actor.DefinitionId,out var enemy)&&!string.IsNullOrEmpty(enemy.BehaviorId.Value))HasBossMechanic=true;
            Location=Array.IndexOf(catalog.Locations.Keys.OrderBy(x=>x.Value,StringComparer.Ordinal).ToArray(),stage.LocationId)+1;
            Required=checked((int)StageTraversal.Required(s.Run,stage,s.Account));QueueSize=s.Run.PendingEquipment.Count;
            Active=s.Combat.Active;AutoPush=s.Run.AutoPush;TemporaryCarry=s.Run.TemporaryCarry;
            PendingEventsCount=s.Combat.PendingEvents.Count;
            StageCompleted=Endless?s.Run.EndlessLevel<=s.Run.EndlessCleared:s.Run.CompletedStages.Contains(s.Run.SelectedStageId);
            var location=catalog.Locations[stage.LocationId];int stageIndex=0;for(int i=0;i<location.StageIds.Count;i++)if(location.StageIds[i]==stage.Id)stageIndex=i;
            s.Run.StageRequiredClears.TryGetValue(stage.Id,out long clears);double fraction=Math.Min(1,(double)clears/Required);
            if(!Boss&&clears>0&&stage.EncounterIds.Count==stage.BaseRequiredEncounters)fraction=(StageTraversal.SourceIndex(stage,Required,clears-1)+1d)/stage.EncounterIds.Count;
            StageDepth=70*(Location-1)+(int)Math.Floor(1+69*Math.Min(1,(stageIndex+fraction)/location.ProgressStageCount));
            if(Endless)StageDepth=EndlessLevel;
            Phase=s.Combat.Boss.PhaseId.Value??"none";Exp=s.Run.Exp;Rp=s.Account.ResetPoints;
            foreach(var a in s.Combat.Actors)if(a.IsHero){Downed=a.Life==ActorLifeState.Downed;HeroHp=a.Hp;HeroMax=a.MaxHp;}else{EnemyHp=EnemyHp.Add(a.Hp);EnemyMax=EnemyMax.Add(a.MaxHp);}
            Powers=Array.AsReadOnly(s.Run.OwnedPowers.Select(x=>x.Value).OrderBy(x=>x,StringComparer.Ordinal).ToArray());
            Options=Array.AsReadOnly(s.Run.PendingPowerOffer.Select(x=>x.Value).ToArray());
            OfferId=Options.Count==0?"none":PowerChoiceIdentity.For(s.Run);
            OfferSource=s.Run.ActivePowerOfferMilestoneId.Value??"none";
            Carried=Array.AsReadOnly(s.Account.LastReset?.NewRunId==s.Run.RunId?s.Account.LastReset.Powers.Select(x=>x.Value).ToArray():Array.Empty<string>());
            Purchases=new ReadOnlyDictionary<string,long>(s.Run.PurchasedStats.ToDictionary(x=>x.Key.Value,x=>x.Value));
            ResetLevels=new ReadOnlyDictionary<string,long>(s.Account.ResetUpgrades.ToDictionary(x=>x.Key.Value,x=>x.Value));
            ulong candidate=s.Run.PendingEquipment.Count==0?0:s.Run.PendingEquipment[0];
            Gear=Array.AsReadOnly(full?s.Run.Inventory.Where(x=>x.InstanceId==candidate||s.Run.EquippedItems.ContainsValue(x.InstanceId)).Select(x=>x.Copy()).ToArray():Array.Empty<ItemInstanceState>());
            AffixValues=EmptyAffixValues;
            if(full&&Gear.Any(item=>item.AffixIds.Length>0))
            {
                var affixes=new Dictionary<string,GameNumber>();var generator=EquipmentAffixRules.AffixResolver(catalog);
                foreach(var item in Gear)for(int i=0;i<item.AffixIds.Length;i++)
                {
                    var modifier=EquipmentAffixRules.Amplify(generator.ResolveAffix(item.AffixIds[i],item.ItemLevel),s.Account);
                    if(catalog.Items[item.DefinitionId].Slot=="Weapon"&&s.Run.OwnedPowers.Contains(new ContentId("N35")))
                        modifier=CatalogHeroStatSnapshotProvider.ScaleWeaponBonus(modifier,item.WeaponKills);
                    affixes.Add(item.InstanceId+"/"+i,modifier.Amount);
                }
                AffixValues=new ReadOnlyDictionary<string,GameNumber>(affixes);
            }
            Slots=new ReadOnlyDictionary<string,ulong>(new Dictionary<string,ulong>(s.Run.EquippedItems));
            if(s.Run.EquippedItems.TryGetValue("Weapon",out ulong weapon))foreach(var item in s.Run.Inventory)if(item.InstanceId==weapon){WeaponKills=item.WeaponKills;break;}
            CollectionFactor=CollectionRules.Factor(s.Account,CollectionBonus.Exp);
            ResetFactor=ResetRules.ExpFactor(s.Account).ToBoundedDouble();ProgressFactor=ProgressExpRules.Factor(s.Account).ToBoundedDouble();
            double power=1;foreach(var id in s.Run.OwnedPowers)if(catalog.PowerExpModifiers.TryGetValue(id,out var modifier))power*=modifier.Multiplier.ToBoundedDouble();
            PowerFactor=power;BoostFactor=CombatBoostRules.Factor(s.Account).ToBoundedDouble();GearFactor=EquipmentAffixRules.ExpFactor(s.Run,catalog,s.Account).ToBoundedDouble();TotalFactor=CollectionFactor*ResetFactor*ProgressFactor*PowerFactor*BoostFactor*GearFactor*s.Account.Shop.BundleMultiplier.ToBoundedDouble();
            ProgressTier=s.Account.ProgressExpTier;AutoSell=s.Account.Shop.AutoSellBelowLevel;Shop=s.Account.Shop.Copy();
            Rewards=s.Account.Rewards.Copy();
            ResetEffects=new ReadOnlyDictionary<string,GameNumber>(full?s.Account.ResetTuning.Upgrades.ToDictionary(d=>d.Id,d=>ResetEffectValue.Resolve(s.Account,d,ResetRules.Level(s.Account,d.Id)).Value):new Dictionary<string,GameNumber>());
            if(full&&checkpoint&&catalog.Balance!=null)
            {
                var permanent=new CombatState();var resolver=new CatalogHeroStatSnapshotProvider(catalog,catalog.Balance);
                Primary=resolver.ReadPrimaryParameters(s.Run,permanent,s.Account);Derived=resolver.Resolve(s.Run,permanent,s.Account);
            }
            else Primary=Array.Empty<PrimaryParameterData>();
            Collections=Array.AsReadOnly(CollectionRules.All.Select(d=>new CollectionTransition(d.Id,CollectionRules.Counter(s.Account,d.Id),CollectionRules.Earned(s.Account,d),CollectionRules.Claimed(s.Account,d.Id),CollectionRules.SecondaryCounter(s.Account,d.Id))).ToArray());
        }
    }
    public readonly struct CollectionTransition
    {
        public readonly string Id;public readonly long Counter,Secondary;public readonly int Earned,Claimed;
        public CollectionTransition(string id,long counter,int earned,int claimed,long secondary=0){Id=id;Counter=counter;Earned=earned;Claimed=claimed;Secondary=secondary;}
    }
    public readonly struct CombatCounters
    {
        public readonly GameNumber Direct,Reactive,Dot,MaxHp,Heal;
        public readonly GameNumber Expense;
        public readonly long PeakP013,PeakP020;
        public readonly long EncounterEndedAt;
        public readonly GameNumber MinimumEnemyMaxHp;
        public readonly long Attempts,Hits,Incoming;
        public readonly IReadOnlyList<CombatLifeFact> Life;
        public readonly IReadOnlyList<string> Phases;
        public readonly IReadOnlyList<PhaseDamageCounter> PhaseDamage;
        public CombatCounters(CombatTimelineResult result,GameNumber enemyHpStart)
        {
            Direct=Reactive=Dot=MaxHp=Heal=GameNumber.Zero;Attempts=Hits=Incoming=0;
            Life=result.LifeFacts;Phases=result.SeenPhases;
            Expense=result.Combat.ExpensePaid;
            PeakP013=result.PeakP013;PeakP020=result.PeakP020;
            EncounterEndedAt=result.EncounterEndedAt;
            MinimumEnemyMaxHp=result.MinimumEnemyMaxHp;
            var segments=new List<PhaseDamageCounter>();PhaseDamageCounter segment=null;var hp=enemyHpStart;
            foreach(var v in result.Vitals)
            {
                if(v.Hero)continue;
                string phase=v.PhaseId??"none";
                if(segment==null||segment.Phase!=phase){segment=new PhaseDamageCounter(phase,hp);segments.Add(segment);}
                segment.Add(v);hp=segment.HpEnd;
                if(v.Healing)Heal=Heal.Add(v.Amount);
                else switch(v.Origin){case CombatEventOrigin.Periodic:Dot=Dot.Add(v.Amount);break;case CombatEventOrigin.Reactive:Reactive=Reactive.Add(v.Amount);break;case CombatEventOrigin.StateTransition:MaxHp=MaxHp.Add(v.Amount);break;default:Direct=Direct.Add(v.Amount);break;}
            }
            PhaseDamage=segments.AsReadOnly();
            foreach(var a in result.Attacks)
            {
                bool hero=false;foreach(var actor in result.Combat.Actors)if(actor.InstanceId==a.AttackerId)hero=actor.IsHero;
                if(hero){Attempts++;if(a.Result.Damage.ActualHpLost.CompareTo(GameNumber.Zero)>0)Hits++;}else if(a.Result.Damage.ActualHpLost.CompareTo(GameNumber.Zero)>0)Incoming++;
            }
        }
    }
    public sealed class PhaseDamageCounter
    {
        public string Phase {get;}public GameNumber HpStart {get;}public GameNumber HpEnd {get;private set;}
        public GameNumber MinHp {get;private set;}
        public GameNumber Direct {get;private set;}public GameNumber Reactive {get;private set;}public GameNumber Dot {get;private set;}public GameNumber MaxHp {get;private set;}public GameNumber Heal {get;private set;}
        internal PhaseDamageCounter(string phase,GameNumber start){Phase=phase;HpStart=HpEnd=MinHp=start;}
        internal void Add(CombatVitalFact v)
        {
            HpEnd=v.Healing?HpEnd.Add(v.Amount):HpEnd.Subtract(v.Amount);
            MinHp=GameNumber.Min(MinHp,HpEnd);
            if(v.Healing)Heal=Heal.Add(v.Amount);
            else switch(v.Origin){case CombatEventOrigin.Periodic:Dot=Dot.Add(v.Amount);break;case CombatEventOrigin.Reactive:Reactive=Reactive.Add(v.Amount);break;case CombatEventOrigin.StateTransition:MaxHp=MaxHp.Add(v.Amount);break;default:Direct=Direct.Add(v.Amount);break;}
        }
    }
    public readonly struct GameFactBatch
    {
        public readonly GameFactKind Kind;public readonly string OperationId;public readonly TelemetryFrame Before,After;
        public readonly GameCommand Command;public readonly CombatCounters Combat;public readonly ResetReceipt Reset;
        public readonly IReadOnlyList<string> Unlocked;
        public readonly AdvertisementRewards AdsBefore,AdsAfter;
        public readonly IReadOnlyList<ItemInstanceState> Items;
        public readonly IReadOnlyList<ulong> RetainedItems;
        public readonly GameNumber Cost;
        public readonly int OfferPool;
        public readonly GameNumber GrantedExp;
        public readonly long Skipped;
        public readonly bool NewLocationAccountFirst;
        public GameFactBatch(GameFactKind kind,string operation,TelemetryFrame before,TelemetryFrame after,GameCommand command,CombatCounters combat,ResetReceipt reset,IEnumerable<string> unlocked,AdvertisementRewards adsBefore,AdvertisementRewards adsAfter,IReadOnlyList<ItemInstanceState> items=null,GameNumber cost=default,int offerPool=0,GameNumber grantedExp=default,IEnumerable<ulong> retainedItems=null,long skipped=0,bool includeAds=true,bool newLocationAccountFirst=false)
        {Kind=kind;OperationId=operation;Before=before;After=after;Command=command;Combat=combat;Reset=reset;Unlocked=Array.AsReadOnly(unlocked.ToArray());AdsBefore=ProjectAds(adsBefore,includeAds);AdsAfter=ProjectAds(adsAfter,includeAds);Items=Array.AsReadOnly(items==null?Array.Empty<ItemInstanceState>():items.Select(x=>x.Copy()).ToArray());Cost=cost;OfferPool=offerPool;GrantedExp=grantedExp;RetainedItems=Array.AsReadOnly(retainedItems==null?Array.Empty<ulong>():retainedItems.ToArray());Skipped=skipped;NewLocationAccountFirst=newLocationAccountFirst;}
        static AdvertisementRewards ProjectAds(AdvertisementRewards value,bool details)=>details?value.Copy():new AdvertisementRewards{PaidSettlementSequence=value.PaidSettlementSequence,CombatBoostExpiresUtcTicks=value.CombatBoostExpiresUtcTicks};
    }
}
