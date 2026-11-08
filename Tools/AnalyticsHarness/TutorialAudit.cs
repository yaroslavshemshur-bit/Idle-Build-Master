using IBM.Analytics;
using IBM.Application;
using IBM.Domain;

static partial class Harness
{
    static AnalyticsEnvelope[] TutorialRows(Rig rig,string step,string phase)
        => rig.Good.Events.Where(e=>e.Name=="tutorial_step"&&Equals(e.Values["step_id"],step)&&Equals(e.Values["phase"],phase)).ToArray();

    static void TutorialAudit()
    {
        Test("tutorial measures active time and links first-visit interruption to a committed purchase",()=>
        {
            var session=Session(s=>{s.Account.Tutorial=TutorialProgress.Enabled;s.Run.Exp=GameNumber.FromInt64(1_000_000);});
            var store=new MemoryAnalyticsStore();
            using(var first=new Rig(session,store))
            {
                first.Clock.Advance(4);first.Manager.ObserveTutorialCard("stats");
                first.Clock.Advance(5);first.Manager.ObserveTutorialCard("stats");first.Pause();
                var shown=TutorialRows(first,"stats","shown").Single();
                var stopped=TutorialRows(first,"stats","visit_end").Single();
                Check(Equals(shown.Values["visit_id"],stopped.Values["visit_id"])&&(double)stopped.Values["elapsed_s"]==5,"one shown card and its early visit exit");
                first.Manager.SaveState();
            }
            using var next=new Rig(Engine.Restore(session.CaptureAtSafePoint()),store,newProfile:false);
            next.Manager.ObserveTutorialCard("stats");next.Clock.Advance(2);
            var purchase=Buy(next.Session,"first-guided-buy");
            try{next.Session.ExecutePersisted(purchase,_=>throw new IOException("rollback"),Engine.Balance);}
            catch(IOException){}
            next.Drain();Check(TutorialRows(next,"stats","completed").Length==0,"persistence rollback did not complete the step");
            Applied(next.Session.ExecutePersisted(purchase,_=>{},Engine.Balance));
            Check(next.Session.Execute(purchase,purchaseBalance:Engine.Balance).Status==CommandStatus.AlreadyApplied,"duplicate command");
            next.Pause();
            var resumed=TutorialRows(next,"stats","resumed").Single();
            var completed=TutorialRows(next,"stats","completed").Single();
            Check(TutorialRows(next,"stats","shown").Length==0&&TutorialRows(next,"stats","visit_end").Length==0,"no duplicate exposure or unfinished card after success");
            Check(Equals(resumed.Values["visit_id"],completed.Values["visit_id"])&&(double)completed.Values["elapsed_s"]==7&&Equals(completed.Values["action"],"buy_stat"),"time excludes background and survives restore");
        });
        Test("guided travel and restarting AUTO are separate confirmed milestones",()=>
        {
            var first=Engine.Content.StartingStageId;
            using var rig=new Rig(Session(s=>{
                s.Account.Tutorial=TutorialProgress.Enabled;
                s.Run.SelectedStageId=new ContentId("location-01.stage-02");
                s.Run.CompletedStages.Add(first);s.Run.CompletedStageOrder.Add(first);
            }));
            rig.Manager.ObserveTutorialCard("farm");
            rig.Clock.Advance(2);rig.Manager.ObserveTutorialCard("farm.stage");
            rig.Clock.Advance(2);rig.Manager.ObserveTutorialCard("farm.confirm");
            var world=rig.Session.ReadWorldScreen();
            Applied(rig.Session.Execute(new FarmStageCommand("tutorial-farm",rig.Session.ReadView().Revision,
                world.RunId,world.CurrentStageId,first,tutorial:true),purchaseBalance:Engine.Balance));
            rig.Manager.ObserveTutorialCard("farm.auto");rig.Clock.Advance(3);
            Applied(rig.Session.Execute(new SetAutoPushCommand("tutorial-auto",rig.Session.ReadView().Revision,true),purchaseBalance:Engine.Balance));
            rig.Pause();
            var farm=TutorialRows(rig,"farm.confirm","completed").Single();
            var auto=TutorialRows(rig,"farm","completed").Single();
            Check(Equals(farm.Values["action"],"start_farm")&&(double)farm.Values["elapsed_s"]==4,"confirmed manual farm");
            Check(Equals(auto.Values["action"],"enable_auto")&&(double)auto.Values["elapsed_s"]==7,"confirmed return to AUTO");
        });
        Test("first normal power offer distinguishes generation, panel exposure and confirmed choice",()=>
        {
            var milestone=new ContentId("location-01.normal-choice");
            using var rig=new Rig(Session(s=>{
                s.Account.Tutorial=TutorialProgress.Enabled|TutorialProgress.Power;
                s.Run.TriggeredMilestones.Add(milestone);s.Run.PendingPowerChoiceMilestones.Add(milestone);
            }));
            var offer=rig.Session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(Engine.Content,Engine.Balance));
            Check(offer.Generated,"real first normal offer");
            rig.Clock.Advance(3);rig.Manager.ObserveEarlyPowerChoiceOpened("stale");
            rig.Drain();Check(TutorialRows(rig,"power.normal_first","opened").Length==0,"a notification or stale panel is not an exposure");
            var id=rig.Session.ReadTelemetryFrame().OfferId;
            rig.Manager.ObserveEarlyPowerChoiceOpened(id);rig.Manager.ObserveEarlyPowerChoiceOpened(id);
            rig.Clock.Advance(2);
            Applied(rig.Session.Execute(new ChoosePowerCommand("normal-power",rig.Session.ReadView().Revision,offer.Options[0]),purchaseBalance:Engine.Balance));
            rig.Pause();
            var open=TutorialRows(rig,"power.normal_first","opened").Single();
            var generated=rig.Good.Events.Single(e=>e.Name=="power_offer");
            var picked=rig.Good.Events.Single(e=>e.Name=="power_choice");
            Check((double)open.Values["elapsed_s"]==3&&Equals(generated.Values["offer_id"],picked.Values["offer_id"]),"offer wait and existing choice link");
            Check(TutorialRows(rig,"power","completed").Length==0,"normal choice does not replay starter tutorial");
        });
        Test("tutorial distinguishes leaving reset preview, committing reset and acknowledging RP guide",()=>
        {
            GameSession Ready()=>Session(s=>{s.Account.Tutorial=TutorialProgress.Enabled;s.Account.ResetUnlocked=true;s.Run.HighestResetDepth=50;});
            using(var back=new Rig(Ready()))
            {
                back.Manager.ObserveTutorialCard("reset.preview");
                Applied(back.Session.Execute(new AcknowledgeTutorialCommand("back",back.Session.ReadView().Revision,TutorialProgress.Reset)));
                back.Pause();
                Check(Equals(TutorialRows(back,"reset","completed").Single().Values["action"],"back_from_preview")&&
                    back.Good.Events.All(e=>e.Name!="reset_commit"),"back is a tutorial outcome, without reset");
            }
            using var reset=new Rig(Ready());
            reset.Manager.ObserveTutorialCard("reset.preview");
            var prep=reset.Session.ReadResetPreparation(Engine.Balance);
            Applied(reset.Session.ExecutePersisted(new ConfirmResetCommand("tutorial-reset",reset.Session.ReadView().Revision,
                prep.RunId,prep.ContextId,Array.Empty<ContentId>(),"tutorial-next-run",99,Bots.Engine.Epoch),_=>{},Engine.Balance));
            var receipt=reset.Session.ReadResetResult(Engine.Balance).Receipt;
            Applied(reset.Session.Execute(new AcknowledgeResetResultCommand("tutorial-continue",reset.Session.ReadView().Revision,receipt.OperationId)));
            Applied(reset.Session.Execute(new AcknowledgeTutorialCommand("tutorial-rp",reset.Session.ReadView().Revision,TutorialProgress.Points)));
            reset.Pause();
            var confirmed=TutorialRows(reset,"reset","completed").Single();
            var ready=TutorialRows(reset,"points","ready").Single();
            var points=TutorialRows(reset,"points","completed").Single();
            Check(Equals(confirmed.Values["action"],"confirm_reset")&&Equals(confirmed.Values["run_id"],prep.RunId),"first reset uses old run context");
            Check(Equals(ready.Values["run_id"],"tutorial-next-run")&&Equals(points.Values["action"],"acknowledge")&&(double)points.Values["elapsed_s"]==-1,"no invented card time without a recorded display");
        });
    }
}
