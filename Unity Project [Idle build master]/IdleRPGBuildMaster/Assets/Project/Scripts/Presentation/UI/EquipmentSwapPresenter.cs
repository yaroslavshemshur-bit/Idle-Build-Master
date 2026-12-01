using System;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    // A presentation snapshot. The application owns pricing, acceptance and persistence.
    public sealed class EquipmentSwapData
    {
        public EquippedItemData Current { get; }
        public EquippedItemData Candidate { get; }
        public GameNumber? SaleExp { get; }
        public EquipmentSwapData(EquippedItemData current,EquippedItemData candidate,GameNumber? saleExp)
        {
            if(candidate==null)throw new ArgumentNullException(nameof(candidate));
            if(current!=null&&current.Slot!=candidate.Slot)throw new ArgumentException("Comparison requires the same slot.");
            if(saleExp.HasValue&&saleExp.Value.CompareTo(GameNumber.Zero)<0)throw new ArgumentOutOfRangeException(nameof(saleExp));
            Current=current;Candidate=candidate;SaleExp=saleExp;
        }
    }

    public sealed class EquipmentSwapPresenter : MonoBehaviour
    {
        public EquipmentSwapCatalog catalog;
        public EquipmentCardView currentCard,newCard;
        public TMP_Text title,currentLabel,newLabel,sellText,equipmentText,equipText;
        public Button sell,equipment,equip;
        public RectTransform heading,actions;
        public RectTransform[] actionRects;
        public ScrollRect scroll;
        public EquipmentSwapData Data { get; private set; }
        public event Action<ulong> SellRequested,EquipRequested;
        public event Action EquipmentRequested;
        public event Action VisibilityChanged;
        public event Action<string,string> Inspect;
        public EquipmentCardView InspectionCard {get;private set;}
        const string ConfirmUniqueSaleKey = "equipment.confirm-unique-sale";
        Toggle saleProtection;
        TMP_Text saleProtectionLabel;
        bool protectUnique;
        public bool ConfirmUniqueSale => protectUnique;
        bool busy;
        bool dirty=true;
        Vector2 lastSize;
        public int Columns { get; private set; }
        public int BindingVersion {get;private set;}

        void Awake()
        {
            BuildSaleProtection();
            var saleGuard=sell.gameObject.AddComponent<EquipmentDecisionGuard>();saleGuard.owner=this;
            var equipGuard=equip.gameObject.AddComponent<EquipmentDecisionGuard>();equipGuard.owner=this;
            sell.onClick.AddListener(()=>{if(saleGuard.Accept())Request(true);});
            equip.onClick.AddListener(()=>{if(equipGuard.Accept())Request(false);});
            equipment.onClick.AddListener(()=>EquipmentRequested?.Invoke());
            currentCard.inspect.onClick.AddListener(()=>{InspectionCard=currentCard;Inspect?.Invoke(currentCard.InspectionTitle(),currentCard.InspectionBody());});
            newCard.inspect.onClick.AddListener(()=>{InspectionCard=newCard;Inspect?.Invoke(newCard.InspectionTitle(),newCard.InspectionBody());});
        }
        void BuildSaleProtection()
        {
            saleProtection = new GameObject("Protect unique sales", typeof(RectTransform), typeof(Image), typeof(Toggle)).GetComponent<Toggle>();
            saleProtection.transform.SetParent(transform, false);
            var hit = saleProtection.GetComponent<Image>();
            hit.color = Color.clear;
            var box = new GameObject("Checkbox", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            box.transform.SetParent(saleProtection.transform, false);
            box.sprite = Resources.Load<Sprite>("InfoPopup/parameters_panel");
            box.type = Image.Type.Sliced;
            box.raycastTarget = false;
            Top(box.rectTransform, 0, 5, 42, 42);
            var check = new GameObject("Checkmark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            check.transform.SetParent(box.transform, false);
            check.sprite = catalog.equipment.shared.Sprite("shop.icon_check");
            check.preserveAspect = true;
            check.raycastTarget = false;
            LowerWindowLayout.Bounds(check.rectTransform, .06f, .06f, .94f, .94f);
            saleProtection.targetGraphic = hit;
            saleProtection.graphic = check;
            saleProtection.transition = Selectable.Transition.None;
            saleProtectionLabel = Instantiate(equipmentText, saleProtection.transform);
            saleProtectionLabel.color = catalog.equipment.shared.ink;
            saleProtectionLabel.alignment = TextAlignmentOptions.MidlineLeft;
            saleProtectionLabel.raycastTarget = false;
            saleProtectionLabel.enableAutoSizing = true;
            saleProtectionLabel.fontSizeMin = 22;
            saleProtectionLabel.fontSizeMax = 34;
            LowerWindowLayout.Bounds(saleProtectionLabel.rectTransform, 0, 0, 1, 1);
            saleProtectionLabel.rectTransform.offsetMin = new Vector2(55, 0);
            protectUnique = PlayerPrefs.GetInt(ConfirmUniqueSaleKey, 0) != 0;
            saleProtection.SetIsOnWithoutNotify(protectUnique);
            saleProtection.onValueChanged.AddListener(value =>
            {
                protectUnique = value;
                PlayerPrefs.SetInt(ConfirmUniqueSaleKey, protectUnique ? 1 : 0);
                PlayerPrefs.Save();
                RefreshProtection();
            });
        }
        void RefreshProtection()
        {
            if (saleProtectionLabel)
                saleProtectionLabel.text = GameLocalization.Text("swap.protect.unique");
        }
        void OnEnable(){GameLocalization.Changed+=Refresh;Refresh();VisibilityChanged?.Invoke();}
        void OnDisable(){GameLocalization.Changed-=Refresh;VisibilityChanged?.Invoke();}

        public void Bind(EquipmentSwapData data)
        {
            // Changing language/layout never re-enables an already submitted decision.
            Data=data;busy=false;Refresh();
            BindingVersion++;
            if(scroll!=null)scroll.verticalNormalizedPosition=1;
        }
        public void SetBusy(bool value){busy=value;RefreshButtons();}
        void Request(bool selling)
        {
            if(Data==null||busy||selling&&!Data.SaleExp.HasValue)return;
            var handler=selling?SellRequested:EquipRequested;
            if(handler==null)return;
            SetBusy(true);handler.Invoke(Data.Candidate.InstanceId);
        }
        public void Refresh()
        {
            if(catalog==null||catalog.equipment==null)return;
            var texts=catalog.equipment;
            title.text=texts.Text("swap.title");currentLabel.text=texts.Text("swap.current");newLabel.text=texts.Text("swap.new");
            equipmentText.text=texts.Text("swap.equipment");equipText.text=texts.Text("swap.equip");
            RefreshProtection();
            SaleCaption(false);
            string slotId=Data?.Candidate.Slot??"Head";
            EquipmentScreenCatalog.Slot slot=null;
            foreach(var entry in texts.slots)if(entry.id==slotId){slot=entry;break;}
            if(slot==null)throw new InvalidOperationException("Unknown equipment slot: "+slotId);
            currentCard.Bind(texts,slot,Data?.Current);newCard.Bind(texts,slot,Data?.Candidate);
            currentCard.CompareWith(Data?.Candidate,true);
            newCard.CompareWith(Data?.Current);
            RefreshButtons();dirty=true;
        }
        void RefreshButtons()
        {
            sell.interactable=Data!=null&&!busy&&Data.SaleExp.HasValue&&SellRequested!=null;
            equip.interactable=Data!=null&&!busy&&EquipRequested!=null;
        }
        void SaleCaption(bool singleLine)
        {
            var texts=catalog.equipment;
            sellText.text=texts.Text("swap.sell")+(singleLine?" · ":"\n")+
                (Data?.SaleExp.HasValue==true?UiNumber.Format(Data.SaleExp.Value)+" "+texts.Text("exp"):texts.Text("swap.price.pending"));
        }
        void LateUpdate(){Reflow();}
        public void Invalidate(){dirty=true;}
        public void Reflow()
        {
            if(catalog==null||scroll==null)return;
            var size=((RectTransform)transform).rect.size;
            if(!dirty&&(size-lastSize).sqrMagnitude<.01f)return;
            if(size.x<=0||size.y<=0)return;
            dirty=false;lastSize=size;
            float p=catalog.padding,gap=catalog.spacing,width=size.x-2*p;
            bool stackedActions=width<720;
            SaleCaption(stackedActions);
            float actionHeight=stackedActions?3*84+2*12:catalog.actionHeight;
            float headerHeight=LowerWindowLayout.Header(heading,title,catalog.equipment.shared);
            Top(actions,p,size.y-p-actionHeight,width,actionHeight);
            for(int i=0;i<3;i++)
            {
                float w=stackedActions?width:(width-2*12)/3;
                Top(actionRects[i],stackedActions?0:i*(w+12),stackedActions?i*96:0,w,stackedActions?84:actionHeight);
                actionRects[i].GetComponent<Image>().pixelsPerUnitMultiplier=stackedActions?3:2;
            }
            float viewportTop=headerHeight+12;
            const float protectionHeight = 52;
            if (saleProtection) Top((RectTransform)saleProtection.transform,p,size.y-p-actionHeight-protectionHeight-6,width,protectionHeight);
            Top(scroll.viewport,p,viewportTop,width,Mathf.Max(40,size.y-viewportTop-actionHeight-p-20-protectionHeight));
            Columns=width>=catalog.minimumColumnWidth*2+gap?2:1;
            float columnWidth=Columns==2?(width-gap)/2:width;
            float scale=Mathf.Min(catalog.maximumCardScale,columnWidth/catalog.baseCardWidth);
            float logicalWidth=columnWidth/scale;
            float height=Mathf.Max(currentCard.MeasureHeight(logicalWidth),newCard.MeasureHeight(logicalWidth));
            // Drop the optional enlargement on short portraits before introducing scrolling.
            // Never shrink below the Equipment card's existing, readable typography.
            if(Columns==2&&scale>1)
            {
                scale=Mathf.Min(scale,Mathf.Max(1,(scroll.viewport.rect.height-catalog.labelHeight)/height));
                logicalWidth=columnWidth/scale;
                height=Mathf.Max(currentCard.MeasureHeight(logicalWidth),newCard.MeasureHeight(logicalWidth));
            }
            float rowHeight=catalog.labelHeight+height*scale;
            for(int i=0;i<2;i++)
            {
                float left=Columns==2?i*(columnWidth+gap):0,top=Columns==2?0:i*(rowHeight+gap);
                var label=i==0?currentLabel:newLabel;var card=i==0?currentCard:newCard;
                Top(label.rectTransform,left,top,columnWidth,catalog.labelHeight);
                Top((RectTransform)card.transform,left,top+catalog.labelHeight,logicalWidth,height);
                card.transform.localScale=Vector3.one*scale;card.Arrange(logicalWidth,height);
            }
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Columns==2?rowHeight:2*rowHeight+gap);
        }
        static void Top(RectTransform rect,float x,float y,float width,float height)
        {rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(width,height);}
    }
}
