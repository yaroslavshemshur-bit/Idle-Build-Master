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
                foreach(var button in view.GetComponentsInChildren<UnityEngine.UI.Button>(true))button.interactable=false;
                bool ru=GameLocalization.Language=="ru";
                view.dialogTitle.text=ru?"Сохранение не открыто":"Saved profile not opened";
                view.dialogBody.text=ru?"Эта версия игры не может безопасно открыть сохранение. Файлы оставлены без изменений. Закройте игру и используйте совместимую сборку.":"This version cannot safely open the saved profile. Its files are unchanged. Close the game and use a compatible build.";
                view.dialogClose.gameObject.SetActive(false);view.dialogConfirm.gameObject.SetActive(false);
                view.dialog.SetActive(true);view.dialog.transform.SetAsLastSibling();
                return;
            }
            presenter.Bind(new HeroScreenPort(gameRoot));
            gameObject.AddComponent<GameplayViewPersistence>().Initialize(presenter,gameRoot);
        }
    }
}
