using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class AccountState
    {
        public string ProfileId { get; }
        public TutorialProgress Tutorial { get; set; }
        public CollectionHistory CollectionHistory {get;internal set;}=new CollectionHistory();
        public AccountRewards Rewards { get; internal set; } = new AccountRewards();
        public ShopState Shop {get;internal set;}=new ShopState();
        public PetAccountState Pets { get; internal set; } = new PetAccountState();
        public SkinOwnershipState Skins { get; internal set; } = new SkinOwnershipState();
        public SkinBonusCatalog SkinBonuses { get; internal set; } = SkinBonusCatalog.Empty;
        public string SkinCatalogHash { get; internal set; }
        internal bool RestoredFromSave { get; set; }
        public Dictionary<string, SeasonProgressState> Seasons { get; } = new Dictionary<string, SeasonProgressState>(StringComparer.Ordinal);
        public ShopCatalog ShopCatalog {get;internal set;}=ShopCatalog.Baseline;
        public AdvertisementRewards Advertisements {get;internal set;}=new AdvertisementRewards();
        public HashSet<ContentId> DiscoveredStages { get; }
        public HashSet<ContentId> UnlockedPowers { get; }
        public Dictionary<ContentId, long> CollectionCounters { get; }
        public Dictionary<ContentId, long> CollectionClaims { get; }
        public long CompletedRunCount { get; internal set; }
        public HashSet<ContentId> StunnedBosses {get;} = new HashSet<ContentId>();
        public HashSet<ContentId> InterruptedEnemies {get;} = new HashSet<ContentId>();
        public string FirstArmoredRun {get; internal set;}
        public HashSet<ContentId> AccuracyBosses {get;} = new HashSet<ContentId>();
        public int DoubleHitEncounters {get; internal set;}
        public GameNumber TotalHpLost {get; internal set;}
        public int CleanVictories {get; internal set;}
        public ContentId FirstArmoredWeapon {get; internal set;}
        public int DebuffVictories { get; internal set; }
        public GameNumber CumulativeDamageTaken { get; internal set; }
        // Contiguous account awards D10..D(10*tier); factor is derived, never multiplied into saved state.
        public int EndlessBest { get; internal set; }
        public readonly HashSet<ContentId> SeenEnemyModels = new HashSet<ContentId>();
        public int ProgressExpTier { get; internal set; }
        public GameNumber ResetPoints { get; internal set; }
        public Dictionary<ContentId,long> ResetUpgrades { get; } = new Dictionary<ContentId,long>();
        public HashSet<ContentId> DefeatedBosses { get; } = new HashSet<ContentId>();
        // Highest original encounter slot proved online for each ordinary stage.
        public Dictionary<ContentId, long> OnlineStageSourceFrontier { get; } = new Dictionary<ContentId, long>();
        public bool HeroWasDowned { get; internal set; }
        public bool ResetUnlocked { get; internal set; }
        public ResetTuning ResetTuning {get;internal set;}=ResetTuning.Baseline;
        public string ResetTuningHash {get;internal set;}
        public int HighestResetDepth {get;internal set;}
        public ResetReceipt LastReset {get;internal set;}
        public AccountState(string profileId)
        {
            if (string.IsNullOrWhiteSpace(profileId)) throw new ArgumentException("Profile ID is required.", nameof(profileId));
            ProfileId = profileId;
            DiscoveredStages = new HashSet<ContentId>();
            UnlockedPowers = new HashSet<ContentId>();
            CollectionCounters = new Dictionary<ContentId, long>();
            CollectionClaims = new Dictionary<ContentId, long>();
        }
        private AccountState(AccountState other)
        {
            CollectionHistory=other.CollectionHistory.Copy();
            ProfileId = other.ProfileId; Rewards=other.Rewards.Copy(); Shop=other.Shop.Copy();ShopCatalog=other.ShopCatalog;Advertisements=other.Advertisements.Copy();
            Skins=other.Skins.Copy();SkinBonuses=other.SkinBonuses;SkinCatalogHash=other.SkinCatalogHash;
            Pets = other.Pets.Copy();
            RestoredFromSave=other.RestoredFromSave;
            foreach(var season in other.Seasons)Seasons.Add(season.Key,season.Value.Copy());
            CompletedRunCount = other.CompletedRunCount;
            Tutorial = other.Tutorial;
            CumulativeDamageTaken=other.CumulativeDamageTaken;
            EndlessBest = other.EndlessBest; SeenEnemyModels.UnionWith(other.SeenEnemyModels);
            TotalHpLost = other.TotalHpLost; DoubleHitEncounters = other.DoubleHitEncounters; StunnedBosses.UnionWith(other.StunnedBosses); InterruptedEnemies.UnionWith(other.InterruptedEnemies); FirstArmoredRun=other.FirstArmoredRun; AccuracyBosses.UnionWith(other.AccuracyBosses);CleanVictories = other.CleanVictories; FirstArmoredWeapon = other.FirstArmoredWeapon; DebuffVictories=other.DebuffVictories;ProgressExpTier=other.ProgressExpTier;
            ResetPoints=other.ResetPoints;HeroWasDowned=other.HeroWasDowned;ResetUnlocked=other.ResetUnlocked;
            ResetTuning=other.ResetTuning;ResetTuningHash=other.ResetTuningHash;
            HighestResetDepth=other.HighestResetDepth;LastReset=other.LastReset;
            foreach(var p in other.ResetUpgrades)ResetUpgrades.Add(p.Key,p.Value);
            foreach(var id in other.DefeatedBosses)DefeatedBosses.Add(id);
            foreach(var entry in other.OnlineStageSourceFrontier)OnlineStageSourceFrontier.Add(entry.Key,entry.Value);
            DiscoveredStages = new HashSet<ContentId>(other.DiscoveredStages);
            UnlockedPowers = new HashSet<ContentId>(other.UnlockedPowers);
            CollectionCounters = new Dictionary<ContentId, long>(other.CollectionCounters);
            CollectionClaims = new Dictionary<ContentId, long>(other.CollectionClaims);
        }
        internal AccountState Copy() => new AccountState(this);
    }

    public sealed class RunState
    {
        public string RulesetId { get; internal set; } = RunRulesetDefinition.StandardId;
        public string RulesetRevision { get; internal set; } = "1";
        public string RulesetHash { get; internal set; }
        public string ProgressScopeId { get; internal set; } = RunRulesetDefinition.StandardScope;
        public string SeasonId { get; internal set; }
        public int EndlessLevel { get; internal set; } = 1;
        public int EndlessCleared { get; internal set; }
        public string RunId { get; }
        public ContentId SelectedStageId { get; internal set; }
        public ContentId OfflineTargetStageId { get; internal set; }
        public bool AutoPush { get; internal set; }
        public GameNumber Exp { get; internal set; }
        public Dictionary<ContentId, long> PurchasedStats { get; }
        public GameNumber HealedBars {get; internal set;}
        public int BlockedStrikes {get; internal set;}
        public List<long> FeastExpiries {get;} = new List<long>();
        public List<long> RecentKills {get;} = new List<long>();
        public ulong BossWeaponInstance {get; internal set;}
        public ContentId BossWeaponStage {get; internal set;}
        public GameNumber HarvestCharge {get; internal set;}
        public int LowHealthKills {get; internal set;}
        public HashSet<ContentId> DefeatedDualPassiveEnemies { get; } = new HashSet<ContentId>();
        public HashSet<ContentId> CompletedStages { get; }
        public List<ContentId> CompletedStageOrder { get; }
        public Dictionary<ContentId, long> StageRequiredClears { get; }
        internal Dictionary<ContentId,long> FirstRunStageDrops { get; } = new Dictionary<ContentId,long>();
        public Dictionary<ContentId,long> StageEncounterRequirements { get; } = new Dictionary<ContentId,long>();
        public int HighestResetDepth { get; internal set; }
        public HashSet<ContentId> TriggeredMilestones { get; }
        public List<ContentId> PendingPowerChoiceMilestones { get; }
        public HashSet<ContentId> OwnedPowers { get; }
        public List<ContentId> PendingPowerOffer { get; }
        public ContentId ActivePowerOfferMilestoneId { get; internal set; }
        public List<ItemInstanceState> Inventory { get; }
        // Registry of equipped items and unresolved drops; not a player inventory.
        // Acquisition order is durable; the newest pending ID is offered first.
        public List<ulong> PendingEquipment { get; }
        public ulong NextItemSequence { get; set; } = 1;
        public Dictionary<ContentId,ContentId[]> BossPowerRolls {get;}=new Dictionary<ContentId,ContentId[]>();
        public HashSet<ulong> CarrySelection {get;}=new HashSet<ulong>(); public bool TemporaryCarry {get;internal set;} public Dictionary<string, ulong> EquippedItems { get; }
        public RunState(string runId, ContentId firstStage)
        {
            if (string.IsNullOrWhiteSpace(runId)) throw new ArgumentException("Run ID is required.", nameof(runId));
            RunId = runId; SelectedStageId = firstStage; AutoPush = true;
            PurchasedStats = new Dictionary<ContentId, long>();
            CompletedStages = new HashSet<ContentId>();
            CompletedStageOrder = new List<ContentId>();
            StageRequiredClears = new Dictionary<ContentId, long>();
            TriggeredMilestones = new HashSet<ContentId>();
            PendingPowerChoiceMilestones = new List<ContentId>();
            OwnedPowers = new HashSet<ContentId>();
            PendingPowerOffer = new List<ContentId>();
            Inventory = new List<ItemInstanceState>();
            PendingEquipment = new List<ulong>();
            EquippedItems = new Dictionary<string, ulong>(StringComparer.Ordinal);
        }
        private RunState(RunState other)
        {
            RulesetId=other.RulesetId;RulesetRevision=other.RulesetRevision;RulesetHash=other.RulesetHash;
            ProgressScopeId=other.ProgressScopeId;SeasonId=other.SeasonId;
            CarrySelection.UnionWith(other.CarrySelection);TemporaryCarry=other.TemporaryCarry;RunId = other.RunId; SelectedStageId = other.SelectedStageId; OfflineTargetStageId = other.OfflineTargetStageId; AutoPush = other.AutoPush; Exp = other.Exp;
            PurchasedStats = new Dictionary<ContentId, long>(other.PurchasedStats);
HealedBars = other.HealedBars; BlockedStrikes = other.BlockedStrikes;             FeastExpiries.AddRange(other.FeastExpiries); RecentKills.AddRange(other.RecentKills);
            BossWeaponInstance = other.BossWeaponInstance; BossWeaponStage = other.BossWeaponStage;
            HarvestCharge = other.HarvestCharge; LowHealthKills = other.LowHealthKills;
            DefeatedDualPassiveEnemies.UnionWith(other.DefeatedDualPassiveEnemies);
            CompletedStages = new HashSet<ContentId>(other.CompletedStages);
            CompletedStageOrder = new List<ContentId>(other.CompletedStageOrder);
            StageRequiredClears = new Dictionary<ContentId, long>(other.StageRequiredClears);
            foreach(var pair in other.FirstRunStageDrops)FirstRunStageDrops.Add(pair.Key,pair.Value);
            foreach(var p in other.StageEncounterRequirements)StageEncounterRequirements.Add(p.Key,p.Value);
            EndlessLevel=other.EndlessLevel; EndlessCleared=other.EndlessCleared;
            HighestResetDepth=other.HighestResetDepth;
            TriggeredMilestones = new HashSet<ContentId>(other.TriggeredMilestones);
            PendingPowerChoiceMilestones = new List<ContentId>(other.PendingPowerChoiceMilestones);
            OwnedPowers = new HashSet<ContentId>(other.OwnedPowers);
            PendingPowerOffer = new List<ContentId>(other.PendingPowerOffer);
            ActivePowerOfferMilestoneId = other.ActivePowerOfferMilestoneId;
            foreach(var roll in other.BossPowerRolls)BossPowerRolls.Add(roll.Key,(ContentId[])roll.Value.Clone());
            Inventory = new List<ItemInstanceState>(other.Inventory.Count);
            PendingEquipment = new List<ulong>(other.PendingEquipment);
            NextItemSequence = other.NextItemSequence;
            foreach (var item in other.Inventory) Inventory.Add(item.Copy());
            EquippedItems = new Dictionary<string, ulong>(other.EquippedItems, StringComparer.Ordinal);
        }
        internal RunState Copy() => new RunState(this);
    }

    public sealed class CombatState
    {
        // Session-local read-only view identity. Copies of the same fight share it; a new fight
        // (including a freshly restored session) gets another token. Not gameplay or save data.
        internal object InspectionIdentity { get; private set; } = new object();
        public CollectionCombatRecord Collections {get;internal set;}=new CollectionCombatRecord();
        public CombatState() { }
        public CombatState(ContentId encounterId, SimTime startTime, IEnumerable<ActorState> actors, bool active = true)
        {
            if (string.IsNullOrEmpty(encounterId.Value) || actors == null) throw new ArgumentException("Encounter and actors are required.");
            EncounterId = encounterId;
            Time = startTime;
            Active = active;
            var ids = new HashSet<ulong>();
            ulong highest = 0;
            foreach (var actor in actors)
            {
                if (actor == null || actor.InstanceId == 0 || !ids.Add(actor.InstanceId))
                    throw new ArgumentException("Encounter actors need unique nonzero instance IDs.", nameof(actors));
                Actors.Add(actor.Copy());
                highest = Math.Max(highest, actor.InstanceId);
            }
            if (Actors.Count == 0 || highest == ulong.MaxValue) throw new ArgumentException("Encounter actor set is invalid.", nameof(actors));
            NextActorSequence = highest + 1;
        }
        public ContentId EncounterId { get; internal set; }
        public SimTime Time { get; internal set; }
        public bool Active { get; internal set; }
        public bool IsResolving { get; internal set; }
        public List<ActorState> Actors { get; } = new List<ActorState>();
        public List<EffectInstanceState> Effects { get; } = new List<EffectInstanceState>();
        public Dictionary<ContentId, SimTime> PowerCooldowns { get; } = new Dictionary<ContentId, SimTime>();
        public List<ScheduledEvent> PendingEvents { get; } = new List<ScheduledEvent>();
        public List<ScheduledEvent> PausedEvents { get; } = new List<ScheduledEvent>();
        public SimTime DownedStartedAt { get; internal set; }
        public HeroDownedAttackClockPolicy DownedAttackPolicy { get; internal set; }
        public ulong NextScheduleSequence { get; internal set; } = 1;
        public ulong NextActorSequence { get; internal set; } = 1;
        public ulong NextEffectSequence { get; internal set; } = 1;
        public BossState Boss { get; internal set; } = new BossState();
        public int LowHealthKills { get; internal set; }
        public GameNumber HarvestCharge { get; internal set; }
        public GameNumber GuardBarrier { get; internal set; }
        public SimTime LastRevive {get; internal set;}
        public bool Revived {get; internal set;}
        public bool DuelStarted {get; internal set;}
        public bool FlashUsed {get; internal set;}
        public bool DoubleHitRecorded {get; internal set;}
        public int Stance {get; internal set;}
        public int PrecisionAttempts {get; internal set;}
        public SimTime DodgeStrikeReady {get; internal set;}
        public GameNumber BloodBarrier {get; internal set;}
        public GameNumber HealBarrier {get; internal set;}
        public GameNumber Overheal {get; internal set;}
        public GameNumber StartHp {get; internal set;}
        public GameNumber HealBars {get; internal set;}
        public GameNumber HarvestWallet {get; internal set;}
        public GameNumber ExpensePaid {get; internal set;}
        public bool LowHealthWindow {get; internal set;}
        public bool SurvivedBelowHalf {get; internal set;}
        public bool DeferralUsed {get; internal set;}
        public bool DeferredFatal {get; internal set;}
        public bool BoughtLife {get; internal set;}
        public SimTime DeferralUntil {get; internal set;}
        public long BelowHalfTime {get; internal set;}
        public List<long> FeastExpiries {get;} = new List<long>();
        public List<long> RecentKills {get;} = new List<long>();
        public SortedDictionary<long,GameNumber> DebtTicks {get;} = new SortedDictionary<long,GameNumber>();
        public int BlockedHits {get; internal set;}
        public bool StunnedBoss {get; internal set;}
        public bool BuffTrio {get; internal set;}
        public bool RevivedWeakened {get; internal set;}
        public bool HeroStunned {get; internal set;}
        public bool RetaliationSpent {get; internal set;}
        public bool EchoSpent {get; internal set;}
        public bool HeavyPhase {get; internal set;}
        public bool ReflectedSurvived {get; internal set;}
        public bool EnemyDebuffExpired {get; internal set;}
        public int MarkedDeaths {get; internal set;}
        public int Molts {get; internal set;}
        public int BuffCuts {get; internal set;}
        public int RepayRemaining {get; internal set;}
        public long InterceptCredit {get; internal set;}
        public ulong HeavyTarget {get; internal set;}
        public ulong EchoTarget {get; internal set;}
        public ContentId EchoEffect {get; internal set;}
        public GameNumber EchoDamage {get; internal set;}
        public GameNumber LargestHeroHitShare {get; internal set;}
        public GameNumber LargestSurvivedHitShare {get; internal set;}
        public int FuryEligibleAttacks { get; internal set; }
        public bool FuryLifeBroken { get; internal set; }
        public bool CoverReady { get; internal set; }
        public bool SurvivedHeavyHit { get; internal set; }
        public int HunterCharges { get; internal set; }
        public int ConsecutiveHits { get; internal set; }
        public int BestHitStreak { get; internal set; }
        public int OpeningAttacks { get; internal set; }
        public bool TookOpeningHit { get; internal set; }
        public int Momentum { get; internal set; }
        public ulong AimTarget { get; internal set; }
        public int AimMisses { get; internal set; }
        public int AimCharges { get; internal set; }
        public int SwingAttempts { get; internal set; }
        public int MirrorHits { get; internal set; }
        public bool EncounterRewardClaimed { get; internal set; }
        public HashSet<ulong> ExpCreditedEnemies { get; } = new HashSet<ulong>();
        internal HashSet<ulong> PetCreditedEnemies { get; set; }
        internal PetBattleState PetBattle { get; set; }
        public GameNumber ExpGrantedForKills { get; internal set; }
        public CombatState Copy()
        {
            var copy = new CombatState { InspectionIdentity=InspectionIdentity, EncounterId = EncounterId, Time = Time, Active = Active, IsResolving = IsResolving,
                NextScheduleSequence = NextScheduleSequence, NextActorSequence = NextActorSequence,
                Collections=Collections.Copy(), NextEffectSequence = NextEffectSequence, Boss = Boss.Copy(), LowHealthKills = LowHealthKills, HarvestCharge = HarvestCharge, GuardBarrier = GuardBarrier, Revived = Revived, LastRevive = LastRevive, DuelStarted = DuelStarted, FlashUsed = FlashUsed,
                DoubleHitRecorded = DoubleHitRecorded, Stance = Stance, PrecisionAttempts = PrecisionAttempts, DodgeStrikeReady = DodgeStrikeReady, BloodBarrier = BloodBarrier, HealBarrier = HealBarrier, Overheal = Overheal, StartHp = StartHp, HealBars = HealBars, HarvestWallet = HarvestWallet, ExpensePaid = ExpensePaid, LowHealthWindow = LowHealthWindow, SurvivedBelowHalf = SurvivedBelowHalf, DeferralUsed = DeferralUsed, DeferredFatal = DeferredFatal, BoughtLife = BoughtLife, DeferralUntil = DeferralUntil, BelowHalfTime = BelowHalfTime, BlockedHits = BlockedHits, StunnedBoss = StunnedBoss, BuffTrio = BuffTrio, RevivedWeakened = RevivedWeakened, HeroStunned = HeroStunned, RetaliationSpent = RetaliationSpent, EchoSpent = EchoSpent, HeavyPhase = HeavyPhase, ReflectedSurvived = ReflectedSurvived, EnemyDebuffExpired = EnemyDebuffExpired, MarkedDeaths = MarkedDeaths, Molts = Molts, BuffCuts = BuffCuts, RepayRemaining = RepayRemaining, InterceptCredit = InterceptCredit, HeavyTarget = HeavyTarget, EchoTarget = EchoTarget, EchoEffect = EchoEffect, EchoDamage = EchoDamage, LargestHeroHitShare = LargestHeroHitShare, LargestSurvivedHitShare = LargestSurvivedHitShare, FuryEligibleAttacks = FuryEligibleAttacks, FuryLifeBroken = FuryLifeBroken, CoverReady = CoverReady, SurvivedHeavyHit = SurvivedHeavyHit, HunterCharges = HunterCharges,
                ConsecutiveHits = ConsecutiveHits, BestHitStreak = BestHitStreak, OpeningAttacks = OpeningAttacks, TookOpeningHit = TookOpeningHit, Momentum = Momentum,
                AimTarget = AimTarget, AimMisses = AimMisses, AimCharges = AimCharges, SwingAttempts = SwingAttempts, MirrorHits = MirrorHits, EncounterRewardClaimed = EncounterRewardClaimed,
                ExpGrantedForKills = ExpGrantedForKills };
            copy.FeastExpiries.AddRange(FeastExpiries); copy.RecentKills.AddRange(RecentKills);
            foreach (var tick in DebtTicks) copy.DebtTicks.Add(tick.Key,tick.Value);
            copy.ExpCreditedEnemies.UnionWith(ExpCreditedEnemies);
            if (PetCreditedEnemies != null) copy.PetCreditedEnemies = new HashSet<ulong>(PetCreditedEnemies);
            copy.PetBattle = PetBattle?.Copy();
            copy.DownedStartedAt = DownedStartedAt;
            copy.DownedAttackPolicy = DownedAttackPolicy;
            foreach (var actor in Actors) copy.Actors.Add(actor.Copy());
            foreach (var effect in Effects) copy.Effects.Add(effect.Copy());
            foreach (var cooldown in PowerCooldowns) copy.PowerCooldowns.Add(cooldown.Key, cooldown.Value);
            copy.PendingEvents.AddRange(PendingEvents);
            copy.PausedEvents.AddRange(PausedEvents);
            return copy;
        }
    }

    public enum ActorLifeState { Alive, Downed, Reviving, Dead }
    public sealed class ActorState
    {
        public int EndlessLevel { get; internal set; }
        public ContentId VisualDefinitionId { get; internal set; }
        public ulong InstanceId { get; set; }
        public ContentId DefinitionId { get; set; }
        public bool IsHero { get; set; }
        public double DistanceFromHero { get; set; }
        public SimTime StunnedUntil { get; set; }
        public GameNumber Hp { get; set; }
        public GameNumber MaxHp { get; set; }
        public ActorLifeState Life { get; set; }
        public long AttackClockRevision { get; set; }
        public SimTime NextAttackAt { get; set; }
        public SimTime RegenAnchorAt { get; set; }
        public GameNumber RegenAnchorHp { get; set; }
        public SimTime SilencedUntil { get; internal set; }
        public bool SilenceApplied { get; internal set; }
        public bool DebuffedHero { get; internal set; }
        public int SealHits { get; internal set; }
        public ContentId SealedPassive { get; internal set; }
        public int ConnectedHits {get; internal set;}
        public int RepliesSinceHit {get; internal set;}
        public int RhythmAttempts {get; internal set;}
        public int AcidHits {get; internal set;}
        public int HitsAgainstHero {get; internal set;}
        public int DodgesByHero {get; internal set;}
        public bool CappedAccuracy {get; internal set;}
        public bool DodgedThree {get; internal set;}
        public bool HitThree {get; internal set;}
        public bool WasDodged {get; internal set;}
        public GameNumber BleedPacket {get; internal set;}
        public GameNumber ScarCap {get; internal set;}
        public int BleedTicks {get; internal set;}
        public bool InterruptedBuff {get; internal set;}
        public bool StunSpent {get; internal set;}
        public bool MarkedByHero {get; internal set;}
        public bool Breached { get; internal set; }
        public bool MissedThreeTimes { get; internal set; }
        public ContentId[] ExtraPowers {get;set;}=Array.Empty<ContentId>();
        public Dictionary<string,GameNumber> PowerAmounts {get;set;}=new Dictionary<string,GameNumber>();
        public Dictionary<string,long> PowerCounters {get;set;}=new Dictionary<string,long>();
        public Dictionary<ContentId,SimTime> PowerReady {get;set;}=new Dictionary<ContentId,SimTime>();
        public ActorState Copy(){var copy=(ActorState)MemberwiseClone();copy.ExtraPowers=(ContentId[])ExtraPowers.Clone();copy.PowerAmounts=new Dictionary<string,GameNumber>(PowerAmounts);copy.PowerCounters=new Dictionary<string,long>(PowerCounters);copy.PowerReady=new Dictionary<ContentId,SimTime>(PowerReady);return copy;}
    }
    public sealed class EffectInstanceState
    {
        public ulong InstanceId { get; set; }
        public ContentId DefinitionId { get; set; }
        public ulong SourceActorId { get; set; }
        public ulong OwnerActorId { get; set; }
        public SimTime CreatedAt { get; set; }
        public SimTime ExpiresAt { get; set; }
        public int Stacks { get; set; }
        public long Revision { get; set; }
        public EffectInstanceState Copy() => (EffectInstanceState)MemberwiseClone();
    }
    public sealed class BossState
    {
        public ContentId PhaseId { get; set; }
        public SimTime EnteredAt { get; set; }
        public long Counter { get; set; }
        public long TransitionRevision { get; set; }
        public BossState Copy() => (BossState)MemberwiseClone();
    }
    public sealed class ItemInstanceState
    {
        public ulong InstanceId { get; set; }
        public ContentId DefinitionId { get; set; }
        public long WeaponKills {get; internal set;}
        public int ItemLevel { get; set; }
        public GameNumber? SaleExp { get; set; }
        public ContentId[] AffixIds { get; set; } = Array.Empty<ContentId>();
        public bool Procedural { get; set; }
        public ItemRarity Rarity { get; set; }
        public bool Locked { get; set; }
        public ContentId SourceLocationId { get; set; }
        public ItemInstanceState Copy() => new ItemInstanceState { InstanceId = InstanceId, DefinitionId = DefinitionId,
            WeaponKills = WeaponKills, ItemLevel = ItemLevel, SaleExp = SaleExp, AffixIds = (ContentId[])AffixIds.Clone(), Procedural = Procedural,
            Rarity = Rarity, Locked = Locked, SourceLocationId = SourceLocationId };
    }
    public enum ItemRarity { None, Common, Uncommon, Rare, Epic, Legendary, Godlike, Unique }

    public sealed class RngStreamState
    {
        public ulong State { get; set; }
        public ulong Increment { get; set; }
        public RngStreamState Copy() => (RngStreamState)MemberwiseClone();
    }
    public sealed class SessionRandomState
    {
        public ulong RootSeed { get; set; }
        public RngStreamState Combat { get; set; } = new RngStreamState();
        public RngStreamState Loot { get; set; } = new RngStreamState();
        public RngStreamState Offers { get; set; } = new RngStreamState();
        public RngStreamState Offline { get; set; } = new RngStreamState();
        public SessionRandomState Copy() => new SessionRandomState { RootSeed = RootSeed, Combat = Combat.Copy(),
            Loot = Loot.Copy(), Offers = Offers.Copy(), Offline = Offline.Copy() };
        public static SessionRandomState Create(ulong rootSeed) => new SessionRandomState
        {
            RootSeed = rootSeed,
            Combat = Seed(rootSeed, "combat"), Loot = Seed(rootSeed, "loot"),
            Offers = Seed(rootSeed, "offers"), Offline = Seed(rootSeed, "offline")
        };
        private static RngStreamState Seed(ulong root, string id)
        {
            var random = new Pcg32(RandomSeeds.Derive(root, id), RandomSeeds.Derive(root, id + ".sequence"));
            return new RngStreamState { State = random.State, Increment = random.Increment };
        }
    }
    public sealed class OfflineAccountingState
    {
        public string AccountedThroughUtc { get; set; }
        public string Residual { get; set; } = "0";
        public string LastOperationId { get; set; }
        public bool Suspended { get; set; }
        public int FrozenCapSeconds {get;set;}=10800;
        public OfflineAccountingState Copy() => (OfflineAccountingState)MemberwiseClone();
    }

    public sealed class GameState
    {
        public AccountState Account { get; }
        public RunState Run { get; internal set; }
        public CombatState Combat { get; internal set; }
        public long Revision { get; internal set; }
        public bool RequiresVerifiedMigration { get; set; }
        internal bool RequiresRecoveryClockRefresh { get; set; }
        public VersionStamp Versions { get; }
        public SessionRandomState Random { get; internal set; }
        public OfflineAccountingState Offline { get; internal set; }
        public List<string> RecentOperationIds { get; } = new List<string>();
        public GameState(AccountState account, RunState run, CombatState combat, VersionStamp versions,
            SessionRandomState random, OfflineAccountingState offline)
        {
            Account = account ?? throw new ArgumentNullException(nameof(account));
            Run = run ?? throw new ArgumentNullException(nameof(run));
            Combat = combat ?? throw new ArgumentNullException(nameof(combat));
            Versions = versions;
            Random = random ?? throw new ArgumentNullException(nameof(random));
            Offline = offline ?? throw new ArgumentNullException(nameof(offline));
        }
        internal GameState Copy()
        {
            var copy = new GameState(Account.Copy(), Run.Copy(), Combat.Copy(), Versions, Random.Copy(), Offline.Copy()) { Revision = Revision };
            copy.RecentOperationIds.AddRange(RecentOperationIds);
            return copy;
        }
    }

    public abstract class GameCommand
    {
        public string OperationId { get; }
        public long ExpectedRevision { get; }
        protected GameCommand(string operationId, long expectedRevision)
        {
            if (string.IsNullOrWhiteSpace(operationId)) throw new ArgumentException("Operation ID is required.", nameof(operationId));
            OperationId = operationId;
            ExpectedRevision = expectedRevision;
        }
    }
    public sealed class SetAutoPushCommand : GameCommand
    {
        public bool Enabled { get; }
        public SetAutoPushCommand(string operationId, long expectedRevision, bool enabled) : base(operationId, expectedRevision) => Enabled = enabled;
    }
    public sealed class SelectStageCommand : GameCommand
    {
        public ContentId StageId { get; }
        public SelectStageCommand(string operationId, long expectedRevision, ContentId stageId) : base(operationId, expectedRevision) => StageId = stageId;
    }
    public sealed class SelectOfflineTargetCommand : GameCommand
    {
        public ContentId StageId { get; }
        public SelectOfflineTargetCommand(string operationId, long expectedRevision, ContentId stageId) : base(operationId, expectedRevision) => StageId = stageId;
    }
    public sealed class ChoosePowerCommand : GameCommand
    {
        public ContentId PowerId { get; }
        public string ExpectedOfferContext { get; }
        public ChoosePowerCommand(string operationId, long expectedRevision, ContentId powerId,string expectedOfferContext=null)
            : base(operationId, expectedRevision) { PowerId = powerId;ExpectedOfferContext=expectedOfferContext; }
    }
    public sealed class SetItemLockCommand : GameCommand
    {
        public ulong ItemInstanceId { get; }
        public bool Locked { get; }
        public SetItemLockCommand(string operationId, long expectedRevision, ulong itemInstanceId, bool locked)
            : base(operationId, expectedRevision) { ItemInstanceId = itemInstanceId; Locked = locked; }
    }
    public sealed class EquipItemCommand : GameCommand
    {
        public ulong ItemInstanceId { get; }
        public EquipItemCommand(string operationId, long expectedRevision, ulong itemInstanceId)
            : base(operationId, expectedRevision) => ItemInstanceId = itemInstanceId;
    }
    public sealed class UnequipItemCommand : GameCommand
    {
        public string Slot { get; }
        public UnequipItemCommand(string operationId, long expectedRevision, string slot)
            : base(operationId, expectedRevision) => Slot = slot;
    }
#if UNITY_EDITOR || DEBUG || DEVELOPMENT_BUILD
    public sealed class DevelopmentGrantCommand : GameCommand
    {
        public bool Crystals { get; }
        public long Amount { get; }
        public DevelopmentGrantCommand(string operationId,long revision,bool crystals,long amount)
            : base(operationId,revision){Crystals=crystals;Amount=amount;}
    }
#endif
    public sealed class BuyStatUpgradeCommand : GameCommand
    {
        public PrimaryStatKind Stat { get; }
        public long Count { get; }
        public string BuyMode {get;}
        public BuyStatUpgradeCommand(string operationId, long expectedRevision, PrimaryStatKind stat, long count = 1,string buyMode="count")
            : base(operationId, expectedRevision) { Stat = stat; Count = count;BuyMode=buyMode; }
    }
    public sealed class StartNewRunCommand : GameCommand
    {
        public string NewRunId { get; }
        public ulong RootSeed { get; }
        public DateTime StartedAtUtc { get; }
        public StartNewRunCommand(string operationId, long expectedRevision, string newRunId,
            ulong rootSeed, DateTime startedAtUtc) : base(operationId, expectedRevision)
        {
            if (string.IsNullOrWhiteSpace(newRunId)) throw new ArgumentException("New run ID is required.", nameof(newRunId));
            NewRunId = newRunId; RootSeed = rootSeed; StartedAtUtc = startedAtUtc.ToUniversalTime();
        }
    }

    // Live gear changes can alter HP and attack speed. Their combat transition is supplied explicitly.
    public interface IEquipmentTransitionPolicy
    {
        void Apply(GameState before, GameState after, string changedSlot);
    }

    // The selection rule is injected until normal offer size and weighting are authored.
    public interface IPowerOfferPolicy
    {
        IReadOnlyList<ContentId> CreateOffer(ProgressMilestone milestone,
            IReadOnlyList<ContentId> eligiblePowers, IRandomStream random);
    }

    public readonly struct PowerOfferResult
    {
        public bool Generated { get; }
        public long Revision { get; }
        public ContentId MilestoneId { get; }
        public IReadOnlyList<ContentId> Options { get; }
        public PowerOfferResult(bool generated, long revision, ContentId milestoneId, IReadOnlyList<ContentId> options)
        {
            Generated = generated; Revision = revision; MilestoneId = milestoneId; Options = options;
        }
    }

    public enum CommandStatus { Applied, AlreadyApplied, Rejected, Pending }
    public readonly struct CommandResult
    {
        public CommandStatus Status { get; }
        public long Revision { get; }
        public string Reason { get; }
        public CommandResult(CommandStatus status, long revision, string reason) { Status = status; Revision = revision; Reason = reason; }
    }

    public readonly struct SessionView
    {
        public long Revision { get; }
        public ContentId SelectedStageId { get; }
        public bool AutoPush { get; }
        public GameNumber Exp { get; }
        public bool EncounterActive { get; }
        public SessionView(GameState state)
        {
            Revision = state.Revision; SelectedStageId = state.Run.SelectedStageId;
            AutoPush = state.Run.AutoPush; Exp = state.Run.Exp; EncounterActive = state.Combat.Active;
        }
    }

    public readonly struct EncounterClearResult
    {
        public bool Applied { get; }
        public long Revision { get; }
        public GameNumber ExpGranted { get; }
        public IReadOnlyList<ItemInstanceState> ItemsGranted { get; }
        public IReadOnlyList<ProgressMilestone> Milestones { get; }
        public bool StageCompleted { get; }
        public bool LocationCompleted { get; }
        public ContentId SelectedStageId { get; }
        public EncounterClearResult(bool applied, long revision, GameNumber expGranted,
            IReadOnlyList<ItemInstanceState> itemsGranted, IReadOnlyList<ProgressMilestone> milestones,
            bool stageCompleted, ContentId selectedStageId, bool locationCompleted = false)
        {
            Applied = applied; Revision = revision; ExpGranted = expGranted;
            ItemsGranted = itemsGranted; Milestones = milestones;
            StageCompleted = stageCompleted; SelectedStageId = selectedStageId;
            LocationCompleted = locationCompleted;
        }
    }

    public readonly struct OfflineSettlementResult
    {
        public bool Applied { get; }
        public long Revision { get; }
        public ContentId StageId { get; }
        public long VirtualClears { get; }
        public GameNumber ExpGranted { get; }
        public int ItemsGranted { get; }
        public bool CapReached { get; }
        public OfflineSettlementResult(bool applied, long revision, ContentId stageId, long virtualClears,
            GameNumber expGranted, int itemsGranted, bool capReached)
        {
            Applied = applied; Revision = revision; StageId = stageId; VirtualClears = virtualClears;
            ExpGranted = expGranted; ItemsGranted = itemsGranted; CapReached = capReached;
        }
    }

    public sealed class EncounterRewardPlan
    {
        public GameNumber ExpGranted { get; }
        public IReadOnlyList<ItemInstanceState> Items { get; }
        internal int BaseItemCount { get; }
        public EncounterRewardPlan(GameNumber expGranted, IReadOnlyList<ItemInstanceState> items, int? baseItemCount = null)
        {
            if (expGranted.CompareTo(GameNumber.Zero) < 0) throw new ArgumentOutOfRangeException(nameof(expGranted));
            ExpGranted = expGranted;
            var copied = new List<ItemInstanceState>();
            if (items != null)
                foreach (var item in items)
                    copied.Add(item?.Copy() ?? throw new ArgumentException("Reward item is null.", nameof(items)));
            Items = copied.AsReadOnly();
            BaseItemCount = baseItemCount ?? Items.Count;
            if (BaseItemCount < 0 || BaseItemCount > Items.Count) throw new ArgumentOutOfRangeException(nameof(baseItemCount));
        }
    }

    // Owns approved loot rolls and reward modifiers. The session owns the atomic grant.
    public interface IEncounterRewardPolicy
    {
        EncounterRewardPlan Resolve(EncounterDefinition encounter, GameState snapshot, IRandomStream lootRandom);
    }

    // One writer. A rejected command never swaps in its draft or advances RNG.
    public sealed partial class GameSession
    {
        private GameState _state;
        private readonly ContentCatalog _catalog;
        private readonly RunRulesetCatalog _runRulesets;
        private readonly Dictionary<string,SeasonRewardCatalog> _seasonRewards=new Dictionary<string,SeasonRewardCatalog>(StringComparer.Ordinal);
        private readonly Func<DateTime?> _confirmedUtc;
        private bool _skinMigrationPending;
        private readonly SkinBonusCatalog _skinCatalog;
        private readonly StatAchievementUnlockPolicy _achievements;
        private readonly bool _progressExpAwards;
        private readonly bool _expandedStarterPool;
        private const int RecentOperationLimit = 1024;

        public GameSession(GameState state, ContentCatalog catalog,ResetTuning resetTuning=null,ShopCatalog shopCatalog=null,
             StatAchievementUnlockPolicy achievements=null,bool progressExpAwards=false,bool expandedStarterPool=false,
             RunRulesetCatalog runRulesets=null,Func<DateTime?> confirmedUtc=null,SkinBonusCatalog skinBonuses=null,
             IEnumerable<SeasonRewardCatalog> seasonRewards=null, PetCatalog petCatalog=null, Func<DateTime> petUtcNow=null)
        {
            _state = state?.Copy() ?? throw new ArgumentNullException(nameof(state));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _petCatalog = petCatalog;
            _petUtcNow = petUtcNow ?? (() => DateTime.UtcNow);
            if ((_state.Versions.Schema >= GameSnapshotDto.PetsSchemaVersion) != (_petCatalog != null))
                throw new IncompatibleSaveException("The pets catalog does not match the profile format.");
            if (_petCatalog != null)
            {
                _state.Account.Pets.Catalog = _petCatalog;
                _state.Account.Pets.Validate(_petCatalog);
            }
            _runRulesets=runRulesets??new RunRulesetCatalog(catalog);
            if(seasonRewards!=null)foreach(var rewards in seasonRewards)
            {
                if(rewards==null||_seasonRewards.ContainsKey(rewards.SeasonId))
                    throw new ArgumentException("Duplicate or missing seasonal reward catalog.",nameof(seasonRewards));
                _seasonRewards.Add(rewards.SeasonId,rewards);
            }
            foreach(var definition in _runRulesets.All)
                if(definition.SeasonId!=null &&
                    (!_seasonRewards.TryGetValue(definition.SeasonId,out var authoredRewards)||
                     authoredRewards.RulesetRevision!=definition.Revision||
                     authoredRewards.MechanicalHash!=definition.RewardHash))
                    throw new ArgumentException("Season route and reward revisions must resolve together.",nameof(seasonRewards));
            _confirmedUtc=confirmedUtc;
            _skinCatalog=skinBonuses??SkinBonusCatalog.Empty;
            string savedSkinHash = _state.Account.SkinCatalogHash;
            var priorSkins = _skinCatalog.PriorUnbonused(savedSkinHash);
            _state.Account.SkinBonuses = priorSkins ?? _skinCatalog;
            bool unissuedSkinCatalog = string.IsNullOrEmpty(savedSkinHash) ||
                (savedSkinHash == SkinBonusCatalog.Empty.MechanicalHash && _state.Account.Skins.Gameplay.Count == 0 &&
                 _state.Account.Skins.Paid.Count == 0);
            if (!unissuedSkinCatalog && priorSkins == null && savedSkinHash != _skinCatalog.MechanicalHash)
                throw new IncompatibleSaveException("Skin bonus catalog changed; explicit compatibility handling is required.");
            _skinMigrationPending = _state.Account.RestoredFromSave && (unissuedSkinCatalog || priorSkins != null) &&
                _skinCatalog.MechanicalHash != SkinBonusCatalog.Empty.MechanicalHash;
            if (!_skinMigrationPending)
            {
                _state.Account.SkinBonuses = _skinCatalog;
                _state.Account.SkinCatalogHash = _skinCatalog.MechanicalHash;
            }
            foreach(var id in _state.Account.Skins.Gameplay)
                if(!_state.Account.SkinBonuses.Contains(id))throw new IncompatibleSaveException("Owned skin definition is unavailable: "+id);
            foreach(var id in _state.Account.Skins.Paid)
                if(!_state.Account.SkinBonuses.Contains(id))throw new IncompatibleSaveException("Paid skin definition is unavailable: "+id);
            if(!_runRulesets.TryResolve(_state.Run.RulesetId,_state.Run.RulesetRevision,out var activeRuleset) ||
                activeRuleset.ProgressScopeId!=_state.Run.ProgressScopeId || activeRuleset.SeasonId!=_state.Run.SeasonId ||
                !string.IsNullOrEmpty(_state.Run.RulesetHash) && _state.Run.RulesetHash!=activeRuleset.MechanicalHash &&
                !IsPreviousWinterEggRuleset(_state.Run, activeRuleset))
                throw new IncompatibleSaveException("Active run ruleset revision is unavailable.");
            if(activeRuleset.SeasonId!=null &&
                (!_seasonRewards.TryGetValue(activeRuleset.SeasonId,out var activeRewards)||
                 activeRewards.RulesetRevision!=activeRuleset.Revision))
                throw new IncompatibleSaveException("Active season reward revision is unavailable.");
            _state.Run.RulesetHash=activeRuleset.MechanicalHash;
            _state.Account.Pets.ApplyMode(activeRuleset.Pets);
            if(achievements!=null && (!ReferenceEquals(achievements.Catalog,catalog) || state.Versions.Schema<7))
                throw new InvalidOperationException("Production achievements require their catalog and expansion schema.");
            _achievements=achievements;
            if(progressExpAwards && state.Versions.Schema<7)throw new InvalidOperationException("Progress requires expansion schema.");
            _progressExpAwards=progressExpAwards;
            _expandedStarterPool=expandedStarterPool;
            ProgressExpRules.Validate(_state.Account);
            if(resetTuning!=null)
            {
                if(!string.IsNullOrEmpty(_state.Account.ResetTuningHash)&&_state.Account.ResetTuningHash!=resetTuning.Hash)
                    throw new IncompatibleSaveException("Reset balance changed; explicit compatibility handling required.");
                _state.Account.ResetTuning=resetTuning;
            }
            if(!string.IsNullOrEmpty(_state.Account.ResetTuningHash)&&_state.Account.ResetTuningHash!=_state.Account.ResetTuning.Hash)
                throw new IncompatibleSaveException("Reset balance changed; explicit compatibility handling required.");
            _state.Account.ResetTuningHash=_state.Account.ResetTuning.Hash;
            ResetRules.Validate(_state.Account);
            _state.Account.Shop.Validate();CarryoverRules.Validate(_state);
            _state.Account.Advertisements.Validate(_state.Account.ProfileId,_state.Run.RunId);
            if(shopCatalog!=null)_state.Account.ShopCatalog=shopCatalog;
            ResetProgress.InitializeCurrentFacts(_state,_catalog);
            ReviewPowers.ReconcileUnlocks(_state, _catalog);
            var barrierOwner = _state.Combat.Actors.Find(actor => actor.IsHero);
            if (barrierOwner != null) HeroBarrierPool.Clamp(_state.Combat, barrierOwner, _state.Combat.Time);
            if (!_catalog.Stages.ContainsKey(_state.Run.SelectedStageId)) throw new ArgumentException("Initial stage is absent from catalog.", nameof(state));
            if(state.RequiresRecoveryClockRefresh&&_catalog.Balance!=null)
            {
                var hero=_state.Combat.Actors.Find(a=>a.IsHero&&a.Life==ActorLifeState.Downed);
                if(hero!=null)
                {
                    var revive=_state.Combat.PendingEvents.Find(e=>e.Kind==ScheduledEventKind.Revive&&e.Owner.Value==hero.InstanceId);
                    var stats=new CatalogHeroStatSnapshotProvider(_catalog,_catalog.Balance).Resolve(_state);
                    hero.RegenAnchorAt=_state.Combat.Time;
                    hero.RegenAnchorHp=hero.Hp;
                    new RelativeCombatClockAdjustment(_catalog.Balance,0,revive.PhasePriority).Apply(_state,_state,stats,stats);
                }
            }
        }

        public string CurrentProfileId => _state.Account.ProfileId;
        public bool OwnsNoAds => _state.Account.Shop.NoAdsOwned;
        public string CurrentRunId => _state.Run.RunId;
        public SessionView ReadView() => new SessionView(_state);

        public bool IsLocationCompleted(ContentId locationId)
        {
            if (!_catalog.Locations.TryGetValue(locationId, out var location)) return false;
            bool hasBoss = false;
            foreach (var stageId in location.StageIds)
                if (_catalog.Stages[stageId].IsBossStage)
                {
                    hasBoss = true;
                    if (!_state.Run.CompletedStages.Contains(stageId)) return false;
                }
            return hasBoss;
        }

        public bool IsAuthoredWorldCompleted()
        {
            if (_catalog.Locations.Count == 0) return false;
            foreach (var location in _catalog.CampaignLocations)
                if (!IsLocationCompleted(location.Id)) return false;
            return true;
        }

        // The timestamp is committed with the save when play is suspended. Repeated pause/quit
        // callbacks must use the original departure time, not restart the absence window.
        public void MarkOfflineDeparture(DateTime utcNow)
        {
            if (_state.Combat.IsResolving) throw new InvalidOperationException("Cannot suspend mid-action.");
            if (_state.Offline.Suspended) return;
            var draft = _state.Copy();
            var departure = utcNow.ToUniversalTime();
            if (!string.IsNullOrEmpty(draft.Offline.AccountedThroughUtc))
            {
                var accounted = DateTime.Parse(draft.Offline.AccountedThroughUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime();
                if (departure < accounted) departure = accounted;
            }
            draft.Offline.AccountedThroughUtc = departure.ToString("O", CultureInfo.InvariantCulture);
            ObservePetUtc(draft, departure);
            draft.Offline.FrozenCapSeconds=draft.Account.ShopCatalog.OfflineSeconds(draft.Account.Shop.Offline);
            draft.Offline.Suspended = true;
            draft.Revision = checked(draft.Revision + 1);
            _state = draft;
        }

        // All virtual clears use the build frozen at departure. The separate Offline RNG and
        // accounting timestamp advance in the same draft as EXP and item grants.
        public OfflineSettlementResult SettleOfflineReturn(DateTime utcNow, BalanceCatalog balance,
            IEncounterRewardPolicy rewardPolicy, decimal efficiencyModifier = 1m,Action<GameState> persist=null)
        {
            if (balance == null) throw new ArgumentNullException(nameof(balance));
            if (rewardPolicy == null) throw new ArgumentNullException(nameof(rewardPolicy));
            if (_state.Combat.IsResolving) throw new InvalidOperationException("Cannot settle offline rewards mid-action.");
            if (!_state.Offline.Suspended)
                return new OfflineSettlementResult(false, _state.Revision, default, 0, GameNumber.Zero, 0, false);
            DateTime now = utcNow.ToUniversalTime();
            if (string.IsNullOrEmpty(_state.Offline.AccountedThroughUtc))
            {
                var empty = _state.Copy();
                empty.Offline.AccountedThroughUtc = now.ToString("O", CultureInfo.InvariantCulture);
                ObservePetUtc(empty, now);
                empty.Offline.Suspended = false;
                empty.Revision = checked(empty.Revision + 1);
                persist?.Invoke(empty);
                _state = empty;
                return new OfflineSettlementResult(true, _state.Revision, default, 0, GameNumber.Zero, 0, false);
            }
            if (!DateTime.TryParse(_state.Offline.AccountedThroughUtc, CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out var through))
                throw new InvalidOperationException("Offline accounting timestamp is invalid.");
            through = through.ToUniversalTime();
            if (now <= through)
            {
                var empty = _state.Copy();
                // Keep the paid-through boundary when the wall clock moves backwards.
                empty.Offline.Suspended = false;
                empty.Revision = checked(empty.Revision + 1);
                persist?.Invoke(empty);
                _state = empty;
                return new OfflineSettlementResult(true, empty.Revision, default, 0, GameNumber.Zero, 0, false);
            }
            if (now - through < TimeSpan.FromSeconds(OfflineCalculator.MinimumAbsenceSeconds))
            {
                // End this absence without adding time to a prior offer or its residual.
                var shortAbsence = _state.Copy();
                shortAbsence.Offline.AccountedThroughUtc = now.ToString("O", CultureInfo.InvariantCulture);
                ObservePetUtc(shortAbsence, now);
                shortAbsence.Offline.Suspended = false;
                shortAbsence.Revision = checked(shortAbsence.Revision + 1);
                persist?.Invoke(shortAbsence);
                _state = shortAbsence;
                return new OfflineSettlementResult(true, shortAbsence.Revision, default, 0, GameNumber.Zero, 0, false);
            }
            var draft = _state.Copy();
            var frozen = draft.Copy();
            var pendingOffer=draft.Account.Advertisements.Offer;
            decimal pendingSeconds=pendingOffer?.EligibleSeconds??0m;
            decimal remainingCap=Math.Max(0m,draft.Offline.FrozenCapSeconds-pendingSeconds);
            decimal eligibleSeconds=Math.Min(remainingCap,Math.Max(0m,(now-through).Ticks/(decimal)TimeSpan.TicksPerSecond));
            var traversal=PlanOfflineTraversal(frozen,balance,eligibleSeconds);
            ApplyOfflineTraversal(draft,traversal);
            var stageId=string.IsNullOrEmpty(traversal.LastCompletedNormalStageId.Value)
                ?EndlessContent.IsStage(frozen.Run.SelectedStageId)&&frozen.Run.EndlessCleared>0
                    ?EndlessContent.StageId:OfflineCalculator.ChooseTarget(frozen.Run,_catalog)
                :traversal.LastCompletedNormalStageId;
            long clears = 0;
            bool capped = false;
            GameNumber exp = GameNumber.Zero;
            int itemCount = 0;
            var batch=new OfflineRewardBatch{StageId=stageId};
            OfflineCalculation farming = default;
            EncounterDefinition farmingEncounter = null;
            if (!string.IsNullOrEmpty(stageId.Value))
            {
                decimal residual = decimal.Parse(draft.Offline.Residual, NumberStyles.Float,
                    CultureInfo.InvariantCulture);
                var calculation = OfflineCalculator.Calculate(now-through, residual, efficiencyModifier, balance, remainingCap);
                farming = calculation;
                clears = calculation.VirtualClears;
                capped = calculation.CapReached;
                var stage = _catalog.Stages[stageId];
                var rewardSnapshot=frozen;
                ContentId rewardEncounterId=stage.EncounterIds[stage.EncounterIds.Count-1];
                if(EndlessContent.IsStage(stageId))
                {
                    rewardSnapshot=frozen.Copy();
                    rewardSnapshot.Combat=new CombatState();
                    rewardSnapshot.Run.EndlessLevel=draft.Run.EndlessCleared;
                    int maximum=rewardSnapshot.Run.EndlessLevel<=10||EndlessProgression.IsBossFloor(rewardSnapshot.Run.EndlessLevel)
                        ?1:rewardSnapshot.Run.EndlessLevel<=30?2:3;
                    foreach(var candidate in stage.EncounterIds)
                        if(_catalog.Encounters[candidate].EnemyIds.Count==maximum){rewardEncounterId=candidate;break;}
                }
                var encounter = _catalog.Encounters[rewardEncounterId];
                farmingEncounter = encounter;
                var random = Pcg32.Restore(draft.Random.Offline.State, draft.Random.Offline.Increment);
                for (long i = 0; i < clears; i++)
                {
                    var reward = rewardPolicy.Resolve(encounter, rewardSnapshot, random);
                    if (reward == null) throw new InvalidOperationException("Offline reward policy returned no plan.");
                    exp = exp.Add(reward.ExpGranted);
                    foreach (var item in reward.Items)
                    {
                        if (item.InstanceId != 0 || item.ItemLevel < 1 || !_catalog.Items.ContainsKey(item.DefinitionId) ||
                            item.AffixIds == null)
                            throw new InvalidOperationException("Offline reward policy returned an invalid item.");
                        ValidateItemAffixes(item, _catalog);
                        batch.Items.Add(item.Copy());
                        itemCount = checked(itemCount + 1);
                    }
                }
                draft.Random.Offline.State = random.State;
                batch.Clears=clears;
                draft.Offline.Residual = calculation.Residual.ToString(CultureInfo.InvariantCulture);
            }
            draft.Offline.LastOperationId = "offline:" + through.Ticks.ToString(CultureInfo.InvariantCulture) +
                ":" + now.Ticks.ToString(CultureInfo.InvariantCulture);
            GrantOfflineEggs(draft, frozen, traversal, farming, stageId, farmingEncounter, efficiencyModifier, balance,
                remainingCap, now - through);
            draft.Account.Advertisements.Settle(draft.Offline.LastOperationId,draft.Run.RunId,draft.Offline.FrozenCapSeconds,exp,clears>0);
            if(draft.Account.Advertisements.Offer!=null)
            {
                if(draft.Account.Advertisements.Offer.Sequence!=pendingOffer?.Sequence)
                    draft.Account.Advertisements.Offer.Exp=draft.Account.Advertisements.Offer.Exp.Add(frozen.Account.Advertisements.Offer?.Exp??GameNumber.Zero);
                draft.Account.Advertisements.Offer.EligibleSeconds=(frozen.Account.Advertisements.Offer?.EligibleSeconds??0m)+Math.Min(remainingCap,Math.Max(0m,(now-through).Ticks/(decimal)TimeSpan.TicksPerSecond));
                if(frozen.Account.Advertisements.Offer!=null)
                    draft.Account.Advertisements.Offer.Batches=frozen.Account.Advertisements.Offer.Copy().Batches;
                if(draft.Account.Advertisements.Attempt?.Pending==true&&draft.Account.Advertisements.Attempt.Placement=="offline.exp"&&pendingOffer!=null&&draft.Account.Advertisements.Offer.Sequence!=pendingOffer.Sequence)
                    draft.Account.Advertisements.Offer.IncludesPendingAttempt=true;
                if(batch.Clears>0||batch.Items.Count>0)draft.Account.Advertisements.Offer.Batches.Add(batch);
            }
            draft.Offline.AccountedThroughUtc = now.ToString("O", CultureInfo.InvariantCulture);
            ObservePetUtc(draft, now);
            draft.Offline.Suspended = false;
            draft.Revision = checked(draft.Revision + 1);
            var telemetryBefore = _state;
            persist?.Invoke(draft);
            _state = draft;
            PublishTelemetry(telemetryBefore,draft,IBM.Application.Telemetry.GameFactKind.OfflineOffer);
            return new OfflineSettlementResult(true, draft.Revision, stageId, clears, exp, itemCount, capped);
        }

        public PowerOfferResult GenerateNextPowerOffer(IPowerOfferPolicy policy = null)
        {
            var run = _state.Run;
            if (run.PendingPowerOffer.Count != 0)
                return new PowerOfferResult(false, _state.Revision, run.ActivePowerOfferMilestoneId,
                    run.PendingPowerOffer.ToArray());
            if (run.PendingPowerChoiceMilestones.Count == 0)
                return new PowerOfferResult(false, _state.Revision, default, Array.Empty<ContentId>());
            if(PersistenceRecoveryRequired)throw new SaveRecoveryRequiredException("Restore before generating an offer.");
            var draft = _state.Copy();
            ObserveDraft(draft);
            run=draft.Run;
            var milestone = FindMilestone(run.PendingPowerChoiceMilestones[0]);
            var eligible = EligiblePowers(draft, milestone,policy);
            if(eligible.Count==0)
                foreach(var credit in run.PendingPowerChoiceMilestones)
                {var next=FindMilestone(credit);var pool=EligiblePowers(draft,next,policy);if(pool.Count>0){milestone=next;eligible=pool;break;}}
            if (eligible.Count == 0)
            {
                if(!draft.Account.UnlockedPowers.SetEquals(_state.Account.UnlockedPowers))
                {draft.Revision=checked(draft.Revision+1);_state=draft;}
                return new PowerOfferResult(false, _state.Revision, milestone.Id, Array.Empty<ContentId>());
            }
            var random = Pcg32.Restore(draft.Random.Offers.State, draft.Random.Offers.Increment);
            IReadOnlyList<ContentId> proposed;
            if (_expandedStarterPool && milestone.Id.Value == "location-01.starter-choice")
            {
                if (policy == null) throw new InvalidOperationException("Starter Power choice needs an authored offer policy.");
                proposed = policy is WeightedPowerOfferPolicy starter
                    ? starter.CreateOffer(milestone, eligible.AsReadOnly(), random)
                    : policy.CreateOffer(milestone, eligible.AsReadOnly(), random);
            }
            else if (milestone.FixedOfferOptions.Count != 0) proposed = eligible;
            else
            {
                if (policy == null) throw new InvalidOperationException("Normal Power choice needs an authored offer policy.");
                proposed = policy is WeightedPowerOfferPolicy weighted
                    ? weighted.CreateOffer(milestone,eligible.AsReadOnly(),random,ResetRules.Level(draft.Account,"choices"))
                    : policy.CreateOffer(milestone, eligible.AsReadOnly(), random);
            }
            if (proposed == null || proposed.Count == 0)
                throw new InvalidOperationException("Offer policy returned no options despite an eligible pool.");
            var allowed = new HashSet<ContentId>(eligible);
            var unique = new HashSet<ContentId>();
            foreach (var option in proposed)
                if (!allowed.Contains(option) || !unique.Add(option))
                    throw new InvalidOperationException("Offer policy returned an ineligible or duplicate Power.");
            if (RequiresTutorialPower(draft, milestone.Id) && allowed.Contains(TutorialPower) && !unique.Contains(TutorialPower))
            {
                // Keep the production draw and its RNG consumption, reserving one slot for the guide.
                var tutorialOffer = proposed.ToArray();
                tutorialOffer[tutorialOffer.Length - 1] = TutorialPower;
                proposed = tutorialOffer;
            }
            draft.Run.PendingPowerOffer.AddRange(proposed);
            draft.Run.ActivePowerOfferMilestoneId = milestone.Id;
            draft.Random.Offers.State = random.State;
            draft.Revision = checked(draft.Revision + 1);
            var telemetryBefore = _state;
            _state = draft;
            PublishTelemetry(telemetryBefore,draft,IBM.Application.Telemetry.GameFactKind.PowerOffer,poolSize:eligible.Count);
            return new PowerOfferResult(true, draft.Revision, milestone.Id, draft.Run.PendingPowerOffer.ToArray());
        }

        internal static bool EnemyHasTag(EnemyDefinition enemy, string name)
        { foreach (var tag in enemy.Tags) if (tag == name) return true; return false; }

        private bool CanBuyPrimaryLevels(GameState state, int count)
        {
            foreach (PrimaryStatKind stat in Enum.GetValues(typeof(PrimaryStatKind)))
            {
                state.Run.PurchasedStats.TryGetValue(PrimaryStatProgression.Id(stat), out long bought);
                if (bought <= long.MaxValue-count && state.Run.Exp.CompareTo(StatPurchaseQuote.TotalCost(stat,bought,count,_catalog.Balance)) >= 0)
                    return true;
            }
            return false;
        }

        private void ReconcilePowerBuild(GameState before, GameState after)
        {
            if (!RequiresBuildTransition(after.Combat)) return;
            var balance = _catalog.Balance;
            int Priority(string id) => checked((int)balance.Require(new ContentId(id), BalanceValueKind.Integer).Number.ToBoundedDouble());
            var transition = new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(_catalog, balance),
                new RelativeCombatClockAdjustment(balance, Priority("gameplay.priority.attack"), Priority("gameplay.priority.revive")));
            transition.Apply(before, after, "power");
        }

        private long combatPresentationSequence;
        private static GameNumber KillShare(GameNumber budget, int total, int creditedBefore)
        {
            var denominator = GameNumber.FromInt64(total);
            var upper = budget.Multiply(GameNumber.FromInt64(creditedBefore + 1)).Divide(denominator);
            var lower = budget.Multiply(GameNumber.FromInt64(creditedBefore)).Divide(denominator);
            return upper.Subtract(lower);
        }
        public CombatTimelineResult AdvanceCombat(SimTime target, int maxEvents, ICombatStatsProvider stats,
            ICombatTargetPolicy targets, BalanceCatalog balance, int attackPriority, int revivePriority,
            HeroDownedAttackClockPolicy heroAttackPolicy, BossCycleController bossCycle = null,
            EffectLifetimeController effects = null, ICombatAttackModifierPolicy attackModifiers = null,
            ICombatReactionPolicy reactions = null, ITimedHitEffectPolicy timedHitEffects = null,
            IHitTakenActionPolicy hitTakenActions = null, IOnHitControlPolicy onHitControl = null,
            StatAchievementUnlockPolicy achievements = null)
        {
            achievements=achievements??_achievements;
            if(achievements!=null && (PersistenceRecoveryRequired || !ReferenceEquals(achievements.Catalog,_catalog)))
                throw new InvalidOperationException("Achievement advance requires a recovered session and its own catalog.");
            if(achievements!=null && achievements.IncludesCe07 && _state.Versions.Schema<7)
                throw new InvalidOperationException("Cumulative damage requires expansion save schema.");
            if (_state.Combat.IsResolving) throw new InvalidOperationException("A combat action is still resolving.");
            var draft = _state.Copy();
            draft.Combat.RecentKills.Clear(); draft.Combat.RecentKills.AddRange(draft.Run.RecentKills);
            draft.Combat.FeastExpiries.Clear(); draft.Combat.FeastExpiries.AddRange(draft.Run.FeastExpiries);
            draft.Combat.HarvestWallet = draft.Run.Exp;
            draft.Combat.ExpensePaid = GameNumber.Zero;
            draft.Combat.HealBars = draft.Run.HealedBars;
            draft.Combat.BlockedHits = draft.Run.BlockedStrikes;
            draft.Combat.HarvestCharge = draft.Run.HarvestCharge;
            draft.Combat.LowHealthKills = draft.Run.LowHealthKills;
            var combatStats = achievements?.BindCombatBuild(draft);
            var result = CombatTimeline.Advance(draft.Combat, draft.Random, target, maxEvents,
                stats, targets, balance, attackPriority, revivePriority, heroAttackPolicy,
                bossCycle, effects, attackModifiers, reactions, timedHitEffects, hitTakenActions,
                onHitControl,draft.Account,!_catalog.Stages[draft.Run.SelectedStageId].IsBossStage,
                achievements==null&&_petCatalog==null?null:(Action<CombatState,GameNumber>)((combat,incoming)=>
                {
                    draft.Combat=combat;
                    CreditPetKills(draft);
                    if(achievements!=null)
                    {
                        if(achievements.IncludesCe07)draft.Account.CumulativeDamageTaken=draft.Account.CumulativeDamageTaken.Add(incoming);
                        foreach(var id in achievements.NewlyEligible(draft,true,combatStats))draft.Account.UnlockedPowers.Add(id);
                    }
                }));
            var telemetryExpAward=GameNumber.Zero;
            result.PresentationRunId = draft.Run.RunId;
            result.PresentationSequence = ++combatPresentationSequence;
            draft.Combat = result.Combat;
            draft.Random = result.Random;
            var reviewHero = draft.Combat.Actors.Find(actor => actor.IsHero);
            if (ReviewPowers.Counter(reviewHero, ReviewPowers.AgileEarned) != 0)
                draft.Account.UnlockedPowers.Add(new ContentId("N86"));
            if (ReviewPowers.Counter(reviewHero, ReviewPowers.RhythmEarned) != 0)
                draft.Account.UnlockedPowers.Add(new ContentId("N87"));
            if (draft.Combat.SurvivedHeavyHit && _catalog.Powers.ContainsKey(new ContentId("N03")))
                draft.Account.UnlockedPowers.Add(new ContentId("N03"));
            if (draft.Combat.BestHitStreak == 12 && _catalog.Powers.ContainsKey(new ContentId("N07")))
                draft.Account.UnlockedPowers.Add(new ContentId("N07"));
            if (!draft.Combat.ExpensePaid.IsZero)
            {
                var beforePayment = draft.Run.OwnedPowers.Contains(new ContentId("N53")) ? draft.Copy() : null;
                draft.Run.Exp = draft.Run.Exp.Subtract(draft.Combat.ExpensePaid);
                if (beforePayment != null) ReconcilePowerBuild(beforePayment,draft);
            }
            draft.Run.RecentKills.Clear(); draft.Run.RecentKills.AddRange(draft.Combat.RecentKills);
            draft.Run.FeastExpiries.Clear(); draft.Run.FeastExpiries.AddRange(draft.Combat.FeastExpiries);
            if (draft.Run.RecentKills.Count >= 10 && _catalog.Powers.ContainsKey(new ContentId("N64")))
                draft.Account.UnlockedPowers.Add(new ContentId("N64"));
            draft.Run.HealedBars = draft.Combat.HealBars;
            draft.Run.BlockedStrikes = draft.Combat.BlockedHits;
            if (draft.Combat.StartHp.CompareTo(GameNumber.Zero) > 0 && draft.Combat.Overheal.CompareTo(draft.Combat.StartHp) >= 0 &&
                _catalog.Powers.ContainsKey(new ContentId("N11"))) draft.Account.UnlockedPowers.Add(new ContentId("N11"));
            if (draft.Run.HealedBars.CompareTo(GameNumber.FromInt64(10)) >= 0 && _catalog.Powers.ContainsKey(new ContentId("N20")))
                draft.Account.UnlockedPowers.Add(new ContentId("N20"));
            if (draft.Run.BlockedStrikes >= 10 && _catalog.Powers.ContainsKey(new ContentId("N40")))
                draft.Account.UnlockedPowers.Add(new ContentId("N40"));
            draft.Run.HarvestCharge = draft.Combat.HarvestCharge;
            draft.Run.LowHealthKills = draft.Combat.LowHealthKills;
            if (draft.Run.LowHealthKills >= 5 && _catalog.Powers.ContainsKey(new ContentId("N28")))
                draft.Account.UnlockedPowers.Add(new ContentId("N28"));
            var seal = new ContentId("N59");
            if (_catalog.Powers.ContainsKey(seal) && !draft.Account.UnlockedPowers.Contains(seal))
                foreach (var actor in draft.Combat.Actors)
                    if (!actor.IsHero && actor.Life == ActorLifeState.Dead &&
                        EnemyPowerRules.AuthoredPassives(_catalog.Enemies[actor.DefinitionId], actor).Count >= 2)
                    {
                        draft.Run.DefeatedDualPassiveEnemies.Add(actor.DefinitionId);
                        if (draft.Run.DefeatedDualPassiveEnemies.Count == 2) { draft.Account.UnlockedPowers.Add(seal); break; }
                    }
            foreach (var vital in result.Vitals)
                if (vital.Hero && !vital.Healing) {draft.Account.TotalHpLost = draft.Account.TotalHpLost.Add(vital.Amount);draft.Combat.Collections.HpLost=draft.Combat.Collections.HpLost.Add(vital.Amount);}
            if (_catalog.Powers.ContainsKey(new ContentId("N47")) && draft.Account.TotalHpLost.CompareTo(GameNumber.FromInt64(100000)) >= 0)
                draft.Account.UnlockedPowers.Add(new ContentId("N47"));
            if (!draft.Combat.DoubleHitRecorded && draft.Combat.Actors.Exists(a => a.RepliesSinceHit >= 2))
            {
                draft.Combat.DoubleHitRecorded = true;
                draft.Account.DoubleHitEncounters = Math.Min(20, draft.Account.DoubleHitEncounters + 1);
            }
            if (draft.Account.DoubleHitEncounters == 20 && _catalog.Powers.ContainsKey(new ContentId("N49")))
                draft.Account.UnlockedPowers.Add(new ContentId("N49"));
            if (draft.Combat.Actors.FindAll(a => a.ConnectedHits > 0).Count >= 3 && draft.Combat.Actors.Exists(a => a.IsHero && a.Life == ActorLifeState.Alive) &&
                _catalog.Powers.ContainsKey(new ContentId("N51"))) draft.Account.UnlockedPowers.Add(new ContentId("N51"));
            if (draft.Combat.BuffTrio)
            {
                if (_catalog.Powers.ContainsKey(new ContentId("N16"))) draft.Account.UnlockedPowers.Add(new ContentId("N16"));
                if (_catalog.Stages[draft.Run.SelectedStageId].IsBossStage && _catalog.Powers.ContainsKey(new ContentId("N54"))) draft.Account.UnlockedPowers.Add(new ContentId("N54"));
            }
            if (_catalog.Stages[draft.Run.SelectedStageId].IsBossStage && draft.Combat.StunnedBoss && draft.Account.StunnedBosses.Count < 3)
                draft.Account.StunnedBosses.Add(draft.Run.SelectedStageId);
            if (draft.Account.StunnedBosses.Count >= 3 && _catalog.Powers.ContainsKey(new ContentId("N08"))) draft.Account.UnlockedPowers.Add(new ContentId("N08"));
            if (draft.Combat.MarkedDeaths >= 2 && _catalog.Powers.ContainsKey(new ContentId("N18"))) draft.Account.UnlockedPowers.Add(new ContentId("N18"));
            foreach (var actor in draft.Combat.Actors)
                if (actor.InterruptedBuff && draft.Account.InterruptedEnemies.Count < 2) draft.Account.InterruptedEnemies.Add(actor.DefinitionId);
            if (draft.Account.InterruptedEnemies.Count >= 2 && _catalog.Powers.ContainsKey(new ContentId("N55"))) draft.Account.UnlockedPowers.Add(new ContentId("N55"));
            int dodged = 0;
            foreach (var enemy in draft.Combat.Actors)
            {
                if (enemy.IsHero) continue;
                if (enemy.WasDodged) dodged++;
                if (!_catalog.Stages[draft.Run.SelectedStageId].IsBossStage) continue;
                if (enemy.DodgedThree && _catalog.Powers.ContainsKey(new ContentId("N12"))) draft.Account.UnlockedPowers.Add(new ContentId("N12"));
                if (enemy.CappedAccuracy && draft.Account.AccuracyBosses.Count < 3) draft.Account.AccuracyBosses.Add(draft.Run.SelectedStageId);
            }
            if (dodged >= 3 && _catalog.Powers.ContainsKey(new ContentId("N56"))) draft.Account.UnlockedPowers.Add(new ContentId("N56"));
            if (draft.Account.AccuracyBosses.Count >= 2 && _catalog.Powers.ContainsKey(new ContentId("N44"))) draft.Account.UnlockedPowers.Add(new ContentId("N44"));
            if (draft.Account.AccuracyBosses.Count == 3 && _catalog.Powers.ContainsKey(new ContentId("N60"))) draft.Account.UnlockedPowers.Add(new ContentId("N60"));
            var inertia = new ContentId("A02");
            if (draft.Combat.OpeningAttacks == 6 && _catalog.Powers.ContainsKey(inertia))
                draft.Account.UnlockedPowers.Add(inertia);
            var aim = new ContentId("A03");
            if (_catalog.Powers.ContainsKey(aim))
                foreach (var actor in draft.Combat.Actors)
                    if (actor.MissedThreeTimes && actor.Life == ActorLifeState.Dead) draft.Account.UnlockedPowers.Add(aim);
            var swing = new ContentId("A01");
            if (_catalog.Powers.ContainsKey(swing) && !_catalog.Stages[draft.Run.SelectedStageId].IsBossStage)
                foreach (var action in result.Attacks)
                    if (action.HeroRemovedHalfMaxHp) { draft.Account.UnlockedPowers.Add(swing); break; }
            if (!draft.Combat.Active && _catalog.Stages[draft.Run.SelectedStageId].IsBossStage)
            {
                if (_catalog.Powers.ContainsKey(new ContentId("N53")) && CanBuyPrimaryLevels(draft,20)) draft.Account.UnlockedPowers.Add(new ContentId("N53"));
                if (_catalog.Powers.ContainsKey(new ContentId("N39")) && CanBuyPrimaryLevels(draft,100)) draft.Account.UnlockedPowers.Add(new ContentId("N39"));
            }
            if (!string.IsNullOrEmpty(draft.Combat.EncounterId.Value))
            {
                var encounter = _catalog.Encounters[draft.Combat.EncounterId];
                int count = 0;
                foreach (var actor in draft.Combat.Actors) if (!actor.IsHero) count++;
                if (count > 0)
                {
                    var budget = CatalogEncounterRewardPolicy.ComputeExp(encounter, draft, _catalog);
                    bool allKillsInThisStep = draft.Combat.ExpCreditedEnemies.Count == 0;
                    var oathWeapon = draft.Run.OwnedPowers.Contains(new ContentId("N35")) &&
                        draft.Run.EquippedItems.TryGetValue("Weapon", out var weaponId)
                            ? FindItem(draft.Run, weaponId) : null;
                    var priorBuild = ((oathWeapon != null && oathWeapon.WeaponKills < CatalogHeroStatSnapshotProvider.WeaponKillCap) ||
                        draft.Run.OwnedPowers.Contains(new ContentId("N53"))) &&
                        draft.Combat.Actors.Exists(a => !a.IsHero && a.Life == ActorLifeState.Dead && !draft.Combat.ExpCreditedEnemies.Contains(a.InstanceId))
                            ? draft.Copy() : null;
                    var stepAward = GameNumber.Zero;
                    var stepPetBonus = GameNumber.Zero;
                    foreach (var actor in draft.Combat.Actors)
                        if (!actor.IsHero && actor.Life == ActorLifeState.Dead && draft.Combat.ExpCreditedEnemies.Add(actor.InstanceId))
                        {
                            int creditedBefore = draft.Combat.ExpCreditedEnemies.Count - 1;
                            var expectedEarlier = budget.Multiply(GameNumber.FromInt64(creditedBefore))
                                .Divide(GameNumber.FromInt64(count));
                            var grantedEarlier = draft.Combat.ExpGrantedForKills.Add(stepAward);
                            var award = creditedBefore == count - 1 &&
                                grantedEarlier == expectedEarlier
                                ? budget.Subtract(grantedEarlier)
                                : KillShare(budget, count, creditedBefore);
                            if (oathWeapon != null && oathWeapon.WeaponKills < CatalogHeroStatSnapshotProvider.WeaponKillCap)
                                oathWeapon.WeaponKills++;
                            stepAward = stepAward.Add(award);
                            stepPetBonus = stepPetBonus.Add(PetKillExtraExperience(draft.Combat, actor.InstanceId, award));
                            draft.Revision = checked(draft.Revision + 1);
                        }
                    if (allKillsInThisStep && draft.Combat.ExpCreditedEnemies.Count == count)
                        stepAward = budget;
                    draft.Run.Exp = draft.Run.Exp.Add(stepAward.Add(stepPetBonus));
                    telemetryExpAward=telemetryExpAward.Add(stepAward.Add(stepPetBonus));
                    draft.Combat.ExpGrantedForKills = draft.Combat.ExpGrantedForKills.Add(stepAward);
                    if (priorBuild != null && !stepAward.IsZero) ReconcilePowerBuild(priorBuild, draft);
                }
            }
            CreditPetKills(draft);
            result.PetAbilityActivations = draft.Combat.PetBattle?.ActivationsSince(_state.Combat.PetBattle) ?? Array.Empty<ulong>();
            if(result.HeroWasDowned&&!draft.Account.HeroWasDowned){draft.Account.HeroWasDowned=true;draft.Revision=checked(draft.Revision+1);}
            foreach(var actor in draft.Combat.Actors)if(actor.IsHero&&actor.Life==ActorLifeState.Downed)draft.Account.HeroWasDowned=true;
            if(achievements!=null)
            {
                // Commit accounting with the scheduler/RNG, never ingest observer facts on decode.
                var eligible=achievements.NewlyEligible(draft,false,combatStats);
                foreach(var id in eligible)draft.Account.UnlockedPowers.Add(id);
                if(!draft.Account.UnlockedPowers.SetEquals(_state.Account.UnlockedPowers) || draft.Account.CumulativeDamageTaken!=_state.Account.CumulativeDamageTaken)
                    draft.Revision=checked(draft.Revision+1);
            }
            var telemetryBefore = _state;
            _state = draft;
            PublishTelemetry(telemetryBefore,draft,IBM.Application.Telemetry.GameFactKind.CombatStep, combat: result,grantedExp:telemetryExpAward);
            return result;
        }

        // Commits reward and traversal together only after the combat result is final.
        public EncounterClearResult ResolveEncounterClear(IEncounterRewardPolicy rewardPolicy = null)
        {
            if (_state.Combat.Active || _state.Combat.IsResolving)
                throw new InvalidOperationException("Encounter is not at a clear safe point.");
            if (_state.Combat.EncounterRewardClaimed)
                return new EncounterClearResult(false, _state.Revision, GameNumber.Zero,
                    Array.Empty<ItemInstanceState>(), Array.Empty<ProgressMilestone>(), false, _state.Run.SelectedStageId);
            bool hasHero = false, hasEnemy = false;
            foreach (var actor in _state.Combat.Actors)
            {
                if (actor.IsHero) hasHero = true;
                else
                {
                    hasEnemy = true;
                    if (actor.Life != ActorLifeState.Dead)
                        throw new InvalidOperationException("Encounter cannot clear while an enemy is alive.");
                }
            }
            if (!hasHero || !hasEnemy) throw new InvalidOperationException("Cleared encounter has no complete actor set.");
            var draft = _state.Copy();
            if (!_catalog.Stages.TryGetValue(draft.Run.SelectedStageId, out var stage) ||
                !Contains(stage.EncounterIds, draft.Combat.EncounterId))
                throw new InvalidOperationException("Cleared encounter is not part of the selected Stage.");
            CreditPetKills(draft);
            if (stage.IsBossStage && draft.Run.CompletedStages.Contains(stage.Id))
                throw new InvalidOperationException("Required Boss reward is once per run.");
            bool wasCompleted = draft.Run.CompletedStages.Contains(stage.Id);
            if (wasCompleted && !stage.IsBossStage &&
                draft.Combat.EncounterId != stage.EncounterIds[stage.EncounterIds.Count - 1])
                throw new InvalidOperationException("Repeat farming must use the Stage end reward profile.");
            var encounter = _catalog.Encounters[draft.Combat.EncounterId];
            bool needsPolicy = !string.IsNullOrEmpty(encounter.LootTableId.Value) ||
                _catalog.RewardProfiles.ContainsKey(encounter.Id) || draft.Run.OwnedPowers.Count != 0;
            if (needsPolicy && rewardPolicy == null)
                throw new NotSupportedException("Loot and Power reward modifiers need an installed reward policy.");
            var lootRandom = Pcg32.Restore(draft.Random.Loot.State, draft.Random.Loot.Increment);
            var catalogRewards=rewardPolicy as CatalogEncounterRewardPolicy;
            bool trackFirstRunDrops = catalogRewards!=null && !wasCompleted &&
                draft.Account.CompletedRunCount==0 && StageTraversal.UsesFirstRunLootMinimum(stage.Id);
            long earlierDrops=0;
            int minimumDrops=0;
            if(trackFirstRunDrops)
            {
                draft.Run.FirstRunStageDrops.TryGetValue(stage.Id,out earlierDrops);
                draft.Run.StageRequiredClears.TryGetValue(stage.Id,out long previousClears);
                if(previousClears+1==StageTraversal.Required(draft.Run,stage,draft.Account))
                    minimumDrops=StageTraversal.FirstRunItemMinimum-(int)earlierDrops;
            }
            var petLoot = draft.Combat.PetBattle?.Abilities.Count > 0 ? new PetEquipmentLoot(draft) : null;
            var reward = needsPolicy
                ? catalogRewards != null
                    ? catalogRewards.Resolve(encounter,draft.Copy(),lootRandom,minimumDrops,petLoot)
                    : rewardPolicy.Resolve(encounter, draft.Copy(), lootRandom)
                : new EncounterRewardPlan(encounter.ExpBudget.Multiply(CollectionRules.FactorNumber(draft.Account,CollectionBonus.Exp)).Multiply(ResetRules.ExpFactor(draft.Account)).Multiply(ProgressExpRules.Factor(draft.Account)).Multiply(CombatBoostRules.Factor(draft.Account)), Array.Empty<ItemInstanceState>());
            if (reward == null) throw new InvalidOperationException("Reward policy returned no plan.");
            petLoot?.Commit();
            var beforeWallet = draft.Run.OwnedPowers.Contains(new ContentId("N53")) ? draft.Copy() : null;
            var grantedItems = new List<ItemInstanceState>();
            foreach (var item in reward.Items)
            {
                if (item.InstanceId != 0 || item.ItemLevel < 1 || !(_catalog.Items.ContainsKey(item.DefinitionId)) ||
                    item.AffixIds == null || draft.Run.NextItemSequence == ulong.MaxValue)
                    throw new InvalidOperationException("Reward policy returned an invalid item instance.");
                ValidateItemAffixes(item, _catalog);
                var granted = item.Copy();
                granted.InstanceId = draft.Run.NextItemSequence++;
                granted.SourceLocationId = stage.LocationId;
                ReceiveEquipment(draft,granted);
                grantedItems.Add(granted.Copy());
            }
            if(trackFirstRunDrops&&reward.BaseItemCount>0)
                draft.Run.FirstRunStageDrops[stage.Id]=Math.Min(StageTraversal.FirstRunItemMinimum,earlierDrops+reward.BaseItemCount);
            draft.Random.Loot.State = lootRandom.State;
            // A clear pays only enemies that have no kill credit (for example, an
            // encounter restored from an older save). Earlier kill grants keep the
            // multiplier that was active when each enemy died.
            int enemyCount = 0;
            foreach (var actor in draft.Combat.Actors) if (!actor.IsHero) enemyCount++;
            var baseClearExp = catalogRewards != null && ReviewPowers.FastVictory(draft)
                ? CatalogEncounterRewardPolicy.ComputeExp(encounter, draft, _catalog) : reward.ExpGranted;
            // Tempo is settled at victory after the individual enemies have already paid their base EXP.
            var finalExp = reward.ExpGranted.Subtract(baseClearExp);
            var finalPetBonus = GameNumber.Zero;
            bool noEarlierCredits = draft.Combat.ExpCreditedEnemies.Count == 0;
            foreach (var actor in draft.Combat.Actors)
                if (!actor.IsHero && draft.Combat.ExpCreditedEnemies.Add(actor.InstanceId))
                {
                    var share = KillShare(baseClearExp, enemyCount, draft.Combat.ExpCreditedEnemies.Count - 1);
                    finalExp = finalExp.Add(share);
                    finalPetBonus = finalPetBonus.Add(PetKillExtraExperience(draft.Combat, actor.InstanceId, share));
                }
            if (noEarlierCredits) finalExp = reward.ExpGranted;
            draft.Run.Exp = draft.Run.Exp.Add(finalExp.Add(finalPetBonus));
            CreditAstralFortune(draft, stage, EndlessProgression.RewardDepth(encounter, draft));
            if (beforeWallet != null) ReconcilePowerBuild(beforeWallet, draft);
            draft.Combat.ExpGrantedForKills = draft.Combat.ExpGrantedForKills.Add(finalExp);
            CollectionRules.Credit(draft,stage,grantedItems);
            CollectionRules.Victory(draft,stage);
            var milestones = new List<ProgressMilestone>();
            bool stageCompleted = false;
            if (EndlessContent.IsStage(stage.Id))
            {
                var choice = EndlessProgression.PowerChoice;
                if (EndlessProgression.RewardDepth(encounter, draft) == choice.Point &&
                    draft.Run.TriggeredMilestones.Add(choice.Id))
                {
                    draft.Run.PendingPowerChoiceMilestones.Add(choice.Id);
                    milestones.Add(choice);
                }
                GrantPetMilestone(draft, "endless", EndlessProgression.RewardDepth(encounter, draft));
                EndlessProgression.Credit(draft);
                var beforeEndlessSkin=draft.Copy();
                if(GrantEndlessBaseSkin(draft))ReconcileSkinBuild(beforeEndlessSkin,draft);
                stageCompleted = true;
            }
            else if (stage.IsBossStage)
            {
                if(draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope)
                {
                if (_catalog.Powers.ContainsKey(new ContentId("N35")) && draft.Run.EquippedItems.TryGetValue("Weapon", out var weaponInstance))
                {
                    if (draft.Run.BossWeaponInstance == weaponInstance && draft.Run.BossWeaponStage != stage.Id)
                        draft.Account.UnlockedPowers.Add(new ContentId("N35"));
                    draft.Run.BossWeaponInstance = weaponInstance;
                    draft.Run.BossWeaponStage = stage.Id;
                }
                if (stage.IsBossStage && draft.Combat.Actors.Exists(a => !a.IsHero && EnemyHasTag(_catalog.Enemies[a.DefinitionId], "armored-boss")) &&
                    draft.Run.EquippedItems.TryGetValue("Weapon",out var equippedWeapon))
                {
                    var item = draft.Run.Inventory.Find(x => x.InstanceId == equippedWeapon);
                    if (item != null && CollectionRules.IsNamedItem(item.DefinitionId))
                    {
                        if (string.IsNullOrEmpty(draft.Account.FirstArmoredWeapon.Value))
                        { draft.Account.FirstArmoredWeapon = item.DefinitionId; draft.Account.FirstArmoredRun = draft.Run.RunId; }
                        else if (draft.Account.FirstArmoredWeapon != item.DefinitionId && draft.Account.FirstArmoredRun != draft.Run.RunId &&
                            _catalog.Powers.ContainsKey(new ContentId("N15"))) draft.Account.UnlockedPowers.Add(new ContentId("N15"));
                    }
                }
                var winner = draft.Combat.Actors.Find(a => a.IsHero);
                if (_catalog.Powers.ContainsKey(new ContentId("N06")) && winner.Hp.Multiply(GameNumber.FromInt64(4)).CompareTo(winner.MaxHp) < 0)
                    draft.Account.UnlockedPowers.Add(new ContentId("N06"));

                draft.Account.Rewards.Boss(draft.Run.RunId);
                draft.Account.DefeatedBosses.Add(stage.Id);
                if (_petCatalog != null) GrantPetMilestone(draft, "campaign", PetChapter(draft, stage));
                UnlockPetNestForBoss(draft, stage);
                var beforeBossSkin=draft.Copy();
                if(GrantBossBaseSkin(draft,stage))ReconcileSkinBuild(beforeBossSkin,draft);
                if (stage.Id == EndlessContent.GateId) ReviewPowers.UnlockAfterEndless(draft.Account, _catalog);
                }
                draft.Run.CompletedStages.Add(stage.Id);
                draft.Run.CompletedStageOrder.Add(stage.Id);
                CreditScopedProgress(draft,stage,1,1);
                if(_progressExpAwards&&draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope)ProgressExpRules.Credit(draft.Account,draft.Run.HighestResetDepth);
                stageCompleted = true;
            }
            else if (!wasCompleted)
            {
                draft.Run.StageRequiredClears.TryGetValue(stage.Id, out long previous);
                long next = checked(previous + 1);
                int required=StageTraversal.Required(draft.Run,stage,draft.Account);
                if (next > required)
                    throw new InvalidOperationException("Stage progress exceeds the authored requirement.");
                draft.Run.StageRequiredClears[stage.Id] = next;
                if(draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope)
                {
                    long sourceSlot=StageTraversal.SourceIndex(stage,required,next-1)+1L;
                    if(!draft.Account.OnlineStageSourceFrontier.TryGetValue(stage.Id,out var priorSlot)||sourceSlot>priorSlot)
                        draft.Account.OnlineStageSourceFrontier[stage.Id]=sourceSlot;
                }
                UnlockStrengthShopTutorial(draft, stage.Id, next);
                var location = _catalog.Locations[stage.LocationId];
                int index = IndexOf(location.StageIds, stage.Id);
                if (index < 0) throw new InvalidOperationException("Stage is absent from its Location order.");
                bool firstRun = draft.Account.CompletedRunCount == 0;
                // Full source catalogs use the very same selection as Prepare/BeginEncounter.
                // Shared-profile synthetic stages retain their original fractional progression.
                var crossed = stage.EncounterIds.Count == stage.BaseRequiredEncounters
                    ? LocationProgression.CrossedSourceSlots(location, index, stage.EncounterIds.Count,
                        previous == 0 ? 0 : StageTraversal.SourceIndex(stage, required, previous - 1) + 1,
                        StageTraversal.SourceIndex(stage, required, previous) + 1, firstRun)
                    : LocationProgression.Crossed(location, index, required, checked((int)next), firstRun);
                if(draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope||ActiveRuleset(draft.Run).UseLocationMilestones)
                foreach (var milestone in crossed)
                {
                    if (!draft.Run.TriggeredMilestones.Add(milestone.Id)) continue;
                    milestones.Add(milestone);
                    if (milestone.Kind == ProgressMilestoneKind.UnlockPower)
                        draft.Account.UnlockedPowers.Add(milestone.RewardId);
                    else if (milestone.Kind == ProgressMilestoneKind.PowerChoice)
                        draft.Run.PendingPowerChoiceMilestones.Add(milestone.Id);
                }
                CreditScopedProgress(draft,stage,required,next);
                // Payout above used the old factor. Award all crossed tiers with this clear.
                if(_progressExpAwards&&draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope)ProgressExpRules.Credit(draft.Account,draft.Run.HighestResetDepth);
                if (next == required)
                {
                    draft.Run.FirstRunStageDrops.Remove(stage.Id);
                    draft.Run.CompletedStages.Add(stage.Id);
                    draft.Run.CompletedStageOrder.Add(stage.Id);
                    stageCompleted = true;
                }
            }
            if(draft.Run.SeasonId!=null)
            {
                var route=ActiveRuleset(draft.Run);
                if(stageCompleted && stage.IsBossStage && !draft.Run.AutoPush)
                {
                    for(int i=route.IndexOf(stage.Id)-1;i>=0;i--)
                        if(!_catalog.Stages[route.RouteStageIds[i]].IsBossStage)
                        {draft.Run.SelectedStageId=route.RouteStageIds[i];break;}
                }
                else if(draft.Run.AutoPush && (stageCompleted||wasCompleted&&!stage.IsBossStage))
                {
                    ContentId next=stageCompleted?route.NextStage(stage.Id):default;
                    if(string.IsNullOrEmpty(next.Value))
                        foreach(var candidate in route.RouteStageIds)
                            if(!draft.Run.CompletedStages.Contains(candidate)&&IsAccessible(draft.Run,candidate))
                            {next=candidate;break;}
                    if(!string.IsNullOrEmpty(next.Value))draft.Run.SelectedStageId=next;
                }
            }
            else if (stageCompleted && stage.Id == EndlessContent.GateId && _catalog.Stages.ContainsKey(EndlessContent.StageId))
            {
                draft.Run.SelectedStageId = EndlessContent.StageId;
                draft.Account.DiscoveredStages.Add(EndlessContent.StageId);
            }
            else if (stageCompleted && stage.IsBossStage && !draft.Run.AutoPush)
            {
                // A completed Boss cannot be fought again. Manual progression returns to
                // the last repeatable stage in that location.
                var location = _catalog.Locations[stage.LocationId];
                int index = IndexOf(location.StageIds, stage.Id);
                if (index > 0) draft.Run.SelectedStageId = location.StageIds[index - 1];
            }
            if (draft.Run.SeasonId == null && !EndlessContent.IsStage(stage.Id) && (stageCompleted || wasCompleted && !stage.IsBossStage) && draft.Run.AutoPush)
            {
                var location = _catalog.Locations[stage.LocationId];
                int index = IndexOf(location.StageIds, stage.Id);
                if (wasCompleted && !stage.IsBossStage)
                {
                    // Re-enabling Auto Push from an older farm resumes the frontier.
                    foreach (var candidate in _catalog.CampaignLocations)
                        foreach (var id in candidate.StageIds)
                            if (IsAccessible(draft.Run, id) && !draft.Run.CompletedStages.Contains(id))
                            {
                                draft.Run.SelectedStageId = id;
                                draft.Account.DiscoveredStages.Add(id);
                                goto SelectedFrontier;
                            }
                    SelectedFrontier: ;
                }
                else if (index + 1 < location.StageIds.Count)
                {
                    draft.Run.SelectedStageId = location.StageIds[index + 1];
                    draft.Account.DiscoveredStages.Add(draft.Run.SelectedStageId);
                }
                else if(stage.IsBossStage)
                {
                    var next = AdjacentLocation(location.Id, true);
                    if(next != null && IsAccessible(draft.Run, next.StageIds[0]))
                    {
                        draft.Run.SelectedStageId = next.StageIds[0];
                        draft.Account.DiscoveredStages.Add(draft.Run.SelectedStageId);
                    }
                    else if(next == null)
                    {
                        draft.Run.AutoPush = false;
                        if (index > 0) draft.Run.SelectedStageId = location.StageIds[index - 1];
                    }
                }
            }
            if (draft.Combat.HeroStunned && _catalog.Powers.ContainsKey(new ContentId("N37"))) draft.Account.UnlockedPowers.Add(new ContentId("N37"));
            if (draft.Combat.RevivedWeakened && _catalog.Powers.ContainsKey(new ContentId("N17"))) draft.Account.UnlockedPowers.Add(new ContentId("N17"));
            if (draft.Combat.ReflectedSurvived && _catalog.Powers.ContainsKey(new ContentId("N58"))) draft.Account.UnlockedPowers.Add(new ContentId("N58"));
            if (draft.Combat.EnemyDebuffExpired && _catalog.Powers.ContainsKey(new ContentId("N25")))
            {
                draft.Account.CleanVictories = Math.Min(3,draft.Account.CleanVictories+1);
                if (draft.Account.CleanVictories == 3) draft.Account.UnlockedPowers.Add(new ContentId("N25"));
            }
            if (_catalog.Powers.ContainsKey(new ContentId("N48")) && draft.Combat.SurvivedBelowHalf)
                draft.Account.UnlockedPowers.Add(new ContentId("N48"));
            if (draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope && stage.IsBossStage && draft.Combat.Revived && _catalog.Powers.ContainsKey(new ContentId("N13")))
                draft.Account.UnlockedPowers.Add(new ContentId("N13"));
            if (draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope && stage.IsBossStage && draft.Combat.LowHealthWindow && _catalog.Powers.ContainsKey(new ContentId("N21")))
                draft.Account.UnlockedPowers.Add(new ContentId("N21"));
            if (draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope && stage.IsBossStage && draft.Combat.Revived && draft.Combat.Time.Microseconds - draft.Combat.LastRevive.Microseconds <= 10000000 &&
                _catalog.Powers.ContainsKey(new ContentId("N61"))) draft.Account.UnlockedPowers.Add(new ContentId("N61"));
            if (draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope && stage.IsBossStage && draft.Combat.Actors.Exists(actor => actor.ConnectedHits >= 10) && _catalog.Powers.ContainsKey(new ContentId("N63")))
                draft.Account.UnlockedPowers.Add(new ContentId("N63"));
            if (draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope && stage.IsBossStage && draft.Combat.Actors.Exists(actor => actor.HitThree) && _catalog.Powers.ContainsKey(new ContentId("N57")))
                draft.Account.UnlockedPowers.Add(new ContentId("N57"));
            if (_catalog.Powers.ContainsKey(new ContentId("N30")) && draft.Combat.Actors.Exists(actor => !actor.IsHero && actor.DebuffedHero))
            {
                draft.Account.DebuffVictories = Math.Min(10, draft.Account.DebuffVictories + 1);
                if (draft.Account.DebuffVictories == 10) draft.Account.UnlockedPowers.Add(new ContentId("N30"));
            }
            if (draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope && _catalog.Powers.ContainsKey(new ContentId("N42")) && draft.Combat.Effects.Exists(effect =>
                effect.DefinitionId.Value == "enemy.cast.slow" && effect.ExpiresAt.CompareTo(draft.Combat.Time) > 0))
                draft.Account.UnlockedPowers.Add(new ContentId("N42"));
            draft.Combat.EncounterRewardClaimed = true;
            ObserveDraft(draft);
            draft.Revision = checked(draft.Revision + 1);
            var telemetryBefore = _state;
            _state = draft;
            PublishTelemetry(telemetryBefore,draft,IBM.Application.Telemetry.GameFactKind.EncounterClear,items:grantedItems,grantedExp:finalExp);
            return new EncounterClearResult(true, draft.Revision, finalExp,
                grantedItems.AsReadOnly(), milestones.AsReadOnly(), stageCompleted, draft.Run.SelectedStageId,
                stage.IsBossStage && stageCompleted);
        }

        public void BeginEncounter(CombatState prepared, EffectLifetimeController effects = null, RngStreamState generationRandom = null)
        {
            if (prepared == null || !prepared.Active || prepared.EncounterRewardClaimed)
                throw new ArgumentException("A fresh active encounter is required.", nameof(prepared));
            if (_state.Combat.Active || (!string.IsNullOrEmpty(_state.Combat.EncounterId.Value) &&
                !_state.Combat.EncounterRewardClaimed))
                throw new InvalidOperationException("Previous encounter is still active or has an unclaimed reward.");
            if (prepared.Time.CompareTo(_state.Combat.Time) < 0)
                throw new InvalidOperationException("Encounter cannot rewind simulation time.");
            foreach (var actor in _state.Combat.Actors)
                if (actor.IsHero && actor.Life != ActorLifeState.Alive)
                    throw new InvalidOperationException("The hero must revive before the next encounter.");
            var stage = _catalog.Stages[_state.Run.SelectedStageId];
            if (stage.IsBossStage && _state.Run.CompletedStages.Contains(stage.Id))
                throw new InvalidOperationException("Required Boss cannot be farmed again in this run.");
            ContentId expected;
            if (EndlessContent.IsStage(stage.Id))
            { if (!stage.EncounterIds.Contains(prepared.EncounterId)) throw new InvalidOperationException("Unknown endless encounter."); expected = prepared.EncounterId; }
            else if (stage.IsBossStage) expected = stage.EncounterIds[0];
            else if (_state.Run.CompletedStages.Contains(stage.Id)) expected = stage.EncounterIds[stage.EncounterIds.Count - 1];
            else
            {
                _state.Run.StageRequiredClears.TryGetValue(stage.Id, out long completed);
                int required=StageTraversal.Required(_state.Run,stage,_state.Account);
                if (completed < 0 || completed >= required)
                    throw new InvalidOperationException("Invalid current Stage progress.");
                if (stage.EncounterIds.Count == 1) expected = stage.EncounterIds[0];
                else if (stage.EncounterIds.Count == stage.BaseRequiredEncounters)
                    expected = stage.EncounterIds[StageTraversal.SourceIndex(stage,required,completed)];
                else throw new InvalidOperationException("Stage encounter profiles must be one shared profile or one per required clear.");
            }
            if (prepared.EncounterId != expected)
                throw new InvalidOperationException("Prepared encounter is not the current Stage reward/combat profile.");
            var expectedEnemies = new List<ContentId>(_catalog.Encounters[expected].EnemyIds);
            var actualEnemies = new List<ContentId>();
            int heroCount = 0;
            foreach (var actor in prepared.Actors)
            {
                if (actor.Life != ActorLifeState.Alive)
                    throw new InvalidOperationException("New encounter contains a nonliving actor.");
                if (actor.IsHero) heroCount++;
                else actualEnemies.Add(actor.DefinitionId);
            }
            expectedEnemies.Sort(); actualEnemies.Sort();
            if (heroCount != 1 || expectedEnemies.Count != actualEnemies.Count)
                throw new InvalidOperationException("Prepared encounter actor count differs from content.");
            for (int i = 0; i < expectedEnemies.Count; i++)
                if (expectedEnemies[i] != actualEnemies[i])
                    throw new InvalidOperationException("Prepared encounter enemy differs from content.");
            var draft = _state.Copy();
            bool carry = EffectLifetimeController.HasPersistentHeroState(_state.Combat);
            if(!stage.IsBossStage&&!draft.Run.StageEncounterRequirements.ContainsKey(stage.Id))
                draft.Run.StageEncounterRequirements[stage.Id]=StageTraversal.Required(draft.Run,stage,draft.Account);
            foreach (var effect in _state.Combat.Effects)
                foreach (var actor in _state.Combat.Actors)
                    if (actor.IsHero && effect.OwnerActorId == actor.InstanceId &&
                        effect.ExpiresAt.CompareTo(prepared.Time) > 0)
                        carry = true;
            if (carry && effects == null)
                throw new NotSupportedException("A timed-effect controller is required to carry hero buffs.");
            if (generationRandom != null) draft.Random.Combat = generationRandom.Copy();
            EnemyPowerRules.Record(_catalog,draft.Run,prepared);
            draft.Combat = carry ? effects.CarryHeroEffects(_state.Combat, prepared, draft.Run, draft.Account) : prepared.Copy();
            PetBattleState.Sync(draft.Combat, draft.Account.Pets);
            if (draft.Combat.PetBattle?.Abilities.Count > 0)
                HeroBarrierPool.Clamp(draft.Combat, draft.Combat.Actors.Find(actor => actor.IsHero), draft.Combat.Time);
            foreach (var actor in prepared.Actors) if (!actor.IsHero && !EndlessContent.IsEnemy(actor.DefinitionId)) draft.Account.SeenEnemyModels.Add(actor.DefinitionId);

            foreach (var cooldown in _state.Combat.PowerCooldowns)
                if (cooldown.Value.CompareTo(prepared.Time) > 0)
                    draft.Combat.PowerCooldowns[cooldown.Key] = cooldown.Value;
            ObserveDraft(draft);
            draft.Revision = checked(draft.Revision + 1);
            var telemetryBefore = _state;
            _state = draft;
            PublishTelemetry(telemetryBefore,draft,IBM.Application.Telemetry.GameFactKind.EncounterStart);
        }
        public GameState CaptureAtSafePoint()
        {
            if (_state.Combat.IsResolving) throw new InvalidOperationException("Cannot capture mid-action.");
            return _state.Copy();
        }

        public CommandResult Execute(GameCommand command, IEquipmentTransitionPolicy equipmentTransition = null,
            BalanceCatalog purchaseBalance = null, IPrimaryStatTransitionPolicy primaryStatTransition = null)
        {
            if(PersistenceRecoveryRequired)throw new SaveRecoveryRequiredException("Restore a new session before continuing.");
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (_state.RecentOperationIds.Contains(command.OperationId)) return new CommandResult(CommandStatus.AlreadyApplied, _state.Revision, "DuplicateOperation");
            if (!(command is CarrySelectionCommand) && !(command is PurchaseShopCommand) && !(command is AdvertisementCommand) && !(command is StartAdvertisementCommand) && command.ExpectedRevision != _state.Revision) return new CommandResult(CommandStatus.Rejected, _state.Revision, "StaleRevision");
            if(command is PurchaseResetUpgradeCommand resetRequest && !readyResetQuote.HasValue)
                return BeginResetPurchase(resetRequest,equipmentTransition,purchaseBalance,primaryStatTransition);
            var draft = _state.Copy();
            string reason = Apply(draft, command, equipmentTransition, purchaseBalance, primaryStatTransition,out var confirmedTelemetryCost);
            if (reason != null) return new CommandResult(CommandStatus.Rejected, _state.Revision, reason);
            ApplyTutorialProgress(draft, command);
            if (draft.Run.BossWeaponInstance != 0 &&
                (!draft.Run.EquippedItems.TryGetValue("Weapon", out var currentWeapon) || currentWeapon != draft.Run.BossWeaponInstance))
            {
                draft.Run.BossWeaponInstance = 0;
                draft.Run.BossWeaponStage = default;
            }
            ObserveDraft(draft);
            draft.Revision = checked(draft.Revision + 1);
            draft.Run.CarrySelection.RemoveWhere(id=>!draft.Run.EquippedItems.ContainsValue(id));CarryoverRules.Validate(draft);draft.RecentOperationIds.Add(command.OperationId);
            if (draft.RecentOperationIds.Count > RecentOperationLimit) draft.RecentOperationIds.RemoveAt(0);
            var telemetryBefore = _state;
            _state = draft;
            PublishTelemetry(telemetryBefore,draft,IBM.Application.Telemetry.GameFactKind.Command, command: command,
                confirmedCost:command is PurchaseResetUpgradeCommand?readyResetQuote?.Cost??GameNumber.Zero:confirmedTelemetryCost);
            return new CommandResult(CommandStatus.Applied, _state.Revision, "");
        }

        private string Apply(GameState draft, GameCommand command, IEquipmentTransitionPolicy equipmentTransition,
            BalanceCatalog purchaseBalance, IPrimaryStatTransitionPolicy primaryStatTransition,out GameNumber confirmedTelemetryCost)
        {
            confirmedTelemetryCost=GameNumber.Zero;
            if (command is PetCommand pet) return ApplyPet(draft, pet);
            if(command is AcknowledgeTutorialCommand tutorial)return AcknowledgeTutorial(draft,tutorial);
            if(command is EquipSkinCommand skinEquip)return draft.Account.Skins.Equip(skinEquip.SkinId)?null:"SkinNotOwned";
            if(command is MarkSkinViewedCommand skinViewed)
            {
                if(!draft.Account.Skins.Owns(skinViewed.SkinId))return "SkinNotOwned";
                draft.Account.Skins.MarkViewed(skinViewed.SkinId);return null;
            }
            if(command is ClaimDeveloperGiftCommand)return ClaimDeveloperGift(draft);
            if(command is SetAutoSellLevelCommand autoSell)return SetAutoSellLevel(draft,autoSell);
            if(command is CarrySelectionCommand carry)return SelectCarry(draft,carry);if(command is PurchaseShopCommand shop)return PurchaseShop(draft,shop,equipmentTransition);
            if(command is CreditVerifiedCrystalPurchaseCommand crystals)
                return ApplyVerifiedCrystalPurchase(draft,crystals.Purchase);
            if(command is ActivateNoAdsCommand noAds)
            {
                if(noAds.Entitlement.ProfileId!=draft.Account.ProfileId || noAds.Entitlement.ProductId!=NoAdsBilling.ProductId)return "PurchaseMismatch";
                if(draft.Account.Shop.NoAdsOwned)return "AlreadyOwned";
                draft.Account.Shop.NoAdsOwned=true;
                return null;
            }
            if(command is StartAdvertisementCommand adStart)return StartAdvertisement(draft,adStart,equipmentTransition);
            if(command is ExpireCombatBoostCommand boostTime)return ExpireCombatBoost(draft,boostTime);
            if(command is AdvertisementCommand ad)return ApplyAdvertisement(draft,ad,equipmentTransition);
            if(command is ClaimOfflineRewardCommand offlineClaim)return ClaimOfflineReward(draft,offlineClaim);
            if(command is RewardTimeCommand rewardTime)return ApplyRewardTime(draft,rewardTime);
            if(command is FarmStageCommand farmStage)return FarmStage(draft,farmStage,purchaseBalance);
            if(command is ConfirmResetCommand confirmedReset)
                return draft.Account.Advertisements.Pending?"AdPending":draft.Account.Advertisements.Offer!=null?"OfflineRewardPending":ConfirmReset(draft,confirmedReset,purchaseBalance);
            if(command is AcknowledgeResetResultCommand receipt)return AcknowledgeReset(draft,receipt);
            if(command is RefundResetUpgradesCommand refund)return RefundResetUpgrades(draft,refund.RunId,equipmentTransition,true);
            if(command is PurchaseResetUpgradeCommand resetPurchase)return PurchaseReset(draft,resetPurchase,equipmentTransition,purchaseBalance);
            if(command is ResolveEquipmentCommand decision)return ResolveEquipment(draft,decision,equipmentTransition);
            if(command is ClaimCollectionCommand claim)return Claim(draft,claim,primaryStatTransition,purchaseBalance);
            if (command is StartNewRunCommand reset)
            {
                // Low-level lifecycle primitive retained for isolated legacy simulations.
                // Production voluntary resets use ConfirmResetCommand and durable receipts.
                if(draft.Account.Advertisements.Pending)return "AdPending";
                if(draft.Account.Advertisements.Offer!=null)return "OfflineRewardPending";
                draft.Account.Advertisements.Offer=null;
                if (reset.NewRunId == draft.Run.RunId) return "RunIdNotNew";
                if (draft.Account.CompletedRunCount == long.MaxValue) return "RunCountLimit";
                draft.Account.CompletedRunCount++;
                draft.Account.LastReset=null;
                draft.Account.DiscoveredStages.Add(_catalog.StartingStageId);
                draft.Run = new RunState(reset.NewRunId, _catalog.StartingStageId)
                    {RulesetHash=_runRulesets.Standard.MechanicalHash};
                draft.Account.Pets.ApplyMode(_runRulesets.Standard.Pets);
                draft.Combat = new CombatState();
                draft.Random = SessionRandomState.Create(reset.RootSeed);
                draft.Offline = new OfflineAccountingState
                {
                    AccountedThroughUtc = reset.StartedAtUtc.ToString("O", CultureInfo.InvariantCulture)
                };
                return null;
            }
            if (command is SetAutoPushCommand autoPush)
            {
                draft.Run.AutoPush = autoPush.Enabled;
                return null;
            }
            if (command is SelectStageCommand select)
            {
                if (!_catalog.Stages.ContainsKey(select.StageId)) return "UnknownStage";
                if (!IsAccessible(draft.Run, select.StageId)) return "StageNotAccessible";
                if (draft.Combat.Active && select.StageId != draft.Run.SelectedStageId)
                    draft.Combat = new CombatState { Time = draft.Combat.Time, PetBattle = draft.Combat.PetBattle?.Carry() };
                draft.Run.SelectedStageId = select.StageId;
                return null;
            }
            if (command is SelectOfflineTargetCommand farm)
            {
                if (!_catalog.Stages.TryGetValue(farm.StageId, out var stage)) return "UnknownStage";
                if (stage.IsBossStage || !draft.Run.CompletedStages.Contains(farm.StageId)) return "OfflineTargetNotEligible";
                draft.Run.OfflineTargetStageId = farm.StageId;
                return null;
            }
            if (command is ChoosePowerCommand choice)
            {
                if(choice.ExpectedOfferContext!=null&&choice.ExpectedOfferContext!=PowerChoiceIdentity.For(draft.Run))
                    return "StalePowerOffer";
                if (draft.Run.PendingPowerChoiceMilestones.Count == 0 || draft.Run.PendingPowerOffer.Count == 0 ||
                    !draft.Run.PendingPowerChoiceMilestones.Contains(draft.Run.ActivePowerOfferMilestoneId))
                    return "NoActivePowerOffer";
                if (!draft.Run.PendingPowerOffer.Contains(choice.PowerId) || !ReviewPowers.CanOffer(draft.Account, choice.PowerId)) return "PowerNotOffered";
                if (choice.PowerId != TutorialPower && ReadTutorial().Power) return "TutorialPowerRequired";
                if(RequiresBuildTransition(draft.Combat)&&equipmentTransition==null)return "LiveBuildPolicyRequired";
                if (!draft.Run.OwnedPowers.Add(choice.PowerId)) return "PowerAlreadyOwned";
                draft.Account.UnlockedPowers.Add(choice.PowerId);
                draft.Account.CollectionHistory.ChosenPowers.Add(choice.PowerId);
                draft.Account.Shop.LastPower=choice.PowerId.Value;
                draft.Run.PendingPowerChoiceMilestones.Remove(draft.Run.ActivePowerOfferMilestoneId);
                draft.Run.PendingPowerOffer.Clear();
                draft.Run.ActivePowerOfferMilestoneId = default;
                if(RequiresBuildTransition(draft.Combat))equipmentTransition.Apply(_state.Copy(),draft,"power");
                return null;
            }
            if (command is SetItemLockCommand)return "ItemLockUnavailable";
#if UNITY_EDITOR || DEBUG || DEVELOPMENT_BUILD
            if(command is DevelopmentGrantCommand grant)
            {
                if(grant.Amount<=0)return "InvalidAmount";
                if(grant.Crystals)
                {
                    if(grant.Amount>long.MaxValue-draft.Account.Rewards.Balance)return "InvalidAmount";
                    draft.Account.Rewards.Balance=AccountRewards.Credit(draft.Account.Rewards.Balance,grant.Amount);
                }
                else
                {
                    bool live = RequiresExpBuildTransition(draft);
                    if(live&&equipmentTransition==null)return "LiveBuildPolicyRequired";
                    draft.Run.Exp=draft.Run.Exp.Add(GameNumber.FromInt64(grant.Amount));
                    if(live)equipmentTransition.Apply(_state.Copy(),draft,"development.exp");
                }
                return null;
            }
#endif
            if (command is BuyStatUpgradeCommand buy)
            {
                if (!Enum.IsDefined(typeof(PrimaryStatKind), buy.Stat)) return "UnknownPrimaryStat";
                if (purchaseBalance == null) return "StatBalanceRequired";
                if (RequiresBuildTransition(draft.Combat) && primaryStatTransition == null) return "LiveStatPolicyRequired";
                var id = PrimaryStatProgression.Id(buy.Stat);
                draft.Run.PurchasedStats.TryGetValue(id, out long previous);
                if (previous < 0 || buy.Count <= 0 || buy.Count > long.MaxValue - previous) return "StatPurchaseLimit";
                long next = previous + buy.Count;
                GameNumber cost;
                try { cost = StatPurchaseQuote.TotalCost(buy.Stat, previous, buy.Count, purchaseBalance); }
                catch(ArithmeticException){return "PriceOutOfRange";}
                catch(InvalidOperationException){return "InvalidStatPrice";}
                if(cost.Coefficient.Sign<=0)return "InvalidStatPrice";
                if (draft.Run.Exp.CompareTo(cost) < 0) return "InsufficientExp";
                confirmedTelemetryCost=cost;
                draft.Run.Exp = draft.Run.Exp.Subtract(cost);
                draft.Run.PurchasedStats[id] = next;
                if (RequiresBuildTransition(draft.Combat)) primaryStatTransition.Apply(_state.Copy(), draft, buy.Stat);
                return null;
            }
            if (command is EquipItemCommand equip)
            {
                if(draft.Run.PendingEquipment.Contains(equip.ItemInstanceId))return "UsePendingEquipmentDecision";
                var item = FindItem(draft.Run, equip.ItemInstanceId);
                if (item == null) return "ItemNotOwned";
                if (!_catalog.Items.TryGetValue(item.DefinitionId, out var definition)) return "UnknownItemDefinition";
                string slot = definition.Slot;
                if (RequiresBuildTransition(draft.Combat) && equipmentTransition == null) return "LiveEquipmentPolicyRequired";
                draft.Run.EquippedItems[slot] = item.InstanceId;
                if (RequiresBuildTransition(draft.Combat)) equipmentTransition.Apply(_state.Copy(), draft, slot);
                return null;
            }
            if (command is UnequipItemCommand)return "UnequipStorageUnavailable";
            return "UnsupportedCommand";
        }

        private static ItemInstanceState FindItem(RunState run, ulong instanceId)
        {
            if (instanceId == 0) return null;
            foreach (var item in run.Inventory) if (item.InstanceId == instanceId) return item;
            return null;
        }

        internal static void ValidateItemAffixes(ItemInstanceState item, ContentCatalog catalog)
        {
            if (item.SaleExp.HasValue && item.SaleExp.Value.CompareTo(GameNumber.Zero) < 0)
                throw new InvalidOperationException("Negative item sale EXP.");
            if (!item.Procedural)
            {
                if (item.Rarity != ItemRarity.None || item.AffixIds.Length != 0)
                    throw new InvalidOperationException("Named item has procedural rarity or affixes.");
                return;
            }
            if (item.Rarity < ItemRarity.Common || item.Rarity > ItemRarity.Godlike ||
                item.AffixIds.Length != EquipmentAffixRules.Count(item.Rarity))
                throw new InvalidOperationException("Procedural item rarity and affix count disagree.");
            var seen = new HashSet<ContentId>();
            for (int i = 0; i < item.AffixIds.Length; i++)
            {
                if (!catalog.Affixes.TryGetValue(item.AffixIds[i], out var affix) ||
                    (i == 0 && !affix.Primary) ||
                    (catalog.AffixRepeatPolicy == AffixRepeatPolicy.WithoutReplacement && !seen.Add(affix.Id)))
                    throw new InvalidOperationException("Invalid procedural item affix: " + item.AffixIds[i]);
            }
        }

        private ProgressMilestone FindMilestone(ContentId id) =>
            ResolveMilestone(id) ?? throw new InvalidOperationException("Unknown Power-choice milestone: " + id);

        private ProgressMilestone? ResolveMilestone(ContentId id)
        {
            if (string.IsNullOrEmpty(id.Value)) return null;
            if (id == EndlessProgression.PowerChoice.Id && _catalog.Stages.ContainsKey(EndlessContent.StageId))
                return EndlessProgression.PowerChoice;
            foreach (var location in _catalog.Locations.Values)
                foreach (var milestone in location.Milestones)
                    if (milestone.Id == id) return milestone;
            return null;
        }

        private List<ContentId> EligiblePowers(GameState state, ProgressMilestone milestone,IPowerOfferPolicy policy=null)
        {
            var eligible = new List<ContentId>();
            if (milestone.FixedOfferOptions.Count != 0)
            {
                foreach (var id in milestone.FixedOfferOptions)
                    if ((_expandedStarterPool && milestone.Id.Value == "location-01.starter-choice" || state.Account.UnlockedPowers.Contains(id)) &&
                        ReviewPowers.CanOffer(state.Account, id) && !state.Run.OwnedPowers.Contains(id)) eligible.Add(id);
                if (_expandedStarterPool && milestone.Id.Value == "location-01.starter-choice")
                {
                    var p015 = new ContentId("P015");
                    if (_catalog.Powers.ContainsKey(p015) && !state.Run.OwnedPowers.Contains(p015)) eligible.Add(p015);
                    var p101 = new ContentId("P101");
                    if (state.Account.UnlockedPowers.Contains(p101) && _catalog.Powers.ContainsKey(p101) &&
                        !state.Run.OwnedPowers.Contains(p101)) eligible.Add(p101);
                    var n81 = new ContentId("N81");
                    if (state.Account.UnlockedPowers.Contains(n81) && ReviewPowers.CanOffer(state.Account, n81) &&
                        !state.Run.OwnedPowers.Contains(n81)) eligible.Add(n81);
                }
            }
            else
                foreach (var id in state.Account.UnlockedPowers)
                    if (ReviewPowers.CanOffer(state.Account, id) && !state.Run.OwnedPowers.Contains(id)) eligible.Add(id);
            if(milestone.FixedOfferOptions.Count==0&&policy is WeightedPowerOfferPolicy weighted)
                eligible.RemoveAll(id=>!weighted.HasPositiveWeight(id));
            eligible.Sort();
            return eligible;
        }

        private bool IsAccessible(RunState run, ContentId stageId)
        {
            if(run.SeasonId!=null)
            {
                var route=ActiveRuleset(run);
                int position=route.IndexOf(stageId);
                return position>=0 && (position==0 || run.CompletedStages.Contains(stageId) ||
                    run.SelectedStageId==stageId || run.CompletedStages.Contains(route.RouteStageIds[position-1]));
            }
            if (EndlessContent.IsStage(stageId)) return EndlessProgression.Accessible(run);
            var stage = _catalog.Stages[stageId];
            var location = _catalog.Locations[stage.LocationId];
            if (location.SeasonOnly) return false;
            var previous = AdjacentLocation(location.Id, false);
            if(previous != null)
            {
                var boss = _catalog.Stages[previous.StageIds[previous.StageIds.Count - 1]];
                // Account discovery/unlocks never substitute for the preceding Boss in this run.
                if(!boss.IsBossStage || !run.CompletedStages.Contains(boss.Id))return false;
            }
            if (stageId == _catalog.StartingStageId || run.CompletedStages.Contains(stageId) ||
                stageId == run.SelectedStageId) return true;
            int index = IndexOf(location.StageIds, stageId);
            return index == 0 ? previous != null :
                index > 0 && run.CompletedStages.Contains(location.StageIds[index - 1]);
        }

        // Stable ContentId order matches the authored location-01..08 world query.
        private LocationDefinition AdjacentLocation(ContentId locationId, bool next)
        {
            LocationDefinition result = null;
            foreach(var candidate in _catalog.CampaignLocations)
            {
                int order = candidate.Id.CompareTo(locationId);
                if(next ? order <= 0 : order >= 0)continue;
                if(result == null || (next ? candidate.Id.CompareTo(result.Id) < 0 : candidate.Id.CompareTo(result.Id) > 0))
                    result = candidate;
            }
            return result;
        }

        private static bool Contains(IReadOnlyList<ContentId> values, ContentId target) => IndexOf(values, target) >= 0;
        private static int IndexOf(IReadOnlyList<ContentId> values, ContentId target)
        {
            for (int i = 0; i < values.Count; i++) if (values[i] == target) return i;
            return -1;
        }
    }
}
