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
        static readonly Color[] OfferColors =
        {
            new Color(.20f,.40f,.43f), new Color(.17f,.31f,.50f), new Color(.32f,.24f,.51f),
            new Color(.49f,.28f,.13f), new Color(.46f,.19f,.34f)
        };
        public RectTransform storefront;
        Button chestButton;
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
            if (tabIcon != null) { tabIcon.sprite = StoreArt("upgrade"); tabIcon.overrideSprite = tabIcon.sprite; tabIcon.preserveAspect = true; }
        }

        public void OpenStore()
        {
            if(view.resetFlow?.BlocksInput==true)return;
            CloseOverlays(); quoted = null; packages = true; walletDetails = abandonConfirmation = false;
            confirm.gameObject.SetActive(false);
            if (storefront == null) BuildStore();
            storefront.gameObject.SetActive(true); storefront.SetAsLastSibling(); ShowOffers(false);
        }

        void BuildStore()
        {
            storefront = Modal("CrystalStore",out var card);
            LowerWindowLayout.Bounds(card,.035f,.06f,.965f,.94f);
            storeHeading = ModalHeading(card);
            var header = (RectTransform)storeHeading.transform.parent;
            LowerWindowLayout.Bounds(header,.012f,.90f,.988f,.989f);
            var close = MakeButton("CloseStore",header,out var closeText);
            close.image.sprite = Resources.Load<Sprite>("InfoPopup/button_close"); closeText.gameObject.SetActive(false);
            LowerWindowLayout.Bounds((RectTransform)close.transform,.865f,.19f,.966f,.81f);
            close.onClick.AddListener(() => storefront.gameObject.SetActive(false));
            var gems = MakeButton("GemOffers",card,out gemsTabLabel);
            var bundles = MakeButton("BundleOffers",card,out bundlesTabLabel);
            LowerWindowLayout.Bounds((RectTransform)gems.transform,.045f,.824f,.492f,.892f);
            LowerWindowLayout.Bounds((RectTransform)bundles.transform,.508f,.824f,.955f,.892f);
            gems.onClick.AddListener(() => ShowOffers(false)); bundles.onClick.AddListener(() => ShowOffers(true));
            storeRows = Node("Offers",card); LowerWindowLayout.Bounds(storeRows,.045f,.035f,.955f,.81f);
        }

        void ShowOffers(bool bundles)
        {
            var card=(RectTransform)storeRows.parent;
            var available=storefront.rect;
            if(available.height>0)
            {
                float fraction=Mathf.Min(.88f,available.width*(bundles?1.45f:2.12f)/available.height);
                LowerWindowLayout.Bounds(card,.035f,(1-fraction)*.5f,.965f,(1+fraction)*.5f);
            }
            storeHeading.text = T("Сокровищница","Treasury");
            gemsTabLabel.text = T("Кристаллы","Crystals"); bundlesTabLabel.text = T("Наборы","Bundles");
            gemsTabLabel.GetComponentInParent<Button>().image.sprite = Resources.Load<Sprite>(bundles ? "InfoPopup/panel_cream" : "InfoPopup/button_gold");
            bundlesTabLabel.GetComponentInParent<Button>().image.sprite = Resources.Load<Sprite>(bundles ? "InfoPopup/button_gold" : "InfoPopup/panel_cream");
            for (int i = storeRows.childCount - 1; i >= 0; i--)
            {
                var child = storeRows.GetChild(i).gameObject; child.SetActive(false);
                if (UnityEngine.Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
            var offers = bundles ? BundleOffers : CrystalOffers;
            for (int i = 0; i < offers.Length; i++)
            {
                var offer = offers[i]; float height = 1f / offers.Length;
                var row = Picture("Offer_" + offer.art,storeRows,Art("card_normal"),true);
                LowerWindowLayout.Bounds(row.rectTransform,0,1-(i+1)*height+.006f,1,1-i*height-.006f);
                var field = Picture("Color",row.transform,Resources.Load<Sprite>("InfoPopup/panel_cream"),true);
                field.color = OfferColors[bundles ? i+1 : i]; LowerWindowLayout.Bounds(field.rectTransform,.011f,.045f,.989f,.955f);
                var illustration = Picture("Art",row.transform,StoreArt(offer.art));
                LowerWindowLayout.Bounds(illustration.rectTransform,.025f,.11f,.26f,.89f);
                StoreText(row.transform,T(offer.ru,offer.en),54,.27f,.59f,.975f,.94f,Color.white,true);
                var quantity = offer.crystals.ToString("N0",System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');
                StoreText(row.transform,quantity + T(" кристаллов"," crystals"),46,.27f,.33f,.76f,.59f,new Color(1,.88f,.54f),true);
                StoreText(row.transform,T(offer.ruDetail,offer.enDetail),36,.27f,.07f,.74f,.33f,Color.white,false);
                var tag = Picture("Price",row.transform,Resources.Load<Sprite>("InfoPopup/button_gold"),true);
                LowerWindowLayout.Bounds(tag.rectTransform,.755f,.14f,.968f,.59f);
                var fit=tag.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode=AspectRatioFitter.AspectMode.WidthControlsHeight;fit.aspectRatio=2.25f;
                var price = Label(tag.transform,48); price.text = "$" + offer.dollars; DisplayTypography.Apply(price,false);
            }
        }
        void StoreText(Transform parent,string value,int size,float x0,float y0,float x1,float y1,Color color,bool bold)
        {
            var text = Label(parent,size); LowerWindowLayout.Bounds(text.rectTransform,x0,y0,x1,y1);
            text.text = value; text.color = color; text.enableAutoSizing = true; text.fontSizeMax = size; text.fontSizeMin = 30;
            text.alignment = TextAlignmentOptions.MidlineLeft; if (bold) DisplayTypography.Apply(text,true);
        }
    }
}
