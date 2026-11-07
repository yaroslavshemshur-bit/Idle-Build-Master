using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed partial class ShopPanel
    {
        struct Offer
        {
            public readonly string art, ru, en, ruDetail, enDetail;
            public readonly int crystals, dollars;
            public Offer(string art, string ru, string en, int crystals, int dollars, string ruDetail, string enDetail)
            {
                this.art = art; this.ru = ru; this.en = en; this.crystals = crystals; this.dollars = dollars;
                this.ruDetail = ruDetail; this.enDetail = enDetail;
            }
        }

        static readonly Offer[] CrystalOffers =
        {
            new Offer("shards", "Горсть самоцветов", "Handful of gems", 500, 5, "", ""),
            new Offer("pouch", "Кошель старателя", "Prospector’s purse", 1100, 10, "+100 в подарок", "Includes 100 bonus gems"),
            new Offer("sack", "Мешок самоцветов", "Gem satchel", 2250, 20, "+250 в подарок", "Includes 250 bonus gems"),
            new Offer("chest", "Сундук гильдии", "Guild chest", 6500, 50, "+1 500 в подарок", "Includes 1,500 bonus gems"),
            new Offer("coffer", "Королевская казна", "Royal treasury", 15000, 100, "+5 000 в подарок", "Includes 5,000 bonus gems")
        };
        static readonly Offer[] BundleOffers =
        {
            new Offer("pouch", "Набор странника", "Wayfarer’s pack", 500, 10, "Сила ×1,5 · Опыт ×1,5", "Strength ×1.5 · EXP ×1.5"),
            new Offer("chest", "Набор героя", "Hero’s pack", 1000, 20, "Сила ×2 · Опыт ×2", "Strength ×2 · EXP ×2"),
            new Offer("coffer", "Набор легенды", "Legend’s pack", 2000, 40, "Сила ×3 · Опыт ×3", "Strength ×3 · EXP ×3")
        };
        static readonly Color[] RelicFields = {
            new Color32(40,91,125,255), new Color32(97,63,117,255),
            new Color32(139,85,42,255), new Color32(43,99,98,255)
        };
        static readonly Color[] RelicEdges = {
            new Color32(115,206,230,255), new Color32(207,156,231,255),
            new Color32(255,201,103,255), new Color32(137,221,198,255)
        };
        public RectTransform storefront;
        Button chestButton,noAdsPurchase,noAdsRestore;
        TMP_Text noAdsPrice,noAdsDescription;
        TMP_Text storeHeading, gemsTabLabel, bundlesTabLabel;
        RectTransform storeRows;

        static Sprite StoreArt(string name) => Resources.Load<Sprite>("CrystalStore/" + name);

        void EnsureStoreEntry()
        {
            var layout = view.GetComponent<UnifiedCombatHeaderLayout>();
            if (layout == null || layout.settings == null) return;
            if (layout.chest == null)
            {
                layout.chest = Node("CrystalStoreButton", layout.settings.parent);
                var skin = layout.settings.GetComponent<Image>();
                var plate = layout.chest.gameObject.AddComponent<Image>();
                plate.sprite = skin.overrideSprite; plate.type = skin.type; plate.pixelsPerUnitMultiplier = skin.pixelsPerUnitMultiplier;
                chestButton = layout.chest.gameObject.AddComponent<Button>(); chestButton.targetGraphic = plate;
                var icon = Picture("Chest", layout.chest, StoreArt("chest"));
                LowerWindowLayout.Bounds(icon.rectTransform,.17f,.17f,.83f,.83f);
                layout.Apply();
            }
            chestButton = layout.chest.GetComponent<Button>();
            chestButton.onClick.RemoveListener(OpenStore); chestButton.onClick.AddListener(OpenStore);
            var tabIcon = view.tabs[4].transform.Find("Icon")?.GetComponent<Image>();
            if (tabIcon != null) { tabIcon.sprite = StoreArt("upgrades_tab"); tabIcon.overrideSprite = tabIcon.sprite; tabIcon.preserveAspect = true; }
        }

        public void OpenStore()
        {
            OpenStore(false);
        }

        public void OpenBundles()
        {
            OpenStore(true);
        }

        void OpenStore(bool bundles)
        {
            if(view.resetFlow?.BlocksInput==true)return;
            CloseOverlays(); quoted = null; packages = true; walletDetails = abandonConfirmation = false;
            confirm.gameObject.SetActive(false);
            if (storefront == null) BuildStore();
            storefront.gameObject.SetActive(true); storefront.SetAsLastSibling(); ShowOffers(bundles);
        }

        void BuildStore()
        {
            storefront = Modal("CrystalStore",out var card);
            BuildTreasuryChrome(card);
        }

        void ShowOffers(bool bundles)
        {
            UpdateTreasuryChrome(bundles);
            for (int i = storeRows.childCount - 1; i >= 0; i--)
            {
                var child = storeRows.GetChild(i).gameObject; child.SetActive(false);
                if (UnityEngine.Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
            noAdsPurchase=null;noAdsRestore=null;noAdsPrice=null;noAdsDescription=null;
            dailyFree=dailyAd=dailyAbandon=null;dailyFreeText=dailyAdText=dailyState=dailyTimer=null;
            float units=bundles?3:1;
            offersRoot=Node("Offers",storeRows);DesignRect(offersRoot,0,0,374*units,644*units);
            if(!bundles)BuildDailyTiles(units);
            storeScroll.StopMovement();storeScroll.verticalNormalizedPosition=1;
            if(bundles)
            {
                for(int i=0;i<BundleOffers.Length;i++) RelicRow(i);
                RelicRow(BundleOffers.Length);
                return;
            }
            for(int i=0;i<CrystalOffers.Length;i++) MosaicTile(i);
        }
        void RelicRow(int index)
        {
            bool pass=index==BundleOffers.Length;
            var offer=pass?default:BundleOffers[index];
            string art=pass?"ad-shield":offer.art;
            var frame=Picture("Offer_"+art,offersRoot,Art("card_normal"),true);
            float step=1f/(BundleOffers.Length+1);
            LowerWindowLayout.Bounds(frame.rectTransform,0,1-(index+1)*step+.006f,1,1-index*step-.006f);
            var border=Picture("RarityBorder",frame.transform,Resources.Load<Sprite>("InfoPopup/panel_cream"),true);
            border.color=RelicEdges[index];
            LowerWindowLayout.Bounds(border.rectTransform,.009f,.02f,.991f,.98f);
            var field=Picture("RarityField",border.transform,border.sprite,true);
            field.color=RelicFields[index];
            LowerWindowLayout.Bounds(field.rectTransform,.007f,.016f,.993f,.984f);
            var artImage=Picture("Illustration",field.transform,StoreArt(art));
            LowerWindowLayout.Bounds(artImage.rectTransform,.014f,.08f,.276f,.92f);
            string tier=pass?T("ПРОПУСК","PASS"):index==0?T("РЕДКИЙ","RARE"):index==1?T("ЭПИЧЕСКИЙ","EPIC"):T("ЛЕГЕНДАРНЫЙ","LEGENDARY");
            StoreText(field.transform,tier,31,.295f,.75f,.97f,.95f,RelicEdges[index],false);
            StoreText(field.transform,pass?T("Без рекламы","Ad-free"):T(offer.ru,offer.en),56,.295f,.51f,.97f,.78f,Color.white,true);
            if(pass)
            {
                noAdsDescription=StoreText(field.transform,"",33,.295f,.28f,.98f,.51f,Color.white,false);
                RelicBadge(field.transform,T("Навсегда","Permanent"),.295f,.65f);
            }
            else
            {
                string amount=offer.crystals.ToString("N0",System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');
                StoreText(field.transform,amount,63,.295f,.26f,.51f,.55f,new Color32(255,219,138,255),true);
                StoreText(field.transform,T("кристаллов","crystals"),33,.515f,.27f,.91f,.51f,Color.white,false);
                string multiplier=index==0?T("1,5","1.5"):index==1?"2":"3";
                RelicBadge(field.transform,T("Сила ×","STR ×")+multiplier,.295f,.495f);
                RelicBadge(field.transform,T("Опыт ×","EXP ×")+multiplier,.505f,.705f);
            }
            var price=Picture("Price",field.transform,Resources.Load<Sprite>("InfoPopup/button_gold"),true);
            LowerWindowLayout.Bounds(price.rectTransform,.745f,.085f,.972f,.30f);
            var fit=price.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode=AspectRatioFitter.AspectMode.WidthControlsHeight;fit.aspectRatio=2.45f;
            var caption=Label(price.transform,45);DisplayTypography.Apply(caption,false);
            caption.text=pass?"$20":"$"+offer.dollars;
            if(pass)
            {
                noAdsPrice=caption;noAdsPurchase=price.gameObject.AddComponent<Button>();
                price.raycastTarget=true;noAdsPurchase.targetGraphic=price;noAdsPurchase.onClick.AddListener(BuyNoAds);
                noAdsRestore=MakeButton("RestoreNoAds",field.transform,out var restoreLabel);
                LowerWindowLayout.Bounds((RectTransform)noAdsRestore.transform,.66f,.74f,.975f,.95f);
                restoreLabel.text=T("Восстановить","Restore");restoreLabel.fontSize=28;
                noAdsRestore.onClick.AddListener(RestoreNoAds);
                RefreshNoAdsOffer();
            }
        }

        void RefreshNoAdsOffer()
        {
            if(noAdsPurchase==null || noAdsPrice==null || noAdsRestore==null)return;
            noAdsPurchase.interactable=CanBuyNoAds && !OwnsNoAds;
            noAdsDescription.text=string.IsNullOrEmpty(NoAdsStatus)?T("Получайте награды без роликов","Claim rewards without videos"):NoAdsStatus;
            noAdsPrice.text=OwnsNoAds?T("Куплено","Owned"):"$20";
            noAdsRestore.gameObject.SetActive(CanRestoreNoAds && !OwnsNoAds);
        }

        void RelicBadge(Transform parent,string value,float left,float right)
        {
            var badge=Picture("Bonus",parent,Resources.Load<Sprite>("InfoPopup/panel_cream"),true);
            badge.color=new Color32(62,52,65,255);
            LowerWindowLayout.Bounds(badge.rectTransform,left,.065f,right,.245f);
            var label=Label(badge.transform,32);label.text=value;label.color=Color.white;
            label.enableAutoSizing=true;label.fontSizeMin=23;label.fontSizeMax=32;
        }

        TMP_Text StoreText(Transform parent,string value,int size,float x0,float y0,float x1,float y1,Color color,bool bold)
        {
            var text = Label(parent,size); LowerWindowLayout.Bounds(text.rectTransform,x0,y0,x1,y1);
            text.text = value; text.color = color; text.enableAutoSizing = true; text.fontSizeMax = size; text.fontSizeMin = 30;
            text.alignment = TextAlignmentOptions.MidlineLeft; if (bold) DisplayTypography.Apply(text,true);
            return text;
        }
    }
}
