using IBM.Analytics;
using IBM.Application;
using IBM.Domain;
using System.Text.Json;
using Bots;

return args.SequenceEqual(new[] { "--hourly-volume" }) ? Harness.RunHourlyVolume() : Harness.Run();

static partial class Harness
{
    static readonly string Root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
    static readonly Engine Engine=new Engine(Root);
    static int passed,failed;
    static readonly List<object> Results=new();
    static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
    static void Test(string name,Action work)
    {
        try{work();passed++;Results.Add(new{name,status="PASS"});Console.WriteLine("PASS "+name);}
        catch(Exception e){failed++;Results.Add(new{name,status="FAIL",error=e.ToString()});Console.WriteLine("FAIL "+name+": "+e);}
    }
    static GameSession Session(Action<GameState> setup=null,string profile=null)
    {
        var s=Engine.Create(7301).CaptureAtSafePoint();setup?.Invoke(s);
        if(profile!=null)s=new GameState(new AccountState(profile),s.Run,s.Combat,s.Versions,s.Random,s.Offline);
        return Engine.Restore(s);
    }
    sealed class Rig:IDisposable
    {
        public GameSession Session;public FakeClock Clock;public MemoryAnalyticsStore Store;public AnalyticsManager Manager;public RecordingProvider Good,Bad;public GameTelemetryBridge Bridge;
        public readonly AnalyticsChecks.LocalOracle Oracle=new();
        public Rig(GameSession session=null,MemoryAnalyticsStore store=null,bool bad=false,bool enabled=true,bool newProfile=true)
        {
            Session=session??Harness.Session();Clock=new FakeClock();Store=store??new MemoryAnalyticsStore();
            Manager=new AnalyticsManager(Clock,Store,Engine.Content,Engine.Content.MechanicalHash,"internal",Session.ReadTelemetryFrame);
            Good=new RecordingProvider("good");Manager.Router.Register(Good,Session.CurrentProfileId,"internal",enabled);
            if(bad){Bad=new RecordingProvider("bad"){Submit=_=>throw new IOException("provider")};Manager.Router.Register(Bad,Session.CurrentProfileId,"internal",enabled);}
            Manager.Start(Session.ReadTelemetryFrame(),newProfile);Bridge=new GameTelemetryBridge(Session,Manager);
            if(enabled)Session.SetTelemetryObserver(new AnalyticsChecks.OracleFanout(Oracle,Manager));
        }
        public void Drain(){for(int i=0;i<2000;i++)if(Manager.Router.Pump(4,1000)==0)break;}
        public void Pause(){Manager.SetPaused(true);Drain();Oracle.Verify(Good.Events);}
        public void Dispose(){ObservedEvents.UnionWith(Good.Events.Select(x=>x.Name));Bridge.Dispose();}
    }
    static Dictionary<string,object> Fields(string name,int suffix=0)
    {
        var result=new Dictionary<string,object>();var definition=EventSchema.All.Single(x=>x.Name==name);
        foreach(var f in definition.Fields)result.Add(f.Name,f.Type=="string"?(object)(f.Name=="event_id"?"test-"+suffix:"none"):f.Type=="int"?(object)(f.Name=="schema_v"?(long)EventSchema.Version:0L):0d);
        return result;
    }
    static string Digest(GameSession session)=>JsonSerializer.Serialize(GameSnapshotDto.FromState(session.CaptureAtSafePoint(),Engine.Content.MechanicalHash),new JsonSerializerOptions{IncludeFields=true});
    static void Applied(CommandResult result){Check(result.Status==CommandStatus.Applied,result.Status+":"+result.Reason);}
    static BuyStatUpgradeCommand Buy(GameSession s,string id,PrimaryStatKind stat=PrimaryStatKind.Strength,long count=1)=>new(id,s.ReadView().Revision,stat,count);
    public static int Run()
    {
        Test("manifest 46 / 43 P0 / 3 disabled P1 and exact fields",()=>
        {
            using var json=JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,"Docs/BalanceWeek/AnalyticsEvents.json")));
            var events=json.RootElement.GetProperty("events").EnumerateArray().ToArray();
            Check(events.Length==46&&EventSchema.All.Length==46,"46 types");Check(EventSchema.All.Count(x=>!x.Diagnostic)==43,"43 P0");
            foreach(var e in events)
            {
                var d=EventSchema.All.Single(x=>x.Name==e.GetProperty("name").GetString());
                Check(d.Diagnostic==!e.GetProperty("enabled_by_default").GetBoolean(),"default");
                Check(d.Fields.Count==e.GetProperty("total_parameters").GetInt32()&&d.Fields.Count<=25,"count");
                foreach(var p in e.GetProperty("parameters").EnumerateObject())Check(d.Fields.Any(x=>x.Name==p.Name&&x.Type==p.Value.GetProperty("type").GetString()),"field "+p.Name);
                EventFactory.Create(d.Name,Fields(d.Name));
            }
        });
        Test("validator rejects bad names, extra fields, NaN and long strings",()=>
        {
            int rejected=0;void Reject(Action a){try{a();}catch(ArgumentException){rejected++;}}
            Reject(()=>EventFactory.Create("unknown",Fields("profile_start")));
            var p=Fields("visit_start");p["absence_s"]=double.NaN;Reject(()=>EventFactory.Create("visit_start",p));
            p=Fields("profile_start");p["profile_id"]=new string('x',101);Reject(()=>EventFactory.Create("profile_start",p));
            p=Fields("profile_start");p["schema_v"]=2d;Reject(()=>EventFactory.Create("profile_start",p));
            p=Fields("profile_start");p["extra"]=1L;Reject(()=>EventFactory.Create("profile_start",p));Check(rejected==5,"validation");
        });
        Test("GameNumber exact roundtrip including huge exponent",()=>
        {
            foreach(var value in new[]{GameNumber.Zero,GameNumber.Create(-183892980544,0),GameNumber.Parse("1234567890123456789012345678901234",(long.MaxValue-34).ToString()),GameNumber.Create(1,long.MinValue)})
                Check(value==NumberEncoding.Decode(NumberEncoding.Encode(value)),"roundtrip");
        });
        Test("first five visits retain their ordinal across a manager restart",()=>
        {
            var session=Session();var store=new MemoryAnalyticsStore();var starts=new List<AnalyticsEnvelope>();
            var ends=new List<AnalyticsEnvelope>();
            using(var first=new Rig(session,store))
            {
                for(int i=0;i<2;i++)
                {
                    if(i>0)first.Manager.SetPaused(false);
                    first.Clock.Advance(15);first.Pause();
                }
                starts.AddRange(first.Good.Events.Where(e=>e.Name=="visit_start"));
                ends.AddRange(first.Good.Events.Where(e=>e.Name=="visit_end"));
            }
            using(var resumed=new Rig(session,store,newProfile:false))
            {
                for(int i=0;i<3;i++)
                {
                    if(i>0)resumed.Manager.SetPaused(false);
                    resumed.Clock.Advance(15);resumed.Pause();
                }
                starts.AddRange(resumed.Good.Events.Where(e=>e.Name=="visit_start"));
                ends.AddRange(resumed.Good.Events.Where(e=>e.Name=="visit_end"));
            }
            var order=new long[]{1,2,3,4,5};
            Check(starts.Select(e=>(long)e.Values["visit_no"]).SequenceEqual(order)&&
                  ends.Select(e=>(long)e.Values["visit_no"]).SequenceEqual(order),"same visit order at both boundaries");
            Check(starts.Select(e=>e.Values["visit_id"]).SequenceEqual(ends.Select(e=>e.Values["visit_id"])),"events can join to the numbered visit");
            using var existing=new Rig(Session(),newProfile:false);existing.Drain();
            Check((long)existing.Good.Events.Single(e=>e.Name=="visit_start").Values["visit_no"]==-1,"no invented early visit for an existing profile");
        });
        Test("v2 telemetry state keeps a queued event with the former field layout",()=>
        {
            var store=new MemoryAnalyticsStore();
            var fields=Fields("visit_start");
            fields["schema_v"]=2L;
            fields.Remove("visit_no");
            var oldEvent=EventFactory.Create("visit_start",fields);
            var session=Session();
            var state=new TelemetryState{Profile=AnalyticsManager.StableId(session.CurrentProfileId),Run=session.CurrentRunId};
            state.Outbox.Add(new StoredEvent{Name=oldEvent.Name,Recipients=new List<string>{"good"},Values=oldEvent.Values.Select(p=>
                new StoredParameter{Name=p.Key,Type=p.Value is string?"string":p.Value is long?"int":"double",
                    Text=p.Value as string,Integer=p.Value is long integer?integer:0,Number=p.Value is double number?number:0}).ToList()});
            var legacy=System.Text.Json.Nodes.JsonNode.Parse(TelemetryStateCodec.Encode(state)).AsObject();
            foreach(string field in new[]{"VisitCount","VisitOriginKnown","LedgerVersion","EndlessActive","EndlessCombat","EndlessClears","EndlessDowns","DownTimingKnown"})
                legacy.Remove(field);
            store.Write(System.Text.Encoding.UTF8.GetBytes(legacy.ToJsonString()));
            using var resumed=new Rig(session,store,newProfile:false);
            resumed.Drain();
            Check(resumed.Good.Events.Any(e=>e.EventId==oldEvent.EventId&&(long)e.Values["schema_v"]==2L),"former queued payload survived migration");
        });
        Test("wallet splits an extreme exponent gap without changing confirmed flows",()=>
        {
            var state=new TelemetryState();var windows=new List<WalletWindow>();
            void Flush(string currency){var wallet=state.Wallets[currency];EconomyAccumulator.Validate(wallet);windows.Add(wallet);state.Wallets.Remove(currency);}
            var ledger=new EconomyAccumulator(state,Flush);
            var huge=GameNumber.Create(1,1000);
            ledger.Earn("EXP",GameNumber.Zero,huge,huge,"combat");
            ledger.Earn("EXP",huge,huge,GameNumber.One,"auto_sale");
            Flush("EXP");
            Check(windows.Count==2&&windows[0].After==windows[1].Before,"precision split preserves continuity");
            Check(windows[1].Flows["earned|auto_sale"].Amount=="1e0"&&windows[1].Flows["discarded|adjustment"].Amount=="1e0","rounded-away receipt remains exact");
        });
        Test("disabled collection creates no state or payload",()=>
        {
            using var r=new Rig(enabled:false);r.Clock.Advance(600);r.Manager.Pump();r.Session.Execute(Buy(r.Session,"reject"),purchaseBalance:Engine.Balance);
            Check(r.Store.Data==null&&r.Manager.Router.Count==0&&r.Manager.Diagnostics.Emitted==0,"disabled");
        });
        Test("persist rollback, success once, and command duplicate",()=>
        {
            using var r=new Rig(Session(s=>s.Run.Exp=GameNumber.FromInt64(1000000)));r.Drain();
            string digest=Digest(r.Session);long emitted=r.Manager.Diagnostics.Emitted;var buy=Buy(r.Session,"persist-1");
            try{r.Session.ExecutePersisted(buy,_=>throw new IOException("rollback"),Engine.Balance);throw new Exception("missing exception");}catch(IOException){}
            Check(Digest(r.Session)==digest&&r.Manager.Diagnostics.Emitted==emitted,"rollback isolated");
            int saves=0;Applied(r.Session.ExecutePersisted(buy,_=>saves++,Engine.Balance));
            Check(r.Session.ExecutePersisted(buy,_=>saves++,Engine.Balance).Status==CommandStatus.AlreadyApplied&&saves==1,"one commit");
            r.Pause();Check(r.Session.TelemetryErrors==0,"observer error");
            var row=r.Good.Events.Single(x=>x.Name=="stat_buy_slice");Check((long)row.Values["bought"]==1,"one purchase");
        });
        Test("indeterminate persist blocks play and publishes no speculative success",()=>
        {
            using var r=new Rig(Session(s=>s.Run.Exp=GameNumber.FromInt64(1000000)));long emitted=r.Manager.Diagnostics.Emitted;
            try{r.Session.ExecutePersisted(Buy(r.Session,"uncertain"),_=>throw new SaveRecoveryRequiredException("uncertain"),Engine.Balance);}catch(SaveRecoveryRequiredException){}
            Check(r.Session.PersistenceRecoveryRequired&&r.Manager.Diagnostics.Emitted==emitted,"uncertain");
        });
        Test("AtomicStep rolls back nested facts",()=>
        {
            using var r=new Rig(Session(s=>s.Run.Exp=GameNumber.FromInt64(1000000)));long emitted=r.Manager.Diagnostics.Emitted;string digest=Digest(r.Session);
            try{r.Session.AtomicStep(()=>{Applied(r.Session.Execute(Buy(r.Session,"nested"),purchaseBalance:Engine.Balance));throw new IOException("atomic");});}catch(IOException){}
            Check(Digest(r.Session)==digest&&emitted==r.Manager.Diagnostics.Emitted,"atomic rollback");
            var replacement=new CountingObserver();
            r.Session.AtomicStep(()=>{Applied(r.Session.Execute(Buy(r.Session,"prior-generation"),purchaseBalance:Engine.Balance));r.Session.SetTelemetryObserver(replacement);return null;});
            Check(replacement.Count==0,"pending facts from the old observer generation are discarded");
        });
        Test("two providers: failure isolation, stable payload, retry without healthy duplicates",()=>
        {
            using var r=new Rig(bad:true);r.Drain();int initial=r.Good.Events.Count;
            Check(initial>0&&r.Good.Events.Any(e=>e.Name=="build_header")&&r.Bad.Events.Count==0,"fanout");
            r.Clock.Advance(61);r.Manager.Pump();r.Drain();Check(r.Good.Events.Count>initial,"healthy progressed");
            var first=r.Good.Events[0];r.Bad.Submit=null;r.Clock.Advance(400);r.Drain();
            Check(r.Bad.Events.Any(x=>ReferenceEquals(first,x)),"single shared immutable payload");
            Check(r.Good.Events.Select(x=>x.EventId).Distinct().Count()==r.Good.Events.Count,"healthy duplicates");
        });
        Test("activity windows and duplicate Focus/Pause transitions",()=>
        {
            using var r=new Rig();r.Clock.Advance(125);r.Manager.Pump();r.Manager.SetFocused(false);r.Drain();
            int slices=r.Good.Events.Count(x=>x.Name=="activity_slice");r.Manager.SetPaused(true);r.Clock.Advance(1000);r.Manager.Pump();r.Manager.SetFocused(true);
            Check(r.Manager.AccountActiveSeconds==125,"background excluded");r.Clock.UtcNow=r.Clock.UtcNow.AddYears(-1);r.Manager.SetPaused(false);r.Drain();
            Check((double)r.Good.Events.Last(x=>x.Name=="visit_start").Values["profile_age_s"]==-1d,"clock rollback is unknown calendar age, not invented zero");
            Check(r.Good.Events.Count(x=>x.Name=="activity_slice")==slices,"no double flush");
            foreach(var e in r.Good.Events.Where(x=>x.Name=="activity_slice"))
                Check((double)e.Values["slice_s"]<=60&&Math.Abs((double)e.Values["slice_s"]-(double)e.Values["combat_s"]-(double)e.Values["downed_s"]-(double)e.Values["choice_wait_s"]-(double)e.Values["idle_s"])<1e-6,"partition");
            Check(Math.Abs(r.Good.Events.Where(x=>x.Name=="activity_slice").Sum(x=>(double)x.Values["slice_s"])-125)<1e-6,"exact duration");
        });
        Test("exact wallet and aggregated purchases versus local oracle",()=>
        {
            using var r=new Rig(Session(s=>s.Run.Exp=GameNumber.Parse("987654321012345678901234567890", "10")));
            var initial=r.Session.CaptureAtSafePoint().Run.Exp;var cost=GameNumber.Zero;long count=0;
            for(int i=0;i<20;i++)
            {
                var before=r.Session.CaptureAtSafePoint().Run.Exp;long n=i%2==0?1:10;
                Applied(r.Session.Execute(Buy(r.Session,"buy-"+i,count:n),purchaseBalance:Engine.Balance));cost=cost.Add(StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,count,n,Engine.Balance));count+=n;
                r.Clock.Advance(17);r.Manager.Pump();
            }
            r.Pause();Check(r.Session.TelemetryErrors==0&&r.Manager.Diagnostics.Invalid==0,"no dropped facts");
            var rows=r.Good.Events.Where(x=>x.Name=="wallet_slice"&&(string)x.Values["currency"]=="EXP").ToArray();
            Check(rows.Length>=2,"300 second boundary");var total=GameNumber.Zero;
            foreach(var row in rows)
            {
                var values=row.Values;var b=NumberEncoding.Decode((string)values["before"]);var a=NumberEncoding.Decode((string)values["after"]);
                var spent=NumberEncoding.Decode((string)values["spent"]);Check(b.Add(NumberEncoding.Decode((string)values["earned"])).Subtract(spent).Subtract(NumberEncoding.Decode((string)values["discarded"]))==a,"wallet identity");total=total.Add(spent);
                var exact=new[]{((string)values["before"],1),((string)values["earned"],1),((string)values["spent"],-1),((string)values["discarded"],-1),((string)values["after"],-1)}.Select(x=>(Parts:x.Item1.Split('e'),Sign:x.Item2)).ToArray();
                long exponent=exact.Min(x=>long.Parse(x.Parts[1]));System.Numerics.BigInteger sum=0;
                foreach(var term in exact)sum+=term.Sign*System.Numerics.BigInteger.Parse(term.Parts[0])*System.Numerics.BigInteger.Pow(10,checked((int)(long.Parse(term.Parts[1])-exponent)));
                Check(sum.IsZero,"independent exact integer ledger including precision adjustment");
            }
            Check(total==cost&&initial.Subtract(cost)==r.Session.CaptureAtSafePoint().Run.Exp,"oracle exact total");
            Check(r.Good.Events.Where(x=>x.Name=="stat_buy_slice").Sum(x=>(long)x.Values["bought"])==count,"oracle purchases");
            File.WriteAllText(Path.Combine(Output(),"optimization.json"),JsonSerializer.Serialize(new{scenario="20 confirmed stat purchase commands / 340 active seconds",rawPurchaseFacts=20,canonicalStatSlices=r.Good.Events.Count(x=>x.Name=="stat_buy_slice"),walletHeaders=rows.Length,walletFlowRows=r.Good.Events.Count(x=>x.Name=="wallet_flow"),oracleEqual=true,initialWallet=NumberEncoding.Encode(initial),exactCost=NumberEncoding.Encode(cost),finalWallet=NumberEncoding.Encode(r.Session.CaptureAtSafePoint().Run.Exp)},new JsonSerializerOptions{WriteIndented=true}));
            File.WriteAllLines(Path.Combine(Output(),"optimized-example.jsonl"),r.Good.Events.Select(x=>x.Json));
        });
        Test("reset atomic failure and old/new run ordering",()=>
        {
            using var r=new Rig(Session(s=>{s.Account.ResetUnlocked=true;s.Run.HighestResetDepth=50;s.Run.Exp=GameNumber.FromInt64(12345);}));r.Drain();
            var prep=r.Session.ReadResetPreparation(Engine.Balance);r.Manager.ObserveResetPreview(prep);
            var cmd=new ConfirmResetCommand("reset-test",r.Session.ReadView().Revision,prep.RunId,prep.ContextId,Array.Empty<ContentId>(),"next-run",99,Engine.Epoch);
            long emitted=r.Manager.Diagnostics.Emitted;
            try{r.Session.ExecutePersisted(cmd,_=>throw new IOException(),Engine.Balance);}catch(IOException){}
            Check(r.Session.CurrentRunId==prep.RunId&&r.Manager.Diagnostics.Emitted==emitted,"failed reset");
            Applied(r.Session.ExecutePersisted(cmd,_=>{},Engine.Balance));r.Drain();Check(r.Session.TelemetryErrors==0,"reset telemetry exception");
            var all=r.Good.Events;int commit=all.FindIndex(x=>x.Name=="reset_commit"),next=all.FindIndex(commit+1,x=>x.Name=="run_start");
            Check(commit>=0&&next>commit,"order");Check((string)all[commit].Values["run_id"]==prep.RunId&&(string)all[next].Values["run_id"]=="next-run","contexts");
            Check((string)all[commit].Values["exp_discarded"]=="12345e0","discard");
            File.WriteAllLines(Path.Combine(Output(),"reset-example.jsonl"),all.Where(x=>x.Name=="reset_commit"||x.Name=="run_start"||x.Name=="wallet_slice").Select(x=>x.Json));
        });
        Test("long unfinished boss: periodic wall, background, restore same attempt",()=>
        {
            var s=Session(x=>{x.Run.SelectedStageId=Engine.Content.Stages.Values.First(y=>y.IsBossStage).Id;});
            using var r=new Rig(s);Engine.Loop(s,128).Advance(new SimDuration(0));Check(s.TelemetryErrors==0,"boss start");string attempt=r.Manager.CurrentAttemptId;Check(attempt!="none","attempt started");
            r.Clock.Advance(121);r.Manager.Pump();r.Pause();Check(r.Good.Events.Count(x=>x.Name=="wall_slice")>=2,"wall before victory");
            r.Manager.SaveState();using var restored=new Rig(Engine.Restore(s.CaptureAtSafePoint()),r.Store);restored.Drain();
            Check(restored.Manager.CurrentAttemptId==attempt,"same attempt");Check(!r.Good.Events.Any(x=>x.Name=="boss_exit"),"no false defeat");
            File.WriteAllLines(Path.Combine(Output(),"boss-example.jsonl"),r.Good.Events.Where(x=>x.Name.StartsWith("boss_")||x.Name=="wall_slice").Select(x=>x.Json));
        });
        Test("whole-outbox limit and atomic group overflow diagnostics",()=>
        {
            var clock=new FakeClock();var d=new AnalyticsDiagnostics();using var router=new ProviderRouter(clock,d);
            foreach(string id in new[]{"a","b"})router.Register(new RecordingProvider(id),"p","internal",true);
            for(int i=0;i<2000;i++)router.EnqueueGroup(new[]{EventFactory.Create("game_health",Fields("game_health",i))});
            int count=router.Count;Check(count<=2000&&router.Bytes<=2097152,"global bound");
            var group=Enumerable.Range(0,90).Select(i=>EventFactory.Create("build_header",Fields("build_header",3000+i))).ToArray();
            Check(!router.EnqueueGroup(group)&&router.Count==count&&d.DroppedCore>0&&d.CheckpointPending,"atomic rejected group");
        });
        Test("state restore preserves pending recipients and skips reserved IDs",()=>
        {
            var store=new MemoryAnalyticsStore();using var r=new Rig(store:store,bad:true);r.Drain();r.Manager.SaveState();
            long max=r.Good.Events.Select(x=>long.Parse(x.EventId.Split('-').Last())).Max();
            using var next=new Rig(Engine.Restore(r.Session.CaptureAtSafePoint()),store,bad:true);next.Drain();
            Check(next.Good.Events.All(x=>long.Parse(x.EventId.Split('-').Last())>max),"healthy not replayed and sequence not reused");
            var existingSession=Session();using var existing=new AnalyticsManager(new FakeClock(),new MemoryAnalyticsStore(),Engine.Content,Engine.Content.MechanicalHash,"internal",existingSession.ReadTelemetryFrame);var recording=new RecordingProvider("existing");existing.Router.Register(recording,existingSession.CurrentProfileId,"internal",true);existing.Start(existingSession.ReadTelemetryFrame(),false);for(int i=0;i<100;i++)existing.Router.Pump(4,1000);
            Check(!recording.Events.Any(x=>x.Name=="run_start")&&recording.Events.Any(x=>x.Name=="build_header"&&(string)x.Values["reason"]=="visit_start_recovery_after_missing_context"),"observing an existing run does not invent its historical start");
        });
        Test("corrupt telemetry and sequence reservation failure do not block game",()=>
        {
            using var r=new Rig(store:new MemoryAnalyticsStore{Data=new byte[]{1,2,3}});Check(r.Manager.Diagnostics.StoreErrors>0,"corruption diagnosed");
            using var stopped=new Rig(Session(x=>x.Run.Exp=GameNumber.FromInt64(10000)),new MemoryAnalyticsStore{FailWrites=true});
            Applied(stopped.Session.Execute(Buy(stopped.Session,"still-play"),purchaseBalance:Engine.Balance));Check(stopped.Good.Events.Count==0&&stopped.Manager.Diagnostics.StoreErrors>0,"issuance stopped");
        });
        Test("consent revoke clears pending, profile isolation and delayed generation token",()=>
        {
            var clock=new FakeClock();var d=new AnalyticsDiagnostics();var token=new TokenProvider();var router=new ProviderRouter(clock,d);router.Register(token,"p","internal",true);
            Check(token.Context.IsCurrent,"current init");bool callback=false;Check(token.Context.TryPost(()=>callback=true),"queued main-thread callback");router.Dispose();router.Pump();Check(!token.Context.IsCurrent&&!callback&&!token.Context.TryPost(()=>callback=true),"late callback ignored");
            using var r=new Rig();r.Manager.SetProviderConsent("good",false);Check(r.Manager.Router.Count==0&&r.Store.Data==null,"revoke clears");
            bool blocked=false;try{using var guard=new ProviderRouter(clock,d);guard.Register(new TokenProvider{Production=true},"bot","internal",true);}catch(ArgumentException){blocked=true;}Check(blocked,"internal excluded from production destination");
            using var other=new Rig(Session(profile:"other-profile"),r.Store);other.Drain();Check(other.Good.Events.All(x=>(string)x.Values["profile_id"]==AnalyticsManager.StableId("other-profile")),"profile isolation");
        });
        Test("local JSONL is once before provider retry, export checksum and separate limit",()=>
        {
            string dir=Path.Combine(Output(),"archive-"+Guid.NewGuid().ToString("N"));var s=Session();var c=new FakeClock();
            using var archive=new IBM.Infrastructure.JsonlAnalyticsArchive(dir,true);using var m=new AnalyticsManager(c,new MemoryAnalyticsStore(),Engine.Content,Engine.Content.MechanicalHash,"internal",s.ReadTelemetryFrame,archive);
            m.Router.Register(new RecordingProvider("throw"){Submit=_=>throw new IOException()},s.CurrentProfileId,"internal",true);m.Start(s.ReadTelemetryFrame());
            for(int i=0;i<10;i++){c.Advance(2);m.Pump();}string export=m.Export(Path.Combine(dir,"export"));
            var rows=File.ReadAllLines(Path.Combine(export,"events.jsonl"));Check(rows.Length==m.Diagnostics.Emitted,"retry not archived twice");
            using var manifest=JsonDocument.Parse(File.ReadAllText(Path.Combine(export,"manifest.json")));Check(!manifest.RootElement.GetProperty("firebase_connected").GetBoolean(),"no firebase");
            string cap=Path.Combine(Output(),"cap-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(cap);using(var f=File.Create(Path.Combine(cap,"events.jsonl")))f.SetLength(IBM.Infrastructure.JsonlAnalyticsArchive.MaximumBytes);
            using var full=new IBM.Infrastructure.JsonlAnalyticsArchive(cap,true);bool rejected=false;try{full.Append(EventFactory.Create("profile_start",Fields("profile_start")));}catch(IOException){rejected=true;}
            Check(rejected&&full.Full,"archive stops, no overwrite");
        });
        Test("determinism: NullObserver, normal and throwing provider",()=>
        {
            string Replay(int mode)
            {
                var s=Session();using var r=mode==0?null:new Rig(s,bad:mode==2);var loop=Engine.Loop(s,128);
                for(int i=0;i<160;i++)
                {
                    var st=s.CaptureAtSafePoint();
                    if(st.Run.PendingPowerOffer.Count>0)Applied(s.Execute(new ChoosePowerCommand("choose-"+i,st.Revision,st.Run.PendingPowerOffer[0]),Engine.Transition(),Engine.Balance,Engine.Transition()));
                    if(i%20==0)
                    {
                        var quote=s.ReadHeroHud(Engine.Balance,1).Purchases.FirstOrDefault(x=>x.Affordable);
                        if(quote.Affordable)s.Execute(Buy(s,"stat-"+i,quote.Stat),Engine.Transition(),Engine.Balance,Engine.Transition());
                    }
                    loop.Advance(SimDuration.FromSeconds(.25));r?.Clock.Advance(.25);r?.Manager.Pump();
                }
                if(r!=null){r.Pause();Check(s.TelemetryErrors==0&&r.Manager.Diagnostics.Invalid==0,"replay telemetry");
                    File.WriteAllLines(Path.Combine(Output(),"choice-example-"+mode+".jsonl"),r.Good.Events.Where(x=>x.Name.StartsWith("power_")).Select(x=>x.Json));}
                return Digest(s);
            }
            string baseline=Replay(0);Check(baseline==Replay(1)&&baseline==Replay(2),"game state and all RNG streams identical");
        });
        Additional();
        NovemberAudit();
        TutorialAudit();
        File.WriteAllText(Path.Combine(Output(),"event-coverage.json"),JsonSerializer.Serialize(EventSchema.All.Select(e=>new{name=e.Name,priority=e.Diagnostic?"P1":"P0",observed=ObservedEvents.Contains(e.Name)}),new JsonSerializerOptions{WriteIndented=true}));
        File.WriteAllText(Path.Combine(Output(),"results.json"),JsonSerializer.Serialize(new{runner=".NET 9 production Domain/Application/Analytics; no Play Mode",passed,failed,results=Results},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"RESULT {passed} passed, {failed} failed");return failed==0?0:1;
    }
    static string Output(){string path=Path.Combine(Root,"Tools/AnalyticsHarness/artifacts");Directory.CreateDirectory(path);return path;}
    static ItemInstanceState Item()
    {
        var roll=Engine.Content.RewardProfiles.Values.SelectMany(x=>x.Rolls).First(x=>x.Procedural);
        var id=Engine.Content.Items.Values.First(x=>x.Slot=="Weapon"&&x.EffectIds.Count==0).Id;
        return new ProceduralGearGenerator(Engine.Content,Engine.Balance).Generate(id,roll,new Pcg32(123,9));
    }
    static void Additional()
    {
        Test("checkpoint completeness, unchanged reuse, temporary stacks excluded",()=>
        {
            using var r=new Rig();r.Drain();var header=r.Good.Events.Single(x=>x.Name=="build_header");string id=(string)header.Values["build_id"];
            foreach(var field in new[]{("primary_rows","build_primary"),("derived_rows","build_derived"),("gear_count","build_gear"),("meta_rows","build_meta"),("affix_rows","build_affix")})
                Check((long)header.Values[field.Item1]==r.Good.Events.Count(x=>x.Name==field.Item2&&(string)x.Values["build_id"]==id),"complete "+field.Item2);
            int before=r.Good.Events.Count(x=>x.Name=="build_header");r.Manager.SetPaused(true);r.Manager.SetPaused(false);r.Drain();Check(before==r.Good.Events.Count(x=>x.Name=="build_header"),"no checkpoint on ordinary visit");
            var state=r.Session.CaptureAtSafePoint();state.Combat.Effects.Add(new EffectInstanceState{InstanceId=1,DefinitionId=new ContentId("P013.str"),Stacks=20,ExpiresAt=new SimTime(5000000)});
            var a=r.Session.ReadTelemetryFrame();var b=new IBM.Application.Telemetry.TelemetryFrame(state,Engine.Content,true);
            Check(a.Primary.Select(x=>x.Value).SequenceEqual(b.Primary.Select(x=>x.Value)),"permanent snapshot excludes combat stacks");
        });
        Test("gear equip and immediate replacement preserve descriptors and affixes",()=>
        {
            var one=Item();one.InstanceId=1;var two=Item();two.InstanceId=2;two.ItemLevel++;
            using var r=new Rig(Session(s=>{s.Run.Inventory.Add(one);s.Run.Inventory.Add(two);s.Run.PendingEquipment.Add(2);s.Run.PendingEquipment.Add(1);s.Run.NextItemSequence=3;}));r.Drain();int headers=r.Good.Events.Count(x=>x.Name=="build_header");
            Applied(r.Session.Execute(new ResolveEquipmentCommand("equip-2",r.Session.ReadView().Revision,r.Session.CurrentRunId,2,false)));
            Applied(r.Session.Execute(new ResolveEquipmentCommand("equip-1",r.Session.ReadView().Revision,r.Session.CurrentRunId,1,false)));r.Pause();
            Check(r.Manager.Diagnostics.Invalid==0,"valid gear facts");Check(r.Good.Events.Count(x=>x.Name=="gear_decision")==2,"both decisions retained");
            Check(r.Good.Events.Count(x=>x.Name=="build_header")==headers,"no full checkpoint on equip");
            Check(r.Good.Events.Count(x=>x.Name=="build_affix")>=one.AffixIds.Length+two.AffixIds.Length,"affix delta rows");
            var decisions=r.Good.Events.Where(x=>x.Name=="gear_decision").ToArray();Check((string)decisions[1].Values["replaced_token"]==(string)decisions[0].Values["item_token"],"short-lived gear linked");
        });
        Test("real clear earns collection; Claim All and reload do not duplicate grants",()=>
        {
            var s=Session(x=>x.Account.CollectionCounters[new ContentId("G1")]=14);
            var prepared=new CatalogEncounterFactory(Engine.Content,Engine.Balance,Engine.Integer("gameplay.priority.attack"),Engine.Integer("gameplay.priority.boss")).Prepare(s.CaptureAtSafePoint());
            s.BeginEncounter(prepared.Combat);var setup=s.CaptureAtSafePoint();setup.Combat.Active=false;foreach(var actor in setup.Combat.Actors)if(!actor.IsHero){actor.Hp=GameNumber.Zero;actor.Life=ActorLifeState.Dead;}
            using var r=new Rig(Engine.Restore(setup));r.Session.ResolveEncounterClear(new FixedReward(Item()));
            Check(r.Session.TelemetryErrors==0,"clear source");r.Drain();Check(r.Good.Events.Any(x=>x.Name=="collection_earned"&&(string)x.Values["collection_id"]=="G1"),"earned distinct");
            var command=new ClaimCollectionCommand("claim-all",r.Session.ReadView().Revision);Applied(r.Session.ExecutePersisted(command,_=>{},Engine.Balance,Engine.Transition(),Engine.Transition()));
            r.Pause();int count=r.Good.Events.Count(x=>x.Name=="collection_claim");Check(count>0,"claim all emits actual tiers");
            Check(r.Session.Execute(command,purchaseBalance:Engine.Balance).Status==CommandStatus.AlreadyApplied,"claim duplicate");
            r.Manager.SaveState();using var next=new Rig(Engine.Restore(r.Session.CaptureAtSafePoint()),r.Store);next.Drain();Check(!next.Good.Events.Any(x=>x.Name=="collection_claim"||x.Name=="collection_earned"),"no historical replay");
        });
        Test("offline offer never grants; failed claim and one successful claim",()=>
        {
            var s=Session(x=>{x.Run.CompletedStages.Add(Engine.Content.StartingStageId);x.Run.CompletedStageOrder.Add(Engine.Content.StartingStageId);});
            using var r=new Rig(s);s.MarkOfflineDeparture(Engine.Epoch);var before=s.CaptureAtSafePoint().Run.Exp;
            s.SettleOfflineReturn(Engine.Epoch.AddMinutes(10),Engine.Balance,Engine.Rewards);var ads=s.ReadAdvertisements();
            Check(s.CaptureAtSafePoint().Run.Exp==before&&ads.Offer!=null,"offer only");
            var command=new ClaimOfflineRewardCommand("offline-once",s.ReadView().Revision,ads.Offer.Sequence);
            try{s.ExecutePersisted(command,_=>throw new IOException(),Engine.Balance);}catch(IOException){}
            r.Drain();Check(!r.Good.Events.Any(x=>x.Name=="offline_claim"),"rollback no claim");
            Applied(s.ExecutePersisted(command,_=>{},Engine.Balance));r.Pause();Check(r.Manager.Diagnostics.Invalid==0,"offline ledger valid");
            Check(r.Good.Events.Count(x=>x.Name=="offline_offer")==1&&r.Good.Events.Count(x=>x.Name=="offline_claim")==1,"one offer one claim");
            Check((string)r.Good.Events.Single(x=>x.Name=="offline_claim").Values["exp_granted"]==NumberEncoding.Encode(ads.Offer.Exp),"claim amount is quote, excludes auto-sale");
        });
        Test("reset upgrade and shop purchase exact receipts with failure rollback",()=>
        {
            using var r=new Rig(Session(x=>{x.Account.CompletedRunCount=1;x.Account.ResetPoints=GameNumber.FromInt64(100000);x.Account.Rewards.Balance=1000;}));
            var reset=new PurchaseResetUpgradeCommand("reset-buy",r.Session.ReadView().Revision,r.Session.CurrentRunId,"exp",1,0);
            Applied(r.Session.ExecutePersisted(reset,_=>{},Engine.Balance));var quote=r.Session.QuoteShop("str");
            var shop=new PurchaseShopCommand("shop-buy",r.Session.ReadView().Revision,quote);Applied(r.Session.ExecutePersisted(shop,_=>{},Engine.Balance));r.Pause();
            Check(r.Manager.Diagnostics.Invalid==0,"valid receipts");Check((string)r.Good.Events.Single(x=>x.Name=="reset_purchase").Values["cost"]=="1e1","exact reset cost");
            Check((long)r.Good.Events.Single(x=>x.Name=="shop_purchase").Values["cost"]==quote.Price,"exact shop cost");
        });
        Test("boss damage categories, phase rows and transient down/revive in one batch",()=>
        {
            var s=Session(x=>x.Run.SelectedStageId=Engine.Content.Stages.Values.First(y=>y.IsBossStage).Id);using var r=new Rig(s);Engine.Loop(s,128).Advance(new SimDuration(0));r.Drain();
            var before=s.CaptureAtSafePoint();var after=before.Copy();after.Combat.Time=new SimTime(10000000);var enemy=after.Combat.Actors.First(x=>!x.IsHero);var start=enemy.Hp;enemy.Hp=enemy.Hp.Subtract(GameNumber.FromInt64(9));
            string phase=before.Combat.Boss.PhaseId.Value;after.Combat.Boss.PhaseId=new ContentId(phase+".next");
            var result=new CombatTimelineResult(after.Combat,after.Random,default,Array.Empty<CombatAttackRecord>(),Array.Empty<ReactiveDamageRecord>(),Array.Empty<HitTakenAction>(),new[]{new CombatVitalFact(enemy.InstanceId,GameNumber.FromInt64(3),false,false,CombatEventOrigin.DirectAttack,phase),new CombatVitalFact(enemy.InstanceId,GameNumber.FromInt64(2),false,false,CombatEventOrigin.Periodic,phase),new CombatVitalFact(enemy.InstanceId,GameNumber.FromInt64(4),false,false,CombatEventOrigin.Reactive,phase)})
                {LifeFacts=new[]{new CombatLifeFact(true,2000000,GameNumber.Zero,GameNumber.FromInt64(10),4),new CombatLifeFact(false,6000000,GameNumber.FromInt64(10),GameNumber.FromInt64(10))}};
            var batch=new IBM.Application.Telemetry.GameFactBatch(IBM.Application.Telemetry.GameFactKind.CombatStep,"synthetic-confirmed-step",new(before,Engine.Content,false),new(after,Engine.Content,false),null,new(result,start),null,Array.Empty<string>(),before.Account.Advertisements,after.Account.Advertisements);
            r.Clock.Advance(10);r.Manager.OnCommitted(in batch);r.Pause();
            Check(r.Good.Events.Count(x=>x.Name=="hero_down")==1&&r.Good.Events.Count(x=>x.Name=="hero_revive")==1,"transient life facts");
            var damage=r.Good.Events.Last(x=>x.Name=="boss_damage");var v=damage.Values;
            Check((string)v["direct_loss"]=="3e0"&&(string)v["dot_loss"]=="2e0"&&(string)v["reactive_loss"]=="4e0","exclusive categories");
            Check(NumberEncoding.Decode((string)v["enemy_hp_start"]).Subtract(GameNumber.FromInt64(9))==NumberEncoding.Decode((string)v["enemy_hp_end"]),"HP conservation");
            Check(Math.Abs(r.Good.Events.Where(x=>x.Name=="activity_slice").Sum(x=>(double)x.Values["downed_s"])-4)<1e-6,"activity split within step");
            using var win=new Rig(Session(x=>x.Run.SelectedStageId=Engine.Content.Stages.Values.First(y=>y.IsBossStage).Id));
            var preparedWin=new CatalogEncounterFactory(Engine.Content,Engine.Balance,Engine.Integer("gameplay.priority.attack"),Engine.Integer("gameplay.priority.boss")).Prepare(win.Session.CaptureAtSafePoint());
            foreach(var target in preparedWin.Combat.Actors)if(!target.IsHero)target.PoisonUntil=preparedWin.Combat.Time.Add(SimDuration.FromSeconds(20));win.Session.BeginEncounter(preparedWin.Combat);
            var started=win.Session.CaptureAtSafePoint();var boss=started.Combat.Actors.First(x=>!x.IsHero);var behavior=Engine.Content.Enemies[boss.DefinitionId].BehaviorId;
            win.Clock.Advance(20);var won=win.Session.AdvanceCombat(started.Combat.Time.Add(SimDuration.FromSeconds(20)),128,new WinningStats(),new NearestCombatTargetPolicy(),Engine.Balance,Engine.Integer("gameplay.priority.attack"),Engine.Integer("gameplay.priority.revive"),HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,new BossCycleController(Engine.Content.BossCycles[behavior],boss.InstanceId,Engine.Integer("gameplay.priority.boss")),effects:new EffectLifetimeController(Engine.Content,Engine.Integer("gameplay.priority.effect_expiry")),attackModifiers:new CatalogAttackModifierPolicy(Engine.Content,started.Run));
            Check(!won.Combat.Active,"actual simulation wins fixture");var pendingClear=win.Session.CaptureAtSafePoint();win.Session.ResolveEncounterClear(Engine.Rewards);win.Pause();
            Check(win.Manager.Diagnostics.Invalid==0&&win.Good.Events.Count(x=>x.Name=="boss_exit"&&(string)x.Values["result"]=="win")==1,"real clear publishes one boss win");
            Check(win.Good.Events.Any(x=>x.Name=="build_header"&&(string)x.Values["reason"]=="boss_win_if_changed"),"progress EXP layer changes checkpoint fingerprint");
            Check(win.Good.Events.Where(x=>x.Name=="boss_damage").Any(x=>NumberEncoding.Decode((string)x.Values["dot_loss"]).CompareTo(GameNumber.Zero)>0),"actual continuous poison loss is recorded");
            File.WriteAllLines(Path.Combine(Output(),"boss-win-example.jsonl"),win.Good.Events.Where(x=>x.Name.StartsWith("boss_")||x.Name=="wall_slice").Select(x=>x.Json));
            using var missing=new Rig(Engine.Restore(pendingClear),newProfile:false);missing.Session.ResolveEncounterClear(Engine.Rewards);missing.Pause();
            var recovered=missing.Good.Events.Single(x=>x.Name=="boss_exit");Check((string)recovered.Values["result"]=="win"&&(double)recovered.Values["elapsed_s"]==-1d&&missing.Manager.Diagnostics.IncompleteWindows>0,"recovered confirmed win does not invent a missing attempt history");
        });
        Test("file generation corruption fallback cannot reuse sequence reservation",()=>
        {
            string path=Path.Combine(Output(),"state-"+Guid.NewGuid().ToString("N"));var store=new IBM.Infrastructure.FileAnalyticsStateStore(path);
            long first=store.ReserveSequence("install",0,256);store.Write(new byte[]{1});long second=store.ReserveSequence("install",first,256);store.Write(new byte[]{2});
            File.WriteAllText(Path.Combine(path,"telemetry.state"),"broken");Check(store.Read().SequenceEqual(new byte[]{1}),"previous generation");
            Check(store.ReserveSequence("install",first,256)>second,"reservation survives generation fallback");
        });
        Test("diagnostic ports: tutorial, P1 opt-in, bounded repeated symptoms",()=>
        {
            using var r=new Rig(Session(s=>s.Account.Tutorial=TutorialProgress.Enabled));r.Manager.ObserveTutorialCard("stats");r.Manager.ObserveView("Powers","Hero","navigation");r.Drain();Check(r.Good.Events.Any(x=>x.Name=="tutorial_step")&&!r.Good.Events.Any(x=>x.Name=="ui_view"),"P0/P1 policy");
            r.Manager.DiagnosticsEnabled=true;for(int i=0;i<20;i++){r.Manager.ObserveGameHealth("stuck","scheduler","ok");r.Manager.ObserveRejected("Buy","InsufficientExp","hero");}
            r.Manager.ObserveView("Powers","Hero","navigation");r.Pause();
            Check(r.Good.Events.Count(x=>x.Name=="game_health")==2,"first and aggregate");Check((long)r.Good.Events.Single(x=>x.Name=="action_rejected").Values["count"]==20,"rejections aggregated");
            Check(r.Good.Events.Any(x=>x.Name=="visit_end")&&r.Good.Events.Any(x=>x.Name=="ui_view"),"diagnostic opt-in");
        });
        Test("telemetry health reports local, ready and disabled Firebase states", () =>
        {
            using var rig = new Rig();
            ReportHealth();
            Check(LastSdkState() == "local_only", "no Firebase recipient");
            rig.Manager.Router.Register(new RecordingProvider("firebase"), rig.Session.CurrentProfileId, "internal", true);
            ReportHealth();
            Check(LastSdkState() == "ready", "ready Firebase recipient");
            rig.Manager.SetProviderConsent("firebase", false);
            ReportHealth();
            Check(LastSdkState() == "disabled", "disabled Firebase recipient");

            void ReportHealth()
            {
                rig.Manager.SetPaused(false);
                rig.Manager.SetPaused(true);
                rig.Drain();
            }

            string LastSdkState() => (string)rig.Good.Events.Last(x => x.Name == "telemetry_health").Values["sdk_state"];
        });
        Test("checkpoint group recovers after queue pressure with new build identity",()=>
        {
            using var r=new Rig();r.Drain();string original=r.Manager.CurrentBuildId;r.Manager.Diagnostics.CheckpointPending=true;
            r.Manager.Pump();r.Drain();Check(!r.Manager.Diagnostics.CheckpointPending&&r.Manager.CurrentBuildId!=original,"new recovery group");
            var last=r.Good.Events.Last(x=>x.Name=="build_header");Check((string)last.Values["build_id"]==r.Manager.CurrentBuildId,"recovery header");
        });
        Test("schema-valid generated stream and duplicate fact after restoration",()=>
        {
            using var r=new Rig(Session(x=>x.Run.Exp=GameNumber.FromInt64(100000)));var c=Buy(r.Session,"known-op");Applied(r.Session.Execute(c,purchaseBalance:Engine.Balance));r.Pause();
            foreach(var e in r.Good.Events)Check(EventFactory.Create(e.Name,e.Values.ToDictionary(x=>x.Key,x=>x.Value)).Json==e.Json,"canonical roundtrip");
            using var next=new Rig(Engine.Restore(r.Session.CaptureAtSafePoint()),r.Store);Check(next.Session.Execute(c,purchaseBalance:Engine.Balance).Status==CommandStatus.AlreadyApplied,"persisted game operation identity");
        });
        Test("serialized outbox including metadata and Unicode stays within global byte bound",()=>
        {
            var d=new AnalyticsDiagnostics();using var router=new ProviderRouter(new FakeClock(),d);router.Register(new RecordingProvider("one"),"p","internal",true);router.Register(new RecordingProvider("two"),"p","internal",true);
            for(int i=0;i<2000;i++)
            {
                var values=Fields("game_health",i);foreach(var key in values.Keys.ToArray())if(values[key] is string&&key!="event_id")values[key]=new string('Я',100);
                var e=EventFactory.Create("game_health",values);Check(e.Utf8Bytes==System.Text.Encoding.UTF8.GetByteCount(e.Json),"exact canonical UTF8 count");
                if(!router.EnqueueGroup(new[]{e}))break;
            }
            var records=router.Capture().Select(StoredEvent.Capture).ToList();using var stream=new MemoryStream();new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(List<StoredEvent>)).WriteObject(stream,records);
            Check(stream.Length<=router.Bytes&&router.Bytes<=2097152,"typed wire payload + recipient metadata counted");
        });
        Test("background state receives a detached aggregate snapshot",()=>
        {
            var s=Session(x=>x.Run.Exp=GameNumber.FromInt64(10000));var store=new HoldingStore();using var m=new AnalyticsManager(new FakeClock(),store,Engine.Content,Engine.Content.MechanicalHash,"internal",s.ReadTelemetryFrame);m.Router.Register(new RecordingProvider("hold"),s.CurrentProfileId,"internal",true);m.Start(s.ReadTelemetryFrame());using var bridge=new GameTelemetryBridge(s,m);
            Applied(s.Execute(Buy(s,"held-first"),purchaseBalance:Engine.Balance));m.SaveState();var frozen=store.Snapshot;
            Applied(s.Execute(Buy(s,"held-second"),purchaseBalance:Engine.Balance));Check(frozen.Stats.Values.Single().End==1,"worker cannot see subsequent live mutation");
        });
        Test("bounded synthetic hour records honest local resource measurements",()=>
        {
            using var r=new Rig();int peakBytes=r.Manager.Router.Bytes;r.Drain();var times=new List<double>();long allocated=GC.GetAllocatedBytesForCurrentThread();long heap=GC.GetTotalMemory(false);
            for(int i=0;i<3600;i++)
            {
                r.Clock.Advance(1);long start=System.Diagnostics.Stopwatch.GetTimestamp();r.Manager.Pump();times.Add(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);peakBytes=Math.Max(peakBytes,r.Manager.Router.Bytes);r.Drain();
            }
            allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;r.Pause();times.Sort();double Q(double p)=>times[Math.Min(times.Count-1,(int)(times.Count*p))];
            File.WriteAllText(Path.Combine(Output(),"synthetic-metrics.json"),JsonSerializer.Serialize(new{scope=".NET 9, FakeClock, MemoryStore, no game simulation; NOT Android/Editor frame acceptance",activeSeconds=3600,events=r.Good.Events.Count,payloadBytes=r.Good.Events.Sum(x=>x.Utf8Bytes),peakSerializedOutboxBytes=peakBytes,pumpP50ms=Q(.5),pumpP95ms=Q(.95),pumpP99ms=Q(.99),mainThreadAllocatedBytes=allocated,managedHeapChangeBytes=GC.GetTotalMemory(false)-heap,networkBytes=0,androidPerformanceVerified=false,eventsPerHourPopulationPercentilesVerified=false,maximumRealEventsPerDayVerified=false},new JsonSerializerOptions{WriteIndented=true}));
            Check(r.Manager.Diagnostics.Invalid==0&&r.Manager.Diagnostics.DroppedCore==0,"synthetic workload complete");
        });
        Test("manifest frequency: ten-depth milestones and once-per-visit UI",()=>
        {
            using var r=new Rig();var before=r.Session.CaptureAtSafePoint();before.Run.HighestResetDepth=9;var after=before.Copy();after.Run.HighestResetDepth=21;
            var batch=new IBM.Application.Telemetry.GameFactBatch(IBM.Application.Telemetry.GameFactKind.EncounterClear,"milestone-boundary",new(before,Engine.Content,true),new(after,Engine.Content,true),null,default,null,Array.Empty<string>(),before.Account.Advertisements,after.Account.Advertisements);
            r.Manager.OnCommitted(in batch);r.Manager.DiagnosticsEnabled=true;r.Manager.ObserveView("Hero","Powers","navigation");r.Manager.ObserveView("Powers","Hero","navigation");r.Manager.ObserveView("Hero","Powers","navigation");r.Drain();
            Check(r.Good.Events.Where(x=>x.Name=="progress_milestone"&&(string)x.Values["kind"]=="depth").Select(x=>(long)x.Values["depth"]).SequenceEqual(new long[]{10,20}),"only crossed D10 thresholds");
            Check(r.Good.Events.Count(x=>x.Name=="ui_view")==2,"first screen view per visit");
            using var steps=new Rig();var loop=Engine.Loop(steps.Session,128);loop.Advance(new SimDuration(0));loop.Advance(new SimDuration(0));steps.Manager.SaveState();
            Check(TelemetryStateCodec.Decode(steps.Store.Data).RecentOperations.Count==steps.Oracle.RawCommittedBatches,"distinct steps at identical simulation time/revision are not deduplicated");
        });
    }
    sealed class FixedReward:IEncounterRewardPolicy
    {
        readonly ItemInstanceState item;public FixedReward(ItemInstanceState item){this.item=item;}
        public EncounterRewardPlan Resolve(EncounterDefinition e,GameState state,IRandomStream random)=>new(GameNumber.FromInt64(10),new[]{item});
    }
    sealed class HoldingStore:IAnalyticsStateStore,IAnalyticsBackgroundStore
    {
        readonly MemoryAnalyticsStore inner=new();public TelemetryState Snapshot;public long FailureCount=>0;
        public byte[] Read()=>inner.Read();public void Write(byte[] bytes)=>inner.Write(bytes);public void Delete()=>inner.Delete();
        public long ReserveSequence(string installation,long minimum,int count)=>inner.ReserveSequence(installation,minimum,count);
        public void Schedule(TelemetryState state){Snapshot=state;}public void FlushPending(){if(Snapshot!=null)Write(TelemetryStateCodec.Encode(Snapshot));}
    }
    sealed class WinningStats:ICombatStatsProvider
    {
        public DerivedStats Resolve(ActorState actor)=>new(actor.IsHero?GameNumber.Create(1,30):GameNumber.Zero,actor.IsHero?GameNumber.Create(1,30):GameNumber.Zero,actor.MaxHp,GameNumber.One,GameNumber.Create(1,30),GameNumber.One,GameNumber.One,actor.IsHero?100:1);
    }
    sealed class CountingObserver:IBM.Application.Telemetry.IGameTelemetryObserver
    {public int Count;public void OnCommitted(in IBM.Application.Telemetry.GameFactBatch batch){Count++;}}
    sealed class TokenProvider:IAnalyticsProvider
    {
        public ProviderContext Context;public bool Production;public string ProviderId=>"token";public ProviderCapabilities Capabilities=>new(25,100,Production);public ProviderState State=>ProviderState.Ready;
        public void Initialize(in ProviderContext context){Context=context;}public SubmitResult TrySubmit(AnalyticsEnvelope e)=>SubmitResult.AcceptedBySdk;
        public void SetCollectionEnabled(bool b){}public void Shutdown(){}
    }
}
