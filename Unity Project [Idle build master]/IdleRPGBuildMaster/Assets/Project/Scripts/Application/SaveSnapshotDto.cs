using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    [Serializable] public sealed class DebtTickDto { public string due; public NumberDto amount; }
    [Serializable] public sealed class NumberDto { public string coefficient; public string exponent; }
    [Serializable] public sealed class CountDto { public string id; public string value; }
    [Serializable] public sealed class CooldownDto { public string effectId; public string readyAt; }
    [Serializable] public sealed class SlotDto { public string slot; public string instanceId; }
    [Serializable] public sealed class ItemDto
    { public string instanceId; public string definitionId; public string weaponKills; public int itemLevel; public string[] affixIds;
      public bool procedural; public int rarity; public bool locked; public string sourceLocationId;
      public NumberDto saleExp;
      public static NumberDto Sale(GameNumber? value) => value.HasValue ? new NumberDto {
          coefficient=value.Value.Coefficient.ToString(CultureInfo.InvariantCulture),
          exponent=value.Value.Exponent.ToString(CultureInfo.InvariantCulture) } : null;
      public GameNumber? RestoreSale()
      {
          // JsonUtility materializes an omitted/null inline object as an empty DTO.
          if (saleExp == null || string.IsNullOrEmpty(saleExp.coefficient) && string.IsNullOrEmpty(saleExp.exponent)) return null;
          var value=GameNumber.Parse(saleExp.coefficient,saleExp.exponent);
          if(value.CompareTo(GameNumber.Zero)<0)throw new InvalidOperationException("Negative saved item sale EXP.");
          return value;
      }
    }
    [Serializable] public sealed class PowerAmountDto {public string id;public NumberDto amount;}
    [Serializable] public sealed class BossPowerRollDto {public string enemyId;public string[] powers;}
    [Serializable] public sealed class SeasonProgressDto
    {
        public string seasonId, rulesetRevision;
        public int highestOnlineDepth;
        public CountDto[] onlineSourceFrontier;
        public SeasonRewardReceiptDto[] processedRewards;
    }
    [Serializable] public sealed class SeasonRewardReceiptDto { public string key; public int outcome; }
    [Serializable] public sealed class ActorDto
    {
        public string instanceId, definitionId, hpCoefficient, hpExponent, maxHpCoefficient, maxHpExponent;
        public PowerAmountDto[] powerAmounts;public string[] extraPowers;public CountDto[] powerCounters;public CooldownDto[] powerReady;
        public int endlessLevel;
        public string visualDefinitionId;
        public bool isHero;
        public double distanceFromHero;
        public string stunnedUntil;
        public int life;
        public string attackClockRevision, nextAttackAt;
        public int sealHits;
        public string sealedPassive;
        public int connectedHits, repliesSinceHit;
        public int rhythmAttempts, acidHits, hitsAgainstHero, dodgesByHero;
        public bool cappedAccuracy, dodgedThree, hitThree, wasDodged;
        public string silencedUntil;
        public bool silenceApplied, debuffedHero;
        public NumberDto bleedPacket;
        public NumberDto scarCap;
        public int bleedTicks;
        public bool interruptedBuff;
        public bool stunSpent;
        public bool markedByHero;
        public bool breached, missedThreeTimes;
        public string regenAnchorAt, regenAnchorHpCoefficient, regenAnchorHpExponent;
    }
    [Serializable] public sealed class EffectInstanceDto
    {
        public string instanceId, definitionId, sourceActorId, ownerActorId, createdAt, expiresAt, revision;
        public int stacks;
    }
    [Serializable] public sealed class ScheduledEventDto
    {
        public string due, sequence, ownerId, ownerRevision, definitionId;
        public int priority, kind;
    }
    [Serializable] public sealed class RngDto { public string state, increment; }
    [Serializable] public sealed partial class GameSnapshotDto
    {
        public const int CurrentSchemaVersion = 12;
        public const int ExpansionSchemaVersion = 7;
        public ShopSaveDto shop; public CarrySaveDto carry;
        public RewardsDto rewards;
        public string[] pendingEquipment;
        public string profileId, runId, stateRevision, contentVersion, mechanicalHash;
        public string runRulesetId, runRulesetRevision, progressScopeId, seasonId;
        public string runRulesetHash;
        public string[] gameplaySkinIds, paidSkinIds, unseenSkinIds;
        public string skinCatalogHash;
        public CountDto[] onlineStageSourceFrontier;
        public string equippedSkinId;
        public SeasonProgressDto[] seasons;
        public int endlessLevel = 1, endlessCleared, endlessBest;
        public string[] seenEnemyModels;
        public BossPowerRollDto[] bossPowerRolls;
        public string completedRunCount;
        public int tutorialProgress;
        public NumberDto resetPoints;
        public NumberDto cumulativeDamageTaken;
        public string progressExpTier;
        public CountDto[] resetUpgrades, stageEncounterRequirements;
        public string[] defeatedBosses;
        public bool heroWasDowned,resetUnlocked;
        public int highestResetDepth;
        public string resetTuningHash;
        public int highestAccountResetDepth;
        public ResetReceiptDto lastReset;
        public bool hasResetReceipt;
        public bool fixedDeathRecovery;
        public string nextItemSequence;
        public int schemaVersion, rulesVersion, numericVersion, rngVersion;
        public string[] discoveredStages, unlockedPowers, completedStages, completedStageOrder, ownedPowers, pendingPowerOffer;
        public NumberDto healedBars;
        public int blockedStrikes;
        public string[] feastExpiries, recentKills;
        public string bossWeaponInstance, bossWeaponStage;
        public string[] defeatedDualPassiveEnemies;
        public string[] triggeredMilestones, pendingPowerChoiceMilestones;
        public string activePowerOfferMilestoneId;
        public string[] recentOperationIds;
        public CountDto[] collectionCounters, purchasedStats, stageRequiredClears, firstRunStageDrops;
        public CountDto[] collectionClaims;
        public int collectionRulesVersion;
        public string collectionTuningSignature;
        public CollectionHistoryDto collectionHistory;
        public CollectionCombatDto collectionCombat;
        public string selectedStageId, offlineTargetStageId;
        public bool autoPush;
        public NumberDto exp;
        public ItemDto[] inventory;
        public SlotDto[] equippedItems;
        public string encounterId, combatTime, nextScheduleSequence, nextActorSequence, nextEffectSequence;
        public bool combatActive, encounterRewardClaimed;
        public string[] expCreditedEnemies;
        public NumberDto expGrantedForKills;
        public ActorDto[] actors;
        public EffectInstanceDto[] effects;
        public CooldownDto[] powerCooldowns;
        public ScheduledEventDto[] pendingEvents;
        public ScheduledEventDto[] pausedEvents;
        public string[] stunnedBosses, interruptedEnemies;
        public string firstArmoredRun;
        public string[] accuracyBosses;
        public NumberDto totalHpLost;
        public int cleanVictories;
        public string firstArmoredWeapon;
        public int doubleHitEncounters;
        public bool revived, duelStarted, flashUsed, doubleHitRecorded;
        public string lastRevive;
        public int stance, precisionAttempts;
        public string dodgeStrikeReady;
        public int lowHealthKills, debuffVictories;
        public NumberDto harvestCharge, guardBarrier;
        public DebtTickDto[] debtTicks;
        public NumberDto bloodBarrier;
        public NumberDto healBarrier;
        public NumberDto overheal;
        public NumberDto startHp;
        public NumberDto healBars;
        public NumberDto harvestWallet;
        public NumberDto expensePaid;
        public bool lowHealthWindow;
        public bool survivedBelowHalf;
        public bool deferralUsed;
        public bool deferredFatal;
        public bool boughtLife;
        public string deferralUntil;
        public string belowHalfTime;
        public int blockedHits;
        public bool stunnedBoss;
        public bool buffTrio;
        public bool revivedWeakened;
        public bool heroStunned;
        public bool retaliationSpent;
        public bool echoSpent;
        public bool heavyPhase;
        public bool reflectedSurvived;
        public bool enemyDebuffExpired;
        public int markedDeaths;
        public int molts;
        public int buffCuts;
        public int repayRemaining;
        public string interceptCredit;
        public string heavyTarget;
        public string echoTarget;
        public string echoEffect;
        public NumberDto echoDamage;
        public NumberDto largestHeroHitShare;
        public NumberDto largestSurvivedHitShare;
        public int furyEligibleAttacks;
        public bool furyLifeBroken;
        public bool coverReady, survivedHeavyHit, tookOpeningHit;
        public int consecutiveHits, bestHitStreak, hunterCharges;
        public int openingAttacks, momentum, aimMisses, aimCharges;
        public string aimTarget;
        public int swingAttempts;
        public int mirrorHits;
        public string downedStartedAt;
        public int downedAttackPolicy;
        public string bossPhaseId, bossEnteredAt, bossCounter;
        public string bossTransitionRevision;
        public string rootSeed;
        public RngDto combatRng, lootRng, offersRng, offlineRng;
        public string offlineAccountedThroughUtc, offlineResidual, offlineLastOperationId;
        public bool offlineSuspended;

        public static GameSnapshotDto FromState(GameState state, string mechanicalHash, PetCatalog petCatalog = null)
        {
            ProgressExpRules.Validate(state.Account);
            if(state.Versions.Schema<7 && state.Account.ProgressExpTier!=0)
                throw new InvalidOperationException("Progress EXP awards require expansion schema.");
            if(state.Account.CumulativeDamageTaken.CompareTo(GameNumber.Zero)<0 || state.Versions.Schema<7 && !state.Account.CumulativeDamageTaken.IsZero)
                throw new InvalidOperationException("Invalid cumulative damage taken for writer schema.");
            if (state.Combat.IsResolving) throw new InvalidOperationException("Cannot serialize an in-flight action.");
            var dto = new GameSnapshotDto
            {
                pets = state.Versions.Schema >= PetsSchemaVersion
                    ? PetsDto.From(state.Account.Pets, petCatalog ?? throw new IncompatibleSaveException("Pet catalog required."))
                    : null,
                rewards = RewardsDto.From(state.Account.Rewards),
                shop=ShopSaveDto.From(state),carry=CarrySaveDto.From(state),
                profileId = state.Account.ProfileId, runId = state.Run.RunId,
                runRulesetId=state.Run.RulesetId,runRulesetRevision=state.Run.RulesetRevision,
                runRulesetHash=state.Run.RulesetHash,
                progressScopeId=state.Run.ProgressScopeId,seasonId=state.Run.SeasonId,
                gameplaySkinIds=Ids(state.Account.Skins.Gameplay),paidSkinIds=Ids(state.Account.Skins.Paid),
                skinCatalogHash=state.Account.SkinCatalogHash,
                onlineStageSourceFrontier=Counts(state.Account.OnlineStageSourceFrontier),
                unseenSkinIds=Ids(state.Account.Skins.Unseen),equippedSkinId=state.Account.Skins.Equipped.Value,
                seasons=state.Account.Seasons.Values.OrderBy(x=>x.SeasonId,StringComparer.Ordinal).Select(x=>
                    new SeasonProgressDto{seasonId=x.SeasonId,rulesetRevision=x.RulesetRevision,
                        highestOnlineDepth=x.HighestOnlineDepth,onlineSourceFrontier=Counts(x.OnlineSourceFrontier),
                        processedRewards=x.ProcessedRewards.OrderBy(y=>y.Key,StringComparer.Ordinal)
                            .Select(y=>new SeasonRewardReceiptDto{key=y.Key,outcome=(int)y.Value}).ToArray()}).ToArray(),
                completedRunCount = S(state.Account.CompletedRunCount),
                tutorialProgress = (int)state.Account.Tutorial,
                cumulativeDamageTaken=state.Versions.Schema>=7?N(state.Account.CumulativeDamageTaken):null,
                progressExpTier=state.Versions.Schema>=7?S(state.Account.ProgressExpTier):null,
                resetPoints=N(state.Account.ResetPoints),resetUpgrades=Counts(state.Account.ResetUpgrades),
                resetTuningHash=state.Account.ResetTuningHash,
                highestAccountResetDepth=state.Account.HighestResetDepth,lastReset=ReceiptDto(state.Account.LastReset),
                hasResetReceipt=state.Account.LastReset!=null,
                fixedDeathRecovery=!state.RequiresRecoveryClockRefresh,
                defeatedBosses=Ids(state.Account.DefeatedBosses),heroWasDowned=state.Account.HeroWasDowned,resetUnlocked=state.Account.ResetUnlocked,
                bossPowerRolls=state.Run.BossPowerRolls.OrderBy(x=>x.Key).Select(x=>new BossPowerRollDto{enemyId=x.Key.Value,powers=OrderedIds(x.Value)}).ToArray(),
                stageEncounterRequirements=Counts(state.Run.StageEncounterRequirements),highestResetDepth=state.Run.HighestResetDepth,
                recentOperationIds = state.RecentOperationIds.ToArray(),
                stateRevision = S(state.Revision), contentVersion = state.Versions.Content, mechanicalHash = mechanicalHash,
                schemaVersion = state.Versions.Schema, rulesVersion = state.Versions.Rules,
                numericVersion = state.Versions.Numeric, rngVersion = state.Versions.Rng,
                discoveredStages = Ids(state.Account.DiscoveredStages), unlockedPowers = Ids(state.Account.UnlockedPowers),
                collectionCounters = Counts(state.Account.CollectionCounters),
                collectionClaims = Counts(state.Account.CollectionClaims),
                endlessLevel=state.Run.EndlessLevel,endlessCleared=state.Run.EndlessCleared,endlessBest=state.Account.EndlessBest,seenEnemyModels=OrderedIds(state.Account.SeenEnemyModels),
                collectionRulesVersion=CollectionRules.Version,collectionTuningSignature=CollectionRules.Signature,
                collectionHistory=CollectionHistoryDto.From(state.Account.CollectionHistory),collectionCombat=CollectionCombatDto.From(state.Combat.Collections),
                completedStages = Ids(state.Run.CompletedStages), completedStageOrder = OrderedIds(state.Run.CompletedStageOrder),
                stageRequiredClears = Counts(state.Run.StageRequiredClears),
                firstRunStageDrops = Counts(state.Run.FirstRunStageDrops),
healedBars = N(state.Run.HealedBars), blockedStrikes = state.Run.BlockedStrikes,                 feastExpiries = state.Run.FeastExpiries.ConvertAll(x => S(x)).ToArray(), recentKills = state.Run.RecentKills.ConvertAll(x => S(x)).ToArray(), bossWeaponInstance = S(state.Run.BossWeaponInstance), bossWeaponStage = state.Run.BossWeaponStage.Value,
                defeatedDualPassiveEnemies = Ids(state.Run.DefeatedDualPassiveEnemies),
                triggeredMilestones = Ids(state.Run.TriggeredMilestones),
                pendingPowerChoiceMilestones = OrderedIds(state.Run.PendingPowerChoiceMilestones),
                ownedPowers = Ids(state.Run.OwnedPowers), pendingPowerOffer = OrderedIds(state.Run.PendingPowerOffer),
                activePowerOfferMilestoneId = state.Run.ActivePowerOfferMilestoneId.Value,
                purchasedStats = Counts(state.Run.PurchasedStats),
                selectedStageId = state.Run.SelectedStageId.Value, offlineTargetStageId = state.Run.OfflineTargetStageId.Value,
                autoPush = state.Run.AutoPush, exp = N(state.Run.Exp),
                nextItemSequence = S(state.Run.NextItemSequence),
                pendingEquipment = state.Run.PendingEquipment.ConvertAll(id=>S(id)).ToArray(),
                inventory = new ItemDto[state.Run.Inventory.Count], equippedItems = new SlotDto[state.Run.EquippedItems.Count],
                encounterId = state.Combat.EncounterId.Value, combatTime = S(state.Combat.Time.Microseconds),
                combatActive = state.Combat.Active, encounterRewardClaimed = state.Combat.EncounterRewardClaimed,
                expCreditedEnemies = state.Combat.ExpCreditedEnemies.OrderBy(id => id).Select(id => S(id)).ToArray(), expGrantedForKills = N(state.Combat.ExpGrantedForKills),
                petCreditedEnemies = state.Combat.PetCreditedEnemies?.OrderBy(id => id).Select(id => S(id)).ToArray(),
                petBattle = AbilityBattleDto.From(state.Combat.PetBattle),
                nextScheduleSequence = S(state.Combat.NextScheduleSequence), nextActorSequence = S(state.Combat.NextActorSequence),
                nextEffectSequence = S(state.Combat.NextEffectSequence),
                actors = new ActorDto[state.Combat.Actors.Count], effects = new EffectInstanceDto[state.Combat.Effects.Count],
                powerCooldowns = new CooldownDto[state.Combat.PowerCooldowns.Count],
                pendingEvents = new ScheduledEventDto[state.Combat.PendingEvents.Count],
                pausedEvents = new ScheduledEventDto[state.Combat.PausedEvents.Count],
                totalHpLost = N(state.Account.TotalHpLost), cleanVictories = state.Account.CleanVictories, firstArmoredWeapon = state.Account.FirstArmoredWeapon.Value, doubleHitEncounters = state.Account.DoubleHitEncounters,
                revived = state.Combat.Revived, lastRevive = S(state.Combat.LastRevive.Microseconds), duelStarted = state.Combat.DuelStarted,
                flashUsed = state.Combat.FlashUsed, doubleHitRecorded = state.Combat.DoubleHitRecorded,
                stunnedBosses = Ids(state.Account.StunnedBosses), interruptedEnemies = Ids(state.Account.InterruptedEnemies), firstArmoredRun = state.Account.FirstArmoredRun, accuracyBosses = Ids(state.Account.AccuracyBosses), stance = state.Combat.Stance, precisionAttempts = state.Combat.PrecisionAttempts,
                dodgeStrikeReady = S(state.Combat.DodgeStrikeReady.Microseconds),
                lowHealthKills = state.Run.LowHealthKills, debuffVictories = state.Account.DebuffVictories,
                harvestCharge = N(state.Run.HarvestCharge), guardBarrier = N(state.Combat.GuardBarrier),
bloodBarrier = N(state.Combat.BloodBarrier), healBarrier = N(state.Combat.HealBarrier), overheal = N(state.Combat.Overheal), startHp = N(state.Combat.StartHp), healBars = N(state.Combat.HealBars), harvestWallet = N(state.Combat.HarvestWallet), expensePaid = N(state.Combat.ExpensePaid), lowHealthWindow = state.Combat.LowHealthWindow, survivedBelowHalf = state.Combat.SurvivedBelowHalf, deferralUsed = state.Combat.DeferralUsed, deferredFatal = state.Combat.DeferredFatal, boughtLife = state.Combat.BoughtLife, deferralUntil = S(state.Combat.DeferralUntil.Microseconds), belowHalfTime = S(state.Combat.BelowHalfTime), blockedHits = state.Combat.BlockedHits, stunnedBoss = state.Combat.StunnedBoss, buffTrio = state.Combat.BuffTrio, revivedWeakened = state.Combat.RevivedWeakened, heroStunned = state.Combat.HeroStunned, retaliationSpent = state.Combat.RetaliationSpent, echoSpent = state.Combat.EchoSpent, heavyPhase = state.Combat.HeavyPhase, reflectedSurvived = state.Combat.ReflectedSurvived, enemyDebuffExpired = state.Combat.EnemyDebuffExpired, markedDeaths = state.Combat.MarkedDeaths, molts = state.Combat.Molts, buffCuts = state.Combat.BuffCuts, repayRemaining = state.Combat.RepayRemaining, interceptCredit = S(state.Combat.InterceptCredit), heavyTarget = S(state.Combat.HeavyTarget), echoTarget = S(state.Combat.EchoTarget), echoEffect = state.Combat.EchoEffect.Value, echoDamage = N(state.Combat.EchoDamage), largestHeroHitShare = N(state.Combat.LargestHeroHitShare), largestSurvivedHitShare = N(state.Combat.LargestSurvivedHitShare),                 furyEligibleAttacks = state.Combat.FuryEligibleAttacks, furyLifeBroken = state.Combat.FuryLifeBroken,
                coverReady = state.Combat.CoverReady, survivedHeavyHit = state.Combat.SurvivedHeavyHit,
                consecutiveHits = state.Combat.ConsecutiveHits, bestHitStreak = state.Combat.BestHitStreak, hunterCharges = state.Combat.HunterCharges,
                openingAttacks = state.Combat.OpeningAttacks, tookOpeningHit = state.Combat.TookOpeningHit,
                momentum = state.Combat.Momentum, aimMisses = state.Combat.AimMisses, aimCharges = state.Combat.AimCharges,
                aimTarget = S(state.Combat.AimTarget),
                swingAttempts = state.Combat.SwingAttempts,
                mirrorHits = state.Combat.MirrorHits,
                downedStartedAt = S(state.Combat.DownedStartedAt.Microseconds),
                downedAttackPolicy = (int)state.Combat.DownedAttackPolicy,
                bossPhaseId = state.Combat.Boss.PhaseId.Value, bossEnteredAt = S(state.Combat.Boss.EnteredAt.Microseconds),
                bossCounter = S(state.Combat.Boss.Counter),
                bossTransitionRevision = S(state.Combat.Boss.TransitionRevision), rootSeed = S(state.Random.RootSeed),
                combatRng = R(state.Random.Combat), lootRng = R(state.Random.Loot),
                offersRng = R(state.Random.Offers), offlineRng = R(state.Random.Offline),
                offlineAccountedThroughUtc = state.Offline.AccountedThroughUtc,
                offlineResidual = state.Offline.Residual, offlineLastOperationId = state.Offline.LastOperationId,
                offlineSuspended = state.Offline.Suspended
            };
            int i = 0;
            foreach (var item in state.Run.Inventory) dto.inventory[i++] = new ItemDto { instanceId = S(item.InstanceId),
                definitionId = item.DefinitionId.Value, weaponKills = S(item.WeaponKills), itemLevel = item.ItemLevel, saleExp = ItemDto.Sale(item.SaleExp), affixIds = OrderedIds(item.AffixIds),
                procedural = item.Procedural, rarity = (int)item.Rarity, locked = item.Locked, sourceLocationId=item.SourceLocationId.Value };
            i = 0;
            foreach (var slot in state.Run.EquippedItems) dto.equippedItems[i++] = new SlotDto { slot = slot.Key, instanceId = S(slot.Value) };
            for (i = 0; i < dto.actors.Length; i++)
            {
                var actor = state.Combat.Actors[i];
                dto.actors[i] = new ActorDto { powerAmounts=actor.PowerAmounts.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>new PowerAmountDto{id=x.Key,amount=N(x.Value)}).ToArray(), extraPowers=OrderedIds(actor.ExtraPowers),powerCounters=actor.PowerCounters.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>new CountDto{id=x.Key,value=S(x.Value)}).ToArray(),powerReady=actor.PowerReady.OrderBy(x=>x.Key).Select(x=>new CooldownDto{effectId=x.Key.Value,readyAt=S(x.Value.Microseconds)}).ToArray(), interruptedBuff = actor.InterruptedBuff, stunSpent = actor.StunSpent, markedByHero = actor.MarkedByHero, bleedPacket = N(actor.BleedPacket), scarCap = N(actor.ScarCap), bleedTicks = actor.BleedTicks, connectedHits = actor.ConnectedHits, repliesSinceHit = actor.RepliesSinceHit, rhythmAttempts = actor.RhythmAttempts, acidHits = actor.AcidHits, hitsAgainstHero = actor.HitsAgainstHero,
                    endlessLevel = actor.EndlessLevel, visualDefinitionId = actor.VisualDefinitionId.Value,
                    dodgesByHero = actor.DodgesByHero, cappedAccuracy = actor.CappedAccuracy, dodgedThree = actor.DodgedThree, hitThree = actor.HitThree, wasDodged = actor.WasDodged, silencedUntil = S(actor.SilencedUntil.Microseconds), silenceApplied = actor.SilenceApplied, debuffedHero = actor.DebuffedHero, sealHits = actor.SealHits, sealedPassive = actor.SealedPassive.Value, breached = actor.Breached, missedThreeTimes = actor.MissedThreeTimes, instanceId = S(actor.InstanceId), definitionId = actor.DefinitionId.Value,
                    hpCoefficient = S(actor.Hp.Coefficient), hpExponent = S(actor.Hp.Exponent),
                    maxHpCoefficient = S(actor.MaxHp.Coefficient), maxHpExponent = S(actor.MaxHp.Exponent),
                    isHero = actor.IsHero, distanceFromHero = actor.DistanceFromHero,
                    stunnedUntil = S(actor.StunnedUntil.Microseconds), life = (int)actor.Life,
                    attackClockRevision = S(actor.AttackClockRevision), nextAttackAt = S(actor.NextAttackAt.Microseconds),
                    regenAnchorAt = S(actor.RegenAnchorAt.Microseconds),
                    regenAnchorHpCoefficient = S(actor.RegenAnchorHp.Coefficient),
                    regenAnchorHpExponent = S(actor.RegenAnchorHp.Exponent) };
            }
            var debt = new List<DebtTickDto>();
            foreach (var tick in state.Combat.DebtTicks) debt.Add(new DebtTickDto { due = S(tick.Key), amount = N(tick.Value) });
            dto.debtTicks = debt.ToArray();
            var cooldownIds = new List<ContentId>(state.Combat.PowerCooldowns.Keys);
            cooldownIds.Sort();
            for (i = 0; i < cooldownIds.Count; i++)
                dto.powerCooldowns[i] = new CooldownDto { effectId = cooldownIds[i].Value,
                    readyAt = S(state.Combat.PowerCooldowns[cooldownIds[i]].Microseconds) };
            for (i = 0; i < dto.effects.Length; i++)
            {
                var effect = state.Combat.Effects[i];
                dto.effects[i] = new EffectInstanceDto { instanceId = S(effect.InstanceId), definitionId = effect.DefinitionId.Value,
                    sourceActorId = S(effect.SourceActorId), ownerActorId = S(effect.OwnerActorId),
                    createdAt = S(effect.CreatedAt.Microseconds), expiresAt = S(effect.ExpiresAt.Microseconds),
                    stacks = effect.Stacks, revision = S(effect.Revision) };
            }
            for (i = 0; i < dto.pendingEvents.Length; i++)
            {
                var entry = state.Combat.PendingEvents[i];
                dto.pendingEvents[i] = Event(entry);
            }
            for (i = 0; i < dto.pausedEvents.Length; i++) dto.pausedEvents[i] = Event(state.Combat.PausedEvents[i]);
            return dto;
        }

        public GameState ToState(ContentCatalog catalog, VersionStamp expected, SkinBonusCatalog skinBonuses = null,
            PetCatalog petCatalog = null, RunRulesetCatalog runRulesets = null)
        {
            if (schemaVersion != expected.Schema || rulesVersion != expected.Rules || numericVersion != expected.Numeric ||
                rngVersion != expected.Rng || contentVersion != expected.Content || mechanicalHash != catalog.MechanicalHash)
                throw new InvalidOperationException("Save requires explicit schema/content/rules compatibility handling.");
            var account = new AccountState(profileId){RestoredFromSave=true};
            if (schemaVersion >= PetsSchemaVersion)
            {
                if (pets == null || petCatalog == null) throw new IncompatibleSaveException("Pet save data or catalog is missing.");
                account.Pets = pets.Restore(petCatalog);
                if (runRulesets != null && runRulesets.TryResolve(runRulesetId, runRulesetRevision, out var ruleset))
                    account.Pets.ApplyMode(ruleset.Pets);
            }
            account.SkinCatalogHash=skinCatalogHash;
            account.SkinBonuses=skinBonuses??SkinBonusCatalog.Empty;
            if(gameplaySkinIds!=null)Add(account.Skins.Gameplay,gameplaySkinIds);
            if(paidSkinIds!=null)Add(account.Skins.Paid,paidSkinIds);
            if(unseenSkinIds!=null)Add(account.Skins.Unseen,unseenSkinIds);
            if(onlineStageSourceFrontier!=null)Add(account.OnlineStageSourceFrontier,onlineStageSourceFrontier);
            foreach(var frontier in account.OnlineStageSourceFrontier)
                if(frontier.Value<1 || !catalog.Stages.TryGetValue(frontier.Key,out var frontierDefinition) ||
                    frontierDefinition.IsBossStage || frontier.Value>frontierDefinition.EncounterIds.Count)
                    throw new IncompatibleSaveException("Invalid online stage frontier.");
            if(!string.IsNullOrEmpty(equippedSkinId) && !account.Skins.Equip(new ContentId(equippedSkinId)))
                throw new IncompatibleSaveException("Equipped skin is not owned.");
            account.Skins.Validate();
            if(seasons!=null)foreach(var entry in seasons)
            {
                if(entry==null)throw new IncompatibleSaveException("Missing season progress entry.");
                var season=new SeasonProgressState(entry.seasonId,entry.rulesetRevision);
                season.RestoreOnlineDepth(entry.highestOnlineDepth);
                if(entry.onlineSourceFrontier!=null)
                {
                    var sources=new Dictionary<ContentId,long>();Add(sources,entry.onlineSourceFrontier);
                    foreach(var source in sources)season.RecordOnlineSource(source.Key,source.Value);
                }
                if(entry.processedRewards!=null)foreach(var reward in entry.processedRewards)
                {
                    if(reward==null)throw new IncompatibleSaveException("Invalid season reward receipt.");
                    season.RestoreReward(reward.key,(SeasonRewardOutcome)reward.outcome);
                }
                if(account.Seasons.ContainsKey(entry.seasonId))throw new IncompatibleSaveException("Duplicate season progress.");
                account.Seasons.Add(entry.seasonId,season);
            }
            if(schemaVersion>=4)account.Rewards=(rewards??throw new InvalidOperationException("Missing rewards state.")).ToState();
            if(schemaVersion>=2&&collectionRulesVersion!=CollectionRules.Version)throw new IncompatibleSaveException("Collection rules version requires explicit migration.");
            account.CompletedRunCount = string.IsNullOrEmpty(completedRunCount) ? 0 : L(completedRunCount);
            account.Tutorial = (TutorialProgress)tutorialProgress;
            account.ResetPoints=V(resetPoints);
            if(schemaVersion>=7)
            {
                account.CumulativeDamageTaken=V(cumulativeDamageTaken??throw new InvalidOperationException("Missing cumulative damage taken."));
                if(string.IsNullOrEmpty(progressExpTier))throw new IncompatibleSaveException("Save predates required Progress EXP awards; original bytes retained.");
                if(!int.TryParse(progressExpTier,NumberStyles.None,CultureInfo.InvariantCulture,out int tier) ||
                    tier.ToString(CultureInfo.InvariantCulture)!=progressExpTier)
                    throw new InvalidOperationException("Missing or noncanonical Progress EXP award tier.");
                account.ProgressExpTier=tier;ProgressExpRules.Validate(account);
            }
            if(resetUpgrades!=null)Add(account.ResetUpgrades,resetUpgrades);
            if(defeatedBosses!=null)Add(account.DefeatedBosses,defeatedBosses);
            account.HeroWasDowned=heroWasDowned;account.ResetUnlocked=resetUnlocked;
            account.ResetTuningHash=resetTuningHash;
            account.EndlessBest=endlessBest; if(seenEnemyModels!=null)foreach(var id in seenEnemyModels)account.SeenEnemyModels.Add(new ContentId(id));
            account.HighestResetDepth=highestAccountResetDepth;account.LastReset=hasResetReceipt?ReceiptState(lastReset,catalog):null;
            if(hasResetReceipt&&account.LastReset==null)throw new InvalidOperationException("Reset receipt marker has no receipt.");
            ResetRules.Validate(account,false);
            Add(account.DiscoveredStages, discoveredStages); Add(account.UnlockedPowers, unlockedPowers);
            Add(account.CollectionCounters, collectionCounters);
            if(collectionClaims!=null)Add(account.CollectionClaims,collectionClaims);
            if(collectionTuningSignature!=CollectionRules.Signature && collectionTuningSignature!=CollectionRules.PreviousSignature)throw new IncompatibleSaveException("Collection tuning differs; original save preserved.");
            if(collectionHistory==null||collectionCombat==null)throw new IncompatibleSaveException("Collection v4 history is required.");
            account.CollectionHistory=collectionHistory.Restore(catalog);
            CollectionRules.Validate(account);
            if(schemaVersion>=4){long tiers=0;foreach(var pair in account.CollectionClaims)tiers=checked(tiers+(pair.Key.Value=="END"?Math.Min(10,pair.Value):pair.Value));if(tiers!=account.Rewards.CollectionTiers)throw new InvalidOperationException("Collection reward boundary mismatch.");}
            var run = new RunState(runId, new ContentId(selectedStageId)) { OfflineTargetStageId = Optional(offlineTargetStageId),
                AutoPush = autoPush, Exp = V(exp) };
            run.RulesetId=string.IsNullOrEmpty(runRulesetId)?RunRulesetDefinition.StandardId:runRulesetId;
            run.RulesetRevision=string.IsNullOrEmpty(runRulesetRevision)?"1":runRulesetRevision;
            run.RulesetHash=runRulesetHash;
            run.ProgressScopeId=string.IsNullOrEmpty(progressScopeId)?RunRulesetDefinition.StandardScope:progressScopeId;
            run.SeasonId=string.IsNullOrEmpty(seasonId)?null:seasonId;
            run.HealedBars = healedBars == null ? GameNumber.Zero : V(healedBars); run.BlockedStrikes = blockedStrikes;
            run.BossWeaponInstance = string.IsNullOrEmpty(bossWeaponInstance) ? 0 : U(bossWeaponInstance);
            run.BossWeaponStage = Optional(bossWeaponStage);
            if (defeatedDualPassiveEnemies != null) Add(run.DefeatedDualPassiveEnemies, defeatedDualPassiveEnemies);
            if (run.DefeatedDualPassiveEnemies.Count > 2) throw new InvalidOperationException("Invalid enemy passive achievement.");
            foreach (var id in run.DefeatedDualPassiveEnemies)
                if (!catalog.Enemies.TryGetValue(id, out var enemy) || enemy.PassiveEffects.Count < 2)
                    throw new InvalidOperationException("Unknown enemy passive achievement target: " + id);
            Add(run.CompletedStages, completedStages); Add(run.CompletedStageOrder, completedStageOrder);
            if (stageRequiredClears != null) Add(run.StageRequiredClears, stageRequiredClears);
            if (firstRunStageDrops != null) Add(run.FirstRunStageDrops, firstRunStageDrops);
            if(stageEncounterRequirements!=null)Add(run.StageEncounterRequirements,stageEncounterRequirements);
            // Before this field existed, offline never advanced the world. Current-run counters
            // are therefore trustworthy online evidence; historical reset depth is not exact.
            if(onlineStageSourceFrontier==null && run.ProgressScopeId==RunRulesetDefinition.StandardScope)
                foreach(var entry in run.StageRequiredClears)
                    if(entry.Value>0 && catalog.Stages.TryGetValue(entry.Key,out var frontierStage) && !frontierStage.IsBossStage)
                    {
                        int required=StageTraversal.Required(run,frontierStage,account);
                        account.OnlineStageSourceFrontier[entry.Key]=StageTraversal.SourceIndex(frontierStage,required,
                            Math.Min(entry.Value,required)-1)+1L;
                    }
            if(bossPowerRolls!=null)foreach(var roll in bossPowerRolls){var id=new ContentId(roll.enemyId);var powers=ParseIds(roll.powers);EnemyPowerRules.ValidateRoll(catalog,id,powers);run.BossPowerRolls.Add(id,powers);}
            run.EndlessLevel=endlessLevel;run.EndlessCleared=endlessCleared;
            run.HighestResetDepth=highestResetDepth;
            if (triggeredMilestones != null) Add(run.TriggeredMilestones, triggeredMilestones);
            if (pendingPowerChoiceMilestones != null) Add(run.PendingPowerChoiceMilestones, pendingPowerChoiceMilestones);
            Add(run.OwnedPowers, ownedPowers); Add(run.PendingPowerOffer, pendingPowerOffer);
            run.ActivePowerOfferMilestoneId = Optional(activePowerOfferMilestoneId);
            Add(run.PurchasedStats, purchasedStats);
            foreach (var item in inventory)
                run.Inventory.Add(new ItemInstanceState { InstanceId = U(item.instanceId), DefinitionId = new ContentId(item.definitionId),
                    WeaponKills = string.IsNullOrEmpty(item.weaponKills) ? 0 : L(item.weaponKills), ItemLevel = item.itemLevel, SaleExp = item.RestoreSale(), AffixIds = ParseIds(item.affixIds),
                    Procedural = item.procedural, Rarity = (ItemRarity)item.rarity, Locked = item.locked,SourceLocationId=Optional(item.sourceLocationId) });
            if(schemaVersion>=3)
            {
                if(pendingEquipment==null)throw new InvalidOperationException("Saved pending queue is missing.");
                foreach(var id in pendingEquipment)run.PendingEquipment.Add(U(id));
            }
            if (string.IsNullOrEmpty(nextItemSequence))
            {
                ulong highest = 0;
                foreach (var item in run.Inventory) highest = Math.Max(highest, item.InstanceId);
                if (highest == ulong.MaxValue) throw new InvalidOperationException("Saved item sequence is exhausted.");
                run.NextItemSequence = highest + 1;
            }
            else run.NextItemSequence = U(nextItemSequence);
            foreach (var slot in equippedItems) run.EquippedItems.Add(slot.slot, U(slot.instanceId));
            if (mirrorHits < 0 || mirrorHits > 3 || mirrorHits != 0 && !run.OwnedPowers.Contains(new ContentId("P024")))
                throw new InvalidOperationException("Invalid mirror hit count.");
            if (swingAttempts < 0 || swingAttempts > 2 || swingAttempts != 0 && !run.OwnedPowers.Contains(new ContentId("A01")))
                throw new InvalidOperationException("Invalid swing counter.");
            if (openingAttacks < 0 || openingAttacks > 6 || momentum < 0 || momentum > 3 || aimMisses < 0 || aimMisses > 3 ||
                aimCharges < 0 || aimCharges > aimMisses || momentum != 0 && !run.OwnedPowers.Contains(new ContentId("A02")) ||
                aimCharges != 0 && !run.OwnedPowers.Contains(new ContentId("A03")))
                throw new InvalidOperationException("Invalid ordinary attack counters.");
            if (bestHitStreak < 0 || bestHitStreak > 12 || consecutiveHits < 0 || consecutiveHits > bestHitStreak ||
                hunterCharges < 0 || hunterCharges > 3 || hunterCharges != 0 && !run.OwnedPowers.Contains(new ContentId("N07")) ||
                coverReady && !run.OwnedPowers.Contains(new ContentId("N03")))
                throw new InvalidOperationException("Invalid saved cover or hit streak.");
            var charge = harvestCharge == null ? GameNumber.Zero : V(harvestCharge);
            var barrier = guardBarrier == null ? GameNumber.Zero : V(guardBarrier);
            if (lowHealthKills < 0 || lowHealthKills > 5 || debuffVictories < 0 || debuffVictories > 10 ||
                charge.CompareTo(GameNumber.Zero) < 0 || barrier.CompareTo(GameNumber.Zero) < 0 ||
                !charge.IsZero && !run.OwnedPowers.Contains(new ContentId("N28")) ||
                !barrier.IsZero && !run.OwnedPowers.Contains(new ContentId("N42"))) throw new InvalidOperationException("Invalid saved harvest or barrier.");
            account.TotalHpLost = totalHpLost == null ? GameNumber.Zero : V(totalHpLost);
            account.DoubleHitEncounters = doubleHitEncounters;
            if (account.TotalHpLost.CompareTo(GameNumber.Zero) < 0 || doubleHitEncounters < 0 || doubleHitEncounters > 20) throw new InvalidOperationException("Invalid combat achievement counters.");
            if (stunnedBosses != null) Add(account.StunnedBosses,stunnedBosses);
            if (interruptedEnemies != null) Add(account.InterruptedEnemies,interruptedEnemies);
            account.FirstArmoredRun = firstArmoredRun;
            if (accuracyBosses != null) Add(account.AccuracyBosses, accuracyBosses);
            if (account.AccuracyBosses.Count > 3 || stance < 0 || stance > 2 || precisionAttempts < 0 || precisionAttempts > 3) throw new InvalidOperationException("Invalid saved stance or accuracy progress.");
            foreach (var id in account.AccuracyBosses) if (!catalog.Stages.TryGetValue(id,out var bossStage) || !bossStage.IsBossStage) throw new InvalidOperationException("Invalid boss achievement.");
            account.CleanVictories = cleanVictories; account.FirstArmoredWeapon = Optional(firstArmoredWeapon);
            account.DebuffVictories = debuffVictories;
            run.HarvestCharge = charge; run.LowHealthKills = lowHealthKills;
            if (furyEligibleAttacks < 0 || furyEligibleAttacks > 20 || furyLifeBroken && furyEligibleAttacks > 0 && furyEligibleAttacks < 20)
                throw new InvalidOperationException("Invalid fury achievement progress.");
            var combat = new CombatState { Collections=collectionCombat.Restore(L(combatTime)), FuryEligibleAttacks = furyEligibleAttacks, FuryLifeBroken = furyLifeBroken, LargestHeroHitShare = largestHeroHitShare == null ? GameNumber.Zero : V(largestHeroHitShare), LargestSurvivedHitShare = largestSurvivedHitShare == null ? GameNumber.Zero : V(largestSurvivedHitShare), EchoDamage = echoDamage == null ? GameNumber.Zero : V(echoDamage), StunnedBoss = stunnedBoss, BuffTrio = buffTrio, RevivedWeakened = revivedWeakened, HeroStunned = heroStunned, RetaliationSpent = retaliationSpent, EchoSpent = echoSpent, HeavyPhase = heavyPhase, ReflectedSurvived = reflectedSurvived, EnemyDebuffExpired = enemyDebuffExpired, MarkedDeaths = markedDeaths, Molts = molts, BuffCuts = buffCuts, RepayRemaining = repayRemaining, InterceptCredit = string.IsNullOrEmpty(interceptCredit) ? 0 : L(interceptCredit), HeavyTarget = string.IsNullOrEmpty(heavyTarget) ? 0 : U(heavyTarget), EchoTarget = string.IsNullOrEmpty(echoTarget) ? 0 : U(echoTarget), EchoEffect = Optional(echoEffect), BloodBarrier = bloodBarrier == null ? GameNumber.Zero : V(bloodBarrier), HealBarrier = healBarrier == null ? GameNumber.Zero : V(healBarrier), Overheal = overheal == null ? GameNumber.Zero : V(overheal), StartHp = startHp == null ? GameNumber.Zero : V(startHp), HealBars = healBars == null ? GameNumber.Zero : V(healBars), HarvestWallet = harvestWallet == null ? GameNumber.Zero : V(harvestWallet), ExpensePaid = expensePaid == null ? GameNumber.Zero : V(expensePaid), LowHealthWindow = lowHealthWindow, SurvivedBelowHalf = survivedBelowHalf, DeferralUsed = deferralUsed, DeferredFatal = deferredFatal, BoughtLife = boughtLife, DeferralUntil = new SimTime(string.IsNullOrEmpty(deferralUntil) ? 0 : L(deferralUntil)), BelowHalfTime = string.IsNullOrEmpty(belowHalfTime) ? 0 : L(belowHalfTime), BlockedHits = blockedHits, Revived = revived, LastRevive = new SimTime(string.IsNullOrEmpty(lastRevive) ? 0 : L(lastRevive)),
                DuelStarted = duelStarted, FlashUsed = flashUsed, DoubleHitRecorded = doubleHitRecorded, Stance = stance, PrecisionAttempts = precisionAttempts, DodgeStrikeReady = new SimTime(string.IsNullOrEmpty(dodgeStrikeReady) ? 0 : L(dodgeStrikeReady)), LowHealthKills = lowHealthKills, HarvestCharge = charge, GuardBarrier = barrier, CoverReady = coverReady, SurvivedHeavyHit = survivedHeavyHit, HunterCharges = hunterCharges,
                ConsecutiveHits = consecutiveHits, BestHitStreak = bestHitStreak, OpeningAttacks = openingAttacks, TookOpeningHit = tookOpeningHit, Momentum = momentum,
                AimTarget = string.IsNullOrEmpty(aimTarget) ? 0 : U(aimTarget), AimMisses = aimMisses, AimCharges = aimCharges, SwingAttempts = swingAttempts, MirrorHits = mirrorHits, EncounterId = Optional(encounterId), Time = new SimTime(L(combatTime)), Active = combatActive,
                EncounterRewardClaimed = encounterRewardClaimed, NextScheduleSequence = U(nextScheduleSequence),
                NextActorSequence = U(nextActorSequence), NextEffectSequence = U(nextEffectSequence),
                Boss = new BossState { PhaseId = Optional(bossPhaseId), EnteredAt = new SimTime(L(bossEnteredAt)),
                    Counter = L(bossCounter), TransitionRevision = string.IsNullOrEmpty(bossTransitionRevision) ? 0 : L(bossTransitionRevision) },
                DownedStartedAt = string.IsNullOrEmpty(downedStartedAt) ? new SimTime(0) : new SimTime(L(downedStartedAt)),
                DownedAttackPolicy = (HeroDownedAttackClockPolicy)downedAttackPolicy };
            if (feastExpiries != null) foreach (var value in feastExpiries) run.FeastExpiries.Add(L(value));
            if (recentKills != null) foreach (var value in recentKills) run.RecentKills.Add(L(value));
            if (run.FeastExpiries.Count > 5 || run.RecentKills.Count > 10 || run.FeastExpiries.Exists(x => x < 0) ||
                run.RecentKills.Exists(x => x < 0 || x > combat.Time.Microseconds)) throw new InvalidOperationException("Invalid run charge clocks.");
            combat.FeastExpiries.AddRange(run.FeastExpiries); combat.RecentKills.AddRange(run.RecentKills);
            if (debtTicks != null) foreach (var tick in debtTicks)
            {
                var amount = V(tick.amount);
                if (amount.CompareTo(GameNumber.Zero) <= 0 || L(tick.due) < combat.Time.Microseconds) throw new InvalidOperationException("Invalid deferred damage.");
                combat.DebtTicks.Add(L(tick.due), amount);
            }
            if (expCreditedEnemies != null)
                foreach (var id in expCreditedEnemies) combat.ExpCreditedEnemies.Add(U(id));
            if (petCreditedEnemies != null && petCreditedEnemies.Length > 0)
            {
                combat.PetCreditedEnemies = new HashSet<ulong>(petCreditedEnemies.Select(U));
                if (combat.PetCreditedEnemies.Count != petCreditedEnemies.Length)
                    throw new IncompatibleSaveException("Duplicate pet kill receipt.");
            }
            if (expGrantedForKills != null)
            {
                bool coefficientPresent = !string.IsNullOrEmpty(expGrantedForKills.coefficient);
                bool exponentPresent = !string.IsNullOrEmpty(expGrantedForKills.exponent);
                if (coefficientPresent != exponentPresent)
                    throw new InvalidOperationException("Incomplete saved per-kill EXP amount.");
                if (coefficientPresent)
                    combat.ExpGrantedForKills = GameNumber.ParseCanonical(expGrantedForKills.coefficient, expGrantedForKills.exponent);
            }
            foreach (var actor in actors)
                combat.Actors.Add(new ActorState { PowerAmounts=(actor.powerAmounts??Array.Empty<PowerAmountDto>()).ToDictionary(x=>x.id,x=>V(x.amount)),ExtraPowers=ParseIds(actor.extraPowers??Array.Empty<string>()),PowerCounters=(actor.powerCounters??Array.Empty<CountDto>()).ToDictionary(x=>x.id,x=>L(x.value)),PowerReady=(actor.powerReady??Array.Empty<CooldownDto>()).ToDictionary(x=>new ContentId(x.effectId),x=>new SimTime(L(x.readyAt))), InterruptedBuff = actor.interruptedBuff, StunSpent = actor.stunSpent, MarkedByHero = actor.markedByHero, BleedPacket = actor.bleedPacket == null ? GameNumber.Zero : V(actor.bleedPacket), ScarCap = actor.scarCap == null ? GameNumber.Zero : V(actor.scarCap), BleedTicks = actor.bleedTicks, ConnectedHits = actor.connectedHits, RepliesSinceHit = actor.repliesSinceHit, RhythmAttempts = actor.rhythmAttempts, AcidHits = actor.acidHits, HitsAgainstHero = actor.hitsAgainstHero,
                    EndlessLevel=actor.endlessLevel,VisualDefinitionId=Optional(actor.visualDefinitionId),
                    DodgesByHero = actor.dodgesByHero, CappedAccuracy = actor.cappedAccuracy, DodgedThree = actor.dodgedThree, HitThree = actor.hitThree, WasDodged = actor.wasDodged, SilencedUntil = new SimTime(string.IsNullOrEmpty(actor.silencedUntil) ? 0 : L(actor.silencedUntil)), SilenceApplied = actor.silenceApplied, DebuffedHero = actor.debuffedHero, SealHits = actor.sealHits, SealedPassive = Optional(actor.sealedPassive), Breached = actor.breached, MissedThreeTimes = actor.missedThreeTimes, InstanceId = U(actor.instanceId), DefinitionId = new ContentId(actor.definitionId),
                    Hp = GameNumber.ParseCanonical(actor.hpCoefficient, actor.hpExponent), MaxHp = GameNumber.ParseCanonical(actor.maxHpCoefficient, actor.maxHpExponent),
                    IsHero = actor.isHero, DistanceFromHero = actor.distanceFromHero,
                    StunnedUntil = string.IsNullOrEmpty(actor.stunnedUntil) ? new SimTime(0) : new SimTime(L(actor.stunnedUntil)),
                    Life = (ActorLifeState)actor.life,
                    AttackClockRevision = L(actor.attackClockRevision), NextAttackAt = new SimTime(L(actor.nextAttackAt)),
                    RegenAnchorAt = string.IsNullOrEmpty(actor.regenAnchorAt) ? new SimTime(L(combatTime)) : new SimTime(L(actor.regenAnchorAt)),
                    RegenAnchorHp = GameNumber.ParseCanonical(actor.regenAnchorHpCoefficient, actor.regenAnchorHpExponent) });
            if (combat.ExpGrantedForKills.CompareTo(GameNumber.Zero) < 0 ||
                combat.ExpCreditedEnemies.Count > combat.Actors.Count)
                throw new InvalidOperationException("Invalid saved per-kill EXP accounting.");
            foreach (var id in combat.ExpCreditedEnemies)
                if (!combat.Actors.Exists(actor => !actor.IsHero && actor.InstanceId == id && actor.Life == ActorLifeState.Dead))
                    throw new InvalidOperationException("Credited enemy is absent or alive in save.");
            combat.PetBattle = petBattle?.Restore(account.Pets, combat);
            if (combat.PetCreditedEnemies != null && (schemaVersion < PetsSchemaVersion ||
                combat.PetCreditedEnemies.Any(id => !combat.Actors.Exists(actor =>
                    !actor.IsHero && actor.InstanceId == id && actor.Life == ActorLifeState.Dead))))
                throw new IncompatibleSaveException("Invalid pet kill receipt.");
            foreach (var effect in effects)
                combat.Effects.Add(new EffectInstanceState { InstanceId = U(effect.instanceId), DefinitionId = new ContentId(effect.definitionId),
                    SourceActorId = U(effect.sourceActorId), OwnerActorId = U(effect.ownerActorId),
                    CreatedAt = new SimTime(L(effect.createdAt)), ExpiresAt = new SimTime(L(effect.expiresAt)),
                    Stacks = effect.stacks, Revision = L(effect.revision) });
            if (powerCooldowns != null)
                foreach (var cooldown in powerCooldowns)
                    combat.PowerCooldowns.Add(new ContentId(cooldown.effectId), new SimTime(L(cooldown.readyAt)));
            foreach (var entry in pendingEvents)
                combat.PendingEvents.Add(ParseEvent(entry));
            if (pausedEvents != null)
                foreach (var entry in pausedEvents) combat.PausedEvents.Add(ParseEvent(entry));
            var random = new SessionRandomState { RootSeed = U(rootSeed), Combat = Parse(combatRng),
                Loot = Parse(lootRng), Offers = Parse(offersRng), Offline = Parse(offlineRng) };
            var offline = new OfflineAccountingState { AccountedThroughUtc = offlineAccountedThroughUtc,
                Residual = offlineResidual, LastOperationId = offlineLastOperationId,
                Suspended = offlineSuspended };
            var state = new GameState(account, run, combat, expected, random, offline)
            {
                Revision=L(stateRevision),
                RequiresRecoveryClockRefresh=!fixedDeathRecovery&&combat.Actors.Exists(a=>a.IsHero&&a.Life==ActorLifeState.Downed)
            };
            if(schemaVersion>=5)(shop??throw new InvalidOperationException("Missing shop state.")).Apply(state);if(schemaVersion>=6)(carry??throw new InvalidOperationException("Missing carry state.")).Apply(state);
            if (recentOperationIds != null) state.RecentOperationIds.AddRange(recentOperationIds);
            ReviewPowers.ReconcileUnlocks(state, catalog);
            Validate(state, catalog);
            return state;
        }

        private static void Validate(GameState state, ContentCatalog catalog)
        {
            if (state.Revision < 0 || !catalog.Stages.ContainsKey(state.Run.SelectedStageId)) throw new InvalidOperationException("Invalid saved run state.");
            if (state.Run.Exp.Coefficient.Sign < 0) throw new InvalidOperationException("Negative saved EXP.");
            if (state.Account.CompletedRunCount < 0) throw new InvalidOperationException("Invalid completed-run count.");
            if(state.Account.CumulativeDamageTaken.CompareTo(GameNumber.Zero)<0 ||
                state.Versions.Schema<7 && !state.Account.CumulativeDamageTaken.IsZero)
                throw new InvalidOperationException("Invalid cumulative damage taken.");
            ResetRules.Validate(state.Account,false);
            EndlessProgression.Validate(state);
            foreach(var id in state.Account.SeenEnemyModels) if(!catalog.Enemies.ContainsKey(id)||EndlessContent.IsEnemy(id))throw new InvalidOperationException("Invalid encountered model.");
            if(state.Run.HighestResetDepth<0)throw new InvalidOperationException("Invalid reset depth.");
            foreach(var pair in state.Run.FirstRunStageDrops)
                if(state.Account.CompletedRunCount!=0||!StageTraversal.UsesFirstRunLootMinimum(pair.Key)||
                    pair.Value<1||pair.Value>StageTraversal.FirstRunItemMinimum||
                    !state.Run.StageRequiredClears.ContainsKey(pair.Key)||state.Run.CompletedStages.Contains(pair.Key))
                    throw new InvalidOperationException("Invalid first-run stage drop count.");
            if(state.Account.HighestResetDepth<0)throw new InvalidOperationException("Invalid account reset depth.");
            foreach(var pair in state.Run.StageEncounterRequirements)
                if(!catalog.Stages.TryGetValue(pair.Key,out var definition)||definition.IsBossStage||pair.Value<1||pair.Value>definition.BaseRequiredEncounters)
                    throw new InvalidOperationException("Invalid Stage requirement snapshot.");
            foreach (var purchase in state.Run.PurchasedStats)
                if (!PrimaryStatProgression.IsKnownId(purchase.Key) || purchase.Value < 0)
                    throw new InvalidOperationException("Invalid purchased primary stat: " + purchase.Key);
            foreach (var pair in state.Run.StageRequiredClears)
                if (!catalog.Stages.TryGetValue(pair.Key, out var stage) || stage.IsBossStage ||
                    pair.Value < 0 || pair.Value > StageTraversal.Required(state.Run,stage,state.Account))
                    throw new InvalidOperationException("Invalid saved Stage clear count: " + pair.Key);
            foreach (var completed in state.Run.CompletedStages)
            {
                if (!catalog.Stages.TryGetValue(completed, out var stage))
                    throw new InvalidOperationException("Unknown completed Stage: " + completed);
                if (!stage.IsBossStage && (!state.Run.StageRequiredClears.TryGetValue(completed, out long count) ||
                    count != StageTraversal.Required(state.Run,stage,state.Account)))
                    throw new InvalidOperationException("Completed Stage has incomplete required progress: " + completed);
            }
            var orderedCompleted = new HashSet<ContentId>();
            foreach (var completed in state.Run.CompletedStageOrder)
                if (!orderedCompleted.Add(completed) || !state.Run.CompletedStages.Contains(completed))
                    throw new InvalidOperationException("Invalid completed Stage order.");
            if (orderedCompleted.Count != state.Run.CompletedStages.Count)
                throw new InvalidOperationException("Completed Stage order is incomplete.");
            var milestones = new Dictionary<ContentId, ProgressMilestone>();
            foreach (var location in catalog.Locations.Values)
                foreach (var milestone in location.Milestones)
                    if (!milestones.TryAdd(milestone.Id, milestone))
                        throw new InvalidOperationException("Duplicate milestone identity across Locations.");
            var endlessChoice = EndlessProgression.PowerChoice;
            if (catalog.Stages.ContainsKey(EndlessContent.StageId) && state.Run.EndlessCleared >= endlessChoice.Point)
                milestones.Add(endlessChoice.Id, endlessChoice);
            foreach (var triggered in state.Run.TriggeredMilestones)
                if (!milestones.ContainsKey(triggered)) throw new InvalidOperationException("Unknown triggered milestone: " + triggered);
            foreach (var pending in state.Run.PendingPowerChoiceMilestones)
                if (!state.Run.TriggeredMilestones.Contains(pending) || !milestones.TryGetValue(pending, out var milestone) ||
                    milestone.Kind != ProgressMilestoneKind.PowerChoice)
                    throw new InvalidOperationException("Invalid pending Power-choice milestone: " + pending);
            if (new HashSet<ContentId>(state.Run.PendingPowerChoiceMilestones).Count != state.Run.PendingPowerChoiceMilestones.Count)
                throw new InvalidOperationException("Duplicate pending Power-choice milestone.");
            foreach (var power in state.Account.UnlockedPowers)
                if (!catalog.Powers.ContainsKey(power)) throw new InvalidOperationException("Unknown unlocked Power: " + power);
            foreach (var power in state.Run.OwnedPowers)
                if (!catalog.Powers.ContainsKey(power) || !state.Account.UnlockedPowers.Contains(power))
                    throw new InvalidOperationException("Unknown or locked owned Power: " + power);
            var itemIds = new HashSet<ulong>();
            var itemsById = new Dictionary<ulong, ItemInstanceState>();
            foreach (var item in state.Run.Inventory)
            {
                if (item.InstanceId == 0 || item.InstanceId >= state.Run.NextItemSequence ||
                    !itemIds.Add(item.InstanceId) || !catalog.Items.ContainsKey(item.DefinitionId) ||
                    item.ItemLevel < 1 || item.AffixIds == null)
                    throw new InvalidOperationException("Invalid saved item instance.");
                GameSession.ValidateItemAffixes(item, catalog);
                itemsById.Add(item.InstanceId, item);
            }
            if (state.Run.NextItemSequence == 0)
                throw new InvalidOperationException("Saved item sequence is zero.");
            foreach (var slot in state.Run.EquippedItems)
                if (string.IsNullOrWhiteSpace(slot.Key) || !itemsById.TryGetValue(slot.Value, out var item) ||
                    !StringComparer.Ordinal.Equals(catalog.Items[item.DefinitionId].Slot, slot.Key))
                    throw new InvalidOperationException("Invalid equipped item reference.");
            var pendingIds=new HashSet<ulong>();
            foreach(var id in state.Run.PendingEquipment)
                if(!pendingIds.Add(id)||!itemsById.TryGetValue(id,out var pending)||
                    state.Run.EquippedItems.ContainsValue(id)||!catalog.Locations.ContainsKey(pending.SourceLocationId))
                    throw new InvalidOperationException("Invalid pending equipment queue or provenance.");
            if (state.Run.PendingPowerOffer.Count == 0)
            {
                if (!string.IsNullOrEmpty(state.Run.ActivePowerOfferMilestoneId.Value))
                    throw new InvalidOperationException("Offer source without offer options.");
            }
            else
            {
                if (state.Run.PendingPowerChoiceMilestones.Count == 0 ||
                    !state.Run.PendingPowerChoiceMilestones.Contains(state.Run.ActivePowerOfferMilestoneId))
                    throw new InvalidOperationException("Power offer does not match first pending choice.");
                if (!milestones.TryGetValue(state.Run.ActivePowerOfferMilestoneId, out var source))
                    throw new InvalidOperationException("Power offer source is unknown.");
                var uniqueOptions = new HashSet<ContentId>();
                foreach (var option in state.Run.PendingPowerOffer)
                    if (!uniqueOptions.Add(option) || !catalog.Powers.ContainsKey(option) ||
                         (source.Id.Value != "location-01.starter-choice" && !state.Account.UnlockedPowers.Contains(option)) ||
                         !ReviewPowers.CanOffer(state.Account, option) || state.Run.OwnedPowers.Contains(option) ||
                         (option.Value == "P101" && !state.Account.UnlockedPowers.Contains(option)) ||
                         (source.FixedOfferOptions.Count != 0 && !Contains(source.FixedOfferOptions, option) &&
                             !(source.Id.Value == "location-01.starter-choice" &&
                               (option.Value == "P013" || option.Value == "P015" || option.Value == "P101" ||
                                (option.Value == "N81" && state.Account.UnlockedPowers.Contains(option))))))
                        throw new InvalidOperationException("Invalid saved Power offer option: " + option);
            }
            if (state.RecentOperationIds.Count > 1024 || new HashSet<string>(state.RecentOperationIds, StringComparer.Ordinal).Count != state.RecentOperationIds.Count)
                throw new InvalidOperationException("Invalid saved operation history.");
            foreach (var id in state.RecentOperationIds)
                if (string.IsNullOrWhiteSpace(id)) throw new InvalidOperationException("Invalid saved operation ID.");
            if (state.Combat.NextScheduleSequence == 0 || state.Combat.NextActorSequence == 0 || state.Combat.NextEffectSequence == 0)
                throw new InvalidOperationException("Invalid saved instance sequence.");
            var actorIds = new HashSet<ulong>();
            foreach (var actor in state.Combat.Actors)
            {
                if (actor.ConnectedHits < 0 || actor.ConnectedHits > 10 || actor.RepliesSinceHit < 0 || actor.RepliesSinceHit > 2) throw new InvalidOperationException("Invalid ordinary hit counters.");
                if (actor.RhythmAttempts < 0 || actor.RhythmAttempts > 2 || actor.AcidHits < 0 || actor.AcidHits > 2 ||
                    actor.HitsAgainstHero < 0 || actor.HitsAgainstHero > 3 || actor.DodgesByHero < 0 || actor.DodgesByHero > 3) throw new InvalidOperationException("Invalid enemy hit counters.");
                bool sealedPower = !string.IsNullOrEmpty(actor.SealedPassive.Value);
                if (actor.SealHits < 0 || actor.SealHits > 5)
                    throw new InvalidOperationException("Invalid seal progress.");
                if (actor.IsHero)
                {
                    if (actor.SealHits != 0 || sealedPower && !state.Run.OwnedPowers.Any(power =>
                        catalog.Powers[power].EffectIds.Contains(actor.SealedPassive)))
                        throw new InvalidOperationException("Invalid sealed hero effect.");
                }
                else if (actor.SealHits != 0 || sealedPower)
                {
                    var powers = EnemyPowerRules.Powers(catalog, actor);
                    var legacyPassives = EnemyPowerRules.Passives(catalog, actor);
                    if (!state.Run.OwnedPowers.Contains(new ContentId("N59")) || (actor.SealHits == 5) != sealedPower ||
                        (powers.Count < 2 && legacyPassives.Count < 2) ||
                        sealedPower && !powers.Contains(actor.SealedPassive) && !legacyPassives.Contains(actor.SealedPassive))
                        throw new InvalidOperationException("Invalid sealed enemy ability.");
                }
                if (!actorIds.Add(actor.InstanceId) || actor.Hp.CompareTo(GameNumber.Zero) < 0 || actor.Hp.CompareTo(actor.MaxHp) > 0)
                    throw new InvalidOperationException("Invalid actor identity or HP in save.");
                if (actor.RegenAnchorAt.CompareTo(state.Combat.Time) > 0 || actor.RegenAnchorHp.CompareTo(GameNumber.Zero) < 0 ||
                    actor.RegenAnchorHp.CompareTo(actor.MaxHp) > 0)
                    throw new InvalidOperationException("Invalid regeneration anchor in save.");
                if (!actor.IsHero && !catalog.Enemies.ContainsKey(actor.DefinitionId)) throw new InvalidOperationException("Unknown enemy in save: " + actor.DefinitionId);
                if (double.IsNaN(actor.DistanceFromHero) || double.IsInfinity(actor.DistanceFromHero) ||
                    actor.DistanceFromHero < 0d || actor.StunnedUntil.Microseconds < 0)
                    throw new InvalidOperationException("Invalid saved combat formation or stun state.");
            }
            foreach (var cooldown in state.Combat.PowerCooldowns)
                if (!catalog.Effects.ContainsKey(cooldown.Key) || cooldown.Value.Microseconds < 0)
                    throw new InvalidOperationException("Invalid saved Power cooldown.");
            foreach (var effect in state.Combat.Effects)
                if (!catalog.Effects.ContainsKey(effect.DefinitionId) || !actorIds.Contains(effect.OwnerActorId) || effect.Stacks <= 0)
                    throw new InvalidOperationException("Unknown or invalid effect in save.");
            if (state.Versions.Schema >= ExpansionSchemaVersion) ValidateExpansionEffects(state, catalog);
            if (!string.IsNullOrEmpty(state.Combat.Boss.PhaseId.Value))
            {
                bool knownPhase = false;
                foreach (var cycle in catalog.BossCycles.Values)
                    if (state.Combat.Boss.PhaseId == cycle.NormalPhaseId ||
                        state.Combat.Boss.PhaseId == cycle.FortifyPhaseId ||
                        state.Combat.Boss.PhaseId == cycle.ExposedPhaseId)
                        knownPhase = true;
                if (!knownPhase || state.Combat.Boss.TransitionRevision <= 0 ||
                    state.Combat.Boss.Counter < 0 || state.Combat.Boss.EnteredAt.CompareTo(state.Combat.Time) > 0)
                    throw new InvalidOperationException("Invalid saved Boss phase state.");
            }
            SimulationScheduler.Restore(state.Combat.Time, state.Combat.NextScheduleSequence, state.Combat.PendingEvents);
            var sequenceIds = new HashSet<ulong>();
            foreach (var entry in state.Combat.PendingEvents) sequenceIds.Add(entry.Sequence);
            foreach (var entry in state.Combat.PausedEvents)
                if (entry.Sequence == 0 || entry.Sequence >= state.Combat.NextScheduleSequence ||
                    !sequenceIds.Add(entry.Sequence) || entry.Due.CompareTo(state.Combat.DownedStartedAt) < 0)
                    throw new InvalidOperationException("Invalid paused scheduler event in save.");
            bool heroDowned = false;
            foreach (var actor in state.Combat.Actors) if (actor.IsHero && actor.Life == ActorLifeState.Downed) heroDowned = true;
            if (heroDowned && (state.Combat.DownedStartedAt.CompareTo(state.Combat.Time) > 0 ||
                !state.Combat.PendingEvents.Exists(entry => entry.Kind == ScheduledEventKind.Revive)))
                throw new InvalidOperationException("Downed hero has no valid revive continuation.");
            if (!Enum.IsDefined(typeof(HeroDownedAttackClockPolicy), state.Combat.DownedAttackPolicy))
                throw new InvalidOperationException("Unknown saved downed attack-clock policy.");
            if (!heroDowned && state.Combat.PausedEvents.Count > 0)
                throw new InvalidOperationException("Paused clocks require a downed hero.");
            decimal residual = decimal.Parse(state.Offline.Residual, NumberStyles.Float, CultureInfo.InvariantCulture);
            if (residual < 0 || residual >= 1) throw new InvalidOperationException("Invalid offline residual.");
        }

        private static void ValidateExpansionEffects(GameState state, ContentCatalog catalog)
        {
            var combat = state.Combat;
            if (catalog.Balance == null) throw new InvalidOperationException("Schema7 validation requires the compiled balance.");
            var stats = new CatalogCombatStatsProvider(state.Run, catalog, catalog.Balance,
                new CatalogEnemyStatsProvider(catalog, catalog.Balance), state.Account);
            var actors = new Dictionary<ulong, ActorState>();
            foreach (var actor in combat.Actors)
            {
                if (actor.InstanceId == 0 || actor.InstanceId >= combat.NextActorSequence ||
                    !Enum.IsDefined(typeof(ActorLifeState), actor.Life) || actor.MaxHp.CompareTo(GameNumber.Zero) <= 0)
                    throw new InvalidOperationException("Invalid expansion actor/allocator.");
                if (EndlessContent.IsEnemy(actor.DefinitionId))
                {
                    if (actor.EndlessLevel < 1 || actor.EndlessLevel > EndlessContent.MaxLevel ||
                        !catalog.Enemies.ContainsKey(actor.VisualDefinitionId) || EndlessContent.IsEnemy(actor.VisualDefinitionId))
                        throw new InvalidOperationException("Invalid endless actor.");
                    if (EndlessProgression.HasRolledPowers(actor))
                    {
                        EnemyPowerRules.ValidateEndlessRoll(catalog, actor);
                        if (EndlessProgression.IsBoss(actor) && combat.Actors.Count != 2)
                            throw new InvalidOperationException("An Endless boss must be the only enemy.");
                    }
                    else if (!state.Account.SeenEnemyModels.Contains(actor.VisualDefinitionId))
                        throw new InvalidOperationException("Invalid legacy endless actor.");
                }
                actors.Add(actor.InstanceId, actor);
                if (actor.MaxHp != stats.Resolve(actor, combat).MaxHp)
                    throw new InvalidOperationException("Expansion actor MaxHP disagrees with reconstructed effects/build.");
            }
            var events = new List<ScheduledEvent>(combat.PendingEvents);
            events.AddRange(combat.PausedEvents);
            var ownedEffects = new HashSet<ContentId>();
            foreach (var powerId in state.Run.OwnedPowers)
                foreach (var effectId in catalog.Powers[powerId].EffectIds) ownedEffects.Add(effectId);
            var ids = new HashSet<ulong>();
            var kineticOwners = new HashSet<ulong>();
            foreach (var effect in combat.Effects)
            {
                bool enemyPower = actors.TryGetValue(effect.SourceActorId, out var source) && !source.IsHero && EnemyPowerRules.Powers(catalog,source).Any(p => catalog.Powers[p].EffectIds.Contains(effect.DefinitionId));
                bool enemyCast = source != null && !source.IsHero &&
                    Contains(EnemyPowerRules.AuthoredHitEffects(catalog.Enemies[source.DefinitionId], source), effect.DefinitionId);
                if (!enemyPower && !enemyCast && !ownedEffects.Contains(effect.DefinitionId) || effect.InstanceId == 0 || !ids.Add(effect.InstanceId) || effect.InstanceId >= combat.NextEffectSequence ||
                    !actors.ContainsKey(effect.SourceActorId) || !actors.ContainsKey(effect.OwnerActorId) ||
                    effect.Stacks < 1 || effect.Stacks > (effect.DefinitionId.Value == EffectDefinition.KineticStrikeBuff ? EffectDefinition.KineticStrikeStackLimit : 1) ||
                    effect.Revision <= 0 || effect.CreatedAt.Microseconds < 0 ||
                    effect.CreatedAt.CompareTo(combat.Time) > 0 || effect.ExpiresAt.CompareTo(effect.CreatedAt) <= 0)
                    throw new InvalidOperationException("Invalid expansion effect identity/lifetime.");
                var definition = catalog.Effects[effect.DefinitionId];
                EffectCapabilities.Validate(definition);
                if (definition.Id.Value == EffectDefinition.KineticStrikeBuff && !kineticOwners.Add(effect.OwnerActorId))
                    throw new InvalidOperationException("Kinetic Strike requires one shared timer per actor.");
                var owner = actors[effect.OwnerActorId];
                bool opposing=definition.Recipient==EffectRecipient.HitTarget||definition.Recipient==EffectRecipient.IncomingSource||definition.Recipient==EffectRecipient.PrimaryEnemy;
                bool validOwner=opposing?source.IsHero!=owner.IsHero:source.InstanceId==owner.InstanceId;
                if(definition.Operation!=EffectOperation.ModifyStat||definition.Duration.Microseconds<=0||!validOwner||(!source.IsHero&&!enemyPower&&!enemyCast))throw new InvalidOperationException("Invalid expansion effect ownership/capability.");
                if (combat.Active || combat.Actors.Exists(a => a.IsHero && a.Life == ActorLifeState.Downed))
                {
                    int matches = 0;
                    foreach (var entry in events)
                        if (entry.Kind == ScheduledEventKind.EffectExpire && entry.Owner.Value == effect.InstanceId &&
                            entry.OwnerRevision == effect.Revision && entry.DefinitionId == effect.DefinitionId && entry.Due.Equals(effect.ExpiresAt)) matches++;
                    if (matches != 1) throw new InvalidOperationException("Expansion effect needs exactly one matching expiry.");
                }
            }
            foreach (var entry in events)
            {
                if (!Enum.IsDefined(typeof(ScheduledEventKind), entry.Kind)) throw new InvalidOperationException("Unknown expansion event.");
                if (entry.Kind == ScheduledEventKind.EffectExpire)
                {
                    // Stale revisions remain harmless, but the owner and definition must still be known.
                    if (!catalog.Effects.TryGetValue(entry.DefinitionId, out var definition) || definition.Duration.Microseconds <= 0 ||
                        entry.Owner.Value == 0 || entry.Owner.Value >= combat.NextEffectSequence || entry.OwnerRevision <= 0)
                        throw new InvalidOperationException("Invalid expansion expiry reference.");
                }
                else if (entry.Kind == ScheduledEventKind.BossTransition)
                {
                    if (!actors.TryGetValue(entry.Owner.Value, out var boss) || boss.IsHero ||
                        !catalog.BossCycles.ContainsKey(entry.DefinitionId) ||
                        catalog.Enemies[boss.DefinitionId].BehaviorId != entry.DefinitionId || entry.OwnerRevision <= 0)
                        throw new InvalidOperationException("Invalid expansion Boss cycle event.");
                }
                else if (entry.Kind == ScheduledEventKind.PeriodicTick)
                {
                    var power = entry.DefinitionId.Value;
                    var powerId = new ContentId(power.StartsWith("N19.",StringComparison.Ordinal) ? "N19" : power);
                    if (!actors.ContainsKey(entry.Owner.Value) || (power.StartsWith("enemy.",StringComparison.Ordinal)
                        ? !EnemyPowerRules.Powers(catalog,actors[entry.Owner.Value]).Contains(new ContentId(power.Split('.')[1]))
                        : !state.Run.OwnedPowers.Contains(powerId)))
                        throw new InvalidOperationException("Unowned Power tick.");
                }
                else if (entry.Kind == ScheduledEventKind.PetBoundary)
                {
                    var ability = combat.PetBattle?.Find(entry.Owner.Value);
                    if (ability == null || ability.Definition.Id != entry.DefinitionId || entry.OwnerRevision != 1 ||
                        (entry.Due.Microseconds != ability.Until && entry.Due.Microseconds < ability.ReadyAt))
                        throw new InvalidOperationException("Invalid pet scheduler event.");
                }
                else if (
                    !actors.TryGetValue(entry.Owner.Value, out var actor) || entry.DefinitionId != actor.DefinitionId ||
                    entry.OwnerRevision <= 0 || entry.Kind == ScheduledEventKind.Revive && (!actor.IsHero || actor.Life != ActorLifeState.Downed))
                    throw new InvalidOperationException("Invalid expansion event actor/capability.");
            }
            foreach (var cooldown in combat.PowerCooldowns)
                if (!ownedEffects.Contains(cooldown.Key) || catalog.Effects[cooldown.Key].Cooldown.Microseconds <= 0)
                    throw new InvalidOperationException("Effect does not support cooldown.");
        }

        private static NumberDto N(GameNumber value) => new NumberDto { coefficient = S(value.Coefficient), exponent = S(value.Exponent) };
        private static ScheduledEventDto Event(ScheduledEvent entry) => new ScheduledEventDto
        {
            due = S(entry.Due.Microseconds), priority = entry.PhasePriority, sequence = S(entry.Sequence),
            kind = (int)entry.Kind, ownerId = S(entry.Owner.Value), ownerRevision = S(entry.OwnerRevision),
            definitionId = entry.DefinitionId.Value
        };
        private static ScheduledEvent ParseEvent(ScheduledEventDto entry) => new ScheduledEvent(new SimTime(L(entry.due)),
            entry.priority, U(entry.sequence), (ScheduledEventKind)entry.kind, new InstanceId(U(entry.ownerId)),
            L(entry.ownerRevision), Optional(entry.definitionId));
        private static GameNumber V(NumberDto value) => value == null
            ? throw new FormatException("Saved GameNumber is missing.")
            : GameNumber.ParseCanonical(value.coefficient, value.exponent);
        private static RngDto R(RngStreamState value) => new RngDto { state = S(value.State), increment = S(value.Increment) };
        private static RngStreamState Parse(RngDto value) => new RngStreamState { State = U(value.state), Increment = U(value.increment) };
        private static string S(object value) => value is System.Numerics.BigInteger big
            ? big.ToString(CultureInfo.InvariantCulture) : Convert.ToString(value, CultureInfo.InvariantCulture);
        private static long L(string value) => long.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
        private static ulong U(string value) => ulong.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
        private static ContentId Optional(string value) => string.IsNullOrEmpty(value) ? default : new ContentId(value);
        private static string[] Ids(IEnumerable<ContentId> values) { var result = new List<string>(OrderedIds(values)); result.Sort(StringComparer.Ordinal); return result.ToArray(); }
        private static string[] OrderedIds(IEnumerable<ContentId> values) { var result = new List<string>(); foreach (var value in values) result.Add(value.Value); return result.ToArray(); }
        private static ContentId[] ParseIds(string[] values) { var result = new ContentId[values.Length]; for (int i = 0; i < result.Length; i++) result[i] = new ContentId(values[i]); return result; }
        private static CountDto[] Counts(Dictionary<ContentId, long> values) { var result = new List<CountDto>(); foreach (var value in values) result.Add(new CountDto { id = value.Key.Value, value = S(value.Value) }); result.Sort((a, b) => StringComparer.Ordinal.Compare(a.id, b.id)); return result.ToArray(); }
        private static void Add(HashSet<ContentId> target, string[] values) { foreach (var value in values) if (!target.Add(new ContentId(value))) throw new InvalidOperationException("Duplicate saved ID: " + value); }
        private static void Add(List<ContentId> target, string[] values) { foreach (var value in values) target.Add(new ContentId(value)); }
        private static void Add(Dictionary<ContentId, long> target, CountDto[] values) { foreach (var value in values) target.Add(new ContentId(value.id), L(value.value)); }
        private static bool Contains(IReadOnlyList<ContentId> values, ContentId target)
        { foreach (var value in values) if (value == target) return true; return false; }
    }
}
