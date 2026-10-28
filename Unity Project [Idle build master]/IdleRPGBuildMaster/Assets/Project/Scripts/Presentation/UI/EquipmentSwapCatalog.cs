using UnityEngine;

namespace IBM.Presentation.UI
{
    [CreateAssetMenu(menuName="IBM/Presentation/Equipment Swap Catalog")]
    public sealed class EquipmentSwapCatalog : ScriptableObject
    {
        public EquipmentScreenCatalog equipment;
        public Sprite sellButton,equipmentButton,equipButton;
        public float headerHeight=112,actionHeight=142,padding=24,spacing=20;
        public float minimumColumnWidth=300,labelHeight=48,baseCardWidth=370,maximumCardScale=1.35f;
    }
}
