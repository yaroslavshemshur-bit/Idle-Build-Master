using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    public static class SettingsScreenBuilder
    {
        const string Root="Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab";
        const string Folder="Assets/Project/Prefabs/UI/SettingsScreen/";
        const string Art="Assets/Project/Art/UI/Settings/";
        static SettingsScreenCatalog C;
        [Serializable] sealed class ImportList{public ImportEntry[] entries;}
        [Serializable] sealed class ImportEntry{public string id,file;public float[] border;public float multiplier;}
        [MenuItem("IBM/UI/Build Settings Screen")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();if(scene.isDirty)throw new InvalidOperationException("Save scene first.");
            var root=PrefabUtility.LoadPrefabContents(Root);
            try{Attach(root.GetComponentInChildren<HeroScreenPresenter>(true));PrefabUtility.SaveAsPrefabAsset(root,Root);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();if(scene.path=="Assets/Scenes/HeroScreen.unity")EditorSceneManager.OpenScene(scene.path);
            Debug.Log("SETTINGS_BUILD_COMPLETE");
        }
        public static void Attach(HeroScreenPresenter hero)
        {
            Directory.CreateDirectory(Folder);
            const string path="Assets/Project/Content/Authoring/Presentation/SettingsScreenCatalog.asset";
            C=AssetDatabase.LoadAssetAtPath<SettingsScreenCatalog>(path);
            if(C==null){C=ScriptableObject.CreateInstance<SettingsScreenCatalog>();AssetDatabase.CreateAsset(C,path);}
            C.shared=hero.catalog;
            var data=JsonUtility.FromJson<ImportList>(File.ReadAllText(Art+"Import.json"));
            var entries=new List<SettingsScreenCatalog.ArtEntry>();
            foreach(var e in data.entries)
            {
                string png=Art+"Owner/"+e.file;AssetDatabase.ImportAsset(png);
                var importer=(TextureImporter)AssetImporter.GetAtPath(png);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
                importer.spritePixelsPerUnit=100;importer.spriteBorder=new Vector4(e.border[0],e.border[1],e.border[2],e.border[3]);
                importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.maxTextureSize=2048;importer.filterMode=FilterMode.Bilinear;importer.wrapMode=TextureWrapMode.Clamp;
                var settings=new TextureImporterSettings();importer.ReadTextureSettings(settings);settings.spriteMeshType=SpriteMeshType.FullRect;importer.SetTextureSettings(settings);importer.SaveAndReimport();
                entries.Add(new SettingsScreenCatalog.ArtEntry{id=e.id,sprite=AssetDatabase.LoadAssetAtPath<Sprite>(png),multiplier=e.multiplier});
            }
            C.art=entries.ToArray();C.numberPrefab=BuildNumber();EditorUtility.SetDirty(C);
            var runtime=hero.GetComponent<SettingsRuntime>()??hero.gameObject.AddComponent<SettingsRuntime>();runtime.catalog=C;
            var audio=hero.GetComponent<GameAudioManager>()??hero.gameObject.AddComponent<GameAudioManager>();
            var sources=hero.GetComponents<AudioSource>();
            while(sources.Length<2){hero.gameObject.AddComponent<AudioSource>();sources=hero.GetComponents<AudioSource>();}
            audio.musicSource=sources[0];audio.soundSource=sources[1];
            foreach(var s in sources){s.playOnAwake=false;s.spatialBlend=0;}
            runtime.audioManager=audio;hero.settingsRuntime=runtime;
            var feedback=hero.GetComponent<HeroCombatFeedback>()??hero.gameObject.AddComponent<HeroCombatFeedback>();feedback.runtime=runtime;hero.combatFeedback=feedback;
            BuildRow("Volume");BuildRow("Toggle");BuildRow("Language");BuildRow("Segments");BuildSection();
            var r=Node("SettingsWindow",null);var p=r.gameObject.AddComponent<SettingsWindowPresenter>();p.catalog=C;
            p.dimmer=Node("FullScreenDimmer",r);var dim=Image(p.dimmer,null);dim.color=new Color(0,0,0,.64f);dim.raycastTarget=true;
            p.panel=Node("Window",r);Image(p.panel,"window_panel").raycastTarget=true;
            p.header=Node("Header",p.panel);Image(p.header,"header_blue");
            Icon("Gear",p.header,"icon_gear",.045f,.12f,.16f,.88f);
            Label("Title",p.header,"title",0,.19f,.1f,.85f,.9f,Color.white);
            p.closeCross=Button(Node("CloseCross",p.header,.87f,.13f,.975f,.88f),"close_red_base");Icon("Cross",p.closeCross.transform,"close_cross",.20f,.20f,.80f,.80f);
            p.footer=Node("Footer",p.panel);
            p.version=Label("Version",p.footer,null,3,.05f,.76f,.95f,.99f,C.secondary);p.version.alignment=TextAlignmentOptions.Center;
            p.close=Button(Node("Close",p.footer,.30f,.12f,.70f,.74f),"close_yellow_base");Label("Caption",p.close.transform,"close",1,.04f,.04f,.96f,.96f,C.ink).alignment=TextAlignmentOptions.Center;
            p.viewport=Node("ScrollViewport",p.panel);p.viewport.gameObject.AddComponent<RectMask2D>();var hit=Image(p.viewport,null);hit.color=Color.clear;hit.raycastTarget=true;
            p.scroll=p.viewport.gameObject.AddComponent<ScrollRect>();p.scroll.viewport=p.viewport;p.scroll.horizontal=false;p.scroll.vertical=true;p.scroll.movementType=ScrollRect.MovementType.Clamped;p.scroll.scrollSensitivity=42;
            var content=Node("Content",p.viewport,0,1,1,1);content.pivot=new Vector2(.5f,1);p.content=Vertical(content);Fit(content);p.scroll.content=content;
            var sections=new List<SettingsWindowPresenter.Section>();var rows=new List<SettingsWindowPresenter.Row>();
            RectTransform Group(string name,string title,string icon)
            {
                var section=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"SettingsSection.prefab"),content);section.name=name;
                var heading=(RectTransform)section.transform.Find("Heading");Key(heading.Find("Caption").GetComponent<TMP_Text>(),title);
                heading.Find("Icon").GetComponent<Image>().sprite=C.Sprite(icon);
                sections.Add(new SettingsWindowPresenter.Section{group=section.GetComponent<VerticalLayoutGroup>(),heading=heading.GetComponent<LayoutElement>()});
                return (RectTransform)section.transform;
            }
            void Row(RectTransform row,bool account=false){rows.Add(new SettingsWindowPresenter.Row{group=row.GetComponent<HorizontalLayoutGroup>(),layout=row.GetComponent<LayoutElement>(),account=account});}
            var account=Group("Account","account","icon_account");
            var ar=Node("AccountCard",account);Image(ar,"row_inset");Horizontal(ar);ar.gameObject.AddComponent<LayoutElement>();Row(ar,true);
            var avatarBox=Node("Avatar",ar);Width(avatarBox,4);
            var avatarSquare=Node("Square",avatarBox);var squareFit=avatarSquare.gameObject.AddComponent<AspectRatioFitter>();squareFit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;squareFit.aspectRatio=1;
            var mask=Node("ImageMask",avatarSquare,.06f,.06f,.94f,.94f);var rounded=mask.gameObject.AddComponent<UiRoundedPanel>();rounded.SetPalette(UiPanelPalette.Custom);rounded.radius=16;rounded.raycastTarget=false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            p.placeholder=Icon("Placeholder",mask,"avatar_placeholder");
            p.avatar=Node("ProfilePhoto",mask).gameObject.AddComponent<RawImage>();p.avatar.raycastTarget=false;
            var avatarFit=p.avatar.gameObject.AddComponent<AspectRatioFitter>();avatarFit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;avatarFit.aspectRatio=1;
            Icon("Frame",avatarSquare,"avatar_frame");
            var serviceIcon=Node("ServiceIcon",ar);Width(serviceIcon,5);Icon("GooglePlayGames",serviceIcon,"google_play_games_official",0,.55f,1,.95f);
            p.accountColumn=Node("Profile",ar);Flex(p.accountColumn);var ac=Vertical(p.accountColumn);ac.spacing=6;ac.childForceExpandHeight=false;
            var service=Label("Service",p.accountColumn,"account.service",2);service.textWrappingMode=TextWrappingModes.NoWrap;
            p.profileName=Label("ProfileName",p.accountColumn,null,2);p.profileName.textWrappingMode=TextWrappingModes.Normal;
            var state=Node("State",p.accountColumn);var sg=Horizontal(state);sg.spacing=12;
            var check=Node("Check",state);Width(check,6);p.connectedCheck=Icon("Icon",check,"connected_check");
            p.accountState=Label("Status",state,null,3);Flex(p.accountState.rectTransform);
            p.accountHint=Label("Hint",p.accountColumn,null,3);p.accountHint.color=C.secondary;
            p.connect=Button(Node("Connect",p.accountColumn),"close_yellow_base");p.connect.gameObject.AddComponent<LayoutElement>().preferredHeight=66;
            p.connectText=Label("Caption",p.connect.transform,"account.connect",3);p.connectText.alignment=TextAlignmentOptions.Center;
            var language=Group("Language","language","icon_language_header");var lr=InstanceRow("Language",language);Row(lr);
            Key(lr.Find("Caption").GetComponent<TMP_Text>(),"language.row");
            p.languageOpen=lr.GetComponent<Button>();p.currentLanguage=lr.Find("Value").GetComponent<TMP_Text>();
            var sound=Group("Audio","audio","icon_music");p.volumes=new Slider[2];p.volumeValues=new TMP_Text[2];
            for(int i=0;i<2;i++){var vr=InstanceRow("Volume",sound);vr.name=i==0?"Music":"SoundEffects";Row(vr);Key(vr.Find("Caption").GetComponent<TMP_Text>(),i==0?"music":"sound");vr.Find("Icon").GetComponent<Image>().sprite=C.Sprite(i==0?"icon_music":"icon_sound");p.volumes[i]=vr.Find("Slider").GetComponent<Slider>();p.volumeValues[i]=vr.Find("Percent").GetComponent<TMP_Text>();}
            var effects=Group("Feedback","feedback","icon_gear");p.toggles=new Toggle[3];p.toggleStates=new TMP_Text[3];p.toggleBacks=new Image[3];p.toggleKnobs=new RectTransform[3];
            for(int i=0;i<3;i++){var tr=InstanceRow("Toggle",effects);tr.name=new[]{"Vibration","ScreenShake","ReduceFlashes"}[i];Row(tr);Key(tr.Find("Caption").GetComponent<TMP_Text>(),new[]{"vibration","shake","flashes"}[i]);tr.Find("Icon").GetComponent<Image>().sprite=C.Sprite(new[]{"icon_vibration","icon_screen_shake","icon_reduce_flashes"}[i]);p.toggles[i]=tr.Find("Toggle").GetComponent<Toggle>();p.toggleStates[i]=tr.Find("State").GetComponent<TMP_Text>();p.toggleBacks[i]=p.toggles[i].GetComponent<Image>();p.toggleKnobs[i]=(RectTransform)p.toggles[i].transform.Find("Knob");}
            var numbers=Group("DamageNumbers","numbers","icon_damage_numbers");var nr=InstanceRow("Segments",numbers);Row(nr);
            p.numberChoices=new Button[2];p.numberBackgrounds=new Image[2];p.numberNames=new TMP_Text[2];
            for(int i=0;i<2;i++){var b=nr.Find("Choice"+i).GetComponent<Button>();p.numberChoices[i]=b;p.numberBackgrounds[i]=b.image;p.numberNames[i]=b.GetComponentInChildren<TMP_Text>();}
            var explanation=Label("Explanation",numbers,"less.info",3);explanation.color=C.secondary;
            BuildLanguageDialog(p,r);
            p.sections=sections.ToArray();p.rows=rows.ToArray();
            p.fonts=r.GetComponentsInChildren<TMP_Text>(true).Select(t=>new SettingsWindowPresenter.FontBinding{text=t,role=t.fontSize==C.titleSize?0:t.fontSize==C.headingSize?1:t.fontSize==C.bodySize?2:3}).ToArray();
            p.widths=r.GetComponentsInChildren<LayoutElement>(true).Where(e=>e.preferredWidth>0&&Array.IndexOf(C.widths,e.preferredWidth)>=0).Select(e=>new SettingsWindowPresenter.WidthBinding{element=e,role=Array.IndexOf(C.widths,e.preferredWidth)}).ToArray();
            var prefab=PrefabUtility.SaveAsPrefabAsset(r.gameObject,Folder+"SettingsWindow.prefab");UnityEngine.Object.DestroyImmediate(r.gameObject);
            var old=hero.transform.Find("SettingsWindow");if(old!=null)UnityEngine.Object.DestroyImmediate(old.gameObject);
            var window=(GameObject)PrefabUtility.InstantiatePrefab(prefab,hero.transform);window.name="SettingsWindow";hero.view.settings=window.GetComponent<SettingsWindowPresenter>();window.SetActive(false);
        }
        static void BuildLanguageDialog(SettingsWindowPresenter p,RectTransform root)
        {
            var dialog=Node("LanguageDialog",root);p.languageDialog=dialog.gameObject;var shade=Image(Node("Dimmer",dialog),null);shade.color=new Color(0,0,0,.5f);shade.raycastTarget=true;
            p.languagePanel=Node("Panel",dialog);Image(p.languagePanel,"window_panel").raycastTarget=true;
            Label("Title",p.languagePanel,"language.choose",1,.06f,.77f,.94f,.96f).alignment=TextAlignmentOptions.Center;
            p.languageChoices=new Button[2];p.languageNames=new TMP_Text[2];p.languageChecks=new Image[2];
            for(int i=0;i<2;i++)
            {var rect=Node("Language_"+i,p.languagePanel,.06f,.52f-i*.25f,.94f,.73f-i*.25f);p.languageChoices[i]=Button(rect,"row_inset");p.languageNames[i]=Label("Name",rect,null,2,.06f,.06f,.80f,.94f);p.languageChecks[i]=Icon("Selected",rect,"connected_check",.84f,.15f,.96f,.85f);}
            p.languageClose=Button(Node("Close",p.languagePanel,.27f,.04f,.73f,.22f),"close_yellow_base");Label("Caption",p.languageClose.transform,"close",2).alignment=TextAlignmentOptions.Center;dialog.gameObject.SetActive(false);
        }
        static void BuildSection()
        {
            var root=Node("SettingsSection",null);Image(root,"section_panel");var group=Vertical(root);group.spacing=12;group.padding=new RectOffset(22,22,0,22);
            var heading=Node("Heading",root);heading.gameObject.AddComponent<LayoutElement>().preferredHeight=C.sectionHeaderHeight;var row=Horizontal(heading);row.spacing=24;
            var icon=Icon("Icon",heading,"icon_gear");Width(icon.rectTransform,0);
            var caption=Label("Caption",heading,null,1);Flex(caption.rectTransform);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"SettingsSection.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
        }
        static void BuildRow(string kind)
        {
            var root=Node(kind+"Row",null);root.sizeDelta=new Vector2(1100,C.rowHeight);Image(root,"row_inset");var g=Horizontal(root);g.padding=new RectOffset(20,20,20,20);g.spacing=16;root.gameObject.AddComponent<LayoutElement>().preferredHeight=C.rowHeight;
            if(kind!="Segments")
            {var icon=Icon("Icon",root,kind=="Language"?"icon_language":"icon_music");Width(icon.rectTransform,0);var label=Label("Caption",root,null,2);if(kind=="Volume")Width(label.rectTransform,1);else Flex(label.rectTransform);}
            if(kind=="Volume")
            {
                var slider=Node("Slider",root);Width(slider,7,true);var touch=Image(slider,null);touch.color=Color.clear;touch.raycastTarget=true;var s=slider.gameObject.AddComponent<Slider>();s.minValue=0;s.maxValue=100;s.wholeNumbers=true;
                var track=Node("Track",slider,0,.32f,1,.68f);var back=Image(track,"slider_track");back.raycastTarget=true;s.targetGraphic=back;
                var area=Node("FillArea",slider,.015f,.36f,.985f,.64f);var clip=Node("FillClip",area);clip.gameObject.AddComponent<RectMask2D>();var fill=Node("Artwork",clip);Image(fill,"slider_fill");s.fillRect=clip;
                var fillView=slider.gameObject.AddComponent<SettingsSliderFill>();fillView.area=area;fillView.art=fill;
                var handleArea=Node("HandleArea",slider,.02f,.5f,.98f,.5f);var handle=Node("Handle",handleArea,.5f,.5f,.5f,.5f);handle.sizeDelta=new Vector2(64,64);var knob=Image(handle,"slider_thumb");knob.type=UnityEngine.UI.Image.Type.Simple;knob.preserveAspect=true;s.handleRect=handle;
                var percent=Label("Percent",root,null,2);Width(percent.rectTransform,6);percent.alignment=TextAlignmentOptions.Center;percent.textWrappingMode=TextWrappingModes.NoWrap;
            }
            if(kind=="Toggle")
            {
                var rect=Node("Toggle",root);Width(rect,2);var t=rect.gameObject.AddComponent<Toggle>();var back=Image(rect,"toggle_on_base");back.raycastTarget=true;t.targetGraphic=back;t.transition=Selectable.Transition.ColorTint;
                var knob=Node("Knob",rect,.75f,.5f,.75f,.5f);knob.sizeDelta=new Vector2(64,64);Image(knob,"toggle_thumb").type=UnityEngine.UI.Image.Type.Simple;t.graphic=null;
                var state=Label("State",root,null,2);Width(state.rectTransform,3);
            }
            if(kind=="Language")
            {var button=root.gameObject.AddComponent<Button>();root.GetComponent<Image>().raycastTarget=true;button.targetGraphic=root.GetComponent<Image>();var value=Label("Value",root,null,2);Flex(value.rectTransform);value.alignment=TextAlignmentOptions.Right;var arrow=Icon("Arrow",root,"arrow_right");Width(arrow.rectTransform,6);}
            if(kind=="Segments")for(int i=0;i<2;i++){var b=Button(Node("Choice"+i,root),i==1?"segment_selected":"segment_unselected");Flex((RectTransform)b.transform);Label("Caption",b.transform,i==1?"less":"all",2).alignment=TextAlignmentOptions.Center;}
            PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"Settings"+kind+"Row.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
        }
        static RectTransform InstanceRow(string kind,Transform parent)=>(RectTransform)((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"Settings"+kind+"Row.prefab"),parent)).transform;
        static TMP_Text BuildNumber()
        {var r=Node("FloatingNumber",null,.5f,.5f,.5f,.5f);r.sizeDelta=new Vector2(300,90);var text=Label("Number",r,null,1);text.alignment=TextAlignmentOptions.Center;var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Project/Art/UI/HeroScreen/Fonts/"+C.shared.font.name+"-Outline.mat");if(mat!=null)text.fontSharedMaterial=mat;var prefab=PrefabUtility.SaveAsPrefabAsset(text.gameObject,Folder+"FloatingNumber.prefab");UnityEngine.Object.DestroyImmediate(r.gameObject);return prefab.GetComponent<TMP_Text>();}
        static RectTransform Node(string name,Transform parent,float x0=0,float y0=0,float x1=1,float y1=1){var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static Image Image(RectTransform r,string id){var i=r.gameObject.AddComponent<Image>();i.sprite=id==null?null:C.Sprite(id);i.type=UnityEngine.UI.Image.Type.Sliced;i.pixelsPerUnitMultiplier=id==null?1:C.Multiplier(id);i.raycastTarget=false;return i;}
        static Image Icon(string name,Transform parent,string id,float x0=0,float y0=0,float x1=1,float y1=1){var image=Image(Node(name,parent,x0,y0,x1,y1),id);image.type=UnityEngine.UI.Image.Type.Simple;image.preserveAspect=true;return image;}
        static Button Button(RectTransform r,string id){var i=Image(r,id);i.raycastTarget=true;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=i;return b;}
        static TMP_Text Label(string name,Transform parent,string key,int role,float x0=0,float y0=0,float x1=1,float y1=1,Color? color=null)
        {var t=Node(name,parent,x0,y0,x1,y1).gameObject.AddComponent<TextMeshProUGUI>();t.font=role<2?C.shared.font:C.shared.bodyFont;t.fontSize=role==0?C.titleSize:role==1?C.headingSize:role==2?C.bodySize:C.smallSize;t.color=color??C.ink;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;t.textWrappingMode=TextWrappingModes.Normal;t.overflowMode=TextOverflowModes.Overflow;if(role==0){var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/Project/Art/UI/HeroScreen/Fonts/"+C.shared.font.name+"-Outline.mat");if(mat!=null)t.fontSharedMaterial=mat;}if(key!=null)Key(t,key);return t;}
        static void Key(TMP_Text t,string key){var label=t.GetComponent<UiCatalogLabel>()??t.gameObject.AddComponent<UiCatalogLabel>();label.catalog=C.shared;label.key="settings."+key;t.text=C.shared.Text(label.key);}
        static HorizontalLayoutGroup Horizontal(RectTransform r){var g=r.gameObject.AddComponent<HorizontalLayoutGroup>();g.childControlWidth=g.childControlHeight=true;g.childForceExpandWidth=false;g.childForceExpandHeight=true;g.childAlignment=TextAnchor.MiddleLeft;return g;}
        static VerticalLayoutGroup Vertical(RectTransform r){var g=r.gameObject.AddComponent<VerticalLayoutGroup>();g.childControlWidth=g.childControlHeight=true;g.childForceExpandWidth=true;g.childForceExpandHeight=false;return g;}
        static void Fit(RectTransform r){var f=r.gameObject.AddComponent<ContentSizeFitter>();f.verticalFit=ContentSizeFitter.FitMode.PreferredSize;}
        static void Width(RectTransform r,int role,bool flexible=false){var l=r.GetComponent<LayoutElement>()??r.gameObject.AddComponent<LayoutElement>();l.minWidth=l.preferredWidth=C.widths[role];l.flexibleWidth=flexible?1:0;}
        static void Flex(RectTransform r){var l=r.gameObject.AddComponent<LayoutElement>();l.flexibleWidth=1;l.minWidth=0;}
    }
}
