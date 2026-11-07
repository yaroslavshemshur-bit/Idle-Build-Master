var hero=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();hero.view.resetFlow.action.onClick.Invoke();
IBM.Presentation.UI.GameLocalization.SetLanguage("en");hero.OpenWorld();hero.view.world.OpenLocation("location-08");hero.view.world.SelectStage("location-08.stage-10");
UnityEngine.Canvas.ForceUpdateCanvases();
return new{reward=hero.view.world.findsTitle.text,enemies=hero.view.world.Data.Locations.Single(x=>x.Id=="location-08").Stages.Single(x=>x.Id=="location-08.stage-10").Enemies.Count};
