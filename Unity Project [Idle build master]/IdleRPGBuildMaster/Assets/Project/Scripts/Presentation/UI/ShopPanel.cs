using System;
using System.Globalization;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public interface INoAdsStorePort
    {
        bool OwnsNoAds {get;}
        bool CanBuyNoAds {get;}
        bool CanRestoreNoAds {get;}
        string NoAdsError {get;}
        void BuyNoAds();
        void RestoreNoAds();
    }
    public interface IShopScreenPort
    {
        ShopQuote QuoteShop(string id);CommandResult BuyShop(ShopQuote quote);
        AdvertisementRewards ReadAdvertisements();bool AdAvailable {get;}string AdError {get;}
        void StartOfflineAd();void CheckAd();void AbandonAd();
        CommandResult ClaimOfflineReward(long sequence);
    }
    public sealed partial class ShopPanel:MonoBehaviour
    {
        INoAdsStorePort BillingPort=>port as INoAdsStorePort;
        bool OwnsNoAds=>BillingPort?.OwnsNoAds==true;
        bool CanBuyNoAds=>BillingPort?.CanBuyNoAds==true;
        bool CanRestoreNoAds=>BillingPort?.CanRestoreNoAds==true;
        string NoAdsStatus=>string.IsNullOrEmpty(BillingPort?.NoAdsError)?"":T("Попробуйте восстановить покупку.","Try restoring your purchase.");
        void BuyNoAds()=>BillingPort?.BuyNoAds();
        void RestoreNoAds()=>BillingPort?.RestoreNoAds();
        public RectTransform window,heading,confirmation,offlineWindow;
        public TMP_Text title,balance,confirmationText,confirmLabel,cancelLabel,offlineText,offlineHeading,adLabel,checkLabel,abandonLabel,closeLabel,offlineOpenLabel,packagesLabel,collectionsLabel;
        public Button confirm,ad,check,abandon,collections,packShortcut;
        public TMP_Text packShortcutLabel,confirmationHeading;
        Image confirmationEmblem;
        public Button[] buyButtons;public TMP_Text[] rowLabels;
        public HeroScreenCatalog catalog;
        HeroScreenView view;IShopScreenPort port;ShopQuote quoted;
        bool abandonConfirmation,packages,walletDetails;string error;
        public static string T(string ru,string en)=>GameLocalization.Language=="ru"?ru:en;
        static RectTransform Node(string name,Transform parent)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);return r;}
        static void Fill(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        TMP_Text Label(Transform parent,int size=34)
        {var t=Node("Label",parent).gameObject.AddComponent<TextMeshProUGUI>();Fill(t.rectTransform);t.font=catalog.bodyFont??catalog.font;t.fontSize=size;t.color=catalog.ink;t.raycastTarget=false;t.alignment=TextAlignmentOptions.Center;return t;}
        Button MakeButton(string name,Transform parent,out TMP_Text label)
        {var r=Node(name,parent);var image=r.gameObject.AddComponent<Image>();image.sprite=Resources.Load<Sprite>("InfoPopup/button_gold");image.type=Image.Type.Sliced;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;label=Label(r);return b;}
        RectTransform Modal(string name,out RectTransform card)
        {
            var overlay=Node(name,view.dialog.transform.parent);Fill(overlay);overlay.gameObject.AddComponent<Image>().color=new Color(0,0,0,.65f);
            card=Node("Card",overlay);LowerWindowLayout.Bounds(card,.055f,.29f,.945f,.73f);
            var bg=card.gameObject.AddComponent<Image>();bg.sprite=Resources.Load<Sprite>("InfoPopup/panel_cream");bg.type=Image.Type.Sliced;overlay.gameObject.SetActive(false);return overlay;
        }
        public static ShopPanel Ensure(HeroScreenView view,HeroScreenCatalog catalog)
        {
            var p=view.GetComponent<ShopPanel>();if(p==null)p=view.gameObject.AddComponent<ShopPanel>();
            p.view=view;p.catalog=catalog;if(p.window==null||p.visualVersion!=CurrentVisualVersion)p.Rebuild();
            // Authored shop instances can retain the old floating Collections shortcut.
            if(view.combatHeader!=null&&view.combatHeader.collections!=null)
            {
                if(p.collections!=null&&p.collections!=view.combatHeader.collections)p.collections.gameObject.SetActive(false);
                p.collections=view.combatHeader.collections;p.collectionsLabel=view.combatHeader.collectionsLabel;
            }
            p.EnsurePriceIcons();p.EnsureStoreEntry();p.Wire();return p;
        }
        public void Bind(IShopScreenPort value){port=value;RefreshView(false);if(port!=null&&!window.gameObject.activeSelf)RenderVisualContent();}
        void Build()
        {
            window=Node("ShopPanel",view.panel.parent);
            if(view.autoPushButton!=null&&view.autoPushButton.transform.parent==window.parent)window.SetSiblingIndex(view.autoPushButton.transform.GetSiblingIndex());
            var bg=window.gameObject.AddComponent<Image>();LowerWindowLayout.Window(window,view.panel.GetComponent<Image>());
            heading=Node("ShopHeader",window);heading.gameObject.AddComponent<Image>();title=Label(heading,52);DisplayTypography.Apply(title,true);
            BuildVisualContent();
            confirmation=Modal("ShopConfirmation",out var card);confirmationHeading=ModalHeading(card);
            var details=Picture("Receipt",card,Resources.Load<Sprite>("InfoPopup/parameters_panel"),true);
            LowerWindowLayout.Bounds(details.rectTransform,.045f,.37f,.955f,.825f);
            var emblemSocket=Picture("Socket",details.transform,Art("icon_socket"),true);
            LowerWindowLayout.Bounds(emblemSocket.rectTransform,.035f,.22f,.25f,.78f);
            confirmationEmblem=Picture("Product",emblemSocket.transform,catalog.Sprite("crystal"));
            LowerWindowLayout.Bounds(confirmationEmblem.rectTransform,.09f,.09f,.91f,.91f);
            confirmationText=Label(details.transform,38);confirmationText.alignment=TextAlignmentOptions.MidlineLeft;LowerWindowLayout.Bounds(confirmationText.rectTransform,.06f,.30f,.94f,.94f);
            confirmationText.enableAutoSizing=true;confirmationText.fontSizeMin=28;confirmationText.fontSizeMax=34;
            confirm=MakeButton("Confirm",card,out confirmLabel);LowerWindowLayout.Bounds((RectTransform)confirm.transform,.06f,.08f,.49f,.23f);
            var cancel=MakeButton("Cancel",card,out cancelLabel);cancel.image.sprite=Art("button_outline");LowerWindowLayout.Bounds((RectTransform)cancel.transform,.51f,.08f,.94f,.23f);
            packShortcut=MakeButton("Packs",card,out packShortcutLabel);LowerWindowLayout.Bounds((RectTransform)packShortcut.transform,.18f,.25f,.82f,.36f);
            var packsChest=Picture("Chest",packShortcut.transform,StoreArt("chest"));
            LowerWindowLayout.Bounds(packsChest.rectTransform,.045f,.095f,.23f,.905f);
            LowerWindowLayout.Bounds(packShortcutLabel.rectTransform,.24f,.05f,.95f,.95f);
            LowerWindowLayout.Bounds(confirmationText.rectTransform,.283f,.035f,.973f,.965f);
            offlineWindow=Modal("ShopOfflineReward",out var offlineCard);offlineHeading=ModalHeading(offlineCard);
            offlineText=Label(offlineCard,32);LowerWindowLayout.Bounds(offlineText.rectTransform,.06f,.46f,.94f,.83f);offlineText.enableAutoSizing=true;offlineText.fontSizeMin=24;offlineText.fontSizeMax=32;
            ad=MakeButton("Watch",offlineCard,out adLabel);LowerWindowLayout.Bounds((RectTransform)ad.transform,.06f,.33f,.94f,.44f);
            check=MakeButton("Check",offlineCard,out checkLabel);LowerWindowLayout.Bounds((RectTransform)check.transform,.06f,.20f,.49f,.31f);
            abandon=MakeButton("Abandon",offlineCard,out abandonLabel);LowerWindowLayout.Bounds((RectTransform)abandon.transform,.51f,.20f,.94f,.31f);
            var close=MakeButton("Close",offlineCard,out closeLabel);LowerWindowLayout.Bounds((RectTransform)close.transform,.22f,.06f,.78f,.17f);
            if(view.combatHeader!=null){collections=view.combatHeader.collections;collectionsLabel=view.combatHeader.collectionsLabel;}
            else {collections=MakeButton("TopCollections",view.worldButton.transform.parent,out collectionsLabel);
            var cr=(RectTransform)collections.transform;cr.anchorMin=new Vector2(.72f,.535f);cr.anchorMax=new Vector2(.97f,.575f);cr.offsetMin=cr.offsetMax=Vector2.zero;collectionsLabel.fontSize=26;}
            EnsurePriceIcons();window.gameObject.SetActive(false);
        }
        void Wire()
        {
            walletButton.onClick.RemoveAllListeners();walletButton.onClick.AddListener(OpenWallet);
            for(int i=0;i<buyButtons.Length;i++){string id=ShopCatalog.Products[i];buyButtons[i].onClick.RemoveAllListeners();buyButtons[i].onClick.AddListener(()=>OpenPurchase(id));}
            ButtonAt(offlineOpenLabel).onClick.RemoveAllListeners();ButtonAt(offlineOpenLabel).onClick.AddListener(OpenOffline);
            ButtonAt(packagesLabel).onClick.RemoveAllListeners();ButtonAt(packagesLabel).onClick.AddListener(OpenStore);
            confirm.onClick.RemoveAllListeners();confirm.onClick.AddListener(Confirm);
            packShortcut.onClick.RemoveAllListeners();packShortcut.onClick.AddListener(OpenStore);
            ButtonAt(cancelLabel).onClick.RemoveAllListeners();ButtonAt(cancelLabel).onClick.AddListener(()=>confirmation.gameObject.SetActive(false));
            ad.onClick.RemoveAllListeners();ad.onClick.AddListener(()=>port?.StartOfflineAd());
            check.onClick.RemoveAllListeners();check.onClick.AddListener(()=>port?.CheckAd());
            abandon.onClick.RemoveAllListeners();abandon.onClick.AddListener(()=>{walletDetails=false;abandonConfirmation=true;packages=false;quoted=null;confirmation.gameObject.SetActive(true);confirmation.SetAsLastSibling();RefreshView(false);});
            ButtonAt(closeLabel).onClick.RemoveAllListeners();ButtonAt(closeLabel).onClick.AddListener(CloseOffline);
        }
        static Button ButtonAt(TMP_Text label)=>label.GetComponentInParent<Button>(true);
        public void SetVisible(bool visible)
        {
            bool opening=visible&&!window.gameObject.activeSelf;
            window.gameObject.SetActive(visible);
            if(!visible)confirmation.gameObject.SetActive(false);
            RefreshView(false);
            if(opening)
            {
                var scroll=shopContent.parent.GetComponent<ScrollRect>();
                scroll.StopMovement();
                scroll.verticalNormalizedPosition=1;
            }
        }
        public bool HasOpenOverlay => (storefront!=null&&storefront.gameObject.activeSelf)
            || (confirmation!=null&&confirmation.gameObject.activeSelf) || (offlineWindow!=null&&offlineWindow.gameObject.activeSelf);
        public void CloseOverlays(){if(storefront!=null)storefront.gameObject.SetActive(false);confirmation.gameObject.SetActive(false);offlineWindow.gameObject.SetActive(false);}
        public void OpenAbandon(){walletDetails=false;abandonConfirmation=true;packages=false;quoted=null;error=null;confirmation.gameObject.SetActive(true);confirmation.SetAsLastSibling();RefreshView(false);}
        public void OpenOffline(){offlineWindow.gameObject.SetActive(true);offlineWindow.SetAsLastSibling();RefreshView(false);}
        void CloseOffline()
        {
            var ads=port?.ReadAdvertisements();
            if(ads?.Pending==true)return;
            if(ads?.Offer!=null)
            {
                try
                {
                    var result=port.ClaimOfflineReward(ads.Offer.Sequence);
                    if(result.Status==CommandStatus.Rejected){error=result.Reason;RefreshView(false);return;}
                }
                catch(Exception e)when(e is System.IO.IOException||e is UnauthorizedAccessException||e is SaveRecoveryRequiredException)
                {
                    error=e is SaveRecoveryRequiredException?"RecoveryRequired":"SaveUnavailable";
                    RefreshView(false);
                    return;
                }
            }
            offlineWindow.gameObject.SetActive(false);
        }
        public void OpenPurchase(string id)
        {if(port==null||IsUnavailableProduct(id))return;quoted=port.QuoteShop(id);if(quoted==null)return;walletDetails=false;packages=false;abandonConfirmation=false;error=null;confirmation.gameObject.SetActive(true);confirmation.SetAsLastSibling();RefreshView(false);}
        public void Confirm()
        {
            if(port==null)return;
            if(abandonConfirmation){port.AbandonAd();error=port.AdError;if(!port.ReadAdvertisements().Pending)confirmation.gameObject.SetActive(false);RefreshView(false);return;}
            if(quoted==null||packages||walletDetails)return;
            try
            {
                var result=port.BuyShop(quoted);error=result.Reason;
                if(result.Status==CommandStatus.Applied||result.Status==CommandStatus.AlreadyApplied||error=="ShopAlreadyApplied")confirmation.gameObject.SetActive(false);
                else if(error=="StaleShopQuote")quoted=port.QuoteShop(quoted.Product);
            }
            catch(Exception e)when(e is System.IO.IOException||e is InvalidOperationException||e is UnauthorizedAccessException){error=e is SaveRecoveryRequiredException?"RecoveryRequired":"SaveUnavailable";}
            RefreshView(false);
        }
        static string Name(string id)=>NewProduct(id)?GameLocalization.Text("shop.product."+id+".name"):id=="offline"?T("Предел офлайна","Offline limit"):id=="carry"?T("Перенос экипировки","Equipment carryover"):GameLocalization.Text("r03.primary."+(id=="str"?0:id=="vit"?1:id=="agi"?2:3));
        static bool NewProduct(string id)=>id!="str"&&id!="vit"&&id!="agi"&&id!="dex"&&id!="offline"&&id!="carry";
        static string Effect(ShopQuote q,string value)=>q.Product=="offline"?value+T(" ч"," h"):q.Product=="carry"||NewProduct(q.Product)?value:"×"+value;
        static bool IsRecallSwitch(ShopQuote quote)=>quote?.Product=="auto-power" && quote.Max;
        static string RecallAction(ShopQuote quote)=>quote.AutoRecallEnabled?T("Выключить","Turn off"):T("Включить","Turn on");
        static string UpgradeEffect(ShopQuote quote)
        {
            if(quote.Product=="instant-reset")return "+"+UiNumber.Format(quote.ResetAward)+T(" очк. сброса"," reset points");
            if(quote.Product=="auto-power")return quote.Max?(quote.AutoRecallEnabled?T("Включено","Enabled"):T("Выключено","Disabled")):T("Запоминает выбор сил","Remembers your Power choices");
            string before=Effect(quote,quote.Before),after=Effect(quote,quote.After);
            string prefix=quote.Product=="appearance"?T("Окрас ","Colour "):quote.Product=="carry"?T("Вещей после ресета: ","Items kept after Reset: "):"";
            return prefix+before+(quote.Max?"":" → "+after);
        }
        static string LockedHint(string id)=>id=="instant-reset"?GameLocalization.Text("shop.product.instant-reset.locked"):ErrorText("ShopLocked");
        public static string ErrorText(string e)
        {
            switch(e){case null:case "":return "";case "ShopLocked":return T("Получите награду 3-й ступени коллекции «","Claim tier 3 reward from “")+GameLocalization.Text("C002")+T("»","”");
                case "ShopMax":return T("Максимум","Maximum");case "StaleShopQuote":return T("Предложение изменилось. Подтвердите новые условия.","Offer changed. Confirm the new terms.");
                case "InsufficientCrystals":return T("Недостаточно кристаллов","Not enough crystals");case "AdUnavailable":return "";
                case "RecoveryRequired":return T("Перезапустите игру для восстановления сохранения.","Restart to recover the saved state.");
                case "SaveUnavailable":return T("Не удалось сохранить. Повторите попытку.","Could not save. Please retry.");
                case "OfflineOfferExpired":return T("Предложение больше недоступно","Offer is no longer available");
                case "OfflineSettlementRequired":return T("Дождитесь расчета офлайна","Wait for offline rewards");
                default:return T("Проверяем награду. Повторите проверку.","Checking reward. Try checking again.");}
        }
        public void RefreshView(bool allowAutomatic=true)
        {
            if(window==null)return;
            if(storefront!=null && storefront.gameObject.activeSelf)RefreshNoAdsOffer();
            title.text=T("Улучшения","Upgrades");LowerWindowLayout.Header(heading,title,catalog,.52f);
            offlineOpenLabel.gameObject.transform.parent.gameObject.SetActive(false);packagesLabel.text=T("Сокровищница","Treasury");
            treasurySubtitle.text=T("Кристаллы и наборы","Crystals and bundles");
            treasuryAction.text=T("Открыть","Open");
            confirmationHeading.text=walletDetails?T("Кристаллы","Crystals"):packages?T("Пакеты кристаллов","Crystal packs"):abandonConfirmation?T("Отказ от награды","Abandon reward"):T("Подтвердить покупку","Confirm purchase");
            confirmLabel.text=abandonConfirmation?T("Отказаться","Abandon"):T("Купить","Buy");cancelLabel.text=T("Закрыть","Close");
            packShortcutLabel.text=T("Пакеты кристаллов","Crystal packs");packShortcut.gameObject.SetActive(false);
            if(confirmationEmblem!=null)confirmationEmblem.sprite=quoted==null?catalog.Sprite("crystal"):ProductIcon(quoted.Product);
            if(confirmCrystal==null)EnsureConfirmCrystal();
            confirmCrystal.gameObject.SetActive(quoted!=null&&!IsRecallSwitch(quoted)&&!walletDetails&&!packages&&!abandonConfirmation);
            LowerWindowLayout.Bounds(confirmLabel.rectTransform,.08f,.08f,(abandonConfirmation||IsRecallSwitch(quoted)) ? .92f : .72f,.92f);
            if(port==null)return;
            if(window.gameObject.activeSelf)RenderVisualContent();
            if(confirmation.gameObject.activeSelf)
            {
                bool purchase=quoted!=null&&!walletDetails&&!packages&&!abandonConfirmation&&!IsRecallSwitch(quoted);
                confirmationHeading.fontSizeMax=purchase?60:44;
                confirmationText.transform.parent.gameObject.SetActive(!purchase);
                if(purchaseBody!=null)purchaseBody.gameObject.SetActive(purchase);
                confirm.gameObject.SetActive(!walletDetails&&!packages);
                if(walletDetails){confirmationText.text=T("Кристаллы\nБаланс: ","Crystals\nBalance: ")+Exact(port.QuoteShop("str")?.Balance??0);confirm.interactable=false;}
                else if(abandonConfirmation){confirmationText.text=T("Отказаться от этой награды? Забрать её позже не получится.","Give up this reward? You won’t be able to claim it later.")+"\n"+ErrorText(error);confirm.interactable=port.ReadAdvertisements().Attempt?.CanAbandon==true;}
                else if(IsRecallSwitch(quoted))
                {
                    confirmationHeading.text=Name(quoted.Product);
                    confirmationText.text=GameLocalization.Text("shop.product.auto-power.description")+"\n\n"+UpgradeEffect(quoted);
                    confirmLabel.text=RecallAction(quoted);
                    confirm.interactable=true;
                }
                else if(quoted!=null)
                {
                    long current=port.QuoteShop(quoted.Product)?.Balance??quoted.Balance;
                    long shortage=quoted.Price>current?quoted.Price-current:0;
                    packShortcut.gameObject.SetActive(shortage>0);
                    confirmationHeading.text=Name(quoted.Product);
                    RenderPurchase(current,shortage);
                    confirm.interactable=quoted.Unlocked&&!quoted.Max&&shortage==0;
                }
            }
            var ads=port.ReadAdvertisements();var attempt=ads.Attempt;var offer=ads.Pending?attempt.Reward:ads.Offer;
            if(allowAutomatic&&!HasOpenOverlay&&ads.Offer!=null)OpenOffline();
            offlineHeading.text=T("Офлайн-награда","Offline reward");
            offlineText.text=offer==null?T("Здесь появится опыт, накопленный за время отдыха.","Your resting EXP will appear here."):
                T("Опыт за отдых  +","Resting EXP  +")+UiNumber.Format(offer.Exp)+(port.AdAvailable?"\n"+(OwnsNoAds?T("Бонус за отдых  +","Rest bonus  +"):T("Бонус за просмотр  +","Viewing bonus  +"))+UiNumber.Format(offer.Exp):"");
            if(offer!=null)
            {
                int items=0;
                foreach(var batch in offer.Batches)items=checked(items+batch.Items.Count);
                offlineText.text+="\n"+T("Выпавшие предметы: ","Dropped items: ")+items.ToString(CultureInfo.InvariantCulture);
            }
            if(!string.IsNullOrEmpty(error))offlineText.text+="\n"+ErrorText(error);
            offlineText.text+="\n"+(ads.Pending?T("Проверяем награду. Ресет временно недоступен.","Checking reward. Reset is temporarily unavailable."):!port.AdAvailable?ErrorText("AdUnavailable"):ErrorText(port.AdError));
            ad.gameObject.SetActive(port.AdAvailable&&!ads.Pending&&offer!=null);
            check.gameObject.SetActive(ads.Pending);abandon.gameObject.SetActive(ads.Pending);
            adLabel.text=OwnsNoAds?T("Удвоить опыт","Double EXP"):T("Удвоить EXP за рекламу","Double EXP with an ad");ad.interactable=offer!=null&&!ads.Pending&&port.AdAvailable;
            checkLabel.text=T("Повторить проверку","Check again");check.interactable=ads.Pending&&attempt.CanAbandon;
            abandonLabel.text=T("Отказаться","Abandon");abandon.interactable=ads.Pending&&attempt.CanAbandon;
            closeLabel.text=ads.Pending?T("Ожидание","Pending"):offer!=null?T("Забрать","Claim"):T("Закрыть","Close");
            ButtonAt(closeLabel).interactable=!ads.Pending;
        }
        void LateUpdate(){if(window!=null&&window.gameObject.activeSelf)ReflowContent();if(storefront!=null&&storefront.gameObject.activeSelf)FitTreasury();}
    }
}
