using System;
using System.Globalization;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed partial class ShopPanel
    {
        const int CurrentVisualVersion=32;
        [SerializeField] TMP_InputField autoSellLevel;
        [SerializeField] TMP_Text autoSellHint;
        string autoSellError;
        [SerializeField] TMP_Text treasurySubtitle,treasuryAction;
        [SerializeField] int visualVersion;
        public RectTransform shopContent;
        public Button walletButton;
        public TMP_Text[] productNames, levels, effects, statuses, sectionLabels;
        public Image[] cards,priceIcons;
        public Image confirmCrystal;
        Sprite Art(string id)=>catalog.Sprite("shop."+id);
        RectTransform purchaseBody;
        Image purchaseIcon;
        TMP_Text purchaseLevel,purchaseDescription,purchaseBalance,purchaseStatus;
        TMP_Text beforeCaption,beforeAmount,afterCaption,afterAmount;
        RectTransform compactPurchaseBody,compactEffect,compactWallet;
        Image compactPurchaseIcon;
        TMP_Text compactPurchaseTitle,compactPurchaseLevel,compactPurchaseEffect,compactPurchaseCaption,compactPurchaseBalance,compactPurchaseStatus;
        bool compactPurchaseLayout;

        TMP_Text PurchaseLabel(Transform parent,string name,int size,float x,float y,float right,float top)
        {
            var label=Label(parent,size);
            label.name=name;
            label.alignment=TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing=true;
            label.fontSizeMin=24;
            label.fontSizeMax=size;
            label.textWrappingMode=TextWrappingModes.Normal;
            LowerWindowLayout.Bounds(label.rectTransform,x,y,right,top);
            return label;
        }

        void EffectTile(string name,float x,out TMP_Text caption,out TMP_Text amount)
        {
            var tile=Picture(name,purchaseBody,Art("icon_socket"),true);
            LowerWindowLayout.Bounds(tile.rectTransform,x,.055f,x+.435f,.385f);
            caption=PurchaseLabel(tile.transform,"Caption",32,.075f,.54f,.94f,.94f);
            amount=PurchaseLabel(tile.transform,"Amount",54,.075f,.04f,.94f,.55f);
            amount.fontStyle=FontStyles.Bold;
        }

        void BuildPurchaseBody()
        {
            purchaseBody=Picture("PurchaseDetails",confirm.transform.parent,Resources.Load<Sprite>("InfoPopup/parameters_panel"),true).rectTransform;
            var socket=Picture("Socket",purchaseBody,Art("icon_socket"),true);
            LowerWindowLayout.Bounds(socket.rectTransform,.035f,.43f,.215f,.79f);
            var square=socket.gameObject.AddComponent<AspectRatioFitter>();
            square.aspectMode=AspectRatioFitter.AspectMode.WidthControlsHeight;
            square.aspectRatio=1;
            purchaseIcon=Picture("Product",socket.transform,null);
            LowerWindowLayout.Bounds(purchaseIcon.rectTransform,.08f,.08f,.92f,.92f);
            var wallet=Picture("Wallet",purchaseBody,Art("wallet_chip"),true);
            LowerWindowLayout.Bounds(wallet.rectTransform,.64f,.80f,.97f,.96f);
            var crystal=Picture("Crystal",wallet.transform,catalog.Sprite("crystal"));
            LowerWindowLayout.Bounds(crystal.rectTransform,.04f,.12f,.20f,.88f);
            purchaseBalance=PurchaseLabel(wallet.transform,"Balance",42,.21f,.05f,.95f,.95f);
            purchaseBalance.color=Color.white;
            purchaseBalance.alignment=TextAlignmentOptions.Center;
            purchaseLevel=PurchaseLabel(purchaseBody,"Level",38,.035f,.81f,.62f,.96f);
            purchaseLevel.fontStyle=FontStyles.Bold;
            purchaseDescription=PurchaseLabel(purchaseBody,"Description",42,.245f,.43f,.965f,.79f);
            EffectTile("Current",.035f,out beforeCaption,out beforeAmount);
            EffectTile("Next",.53f,out afterCaption,out afterAmount);
            purchaseStatus=PurchaseLabel(purchaseBody,"Status",32,.245f,.395f,.965f,.55f);
        }

        void RenderPurchase(long current,long shortage)
        {
            if(purchaseBody==null)BuildPurchaseBody();
            purchaseBody.gameObject.SetActive(true);
            LowerWindowLayout.Bounds(purchaseBody,.045f,shortage>0?.37f:.25f,.955f,.83f);
            purchaseIcon.sprite=ProductIcon(quoted.Product);
            purchaseBalance.text=Exact(current);
            purchaseLevel.text=quoted.Cap==int.MaxValue?"":T("Уровень ","Level ")+quoted.Level+"/"+quoted.Cap;
            purchaseDescription.text=NewProduct(quoted.Product)?GameLocalization.Text("shop.product."+quoted.Product+".description")
                :quoted.Product=="offline"?T("Награда за время вне игры копится дольше.","Offline rewards accumulate for longer.")
                :quoted.Product=="carry"?T("Больше вещей сохраняется после сброса.","Keep more items after a reset.")
                :T("Постоянный множитель характеристики.","Permanent multiplier for this stat.");
            bool reward=quoted.Product=="instant-reset";
            beforeCaption.text=reward?T("Награда","Reward"):T("Сейчас","Current");
            beforeAmount.text=reward?UpgradeEffect(quoted):Effect(quoted,quoted.Before);
            afterCaption.transform.parent.gameObject.SetActive(!reward&&!quoted.Max);
            afterCaption.text=T("После покупки","After purchase");
            afterAmount.text=Effect(quoted,quoted.After);
            purchaseStatus.text=PurchaseStatus(shortage);
            LowerWindowLayout.Bounds(purchaseDescription.rectTransform,.245f,purchaseStatus.text.Length>0?.55f:.43f,.965f,.79f);
            confirmLabel.text=quoted.Max?T("Максимум","Maximum"):T("Купить за ","Buy for ")+Exact(quoted.Price);
        }
        string PurchaseStatus(long shortage)=>!string.IsNullOrEmpty(error)?ErrorText(error):quoted.Max?ErrorText("ShopMax")
            :!quoted.Unlocked?LockedHint(quoted.Product):shortage>0?T("Не хватает: ","Missing: ")+Exact(shortage):"";

        static bool IsStatProduct(string product)=>product=="str"||product=="vit"||product=="agi"||product=="dex";
        static bool IsCompactPurchaseProduct(string product)=>
            IsStatProduct(product)||product=="offline"||product=="carry"||IsFindProduct(product);

        void BuildCompactPurchaseBody()
        {
            compactPurchaseBody=Node("CompactPurchaseDetails",confirm.transform.parent);
            Fill(compactPurchaseBody);
            compactPurchaseBody.SetAsFirstSibling();
            var socket=Picture("Socket",compactPurchaseBody,Art("icon_socket"),true);
            LowerWindowLayout.Bounds(socket.rectTransform,.07f,.71f,.25f,.93f);
            compactPurchaseIcon=Picture("Product",socket.transform,null);
            LowerWindowLayout.Bounds(compactPurchaseIcon.rectTransform,.11f,.08f,.89f,.92f);
            compactPurchaseTitle=PurchaseLabel(compactPurchaseBody,"Title",62,.29f,.81f,.94f,.95f);
            compactPurchaseTitle.color=new Color32(64,30,14,255);
            DisplayTypography.Apply(compactPurchaseTitle,false);
            compactPurchaseLevel=PurchaseLabel(compactPurchaseBody,"Level",38,.29f,.715f,.94f,.81f);

            compactEffect=Picture("Effect",compactPurchaseBody,Art("icon_socket"),true).rectTransform;
            compactPurchaseEffect=PurchaseLabel(compactEffect,"Multiplier",77,.04f,.34f,.96f,.95f);
            compactPurchaseEffect.alignment=TextAlignmentOptions.Center;
            DisplayTypography.Apply(compactPurchaseEffect,false);
            compactPurchaseCaption=PurchaseLabel(compactEffect,"Caption",36,.045f,.035f,.955f,.35f);
            compactPurchaseCaption.alignment=TextAlignmentOptions.Center;

            compactWallet=Node("Wallet",compactPurchaseBody);
            var crystal=Picture("Crystal",compactWallet,catalog.Sprite("crystal"));
            LowerWindowLayout.Bounds(crystal.rectTransform,.015f,.05f,.095f,.95f);
            compactPurchaseBalance=PurchaseLabel(compactWallet,"Balance",36,.115f,0,.99f,1);
            compactPurchaseStatus=PurchaseLabel(compactPurchaseBody,"Status",32,.07f,.24f,.93f,.32f);
            compactPurchaseStatus.color=new Color32(141,43,30,255);
            compactPurchaseStatus.alignment=TextAlignmentOptions.Center;
        }

        void SetCompactPurchaseLayout(bool compact,bool needsCrystals)
        {
            if(!compact&&!compactPurchaseLayout)return;
            var card=(RectTransform)confirm.transform.parent;
            var cancel=(RectTransform)ButtonAt(cancelLabel).transform;
            if(compact!=compactPurchaseLayout)
            {
                var skin=card.GetComponent<Image>();
                skin.overrideSprite=compact?Resources.Load<Sprite>("Tutorial/parchment"):null;
                confirmLabel.enableAutoSizing=compact;
                confirmLabel.fontSizeMin=24;
                confirmLabel.fontSizeMax=46;
                confirmLabel.fontSize=compact?46:34;
                compactPurchaseLayout=compact;
            }
            if(compact)
            {
                LowerWindowLayout.Bounds(card,.08f,needsCrystals?.345f:.365f,.92f,needsCrystals?.685f:.65f);
                LowerWindowLayout.Bounds((RectTransform)confirm.transform,.055f,.065f,.575f,.23f);
                LowerWindowLayout.Bounds(cancel,.605f,.065f,.945f,.23f);
                LowerWindowLayout.Bounds((RectTransform)packShortcut.transform,.18f,.245f,.82f,.36f);
            }
            else
            {
                LowerWindowLayout.Bounds(card,.055f,.29f,.945f,.73f);
                LowerWindowLayout.Bounds((RectTransform)confirm.transform,.06f,.08f,.49f,.23f);
                LowerWindowLayout.Bounds(cancel,.51f,.08f,.94f,.23f);
                LowerWindowLayout.Bounds((RectTransform)packShortcut.transform,.18f,.25f,.82f,.36f);
            }
        }

        void RenderCompactPurchase(long current,long shortage)
        {
            if(compactPurchaseBody==null)BuildCompactPurchaseBody();
            compactPurchaseBody.gameObject.SetActive(true);
            bool needsCrystals=shortage>0;
            SetCompactPurchaseLayout(true,needsCrystals);
            LowerWindowLayout.Bounds(compactEffect,.065f,needsCrystals?.505f:.43f,.935f,.69f);
            LowerWindowLayout.Bounds(compactWallet,.085f,needsCrystals?.435f:.33f,.925f,needsCrystals?.503f:.42f);
            LowerWindowLayout.Bounds(compactPurchaseStatus.rectTransform,.07f,needsCrystals?.365f:.24f,.93f,needsCrystals?.435f:.33f);
            string product=quoted.Product;
            bool finds=IsFindProduct(product),stat=IsStatProduct(product);
            compactPurchaseIcon.sprite=ProductIcon(product);
            compactPurchaseTitle.text=GameLocalization.Text("shop.compact.confirm."+(finds?"finds":product));
            compactPurchaseLevel.text=finds?Name(product):quoted.Max?T("Максимум","Maximum"):
                string.Format(GameLocalization.Text("shop.compact.confirm.level"),quoted.Level,quoted.Level+1);
            string separator=UiNumber.Culture(GameLocalization.Language).NumberFormat.NumberDecimalSeparator;
            string Preview(string value)=>Effect(quoted,stat?value.Replace(".",separator):value);
            string before=Preview(quoted.Before);
            compactPurchaseEffect.text=quoted.Max?before:before+" → <color=#146C32>"+Preview(quoted.After)+"</color>";
            string caption=stat?"multiplier":finds?"chance":product+".effect";
            compactPurchaseCaption.text=GameLocalization.Text("shop.compact.confirm."+caption);
            bool canBuy=quoted.Unlocked&&!quoted.Max&&!needsCrystals;
            string balanceKey=canBuy?"shop.compact.confirm.remaining":"shop.compact.confirm.balance";
            compactPurchaseBalance.text=string.Format(GameLocalization.Text(balanceKey),Exact(canBuy?current-quoted.Price:current));
            compactPurchaseStatus.text=PurchaseStatus(shortage);
            confirmLabel.text=quoted.Max?T("Максимум","Maximum"):T("Купить за ","Buy for ")+Exact(quoted.Price);
            cancelLabel.text=GameLocalization.Text("shop.compact.confirm.cancel");
        }

        public static string Exact(long value)=>value.ToString(CultureInfo.InvariantCulture);
        public static string Wallet(long value)=>UiNumber.Format(IBM.Domain.GameNumber.FromInt64(value));
        public void OpenWallet()
        {
            walletDetails=true;packages=false;abandonConfirmation=false;quoted=null;error=null;
            confirmation.gameObject.SetActive(true);confirmation.SetAsLastSibling();RefreshView(false);
        }
        public void Rebuild()
        {
            foreach(var rect in new[]{window,confirmation,offlineWindow,storefront})
                if(rect!=null){rect.gameObject.SetActive(false);if(UnityEngine.Application.isPlaying)Destroy(rect.gameObject);else DestroyImmediate(rect.gameObject);}
            priceIcons=null;confirmCrystal=null;storefront=null;purchaseBody=null;compactPurchaseBody=null;compactPurchaseLayout=false;Build();visualVersion=CurrentVisualVersion;Wire();
        }
        Image Picture(string name,Transform parent,Sprite sprite,bool sliced=false)
        {
            var image=Node(name,parent).gameObject.AddComponent<Image>();image.sprite=sprite;
            image.type=sliced?Image.Type.Sliced:Image.Type.Simple;image.preserveAspect=!sliced;image.raycastTarget=false;return image;
        }
        static void Box(RectTransform rect,float x,float y,float w,float h,float pw,float ph)
            =>LowerWindowLayout.Bounds(rect,x/pw,1-(y+h)/ph,(x+w)/pw,1-y/ph);
        TMP_Text TextBox(string name,Transform parent,int size,float x,float y,float w,float h,float pw,float ph)
        {
            var text=Label(parent,size);text.name=name;Box(text.rectTransform,x,y,w,h,pw,ph);
            text.alignment=TextAlignmentOptions.MidlineLeft;text.enableAutoSizing=true;text.fontSizeMax=size;text.fontSizeMin=26;
            text.textWrappingMode=TextWrappingModes.Normal;return text;
        }
        public void EnsurePriceIcons()
        {
            if(buyButtons==null)return;
            if(priceIcons==null||priceIcons.Length!=buyButtons.Length)priceIcons=new Image[buyButtons.Length];
            for(int i=0;i<buyButtons.Length;i++)
            {
                if(priceIcons[i]==null)priceIcons[i]=Picture("PriceCrystal",buyButtons[i].transform,catalog.Sprite("crystal"));
                LowerWindowLayout.Bounds(priceIcons[i].rectTransform,.68f,.16f,.91f,.84f);
                LowerWindowLayout.Bounds(rowLabels[i].rectTransform,.08f,.08f,.67f,.92f);
            }
            EnsureConfirmCrystal();
        }
        void EnsureConfirmCrystal()
        {
            if(confirm==null)return;
            if(confirmCrystal==null)confirmCrystal=Picture("PriceCrystal",confirm.transform,catalog.Sprite("crystal"));
            LowerWindowLayout.Bounds(confirmCrystal.rectTransform,.76f,.24f,.89f,.76f);
            LowerWindowLayout.Bounds(confirmLabel.rectTransform,.08f,.08f,.72f,.92f);
        }
        static int ProductCount => IBM.Domain.ShopCatalog.Products.Count;
        static bool IsUnavailableProduct(string id)=>id=="appearance"||id=="auto-power";
        const int DisabledShopRowCount=2;
        const float TreasuryRowHeight=154;
        const float UpgradeSectionsTop=64+TreasuryRowHeight+16;
        static float ContentHeight => UpgradeSectionsTop + (ProductCount>6?1276:1194) + Math.Max(0,ProductCount-6-DisabledShopRowCount)*248;
        Sprite ProductIcon(string id)
        {
            switch(id)
            {
                case "offline": return Art("icon_clock");
                case "carry": return Art("icon_carry");
                case "appearance": return StoreArt("upgrade");
                case "rare": return Resources.Load<Sprite>("FindsIcons/rare");
                case "epic": return Resources.Load<Sprite>("FindsIcons/epic");
                case "legendary": return Resources.Load<Sprite>("FindsIcons/legendary");
                case "unique": return Resources.Load<Sprite>("FindsIcons/unique");
                case "auto-power": return Art("icon_check");
                case "auto-sell": return StoreArt("auto_sell");
                case "instant-reset": return catalog.Sprite("reset");
                default: return catalog.Sprite(id);
            }
        }
        void BuildVisualContent()
        {
            var wallet=Picture("Wallet",window,Art("wallet_chip"),true);wallet.raycastTarget=true;
            LowerWindowLayout.Bounds(wallet.rectTransform,.635f,.885f,.975f,.98f);
            walletButton=wallet.gameObject.AddComponent<Button>();walletButton.targetGraphic=wallet;
            var crystal=Picture("Crystal",wallet.transform,catalog.Sprite("crystal"));LowerWindowLayout.Bounds(crystal.rectTransform,.035f,.12f,.20f,.88f);
            balance=Label(wallet.transform,44);balance.color=Color.white;LowerWindowLayout.Bounds(balance.rectTransform,.23f,.1f,.95f,.9f);
            balance.enableAutoSizing=true;balance.fontSizeMin=30;balance.fontSizeMax=44;
            var icon=Picture("ShopIcon",heading,StoreArt("upgrades_tab"));
            var viewport=Node("Viewport",window);LowerWindowLayout.Bounds(viewport,.025f,.025f,.975f,.85f);
            viewport.gameObject.AddComponent<Image>().color=Color.clear;viewport.gameObject.AddComponent<RectMask2D>();
            shopContent=Node("Content",viewport);shopContent.anchorMin=new Vector2(0,1);shopContent.anchorMax=Vector2.one;shopContent.pivot=new Vector2(.5f,1);shopContent.sizeDelta=new Vector2(0,ContentHeight);
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=shopContent;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
            var scrollbar=Node("GoldScrollbar",window);LowerWindowLayout.Bounds(scrollbar,.978f,.025f,.995f,.85f);BindGoldScrollbar(scroll,scrollbar);
            buyButtons=new Button[ProductCount];rowLabels=new TMP_Text[ProductCount];productNames=new TMP_Text[ProductCount];levels=new TMP_Text[ProductCount];effects=new TMP_Text[ProductCount];statuses=new TMP_Text[ProductCount];cards=new Image[ProductCount];
            float[] sectionY=ProductCount>6?new[]{0f,UpgradeSectionsTop,UpgradeSectionsTop+570,UpgradeSectionsTop+865,UpgradeSectionsTop+1190}:new[]{0f,UpgradeSectionsTop,UpgradeSectionsTop+570,UpgradeSectionsTop+865};
            sectionLabels=new TMP_Text[sectionY.Length];
            for(int i=0;i<sectionY.Length;i++)sectionLabels[i]=TextBox("Section_"+i,shopContent,36,12,sectionY[i],1120,64,1146,ContentHeight);
            for(int i=0;i<ProductCount;i++)
            {
                bool small=i<4;float w=small?550:1120,h=i==4?196:234;
                float x=small?12+(i%2)*568:12,y=small?80+(i/2)*252:i==4?645:i==5?935:1266+(i-6)*248;
                var card=Picture("Card_"+IBM.Domain.ShopCatalog.Products[i],shopContent,Art("card_normal"),true);cards[i]=card;Box(card.rectTransform,x,UpgradeSectionsTop+y,w,h,1146,ContentHeight);
                var socket=Picture("IconSocket",card.transform,Art("icon_socket"),true);float iconSide=small?140:h-36;
                Box(socket.rectTransform,17,16,iconSide,iconSide,w,h);
                var square=socket.gameObject.AddComponent<AspectRatioFitter>();
                square.aspectMode=AspectRatioFitter.AspectMode.WidthControlsHeight;square.aspectRatio=1;
                float textLeft=17+iconSide+18;
                var picture=Picture("Icon",socket.transform,ProductIcon(IBM.Domain.ShopCatalog.Products[i]));LowerWindowLayout.Bounds(picture.rectTransform,.08f,.08f,.92f,.92f);
                productNames[i]=TextBox("Name",card.transform,small?40:48,textLeft,small?16:12,small?440-textLeft:998-textLeft,small?64:h-110,w,h);
                DisplayTypography.Apply(productNames[i],false);
                var chip=Picture("LevelChip",card.transform,Art("level_chip"),true);
                Box(chip.rectTransform,w-104,small?25:18,82,52,w,h);levels[i]=Label(chip.transform,30);
                effects[i]=TextBox("Effect",card.transform,small?36:46,textLeft,small?86:h-96,small?530-textLeft:500-textLeft,small?60:84,w,h);
                statuses[i]=TextBox("Status",card.transform,small?28:36,small?20:512,small?156:h-100,small?292:366,small?70:92,w,h);
                if(!small)statuses[i].alignment=TextAlignmentOptions.MidlineRight;
                buyButtons[i]=MakeButton("Buy_"+IBM.Domain.ShopCatalog.Products[i],card.transform,out rowLabels[i]);
                Box((RectTransform)buyButtons[i].transform,w-224,h-80,202,68,w,h);
                rowLabels[i].enableAutoSizing=true;rowLabels[i].fontSizeMax=34;rowLabels[i].fontSizeMin=26;
                if(IBM.Domain.ShopCatalog.Products[i]=="auto-sell")BuildAutoSellInput(card.transform,w,h);
                if(IsUnavailableProduct(IBM.Domain.ShopCatalog.Products[i]))
                {card.gameObject.SetActive(false);buyButtons[i].interactable=false;}
            }
            var off=MakeButton("OpenOfflineReward",shopContent,out offlineOpenLabel);off.image.sprite=Art("card_reward_row");Box((RectTransform)off.transform,12,ContentHeight-270,1120,106,1146,ContentHeight);
            var packs=MakeButton("CrystalPackages",shopContent,out packagesLabel);
            packs.image.sprite=Art("card_normal");
            Box((RectTransform)packs.transform,12,64,1120,TreasuryRowHeight,1146,ContentHeight);
            var chest=Picture("Chest",packs.transform,StoreArt("chest"));
            LowerWindowLayout.Bounds(chest.rectTransform,.025f,.12f,.15f,.88f);
            packagesLabel.fontSize=44;
            packagesLabel.fontStyle=FontStyles.Bold;
            packagesLabel.alignment=TextAlignmentOptions.MidlineLeft;
            LowerWindowLayout.Bounds(packagesLabel.rectTransform,.17f,.48f,.72f,.90f);
            treasurySubtitle=Label(packs.transform,30);
            treasurySubtitle.alignment=TextAlignmentOptions.MidlineLeft;
            LowerWindowLayout.Bounds(treasurySubtitle.rectTransform,.17f,.12f,.72f,.49f);
            var face=Picture("OpenFace",packs.transform,Resources.Load<Sprite>("InfoPopup/button_gold"),true);
            LowerWindowLayout.Bounds(face.rectTransform,.785f,.19f,.975f,.81f);
            treasuryAction=Label(face.transform,35);
            ReflowContent();
        }
        TMP_Text ModalHeading(RectTransform card)
        {
            var header=Picture("Header",card,Resources.Load<Sprite>("InfoPopup/header_blue"),true);
            LowerWindowLayout.Bounds(header.rectTransform,.01f,.85f,.99f,.99f);
            var text=Label(header.transform,44);text.color=Color.white;DisplayTypography.Apply(text,true);text.enableAutoSizing=true;text.fontSizeMin=30;text.fontSizeMax=44;
            LowerWindowLayout.Bounds(text.rectTransform,.04f,.12f,.96f,.88f);return text;
        }
        public void ReflowContent()
        {
            if(shopContent==null)return;float width=((RectTransform)shopContent.parent).rect.width;
            if(width>0&&!Mathf.Approximately(shopContent.sizeDelta.y,ContentHeight*width/1146))shopContent.sizeDelta=new Vector2(0,ContentHeight*width/1146);
        }
        void RenderVisualContent()
        {
            sectionLabels[0].text=T("НАГРАДЫ И КРИСТАЛЛЫ","REWARDS AND CRYSTALS");
            sectionLabels[1].text=T("ПОСТОЯННЫЕ ХАРАКТЕРИСТИКИ","PERMANENT STATS");
            sectionLabels[2].text=T("ПОСТОЯННЫЕ УЛУЧШЕНИЯ","PERMANENT UPGRADES");
            sectionLabels[3].text=T("ГАРАНТИРОВАННЫЙ ПЕРЕНОС","EQUIPMENT CARRYOVER");
            if(ProductCount>6)sectionLabels[4].text=T("УДАЧА И ПРИКЛЮЧЕНИЯ","FORTUNE AND ADVENTURE");
            for(int i=0;i<ProductCount;i++)
            {
                string product=IBM.Domain.ShopCatalog.Products[i];
                if(IsUnavailableProduct(product)){cards[i].gameObject.SetActive(false);continue;}
                var q=port.QuoteShop(product);if(q==null)continue;
                balance.text=Wallet(q.Balance);productNames[i].text=Name(q.Product);levels[i].text=q.Cap==int.MaxValue?"":q.Level+"/"+q.Cap;
                if(i>=4)levels[i].transform.parent.gameObject.SetActive(q.Cap!=int.MaxValue);
                effects[i].text=UpgradeEffect(q);
                long shortage=q.Price>q.Balance?q.Price-q.Balance:0;
                statuses[i].text=q.Max?(IsFindProduct(product)?GameLocalization.Text("shop.finds.owned"):T("Максимум","Maximum")):!q.Unlocked?LockedHint(q.Product):shortage>0?T("Не хватает: ","Missing: ")+Exact(shortage):i==4?T("Со следующего отсутствия","From your next absence"):i==5?T("Выбранная экипировка сохранится","Keep your selected equipment"):T("Постоянный бонус","Permanent bonus");
                if(NewProduct(q.Product)&&q.Unlocked&&!q.Max&&shortage==0)
                    statuses[i].text=GameLocalization.Text("shop.product."+q.Product+".description");
                statuses[i].fontSizeMin=22;
                statuses[i].color=q.Max?new Color(.12f,.46f,.3f):shortage>0&&q.Unlocked?new Color(.65f,.22f,.18f):catalog.ink;
                rowLabels[i].text=q.Max?(IsFindProduct(product)?GameLocalization.Text("shop.finds.owned"):T("МАКС","MAX")):!q.Unlocked?T("Закрыто","Locked"):Exact(q.Price);
                bool recallSwitch=IsRecallSwitch(q);
                if(recallSwitch){rowLabels[i].text=RecallAction(q);statuses[i].text=T("Можно переключать бесплатно","Switch at any time");}
                bool showPrice=!q.Max&&q.Unlocked;
                priceIcons[i].gameObject.SetActive(showPrice);
                LowerWindowLayout.Bounds(rowLabels[i].rectTransform,.08f,.08f,showPrice?.67f:.92f,.92f);
                buyButtons[i].interactable=(!q.Max||recallSwitch)&&q.Unlocked;
                buyButtons[i].image.sprite=!buyButtons[i].interactable?Art("button_disabled"):Resources.Load<Sprite>("InfoPopup/button_gold");
                cards[i].sprite=!buyButtons[i].interactable?Art("card_muted"):Art("card_normal");
                if(product=="auto-sell")RenderAutoSell(q,i);
                if(i>=6)
                {
                    int compactIndex=0;
                    for(int j=6;j<i;j++)if(!IsUnavailableProduct(IBM.Domain.ShopCatalog.Products[j]))compactIndex++;
                    float w=1120,h=i==4?196:234;
                    Box(cards[i].rectTransform,12,UpgradeSectionsTop+1266+compactIndex*248,w,h,1146,ContentHeight);
                }
            }
        }
        void BuildAutoSellInput(Transform parent,float width,float height)
        {
            autoSellHint=TextBox("AutoSellHint",parent,30,233,76,850,66,width,height);
            autoSellHint.fontSizeMin=24;
            autoSellHint.raycastTarget=true;
            var information=autoSellHint.gameObject.AddComponent<Button>();information.targetGraphic=autoSellHint;
            information.onClick.AddListener(()=>InformationPopup.Ensure(view,catalog).Show("shop:auto-sell",()=>
                new InformationContent(Name("auto-sell"),GameLocalization.Text("shop.product.auto-sell.description"),ProductIcon("auto-sell"))));
            var face=Picture("AutoSellLevel",parent,Art("level_chip"),true);
            face.raycastTarget=true;
            Box(face.rectTransform,780,140,310,70,width,height);
            autoSellLevel=face.gameObject.AddComponent<TMP_InputField>();
            autoSellLevel.targetGraphic=face;
            var viewport=Node("TextArea",face.transform);
            LowerWindowLayout.Bounds(viewport,.06f,.08f,.94f,.92f);
            viewport.gameObject.AddComponent<RectMask2D>();
            autoSellLevel.textViewport=viewport;
            var value=Label(viewport,38);value.alignment=TextAlignmentOptions.Center;
            autoSellLevel.textComponent=value;
            autoSellLevel.contentType=TMP_InputField.ContentType.IntegerNumber;
            autoSellLevel.characterValidation=TMP_InputField.CharacterValidation.Digit;
            autoSellLevel.characterLimit=10;
            autoSellLevel.lineType=TMP_InputField.LineType.SingleLine;
            autoSellLevel.onEndEdit.AddListener(SaveAutoSellLevel);
        }
        void SaveAutoSellLevel(string value)
        {
            if(!(port is IAutoSellSettingsPort settings))return;
            if(!int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out int level))
            {autoSellLevel.SetTextWithoutNotify(Exact(port.QuoteShop("auto-sell").AutoSellBelowLevel));return;}
            try
            {
                var result=settings.SetAutoSellLevel(level);
                autoSellError=result.Status==CommandStatus.Applied||result.Status==CommandStatus.AlreadyApplied?null:result.Reason;
            }
            catch(Exception e)when(e is System.IO.IOException||e is UnauthorizedAccessException||e is SaveRecoveryRequiredException)
            {autoSellError=e is SaveRecoveryRequiredException?"RecoveryRequired":"SaveUnavailable";}
            autoSellLevel.SetTextWithoutNotify(Exact(port.QuoteShop("auto-sell").AutoSellBelowLevel));
            RefreshView(false);
        }
        void RenderAutoSell(ShopQuote quote,int index)
        {
            autoSellLevel.gameObject.SetActive(quote.Max);
            buyButtons[index].gameObject.SetActive(!quote.Max);
            levels[index].transform.parent.gameObject.SetActive(false);
            Box(productNames[index].rectTransform,233,12,640,62,1120,234);
            Box(statuses[index].rectTransform,885,20,205,46,1120,234);
            statuses[index].alignment=TextAlignmentOptions.MidlineRight;
            statuses[index].fontSizeMax=30;
            bool enabled=quote.Max && quote.AutoSellBelowLevel>0;
            statuses[index].text=quote.Max?GameLocalization.Text(enabled?"shop.auto-sell.enabled":"shop.auto-sell.disabled"):"";
            statuses[index].color=enabled?new Color(.12f,.46f,.3f):catalog.ink;
            autoSellHint.text=autoSellError==null?GameLocalization.Text("shop.auto-sell.summary"):ErrorText(autoSellError);
            autoSellHint.color=autoSellError==null?catalog.ink:new Color(.65f,.22f,.18f);
            Box(effects[index].rectTransform,233,150,530,64,1120,234);
            effects[index].fontSizeMax=34;
            effects[index].fontSizeMin=24;
            effects[index].text=GameLocalization.Text(quote.Max?"shop.auto-sell.level.hint":"shop.auto-sell.after-purchase");
            if(!quote.Max)return;
            autoSellLevel.interactable=port is IAutoSellSettingsPort;
            if(!autoSellLevel.isFocused)autoSellLevel.SetTextWithoutNotify(Exact(quote.AutoSellBelowLevel));
            cards[index].sprite=Art("card_normal");
        }
    }
}
