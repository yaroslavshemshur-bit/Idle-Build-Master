using System;
using System.Linq;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public interface ICarryScreenPort:IShopScreenPort
    {CommandResult SelectCarry(string run,ulong item,bool selected);void StartCarryAd();}
    public sealed partial class ResetPreparationPresenter
    {
        public RectTransform carryControls;public TMP_Text carryStatus;public Button carryBuy,carryAd,carryCheck,carryAbandon;
        string carryError;
        public void EnsureCarryControls()
        {
            if(carryControls!=null)return;
            carryControls=new GameObject("CarryControls",typeof(RectTransform),typeof(VerticalLayoutGroup),typeof(LayoutElement)).GetComponent<RectTransform>();carryControls.SetParent(scroll.content,false);
            carryControls.SetSiblingIndex(equipmentRoot.GetSiblingIndex());var group=carryControls.GetComponent<VerticalLayoutGroup>();group.spacing=8;group.childControlWidth=true;group.childControlHeight=true;group.childForceExpandHeight=false;carryControls.GetComponent<LayoutElement>().preferredHeight=370;
            carryStatus=Instantiate(equipmentHeading,carryControls);carryStatus.name="CarryStatus";carryStatus.GetComponent<LayoutElement>().preferredHeight=100;
            Button Make(string name)
            {var b=Instantiate(back,carryControls);b.name=name;var le=b.GetComponent<LayoutElement>()??b.gameObject.AddComponent<LayoutElement>();le.preferredHeight=58;le.minHeight=58;b.onClick.RemoveAllListeners();return b;}
            carryBuy=Make("BuyPermanentCarry");carryAd=Make("WatchCarryAd");carryCheck=Make("CheckCarryAd");carryAbandon=Make("AbandonCarryAd");
        }
        ShopPanel Shop()=>GetComponentInParent<HeroScreenView>(true)?.GetComponent<ShopPanel>();
        void BindCarryControls()
        {
            EnsureCarryControls();carryBuy.onClick.RemoveAllListeners();carryBuy.onClick.AddListener(()=>Shop()?.OpenPurchase("carry"));
            carryAd.onClick.RemoveAllListeners();carryAd.onClick.AddListener(()=>(port as ICarryScreenPort)?.StartCarryAd());
            carryCheck.onClick.RemoveAllListeners();carryCheck.onClick.AddListener(()=>(port as ICarryScreenPort)?.CheckAd());
            carryAbandon.onClick.RemoveAllListeners();carryAbandon.onClick.AddListener(()=>Shop()?.OpenAbandon());
        }
        static void Caption(Button b,string ru,string en){var text=b.GetComponentInChildren<TMP_Text>(true);text.text=ShopPanel.T(ru,en);text.fontSize=28;}
        void RenderCarryControls()
        {
            if(carryControls==null||Data==null)return;
            bool visible=Phase==ResetFlowPhase.Preparation&&port is ICarryScreenPort;carryControls.gameObject.SetActive(visible);if(!visible)return;
            var p=(ICarryScreenPort)port;var ads=p.ReadAdvertisements();var quote=p.QuoteShop("carry");
            carryStatus.text=ShopPanel.T("Гарантированный перенос: ","Guaranteed carryover: ")+Data.CarrySelected.Count+"/"+Data.CarryCapacity+"\n"+
                (ads.Pending?ShopPanel.T("Проверяем награду. Ресет недоступен.","Checking reward. Reset unavailable."):Data.TemporaryCarry?ShopPanel.T("Временное место получено","Temporary slot received"):"")+"\n"+(carryError??ShopPanel.ErrorText(p.AdError));
            carryStatus.fontSize=28;float statusHeight=Mathf.Max(90,carryStatus.GetPreferredValues(carryStatus.text,Mathf.Max(200,scroll.content.rect.width-28),0).y+12);
            carryStatus.GetComponent<LayoutElement>().preferredHeight=statusHeight;var element=carryControls.GetComponent<LayoutElement>();float height=statusHeight+264;if(Mathf.Abs(element.preferredHeight-height)>1){element.preferredHeight=height;dirty=true;}
            Caption(carryBuy,"Купить постоянное место","Buy permanent slot");carryBuy.interactable=quote!=null&&!quote.Max;
            if((p as INoAdsStorePort)?.OwnsNoAds==true)Caption(carryAd,"Забрать +1 место","Claim +1 slot");
            else Caption(carryAd,"+1 место за рекламу","+1 slot with an ad");
            carryAd.gameObject.SetActive(p.AdAvailable);carryAd.interactable=p.AdAvailable&&!ads.Pending&&!Data.TemporaryCarry;
            carryCheck.gameObject.SetActive(ads.Pending);carryAbandon.gameObject.SetActive(ads.Pending);
            Caption(carryCheck,"Повторить проверку","Check again");carryCheck.interactable=ads.Pending&&ads.Attempt.CanAbandon;
            Caption(carryAbandon,"Отказаться от награды","Abandon reward");carryAbandon.interactable=ads.Pending&&ads.Attempt.CanAbandon;
        }
        void BindCarryItem(EquipmentPreview preview,EquippedItemData item)
        {
            var b=preview.chance.GetComponent<Button>()??preview.chance.gameObject.AddComponent<Button>();b.targetGraphic=preview.chance;preview.chance.raycastTarget=true;
            b.onClick.RemoveAllListeners();b.interactable=item!=null&&port is ICarryScreenPort;
            var guard=b.GetComponent<ResetPurchaseGuard>()??b.gameObject.AddComponent<ResetPurchaseGuard>();guard.Bind(Data.ContextId);
            if(item==null)return;bool chosen=Data.CarrySelected.Contains(item.InstanceId);string run=Data.RunId;ulong id=item.InstanceId;
            preview.chance.text=(chosen?"✓ ":"")+F("r06.chance",Chance(chosen?1:Data.Retention));
            b.onClick.AddListener(()=>{if(!guard.Consume())return;SetCarryItem(run,id,!chosen);});
        }
        public void SetCarryItem(string run,ulong id,bool chosen)
        {
            if(!(port is ICarryScreenPort p)||busy)return;
            try{var r=p.SelectCarry(run,id,chosen);carryError=r.Status!=CommandStatus.Rejected?null:r.Reason=="CarryCapacityFull"?ShopPanel.T("Сначала снимите выбор с другой вещи","Deselect another item first"):r.Reason=="CarryItemNotEquipped"?ShopPanel.T("Вещь больше не надета","Item is no longer equipped"):r.Reason=="StaleRun"?ShopPanel.T("Подготовка устарела. Экран обновлен.","Preparation changed. View refreshed."):ShopPanel.ErrorText(r.Reason);}
            catch(Exception e)when(e is System.IO.IOException||e is UnauthorizedAccessException||e is SaveRecoveryRequiredException){carryError=ShopPanel.ErrorText(e is SaveRecoveryRequiredException?"RecoveryRequired":"SaveUnavailable");}
            RefreshFromPort();RenderCarryControls();
        }
    }
}
