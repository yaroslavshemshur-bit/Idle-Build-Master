var root=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.GameRoot>();var hero=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();var shop=hero.view.GetComponent<IBM.Presentation.UI.ShopPanel>();
int before=root.Session.CaptureAtSafePoint().Account.Shop.Strength;shop.confirm.onClick.Invoke();
int after=root.Session.CaptureAtSafePoint().Account.Shop.Strength;
if(after!=before+1||root.Session.CaptureAtSafePoint().Run.PendingPowerOffer.Count!=1)throw new System.Exception("Crystal purchase did not apply with pending choice");
return new{crystalBefore=before,crystalAfter=after,pendingChoice=root.Session.CaptureAtSafePoint().Run.PendingPowerOffer.Count};
