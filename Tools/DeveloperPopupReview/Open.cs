var hero=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();
var button=hero.view.settings.GetComponentsInChildren<UnityEngine.UI.Button>(true).Single(b=>b.name=="DeveloperEntry");
if(!button.interactable)throw new System.Exception("Developer entry disabled");
button.onClick.Invoke();
UnityEngine.Canvas.ForceUpdateCanvases();
return new {open=hero.GetComponent<IBM.Presentation.UI.DeveloperPopup>().IsOpen};
