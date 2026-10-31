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
        string measuredTitle,measuredDescription;float measuredWidth,measuredDescriptionWidth,measuredDescriptionFraction;
        void LateUpdate(){if(progress!=null)SizeLocationTitle();}
        public void SizeLocationTitle()
        {
            float width=Mathf.Max(300,title.rectTransform.rect.width);
            float descriptionWidth=Mathf.Max(250,description.rectTransform.rect.width),fraction=description.rectTransform.anchorMax.y-description.rectTransform.anchorMin.y;
            if(measuredTitle==title.text&&measuredDescription==description.text&&Mathf.Abs(measuredWidth-width)<.5f&&Mathf.Abs(measuredDescriptionWidth-descriptionWidth)<.5f&&Mathf.Abs(measuredDescriptionFraction-fraction)<.001f)return;
            measuredTitle=title.text;measuredDescription=description.text;measuredWidth=width;measuredDescriptionWidth=descriptionWidth;measuredDescriptionFraction=fraction;
            float height=title.GetPreferredValues(title.text,width,float.PositiveInfinity).y;
            float bodyHeight=description.GetPreferredValues(description.text,descriptionWidth,float.PositiveInfinity).y;
            GetComponent<LayoutElement>().preferredHeight=Mathf.Max(260,Mathf.Ceil(height*260/64),Mathf.Ceil(bodyHeight/Mathf.Max(.1f,fraction)));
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
