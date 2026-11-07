var hero=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();
var world=hero.view.world;
UnityEngine.Canvas.ForceUpdateCanvases();world.findsTitle.ForceMeshUpdate();
return new {frame=UnityEngine.Time.frameCount,resolution=UnityEngine.Screen.width+"x"+UnityEngine.Screen.height,reward=world.findsTitle.text,rewardOverflow=world.findsTitle.isTextOverflowing,activeText=world.GetComponentsInChildren<TMPro.TMP_Text>().Select(t=>new {name=t.name,text=t.text,overflow=t.isTextOverflowing}).ToArray()};
