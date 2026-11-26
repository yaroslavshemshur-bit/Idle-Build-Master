using System;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation;
using IBM.Presentation.UI;
using UnityEngine;

public static class StoreCaptureFrame
{
    public static object Main()
    {
        var root=UnityEngine.Object.FindAnyObjectByType<GameRoot>();
        if(root==null||root.Session==null)throw new InvalidOperationException("No session.");
        var expected=UnityEditor.SessionState.GetString("IBM.StoreCapture.Profile","");
        if(LocalSaveLocation.Resolve(UnityEngine.Application.persistentDataPath)!=expected)throw new InvalidOperationException("Not the isolated profile.");
        root.enabled=false;
        var state=root.Session.CaptureAtSafePoint();
        foreach(var location in root.Content.Locations.Values) {
            var completed=location.StageIds.Take(location.ProgressStageCount).TakeWhile(id=>state.Run.CompletedStages.Contains(id)).Count();
            foreach(var milestone in location.Milestones)
                if((long)milestone.Point*location.ProgressStageCount<=(long)completed*location.ProgressUnits)
                    state.Run.TriggeredMilestones.Add(milestone.Id);
        }
        typeof(GameSession).GetField("_state",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(root.Session,state);
        var view=root.Session.ReadView();
        var result=root.FarmStage(root.Session.CurrentRunId,view.SelectedStageId.Value,view.SelectedStageId.Value);
        UnityEngine.Object.FindAnyObjectByType<HeroScreenPresenter>().SelectTab(0);
        return new {result=result.Status.ToString(),reason=result.Reason,nextChoice=root.Session.ReadPowersBrowser().NextChoice,profile=expected,screen=new{Screen.width,Screen.height}};
    }
}

