var root=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.GameRoot>();var hero=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();
var state=root.Session.CaptureAtSafePoint();state.Account.DefeatedBosses.Add(new IBM.Domain.ContentId("location-01.boss"));typeof(IBM.Presentation.GameRoot).GetProperty("Session").SetValue(root,new IBM.Application.GameSession(state,root.Content));hero.GetType().GetMethod("Refresh",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(hero,null);hero.CloseWorld();hero.SelectTab(3);var panel=hero.view.reset;var row=panel.Rows.First(r=>r.Data?.Id=="str");
int before=IBM.Application.ResetRules.Level(root.Session.CaptureAtSafePoint().Account,"str");
if(!row.buy.IsInteractable()||!panel.prepare.IsInteractable())throw new System.Exception("Pending choice blocks RP/reset UI");
row.buy.onClick.Invoke();
hero.GetType().GetMethod("Refresh",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(hero,null);
int after=IBM.Application.ResetRules.Level(root.Session.CaptureAtSafePoint().Account,"str");
if(after!=before+1||root.Session.CaptureAtSafePoint().Run.PendingPowerOffer.Count!=1)throw new System.Exception("RP purchase did not apply with pending choice");
return new{rpBefore=before,rpAfter=after,pendingChoice=root.Session.CaptureAtSafePoint().Run.PendingPowerOffer.Count,prepareEnabled=panel.prepare.IsInteractable()};
