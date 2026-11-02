using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public sealed class WorldRowView:MonoBehaviour
    {
        public Image background,illustration,progress,selection,marker;
        public TMP_Text title,status,description,actionText;
        public Button action;
        public ResetPurchaseGuard guard;
        public GameObject statusBadge,completedMark,progressTrack;
        public TMP_Text badgeText;
        public WorldNavigationSymbol currentMarker;
        public AspectRatioFitter thumbnailFit;
        public Sprite normalAction,lockedAction,progressBlue,progressGreen;
        public void SizeLocationTitle()
        {
            var layout=GetComponent<LayoutElement>();
            layout.minHeight=layout.preferredHeight=260;
            layout.flexibleHeight=0;
            FitLabel(title,42,24);
            FitLabel(description,32,21);
        }
        static void FitLabel(TMP_Text label,float maximum,float minimum)
        {
            label.enableAutoSizing=true;
            label.fontSizeMax=maximum;label.fontSizeMin=minimum;
            label.textWrappingMode=TextWrappingModes.Normal;
            label.overflowMode=TextOverflowModes.Ellipsis;
        }
        public void SetThumbnail(Sprite sprite)
        {
            illustration.sprite=sprite;
            if(thumbnailFit==null)thumbnailFit=illustration.GetComponent<AspectRatioFitter>();
            if(thumbnailFit!=null&&sprite!=null){illustration.preserveAspect=false;thumbnailFit.aspectRatio=sprite.rect.width/sprite.rect.height;}
        }
        public string Id {get;private set;}
        public event Action<string> Clicked;
        void Awake(){action.onClick.AddListener(()=>{if(guard.Consume())Clicked?.Invoke(Id);});}
        public void Bind(string id,string context){Id=id;guard.Bind(context+"|"+id);}
    }
}
