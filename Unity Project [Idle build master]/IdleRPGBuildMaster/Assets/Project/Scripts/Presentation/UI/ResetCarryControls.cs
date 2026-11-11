using System;
using System.Linq;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public interface ICarryScreenPort:IShopScreenPort
    {bool CarryAdAvailable {get;} CommandResult SelectCarry(string run,ulong item,bool selected);void StartCarryAd();}
    public sealed partial class ResetPreparationPresenter
    {
        public RectTransform carryControls;public TMP_Text carryStatus;public Button carryBuy,carryAd,carryCheck,carryAbandon;
        string carryError;
        RectTransform carryAdRow;
        Image carryAdCard,carryVideo;
        TMP_Text carryAdTitle,carryAdSubtitle;
        static string CarryText(string id)=>GameLocalization.Text("carry.ad."+id);
        void EnsureCarryAdDesign()
        {
            if(carryAdRow!=null)return;
            carryAdRow=new GameObject("CarryAdvertisementRow",typeof(RectTransform),typeof(LayoutElement)).GetComponent<RectTransform>();
            carryAdRow.SetParent(carryControls,false);carryAdRow.SetSiblingIndex(carryAd.transform.GetSiblingIndex());
            carryAdRow.GetComponent<LayoutElement>().preferredHeight=156;
            Image Picture(string name,Transform parent,Sprite sprite)
            {var image=new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();image.transform.SetParent(parent,false);image.sprite=sprite;image.type=Image.Type.Sliced;image.raycastTarget=false;return image;}
            carryAdCard=Picture("ShopStyleCard",carryAdRow,catalog.shared.Sprite("shop.card_normal"));
            LowerWindowLayout.Bounds(carryAdCard.rectTransform,0,0,.82f,1);
            var socket=Picture("VideoSocket",carryAdCard.transform,catalog.shared.Sprite("shop.icon_socket"));LowerWindowLayout.Bounds(socket.rectTransform,.02f,.12f,.17f,.88f);
            carryVideo=Picture("Video",socket.transform,Resources.Load<Sprite>("OfflineRewardB/RewardedVideo"));carryVideo.type=Image.Type.Simple;carryVideo.preserveAspect=true;LowerWindowLayout.Bounds(carryVideo.rectTransform,.12f,.12f,.88f,.88f);
            carryAdTitle=Instantiate(carryStatus,carryAdCard.transform);carryAdSubtitle=Instantiate(carryStatus,carryAdCard.transform);
            foreach(var label in new[]{carryAdTitle,carryAdSubtitle}){label.color=catalog.ink;label.enableAutoSizing=true;label.fontSizeMin=20;label.fontSizeMax=32;label.raycastTarget=false;}
            LowerWindowLayout.Bounds(carryAdTitle.rectTransform,.20f,.51f,.70f,.91f);LowerWindowLayout.Bounds(carryAdSubtitle.rectTransform,.20f,.10f,.70f,.51f);
            carryAd.transform.SetParent(carryAdCard.transform,false);LowerWindowLayout.Bounds((RectTransform)carryAd.transform,.73f,.23f,.98f,.77f);
            carryAd.image.sprite=catalog.shared.Sprite("owner.gold");carryAd.image.type=Image.Type.Sliced;
        }
        public void EnsureCarryControls()
        {
            if(carryControls!=null)return;
            carryControls=new GameObject("CarryControls",typeof(RectTransform),typeof(VerticalLayoutGroup),typeof(LayoutElement)).GetComponent<RectTransform>();carryControls.SetParent(scroll.content,false);
            carryControls.SetSiblingIndex(equipmentRoot.GetSiblingIndex());var group=carryControls.GetComponent<VerticalLayoutGroup>();group.spacing=8;group.childControlWidth=true;group.childControlHeight=true;group.childForceExpandHeight=false;
            carryStatus=Instantiate(equipmentHeading,carryControls);carryStatus.name="CarryStatus";
            Button Make(string name)
            {var b=Instantiate(back,carryControls);b.name=name;b.gameObject.SetActive(true);b.onClick.RemoveAllListeners();return b;}
            carryBuy=Make("BuyPermanentCarry");carryAd=Make("WatchCarryAd");carryCheck=Make("CheckCarryAd");carryAbandon=Make("AbandonCarryAd");
        }
        ShopPanel Shop()=>GetComponentInParent<HeroScreenView>(true)?.GetComponent<ShopPanel>();
        void BindCarryControls()
        {
            EnsureCarryControls();EnsureCarryAdDesign();carryBuy.onClick.RemoveAllListeners();carryBuy.onClick.AddListener(()=>Shop()?.OpenPurchase("carry"));
            carryAd.onClick.RemoveAllListeners();carryAd.onClick.AddListener(()=>(port as ICarryScreenPort)?.StartCarryAd());
            carryCheck.onClick.RemoveAllListeners();carryCheck.onClick.AddListener(()=>(port as ICarryScreenPort)?.CheckAd());
            carryAbandon.onClick.RemoveAllListeners();carryAbandon.onClick.AddListener(()=>Shop()?.OpenAbandon());
        }
        static void Caption(Button b,string ru,string en)
        {var text=b.GetComponentInChildren<TMP_Text>(true);text.text=ShopPanel.T(ru,en);text.enableAutoSizing=true;text.fontSizeMin=24;text.fontSizeMax=34;text.fontSize=34;}
        void RenderCarryControls()
        {
            if(carryControls==null||Data==null)return;
            bool visible=Phase==ResetFlowPhase.Preparation&&port is ICarryScreenPort;carryControls.gameObject.SetActive(visible);if(!visible)return;
            var p=(ICarryScreenPort)port;var ads=p.ReadAdvertisements();var quote=p.QuoteShop("carry");
            string status=ads.Pending?ShopPanel.T("Проверяем награду. Ресет недоступен.","Checking reward. Reset unavailable."):Data.TemporaryCarry?ShopPanel.T("Временное место получено","Temporary slot received"):"";
            string failure=carryError??ShopPanel.ErrorText(p.AdError);
            carryStatus.text=ShopPanel.T("Гарантированный перенос: ","Guaranteed carryover: ")+Data.CarrySelected.Count+" / "+Data.CarryCapacity
                +(string.IsNullOrEmpty(status)?"":"\n"+status)+(string.IsNullOrEmpty(failure)?"":"\n"+failure);
            carryStatus.fontSize=28;
            Caption(carryBuy,"Купить постоянное место","Buy permanent slot");carryBuy.interactable=quote!=null&&!quote.Max;
            bool noAds=(p as INoAdsStorePort)?.OwnsNoAds==true;
            carryAdTitle.text=CarryText("title");
            carryAdSubtitle.text=CarryText(Data.TemporaryCarry?"received":ads.Pending?"pending":!p.CarryAdAvailable?"unavailable":noAds?"without.video":"subtitle");
            var adCaption=carryAd.GetComponentInChildren<TMP_Text>(true);adCaption.text=CarryText(Data.TemporaryCarry?"done":ads.Pending?"checking":!p.CarryAdAvailable?"disabled":"action");
            adCaption.color=catalog.ink;adCaption.enableAutoSizing=true;adCaption.fontSizeMin=20;adCaption.fontSizeMax=32;
            carryAd.gameObject.SetActive(true);carryAd.interactable=p.CarryAdAvailable&&!ads.Pending&&!Data.TemporaryCarry;
            carryAdCard.color=carryAd.interactable?Color.white:new Color(.86f,.85f,.83f);
            carryVideo.sprite=noAds?catalog.shared.Sprite("shop.icon_carry"):Resources.Load<Sprite>("OfflineRewardB/RewardedVideo");
            carryCheck.gameObject.SetActive(ads.Pending);carryAbandon.gameObject.SetActive(ads.Pending);
            Caption(carryCheck,"Повторить проверку","Check again");carryCheck.interactable=ads.Pending&&ads.Attempt.CanAbandon;
            Caption(carryAbandon,"Отказаться от награды","Abandon reward");carryAbandon.interactable=ads.Pending&&ads.Attempt.CanAbandon;
            carryBuy.image.sprite=catalog.shared.Sprite("owner.gold");carryBuy.image.color=Color.white;
            carryBuy.GetComponentInChildren<TMP_Text>(true).color=catalog.ink;
            float width=Mathf.Max(200,scroll.content.rect.width-28);
            float height=Mathf.Max(36,carryStatus.GetPreferredValues(carryStatus.text,width,0).y+12);
            carryStatus.GetComponent<LayoutElement>().preferredHeight=height;
            height+=156;int visibleCount=2;
            foreach(var button in new[]{carryBuy,carryCheck,carryAbandon})
            {
                if(!button.gameObject.activeSelf)continue;
                var text=button.GetComponentInChildren<TMP_Text>(true);
                float buttonHeight=Mathf.Max(104,text.GetPreferredValues(text.text,width*.9f,0).y+32);
                var layout=button.GetComponent<LayoutElement>()??button.gameObject.AddComponent<LayoutElement>();
                layout.preferredHeight=layout.minHeight=buttonHeight;height+=buttonHeight;visibleCount++;
            }
            var group=carryControls.GetComponent<VerticalLayoutGroup>();
            height+=group.padding.vertical+group.spacing*(visibleCount-1);
            var element=carryControls.GetComponent<LayoutElement>();
            if(Mathf.Abs(element.preferredHeight-height)>.5f){element.preferredHeight=height;dirty=true;}
        }
        void BindCarryItem(EquipmentPreview preview,EquippedItemData item)
        {
            if(preview.selectionBox==null)
            {
                preview.selectionBox=Instantiate(rowPrefab.selectionBox,preview.root);
                preview.selectionBox.name="CarrySelection";preview.selectionBox.raycastTarget=false;
                preview.checkmark=preview.selectionBox.transform.Find("Checkmark")?.GetComponent<Image>();
                if(preview.checkmark==null)preview.checkmark=Instantiate(rowPrefab.checkmark,preview.selectionBox.transform);
                preview.checkmark.raycastTarget=false;
            }
            preview.selectionBox.gameObject.SetActive(item!=null);
            preview.checkmark.gameObject.SetActive(item!=null&&Data.CarrySelected.Contains(item.InstanceId));
            preview.selectionBox.color=item!=null&&Data.CarrySelected.Contains(item.InstanceId)?new Color(.85f,1,.8f):Color.white;
            var b=preview.chance.GetComponent<Button>()??preview.chance.gameObject.AddComponent<Button>();b.targetGraphic=preview.chance;preview.chance.raycastTarget=true;
            b.onClick.RemoveAllListeners();b.interactable=item!=null&&port is ICarryScreenPort;
            var guard=b.GetComponent<ResetPurchaseGuard>()??b.gameObject.AddComponent<ResetPurchaseGuard>();guard.Bind(Data.ContextId);
            if(item==null)return;bool chosen=Data.CarrySelected.Contains(item.InstanceId);string run=Data.RunId;ulong id=item.InstanceId;
            b.interactable=!busy&&(chosen||Data.CarrySelected.Count<Data.CarryCapacity);
            var toggle=preview.selectionBox.GetComponent<Button>()??preview.selectionBox.gameObject.AddComponent<Button>();
            preview.selectionBox.raycastTarget=true;toggle.targetGraphic=preview.selectionBox;toggle.interactable=b.interactable;
            var toggleGuard=toggle.GetComponent<ResetPurchaseGuard>()??toggle.gameObject.AddComponent<ResetPurchaseGuard>();toggleGuard.Bind(Data.ContextId);
            toggle.onClick.RemoveAllListeners();toggle.onClick.AddListener(()=>{if(!toggleGuard.Consume())return;SetCarryItem(run,id,!chosen);});
            var background=preview.root.GetComponent<Image>();if(background!=null)background.color=chosen?new Color(.82f,1,.8f):Color.white;
            preview.chance.text=F("r06.chance",Chance(chosen?1:Data.Retention));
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
