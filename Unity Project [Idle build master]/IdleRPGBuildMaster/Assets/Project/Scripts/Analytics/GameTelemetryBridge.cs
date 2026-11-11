using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Application.Telemetry;
using IBM.Domain;

namespace IBM.Analytics
{
    // Receives only committed batches. No subscriptions to ViewChanged and no gameplay commands.
    public sealed class GameTelemetryBridge:IGameTelemetryObserver,IDisposable
    {
        readonly GameSession session;readonly AnalyticsManager manager;bool disposed;
        public GameTelemetryBridge(GameSession session,AnalyticsManager manager){this.session=session;this.manager=manager;session.SetTelemetryObserver(this);}
        public void OnCommitted(in GameFactBatch facts){if(!disposed)manager.OnCommitted(in facts);}
        public void Dispose(){if(disposed)return;disposed=true;session.SetTelemetryObserver(NullObserver.Instance);manager.Dispose();}
    }
    public sealed partial class AnalyticsManager
    {
        public void OnCommitted(in GameFactBatch batch)
        {
            try{ProcessCommitted(in batch);}
            catch(Exception)
            {
                Diagnostics.Invalid++;Diagnostics.DroppedCore++;Diagnostics.IncompleteWindows++;Diagnostics.CheckpointPending=true;
                state.Wallets.Clear();state.Stats.Clear();state.Gear.Clear();
                if(state.Run!=batch.After.Run){state.Run= batch.After.Run;state.RunActive=0;state.Boss=null;}
                if(!batch.After.Boss||state.Boss!=null&&state.Boss.Id!=batch.After.Encounter)state.Boss=null;
                frame=batch.After;state.Stage=frame.Stage;state.RunNo=frame.RunNo;Remember(frame);
            }
        }
        EconomyAccumulator Economy => new EconomyAccumulator(state,FlushWallet);

        void ProcessCommitted(in GameFactBatch batch)
        {
            if(disposed||!collect||!started||batch.After.Profile!=frame.Profile)return;
            if(state.RecentOperations.Contains(batch.OperationId))return;
            if(batch.Kind==GameFactKind.CombatStep)TickCombat(in batch);else Tick();
            var before=batch.Before;var after=batch.After;var command=batch.Command;
            bool reset=before.Run!=after.Run;
            bool tutorialChanged=before.Tutorial!=after.Tutorial;
            if(tutorialChanged)ObserveTutorialProgress(after.Tutorial&~before.Tutorial,command);
            bool buildChange=command is BuyStatUpgradeCommand||command is ChoosePowerCommand||command is ResolveEquipmentCommand equipmentChange&&!equipmentChange.Sell||command is EquipItemCommand||command is PurchaseResetUpgradeCommand||command is PurchaseShopCommand||command is ClaimCollectionCommand||command is SetAutoSellLevelCommand||before.Shop.NoAdsOwned!=after.Shop.NoAdsOwned;
            buildChange|=before.Exp!=after.Exp&&after.Powers.Contains("N53")||before.WeaponKills!=after.WeaponKills&&after.Powers.Contains("N35")||before.ProgressTier!=after.ProgressTier||before.BoostFactor!=after.BoostFactor;
            bool statBoundary=command is ChoosePowerCommand||command is ResolveEquipmentCommand||command is EquipItemCommand||reset;
            if(statBoundary)FlushStats();
            string buildBefore=state.Build;
            if(reset)
            {
                FlushEndless(before,"reset",true);
                ExitBoss("reset");Checkpoint(before,"reset_commit_before_reset",false);FlushAll("reset");
                var economy=Economy;
                var receipt=batch.Reset;
                // Both ledger rows belong to the old run. Never mix the new EXP wallet into it.
                economy.Add("EXP",before.Exp,GameNumber.Zero,"reset_clear",true);
                if(receipt!=null)economy.Earn("RP",before.Rp,after.Rp,receipt.Reward,"reset");
                else economy.Add("RP",before.Rp,after.Rp,"reset");
                ObserveDiamonds(before,after,command);Rewards(before,after,batch.OperationId,command);FlushEconomy();
                string carried=string.Join("|",after.Carried);if(carried.Length==0)carried="none";if(carried.Length>100)carried="chunked";
                Emit("reset_commit",Parameters.Of("reset_id",StableId(batch.OperationId),"preview_id",state.Preview??"none","next_run_id",after.Run,"run_no",before.RunNo,"depth",before.Depth,"reward",receipt?.Reward??after.Rp.Subtract(before.Rp),"rp_before",before.Rp,"rp_after",after.Rp,"exp_discarded",before.Exp,"carried_ids",carried,"kept_items",receipt?.Equipment.Count(x=>x.Kept)??0,"lost_items",receipt?.Equipment.Count(x=>!x.Kept)??before.Gear.Count,"no_progress_s",state.NoProgress,"previous_max_depth",before.Depth,"build_id",state.Build));
                frame=after;state.ExpSpent="0e0";state.NoProgress=0;state.Build="none";state.Fingerprint=null;state.FactorFingerprint=null;state.LastCheckpointBuild=null;RunStart("reset",before.Run,before.Depth,before.TemporaryCarry);
            }
            else
            {
                if(!before.Endless)
                {
                    if(buildChange)ChangeBuild();
                    ObserveEconomy(in batch);
                }
                if(command is BuyStatUpgradeCommand buy)
                {
                    if(before.Endless)state.ExpSpent=AddNumber(state.ExpSpent,batch.Cost);
                    else StatPurchase(before,after,buy,buildBefore,batch.Cost);
                }
                if(!before.Endless&&command is ChoosePowerCommand choice)
                    Emit("power_choice",Parameters.Of("offer_id",StableId(before.OfferId),"power_id",choice.PowerId.Value,"option_index",IndexOf(before.Options,choice.PowerId.Value),"decision_s",Math.Max(0,state.AccountActive-state.OfferAt),"source",choice.OperationId.StartsWith("recall.",StringComparison.Ordinal)?"recall":before.OfferSource,"depth",before.Depth,"location",before.Location,"build_before",buildBefore,"build_after",state.Build,"owned_count",after.Powers.Count,"exp_unspent",after.Exp,"exp_spent_total",state.ExpSpent));
                if(command is PurchaseResetUpgradeCommand purchase)
                {
                    before.ResetLevels.TryGetValue(purchase.Id,out long levelBefore);after.ResetLevels.TryGetValue(purchase.Id,out long levelAfter);
                    Emit("reset_purchase",Parameters.Of("purchase_id",StableId(batch.OperationId),"upgrade_id",purchase.Id,"level_before",levelBefore,"level_after",levelAfter,"count",levelAfter-levelBefore,"cost",batch.Cost,"wallet_before",before.Rp,"wallet_after",after.Rp,"effect_before",before.ResetEffects[purchase.Id],"effect_after",after.ResetEffects[purchase.Id]));
                }
                if(command is PurchaseShopCommand shop&&after.Diamonds<before.Diamonds)
                    Emit("shop_purchase",Parameters.Of("purchase_id",StableId(batch.OperationId),"product_id",shop.Quote.Product,"count",after.Shop.Level(shop.Quote.Product)-before.Shop.Level(shop.Quote.Product),"cost",before.Diamonds-after.Diamonds,"wallet_before",before.Diamonds,"wallet_after",after.Diamonds,"level_after",after.Shop.Level(shop.Quote.Product)));
                if(!before.Endless&&command is ResolveEquipmentCommand equipment)GearDecision(in batch,equipment.CandidateId,equipment.Sell?"sell":"equip",buildBefore);
                if(!before.Endless&&command is EquipItemCommand equip)GearDecision(in batch,equip.ItemInstanceId,"equip",buildBefore);
                if(!after.Endless&&batch.Kind==GameFactKind.PowerOffer){state.OfferPool=batch.OfferPool;Offer(after,false);}
                if(batch.Kind==GameFactKind.EncounterStart)
                {
                    if(state.Boss!=null)ExitBoss("restarted");
                    if(after.Boss&&!before.Endless)EnterBoss(after);
                }
                if(batch.Kind==GameFactKind.CombatStep)
                {
                    AddBoss(in batch);
                    if(batch.Combat.Life!=null&&batch.Combat.Life.Count>0)foreach(var life in batch.Combat.Life)HeroLifecycleFact(before,life);
                    else HeroLifecycle(before,after);
                }
                if(batch.Kind==GameFactKind.EncounterClear&&before.Endless)
                {
                    state.EndlessClears++;
                    if(after.EndlessCleared/10>before.EndlessCleared/10)
                        FlushEndless(after,"milestone");
                }
                else if(batch.Kind==GameFactKind.EncounterClear)
                {
                    state.Clears++;state.Skipped+=batch.Skipped;
                    if(before.Boss){if(state.Boss==null)RecoveredBossWin(before,after);else ExitBoss("win",after);}
                    foreach(var item in batch.Items)GearFound(after,item,"combat",batch.RetainedItems.Contains(item.InstanceId));
                    if(after.Depth>before.Depth)
                    {
                        for(int depth=(before.Depth/10+1)*10;depth<=after.Depth;depth+=10)Milestone("depth",depth,after.Location,after.RunNo,depth>before.AccountDepth);
                        state.NoProgress=0;
                    }
                    if(!before.WorldComplete&&after.WorldComplete)Milestone("world_complete",after.Depth,after.Location,after.RunNo,after.Depth>before.AccountDepth);
                }
                if(before.Endless!=after.Endless)
                {
                    if(after.Endless)
                    {
                        ExitBoss("leave_stage");FlushAll("endless_enter");
                        FlushEndless(after,"enter",true);
                    }
                    else
                    {
                        FlushEndless(before,"leave",true);
                        ChangeBuild();Checkpoint(after,"campaign_return_from_endless",false);
                        if(after.Boss&&after.Active)EnterBoss(after);
                    }
                    state.NoProgress=state.OrdinaryWallSeconds=0;
                    state.DownTimingKnown=false;state.DownId=null;
                    state.Stage=after.Stage;state.Mode=after.AutoPush?"push":"farm";
                }
                else if(!after.Endless&&(before.Stage!=after.Stage||before.AutoPush!=after.AutoPush))
                {
                    if(state.Boss!=null)ExitBoss("leave_stage");FlushStage();state.Stage=after.Stage;state.Mode=after.AutoPush?"push":"farm";
                    if(before.Location!=after.Location)Milestone("location_enter",after.StageDepth,after.Location,after.RunNo,batch.NewLocationAccountFirst);
                }
                frame=after;if(!after.Endless)Factors(after);
            }
            if(!after.Endless)
                foreach(string id in batch.Unlocked)
                    Emit("power_unlock",Parameters.Of("power_id",id,"condition_id",id,"depth",after.Depth,"location",after.Location,"source",batch.Kind.ToString()));
            Collections(before,after,batch.OperationId);
            OfflineAndAds(in batch);
            if(!reset)Rewards(before,after,batch.OperationId,command,DailyAdGranted(in batch));
            state.RecentOperations.Add(batch.OperationId);if(state.RecentOperations.Count>1024)state.RecentOperations.RemoveAt(0);
            Remember(after);
            if(reset||tutorialChanged||before.Endless!=after.Endless||command is ClaimCollectionCommand||command is PurchaseShopCommand||command is PurchaseResetUpgradeCommand)SaveState();
        }
        static int IndexOf(IReadOnlyList<string> values,string value){for(int i=0;i<values.Count;i++)if(values[i]==value)return i;return -1;}
        void Milestone(string kind,int depth,int location,long run,bool first)
        {
            Emit("progress_milestone",Parameters.Of("kind",kind,"depth",depth,"location",location,"run_no",run,"account_first",first,"since_last_s",Math.Max(0,state.AccountActive-state.LastMilestoneActive),"build_id",state.Build));state.LastMilestoneActive=state.AccountActive;
        }
        void RecoveredBossWin(TelemetryFrame before,TelemetryFrame after)
        {
            // The clear is authoritative; the missing attempt history is not reconstructed.
            Diagnostics.IncompleteWindows++;Diagnostics.Recovered++;
            Checkpoint(after,"boss_win_if_changed",false);
            Emit("boss_exit",Parameters.Of("attempt_id",NewId()??"none","boss_id",before.Encounter,"result","win","elapsed_s",-1d,"active_s",-1d,"downed_s",-1d,"downs",-1,"min_hp_ratio",0d,"phases_seen",-1,"won_before_mechanic",-1,"build_id",state.Build,"build_changed",true,"resume_count",1));
            FlushStage();FlushEconomy();
        }
        void TickCombat(in GameFactBatch batch)
        {
            var life=batch.Combat.Life;double now=clock.MonotonicSeconds,start=lastTime,delta=Math.Max(0,now-start);
            long simStart=batch.Before.SimMicroseconds,simDelta=batch.After.SimMicroseconds-batch.Before.SimMicroseconds;
            bool down=batch.Before.Downed,active=batch.Before.Active,ended=false;long endedAt=batch.Combat.EncounterEndedAt;
            double At(long time)=>start+delta*Math.Max(0,Math.Min(1,(time-simStart)/(double)simDelta));
            if(life!=null&&simDelta>0)foreach(var transition in life)
            {
                if(!ended&&endedAt>=batch.Before.SimMicroseconds&&endedAt<=transition.SimMicroseconds){TickTo(At(endedAt),down,active);active=false;ended=true;}
                TickTo(At(transition.SimMicroseconds),down,active);down=transition.Down;
            }
            if(!ended&&simDelta>0&&endedAt>=batch.Before.SimMicroseconds&&endedAt<=batch.After.SimMicroseconds){TickTo(At(endedAt),down,active);active=false;}
            TickTo(now,down,active);
        }
        void Offer(TelemetryFrame value,bool recovery)
        {
            if(value.OfferId==state.Offer)return;
            state.Offer=value.OfferId;state.OfferAt=state.AccountActive;state.OfferTimeKnown=!recovery;
            Emit("power_offer",Parameters.Of("offer_id",StableId(value.OfferId),"source",value.OfferSource,"options",BuildCheckpointBuilder.List(value.Options),"options_count",value.Options.Count,"depth",value.StageDepth,"location",value.Location,"build_id",state.Build,"pool_size",recovery?-1:state.OfferPool,"generated_active_s",recovery?-1d:state.AccountActive));
        }
        void StatPurchase(TelemetryFrame before,TelemetryFrame after,BuyStatUpgradeCommand command,string buildBefore,GameNumber cost)
        {
            string id=PrimaryStatProgression.Id(command.Stat).Value;before.Purchases.TryGetValue(id,out long start);after.Purchases.TryGetValue(id,out long end);
            state.ExpSpent=AddNumber(state.ExpSpent,cost);
            string mode=command.BuyMode;
            if(!state.Stats.TryGetValue(id,out var w)){w=new StatWindow{Stat=id,Start=start,End=start,BeforeBuild=buildBefore,Mode=mode};state.Stats.Add(id,w);}
            w.End=end;w.Cost=AddNumber(w.Cost,cost);w.Clicks++;w.AfterBuild=state.Build;if(w.Mode!=mode)w.Mode="mixed";
        }
        void ObserveEconomy(in GameFactBatch batch)
        {
            var before=batch.Before;var after=batch.After;var c=batch.Command;
            var economy=Economy;
            string exp=c is BuyStatUpgradeCommand?"stat_buy":c is ResolveEquipmentCommand?"manual_sale":c is ClaimOfflineRewardCommand||c is AdvertisementCommand?"offline":batch.Kind==GameFactKind.CombatStep||batch.Kind==GameFactKind.EncounterClear?"combat":"adjustment";
            if(c is BuyStatUpgradeCommand)economy.Spend("EXP",before.Exp,after.Exp,batch.Cost,"stat_buy");
            else if(batch.Kind==GameFactKind.EncounterClear||batch.AdsAfter.PaidSettlementSequence>batch.AdsBefore.PaidSettlementSequence)
            {
                var sale=GameNumber.Zero;foreach(var item in batch.Items)if(!batch.RetainedItems.Contains(item.InstanceId))sale=sale.Add(EquipmentSaleRules.Quote(item));
                // GrantOfflineReward credits EXP before receiving items; encounter clear does the reverse.
                if(batch.Kind==GameFactKind.EncounterClear)
                {
                    var middle=before.Exp.Add(sale);economy.Earn("EXP",before.Exp,middle,sale,"auto_sale");economy.Earn("EXP",middle,after.Exp,batch.GrantedExp,"combat");
                }
                else
                {
                    var middle=before.Exp.Add(batch.GrantedExp);economy.Earn("EXP",before.Exp,middle,batch.GrantedExp,"offline");economy.Earn("EXP",middle,after.Exp,sale,"auto_sale");
                }
            }
            else if(batch.Kind==GameFactKind.CombatStep)
            {
                var middle=before.Exp.Subtract(batch.Combat.Expense);economy.Spend("EXP",before.Exp,middle,batch.Combat.Expense,"power_life");economy.Earn("EXP",middle,after.Exp,batch.GrantedExp,"combat");
            }
            else if(c is ResolveEquipmentCommand decision&&decision.Sell)
            {
                var sold=before.Gear.FirstOrDefault(item=>item.InstanceId==decision.CandidateId);
                if(sold==null)throw new InvalidOperationException("Missing confirmed sold item");
                economy.Earn("EXP",before.Exp,after.Exp,EquipmentSaleRules.Quote(sold),"manual_sale");
            }
            else economy.Add("EXP",before.Exp,after.Exp,exp);
            if(c is PurchaseResetUpgradeCommand)economy.Spend("RP",before.Rp,after.Rp,batch.Cost,"reset_upgrade");
            else economy.Add("RP",before.Rp,after.Rp,c is PurchaseShopCommand?"shop":"adjustment");
            ObserveDiamonds(before,after,c);
        }
        void ObserveDiamonds(TelemetryFrame before,TelemetryFrame after,GameCommand command)
        {
            var economy=Economy;
            long track=RewardRows(before.Rewards,after.Rewards).Sum(x=>x.Amount);
            var middle=GameNumber.FromInt64(before.Diamonds).Add(GameNumber.FromInt64(track));
            economy.Add("diamonds",GameNumber.FromInt64(before.Diamonds),middle,"reward");
            long cashback=0;
            foreach(var current in after.Collections)
            {
                if(current.Id!="C025")continue;var previous=before.Collections.First(x=>x.Id==current.Id);var d=CollectionRules.Find(current.Id);
                for(int tier=previous.Claimed+1;tier<=current.Claimed;tier++)cashback+=d.Rewards[tier-1].Crystals;
            }
            if(cashback>0){var next=middle.Add(GameNumber.FromInt64(cashback));economy.Add("diamonds",middle,next,"cashback");middle=next;}
            string reason=command is PurchaseShopCommand?"shop":command is ClaimCollectionCommand?"collection":command is RewardTimeCommand reward&&reward.Claim==3?"online":command is RewardTimeCommand?"daily":command is AdvertisementCommand||command is StartAdvertisementCommand?"ad":"adjustment";
            economy.Add("diamonds",middle,GameNumber.FromInt64(after.Diamonds),reason);
        }
        void GearFound(TelemetryFrame value,ItemInstanceState item,string source,bool retained)
        {
            int location=SourceLocation(item);string key=source+"/"+location+"/"+(int)item.Rarity;
            if(!state.Gear.TryGetValue(key,out var w)){if(state.Gear.Count>=64){Diagnostics.IncompleteWindows++;return;}w=new GearWindow{Source=source,Location=location,Rarity=(int)item.Rarity};state.Gear.Add(key,w);}
            w.Count++;if(CollectionRules.IsNamedItem(item.DefinitionId))w.Named++;if(retained)w.Queued++;else w.Sold++;
        }
        void GearDecision(in GameFactBatch batch,ulong instance,string action,string buildBefore)
        {
            var before=batch.Before;var after=batch.After;var item=before.Gear.FirstOrDefault(x=>x.InstanceId==instance);if(item==null){Diagnostics.Invalid++;return;}
            string slot=catalog.Items[item.DefinitionId].Slot;before.Slots.TryGetValue(slot,out ulong replaced);var old=before.Gear.FirstOrDefault(x=>x.InstanceId==replaced);
            Emit("gear_decision",Parameters.Of("decision_id",StableId(batch.OperationId),"action",action,"item_id",item.DefinitionId.Value,"slot",slot,"rarity",(int)item.Rarity,"item_level",item.ItemLevel,"source_location",SourceLocation(item),"replaced_id",old?.DefinitionId.Value??"none","build_before",buildBefore,"build_after",state.Build,"exp_sale",action=="sell"?EquipmentSaleRules.Quote(item):GameNumber.Zero,"queue_size",after.QueueSize,"item_token",StableId(before.Profile+"/item/"+instance),"replaced_token",old==null?"none":StableId(before.Profile+"/item/"+old.InstanceId)));
            if(action=="equip")EmitDraftGroup(new BuildCheckpointBuilder(catalog).Gear(after,state.Build,item,slot));
        }
        int SourceLocation(ItemInstanceState item)=>Array.IndexOf(catalog.Locations.Keys.OrderBy(x=>x.Value,StringComparer.Ordinal).ToArray(),item.SourceLocationId)+1;
        void EmitDraftGroup(IReadOnlyList<EventDraft> drafts)
        {
            var events=new List<AnalyticsEnvelope>();foreach(var d in drafts){var e=Make(d.Name,d.Values);if(e!=null)events.Add(e);}
            if(events.Count==drafts.Count)Deliver(events);else Diagnostics.IncompleteWindows++;
        }
        void HeroLifecycle(TelemetryFrame before,TelemetryFrame after)
        {
            if(before.Downed!=after.Downed)
                HeroLifecycleFact(before,new CombatLifeFact(after.Downed,after.SimMicroseconds,after.HeroHp,after.HeroMax,-1d));
        }
        void HeroLifecycleFact(TelemetryFrame before,CombatLifeFact fact)
        {
            if(before.Endless)
            {
                if(fact.Down)state.EndlessDowns++;
                return;
            }
            var boss=state.Boss;
            if(fact.Down)
            {
                state.DownSim=fact.SimMicroseconds;
                state.DownTimingKnown=true;
                state.Downs++;
                if(boss!=null)
                {
                    boss.WallDowns++;
                    if(++boss.Downs>1)return;
                }
                state.DownId=NewId()??"none";
                Emit("hero_down",Parameters.Of("down_id",state.DownId,"attempt_id",CurrentAttemptId,"stage_id",before.Stage,"build_id",state.Build,"cause","combat","enemy_id","none","combat_s",boss?.Active??state.StageCombat,"recovery_eta_s",fact.RecoveryEta));
            }
            else
            {
                double elapsed=state.DownTimingKnown?Math.Max(0,(fact.SimMicroseconds-state.DownSim)/1000000d):-1d;
                state.DownTimingKnown=false;
                if(boss!=null)
                {
                    boss.WallRevives++;
                    boss.WallRecoveryTotal+=Math.Max(0,elapsed);
                    boss.WallRecoveryMax=Math.Max(boss.WallRecoveryMax,elapsed);
                    if(boss.Downs!=1)return;
                }
                Emit("hero_revive",Parameters.Of("down_id",state.DownId??"none","source","regeneration","elapsed_s",elapsed,"stage_id",before.Stage,"attempt_id",CurrentAttemptId,"hp_ratio",Ratio(fact.Hp,fact.MaxHp)));
            }
        }
        void Collections(TelemetryFrame before,TelemetryFrame after,string operation)
        {
            foreach(var current in after.Collections)
            {
                var previous=before.Collections.First(x=>x.Id==current.Id);var definition=CollectionRules.Find(current.Id);
                for(int tier=previous.Earned+1;tier<=current.Earned;tier++)
                {
                    var reward=definition.RewardAt(tier);string key=current.Id+"/"+tier;if(state.EarnedAt.Count<256)state.EarnedAt[key]=state.AccountActive;
                    if(!after.Endless||current.Id=="END")
                        Emit("collection_earned",Parameters.Of("collection_id",current.Id,"tier",tier,"counter",current.Counter,"target",definition.ThresholdAt(tier),"rules_v",CollectionRules.Version,"reward_kind",reward.Bonus.ToString(),"reward_value",reward.Bonus==CollectionBonus.Crystals?GameNumber.FromInt64(reward.Crystals):reward.NumberFactor));
                }
                for(int tier=previous.Claimed+1;tier<=current.Claimed;tier++)
                {
                    var reward=definition.RewardAt(tier);string key=current.Id+"/"+tier;bool known=state.EarnedAt.TryGetValue(key,out double earnedAt);
                    Emit("collection_claim",Parameters.Of("claim_id",StableId(operation+"/"+key),"collection_id",current.Id,"tier",tier,"reward_kind",reward.Bonus.ToString(),"reward_value",reward.Bonus==CollectionBonus.Crystals?GameNumber.FromInt64(reward.Crystals):reward.NumberFactor,"rules_v",CollectionRules.Version,"wait_active_s",known?Math.Max(0,state.AccountActive-earnedAt):-1d,"total_exp_factor",after.CollectionFactor));state.EarnedAt.Remove(key);
                }
                if(DiagnosticsEnabled&&!after.Endless)
                {
                    for(int tier=previous.Earned+1;tier<=Math.Min(current.Earned+1,definition.Repeats?current.Earned+1:definition.Thresholds.Count);tier++)
                    {
                        ProgressComponent(current.Id,tier,"main",previous.Counter,current.Counter,definition.ThresholdAt(tier));
                        if(definition.SecondaryThresholds!=null)ProgressComponent(current.Id,tier,"secondary",previous.Secondary,current.Secondary,definition.SecondaryThresholds[tier-1]);
                    }
                }
            }
        }
        void ProgressComponent(string collection,int tier,string component,long before,long after,long target)
        {
            foreach(int percent in new[]{25,50,75})if(before<(decimal)target*percent/100&&after>=(decimal)target*percent/100)
                Emit("collection_progress",Parameters.Of("collection_id",collection,"tier",tier,"fraction",percent/100d,"counter",after,"target",target,"rules_v",CollectionRules.Version,"component_id",component));
        }
        void OfflineAndAds(in GameFactBatch batch)
        {
            var old=batch.AdsBefore;var current=batch.AdsAfter;var after=batch.After;
            if(batch.Kind==GameFactKind.OfflineOffer&&current.Offer!=null)
            {
                double absence=-1;
                if(old.Offer==null&&DateTime.TryParse(batch.Before.OfflineThroughUtc,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind,out var departed)&&DateTime.TryParse(after.OfflineThroughUtc,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind,out var returned)&&returned>=departed)absence=(returned-departed).TotalSeconds;
                var o=current.Offer;Emit("offline_offer",Parameters.Of("settlement_id",StableId(o.SettlementId),"absence_s",absence,"eligible_s",(double)o.EligibleSeconds,"cap_s",(double)o.AppliedCapSeconds,"stage_id",o.Batches.Count==0?after.Stage:o.Batches[0].StageId.Value,"exp_quote",o.Exp,"items_quote",o.Batches.Sum(x=>x.Items.Count),"multiplier",1d,"clock_quality",absence<0?"unknown":"local_unverified"));
            }
            if(current.PaidSettlementSequence>old.PaidSettlementSequence)
            {
                var o=batch.Command is AdvertisementCommand?old.Attempt?.Reward:old.Offer;
                if(o!=null)
                {
                    double multiplier=batch.Command is AdvertisementCommand||batch.Command is StartAdvertisementCommand?2:1;
                    Emit("offline_claim",Parameters.Of("settlement_id",StableId(o.SettlementId),"exp_granted",batch.GrantedExp,"items_granted",batch.Items.Count,"mode",multiplier==2?"double":"normal","eligible_s",(double)o.EligibleSeconds,"multiplier",multiplier));
                    if(!after.Endless)foreach(var item in batch.Items)GearFound(after,item,"offline",batch.RetainedItems.Contains(item.InstanceId));
                }
            }
            if(batch.Command is StartAdvertisementCommand start&&!start.WithoutVideo&&current.Attempt!=null&&current.Attempt.Id!=old.Attempt?.Id)
                Ad(current.Attempt,"request","pending",false);
            if(batch.Command is AdvertisementCommand ad&&current.Attempt!=null&&current.Attempt.State!=old.Attempt?.State)
            {
                string phase=current.Attempt.State==AdvertisementState.Checking?"checking":current.Attempt.State==AdvertisementState.Succeeded?"completed":current.Attempt.State==AdvertisementState.Abandoned?"abandoned":"failed";
                Ad(current.Attempt,phase,current.Attempt.State.ToString(),false);
                bool granted=current.PaidSettlementSequence>old.PaidSettlementSequence||after.TemporaryCarry&&!batch.Before.TemporaryCarry||after.HeroHp.CompareTo(batch.Before.HeroHp)>0||current.CombatBoostExpiresUtcTicks>old.CombatBoostExpiresUtcTicks||DailyAdGranted(in batch)
                    ||current.Attempt.Placement==RefundResetUpgradesCommand.AdPlacement&&after.Rp.CompareTo(batch.Before.Rp)>0;
                if(ad.Outcome==AdvertisementOutcome.VerifiedSuccess&&ad.Action==AdvertisementAction.Resolve&&granted)Ad(current.Attempt,"rewarded","success",true);
            }
            if(batch.Command is StartAdvertisementCommand bypass&&bypass.WithoutVideo)
                Emit("ad_flow",Parameters.Of("ad_attempt_id",StableId(batch.OperationId),"placement",bypass.Placement,"phase","rewarded","provider","no_ads","outcome","bypassed","reward_kind",bypass.Placement,"reward_value",bypass.Placement=="daily.crystals"?GameNumber.FromInt64(10):bypass.Placement=="offline.exp"?batch.GrantedExp:GameNumber.Zero,"error_code","none","simulated",false));
        }
        static bool DailyAdGranted(in GameFactBatch batch)
        {
            if(batch.After.Diamonds<=batch.Before.Diamonds)return false;
            return batch.Command is StartAdvertisementCommand start&&start.WithoutVideo&&start.Placement=="daily.crystals"||
                batch.Command is AdvertisementCommand ad&&ad.Action==AdvertisementAction.Resolve&&ad.Outcome==AdvertisementOutcome.VerifiedSuccess&&batch.AdsAfter.Attempt?.Placement=="daily.crystals";
        }
        void Ad(AdvertisementAttempt attempt,string phase,string outcome,bool rewarded)
        {
            bool usesAdMob=adMobTestPlacement?.Invoke(attempt.Placement)==true;
            Emit("ad_flow",Parameters.Of("ad_attempt_id",StableId(attempt.Id),"placement",attempt.Placement,"phase",phase,"provider",usesAdMob?"admob":"unconfigured","outcome",outcome,"reward_kind",attempt.Placement,"reward_value",rewarded?(attempt.Placement=="daily.crystals"?GameNumber.FromInt64(10):attempt.Reward?.Exp.Add(attempt.Reward.Exp)??GameNumber.Zero):GameNumber.Zero,"error_code","none","simulated",usesAdMob||environment!="prod"));
        }
        void Rewards(TelemetryFrame before,TelemetryFrame after,string operation,GameCommand command,bool dailyAdGranted=false)
        {
            foreach(var row in RewardRows(before.Rewards,after.Rewards))
                Emit("reward_claim",Parameters.Of("claim_id",StableId(operation+"/"+row.Track+"/"+row.Tier),"track_id",row.Track,"tier",row.Tier,"amount",row.Amount,"currency","diamonds","source","reward"));
            if(command is RewardTimeCommand reward&&(reward.Claim==1||reward.Claim==3)&&after.Diamonds>before.Diamonds)
                Emit("reward_claim",Parameters.Of("claim_id",StableId(operation),"track_id",reward.Claim==1?"daily":"online","tier",1,"amount",after.Diamonds-before.Diamonds-RewardRows(before.Rewards,after.Rewards).Sum(x=>x.Amount),"currency","diamonds","source",reward.Claim==1?"daily":"online"));
            if(dailyAdGranted)
                Emit("reward_claim",Parameters.Of("claim_id",StableId(operation),"track_id","daily_ad","tier",1,"amount",after.Diamonds-before.Diamonds-RewardRows(before.Rewards,after.Rewards).Sum(x=>x.Amount),"currency","diamonds","source",command is StartAdvertisementCommand bypass&&bypass.WithoutVideo?"no_ads":"ad"));
        }
        readonly struct RewardRow
        {
            public readonly string Track;public readonly int Tier;public readonly long Amount;
            public RewardRow(string track,int tier,long amount){Track=track;Tier=tier;Amount=amount;}
        }
        static IEnumerable<RewardRow> RewardRows(AccountRewards before,AccountRewards after)
        {
            long[] old={before.PaidResets,before.PaidBosses,before.PaidDays,before.PaidCollections},next={after.PaidResets,after.PaidBosses,after.PaidDays,after.PaidCollections};
            string[] tracks={"resets","bosses","active_days","collections"};
            for(int k=0;k<4;k++)
            {
                var thresholds=k==2?AccountRewards.DayThresholds:k==3?AccountRewards.CollectionThresholds:AccountRewards.StandardThresholds;
                var amounts=k==2?AccountRewards.DayAmounts:AccountRewards.StandardAmounts;
                for(int i=0;i<thresholds.Length;i++)if(old[k]<thresholds[i]&&next[k]>=thresholds[i])yield return new RewardRow(tracks[k],i+1,amounts[i]);
            }
        }
        public void ObserveResetPreview(ResetPreparationData preview,IEnumerable<string> selected=null)
        {
            if(!collect||disposed)return;string carried=string.Join("|",(selected??Array.Empty<string>()).OrderBy(x=>x,StringComparer.Ordinal));
            string identity=StableId(preview.ContextId+"|"+carried);if(state.Preview==identity&&state.PreviewVisit==state.Visit)return;Tick();state.Preview=identity;state.PreviewVisit=state.Visit;
            Emit("reset_preview",Parameters.Of("preview_id",state.Preview,"depth",frame.Depth,"quote",preview.Reward,"run_no",frame.RunNo,"build_id",state.Build,"carried_ids",carried.Length==0?"none":carried.Length>100?"chunked":carried,"carry_capacity",preview.Capacity,"no_progress_s",state.NoProgress));
        }
        string tutorialCard,tutorialCardVisit;

        static string TutorialFamily(string card)
        {
            int separator=card.IndexOf('.');
            return separator<0?card:card.Substring(0,separator);
        }
        double TutorialElapsed(string card) => state.TutorialStartedAt.TryGetValue(TutorialFamily(card),out double start)
            ?Math.Max(0,state.AccountActive-start):-1d;
        void TutorialEvent(string step,string phase,string action,double elapsed)
        {
            Emit("tutorial_step",Parameters.Of("step_id",step,"phase",phase,"elapsed_s",elapsed,"action",action));
        }
        bool FirstTutorialEvent(string step,string phase,string action,double elapsed)
        {
            string key="cards/"+step+"/"+phase;
            if(state.TutorialPhases.Contains(key))return false;
            if(state.TutorialPhases.Count>=256){Diagnostics.IncompleteWindows++;return false;}
            state.TutorialPhases.Add(key);
            TutorialEvent(step,phase,action,elapsed);
            return true;
        }
        public void ObserveTutorialCard(string card)
        {
            if(!collect||disposed||!started)return;
            if(card==null){tutorialCard=null;return;}
            if(!foreground||!state.VisitOpen||(frame.Tutorial&TutorialProgress.Enabled)==0||
                tutorialCard==card&&tutorialCardVisit==state.Visit)return;
            Tick();
            bool firstCardThisVisit=tutorialCardVisit!=state.Visit;
            tutorialCard=card;tutorialCardVisit=state.Visit;
            string family=TutorialFamily(card);
            if(!state.TutorialStartedAt.ContainsKey(family))state.TutorialStartedAt.Add(family,state.AccountActive);
            double elapsed=TutorialElapsed(card);
            if(FirstTutorialEvent(card,"shown","card_visible",elapsed))SaveState();
            else if(firstCardThisVisit&&state.VisitCount<=5)TutorialEvent(card,"resumed","card_visible",elapsed);
        }
        public void ObserveEarlyPowerChoiceOpened(string offerId)
        {
            if(!collect||disposed||!started||!foreground||!state.VisitOpen||
                frame.RunNo!=1||frame.OfferSource!="location-01.normal-choice"||frame.OfferId!=offerId)return;
            Tick();
            double elapsed=state.Offer==offerId&&state.OfferTimeKnown?Math.Max(0,state.AccountActive-state.OfferAt):-1d;
            if(FirstTutorialEvent("power.normal_first","opened","open_panel",elapsed))SaveState();
        }
        void ObserveTutorialProgress(TutorialProgress gained,GameCommand command)
        {
            if((gained&TutorialProgress.Stats)!=0)Complete("stats","buy_stat");
            if((gained&TutorialProgress.Equipment)!=0)Complete("equipment",command is ResolveEquipmentCommand gear&&gear.Sell?"sell":"equip");
            if((gained&TutorialProgress.Power)!=0)Complete("power","choose_power");
            if((gained&TutorialProgress.FarmStarted)!=0)Complete("farm.confirm","start_farm");
            if((gained&TutorialProgress.Farm)!=0)Complete("farm","enable_auto");
            if((gained&TutorialProgress.StrengthShop)!=0&&command is PurchaseShopCommand)Complete("strength_shop","buy_strength");
            if((gained&TutorialProgress.Reset)!=0)Complete("reset",command is ConfirmResetCommand?"confirm_reset":"back_from_preview");
            if((gained&TutorialProgress.PointsReady)!=0)FirstTutorialEvent("points","ready","continue_after_reset",-1d);
            if((gained&TutorialProgress.Points)!=0)Complete("points","acknowledge");

            void Complete(string step,string action)
            {
                FirstTutorialEvent(step,"completed",action,TutorialElapsed(step));
                if(tutorialCard!=null&&TutorialFamily(tutorialCard)==TutorialFamily(step))tutorialCard=null;
            }
        }
        public void ObserveView(string screen,string previous,string entry)
        {if(!collect||disposed)return;bool initial=state.CurrentScreen=="none";state.CurrentScreen=screen;if(!DiagnosticsEnabled||state.ViewedScreens.Contains(screen))return;if(state.ViewedScreens.Count>=32){Diagnostics.OmittedP1++;return;}state.ViewedScreens.Add(screen);Emit("ui_view",Parameters.Of("screen",screen,"previous_screen",initial?"none":previous,"entry",initial?"initial":entry));}
        public void ObserveGameHealth(string signature,string kind,string saveStatus)
        {
            if(!collect||disposed)return;
            if(!state.Symptoms.TryGetValue(signature,out var w))
            {
                if(state.Symptoms.Count>=32){Diagnostics.IncompleteWindows++;return;}
                w=new DiagnosticWindow{First=signature,Second=kind,Third=saveStatus};state.Symptoms.Add(signature,w);EmitSymptom(w,1);
            }
            else w.Count++;
        }
        void EmitSymptom(DiagnosticWindow w,long count)
        {Emit("game_health",Parameters.Of("signature",w.First,"kind",w.Second,"stage_id",frame.Stage,"build_id",state.Build,"sim_s",frame.SimMicroseconds/1000000d,"downed_s",state.Boss?.Downed??0,"pending_count",frame.PendingEventsCount,"repeat_count",count,"save_status",w.Third));}
        public void ObserveRejected(string action,string reason,string screen)
        {
            if(!collect||disposed||!DiagnosticsEnabled)return;
            string key=action+"/"+reason+"/"+screen;
            if(!state.Rejections.TryGetValue(key,out var w))
            {if(state.Rejections.Count>=32){Diagnostics.OmittedP1++;return;}w=new DiagnosticWindow{First=action,Second=reason,Third=screen};state.Rejections.Add(key,w);}
            w.Count++;
        }
        void FlushDiagnostics()
        {
            foreach(var w in state.Symptoms.Values)if(w.Count>0){EmitSymptom(w,w.Count);w.Count=0;}
            foreach(var w in state.Rejections.Values)Emit("action_rejected",Parameters.Of("action",w.First,"reason",w.Second,"screen",w.Third,"count",w.Count,"stage_id",frame.Stage));
            state.Rejections.Clear();
        }
    }
}
