using IBM.Analytics;
using IBM.Application;
using IBM.Application.Telemetry;
using IBM.Domain;
using System.Text.Json;

static partial class Harness
{
    static readonly HashSet<string> ObservedEvents = new();
    static readonly List<AnalyticsEnvelope> AuditEvidence = new();
    static void FlushAudit(Rig rig)
    {
        rig.Manager.SetPaused(true); rig.Drain();
        Check(rig.Session.TelemetryErrors == 0 && rig.Manager.Diagnostics.Invalid == 0, "no source or schema errors");
        AuditEvidence.AddRange(rig.Good.Events);
    }
    static ItemInstanceState SaleItem(GameNumber sale)
    {
        var item = Item(); item.InstanceId = 1; item.SaleExp = sale;
        item.SourceLocationId = Engine.Content.Stages[Engine.Content.StartingStageId].LocationId;
        return item;
    }
    static GameState EndlessState(int best)
    {
        var state = Engine.Create(7301).CaptureAtSafePoint();
        state.Run.CompletedStages.Add(EndlessContent.GateId); state.Run.CompletedStageOrder.Add(EndlessContent.GateId);
        state.Account.DefeatedBosses.Add(EndlessContent.GateId); state.Account.DiscoveredStages.Add(EndlessContent.StageId);
        state.Run.SelectedStageId = EndlessContent.StageId; state.Run.EndlessLevel = best + 1;
        state.Run.EndlessCleared = state.Account.EndlessBest = best;
        state.Run.HighestResetDepth = state.Account.HighestResetDepth = 560;
        foreach (var enemy in Engine.Content.Enemies.Keys.Where(id => !EndlessContent.IsEnemy(id))) state.Account.SeenEnemyModels.Add(enemy);
        return state;
    }
    sealed class EmptyReward : IEncounterRewardPolicy
    { public EncounterRewardPlan Resolve(EncounterDefinition e, GameState state, IRandomStream random) => new(GameNumber.FromInt64(10), Array.Empty<ItemInstanceState>()); }

    static void NovemberAudit()
    {
        Test("Endless entry and exit partition the active window from campaign", () =>
        {
            var state=EndlessState(0);
            state.Run.SelectedStageId=Engine.Content.StartingStageId;
            using var rig=new Rig(Engine.Restore(state),newProfile:false);
            rig.Clock.Advance(20);rig.Manager.Pump();
            Travel(new ContentId(EndlessProgression.Address(1)));
            rig.Clock.Advance(280);rig.Manager.Pump();
            Travel(Engine.Content.StartingStageId);
            rig.Clock.Advance(30);rig.Manager.Pump();FlushAudit(rig);
            var slices=rig.Good.Events.Where(e=>e.Name=="endless_slice").ToArray();
            Check(slices.Select(e=>(string)e.Values["reason"]).SequenceEqual(new[]{"enter","leave"}),"only entry and exit over an idle Endless interval");
            Check((double)slices[1].Values["active_s"]==280d,"Endless time only in Endless slice");
            Check(rig.Good.Events.Where(e=>e.Name=="activity_slice").Sum(e=>(double)e.Values["slice_s"])==50d,"campaign retains both partial windows");

            void Travel(ContentId target)
            {
                var world=rig.Session.ReadWorldScreen();
                Applied(rig.Session.Execute(new FarmStageCommand("travel-"+target.Value,rig.Session.ReadView().Revision,
                    world.RunId,world.CurrentStageId,target),purchaseBalance:Engine.Balance));
            }
        });
        Test("November manual sale uses durable SaleExp even below wallet precision", () =>
        {
            var item = SaleItem(GameNumber.FromInt64(987654));
            using var rig = new Rig(Session(state => {
                state.Run.Inventory.Add(item); state.Run.PendingEquipment.Add(item.InstanceId); state.Run.NextItemSequence = 2;
                state.Run.Exp = GameNumber.Create(1, 100);
            }));
            Applied(rig.Session.ExecutePersisted(new ResolveEquipmentCommand("audit-sale",rig.Session.ReadView().Revision,rig.Session.CurrentRunId,1,true),_=>{},Engine.Balance));
            FlushAudit(rig);
            Check((string)rig.Good.Events.Single(e=>e.Name=="gear_decision").Values["exp_sale"] == "987654e0", "receipt is exact quote, not wallet delta");
            var decision=rig.Good.Events.Single(e=>e.Name=="gear_decision");Check(Equals(decision.Values["build_before"],decision.Values["build_after"]),"sale without EXP-dependent power preserves build identity");
            Check(rig.Good.Events.Any(e=>e.Name=="wallet_flow" && (string)e.Values["reason"]=="manual_sale" && (string)e.Values["amount"]=="987654e0"),"raw sale retained");
            Check(rig.Good.Events.Any(e=>e.Name=="wallet_flow" && (string)e.Values["reason"]=="adjustment"),"existing precision explicitly reconciled");
        });
        Test("November auto-sale separates saved sale EXP from encounter EXP", () =>
        {
            var session = Session(s=>{s.Account.Shop.AutoSell=1;s.Account.Shop.AutoSellBelowLevel=100000;s.Account.CollectionCounters[new ContentId("G1")]=3;});
            var prepared = new CatalogEncounterFactory(Engine.Content,Engine.Balance,Engine.Integer("gameplay.priority.attack"),Engine.Integer("gameplay.priority.boss")).Prepare(session.CaptureAtSafePoint());
            session.BeginEncounter(prepared.Combat);var ready=session.CaptureAtSafePoint();
            ready.Combat.Active=false;foreach(var actor in ready.Combat.Actors.Where(a=>!a.IsHero)){actor.Hp=GameNumber.Zero;actor.Life=ActorLifeState.Dead;}
            using var rig = new Rig(Engine.Restore(ready));rig.Manager.DiagnosticsEnabled=true;
            var drop=SaleItem(GameNumber.FromInt64(123456));drop.InstanceId=0;
            rig.Session.ResolveEncounterClear(new FixedReward(drop));FlushAudit(rig);
            Check(rig.Good.Events.Any(e=>e.Name=="wallet_flow"&&(string)e.Values["reason"]=="auto_sale"&&(string)e.Values["amount"]=="123456e0"),"saved drop quote");
            Check(rig.Good.Events.Any(e=>e.Name=="wallet_flow"&&(string)e.Values["reason"]=="combat"&&NumberEncoding.Decode((string)e.Values["amount"])==GameNumber.FromInt64(10)),"encounter reward separately accounted");
            Check((long)rig.Good.Events.Single(e=>e.Name=="gear_found_slice").Values["auto_sold"]==1,"one aggregated sale");
            var progress=rig.Good.Events.Single(e=>e.Name=="collection_progress"&&(string)e.Values["collection_id"]=="G1");
            Check((double)progress.Values["fraction"]==0.25d&&(long)progress.Values["counter"]==4&&(long)progress.Values["rules_v"]==CollectionRules.Version,"P1 records the crossed threshold and actual counter");
        });
        Test("November daily ten, active fifteen, no-ads daily ten are distinct and idempotent", () =>
        {
            using var rig = new Rig(Session(s=>s.Account.Shop.NoAdsOwned=true)); var session=rig.Session;
            long start=Bots.Engine.Epoch.Ticks,end=start+AccountRewards.RequiredTicks;
            Applied(session.ExecutePersisted(new RewardTimeCommand("daily-free",session.ReadView().Revision,start,start,true,start,1),_=>{},Engine.Balance));
            Applied(session.ExecutePersisted(new RewardTimeCommand("active-fifteen",session.ReadView().Revision,start,end,true,end,3),_=>{},Engine.Balance));
            var bypass=new StartAdvertisementCommand("daily-noads",session.ReadView().Revision,session.CurrentProfileId,session.CurrentRunId,AccountRewards.Day(end),0,"daily.crystals",true,end);
            Applied(session.ExecutePersisted(bypass,_=>{},Engine.Balance));
            Check(session.Execute(bypass).Status==CommandStatus.AlreadyApplied,"duplicate bypass");FlushAudit(rig);
            foreach(var pair in new[]{("daily",10L),("online",15L),("daily_ad",10L)})
                Check(rig.Good.Events.Count(e=>e.Name=="reward_claim"&&(string)e.Values["track_id"]==pair.Item1&&(long)e.Values["amount"]==pair.Item2)==1,pair.Item1);
            Check(!rig.Good.Events.Any(e=>e.Name=="ad_flow"&&(string)e.Values["phase"]=="request"),"no fictitious video for no-ads");
            Check(rig.Good.Events.Any(e=>e.Name=="ad_flow"&&(string)e.Values["provider"]=="no_ads"&&NumberEncoding.Decode((string)e.Values["reward_value"])==GameNumber.FromInt64(10)),"bypass receipt");
        });
        Test("November verified daily advertisement grants one reward only after persistence", () =>
        {
            using var rig=new Rig();var session=rig.Session;long time=Bots.Engine.Epoch.Ticks;
            Applied(session.ExecutePersisted(new RewardTimeCommand("open-day",session.ReadView().Revision,time,time,true,time),_=>{},Engine.Balance));
            Applied(session.ExecutePersisted(new StartAdvertisementCommand("daily-request",session.ReadView().Revision,session.CurrentProfileId,session.CurrentRunId,AccountRewards.Day(time),0,"daily.crystals",false,time),_=>{},Engine.Balance));
            var id=session.ReadAdvertisements().Attempt.Id;
            Applied(session.ExecutePersisted(new AdvertisementCommand("daily-check",session.ReadView().Revision,id,AdvertisementAction.BeginChecking),_=>{},Engine.Balance));
            Applied(session.ExecutePersisted(new AdvertisementCommand("daily-can-abandon",session.ReadView().Revision,id,AdvertisementAction.EnableAbandon),_=>{},Engine.Balance));
            long tomorrow=time+TimeSpan.TicksPerDay;
            Applied(session.ExecutePersisted(new RewardTimeCommand("open-next-day",session.ReadView().Revision,tomorrow,tomorrow,true,tomorrow),_=>{},Engine.Balance));
            var resolve=new AdvertisementCommand("daily-resolve",session.ReadView().Revision,id,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess,tomorrow);
            try { session.ExecutePersisted(resolve,_=>throw new IOException(),Engine.Balance); } catch(IOException) { }
            rig.Drain();Check(!rig.Good.Events.Any(e=>e.Name=="reward_claim"&&(string)e.Values["track_id"]=="daily_ad"),"rollback cannot grant telemetry");
            Applied(session.ExecutePersisted(resolve,_=>{},Engine.Balance));FlushAudit(rig);
            Check(rig.Good.Events.Count(e=>e.Name=="ad_flow"&&(string)e.Values["phase"]=="rewarded")==1,"one rewarded callback");
            Check(rig.Good.Events.Count(e=>e.Name=="ad_flow"&&(string)e.Values["phase"]=="checking")==1&&!rig.Good.Events.Any(e=>e.Name=="ad_flow"&&((string)e.Values["phase"]=="failed"||(string)e.Values["phase"]=="shown")),"checking and enabling abandon are not proof of a video or a failure");
            Check(rig.Good.Events.Count(e=>e.Name=="reward_claim"&&(string)e.Values["track_id"]=="daily_ad"&&(long)e.Values["amount"]==10)==1,"actual diamonds");
        });
        Test("November repeated END tier 11 earns and claims without overflow or old rules", () =>
        {
            var state=EndlessState(399);state.Account.CollectionClaims[new ContentId("END")]=10;
            var prepared=new CatalogEncounterFactory(Engine.Content,Engine.Balance,Engine.Integer("gameplay.priority.attack"),Engine.Integer("gameplay.priority.boss")).Prepare(state);
            var session=Engine.Restore(state);session.BeginEncounter(prepared.Combat);var ready=session.CaptureAtSafePoint();
            ready.Combat.Active=false;foreach(var actor in ready.Combat.Actors.Where(a=>!a.IsHero)){actor.Hp=GameNumber.Zero;actor.Life=ActorLifeState.Dead;}
            using var rig=new Rig(Engine.Restore(ready));rig.Manager.DiagnosticsEnabled=true;
            rig.Session.ResolveEncounterClear(new EmptyReward());
            Applied(rig.Session.ExecutePersisted(new ClaimCollectionCommand("end-11",rig.Session.ReadView().Revision,"END",11),_=>{},Engine.Balance,Engine.Transition(),Engine.Transition()));FlushAudit(rig);
            var earned=rig.Good.Events.Single(e=>e.Name=="collection_earned"&&(string)e.Values["collection_id"]=="END");
            Check((long)earned.Values["tier"]==11&&(long)earned.Values["target"]==400&&(long)earned.Values["rules_v"]==CollectionRules.Version,"repeat target and active rules");
            Check(rig.Good.Events.Any(e=>e.Name=="collection_claim"&&(string)e.Values["collection_id"]=="END"&&NumberEncoding.Decode((string)e.Values["reward_value"])==GameNumber.FromInt64(100)),"repeat reward");
            var slice=rig.Good.Events.Single(e=>e.Name=="endless_slice"&&(string)e.Values["reason"]=="milestone");
            Check((long)slice.Values["run_cleared"]==400&&(long)slice.Values["account_best"]==400&&(long)slice.Values["clears"]==1,"Endless milestone includes level and window");
            Check(!rig.Good.Events.Any(e=>e.Name=="stage_slice"||e.Name=="build_header"||e.Name=="wallet_slice"),"no detailed campaign slices in Endless");
            Check(!rig.Good.Events.Any(e=>e.Name=="progress_milestone"&&(string)e.Values["kind"]=="depth"),"no invented campaign depth");
        });
        Test("November checkpoint includes unique shop, recall state, item stats and amplified weapon affixes", () =>
        {
            var item=SaleItem(GameNumber.One);item.WeaponKills=7;
            var session=Session(s=>{
                s.Run.Inventory.Add(item);s.Run.EquippedItems["Weapon"]=item.InstanceId;s.Run.NextItemSequence=2;
                s.Account.ResetUpgrades[new ContentId("item-stats")]=3;
                s.Run.OwnedPowers.Add(new ContentId("N35"));
                s.Account.Shop.Unique=1;s.Account.Shop.AutoPower=1;s.Account.Shop.RecallChanges=1;s.Account.Shop.NoAdsOwned=true;
            });
            var frame=session.ReadTelemetryFrame();var rows=new BuildCheckpointBuilder(Engine.Content).Capture(frame,"build","factor","audit","0e0");
            var expectedMeta=new Dictionary<(string Kind,string Id),(long Level,GameNumber Value)>();
            void Add(string kind,string id,long level,GameNumber? value=null)=>expectedMeta.Add((kind,id),(level,value??GameNumber.FromInt64(level)));
            foreach(var reset in ResetRules.All)Add("reset",reset.Id,frame.ResetLevels.GetValueOrDefault(reset.Id));
            foreach(var shop in ShopCatalog.Products)Add("shop",shop,frame.Shop.Level(shop));
            foreach(var collection in frame.Collections)Add("collection",collection.Id,collection.Claimed);
            Add("shop","no_ads",1);
            Add("settings","auto_sell_level",frame.AutoSell);
            Add("settings","recall_enabled",0,GameNumber.One);
            Add("exp_input","gear_factor",0,ResetRules.FromDouble(frame.GearFactor));
            Add("progress","endless_cleared",frame.EndlessCleared,GameNumber.FromInt64(frame.EndlessBest));
            Add("progress","exp_tier",frame.ProgressTier);
            Add("boost","combat",frame.BoostFactor>1?1:0,ResetRules.FromDouble(frame.BoostFactor));
            Add("item_input","weapon_kills",7);
            var decoded=ReadMeta(rows.Where(r=>r.Name=="build_meta").Select(r=>r.Values));
            Check(decoded.Count==expectedMeta.Count&&expectedMeta.All(x=>decoded[x.Key]==x.Value),"all former metadata rows reconstructed, including zero and non-default value");
            var raw=new ProceduralGearGenerator(Engine.Content,Engine.Balance).ResolveAffix(item.AffixIds[0],item.ItemLevel);
            var origin=raw.Kind==StatModifierKind.Multiplier?GameNumber.One:GameNumber.Zero;
            var expected=origin.Add(raw.Amount.Subtract(origin).Multiply(GameNumber.Create(13,-1)).Multiply(GameNumber.Create(114,-2)));
            Check((string)rows.First(r=>r.Name=="build_affix").Values["value"]==NumberEncoding.Encode(expected),"actual item-stats and N35 amplification");
            Check((long)rows[0].Values["meta_rows"]==rows.Count(r=>r.Name=="build_meta"),"header matches all new rows");
        });
        Test("November equipment EXP is included in total factor and checkpoint metadata", () =>
        {
            var affix=Engine.Content.Affixes.Values.First(a=>new ProceduralGearGenerator(Engine.Content,Engine.Balance).ResolveAffix(a.Id,10).Target==CombatStat.ExperienceMultiplier);
            var item=SaleItem(GameNumber.One);item.ItemLevel=10;item.AffixIds=new[]{affix.Id};
            using var rig=new Rig(Session(s=>{s.Run.Inventory.Add(item);s.Run.EquippedItems["Weapon"]=1;s.Run.NextItemSequence=2;}));rig.Drain();
            var frame=rig.Session.ReadTelemetryFrame();Check(frame.GearFactor>1,"non-neutral EXP affix");
            var factors=rig.Good.Events.Last(e=>e.Name=="exp_factors").Values;
            double expected=(double)factors["reset_factor"]*(double)factors["progress_factor"]*(double)factors["collection_factor"]*(double)factors["power_factor"]*(double)factors["boost_factor"]*frame.GearFactor;
            Check(Math.Abs((double)factors["total_factor"]/expected-1)<1e-12,"total matches game layers including equipment");
            var metadata=ReadMeta(rig.Good.Events.Where(e=>e.Name=="build_meta").Select(e=>e.Values));
            Check(metadata[("exp_input","gear_factor")].Value==ResetRules.FromDouble(frame.GearFactor),"non-neutral explanatory gear factor");FlushAudit(rig);
        });
        Test("November pending power does not block reset telemetry, old and new run stay separate", () =>
        {
            using var rig=new Rig(Session(s=>{s.Account.ResetUnlocked=true;s.Run.HighestResetDepth=50;s.Account.HighestResetDepth=50;s.Run.PendingPowerOffer.Add(new ContentId("P001"));s.Run.ActivePowerOfferMilestoneId=new ContentId("audit-pending-offer");}));
            var before=rig.Session.CurrentRunId;var preview=rig.Session.ReadResetPreparation(Engine.Balance);
            Applied(rig.Session.ExecutePersisted(new ConfirmResetCommand("audit-pending-reset",rig.Session.ReadView().Revision,before,preview.ContextId,Array.Empty<ContentId>(),"audit-next-run",99,Bots.Engine.Epoch),_=>{},Engine.Balance));FlushAudit(rig);
            Check(rig.Good.Events.Count(e=>e.Name=="reset_commit")==1,"one reset commit");
            var commit=rig.Good.Events.Single(e=>e.Name=="reset_commit");Check((string)commit.Values["run_id"]==before&&(string)commit.Values["next_run_id"]==rig.Session.CurrentRunId,"run transition");
        });
        File.WriteAllLines(Path.Combine(Output(),"november-audit.jsonl"),AuditEvidence.Select(e=>e.Json));
    }

    static Dictionary<(string Kind,string Id),(long Level,GameNumber Value)> ReadMeta(IEnumerable<IReadOnlyDictionary<string,object>> rows)
    {
        var result=new Dictionary<(string,string),(long,GameNumber)>();
        foreach(var row in rows)
        for(int i=1;i<=4;i++)
        {
            string part=(string)row["data_"+i];
            Check(part.Length<=100,"metadata within Firebase string limit");
            if(part=="none")continue;
            foreach(var entry in part.Split('|'))
            {
                var pair=entry.Split('=',2);
                var values=pair[1].Split(':',2);
                long level=long.Parse(values[0],System.Globalization.CultureInfo.InvariantCulture);
                var value=values.Length==2?NumberEncoding.Decode(values[1]):GameNumber.FromInt64(level);
                result.Add(((string)row["kind"],Uri.UnescapeDataString(pair[0])),(level,value));
            }
        }
        return result;
    }
}
