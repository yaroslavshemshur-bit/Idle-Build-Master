using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using IBM.Application;
using IBM.Presentation;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEngine;

namespace IBM.Editor
{
    // Explicit review helper, never included in a player or installed in ordinary gameplay.
    public static class OfflineRewardBReview
    {
        public static void GenerateTile()
        {
            const int width=256,height=200;
            var texture=new Texture2D(width,height,TextureFormat.RGBA32,false);
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
            {
                float dx=Mathf.Max(10-x,x-(width-11)),dy=Mathf.Max(10-y,y-(height-11));
                float distance=Mathf.Sqrt(Mathf.Max(0,dx)*Mathf.Max(0,dx)+Mathf.Max(0,dy)*Mathf.Max(0,dy))-10;
                float edge=Mathf.Clamp01(-distance);
                float gradient=(x/(float)width+1-y/(float)height)*.5f;
                var color=Color.Lerp(new Color(1,.965f,.90f,.65f),new Color(.96f,.79f,.68f,.65f),gradient);
                color=Color.Lerp(new Color(1,.99f,.93f,.85f),color,Mathf.Clamp01(-distance-1));
                color.a*=edge;texture.SetPixel(x,y,color);
            }
            texture.Apply();
            const string path="Assets/Project/Resources/OfflineRewardB/RewardTile.png";
            System.IO.File.WriteAllBytes(path,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        sealed class VerifiedPreviewProvider:IAdvertisementProvider
        {
            public bool Available=>true;
            public Task<AdvertisementOutcome> Show(AdvertisementAttempt attempt)=>Task.FromResult(AdvertisementOutcome.VerifiedSuccess);
            public Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt attempt)=>Task.FromResult(AdvertisementOutcome.VerifiedSuccess);
        }
        public static void Configure(bool video,string language="ru")
        {
            GameLocalization.SetLanguage(language);
            var root=UnityEngine.Object.FindAnyObjectByType<GameRoot>();
            root.InitializeAdvertisements(video?new VerifiedPreviewProvider():null);
            var shop=UnityEngine.Object.FindAnyObjectByType<ShopPanel>();
            shop.OpenOffline();shop.RefreshView(false);
        }
        public static void Size(int width,int height)
        {
            var assembly=typeof(UnityEditor.Editor).Assembly;
            var sizesType=assembly.GetType("UnityEditor.GameViewSizes");
            var singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var sizes=singleton.GetProperty("instance").GetValue(null);
            var groupType=assembly.GetType("UnityEditor.GameViewSizeGroupType");
            var group=sizesType.GetMethod("GetGroup").Invoke(sizes,new[]{Enum.Parse(groupType,"Standalone")});
            var sizeType=assembly.GetType("UnityEditor.GameViewSize");
            var kind=assembly.GetType("UnityEditor.GameViewSizeType");
            var size=Activator.CreateInstance(sizeType,new[]{Enum.Parse(kind,"FixedResolution"),(object)width,height,"Offline B Review"});
            group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});
            int index=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null)-1;
            var gameView=EditorWindow.GetWindow(assembly.GetType("UnityEditor.GameView"));
            gameView.GetType().GetProperty("selectedSizeIndex",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(gameView,index);
            gameView.Focus();gameView.Repaint();
        }
        public static string Snapshot()
        {
            var state=UnityEngine.Object.FindAnyObjectByType<GameRoot>().Session.CaptureAtSafePoint();
            var ads=state.Account.Advertisements;
            return JsonUtility.ToJson(new Evidence{exp=state.Run.Exp.ToString(),inventory=state.Run.Inventory.Count,queue=state.Run.PendingEquipment.Count,
                offerExp=ads.Offer?.Exp.ToString(),offerItems=ads.Offer?.Batches.Sum(b=>b.Items.Count)??0,
                seconds=ads.Offer?.EligibleSeconds.ToString(),paid=ads.PaidSettlementSequence,pending=ads.Pending});
        }
        public static string ClaimAndVerify(bool doubled)
        {
            var root=UnityEngine.Object.FindAnyObjectByType<GameRoot>();
            var shop=UnityEngine.Object.FindAnyObjectByType<ShopPanel>();
            var before=root.Session.CaptureAtSafePoint();var offer=before.Account.Advertisements.Offer;
            if(offer==null)throw new InvalidOperationException("No offer on entry");
            string initial=Snapshot();
            var button=doubled?shop.ad:shop.closeLabel.GetComponentInParent<UnityEngine.UI.Button>();
            if(!button.IsInteractable())throw new InvalidOperationException("Claim unavailable");
            button.onClick.Invoke();button.onClick.Invoke();
            if(doubled)
            {
                var attempt=root.Session.ReadAdvertisements().Attempt;
                root.Execute(new AdvertisementCommand(Guid.NewGuid().ToString("N"),root.Session.ReadView().Revision,attempt.Id,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess));
            }
            var after=root.Session.CaptureAtSafePoint();
            var expected=before.Run.Exp.Add(offer.Exp.Multiply(doubled?IBM.Domain.GameNumber.FromInt64(2):IBM.Domain.GameNumber.One));
            int items=offer.Batches.Sum(b=>b.Items.Count);
            if(after.Run.Exp.CompareTo(expected)!=0||after.Run.Inventory.Count-before.Run.Inventory.Count!=items||
                after.Run.PendingEquipment.Count-before.Run.PendingEquipment.Count!=items||after.Account.Advertisements.Offer!=null||
                after.Account.Advertisements.PaidSettlementSequence!=offer.Sequence)
                throw new InvalidOperationException("Incorrect payout or duplicate grant");
            return "{\"before\":"+initial+",\"after\":"+Snapshot()+"}";
        }
        [Serializable]sealed class Evidence
        {public string exp,offerExp,seconds;public int inventory,queue,offerItems;public long paid;public bool pending;}
    }
}
