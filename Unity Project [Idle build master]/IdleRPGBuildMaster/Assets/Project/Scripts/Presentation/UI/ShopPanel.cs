using System;
using System.Globalization;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public interface IShopScreenPort
    {
        ShopQuote QuoteShop(string id);CommandResult BuyShop(ShopQuote quote);
        AdvertisementRewards ReadAdvertisements();bool AdAvailable {get;}string AdError {get;}
        void StartOfflineAd();void CheckAd();void AbandonAd();
    }
    public sealed class ShopPanel:MonoBehaviour
    {
        public RectTransform window,heading,confirmation,offlineWindow;
        public TMP_Text title,balance,confirmationText,confirmLabel,cancelLabel,offlineText,offlineHeading,adLabel,checkLabel,abandonLabel,closeLabel,offlineOpenLabel,packagesLabel,collectionsLabel;
        public Button confirm,ad,check,abandon,collections,packShortcut;
        public TMP_Text packShortcutLabel;
        public Button[] buyButtons;public TMP_Text[] rowLabels;
        public HeroScreenCatalog catalog;
        HeroScreenView view;IShopScreenPort port;ShopQuote quoted;
        bool abandonConfirmation,packages;string error;long observedOffer;
        public static string T(string ru,string en)=>GameLocalization.Language=="ru"?ru:en;
        static RectTransform Node(string name,Transform parent)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);return r;}
        static void Fill(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        TMP_Text Label(Transform parent,int size=34)
        {var t=Node("Label",parent).gameObject.AddComponent<TextMeshProUGUI>();Fill(t.rectTransform);t.font=catalog.bodyFont??catalog.font;t.fontSize=size;t.color=catalog.ink;t.raycastTarget=false;t.alignment=TextAlignmentOptions.Center;return t;}
        Button MakeButton(string name,Transform parent,out TMP_Text label)
        {var r=Node(name,parent);var image=r.gameObject.AddComponent<Image>();image.sprite=Resources.Load<Sprite>("InfoPopup/button_gold");image.type=Image.Type.Sliced;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;label=Label(r);return b;}
        static void Row(RectTransform r,float height){var layout=r.gameObject.AddComponent<LayoutElement>();layout.preferredHeight=height;layout.minHeight=height;}
        RectTransform Modal(string name,out RectTransform card)
        {
            var overlay=Node(name,view.dialog.transform.parent);Fill(overlay);overlay.gameObject.AddComponent<Image>().color=new Color(0,0,0,.65f);
            card=Node("Card",overlay);LowerWindowLayout.Bounds(card,.06f,.25f,.94f,.76f);
            var bg=card.gameObject.AddComponent<Image>();bg.sprite=Resources.Load<Sprite>("InfoPopup/panel_cream");bg.type=Image.Type.Sliced;overlay.gameObject.SetActive(false);return overlay;
        }
        public static ShopPanel Ensure(HeroScreenView view,HeroScreenCatalog catalog)
        {
            var p=view.GetComponent<ShopPanel>();if(p==null)p=view.gameObject.AddComponent<ShopPanel>();
            p.view=view;p.catalog=catalog;if(p.window==null)p.Build();
            // Authored shop instances can retain the old floating Collections shortcut.
            if(view.combatHeader!=null&&view.combatHeader.collections!=null)
            {
                if(p.collections!=null&&p.collections!=view.combatHeader.collections)p.collections.gameObject.SetActive(false);
                p.collections=view.combatHeader.collections;p.collectionsLabel=view.combatHeader.collectionsLabel;
            }
            p.Wire();return p;
        }
        public void Bind(IShopScreenPort value){port=value;RefreshView(false);}
        void Build()
        {
            window=Node("ShopPanel",view.panel.parent);var bg=window.gameObject.AddComponent<Image>();LowerWindowLayout.Window(window,view.panel.GetComponent<Image>());
            heading=Node("ShopHeader",window);heading.gameObject.AddComponent<Image>();title=Label(heading,52);
            balance=Label(window,32);LowerWindowLayout.Bounds(balance.rectTransform,.56f,.885f,.96f,.98f);
            var viewport=Node("Viewport",window);LowerWindowLayout.Bounds(viewport,.025f,.025f,.975f,.85f);viewport.gameObject.AddComponent<Image>().color=Color.clear;viewport.gameObject.AddComponent<RectMask2D>();
            var content=Node("Content",viewport);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);content.sizeDelta=Vector2.zero;
            var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.spacing=14;layout.padding=new RectOffset(12,12,12,12);layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandHeight=false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
            buyButtons=new Button[6];rowLabels=new TMP_Text[6];
            for(int i=0;i<6;i++){buyButtons[i]=MakeButton("Buy_"+ShopCatalog.Products[i],content,out rowLabels[i]);Row((RectTransform)buyButtons[i].transform,140);}
            var off=MakeButton("OpenOfflineReward",content,out offlineOpenLabel);Row((RectTransform)off.transform,90);
            var packs=MakeButton("CrystalPackages",content,out packagesLabel);Row((RectTransform)packs.transform,90);
            confirmation=Modal("ShopConfirmation",out var card);confirmationText=Label(card,34);LowerWindowLayout.Bounds(confirmationText.rectTransform,.06f,.30f,.94f,.94f);
            confirmationText.enableAutoSizing=true;confirmationText.fontSizeMin=24;confirmationText.fontSizeMax=34;
            confirm=MakeButton("Confirm",card,out confirmLabel);LowerWindowLayout.Bounds((RectTransform)confirm.transform,.06f,.08f,.49f,.23f);
            var cancel=MakeButton("Cancel",card,out cancelLabel);LowerWindowLayout.Bounds((RectTransform)cancel.transform,.51f,.08f,.94f,.23f);
            packShortcut=MakeButton("Packs",card,out packShortcutLabel);LowerWindowLayout.Bounds((RectTransform)packShortcut.transform,.18f,.25f,.82f,.36f);
            LowerWindowLayout.Bounds(confirmationText.rectTransform,.06f,.38f,.94f,.94f);
            offlineWindow=Modal("ShopOfflineReward",out var offlineCard);offlineHeading=Label(offlineCard,44);LowerWindowLayout.Bounds(offlineHeading.rectTransform,.06f,.85f,.94f,.96f);
            offlineText=Label(offlineCard,32);LowerWindowLayout.Bounds(offlineText.rectTransform,.06f,.46f,.94f,.83f);offlineText.enableAutoSizing=true;offlineText.fontSizeMin=24;offlineText.fontSizeMax=32;
            ad=MakeButton("Watch",offlineCard,out adLabel);LowerWindowLayout.Bounds((RectTransform)ad.transform,.06f,.33f,.94f,.44f);
            check=MakeButton("Check",offlineCard,out checkLabel);LowerWindowLayout.Bounds((RectTransform)check.transform,.06f,.20f,.49f,.31f);
            abandon=MakeButton("Abandon",offlineCard,out abandonLabel);LowerWindowLayout.Bounds((RectTransform)abandon.transform,.51f,.20f,.94f,.31f);
            var close=MakeButton("Close",offlineCard,out closeLabel);LowerWindowLayout.Bounds((RectTransform)close.transform,.22f,.06f,.78f,.17f);
            if(view.combatHeader!=null){collections=view.combatHeader.collections;collectionsLabel=view.combatHeader.collectionsLabel;}
            else {collections=MakeButton("TopCollections",view.worldButton.transform.parent,out collectionsLabel);
            var cr=(RectTransform)collections.transform;cr.anchorMin=new Vector2(.72f,.535f);cr.anchorMax=new Vector2(.97f,.575f);cr.offsetMin=cr.offsetMax=Vector2.zero;collectionsLabel.fontSize=26;}
            window.gameObject.SetActive(false);
        }
        void Wire()
        {
            for(int i=0;i<6;i++){string id=ShopCatalog.Products[i];buyButtons[i].onClick.RemoveAllListeners();buyButtons[i].onClick.AddListener(()=>OpenPurchase(id));}
            ButtonAt(offlineOpenLabel).onClick.RemoveAllListeners();ButtonAt(offlineOpenLabel).onClick.AddListener(OpenOffline);
            ButtonAt(packagesLabel).onClick.RemoveAllListeners();ButtonAt(packagesLabel).onClick.AddListener(()=>{packages=true;quoted=null;abandonConfirmation=false;error=null;confirmation.gameObject.SetActive(true);confirmation.SetAsLastSibling();RefreshView(false);});
            confirm.onClick.RemoveAllListeners();confirm.onClick.AddListener(Confirm);
            packShortcut.onClick.RemoveAllListeners();packShortcut.onClick.AddListener(()=>{packages=true;quoted=null;RefreshView(false);});
            ButtonAt(cancelLabel).onClick.RemoveAllListeners();ButtonAt(cancelLabel).onClick.AddListener(()=>confirmation.gameObject.SetActive(false));
            ad.onClick.RemoveAllListeners();ad.onClick.AddListener(()=>port?.StartOfflineAd());
            check.onClick.RemoveAllListeners();check.onClick.AddListener(()=>port?.CheckAd());
            abandon.onClick.RemoveAllListeners();abandon.onClick.AddListener(()=>{abandonConfirmation=true;packages=false;quoted=null;confirmation.gameObject.SetActive(true);confirmation.SetAsLastSibling();RefreshView(false);});
            ButtonAt(closeLabel).onClick.RemoveAllListeners();ButtonAt(closeLabel).onClick.AddListener(()=>offlineWindow.gameObject.SetActive(false));
        }
        static Button ButtonAt(TMP_Text label)=>label.GetComponentInParent<Button>(true);
        public void SetVisible(bool visible){window.gameObject.SetActive(visible);if(!visible)confirmation.gameObject.SetActive(false);RefreshView(false);}
        public void CloseOverlays(){confirmation.gameObject.SetActive(false);offlineWindow.gameObject.SetActive(false);}
        public void OpenAbandon(){abandonConfirmation=true;packages=false;quoted=null;error=null;confirmation.gameObject.SetActive(true);confirmation.SetAsLastSibling();RefreshView(false);}public void OpenOffline(){offlineWindow.gameObject.SetActive(true);offlineWindow.SetAsLastSibling();RefreshView(false);}
        public void OpenPurchase(string id)
        {if(port==null)return;quoted=port.QuoteShop(id);if(quoted==null)return;packages=false;abandonConfirmation=false;error=null;confirmation.gameObject.SetActive(true);confirmation.SetAsLastSibling();RefreshView(false);}
        public void Confirm()
        {
            if(port==null)return;
            if(abandonConfirmation){port.AbandonAd();error=port.AdError;if(!port.ReadAdvertisements().Pending)confirmation.gameObject.SetActive(false);RefreshView(false);return;}
            if(quoted==null||packages)return;
            try
            {
                var result=port.BuyShop(quoted);error=result.Reason;
                if(result.Status==CommandStatus.Applied||result.Status==CommandStatus.AlreadyApplied||error=="ShopAlreadyApplied")confirmation.gameObject.SetActive(false);
                else if(error=="StaleShopQuote")quoted=port.QuoteShop(quoted.Product);
            }
            catch(Exception e)when(e is System.IO.IOException||e is InvalidOperationException||e is UnauthorizedAccessException){error=e is SaveRecoveryRequiredException?"RecoveryRequired":"SaveUnavailable";}
            RefreshView(false);
        }
        static string Name(string id)=>id=="offline"?T("Предел офлайна","Offline limit"):id=="carry"?T("Места переноса","Carryover slots"):id.ToUpperInvariant();
        static string Effect(ShopQuote q,string value)=>q.Product=="offline"?value+T(" ч"," h"):q.Product=="carry"?value:"×"+value;
        public static string ErrorText(string e)
        {
            switch(e){case null:case "":return "";case "ShopLocked":return T("Получите награду C002/3","Claim the C002/3 reward");
                case "ShopMax":return T("Максимум","Maximum");case "StaleShopQuote":return T("Предложение изменилось. Подтвердите новые условия.","Offer changed. Confirm the new terms.");
                case "InsufficientCrystals":return T("Недостаточно кристаллов","Not enough crystals");case "AdUnavailable":return T("Реклама пока недоступна","Ads are currently unavailable");
                case "RecoveryRequired":return T("Перезапустите игру для восстановления сохранения.","Restart to recover the saved state.");
                case "SaveUnavailable":return T("Не удалось сохранить. Повторите попытку.","Could not save. Please retry.");
                case "OfflineOfferExpired":return T("Предложение больше недоступно","Offer is no longer available");
                case "OfflineSettlementRequired":return T("Дождитесь расчета офлайна","Wait for offline rewards");
                default:return T("Проверяем награду. Повторите проверку.","Checking reward. Try checking again.");}
        }
        public void RefreshView(bool allowAutomatic=true)
        {
            if(window==null)return;
            title.text=T("Магазин","Shop");LowerWindowLayout.Header(heading,title,catalog,.52f);
            collectionsLabel.text=T("Коллекции","Collections");offlineOpenLabel.text=T("Офлайн-награда","Offline reward");packagesLabel.text=T("Пакеты кристаллов • недоступны","Crystal packs • unavailable");
            confirmLabel.text=abandonConfirmation?T("Отказаться","Abandon"):T("Купить","Buy");cancelLabel.text=T("Закрыть","Close");
            packShortcutLabel.text=T("Пакеты кристаллов","Crystal packs");packShortcut.gameObject.SetActive(false);
            if(port==null)return;
            for(int i=0;i<6;i++)
            {
                var q=port.QuoteShop(ShopCatalog.Products[i]);if(q==null)continue;
                balance.text=q.Balance.ToString(CultureInfo.InvariantCulture)+" ♦";
                var status=q.Max?(q.Product=="carry"?T("Куплено 2/2","Owned 2/2"):T("Максимум","Maximum")):!q.Unlocked?T("Откроется после C002/3","Unlock: C002/3"):q.Price.ToString(CultureInfo.InvariantCulture)+" ♦";
                rowLabels[i].text=Name(q.Product)+" • "+q.Level+"/"+(i==5?2:5)+"\n"+Effect(q,q.Before)+(q.Max?"":" → "+Effect(q,q.After))+"\n"+status;
                buyButtons[i].interactable=!q.Max;
            }
            if(confirmation.gameObject.activeSelf)
            {
                if(abandonConfirmation){confirmationText.text=T("Отказаться от награды? Позднее подтверждение этой попытки уже не выдаст награду.","Abandon this reward? A late confirmation of this attempt will not grant it.")+"\n"+ErrorText(error);confirm.interactable=port.ReadAdvertisements().Attempt?.CanAbandon==true;}
                else if(packages){confirmationText.text=T("Покупки за деньги пока недоступны. Кристаллы можно получить в ежедневных наградах и достижениях.","Real-money purchases are not available yet. Earn crystals through daily rewards and achievements.");confirm.interactable=false;}
                else if(quoted!=null)
                {
                    long current=port.QuoteShop(quoted.Product)?.Balance??quoted.Balance;
                    long shortage=quoted.Price>current?quoted.Price-current:0;
                    packShortcut.gameObject.SetActive(shortage>0);
                    confirmationText.text=Name(quoted.Product)+"\n"+Effect(quoted,quoted.Before)+" → "+Effect(quoted,quoted.After)+"\n"+T("Цена: ","Price: ")+quoted.Price.ToString(CultureInfo.InvariantCulture)+" ♦\n"+
                        (shortage>0?T("Не хватает: ","Missing: ")+shortage.ToString(CultureInfo.InvariantCulture):T("Останется: ","Balance after: ")+(current-quoted.Price).ToString(CultureInfo.InvariantCulture))+" ♦\n"+
                        (!quoted.Unlocked?ErrorText("ShopLocked"):ErrorText(error));
                    confirm.interactable=quoted.Unlocked&&!quoted.Max&&shortage==0;
                }
            }
            var ads=port.ReadAdvertisements();var attempt=ads.Attempt;var offer=ads.Pending?attempt.Reward:ads.Offer;
            if(allowAutomatic&&ads.Offer!=null&&ads.Offer.Sequence!=observedOffer){observedOffer=ads.Offer.Sequence;OpenOffline();}
            offlineHeading.text=T("Офлайн-награда","Offline reward");
            offlineText.text=offer==null?T("Нет доступного предложения","No available offer"):
                T("Получено EXP: ","EXP received: ")+UiNumber.Format(offer.Exp)+"\n"+T("За рекламу еще: ","Ad bonus: ")+UiNumber.Format(offer.Exp)+"\n"+T("Предел этого периода: ","This period's limit: ")+(offer.AppliedCapSeconds/3600)+T(" ч"," h");
            offlineText.text+="\n"+(ads.Pending?T("Проверяем награду. Ресет временно недоступен.","Checking reward. Reset is temporarily unavailable."):!port.AdAvailable?ErrorText("AdUnavailable"):ErrorText(port.AdError));
            adLabel.text=T("Удвоить EXP за рекламу","Double EXP with an ad");ad.interactable=offer!=null&&!ads.Pending&&port.AdAvailable;
            checkLabel.text=T("Повторить проверку","Check again");check.interactable=ads.Pending&&attempt.CanAbandon;
            abandonLabel.text=T("Отказаться","Abandon");abandon.interactable=ads.Pending&&attempt.CanAbandon;
            closeLabel.text=T("Закрыть","Close");
        }
        void LateUpdate(){RefreshView(false);}
    }
}
