using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class ActorHudView : MonoBehaviour
    {
        public RectTransform compactRoot;
        public TMP_Text title,hp,effects,damage;
        public Image health,readiness;
        public GameObject target;
        public Button inspect;
        public Image[] effectIcons;
        public TMP_Text[] effectCounts;
    }
}
