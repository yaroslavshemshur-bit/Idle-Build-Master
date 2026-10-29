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
            presenter.Bind(new HeroScreenPort(gameRoot));
            gameObject.AddComponent<GameplayViewPersistence>().Initialize(presenter,gameRoot);
        }
    }
}
