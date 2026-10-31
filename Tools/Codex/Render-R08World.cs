using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class R08WorldRender
{
    sealed class Port:IWorldScreenPort
    {
        public WorldScreenData Data;
        public WorldScreenData ReadWorld()=>Data;
        public CommandResult FarmWorld(string run,string current,string stage)=>throw new InvalidOperationException("Read-only render fixture.");
    }
    public static string Render()
    {
        string language=GameLocalization.Language;bool hadPreference=PlayerPrefs.HasKey(GameLocalization.PreferenceKey);string preference=PlayerPrefs.GetString(GameLocalization.PreferenceKey,"");var output=new List<string>();
        try
        {
            foreach(var lang in new[]{"ru","en"})foreach(var shortScreen in new[]{false,true})
            {
                GameLocalization.SetLanguage(lang);
                foreach(var page in new[]{"Locations","Stages"})output.Add(One(lang,shortScreen,page,false));
                if(shortScreen)output.Add(One(lang,true,"Stages",true));
                if(!shortScreen)output.Add(One(lang,false,"KnownFind",false));
                if(!shortScreen&&lang=="ru"){output.Add(One(lang,false,"CompletedLocation",false));output.Add(One(lang,false,"CompletedCurrentLocation",false));output.Add(One(lang,false,"LockedLocation",false));}
            }
        }
        finally{GameLocalization.SetLanguage(language);if(hadPreference)PlayerPrefs.SetString(GameLocalization.PreferenceKey,preference);else PlayerPrefs.DeleteKey(GameLocalization.PreferenceKey);PlayerPrefs.Save();}
        return string.Join("\n",output);
    }
    static string One(string lang,bool shortScreen,string page,bool bottom)
    {
        int width=shortScreen?1080:1206,height=shortScreen?822:1122;
        var preview=new PreviewRenderUtility();GameObject holder=null;
        try
        {
            holder=new GameObject("R08 Read-only Canvas",typeof(RectTransform),typeof(Canvas));
            preview.AddSingleGO(holder);var canvas=holder.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=preview.camera;
            ((RectTransform)holder.transform).sizeDelta=new Vector2(1206,shortScreen?1920f*1206/1080:2622);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/World/WorldPanel.prefab");
            var go=UnityEngine.Object.Instantiate(asset,holder.transform,false);var p=go.GetComponent<WorldScreenPresenter>();
            var data=Data();
            if(page=="CompletedLocation"){data.Locations[0].Current=false;data.Locations[0].Completed=10;data.Locations[0].BossDefeated=true;}
            if(page=="CompletedCurrentLocation"){data.Locations[0].Completed=10;data.Locations[0].BossDefeated=true;}
            if(page=="LockedLocation"){data.Locations[0].Current=false;data.Locations[0].Accessible=false;data.Locations[0].Stages[0].Reason="StageNotAccessible";}
            if(page=="KnownFind")data.Locations[0].Stages.First(s=>s.Number==8).KnownFinds=new[]{"hobgoblin-bulwark"};
            p.BindPort(new Port{Data=data});go.SetActive(true);
            Canvas.ForceUpdateCanvases();
            var header=(RectTransform)p.title.transform.parent;
            var map=new GameObject("R01Icon",typeof(RectTransform),typeof(Image));map.transform.SetParent(header,false);
            map.GetComponent<Image>().sprite=p.catalog.shared.Sprite("map");map.GetComponent<Image>().preserveAspect=true;
            LowerWindowLayout.Header(header,p.title,p.catalog.shared,.75f);
            if(page=="Stages"||page=="KnownFind")p.OpenSource(page=="KnownFind"?"location-01.stage-08":"location-01.stage-07");
            for(int i=0;i<3;i++)
            {
                Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(p.locationsScroll.content);
                foreach(var rowView in go.GetComponentsInChildren<WorldRowView>(true))if(rowView.progress!=null)rowView.SizeLocationTitle();
                LayoutRebuilder.ForceRebuildLayoutImmediate(p.detailsScroll.content);LayoutRebuilder.ForceRebuildLayoutImmediate(p.stagesScroll.content);
                foreach(var icon in go.GetComponentsInChildren<WorldDetailIcon>(true))icon.ArrangeCaption();
                foreach(var text in go.GetComponentsInChildren<TMP_Text>(true))text.ForceMeshUpdate(true,true);
            }
            if(page=="Stages"||page=="KnownFind")
            {
                float range=p.stagesScroll.content.rect.height-p.stagesScroll.viewport.rect.height;
                p.stagesScroll.verticalNormalizedPosition=1-536/Math.Max(1,range);
                p.detailsScroll.verticalNormalizedPosition=bottom?0:1;
            }
            Canvas.ForceUpdateCanvases();
            var rect=(RectTransform)p.transform;Vector3 center=rect.TransformPoint(rect.rect.center);
            preview.camera.orthographic=true;preview.camera.orthographicSize=rect.rect.height/2;
            preview.camera.transform.position=center+Vector3.back*100;preview.camera.transform.rotation=Quaternion.identity;
            preview.camera.nearClipPlane=.1f;preview.camera.farClipPlane=1000;preview.camera.clearFlags=CameraClearFlags.SolidColor;preview.camera.backgroundColor=new Color(.86f,.8f,.74f);
            preview.BeginPreview(new Rect(0,0,width,height),GUIStyle.none);
            preview.camera.cameraType=CameraType.Game;preview.camera.cullingMask=~0;
            Canvas.ForceUpdateCanvases();preview.camera.Render();var texture=preview.EndPreview();
            var rt=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32);var previous=RenderTexture.active;
            var image=new Texture2D(width,height,TextureFormat.RGBA32,false);
            try
            {
                Graphics.Blit(texture,rt);RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
                var pixels=image.GetPixels32();int varied=0;for(int i=0;i<pixels.Length;i+=113)if(!pixels[i].Equals(pixels[0]))varied++;
                if(varied<20)throw new InvalidOperationException("Preview is blank; no render evidence saved.");
                string path=Path.GetFullPath("../../Docs/Правки/Reports/Artifacts/R08/Unity-"+page+"-"+lang+"-"+(shortScreen?"1080x1920":"1206x2622")+(bottom?"-bottom":"")+".png");
                File.WriteAllBytes(path,image.EncodeToPNG());return path;
            }
            finally{RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(image);}
        }
        finally{preview.Cleanup();}
    }
    static WorldScreenData Data()
    {
        var source=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
        var balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
        var content=source.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
        var state=new GameState(new AccountState("R08 Preview"),new RunState("R08 Preview",content.StartingStageId),new CombatState(),
            new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,source.contentVersion),SessionRandomState.Create(55),new OfflineAccountingState());
        var data=new GameSession(state,content).ReadWorldScreen();data.AutoPush=false;data.CurrentStageId="location-01.stage-06";
        foreach(var location in data.Locations)
        {
            location.Completed=6;location.Accessible=true;location.Current=true;
            foreach(var stage in location.Stages)
            {stage.Current=stage.Id==data.CurrentStageId;stage.Completed=!stage.Boss&&stage.Number<=6;stage.Accessible=!stage.Boss&&stage.Number<=7;stage.Reason=stage.Accessible?null:"StageNotAccessible";stage.Clears=stage.Completed?stage.Required:0;}
        }
        return data;
    }
}
