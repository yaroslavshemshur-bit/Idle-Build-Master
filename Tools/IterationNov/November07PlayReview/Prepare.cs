var root=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.GameRoot>();var hero=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var swap=hero.view.equipmentSwap;ulong shown=swap.Data.Candidate.InstanceId;swap.sell.onClick.Invoke();
hero.GetType().GetMethod("Refresh",flags).Invoke(hero,null);
if(swap.Data.Candidate.Level!=110||swap.Data.Candidate.InstanceId==shown)throw new System.Exception("Decision did not advance to priority item");
hero.SelectTab(3);hero.view.reset.prepare.onClick.Invoke();
if(hero.view.resetFlow.Phase!=IBM.Presentation.UI.ResetFlowPhase.Preparation||!hero.view.resetFlow.action.IsInteractable()||root.Session.CaptureAtSafePoint().Run.PendingPowerOffer.Count!=1)throw new System.Exception("Preparation blocked by power choice");
return new{nextLevel=swap.Data.Candidate.Level,phase=hero.view.resetFlow.Phase.ToString(),pendingChoice=root.Session.CaptureAtSafePoint().Run.PendingPowerOffer.Count,resetEnabled=hero.view.resetFlow.action.IsInteractable()};
