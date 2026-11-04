using System;
using System.Collections.Generic;
using IBM.Application;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public interface IEquipmentScreenPort { IReadOnlyList<EquippedItemData> ReadEquipment(); }
    public interface IEquipmentPreviewPort { EquippedItemData ReadEquipmentPreview(ItemInstanceState item); }

    public sealed class EquipmentScreenPresenter : MonoBehaviour
    {
        public EquipmentScreenCatalog catalog;
        public EquipmentCardView[] cards;
        public ResponsiveEquipmentGrid grid;
        public ScrollRect scroll;
        public Button info;
        private IEquipmentScreenPort port;
        private float nextRefresh;
        public event Action<string,string> Inspect;
        public event Action<string,string> InspectionUpdated;
        public string InspectionSlotId { get; private set; }
        public void Bind(IEquipmentScreenPort value){port=value;Refresh();}
        private void Awake()
        {
            foreach(var card in cards)
            {var captured=card;card.inspect.onClick.AddListener(()=>InspectCard(captured));}
            info.onClick.AddListener(()=>{CloseInspection();Inspect?.Invoke(catalog.Text("tab.1"),catalog.Text("equipment.info"));});
        }
        private void OnEnable(){GameLocalization.Changed+=Refresh;Refresh();}
        private void OnDisable(){GameLocalization.Changed-=Refresh;CloseInspection();}
        private void InspectCard(EquipmentCardView card)
        {
            // Resolve the slot now; a previously painted instance may already be gone.
            if(port!=null)Refresh();
            InspectionSlotId=card.SlotId;
            Inspect?.Invoke(card.InspectionTitle(),card.InspectionBody());
        }
        public void CloseInspection()=>InspectionSlotId=null;
        public void InspectSlot(string id)
        {foreach(var card in cards)if(card.SlotId==id){InspectCard(card);return;}}
        private void Update(){if(Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.2f;Refresh();}}
        public void Refresh()
        {
            if(catalog==null||cards==null)return;
            var items=port?.ReadEquipment();
            bool changed=false;
            for(int i=0;i<cards.Length;i++)
            {
                EquippedItemData item=null;
                if(items!=null)foreach(var candidate in items)if(candidate.Slot==catalog.slots[i].id){item=candidate;break;}
                changed|=cards[i].Bind(catalog,catalog.slots[i],item);
            }
            if(changed){grid.Invalidate();grid.Reflow();}
            if(changed&&InspectionSlotId!=null)
                foreach(var card in cards)if(card.SlotId==InspectionSlotId)
                {InspectionUpdated?.Invoke(card.InspectionTitle(),card.InspectionBody());break;}
        }
    }
}
