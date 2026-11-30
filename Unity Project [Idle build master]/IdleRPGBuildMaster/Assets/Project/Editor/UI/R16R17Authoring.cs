using System;
using System.Linq;
using System.Collections.Generic;
using IBM.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace IBM.Editor.UI
{
    public static class R16R17Authoring
    {
        const string Art="Assets/Project/Art/UI/CombatR16R17/";
        const string Owner="Assets/Project/Art/UI/HeroScreen/Owner/";
        const string Prefabs="Assets/Project/Prefabs/UI/HeroScreen/";
        static Sprite NewArt(string name)=>AssetDatabase.LoadAssetAtPath<Sprite>(Art+name+".png");
        static Sprite Existing(string name)=>AssetDatabase.LoadAssetAtPath<Sprite>(Owner+name+".png");
        [MenuItem("IBM/R16 R17/Apply approved composition")]
        public static void Apply()
        {
            AssetDatabase.Refresh();
            foreach(string name in new[]{"auto_on","auto_off","readiness_fill","dot_complete","dot_pending","location_01_green_fields_2560"})
            {
                var imp=(TextureImporter)AssetImporter.GetAtPath(Art+name+".png");
                imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;
                imp.alphaIsTransparency=true;imp.mipmapEnabled=false;imp.maxTextureSize=4096;
                imp.textureCompression=TextureImporterCompression.Uncompressed;imp.SaveAndReimport();
            }
            var cat=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            cat.backdrop=NewArt("location_01_green_fields_2560");cat.enemyJitter=0;
            if(cat.locationBackdrops.Length==0)cat.locationBackdrops=new[]{new HeroScreenCatalog.LocationBackdrop{locationId="location-01",sprite=cat.backdrop}};
            var bounds=new List<HeroScreenCatalog.ActorBounds>();
            foreach(var sprite in cat.entries.Select(e=>e.sprite).Where(s=>s!=null).Distinct())
            {
                // Read the original PNG in Editor only; retain import settings and runtime CPU memory.
                string path=AssetDatabase.GetAssetPath(sprite);if(!path.EndsWith(".png",StringComparison.OrdinalIgnoreCase))continue;
                var texture=new Texture2D(2,2);if(!texture.LoadImage(System.IO.File.ReadAllBytes(path))){UnityEngine.Object.DestroyImmediate(texture);continue;}
                var r=sprite.rect;int xmin=(int)r.xMax,ymin=(int)r.yMax,xmax=-1,ymax=-1;
                var pixels=texture.GetPixels32();
                for(int y=(int)r.y;y<(int)r.yMax;y++)for(int x=(int)r.x;x<(int)r.xMax;x++)
                    if(pixels[y*texture.width+x].a>12){xmin=Math.Min(xmin,x);ymin=Math.Min(ymin,y);xmax=Math.Max(xmax,x);ymax=Math.Max(ymax,y);}
                if(xmax>=xmin)bounds.Add(new HeroScreenCatalog.ActorBounds{sprite=sprite,local=new Rect((xmin-r.x-sprite.pivot.x)/sprite.pixelsPerUnit,(ymin-r.y-sprite.pivot.y)/sprite.pixelsPerUnit,(xmax-xmin+1)/sprite.pixelsPerUnit,(ymax-ymin+1)/sprite.pixelsPerUnit)});
                UnityEngine.Object.DestroyImmediate(texture);
            }
            cat.actorBounds=bounds.ToArray();EditorUtility.SetDirty(cat);
            var hud=PrefabUtility.LoadPrefabContents(Prefabs+"ActorHud.prefab");
            try{ConfigureActor(hud.GetComponent<ActorHudView>());PrefabUtility.SaveAsPrefabAsset(hud,Prefabs+"ActorHud.prefab");}finally{PrefabUtility.UnloadPrefabContents(hud);}
            var root=PrefabUtility.LoadPrefabContents(Prefabs+"UiRoot.prefab");
            try{ConfigureHeader(root.GetComponentInChildren<HeroScreenView>(true));PrefabUtility.SaveAsPrefabAsset(root,Prefabs+"UiRoot.prefab");}finally{PrefabUtility.UnloadPrefabContents(root);}
            // Touch only the existing loaded HeroScreen scene; never open another Editor or replace another scene.
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
            {
                var scene=UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);if(scene.path!="Assets/Scenes/HeroScreen.unity")continue;
                var all=scene.GetRootGameObjects();var safe=all.SelectMany(g=>g.GetComponentsInChildren<SafeAreaRoot>(true)).FirstOrDefault();
                foreach(var bg in all.SelectMany(g=>g.GetComponentsInChildren<BattleBackdropLayout>(true)))
                {bg.safeArea=safe==null?null:(RectTransform)safe.transform;bg.panelTop=cat.panelTop;bg.GetComponent<SpriteRenderer>().sprite=cat.backdrop;bg.Apply();EditorUtility.SetDirty(bg);}
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();Debug.Log("R16/R17 authored: compact HUD, header, alpha bounds and Revision04.");
        }
        static RectTransform Node(string name,Transform parent)
        {var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);return (RectTransform)go.transform;}
        static void Anchors(RectTransform r,float x0,float y0,float x1,float y1)
        {r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;r.localScale=Vector3.one;}
        static void Box(RectTransform r,float x,float y,float w,float h)
        {r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);r.localScale=Vector3.one;}
        static void Icon(Button button,Sprite sprite)
        {
            foreach(var graphic in button.GetComponentsInChildren<Graphic>(true))if(graphic.gameObject!=button.gameObject)graphic.gameObject.SetActive(false);
            var old=button.transform.Find("R17Icon");if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var r=Node("R17Icon",button.transform);Anchors(r,.17f,.17f,.83f,.83f);var image=r.gameObject.AddComponent<Image>();image.sprite=sprite;image.preserveAspect=true;image.raycastTarget=false;
        }
        public static void ConfigureHeader(HeroScreenView view)
        {
            if(R17UnifiedHeaderAuthoring.Available){R17UnifiedHeaderAuthoring.Configure(view);return;}
            var header=view.combatHeader;if(header==null)header=view.gameObject.AddComponent<CombatHeaderView>();view.combatHeader=header;
            Anchors((RectTransform)view.locationButton.transform,.02f,.925f,.32f,.98f);
            Anchors((RectTransform)view.stageButton.transform,.35f,.923f,.65f,.978f);
            Anchors(view.stage.rectTransform,.03f,.49f,.97f,.98f);view.stage.fontSize=34;
            // Boss phase and Fortify remain separate from stage progress.
            view.battles.transform.SetParent(view.transform,false);Anchors(view.battles.rectTransform,.43f,.81f,.80f,.845f);view.battles.fontSize=24;
            var progress=(RectTransform)view.progress.transform.parent;progress.SetParent(view.transform,false);Anchors(progress,.43f,.803f,.80f,.811f);
            view.stageTrack.SetActive(false);
            if(header.dotsRoot==null){header.dotsRoot=Node("GroupProgress",view.stageButton.transform);Anchors(header.dotsRoot,.03f,.04f,.97f,.45f);
                var template=Node("DotTemplate",header.dotsRoot);header.dotTemplate=template.gameObject.AddComponent<Image>();header.dotTemplate.raycastTarget=false;template.gameObject.SetActive(false);}
            header.complete=NewArt("dot_complete");header.pending=NewArt("dot_pending");
            if(header.collections==null){header.collections=UnityEngine.Object.Instantiate(view.settingsButton,view.settingsButton.transform.parent);header.collections.name="TopCollections";header.collections.onClick=new Button.ButtonClickedEvent();}
            header.collectionsLabel=header.collections.GetComponentInChildren<TMP_Text>(true);
            var buttons=new[]{view.settingsButton,header.collections,view.worldButton,view.autoPushButton};
            var icons=new[]{Existing("Settings Icon"),Existing("Cards_Icon"),Existing("Map_Icon_nav"),NewArt("auto_on")};
            float[] top={.005f,.059f,.112f,.166f},bottom={.057f,.110f,.163f,.218f};
            for(int i=0;i<buttons.Length;i++){Anchors((RectTransform)buttons[i].transform,.86f,1-bottom[i],.976f,1-top[i]);Icon(buttons[i],icons[i]);}
            if(header.collectionsBadge==null){var badge=Node("RewardBadge",header.collections.transform);Anchors(badge,.72f,.72f,1.06f,1.06f);var image=badge.gameObject.AddComponent<Image>();image.sprite=Existing("Red_Notification");image.preserveAspect=true;image.raycastTarget=false;header.collectionsBadge=badge.gameObject;}header.collectionsBadge.SetActive(false);
            header.autoIcon=view.autoPushButton.transform.Find("R17Icon").GetComponent<Image>();header.autoOn=NewArt("auto_on");header.autoOff=NewArt("auto_off");
            view.autoPush.gameObject.SetActive(false);view.autoPushState.gameObject.SetActive(false);
        }
        public static void ConfigureActor(ActorHudView hud)
        {
            if(hud.compactRoot==null){hud.compactRoot=Node("CompactHud",hud.transform);hud.compactRoot.anchorMin=hud.compactRoot.anchorMax=new Vector2(.5f,1);hud.compactRoot.pivot=new Vector2(.5f,1);hud.compactRoot.sizeDelta=new Vector2(205,76);hud.compactRoot.anchoredPosition=Vector2.zero;}
            hud.compactRoot.sizeDelta=new Vector2(205,76);
            hud.title.gameObject.SetActive(false);hud.hp.gameObject.SetActive(false);hud.effects.gameObject.SetActive(false);
            var health=(RectTransform)hud.health.transform.parent;health.SetParent(hud.compactRoot,false);Box(health,28,0,177,16);
            var ready=(RectTransform)hud.readiness.transform.parent;ready.SetParent(hud.compactRoot,false);Box(ready,28,19,177,10);hud.readiness.sprite=NewArt("readiness_fill");hud.readiness.color=Color.white;
            hud.target.transform.SetParent(hud.compactRoot,false);Box((RectTransform)hud.target.transform,0,0,23,23);
            for(int i=0;i<hud.effectIcons.Length;i++)
            {
                var slot=(RectTransform)hud.effectIcons[i].transform.parent;slot.SetParent(hud.compactRoot,false);Box(slot,28+i*45,33,40,40);
                Anchors(hud.effectIcons[i].rectTransform,.05f,.05f,.95f,.95f);hud.effectCounts[i].fontSize=16;hud.effectCounts[i].enableAutoSizing=false;
                hud.effectCounts[i].alignment=TextAlignmentOptions.BottomRight;Anchors(hud.effectCounts[i].rectTransform,0,0,1,1);
            }
            hud.damage.rectTransform.SetParent(hud.compactRoot,false);Box(hud.damage.rectTransform,0,0,205,35);
        }
    }
}
