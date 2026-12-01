using System;
using IBM.Domain;

namespace IBM.Application
{
    public enum AdvertisementState { Showing, Checking, Succeeded, Cancelled, Failed, Abandoned }
    public enum AdvertisementOutcome { Unknown, VerifiedSuccess, Cancelled, Failed }
    public sealed class OfflineRewardOffer
    {
        public long Sequence; public string SettlementId, RunId;
        public int AppliedCapSeconds; public decimal EligibleSeconds; public GameNumber Exp;
        public bool IncludesPendingAttempt;
        public System.Collections.Generic.List<OfflineRewardBatch> Batches=new System.Collections.Generic.List<OfflineRewardBatch>();
        public OfflineRewardOffer Copy()
        {
            var copy=(OfflineRewardOffer)MemberwiseClone();
            copy.Batches=new System.Collections.Generic.List<OfflineRewardBatch>();
            foreach(var batch in Batches)copy.Batches.Add(batch.Copy());
            return copy;
        }
    }
    public sealed class OfflineRewardBatch
    {
        public ContentId StageId;
        public long Clears;
        public System.Collections.Generic.List<ItemInstanceState> Items=new System.Collections.Generic.List<ItemInstanceState>();
        public OfflineRewardBatch Copy()
        {
            var copy=new OfflineRewardBatch{StageId=StageId,Clears=Clears};
            foreach(var item in Items)copy.Items.Add(item.Copy());
            return copy;
        }
    }
    public sealed class AdvertisementAttempt
    {
        public long Sequence; public string Id, ProfileId, Placement, RunId, TargetId;
        public AdvertisementState State; public bool CanAbandon;
        public OfflineRewardOffer Reward;
        public bool Pending=>State==AdvertisementState.Showing||State==AdvertisementState.Checking;
        public AdvertisementAttempt Copy(){var c=(AdvertisementAttempt)MemberwiseClone();c.Reward=Reward?.Copy();return c;}
    }
    public sealed class AdvertisementRewards
    {
        public long SettlementSequence, AttemptSequence, PaidSettlementSequence;
        public long CombatBoostExpiresUtcTicks;
        public OfflineRewardOffer Offer;
        public AdvertisementAttempt Attempt;
        public bool Pending=>Attempt!=null&&Attempt.Pending;
        public bool PendingFor(string placement)=>Pending&&Attempt.Placement==placement;
        public AdvertisementRewards Copy()=>new AdvertisementRewards{SettlementSequence=SettlementSequence,AttemptSequence=AttemptSequence,
            PaidSettlementSequence=PaidSettlementSequence,CombatBoostExpiresUtcTicks=CombatBoostExpiresUtcTicks,Offer=Offer?.Copy(),Attempt=Attempt?.Copy()};
        public void Validate(string profile,string run)
        {
            if(CombatBoostExpiresUtcTicks<0||CombatBoostExpiresUtcTicks>DateTime.MaxValue.Ticks)throw new InvalidOperationException("Invalid combat boost deadline.");
            if(SettlementSequence<0||AttemptSequence<0||PaidSettlementSequence<0||PaidSettlementSequence>SettlementSequence)throw new InvalidOperationException("Invalid ad sequence.");
            ValidateOffer(Offer,run);
            if(Attempt!=null)
            {
                if(Attempt.Sequence!=AttemptSequence||Attempt.Sequence<=0||Attempt.Id!=AttemptId(profile,AttemptSequence)||Attempt.ProfileId!=profile||
                    (Attempt.Placement!="offline.exp"&&Attempt.Placement!="reset.carry"&&Attempt.Placement!=RefundResetUpgradesCommand.AdPlacement&&Attempt.Placement!="combat.revive"&&Attempt.Placement!=CombatBoostRules.Placement&&Attempt.Placement!="daily.crystals"&&
                     Attempt.Placement!=GameSession.PetIncubationAdPlacement)||!Enum.IsDefined(typeof(AdvertisementState),Attempt.State)||string.IsNullOrEmpty(Attempt.RunId)||Attempt.Pending&&Attempt.RunId!=run)
                    throw new InvalidOperationException("Invalid advertisement attempt.");
                if(Attempt.Placement=="offline.exp")
                {
                    if(Attempt.Reward==null||Attempt.RunId!=Attempt.Reward.RunId||Attempt.TargetId!=Attempt.Reward.SettlementId)throw new InvalidOperationException("Invalid offline target.");
                    ValidateOffer(Attempt.Reward,Attempt.Pending?run:Attempt.RunId);
                    if(Attempt.State==AdvertisementState.Succeeded&&PaidSettlementSequence<Attempt.Reward.Sequence)throw new InvalidOperationException("Missing ad receipt.");
                }
                else if(Attempt.Placement=="daily.crystals")
                {if(!DateTime.TryParseExact(Attempt.TargetId,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out _)||Attempt.Reward!=null)throw new InvalidOperationException("Invalid daily target.");}
                else if(Attempt.Placement=="combat.revive")
                {if(string.IsNullOrEmpty(Attempt.TargetId)||Attempt.Reward!=null)throw new InvalidOperationException("Invalid revive target.");}
                else if (Attempt.Placement == GameSession.PetIncubationAdPlacement)
                {
                    if (!ulong.TryParse(Attempt.TargetId, System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out ulong incubationId) ||
                        incubationId == 0 || Attempt.Reward != null)
                        throw new InvalidOperationException("Invalid incubation advertisement target.");
                }
                else if(Attempt.TargetId!=Attempt.RunId||Attempt.Reward!=null)throw new InvalidOperationException("Invalid run advertisement target.");
            }
        }
        void ValidateOffer(OfflineRewardOffer offer,string run)
        {if(offer!=null&&(offer.Sequence<=0||offer.Sequence>SettlementSequence||string.IsNullOrEmpty(offer.SettlementId)||offer.RunId!=run||offer.Exp.CompareTo(GameNumber.Zero)<0||offer.AppliedCapSeconds<=0||offer.EligibleSeconds<0||offer.EligibleSeconds>offer.AppliedCapSeconds||offer.Batches==null))throw new InvalidOperationException("Invalid offline offer.");}
        public static string AttemptId(string profile,long sequence)=>profile+"/ad/"+sequence.ToString(System.Globalization.CultureInfo.InvariantCulture);
        internal void Settle(string id,string run,int cap,GameNumber exp,bool hasItems=false)
        {
            SettlementSequence=checked(SettlementSequence+1);
            if(exp.CompareTo(GameNumber.Zero)>0||hasItems)Offer=new OfflineRewardOffer{Sequence=SettlementSequence,SettlementId=id,RunId=run,AppliedCapSeconds=cap,Exp=exp};
        }
    }
    public sealed class StartAdvertisementCommand:GameCommand
    {
        public string ProfileId,RunId,SettlementId,Placement;public long ExpectedAttemptSequence;public readonly bool WithoutVideo;
        public readonly long UtcTicks;
        public StartAdvertisementCommand(string op,long revision,string profile,string run,string settlement,long sequence,string placement="offline.exp",bool withoutVideo=false,long utcTicks=0):base(op,revision)
        {ProfileId=profile;RunId=run;SettlementId=settlement;ExpectedAttemptSequence=sequence;Placement=placement;WithoutVideo=withoutVideo;UtcTicks=utcTicks;}
    }
    public enum AdvertisementAction { BeginChecking, EnableAbandon, Resolve, Abandon, AbandonStale }
    public sealed class ClaimOfflineRewardCommand:GameCommand
    {
        public readonly long OfferSequence;
        public ClaimOfflineRewardCommand(string op,long revision,long sequence):base(op,revision)=>OfferSequence=sequence;
    }
    public sealed class AdvertisementCommand:GameCommand
    {
        public string AttemptId;public AdvertisementAction Action;public AdvertisementOutcome Outcome;
        public readonly long UtcTicks;
        public AdvertisementCommand(string op,long revision,string attempt,AdvertisementAction action,AdvertisementOutcome outcome=AdvertisementOutcome.Unknown,long utcTicks=0):base(op,revision)
        {AttemptId=attempt;Action=action;Outcome=outcome;UtcTicks=utcTicks;}
    }
    // SDK adapters must report a verified reward, not infer success from close/timeout.
    // Adapters are called by the serialized runtime; production defaults to Unavailable.
    public interface IAdvertisementProvider
    {
        bool Available {get;}
        System.Threading.Tasks.Task<AdvertisementOutcome> Show(AdvertisementAttempt attempt);
        System.Threading.Tasks.Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt attempt);
    }
    public interface IPlacementAdvertisementProvider : IAdvertisementProvider
    {
        bool SupportsPlacement(string placement);
    }
    public interface IPlacementAdvertisementAvailability : IPlacementAdvertisementProvider
    {
        bool AvailableFor(string placement);
    }
    public sealed class UnavailableAdvertisementProvider:IAdvertisementProvider
    {
        public bool Available=>false;
        public System.Threading.Tasks.Task<AdvertisementOutcome> Show(AdvertisementAttempt attempt)=>System.Threading.Tasks.Task.FromResult(AdvertisementOutcome.Unknown);
        public System.Threading.Tasks.Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt attempt)=>System.Threading.Tasks.Task.FromResult(AdvertisementOutcome.Unknown);
    }
    public sealed partial class GameSession
    {
        const long ReviveOfferDelayMicros = 5_000_000;
        public AdvertisementRewards ReadAdvertisements()=>_state.Account.Advertisements.Copy();
        public string ReviveTarget => DeathTarget(_state);
        public string ReviveOfferTarget =>
            _state.Combat.Time.Microseconds - _state.Combat.DownedStartedAt.Microseconds >= ReviveOfferDelayMicros
                ? ReviveTarget : null;
        static string DeathTarget(GameState state)
        {
            var combat = state.Combat;
            if (combat == null || !combat.Actors.Exists(a=>a.IsHero && a.Life==ActorLifeState.Downed && a.Hp.CompareTo(a.MaxHp)<0)) return null;
            return state.Run.RunId+"/down/"+combat.DownedStartedAt.Microseconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        static void RestoreDownedHero(GameState state)
        {
            var combat=state.Combat;
            var hero=combat.Actors.Find(a=>a.IsHero);
            int index=combat.PendingEvents.FindIndex(e=>e.Kind==ScheduledEventKind.Revive && e.Owner.Value==hero.InstanceId);
            if(index<0) throw new InvalidOperationException("Missing revive continuation.");
            var pending=combat.PendingEvents[index];
            hero.Hp=hero.RegenAnchorHp=hero.MaxHp;
            hero.RegenAnchorAt=combat.Time;
            combat.PendingEvents[index]=new ScheduledEvent(combat.Time,pending.PhasePriority,pending.Sequence,pending.Kind,pending.Owner,pending.OwnerRevision,pending.DefinitionId);
            combat.PendingEvents.Sort();
        }
        string StartAdvertisement(GameState draft,StartAdvertisementCommand c,IEquipmentTransitionPolicy transition)
        {
            var ads=draft.Account.Advertisements;var offer=ads.Offer;
            if(c.ProfileId!=draft.Account.ProfileId||c.RunId!=draft.Run.RunId)return "AdContextChanged";
            if(ads.Pending)return "AdPending";
            if(c.ExpectedAttemptSequence!=ads.AttemptSequence)return "AdAttemptClosed";
            if(draft.Offline.Suspended)return "OfflineSettlementRequired";
            if(c.Placement=="reset.carry")
            {if(!draft.Account.ResetUnlocked)return "ResetLocked";if(c.SettlementId!=draft.Run.RunId)return "AdContextChanged";if(draft.Run.TemporaryCarry)return "CarryAdAlreadyGranted";}
            else if(c.Placement==RefundResetUpgradesCommand.AdPlacement)
            {
                var reason=ValidateResetRefund(draft,c.SettlementId);
                if(reason!=null)return reason;
            }
            else if(c.Placement=="combat.revive")
            {if(c.SettlementId==null||c.SettlementId!=DeathTarget(draft))return "AdContextChanged";}
            else if(c.Placement=="daily.crystals")
            {
                var daily=draft.Account.Rewards;
                if(c.UtcTicks<=0||c.UtcTicks<daily.LastHttpsTicks||AccountRewards.Day(c.UtcTicks)!=daily.Period||c.SettlementId!=daily.Period)return "FreshTimeRequired";
                if(!daily.LoginEligible||daily.ActiveClaimed)return "DailyUnavailable";
            }
            else if(c.Placement==CombatBoostRules.Placement)
            {
                if(c.SettlementId!=draft.Run.RunId)return "AdContextChanged";
                if(!CombatBoostRules.ValidStart(c.UtcTicks))return "InvalidBoostTime";
                if(CombatBoostRules.Active(draft.Account))return "CombatBoostActive";
            }
            else if (c.Placement == PetIncubationAdPlacement)
            {
                if (PetAdNest(draft, c.SettlementId, c.UtcTicks) < 0) return "IncubationAdUnavailable";
            }
            else if(c.Placement!="offline.exp")return "InvalidAdPlacement";
            else if(offer==null||offer.SettlementId!=c.SettlementId||offer.RunId!=c.RunId||offer.Sequence<=ads.PaidSettlementSequence)return "OfflineOfferExpired";
            if(c.WithoutVideo)
            {
                if(!draft.Account.Shop.NoAdsOwned)return "NoAdsRequired";
                if(c.Placement=="daily.crystals")GrantDailyAdvertisement(draft,c.SettlementId);
                else if(c.Placement=="combat.revive")RestoreDownedHero(draft);
                else if(c.Placement=="reset.carry")draft.Run.TemporaryCarry=true;
                else if(c.Placement==RefundResetUpgradesCommand.AdPlacement)return RefundResetUpgrades(draft,c.SettlementId,transition,false);
                else if(c.Placement==CombatBoostRules.Placement)ads.CombatBoostExpiresUtcTicks=checked(c.UtcTicks+CombatBoostRules.DurationTicks);
                else if (c.Placement == PetIncubationAdPlacement) GrantPetIncubationAdvertisement(draft, c.SettlementId, c.UtcTicks);
                else
                {
                    GrantOfflineReward(draft,offer,true);
                    ads.PaidSettlementSequence=offer.Sequence;
                    ads.Offer=null;
                }
                return null;
            }
            ads.AttemptSequence=checked(ads.AttemptSequence+1);
            ads.Attempt=new AdvertisementAttempt{Sequence=ads.AttemptSequence,Id=AdvertisementRewards.AttemptId(c.ProfileId,ads.AttemptSequence),
                ProfileId=c.ProfileId,RunId=c.RunId,Placement=c.Placement,TargetId=c.SettlementId,State=AdvertisementState.Showing,Reward=c.Placement=="offline.exp"?offer.Copy():null};
            return null;
        }
        static void GrantDailyAdvertisement(GameState draft,string period)
        {
            var daily=draft.Account.Rewards;
            if(daily.Period==period&&daily.ActiveClaimed)throw new InvalidOperationException("Daily reward already paid.");
            daily.Balance=AccountRewards.Credit(daily.Balance,10);
            if(daily.Period==period)daily.ActiveClaimed=true;
        }
        string ClaimOfflineReward(GameState draft,ClaimOfflineRewardCommand c)
        {
            var ads=draft.Account.Advertisements;
            if(ads.Pending)return "AdPending";
            if(ads.Offer==null||ads.Offer.Sequence!=c.OfferSequence)return "OfflineOfferExpired";
            GrantOfflineReward(draft,ads.Offer,false);
            ads.PaidSettlementSequence=ads.Offer.Sequence;
            ads.Offer=null;
            return null;
        }
        void GrantOfflineReward(GameState draft,OfflineRewardOffer offer,bool doubled)
        {
            var beforeWallet=draft.Run.OwnedPowers.Contains(new ContentId("N53"))?draft.Copy():null;
            draft.Run.Exp=draft.Run.Exp.Add(offer.Exp);
            if(doubled)draft.Run.Exp=draft.Run.Exp.Add(offer.Exp);
            foreach(var batch in offer.Batches)
            {
                var stage=_catalog.Stages[batch.StageId];
                CollectionRules.Credit(draft,stage,batch.Items,batch.Clears);
                foreach(var item in batch.Items)
                {
                    if(draft.Run.NextItemSequence==ulong.MaxValue)throw new InvalidOperationException("Item sequence exhausted.");
                    var granted=item.Copy();
                    granted.InstanceId=draft.Run.NextItemSequence++;
                    granted.SourceLocationId=stage.LocationId;
                    ReceiveEquipment(draft,granted);
                }
            }
            if(beforeWallet!=null)ReconcilePowerBuild(beforeWallet,draft);
        }
        string ApplyAdvertisement(GameState draft,AdvertisementCommand c,IEquipmentTransitionPolicy transition)
        {
            var ads=draft.Account.Advertisements;var a=ads.Attempt;
            if(a==null||a.Id!=c.AttemptId)return "AdAttemptClosed";
            if(!a.Pending)return "AdAlreadyResolved";
            if(a.ProfileId!=draft.Account.ProfileId||a.RunId!=draft.Run.RunId)return "AdContextChanged";
            switch(c.Action)
            {
                case AdvertisementAction.BeginChecking:a.State=AdvertisementState.Checking;return null;
                case AdvertisementAction.EnableAbandon:
                    if(a.State!=AdvertisementState.Checking)return "AdStillShowing";
                    a.CanAbandon=true;return null;
                case AdvertisementAction.Abandon:
                    if(!a.CanAbandon)return "AdChecking";
                    a.State=AdvertisementState.Abandoned;break;
                case AdvertisementAction.AbandonStale:
                    // A revive attempt outlives its death once the hero stands again: nothing is left to reward.
                    if(a.Placement!="combat.revive"||a.TargetId==DeathTarget(draft))return "AdStillRelevant";
                    a.State=AdvertisementState.Abandoned;break;
                case AdvertisementAction.Resolve:
                    if(c.Outcome==AdvertisementOutcome.Unknown){a.State=AdvertisementState.Checking;return null;}
                    if(c.Outcome==AdvertisementOutcome.Cancelled){a.State=AdvertisementState.Cancelled;return null;}
                    if(c.Outcome==AdvertisementOutcome.Failed){a.State=AdvertisementState.Failed;return null;}
                    if(c.Outcome!=AdvertisementOutcome.VerifiedSuccess)return "InvalidAdOutcome";
                    if(a.Placement=="daily.crystals")GrantDailyAdvertisement(draft,a.TargetId);
                    else if(a.Placement=="combat.revive")
                    {if(a.TargetId==DeathTarget(draft))RestoreDownedHero(draft);}
                    else if(a.Placement=="reset.carry")
                    {if(a.TargetId!=draft.Run.RunId)return "AdContextChanged";if(draft.Run.TemporaryCarry)return "CarryAdAlreadyGranted";draft.Run.TemporaryCarry=true;}
                    else if(a.Placement==RefundResetUpgradesCommand.AdPlacement)
                    {
                        var reason=RefundResetUpgrades(draft,a.TargetId,transition,false);
                        if(reason!=null)return reason;
                    }
                    else if(a.Placement==CombatBoostRules.Placement)
                    {
                        if(!CombatBoostRules.ValidStart(c.UtcTicks))return "InvalidBoostTime";
                        if(CombatBoostRules.Active(draft.Account))return "CombatBoostActive";
                        ads.CombatBoostExpiresUtcTicks=checked(c.UtcTicks+CombatBoostRules.DurationTicks);
                    }
                    else if (a.Placement == PetIncubationAdPlacement)
                        GrantPetIncubationAdvertisement(draft, a.TargetId, c.UtcTicks);
                    else
                    {
                        if(a.Reward.Sequence<=ads.PaidSettlementSequence)return "AdAlreadyPaid";
                        GrantOfflineReward(draft,a.Reward,true);
                        ads.PaidSettlementSequence=a.Reward.Sequence;
                        if(ads.Offer?.IncludesPendingAttempt==true&&ads.Offer.SettlementId!=a.Reward.SettlementId)
                        {
                            var remaining=ads.Offer;
                            remaining.Exp=remaining.Exp.Subtract(a.Reward.Exp);
                            remaining.EligibleSeconds-=a.Reward.EligibleSeconds;
                            remaining.Batches.RemoveRange(0,a.Reward.Batches.Count);
                            remaining.IncludesPendingAttempt=false;
                            if(remaining.Exp.CompareTo(GameNumber.Zero)==0&&remaining.Batches.Count==0)ads.Offer=null;
                        }
                    }
                    a.State=AdvertisementState.Succeeded;break;
                default:return "InvalidAdAction";
            }
            if(a.Placement=="offline.exp"&&a.State==AdvertisementState.Succeeded&&ads.Offer?.SettlementId==a.Reward.SettlementId)ads.Offer=null;
            return null;
        }
    }
}
