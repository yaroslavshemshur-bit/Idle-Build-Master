using TMPro;
using UnityEngine;
namespace IBM.Presentation.UI
{
    [ExecuteAlways]
    public sealed class UiCatalogLabel : MonoBehaviour
    {
        public HeroScreenCatalog catalog;
        public string key;
        private void OnEnable() { GameLocalization.Changed+=Refresh; Refresh(); }
        private void OnDisable() { GameLocalization.Changed-=Refresh; }
        private void Refresh() { if(catalog!=null&& !string.IsNullOrEmpty(key)) GetComponent<TMP_Text>().text=catalog.Text(key); }
    }
}
