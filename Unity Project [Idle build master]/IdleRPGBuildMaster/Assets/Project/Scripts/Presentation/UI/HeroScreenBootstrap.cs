using UnityEngine;
namespace IBM.Presentation.UI
{
    public sealed class HeroScreenBootstrap : MonoBehaviour
    {
        public GameRoot gameRoot;
        public HeroScreenPresenter presenter;
        private void Awake() => gameObject.AddComponent<DesktopPortraitWindow>().Initialize(presenter);
        private void Start()
        {
            if(gameRoot.Session==null&&gameRoot.PersistenceRecoveryRequired)
            {
                presenter.enabled=false;
                var view=presenter.view;
                string title=GameLocalization.LegacyText("Сохранение не открыто","Saved profile not opened");
                string body=GameLocalization.LegacyText("Эта версия игры не может безопасно открыть сохранение. Файлы оставлены без изменений. Закройте игру и используйте совместимую сборку.","This version cannot safely open the saved profile. Its files are unchanged. Close the game and use a compatible build.");
                Canvas.ForceUpdateCanvases();
                var popup=InformationPopup.Ensure(view,presenter.catalog);
                popup.Show("save-recovery",()=>new InformationContent(title,body));
                popup.enabled=false;
                foreach(var button in view.GetComponentsInChildren<UnityEngine.UI.Button>(true))button.interactable=false;
                return;
            }
            var port = new HeroScreenPort(gameRoot);
            presenter.Bind(port);
            if (presenter.view.reset && presenter.view.resetFlow)
                gameObject.AddComponent<SeasonEventPresenter>().Initialize(presenter, port);
            gameObject.AddComponent<SkinWardrobePresenter>().Initialize(presenter, port);
            gameObject.AddComponent<PetsScreenPresenter>().Initialize(presenter, gameRoot);
            gameObject.AddComponent<GameplayViewPersistence>().Initialize(presenter,gameRoot);
            presenter.BindTutorial(gameRoot);
        }
    }
}
