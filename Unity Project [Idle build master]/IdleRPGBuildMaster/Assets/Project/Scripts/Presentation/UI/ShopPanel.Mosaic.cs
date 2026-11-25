using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed partial class ShopPanel
    {
        // Coordinates and font sizes share the 404 px design canvas of the approved mockup.
        const float MosaicWidth=404, MosaicHeight=794;
        RectTransform treasuryDesign;
        Image gemsFace,bundlesFace;
        static Color Ink(string hex)
        {
            ColorUtility.TryParseHtmlString("#"+hex,out var color);
            return color;
        }

        static void DesignRect(RectTransform rect,float x,float y,float width,float height)
        {
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
            rect.sizeDelta=new Vector2(width,height);
            rect.anchoredPosition=new Vector2(x,-y);
        }

        static UiRoundedPanel DesignPlate(Transform parent,string name,float x,float y,float w,float h,float radius,string color)
        {
            var rect=Node(name,parent);
            DesignRect(rect,x,y,w,h);
            var plate=rect.gameObject.AddComponent<UiRoundedPanel>();
            plate.radius=radius;plate.color=Ink(color);plate.raycastTarget=false;
            return plate;
        }

        TMP_Text DesignLabel(Transform parent,string name,string value,float x,float centerY,float w,int size,string color,bool body=false,bool left=false)
        {
            var label=Label(parent,size);
            label.name=name;label.text=value;label.color=Ink(color);
            if(!body)DisplayTypography.Apply(label,false);
            label.enableAutoSizing=false;label.fontSize=size;
            label.fontStyle=FontStyles.Normal;label.textWrappingMode=TextWrappingModes.NoWrap;
            label.alignment=left?TextAlignmentOptions.MidlineLeft:TextAlignmentOptions.Midline;
            DesignRect(label.rectTransform,x,centerY-size*.7f,w,size*1.4f);
            return label;
        }

        Button DesignTab(Transform parent,string name,float x,out TMP_Text label,out Image face)
        {
            var plate=DesignPlate(parent,name,x,3,180,37,8,"E3D3BC");
            plate.raycastTarget=true;face=plate;
            var button=plate.gameObject.AddComponent<Button>();button.targetGraphic=plate;
            label=DesignLabel(plate.transform,"Label","",0,19,180,18,"3B2A2B");
            return button;
        }

        void BuildTreasuryChrome(RectTransform card)
        {
            treasuryDesign=card;
            card.GetComponent<Image>().enabled=false;
            card.anchorMin=card.anchorMax=card.pivot=new Vector2(.5f,.5f);
            card.anchoredPosition=Vector2.zero;card.sizeDelta=new Vector2(MosaicWidth,MosaicHeight);
            var shell=DesignPlate(card,"TreasuryOutline",0,0,404,794,18,"977B61");
            shell.raycastTarget=true;
            DesignPlate(card,"Parchment",2,2,400,790,17,"FBF2E1");
            DesignPlate(card,"HeaderEdge",8,8,388,55,11,"1B3448");
            DesignPlate(card,"Header",10,10,384,51,9,"294459");
            storeHeading=DesignLabel(card,"Heading","",42,36,320,27,"FFF3D9");
            var close=DesignPlate(card,"CloseStore",356,18,32,33,6,"203748");
            close.raycastTarget=true;
            var closeButton=close.gameObject.AddComponent<Button>();closeButton.targetGraphic=close;
            DesignLabel(close.transform,"Cross","×",0,15,32,24,"FFF3D9");
            closeButton.onClick.AddListener(()=>storefront.gameObject.SetActive(false));
            DesignPlate(card,"TabEdge",15,74,374,43,10,"B6A189");
            var tabs=DesignPlate(card,"Tabs",16,75,372,41,9,"E3D3BC");
            DesignTab(tabs.transform,"GemOffers",2,out gemsTabLabel,out gemsFace).onClick.AddListener(()=>ShowOffers(false));
            DesignTab(tabs.transform,"BundleOffers",190,out bundlesTabLabel,out bundlesFace).onClick.AddListener(()=>ShowOffers(true));
            storeViewport=Node("OffersViewport",card);DesignRect(storeViewport,15,131,374,644);
            storeViewport.gameObject.AddComponent<RectMask2D>();var hit=storeViewport.gameObject.AddComponent<Image>();hit.color=Color.clear;
            storeRows=Node("Content",storeViewport);
            storeScroll=storeViewport.gameObject.AddComponent<ScrollRect>();storeScroll.viewport=storeViewport;storeScroll.content=storeRows;storeScroll.horizontal=false;storeScroll.movementType=ScrollRect.MovementType.Clamped;
            var scrollbar=Node("GoldScrollbar",card);DesignRect(scrollbar,390,131,10,644);BindGoldScrollbar(storeScroll,scrollbar);
        }

        internal static float TreasuryScale(Rect area)=>Mathf.Min(area.width*.94f/MosaicWidth,area.height*.95f/MosaicHeight);
        internal static float TreasuryWidth(Rect area)=>MosaicWidth*TreasuryScale(area);

        void FitTreasury()
        {
            if(treasuryDesign==null)return;
            var area=storefront.rect;
            float scale=TreasuryScale(area);
            if(scale>0 && !Mathf.Approximately(treasuryDesign.localScale.x,scale))
                treasuryDesign.localScale=Vector3.one*scale;
        }

        void UpdateTreasuryChrome(bool bundles)
        {
            FitTreasury();
            storeHeading.text=T("Сокровищница","Treasury");
            gemsTabLabel.text=T("Кристаллы","Crystals");bundlesTabLabel.text=T("Наборы","Bundles");
            gemsFace.color=Ink(bundles?"E3D3BC":"FFCF68");bundlesFace.color=Ink(bundles?"FFCF68":"E3D3BC");
            gemsTabLabel.color=Ink(bundles?"756052":"3B2A2B");bundlesTabLabel.color=Ink(bundles?"3B2A2B":"756052");
            // Relic cards keep their original 3x reference typography.
            float units=bundles?3:1;
            DesignRect(storeRows,0,0,374*units,(bundles?644:956)*units);
            storeRows.localScale=Vector3.one/units;
        }

        void MosaicTile(int index)
        {
            var offer=CrystalOffers[index];
            bool vault=index==CrystalOffers.Length-1;
            float w=vault?374:181,h=vault?179:216;
            float x=vault?0:index%2*193,y=vault?460:index/2*230;
            var outer=Picture("Offer_"+offer.art,offersRoot,StoreArt("mosaic_"+offer.art));
            DesignRect(outer.rectTransform,x,y,w,h);
            var parent=outer.transform;
            var art=Picture("Art",parent,StoreArt(offer.art));
            var picture=art.rectTransform;
            DesignRect(picture,vault?9:12,vault?31:58,vault?128:w-24,vault?115:67);
            // Unity aligns a fitted sprite to the pivot when the artwork is narrower than its slot.
            picture.pivot=new Vector2(.5f,.5f);
            picture.anchoredPosition+=new Vector2(picture.rect.width*.5f,-picture.rect.height*.5f);
            string title=T(offer.ru,offer.en);
            string qty=offer.crystals.ToString("N0",System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');
            string unit=T("кристаллов","crystals");
            string bonus=T(offer.ruDetail,offer.enDetail);
            if(vault)
            {
                DesignLabel(parent,"Name",title,148,31,220,23,"FFF2DA",false,true);
                DesignLabel(parent,"Quantity",qty,148,72,220,38,"FFE1A1",false,true);
                DesignLabel(parent,"Unit",unit,149,100,213,17,"FFF1D4",true,true);
                var badge=DesignPlate(parent,"Bonus",148,128,120,23,6,"302337");
                DesignLabel(badge.transform,"Caption",bonus,0,12,120,13,"FFE2A0",true);
            }
            else
            {
                DesignLabel(parent,"Quantity",qty,5,24,w-10,31,"FFE4A1");
                DesignLabel(parent,"Unit",unit,5,46,w-10,13,"EBDAC8",true);
                if(bonus.Length>0)DesignLabel(parent,"Bonus",bonus,5,138,w-10,13,"FFDFB3",true);
                DesignLabel(parent,"Name",title,5,161,w-10,16,"FFF2DC");
            }
            float pw=vault?84:77;
            var price=DesignPlate(parent,"Price",vault?276:(w-pw)/2,vault?122:177,pw,33,8,"7E4B27");
            DesignPlate(price.transform,"Lip",1,1,pw-2,29,7,"F7B64A");
            DesignPlate(price.transform,"Gold",2,1,pw-4,26,6,"FFD16B");
            crystalPrices[index]=DesignLabel(price.transform,"Amount","…",0,15,pw,22,"402D2B");
            var button=price.gameObject.AddComponent<Button>();
            price.raycastTarget=true;
            button.targetGraphic=price;
            button.onClick.AddListener(() => (port as IRealMoneyStorePort)?.BuyCrystalPack(offer.product.ProductId));
            crystalButtons[index]=button;
            RefreshCrystalOffers();
        }

        void RefreshCrystalOffers()
        {
            var store=port as IRealMoneyStorePort;
            for(int i=0;i<crystalButtons.Length;i++)
            {
                if(crystalButtons[i]==null)continue;
                string id=CrystalOffers[i].product.ProductId;
                crystalButtons[i].interactable=store?.CanBuyCrystalPack(id)==true;
                crystalPrices[i].text=store?.RealMoneyPrice(id) ?? "…";
            }
        }
    }
}
