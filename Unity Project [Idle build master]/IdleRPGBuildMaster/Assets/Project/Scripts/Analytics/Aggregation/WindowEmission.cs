using System;
using System.Linq;
using System.Collections.Generic;
using IBM.Application;
using IBM.Application.Telemetry;
using IBM.Domain;

namespace IBM.Analytics
{
    public sealed partial class AnalyticsManager
    {
        void FlushActivity(string reason)
        {
            if(state.ActivitySeconds<=0)return;
            Emit("activity_slice",Parameters.Of("slice_id",NewId()??"none","slice_s",state.ActivitySeconds,"combat_s",state.CombatSeconds,"downed_s",state.DownedSeconds,"choice_wait_s",state.ChoiceSeconds,"idle_s",state.IdleSeconds,"max_depth",frame.Depth,"stage_id",frame.Stage,"mode",state.Mode,"flush_reason",reason));
            state.ActivitySeconds=state.CombatSeconds=state.DownedSeconds=state.ChoiceSeconds=state.IdleSeconds=0;
        }
        void FlushStage()
        {
            if(state.StageSeconds<=0&&state.Clears==0&&state.Downs==0)return;
            Emit("stage_slice",Parameters.Of("slice_id",NewId()??"none","stage_id",state.Stage??frame.Stage,"location",frame.Location,"depth",frame.StageDepth,"mode",state.Mode,"clears",state.Clears,"skipped",state.Skipped,"downs",state.Downs,"active_s",state.StageSeconds,"combat_s",state.StageCombat,"first_pass",!frame.StageCompleted,"build_id",state.StageBuild,"required_clears",frame.Required));
            state.StageSeconds=state.StageCombat=0;state.Clears=state.Downs=state.Skipped=0;state.StageBuild=state.Build;
        }
        void FlushEndless(TelemetryFrame value,string reason,bool force=false)
        {
            if(!value.Endless||(!force&&state.EndlessActive<=0&&state.EndlessClears==0&&state.EndlessDowns==0))return;
            Emit("endless_slice",Parameters.Of("reason",reason,"level",value.EndlessLevel,"run_cleared",value.EndlessCleared,
                "account_best",value.EndlessBest,"clears",state.EndlessClears,"downs",state.EndlessDowns,
                "active_s",state.EndlessActive,"combat_s",state.EndlessCombat));
            ClearEndlessWindow();
        }
        void ClearEndlessWindow()
        {
            state.EndlessActive=state.EndlessCombat=0;
            state.EndlessClears=state.EndlessDowns=0;
        }
        void FlushEconomy()
        {
            FlushStats();
            FlushDiagnostics();
            foreach(string currency in state.Wallets.Keys.ToArray())FlushWallet(currency);
            foreach(var pair in state.Gear)
            {
                var w=pair.Value;Emit("gear_found_slice",Parameters.Of("slice_id",NewId()??"none","source",w.Source,"location",w.Location,"rarity",w.Rarity,"count",w.Count,"named_count",w.Named,"queued_count",w.Queued,"auto_sold",w.Sold));
            }
            state.Gear.Clear();state.EconomySeconds=0;
        }
        void FlushWallet(string currency)
        {
            var w=state.Wallets[currency];
            EconomyAccumulator.Validate(w);
            var id=NewId()??"none";var group=new List<AnalyticsEnvelope>();
            var header=Make("wallet_slice",Parameters.Of("slice_id",id,"currency",currency,"before",w.Before,"earned",w.Earned,"spent",w.Spent,"discarded",w.Discarded,"after",w.After,"source_rows",w.Flows.Keys.Count(x=>x.StartsWith("earned|",StringComparison.Ordinal)),"sink_rows",w.Flows.Keys.Count(x=>!x.StartsWith("earned|",StringComparison.Ordinal)),"interval_s",state.EconomySeconds-w.StartSeconds));
            if(header!=null)group.Add(header);
            foreach(var flow in w.Flows)
            {
                var split=flow.Key.Split('|');var row=Make("wallet_flow",Parameters.Of("slice_id",id,"currency",currency,"direction",split[0],"reason",split[1],"amount",flow.Value.Amount,"count",flow.Value.Count));
                if(row!=null)group.Add(row);
            }
            if(group.Count==1+w.Flows.Count)Deliver(group);else{Diagnostics.IncompleteWindows++;Diagnostics.CheckpointPending=true;}
            state.Wallets.Remove(currency);
        }
        void FlushStats()
        {
            foreach(var pair in state.Stats)
            {
                var w=pair.Value;Emit("stat_buy_slice",Parameters.Of("slice_id",NewId()??"none","stat_id",w.Stat,"start_count",w.Start,"end_count",w.End,"bought",w.End-w.Start,"exp_cost",w.Cost,"clicks",w.Clicks,"buy_mode",w.Mode,"build_before",w.BeforeBuild,"build_after",w.AfterBuild));
            }
            state.Stats.Clear();
        }
        static double Ratio(GameNumber hp,GameNumber max)
        {if(max.IsZero)return 0;if(hp.CompareTo(max)>=0)return 1;try{return Math.Max(0,hp.Divide(max).ToBoundedDouble());}catch(OverflowException){return 0;}}
        void EnterBoss(TelemetryFrame value)
        {
            FlushStage();FlushEconomy();
            bool first=!state.BossCheckpoints.Contains(value.Stage);
            Checkpoint(value,first?"first_attempt_boss_in_run":"changed_build_boss_entry",false);
            if(first)state.BossCheckpoints.Add(value.Stage);
            state.Boss=new BossWindow{Attempt=NewId()??"none",Id=value.Encounter,Build=state.Build,Phase=value.Phase,HpStart=NumberEncoding.Encode(value.EnemyHp),HpEnd=NumberEncoding.Encode(value.EnemyHp),InitialMax=NumberEncoding.Encode(value.EnemyMax),MinMax=NumberEncoding.Encode(value.EnemyMax),WallStartRatio=Ratio(value.EnemyHp,value.EnemyMax),HasMechanic=value.HasBossMechanic,StartedUtc=(clock.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds};
            Emit("boss_enter",Parameters.Of("attempt_id",state.Boss.Attempt,"boss_id",value.Encounter,"location",value.Location,"run_no",value.RunNo,"first_account",!value.BossWonBefore,"build_id",state.Build,"enemy_hp",value.EnemyMax,"phase_id",value.Phase,"entry_depth",value.StageDepth));
        }
        void AddBoss(in GameFactBatch batch)
        {
            var b=state.Boss;if(b==null)return;var c=batch.Combat;
            b.PeakP013=Math.Max(b.PeakP013,c.PeakP013);b.PeakP020=Math.Max(b.PeakP020,c.PeakP020);
            if(!c.MinimumEnemyMaxHp.IsZero&&c.MinimumEnemyMaxHp.CompareTo(NumberEncoding.Decode(b.MinMax))<0)b.MinMax=NumberEncoding.Encode(c.MinimumEnemyMaxHp);
            if(c.Phases!=null)foreach(var phase in c.Phases)if(!b.Phases.Contains(phase))b.Phases.Add(phase);
            if(c.PhaseDamage!=null)foreach(var segment in c.PhaseDamage)
            {
                if(b.Phase!=segment.Phase){FlushBossDamage();b.Phase=segment.Phase;b.HpStart=NumberEncoding.Encode(segment.HpStart);}
                b.Direct=AddNumber(b.Direct,segment.Direct);b.Reactive=AddNumber(b.Reactive,segment.Reactive);b.Dot=AddNumber(b.Dot,segment.Dot);b.MaxHp=AddNumber(b.MaxHp,segment.MaxHp);b.Heal=AddNumber(b.Heal,segment.Heal);b.HpEnd=NumberEncoding.Encode(segment.HpEnd);
                b.MinRatio=Math.Min(b.MinRatio,Ratio(segment.MinHp,NumberEncoding.Decode(b.InitialMax)));
            }
            if(b.Phase!=batch.After.Phase){FlushBossDamage();b.Phase=batch.After.Phase;b.HpStart=NumberEncoding.Encode(batch.After.EnemyHp);}
            b.Attempts+=c.Attempts;b.Hits+=c.Hits;b.Incoming+=c.Incoming;b.HpEnd=NumberEncoding.Encode(batch.After.EnemyHp);
            if(batch.After.EnemyMax.CompareTo(NumberEncoding.Decode(b.MinMax))<0)b.MinMax=NumberEncoding.Encode(batch.After.EnemyMax);
            b.MinRatio=Math.Min(b.MinRatio,Ratio(batch.After.EnemyHp,NumberEncoding.Decode(b.InitialMax)));
        }
        static string AddNumber(string current,GameNumber delta)=>NumberEncoding.Encode(NumberEncoding.Decode(current).Add(delta));
        void FlushBossDamage()
        {
            var b=state.Boss;if(b==null)return;
            Emit("boss_damage",Parameters.Of("attempt_id",b.Attempt,"direct_loss",b.Direct,"reactive_loss",b.Reactive,"dot_loss",b.Dot,"maxhp_loss",b.MaxHp,"enemy_heal",b.Heal,"enemy_hp_end",b.HpEnd,"min_effective_max",b.MinMax,"hero_hits",b.Hits,"hero_attempts",b.Attempts,"incoming_hits",b.Incoming,"peak_p013",b.PeakP013,"peak_p020",b.PeakP020,"enemy_hp_start",b.HpStart,"phase_id",b.Phase));
            b.HpStart=b.HpEnd;b.Direct=b.Reactive=b.Dot=b.MaxHp=b.Heal="0e0";b.Attempts=b.Hits=b.Incoming=0;
        }
        void FlushWall()
        {
            var b=state.Boss;if(b==null||(b.WallSeconds<=0&&b.WallDowns==0&&b.WallRevives==0))return;
            double current=Ratio(NumberEncoding.Decode(b.HpEnd),NumberEncoding.Decode(b.InitialMax));
            Emit("wall_slice",Parameters.Of("wall_id",NewId()??"none","stage_id",frame.Stage,"no_progress_s",b.Active,"boss_hp_trend",NumberEncoding.Encode(ResetRules.FromDouble(current-b.WallStartRatio)),"min_hp_ratio",b.MinRatio,"downed_share",b.WallSeconds>0?b.WallDowned/b.WallSeconds:0d,"build_id",b.BuildChanged?"mixed":b.Build,"interval_s",b.WallSeconds,"attempt_id",b.Attempt,"downs",b.WallDowns,"revives",b.WallRevives,"recovery_total_s",b.WallRecoveryTotal,"recovery_max_s",b.WallRecoveryMax));
            b.WallSeconds=b.WallDowned=0;b.WallStartRatio=current;
            b.WallDowns=b.WallRevives=0;b.WallRecoveryTotal=b.WallRecoveryMax=0;
        }
        void ExitBoss(string result,TelemetryFrame committedCheckpoint=null)
        {
            var b=state.Boss;if(b==null)return;FlushWall();FlushBossDamage();
            if(result=="win")Checkpoint(committedCheckpoint??snapshot(),"boss_win_if_changed",false);
            Emit("boss_exit",Parameters.Of("attempt_id",b.Attempt,"boss_id",b.Id,"result",result,"elapsed_s",Math.Max(0,(clock.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds-b.StartedUtc),"active_s",b.Active,"downed_s",b.Downed,"downs",b.Downs,"min_hp_ratio",b.MinRatio,"phases_seen",b.Phases.Count,"won_before_mechanic",result=="win"&&b.Phases.Count==0&&b.HasMechanic,"build_id",b.Build,"build_changed",b.BuildChanged,"resume_count",b.Resumes));
            state.Boss=null;FlushStage();FlushEconomy();
        }
        void FlushOrdinaryWall()
        {
            Emit("wall_slice",Parameters.Of("wall_id",NewId()??"none","stage_id",frame.Stage,"no_progress_s",state.NoProgress,"boss_hp_trend","0e0","min_hp_ratio",0d,"downed_share",state.StageSeconds==0?0:Math.Min(1,state.DownedSeconds/state.StageSeconds),"build_id",state.Build,"interval_s",state.OrdinaryWallSeconds,"attempt_id","none","downs",0,"revives",0,"recovery_total_s",0d,"recovery_max_s",0d));
        }
    }
}
