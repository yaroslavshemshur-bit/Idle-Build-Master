using System;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public interface IHardResetPort
    {
        HardResetQuote QuoteHardReset();
        CommandResult ConfirmHardReset(HardResetQuote quote);
    }

    public sealed partial class SettingsWindowPresenter
    {
        IHardResetPort hardResetPort;
        Action afterHardReset;
        HardResetQuote hardResetQuote;
        string hardResetError;
        RectTransform hardResetOverlay,hardResetCard,hardResetEntryIcon;
        LayoutElement hardResetEntryLayout;
        Button hardResetEntry,hardResetConfirm;
        TMP_Text hardResetEntryText,hardResetTitle,hardResetPrompt,hardResetBody,hardResetRefund,
            hardResetPolicy,hardResetCancelText,hardResetConfirmText,hardResetErrorText;

        void BuildHardReset()
        {
            hardResetEntry=ResetButton("HardResetEntry",content.transform,true,out hardResetEntryText);
            hardResetEntryLayout=hardResetEntry.gameObject.AddComponent<LayoutElement>();
            hardResetEntryIcon=ResetNode("Trash",hardResetEntry.transform);
            TrashGlyph(hardResetEntryIcon);
            ResetBounds(hardResetEntryText.rectTransform,.30f,.05f,.95f,.95f);
            hardResetEntryText.alignment=TextAlignmentOptions.MidlineLeft;
            hardResetEntry.onClick.AddListener(OpenHardReset);

            hardResetOverlay=ResetNode("HardResetConfirmation",transform);
            ResetBounds(hardResetOverlay,0,0,1,1);
            var shade=hardResetOverlay.gameObject.AddComponent<Image>();
            shade.color=new Color(0,0,0,.57f);
            CanvasDimmer.Ensure(shade);
            hardResetCard=ResetNode("Card",hardResetOverlay);
            ResetSkin(hardResetCard,Resources.Load<Sprite>("InfoPopup/panel_cream"));
            var heading=ResetNode("Heading",hardResetCard);
            ResetBounds(heading,0,.84f,1,1);
            ResetSkin(heading,Resources.Load<Sprite>("InfoPopup/header_blue"));
            var headingTrash=ResetNode("Trash",heading);
            ResetBounds(headingTrash,.045f,.21f,.106f,.79f);
            TrashGlyph(headingTrash);
            hardResetTitle=ResetLabel("Title",heading,Color.white,true,false);
            ResetBounds(hardResetTitle.rectTransform,.125f,.08f,.97f,.92f);
            hardResetPrompt=ResetLabel("Prompt",hardResetCard,catalog.ink,true,false);
            ResetBounds(hardResetPrompt.rectTransform,.055f,.68f,.95f,.817f);
            hardResetBody=ResetLabel("Warning",hardResetCard,catalog.ink,false,false);
            ResetBounds(hardResetBody.rectTransform,.055f,.52f,.945f,.685f);

            var summary=ResetNode("Refund",hardResetCard);
            ResetBounds(summary,.052f,.248f,.948f,.516f);
            var inset=summary.gameObject.AddComponent<UiRoundedPanel>();
            inset.color=new Color32(255,231,188,255);inset.radius=20;inset.raycastTarget=false;
            var crystal=ResetNode("Crystal",summary);
            ResetBounds(crystal,.023f,.49f,.118f,.90f);
            var gem=crystal.gameObject.AddComponent<Image>();
            gem.sprite=catalog.shared?.Sprite("crystal");gem.preserveAspect=true;gem.raycastTarget=false;
            hardResetRefund=ResetLabel("ReturnAmount",summary,new Color32(74,35,116,255),true,false);
            ResetBounds(hardResetRefund.rectTransform,.139f,.50f,.966f,.96f);
            hardResetPolicy=ResetLabel("PurchasePolicy",summary,catalog.ink,false,false);
            ResetBounds(hardResetPolicy.rectTransform,.139f,.07f,.966f,.52f);

            var cancel=ResetButton("Cancel",hardResetCard,false,out hardResetCancelText);
            ResetBounds((RectTransform)cancel.transform,.052f,.09f,.478f,.225f);
            cancel.onClick.AddListener(CloseHardReset);
            hardResetConfirm=ResetButton("Confirm",hardResetCard,true,out hardResetConfirmText);
            ResetBounds((RectTransform)hardResetConfirm.transform,.507f,.09f,.948f,.225f);
            hardResetConfirm.onClick.AddListener(ConfirmHardReset);
            hardResetErrorText=ResetLabel("Error",hardResetCard,new Color32(155,35,45,255),false,true);
            ResetBounds(hardResetErrorText.rectTransform,.05f,.012f,.95f,.083f);
            CloseHardReset();
        }

        void OpenHardReset()
        {
            hardResetQuote=hardResetPort?.QuoteHardReset();
            if(hardResetQuote==null)return;
            hardResetError=null;
            hardResetOverlay.SetAsLastSibling();
            hardResetOverlay.gameObject.SetActive(true);
            RenderHardReset();
        }

        void CloseHardReset()
        {
            hardResetQuote=null;hardResetError=null;
            if(hardResetOverlay!=null)hardResetOverlay.gameObject.SetActive(false);
        }

        void ConfirmHardReset()
        {
            if(hardResetQuote==null||hardResetPort==null)return;
            var result=hardResetPort.ConfirmHardReset(hardResetQuote);
            if(result.Status==CommandStatus.Applied)
            {
                Close();afterHardReset?.Invoke();
                return;
            }
            hardResetError=result.Reason=="StaleHardReset"?"changed":"failed";
            if(result.Reason=="StaleHardReset")hardResetQuote=hardResetPort.QuoteHardReset();
            RenderHardReset();
        }

        void RenderHardReset()
        {
            if(hardResetEntry==null)return;
            hardResetEntry.gameObject.SetActive(hardResetPort!=null);
            hardResetEntryText.text=hardResetTitle.text=T("hardreset.title");
            if(!hardResetOverlay.gameObject.activeSelf)return;
            hardResetPrompt.text=T("hardreset.prompt");
            hardResetBody.text=T("hardreset.warning");
            long amount=hardResetQuote?.PaidCrystals??0;
            var culture=UiNumber.Culture(GameLocalization.Language);
            hardResetRefund.text=amount==0?T("hardreset.zero"):string.Format(culture,T("hardreset.refund"),amount.ToString("N0",culture));
            hardResetPolicy.text=T("hardreset.policy");
            hardResetCancelText.text=T("hardreset.cancel");
            hardResetConfirmText.text=T("hardreset.confirm");
            hardResetErrorText.text=hardResetError==null?"":T("hardreset."+hardResetError);
            hardResetConfirm.interactable=hardResetQuote!=null;
        }

        void ReflowHardReset(float width,float height)
        {
            if(hardResetEntry==null)return;
            hardResetEntryLayout.preferredHeight=90*Scale;
            hardResetEntryIcon.anchorMin=hardResetEntryIcon.anchorMax=new Vector2(.27f,.5f);
            hardResetEntryIcon.anchoredPosition=Vector2.zero;
            hardResetEntryIcon.sizeDelta=new Vector2(45,49)*Scale;
            hardResetCard.sizeDelta=new Vector2(width*.94f,Mathf.Min(width*.69f,height*.87f));
            ResetFont(hardResetEntryText,40);
            ResetFont(hardResetTitle,49);
            ResetFont(hardResetPrompt,49);
            ResetFont(hardResetBody,38);
            ResetFont(hardResetRefund,39);
            ResetFont(hardResetPolicy,33);
            ResetFont(hardResetCancelText,42);
            ResetFont(hardResetConfirmText,38);
            ResetFont(hardResetErrorText,27);
        }

        void ResetFont(TMP_Text text,float size)
        {
            text.fontSizeMax=size*Scale;
            text.fontSizeMin=size*.57f*Scale;
        }
        Button ResetButton(string name,Transform parent,bool red,out TMP_Text label)
        {
            var node=ResetNode(name,parent);
            var image=ResetSkin(node,red?catalog.Sprite("close_red_base"):Resources.Load<Sprite>("InfoPopup/button_gold"));
            image.raycastTarget=true;
            if(red)image.pixelsPerUnitMultiplier=catalog.Multiplier("close_red_base");
            var button=node.gameObject.AddComponent<Button>();button.targetGraphic=image;
            label=ResetLabel("Caption",node,red?Color.white:catalog.ink,true,true);
            ResetBounds(label.rectTransform,.035f,.06f,.965f,.94f);
            return button;
        }
        static Image ResetSkin(RectTransform node,Sprite sprite)
        {
            var image=node.gameObject.AddComponent<Image>();
            image.sprite=sprite;image.type=Image.Type.Sliced;image.raycastTarget=false;
            return image;
        }
        TMP_Text ResetLabel(string name,Transform parent,Color color,bool bold,bool centered)
        {
            var label=ResetNode(name,parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.font=version.font;
            label.color=color;label.raycastTarget=false;label.enableAutoSizing=true;
            label.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;
            label.alignment=centered?TextAlignmentOptions.Center:TextAlignmentOptions.MidlineLeft;
            label.overflowMode=TextOverflowModes.Truncate;
            return label;
        }
        static void TrashGlyph(RectTransform icon)
        {
            var light=new Color32(255,248,237,255);var dark=new Color32(112,28,46,255);
            TrashPiece(icon,"Handle",light,.37f,.80f,.63f,1);
            TrashPiece(icon,"Body",light,.20f,.05f,.80f,.74f);
            TrashPiece(icon,"Lid",light,.08f,.70f,.92f,.84f);
            TrashPiece(icon,"SlotLeft",dark,.36f,.20f,.44f,.59f);
            TrashPiece(icon,"SlotRight",dark,.56f,.20f,.64f,.59f);
        }
        static void TrashPiece(Transform parent,string name,Color color,float left,float bottom,float right,float top)
        {
            var node=ResetNode(name,parent);
            ResetBounds(node,left,bottom,right,top);
            var panel=node.gameObject.AddComponent<UiRoundedPanel>();
            panel.color=color;panel.radius=4;panel.raycastTarget=false;
        }
        static RectTransform ResetNode(string name,Transform parent)
        {
            var rect=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            return rect;
        }
        static void ResetBounds(RectTransform rect,float left,float bottom,float right,float top)
        {
            rect.anchorMin=new Vector2(left,bottom);rect.anchorMax=new Vector2(right,top);
            rect.offsetMin=rect.offsetMax=Vector2.zero;
        }
    }
}
