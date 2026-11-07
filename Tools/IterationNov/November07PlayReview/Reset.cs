var root=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.GameRoot>();var hero=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();string previous=root.Session.CaptureAtSafePoint().Run.RunId;
hero.view.resetFlow.action.onClick.Invoke();
var state=root.Session.CaptureAtSafePoint();
if(state.Run.RunId==previous||state.Run.PendingPowerOffer.Count!=0||state.Run.OwnedPowers.Contains(new IBM.Domain.ContentId("P003"))||hero.view.resetFlow.Phase!=IBM.Presentation.UI.ResetFlowPhase.Result)throw new System.Exception("Reset did not finish before power choice");
return new{previousRun=previous,newRun=state.Run.RunId,phase=hero.view.resetFlow.Phase.ToString(),pending=state.Run.PendingPowerOffer.Count,receipt=state.Account.LastReset.OperationId};
