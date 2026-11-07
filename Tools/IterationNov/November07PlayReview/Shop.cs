var root=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.GameRoot>();var hero=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();
hero.SelectTab(5);var shop=hero.view.GetComponent<IBM.Presentation.UI.ShopPanel>();
shop.OpenPurchase("str");
if(!shop.confirm.IsInteractable())throw new System.Exception("Pending choice blocks crystal purchase");
return new{before=root.Session.CaptureAtSafePoint().Account.Shop.Strength,pendingChoice=root.Session.CaptureAtSafePoint().Run.PendingPowerOffer.Count,confirmEnabled=shop.confirm.IsInteractable()};
