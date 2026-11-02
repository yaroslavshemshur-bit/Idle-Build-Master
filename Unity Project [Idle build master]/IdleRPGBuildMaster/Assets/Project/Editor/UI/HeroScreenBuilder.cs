using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using IBM.Authoring;
using IBM.Presentation;
using IBM.Presentation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;

namespace IBM.Editor.UI
{
    public static partial class HeroScreenBuilder
    {
        const string Art="Assets/Project/Art/UI/HeroScreen/";
        const string Prefabs="Assets/Project/Prefabs/UI/HeroScreen/";
        const string CatalogPath="Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset";
        static HeroScreenCatalog c;
        static List<HeroScreenCatalog.Entry> entries;
        static readonly Color Ink=new Color(.17f,.12f,.23f), Cream=new Color(.92f,.84f,.72f), Dark=new Color(.12f,.16f,.26f), Blue=new Color(.19f,.37f,.70f), Gold=new Color(1,.76f,.19f);

        [MenuItem("IBM/UI/Build Hero Screen")]
        public static void Build()
        {
            Directory.CreateDirectory(Prefabs);Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
            AssetDatabase.Refresh();
            c=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>(CatalogPath);
            if(c==null){c=ScriptableObject.CreateInstance<HeroScreenCatalog>();AssetDatabase.CreateAsset(c,CatalogPath);}
            entries=new List<HeroScreenCatalog.Entry>();
            ImportArt();
            ImportOwnerArt();
            c.font=FinalFont("NunitoSans-800");c.bodyFont=FinalFont("RobotoCondensed-600");
            c.panel=MakePanel("RoundedPanel",false);c.button=MakePanel("RoundedButton",true);
            TextEntries();
            foreach(var enemy in AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset").enemies)
            {
                string spriteId=enemy.id.Contains("scout")?"archer":enemy.id.Contains("guard")||enemy.id.Contains("chieftain")?"guard":"goblin";
                string name=enemy.id.Contains("chieftain")?"Goblin Chieftain":spriteId=="archer"?"Goblin Scout":spriteId=="guard"?"Goblin Guard":"Goblin";
                var battleSprite=c.Sprite(spriteId);
                if(enemy.id=="location-01.chieftain")
                    battleSprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/EnemySprites/enemy_goblin_chieftain.png")??battleSprite;
                else if(enemy.id.StartsWith("location-01.",StringComparison.Ordinal)&&enemy.id.Contains("hobgoblin"))
                    battleSprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/EnemySprites/enemy_hobgoblin_guard.png")??battleSprite;
                Add(enemy.id,name,battleSprite);
            }
            c.entries=entries.ToArray();EditorUtility.SetDirty(c);AssetDatabase.SaveAssets();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var cameraGo=new GameObject("WorldCamera",typeof(Camera));var camera=cameraGo.GetComponent<Camera>();camera.orthographic=true;camera.orthographicSize=10;camera.transform.position=new Vector3(0,0,-10);camera.backgroundColor=new Color(.26f,.65f,.91f);camera.clearFlags=CameraClearFlags.SolidColor;
            var world=new GameObject("WorldPresentationRoot");
            var bg=new GameObject("GreenFieldsBackdrop",typeof(SpriteRenderer));bg.transform.SetParent(world.transform);var bgRenderer=bg.GetComponent<SpriteRenderer>();bgRenderer.sprite=c.backdrop;bgRenderer.sortingOrder=-100;var backdropLayout=bg.AddComponent<BattleBackdropLayout>();backdropLayout.worldCamera=camera;backdropLayout.Apply();
            var root=new GameObject("GameRoot",typeof(GameRoot));var game=root.GetComponent<GameRoot>();
            var so=new SerializedObject(game);
            so.FindProperty("contentAsset").objectReferenceValue=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            so.FindProperty("balanceAsset").objectReferenceValue=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset");
            so.FindProperty("interfaceAsset").objectReferenceValue=AssetDatabase.LoadAssetAtPath<InterfaceTuningAsset>("Assets/Project/Content/Authoring/Tuning/InterfaceTuning.asset");so.ApplyModifiedPropertiesWithoutUndo();
            var ui=Node("UiRoot",null);var canvas=ui.gameObject.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=ui.gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=c.referenceResolution;scaler.matchWidthOrHeight=0;
            ui.gameObject.AddComponent<GraphicRaycaster>();
            var safe=Node("SafeAreaRoot",ui);safe.gameObject.AddComponent<SafeAreaRoot>();
            var shell=Node("GameplayShell",safe);var view=shell.gameObject.AddComponent<HeroScreenView>();
            view.battleViewport=Node("BattleViewport",shell,.0f,.535f,1,.80f);
            view.actorHudLayer=Node("ActorHudLayer",shell);
            var header=Node("HeaderHud",shell);
            var loc=Button("Location",header,.02f,.925f,.32f,.98f,new Color(.65f,.40f,.21f));view.locationButton=loc;
            Icon("Map",loc.transform,"map",.01f,.04f,.30f,.96f);view.location=Label("LocationText",loc.transform,"location-01",.30f,.1f,.98f,.9f,29,Color.white);
            var stage=Button("Stage",header,.35f,.923f,.65f,.978f,Dark);view.stageButton=stage;
            view.stage=Label("StageText",stage.transform,"stage",0,.58f,1,1,30,Color.white);
            view.battles=Label("Battles",stage.transform,"battles",0,.30f,1,.63f,24,Color.white);
            view.progress=Bar("Progress",stage.transform,.08f,.10f,.92f,.24f,new Color(.23f,.85f,.17f));
            var exp=Panel("ExpHud",header,0,.849f,.40f,.92f,Dark);
            view.expButton=exp.gameObject.AddComponent<Button>();exp.GetComponent<Image>().raycastTarget=true;view.expButton.targetGraphic=exp.GetComponent<Image>();
            Icon("ExpStar",exp,"exp",.02f,.32f,.27f,.99f);view.exp=Label("Exp",exp,"exp",.25f,.40f,.98f,.96f,37,Color.white,TextAlignmentOptions.MidlineLeft);
            view.multiplier=Label("Multiplier",exp,"exp.multiplier",.05f,.05f,.97f,.40f,26,Color.white,TextAlignmentOptions.MidlineLeft);
            view.settingsButton=Button("Settings",header,.86f,.943f,.976f,.995f,Dark);Icon("SettingsIcon",view.settingsButton.transform,"settings",.10f,.29f,.90f,.99f);Label("SettingsLabel",view.settingsButton.transform,"settings",.02f,.03f,.98f,.34f,20,Color.white);
            view.worldButton=Button("Powers",header,.86f,.89f,.976f,.941f,Dark);Label("PowerSymbol",view.worldButton.transform,"power.symbol",.1f,.30f,.68f,.98f,58,new Color(.75f,.2f,1));Label("PowersLabel",view.worldButton.transform,"powers",0,.01f,1,.35f,24,Color.white);
            var badge=Panel("Badge",view.worldButton.transform,.71f,.68f,1.02f,1.05f,new Color(.8f,.06f,.07f));
            view.powerCount=Label("Count",badge,"zero",0,0,1,1,24,Color.white);
            view.powerNew=Label("New",view.worldButton.transform,"new",.48f,-.12f,1.05f,.18f,18,Gold).gameObject;
            view.autoPushButton=Button("AutoPush",header,.86f,.837f,.976f,.888f,Gold);view.autoPush=Label("AutoPushLabel",view.autoPushButton.transform,"auto.push",.02f,.03f,.98f,.97f,28,Ink);
            view.panel=Panel("StatsPanel",shell,0,.097f,1,.525f,Cream);
            var panelHeader=Panel("HeroHeader",view.panel,.03f,.875f,.52f,1,Blue);Icon("HeroIcon",panelHeader,"helmet",.005f,-.04f,.25f,1.04f);Label("HeroLabel",panelHeader,"hero",.25f,.1f,.95f,.9f,46,Color.white,TextAlignmentOptions.MidlineLeft);
            var wallet=Panel("ExpWallet",view.panel,.55f,.892f,.76f,.974f,Dark);Icon("ExpIcon",wallet,"exp",-.01f,-.12f,.37f,1.12f);view.panelExp=Label("ExpValue",wallet,"zero",.34f,0,.97f,1,33,Color.white);
            var gems=Panel("CrystalWallet",view.panel,.78f,.892f,.96f,.974f,Dark);Icon("CrystalIcon",gems,"crystal",-.01f,-.08f,.37f,1.08f);view.crystals=Label("CrystalValue",gems,"currency.pending",.34f,0,.98f,1,31,Color.white);
            var viewport=Node("Viewport",view.panel,.02f,.018f,.98f,.855f);viewport.gameObject.AddComponent<RectMask2D>();var viewportHit=viewport.gameObject.AddComponent<Image>();viewportHit.color=Color.clear;
            var content=Node("Content",viewport);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);content.sizeDelta=Vector2.zero;
            var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.spacing=12;layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandWidth=true;layout.childForceExpandHeight=false;
            var fitter=content.gameObject.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
            var purchase=Panel("PurchasePanel",content,0,0,1,1,new Color(.97f,.9f,.79f));purchase.gameObject.AddComponent<LayoutElement>().preferredHeight=530;
            var portrait=Panel("PortraitFrame",purchase,.02f,.04f,.31f,.91f,new Color(.67f,.48f,.29f));portrait.gameObject.AddComponent<RectMask2D>();Icon("Portrait",portrait,"hero.portrait",0,0,1,1);portrait.Find("Portrait").GetComponent<Image>().preserveAspect=false;
            var modeRoot=Node("BuyMode",purchase,.55f,.82f,.98f,.985f);var mh=modeRoot.gameObject.AddComponent<HorizontalLayoutGroup>();mh.spacing=4;mh.childForceExpandWidth=true;mh.childControlWidth=true;mh.childControlHeight=true;
            view.modes=new Button[3];for(int i=0;i<3;i++){view.modes[i]=Button("Mode"+i,modeRoot,0,0,1,1,Cream);if(i==0)view.modes[i].GetComponent<UiRoundedPanel>().SetPalette(UiPanelPalette.Blue);Label("Label",view.modes[i].transform,"mode."+i,0,0,1,1,32,i==0?Color.white:Ink);}
            var rows=Node("Rows",purchase,.34f,.03f,.98f,.81f);var rowsLayout=rows.gameObject.AddComponent<VerticalLayoutGroup>();rowsLayout.spacing=6;rowsLayout.childControlWidth=true;rowsLayout.childControlHeight=true;rowsLayout.childForceExpandHeight=true;
            var rowPrefab=BuildRow();view.statValues=new TMP_Text[4];view.statGains=new TMP_Text[4];view.statPrices=new TMP_Text[4];view.purchases=new HoldPurchaseButton[4];view.statInfo=new Button[4];
            for(int i=0;i<4;i++)
            {
                var row=(GameObject)PrefabUtility.InstantiatePrefab(rowPrefab,rows);row.name="Stat_"+i;var stripe=Panel("RowTint",row.transform,0,0,1,1,new Color(.56f,.44f,.32f,i%2==0?.07f:.025f));stripe.SetAsFirstSibling();
                row.transform.Find("Icon").GetComponent<Image>().sprite=c.Sprite(new[]{"str","vit","agi","dex"}[i]);
                var label=row.transform.Find("Info/Label").GetComponent<UiCatalogLabel>();label.key="stat."+i;label.GetComponent<TMP_Text>().text=c.Text(label.key);
                view.statInfo[i]=row.transform.Find("Info").GetComponent<Button>();
                view.statValues[i]=row.transform.Find("Value").GetComponent<TMP_Text>();view.statGains[i]=row.transform.Find("Gain").GetComponent<TMP_Text>();view.statPrices[i]=row.transform.Find("Buy/Price").GetComponent<TMP_Text>();view.purchases[i]=row.transform.Find("Buy").GetComponent<HoldPurchaseButton>();
            }
            var derived=Panel("DerivedStats",content,0,0,1,1,new Color(.97f,.90f,.79f));derived.gameObject.AddComponent<LayoutElement>().preferredHeight=390;
            view.derivedToggle=Button("DerivedToggle",derived,0,.79f,1,1,new Color(1,1,1,0));Label("DerivedTitle",view.derivedToggle.transform,"derived",.03f,0,.94f,1,34,Ink,TextAlignmentOptions.MidlineLeft);
            var derivedContent=Node("DerivedContent",derived,.02f,.02f,.98f,.78f);view.derivedContent=derivedContent.gameObject;
            var grid=derivedContent.gameObject.AddComponent<GridLayoutGroup>();grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=2;grid.cellSize=new Vector2(540,57);grid.spacing=new Vector2(10,3);grid.startAxis=GridLayoutGroup.Axis.Vertical;
            derivedContent.gameObject.AddComponent<ResponsiveStatGrid>();
            view.derivedValues=new TMP_Text[8];view.derivedInfo=new Button[8];
            for(int i=0;i<8;i++){var cell=Node("Derived_"+i,derivedContent);Label("Name",cell,"derived."+i,.02f,0,.72f,1,27,Ink,TextAlignmentOptions.MidlineLeft);view.derivedValues[i]=Label("Value",cell,"zero",.72f,0,.98f,1,27,Ink,TextAlignmentOptions.MidlineRight);var info=cell.gameObject.AddComponent<Button>();var hit=cell.gameObject.AddComponent<Image>();hit.color=Color.clear;info.targetGraphic=hit;view.derivedInfo[i]=info;}
            view.feedback=Label("Feedback",view.panel,"empty",.04f,.0f,.96f,.027f,19,Ink);
            view.navigation=Panel("BottomNavigation",shell,0,0,1,.095f,Dark);var navLayout=view.navigation.gameObject.AddComponent<HorizontalLayoutGroup>();navLayout.padding=new RectOffset(12,12,8,14);navLayout.spacing=12;navLayout.childControlWidth=true;navLayout.childControlHeight=true;
            view.tabs=new Button[5];string[] icons={"helmet","armor","map","reset","collection"};
            for(int i=0;i<5;i++){var tab=Button("Tab"+i,view.navigation,0,0,1,1,i==0?Blue:Dark);view.tabs[i]=tab;tab.gameObject.AddComponent<LayoutElement>().flexibleWidth=1;Icon("Icon",tab.transform,icons[i],.15f,.31f,.85f,.95f);Label("Label",tab.transform,"tab."+i,.02f,.02f,.98f,.32f,28,Color.white);}
            BuildDialog(view,ui);
            Details(view,header,stage.transform,derived,derivedContent,rows);
            ApplyOwnerSkin(view);
            EquipmentScreenBuilder.Attach(view);
            PowerChoiceBuilder.Attach(view);
            PowersBrowserBuilder.Attach(view);
            ResetScreenBuilder.Attach(view);
            ResetPreparationBuilder.Attach(view);
            CollectionsScreenBuilder.Attach(view);
            var actor=BuildActor();var hud=BuildActorHud();
            var presenter=shell.gameObject.AddComponent<HeroScreenPresenter>();presenter.catalog=c;presenter.view=view;presenter.actorPrefab=actor;presenter.hudPrefab=hud;
            SettingsScreenBuilder.Attach(presenter);
            WorldScreenBuilder.Attach(view);
            HeroShellIntegrationBuilder.Apply(view);
            R16R17Authoring.ConfigureHeader(view);
            PrefabUtility.SaveAsPrefabAsset(ui.gameObject,Prefabs+"UiRoot.prefab");UnityEngine.Object.DestroyImmediate(ui.gameObject);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"UiRoot.prefab"));presenter=instance.GetComponentInChildren<HeroScreenPresenter>();presenter.worldCamera=camera;presenter.worldRoot=world.transform;presenter.backdrop=bgRenderer;
            var boot=root.AddComponent<HeroScreenBootstrap>();boot.gameRoot=game;boot.presenter=presenter;
            new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));
            UnityEngine.Application.runInBackground=true;
            PlayerSettings.runInBackground=true;
            EditorSceneManager.SaveScene(scene,"Assets/Scenes/HeroScreen.unity");AssetDatabase.SaveAssets();
            R16R17Authoring.Apply();
            Debug.Log("HERO_SCREEN_BUILD_COMPLETE");
        }
        static TMP_FontAsset BodyFont()
        {
            var path=Art+"InterfaceBodyFont.ttf";if(!File.Exists(path))File.Copy("C:/Windows/Fonts/arial.ttf",path);AssetDatabase.ImportAsset(path);
            var assetPath=Art+"InterfaceBodyFont.asset";var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);if(font!=null)return font;
            font=TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(path),48,5,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);
            AssetDatabase.CreateAsset(font,assetPath);foreach(var texture in font.atlasTextures)AssetDatabase.AddObjectToAsset(texture,font);AssetDatabase.AddObjectToAsset(font.material,font);return font;
        }
        static void Glyph(string name,Transform parent,UiGlyph glyph,float x0,float y0,float x1,float y1,Color color)
        {var r=Node(name,parent,x0,y0,x1,y1);var graphic=r.gameObject.AddComponent<UiGlyphGraphic>();graphic.glyph=glyph;graphic.color=color;graphic.raycastTarget=false;}
        static void Details(HeroScreenView v,Transform header,Transform stage,Transform derived,Transform derivedContent,Transform rows)
        {
            v.progress.transform.parent.gameObject.SetActive(false);
            var track=Node("StageTrack",stage,.10f,.08f,.90f,.32f);v.stageTrack=track.gameObject;v.progressDots=new Image[4];
            Panel("TrackLine",track,.02f,.42f,.98f,.57f,new Color(.06f,.14f,.25f));
            for(int i=0;i<4;i++){var dot=Panel("Point"+i,track,0,0,0,0,new Color(.21f,.35f,.48f));dot.anchorMin=dot.anchorMax=new Vector2(i*.25f,.5f);dot.sizeDelta=new Vector2(28,28);dot.GetComponent<UiRoundedPanel>().radius=100;v.progressDots[i]=dot.GetComponent<Image>();}
            var boss=Node("BossPoint",track,1,.5f,1,.5f);boss.sizeDelta=new Vector2(60,60);Icon("Boss",boss,"hud.boss",0,0,1,1);
            v.multiplier.rectTransform.anchorMax=new Vector2(.83f,.40f);Glyph("ExpInfo",v.expButton.transform,UiGlyph.Info,.86f,.10f,.94f,.33f,new Color(.52f,.74f,1));
            UnityEngine.Object.DestroyImmediate(v.worldButton.transform.Find("PowerSymbol").gameObject);Icon("Lightning",v.worldButton.transform,"hud.lightning",.25f,.37f,.76f,.96f);
            var newRect=v.powerNew.GetComponent<RectTransform>();newRect.anchorMin=new Vector2(.44f,-.13f);newRect.anchorMax=new Vector2(1.10f,.19f);
            var newBack=Panel("NewBadgeBackground",v.worldButton.transform,.49f,.0f,1.05f,.22f,Gold);newBack.SetSiblingIndex(newRect.GetSiblingIndex());v.powerNew=newBack.gameObject;
            newRect.SetParent(newBack,false);newRect.anchorMin=Vector2.zero;newRect.anchorMax=Vector2.one;newRect.offsetMin=newRect.offsetMax=Vector2.zero;newRect.GetComponent<TMP_Text>().color=Color.white;Outline(newRect.GetComponent<TMP_Text>());
            v.autoPush.GetComponent<UiCatalogLabel>().key="auto.title";v.autoPush.text=c.Text("auto.title");v.autoPush.rectTransform.anchorMin=new Vector2(.30f,.33f);v.autoPush.rectTransform.anchorMax=new Vector2(.98f,.96f);
            Glyph("Play",v.autoPushButton.transform,UiGlyph.Play,.09f,.47f,.28f,.76f,Ink);v.autoPushState=Label("State",v.autoPushButton.transform,"on",.28f,.02f,.98f,.33f,25,new Color(.05f,.60f,.08f));
            Glyph("Chart",v.derivedToggle.transform,UiGlyph.Chart,.025f,.25f,.075f,.79f,Ink);v.derivedToggle.GetComponentInChildren<TMP_Text>().rectTransform.anchorMin=new Vector2(.10f,0);

            var divider=Panel("ColumnDivider",derived,.499f,.10f,.501f,.77f,new Color(.43f,.35f,.29f,.32f));divider.GetComponent<UiRoundedPanel>().radius=0;
            UiGlyph[] glyphs={UiGlyph.Sword,UiGlyph.Sword,UiGlyph.Heart,UiGlyph.Cross,UiGlyph.Shield,UiGlyph.Target,UiGlyph.Wing,UiGlyph.Boot};
            for(int i=0;i<8;i++)
            {
                var cell=derivedContent.GetChild(i);var label=cell.Find("Name").GetComponent<TMP_Text>();label.rectTransform.anchorMin=new Vector2(.15f,0);label.rectTransform.anchorMax=new Vector2(.72f,1);
                Glyph("StatIcon",cell,glyphs[i],.015f,.12f,.125f,.88f,new Color(.24f,.25f,.28f));
                if(i%4!=3){var line=Panel("Divider",cell,.14f,0,.98f,.015f,new Color(.47f,.37f,.27f,.16f));line.GetComponent<UiRoundedPanel>().radius=0;}
            }
            v.navigationBadges=new GameObject[5];
            for(int i=1;i<5;i++)
            {
                if(i==3)continue;var badge=Panel("Notification",v.tabs[i].transform,i==1?.58f:.83f,.82f,1.02f,1.04f,new Color(.95f,.16f,.17f));badge.GetComponent<UiRoundedPanel>().palette=UiPanelPalette.Red;badge.GetComponent<Image>().color=Color.white;badge.GetComponent<UiRoundedPanel>().radius=100;
                if(i==1){badge.GetComponent<UiRoundedPanel>().radius=12;var text=Label("New",badge,"new",0,0,1,1,18,Color.white);Outline(text);}
                if(i!=1){badge.anchorMin=badge.anchorMax=new Vector2(.94f,.94f);badge.sizeDelta=new Vector2(36,36);}
                v.navigationBadges[i]=badge.gameObject;badge.gameObject.SetActive(false);
            }
        }
        static GameObject BuildRow()
        {
            var row=Node("StatPurchaseRow",null);row.sizeDelta=new Vector2(730,96);
            Icon("Icon",row,"str",-.015f,-.04f,.15f,1.04f);var info=Button("Info",row,.155f,.0f,.32f,1,new Color(1,1,1,0));Label("Label",info.transform,"stat.0",0,0,1,1,31,Ink,TextAlignmentOptions.MidlineLeft);
            Label("Value",row,"zero",.32f,0,.48f,1,31,Ink);Panel("GainBackground",row,.49f,.1f,.595f,.90f,new Color(.58f,.50f,.40f,.18f));Label("Gain",row,"zero",.49f,.08f,.595f,.92f,27,Ink);
            var buy=Button("Buy",row,.61f,.01f,1,.99f,Gold);buy.gameObject.AddComponent<HoldPurchaseButton>();Icon("Exp",buy.transform,"exp",.04f,.18f,.27f,.82f);Label("Price",buy.transform,"zero",.28f,.02f,.98f,.98f,29,Ink);
            Skin(buy.transform,"owner.gold");Skin(row.Find("GainBackground"),"owner.gain");
            var result=PrefabUtility.SaveAsPrefabAsset(row.gameObject,Prefabs+"StatPurchaseRow.prefab");UnityEngine.Object.DestroyImmediate(row.gameObject);return result;
        }
        static CombatActorVisual BuildActor()
        {var go=new GameObject("CombatActor",typeof(CombatActorVisual));var body=new GameObject("Body",typeof(SpriteRenderer));body.transform.SetParent(go.transform);var v=go.GetComponent<CombatActorVisual>();v.body=body.GetComponent<SpriteRenderer>();v.body.sprite=c.Sprite("goblin");var shader=Shader.Find("Sprites/Default");var materialPath=Art+"ActorUnlit.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(materialPath);if(mat==null){mat=new Material(shader);AssetDatabase.CreateAsset(mat,materialPath);}v.body.sharedMaterial=mat;
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,Prefabs+"CombatActor.prefab");UnityEngine.Object.DestroyImmediate(go);return prefab.GetComponent<CombatActorVisual>();}
        static ActorHudView BuildActorHud()
        {
            var root=Node("ActorHud",null);root.anchorMin=root.anchorMax=new Vector2(.5f,.5f);root.sizeDelta=new Vector2(205,150);var hud=root.gameObject.AddComponent<ActorHudView>();
            hud.inspect=root.gameObject.AddComponent<Button>();var image=root.gameObject.AddComponent<Image>();image.color=Color.clear;hud.inspect.targetGraphic=image;
            hud.title=Label("Name",root,"hero",0,.68f,1,.9f,26,Color.white);Outline(hud.title);
            hud.hp=Label("Hp",root,"zero",0,.47f,1,.70f,27,Color.white);Outline(hud.hp);
            hud.health=Bar("Health",root,0,.29f,1,.46f,new Color(.25f,.9f,.08f));hud.readiness=Bar("Readiness",root,0,.14f,1,.27f,new Color(.04f,.75f,1));
            hud.target=Label("Target",root,"target",.3f,.90f,.7f,1.22f,40,new Color(1,.2f,.35f)).gameObject;
            hud.effects=Label("Effects",root,"empty",-.12f,-.20f,1.12f,.12f,17,Color.white);Outline(hud.effects);
            hud.effects.gameObject.SetActive(false);
            var effectRow=Node("EffectRow",root,0,-.18f,1,.11f);var layout=effectRow.gameObject.AddComponent<HorizontalLayoutGroup>();layout.spacing=3;layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandWidth=false;
            hud.effectIcons=new Image[3];hud.effectCounts=new TMP_Text[3];
            for(int i=0;i<3;i++){var slot=Panel("Effect"+i,effectRow,0,0,1,1,Dark);slot.gameObject.AddComponent<LayoutElement>().preferredWidth=63;Icon("Icon",slot,"exp",0,0,.6f,1);hud.effectIcons[i]=slot.Find("Icon").GetComponent<Image>();hud.effectCounts[i]=Label("Count",slot,"empty",.48f,0,1,1,14,Color.white);}
            hud.damage=Label("Damage",root,"empty",0,-1.0f,1,-.5f,46,Color.white);Outline(hud.damage);
            ApplyActorSkin(hud);
            R16R17Authoring.ConfigureActor(hud);
            var prefab=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Prefabs+"ActorHud.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);return prefab.GetComponent<ActorHudView>();
        }
        static void BuildDialog(HeroScreenView v,Transform parent)
        {
            var blocker=Panel("ModalLayer",parent,0,0,1,1,new Color(0,0,0,.70f));blocker.GetComponent<Image>().raycastTarget=true;v.dialog=blocker.gameObject;
            var card=Panel("Card",blocker,.06f,.22f,.94f,.78f,Cream);
            v.dialogTitle=Label("Title",card,"hero",.04f,.87f,.96f,.98f,42,Ink);
            v.dialogBody=Label("Body",card,"empty",.06f,.63f,.94f,.86f,28,Ink);
            var viewport=Node("ChoicesViewport",card,.06f,.16f,.94f,.62f);viewport.gameObject.AddComponent<RectMask2D>();var viewportHit=viewport.gameObject.AddComponent<Image>();viewportHit.color=Color.clear;
            var content=Node("Choices",viewport);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);var group=content.gameObject.AddComponent<VerticalLayoutGroup>();group.spacing=10;group.childControlHeight=true;group.childControlWidth=true;group.childForceExpandHeight=false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;v.choicesRoot=content;
            var choice=Button("PowerChoice",null,0,0,1,1,Gold);choice.gameObject.AddComponent<LayoutElement>().preferredHeight=90;Label("Text",choice.transform,"powers",.03f,.03f,.97f,.97f,30,Ink);
            var cp=PrefabUtility.SaveAsPrefabAsset(choice.gameObject,Prefabs+"PowerChoiceOption.prefab");UnityEngine.Object.DestroyImmediate(choice.gameObject);v.choicePrefab=cp.GetComponent<Button>();
            v.dialogClose=Button("Close",card,.60f,.03f,.94f,.13f,Blue);Label("Label",v.dialogClose.transform,"close",0,0,1,1,30,Color.white);
            v.dialogConfirm=Button("Confirm",card,.06f,.03f,.56f,.13f,Gold);Label("Label",v.dialogConfirm.transform,"confirm",0,0,1,1,30,Ink);v.dialog.SetActive(false);
        }
        static RectTransform Node(string name,Transform parent,float x0=0,float y0=0,float x1=1,float y1=1)
        {var go=new GameObject(name,typeof(RectTransform));var r=go.GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static RectTransform Panel(string n,Transform p,float x0,float y0,float x1,float y1,Color color)
        {
            var r=Node(n,p,x0,y0,x1,y1);
            Image im=n=="Location"||n=="Fill"?r.gameObject.AddComponent<Image>():r.gameObject.AddComponent<UiRoundedPanel>();
            im.sprite=c.panel;im.type=Image.Type.Sliced;im.color=color;im.raycastTarget=false;
            if(n=="Location"){im.sprite=c.Sprite("skin.wood");im.color=Color.white;im.pixelsPerUnitMultiplier=3;}
            if(im is UiRoundedPanel rounded)
            {
                var palette=n=="StatsPanel"||n=="Card"?UiPanelPalette.Cream:
                    n=="PurchasePanel"||n=="DerivedStats"?UiPanelPalette.Inset:
                    n=="Stage"||n=="ExpHud"?UiPanelPalette.Glass:
                    n=="ExpWallet"||n=="CrystalWallet"?UiPanelPalette.Wallet:
                    n=="Badge"?UiPanelPalette.Red:
                    n.StartsWith("Mode")?UiPanelPalette.Inset:
                    color==Blue?UiPanelPalette.Blue:color==Gold?UiPanelPalette.Gold:
                    color==Dark&&n!="BottomNavigation"?UiPanelPalette.Navy:UiPanelPalette.Custom;
                rounded.paletteSprites=new Sprite[10];
                rounded.paletteSprites[(int)UiPanelPalette.Cream]=c.Sprite("paint.cream");
                rounded.paletteSprites[(int)UiPanelPalette.Inset]=c.Sprite(n.StartsWith("Mode")?"paint.mode":"paint.inset");
                rounded.paletteSprites[(int)UiPanelPalette.Gold]=c.Sprite("paint.gold");
                rounded.paletteSprites[(int)UiPanelPalette.Blue]=c.Sprite("paint.blue");
                rounded.paletteSprites[(int)UiPanelPalette.Navy]=c.Sprite("paint.navy");
                rounded.pixelsPerUnitMultiplier=n=="StatsPanel"?1.2f:n=="PurchasePanel"||n=="DerivedStats"?2f:2.4f;
                rounded.SetPalette(palette);rounded.radius=n=="Badge"?100:n=="StatsPanel"?38:n=="BottomNavigation"?0:20;
                if(palette!=UiPanelPalette.Custom)im.color=Color.white;
            }
            return r;
        }
        static Button Button(string n,Transform p,float x0,float y0,float x1,float y1,Color color)
        {var r=Panel(n,p,x0,y0,x1,y1,color);var im=r.GetComponent<Image>();im.raycastTarget=true;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=im;var cols=b.colors;cols.disabledColor=new Color(.6f,.6f,.6f,.65f);b.colors=cols;return b;}
        static TMP_Text Label(string n,Transform p,string key,float x0,float y0,float x1,float y1,float size,Color color,TextAlignmentOptions align=TextAlignmentOptions.Center)
        {var r=Node(n,p,x0,y0,x1,y1);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=(n=="Name"||n=="Multiplier"||n=="Battles")&&c.bodyFont!=null?c.bodyFont:c.font;size*=n=="LocationText"?1.25f:1.5f;t.fontSize=size;t.color=color;t.alignment=align;t.text=c.Text(key);t.raycastTarget=false;t.enableAutoSizing=true;t.fontSizeMax=size;t.fontSizeMin=size*.70f;t.overflowMode=TextOverflowModes.Ellipsis;if(n=="LocationText")t.textWrappingMode=TextWrappingModes.NoWrap;var binding=r.gameObject.AddComponent<UiCatalogLabel>();binding.catalog=c;binding.key=key;return t;}
        static void Icon(string n,Transform p,string id,float x0,float y0,float x1,float y1)
        {var r=Node(n,p,x0,y0,x1,y1);var im=r.gameObject.AddComponent<Image>();im.sprite=c.Sprite(id);im.preserveAspect=true;im.raycastTarget=false;if(id=="exp" && c.Sprite("owner.exp")==null){var text=Label("ExpMonogram",r,"exp.symbol",.09f,.28f,.91f,.71f,12,Color.white);Outline(text);}}
        static Image Bar(string n,Transform p,float x0,float y0,float x1,float y1,Color color)
        {var r=Panel(n,p,x0,y0,x1,y1,new Color(.10f,.13f,.07f));var f=Panel("Fill",r,.02f,.16f,.98f,.84f,color).GetComponent<Image>();f.type=Image.Type.Filled;f.fillMethod=Image.FillMethod.Horizontal;return f;}
        static void Outline(TMP_Text t){t.outlineColor=Color.black;t.outlineWidth=.20f;}
        static void Add(string id,string text,Sprite sprite=null)
        {
            int index=entries.FindIndex(e=>e.id==id);
            var entry=new HeroScreenCatalog.Entry{id=id,text=text,sprite=sprite};
            if(index>=0){if(entry.sprite==null)entry.sprite=entries[index].sprite;entries[index]=entry;}else entries.Add(entry);
        }
        static void TextEntries()
        {
            Add("exp.symbol","EXP");Add("exp","EXP");Add("auto.title","Auto\nPush");Add("location-01","1. Green Fields");Add("hero","Hero",c.Sprite("hero"));Add("stage","Stage");Add("boss","Boss");Add("boss.normal","Normal");Add("boss.fortify","Fortify");Add("boss.exposed","Exposed");Add("boss.","Complete");Add("battles","Battles");Add("exp.multiplier","EXP Multiplier:");Add("settings","Settings");Add("powers","Powers");Add("power.symbol","ϟ");Add("auto.push","Auto Push");Add("on","ON");Add("off","OFF");Add("zero","0");Add("empty","");Add("new","NEW");Add("currency.pending","—");Add("target","▼");Add("recovering","Recovering");Add("derived","Derived Stats");
            Add("world","World");string[] tabs={"Hero","Equipment","Powers","Reset","Collection"};for(int i=0;i<5;i++)Add("tab."+i,tabs[i]);string[] stats={"STR","VIT","AGI","DEX"};for(int i=0;i<4;i++)Add("stat."+i,stats[i]);
            string[] hints={"Strength increases maximum damage and Block.","Vitality increases maximum HP and regeneration.","Agility increases attack speed and Evasion.","Dexterity increases minimum damage and Accuracy."};for(int i=0;i<4;i++)Add("stat.info."+i,hints[i]);
            string[] derived={"Min Damage","Max Damage","Max HP","Regen","Block","Accuracy","Evasion","Attack Speed"};for(int i=0;i<8;i++)Add("derived."+i,derived[i]);string[] derivedHints={"The lowest damage a hit can deal. Enemy Block can reduce this damage.","The highest damage a hit can deal. Enemy Block can reduce this damage.","The hero's maximum health.","Health the hero restores each second.","Reduces damage taken from enemy hits.","Helps your attacks hit enemies. Enemies with high Evasion are harder to hit.","Helps you dodge enemy attacks. High enemy Accuracy reduces your chance to dodge.","How many times the hero attacks each second."};for(int i=0;i<8;i++)Add("derived.info."+i,derivedHints[i]);Add("exp.info","EXP is spent on primary stats. The multiplier affects earned EXP, not World Progress.");Add("need","Need");Add("no.purchases","0 purchases");Add("mode.0","1");Add("mode.1","10");Add("mode.2","Max");Add("close","Close");Add("confirm","Confirm");Add("choose.power","Choose a Power");Add("choose.info","Select one Power, then confirm.");Add("error","Action unavailable: ");Add("next.phase","This panel will be connected in the next interface phase.");Add("world.info","World navigation will be connected in the next interface phase.");Add("settings.info","Interface preview • Gameplay continues while this window is open.");
            string[] names={"Giant's Might","Windstep","Precision Training","Iron Constitution","Stormbrand","Ghost Step","Flame Ward","Force Grip","Battle Insight","Trickster Form"};string[] descriptions={"Strength ×10.","Agility ×10.","Dexterity ×10.","Vitality ×10.","50% chance to ignore half of Block. 20% chance to stun for 1s; 1s cooldown.","20% chance to counterattack after being hit. Attack first.","Return 20% damage to the attacker. Ignore 20% Block.","Maximum damage ×10.","Accuracy ×5. EXP income ×5.","10% chance an attacker hits itself. Attack first."};for(int i=0;i<names.Length;i++){Add("P"+(i+1).ToString("000"),names[i]);Add("P"+(i+1).ToString("000")+".description",descriptions[i]);}
        }
        static void ImportArt()
        {
            var bg=(TextureImporter)AssetImporter.GetAtPath(Art+"GreenFields.png");bg.textureType=TextureImporterType.Sprite;bg.spritePixelsPerUnit=100;bg.mipmapEnabled=false;bg.SaveAndReimport();c.backdrop=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"GreenFields.png");
            var path=Art+"CharactersAndIcons.png";var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.maxTextureSize=2048;importer.textureCompression=TextureImporterCompression.Uncompressed;
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);float sx=texture.width/1280f,sy=texture.height/1280f;
            string[] ids={"hero","goblin","guard","archer","str","vit","agi","dex","exp","crystal","helmet","armor","map","reset","collection","settings"};var meta=new SpriteMetaData[16];
            for(int i=0;i<16;i++){int row=i/4,col=i%4;float x=col*320,y=0,w=320,h=320;
                if(row==0)
                {
                    // Packed actor silhouettes use integer pixels in the original 1254px atlas.
                    Rect[] actors={new Rect(4,881,356,309),new Rect(365,881,251,253),new Rect(621,881,303,295),new Rect(929,881,268,277)};
                    meta[i]=new SpriteMetaData{name=ids[i],rect=actors[col],pivot=new Vector2(.5f,.5f),alignment=(int)SpriteAlignment.Center};
                    continue;
                }
                else if(row==1){y=395;h=270;}else if(row==2){y=673;h=260;}else {y=956;h=273;}
                meta[i]=new SpriteMetaData{name=ids[i],rect=new Rect(x*sx,(1280-y-h)*sy,w*sx,h*sy),pivot=new Vector2(.5f,.5f),alignment=(int)SpriteAlignment.Center};}
#pragma warning disable 0618
            importer.spritesheet=meta;
#pragma warning restore 0618
            importer.SaveAndReimport();foreach(var sprite in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())Add(sprite.name,sprite.name,sprite);
            // Whole, tightly cropped primary artwork replaces the old atlas rects, which clipped the lower edges.
            foreach(var id in new[]{"str","vit","agi","dex"})
            {
                var icon=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"PrimaryIcons/"+id+".png");
                if(icon!=null){entries.RemoveAll(e=>e.id==id);Add(id,id,icon);}
            }
            ImportPanels();ImportPaintedArt();ImportHudSymbols();c.entries=entries.ToArray();
            Add("P001.strength","Strength",c.Sprite("str"));Add("P002.agility","Agility",c.Sprite("agi"));Add("P003.dexterity","Dexterity",c.Sprite("dex"));Add("P004.vitality","Vitality",c.Sprite("vit"));
            Add("P005.stun","Stun",AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/EffectIcons/effect_stun.png") ?? c.Sprite("P005.stun"));c.entries=entries.ToArray();
        }
        static void ImportPaintedArt()
        {
            string path=Art+"PaintedPanels.png";AssetDatabase.ImportAsset(path);
            var ti=(TextureImporter)AssetImporter.GetAtPath(path);ti.textureType=TextureImporterType.Sprite;ti.spriteImportMode=SpriteImportMode.Multiple;ti.alphaIsTransparency=true;ti.mipmapEnabled=false;ti.maxTextureSize=2048;ti.textureCompression=TextureImporterCompression.Uncompressed;ti.SaveAndReimport();
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);float sx=tex.width/1536f,sy=tex.height/1024f;
            var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(ti);provider.InitSpriteEditorDataProvider();
            string[] names={"paint.cream","paint.inset","paint.gold","paint.blue","paint.navy","paint.mode"};float[] xs={20,530,1038};var previous=provider.GetSpriteRects();var rects=new SpriteRect[6];
            for(int i=0;i<6;i++){var old=previous.FirstOrDefault(r=>r.name==names[i]);rects[i]=new SpriteRect{name=names[i],rect=new Rect((xs[i%3]+(i==1||i==5?24:0))*sx,((i<3?533:278)+(i==1||i==5?24:0))*sy,(i==1||i==5?432:480)*sx,(i==1||i==5?169:217)*sy),pivot=new Vector2(.5f,.5f),alignment=SpriteAlignment.Center,border=new Vector4(50*sx,36*sy,50*sx,36*sy),spriteID=old==null?GUID.Generate():old.spriteID};}
            provider.SetSpriteRects(rects);provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));provider.Apply();ti.SaveAndReimport();
            foreach(var sprite in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())Add(sprite.name,sprite.name,sprite);
            path=Art+"HeroPortrait.png";AssetDatabase.ImportAsset(path);ti=(TextureImporter)AssetImporter.GetAtPath(path);ti.textureType=TextureImporterType.Sprite;ti.spriteImportMode=SpriteImportMode.Single;ti.mipmapEnabled=false;ti.maxTextureSize=2048;ti.textureCompression=TextureImporterCompression.Uncompressed;ti.SaveAndReimport();Add("hero.portrait","Hero portrait",AssetDatabase.LoadAssetAtPath<Sprite>(path));
        }
        static void ImportHudSymbols()
        {
            string path=Art+"HudSymbols.png";AssetDatabase.ImportAsset(path);
            var ti=(TextureImporter)AssetImporter.GetAtPath(path);ti.textureType=TextureImporterType.Sprite;
            ti.spriteImportMode=SpriteImportMode.Multiple;ti.alphaIsTransparency=true;ti.mipmapEnabled=false;
            ti.textureCompression=TextureImporterCompression.Uncompressed;ti.maxTextureSize=2048;ti.isReadable=true;ti.SaveAndReimport();
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);var pixels=tex.GetPixels32();
            var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(ti);provider.InitSpriteEditorDataProvider();
            var previous=provider.GetSpriteRects();var rects=new SpriteRect[2];string[] names={"hud.lightning","hud.boss"};
            for(int i=0;i<2;i++)
            {
                int left=i*tex.width/2,right=(i+1)*tex.width/2,minX=right,minY=tex.height,maxX=left,maxY=0;
                for(int y=0;y<tex.height;y++)for(int x=left;x<right;x++)if(pixels[y*tex.width+x].a>32){minX=Mathf.Min(minX,x);maxX=Mathf.Max(maxX,x);minY=Mathf.Min(minY,y);maxY=Mathf.Max(maxY,y);}
                minX=Mathf.Max(left,minX-3);maxX=Mathf.Min(right-1,maxX+3);minY=Mathf.Max(0,minY-3);maxY=Mathf.Min(tex.height-1,maxY+3);
                var old=previous.FirstOrDefault(r=>r.name==names[i]);rects[i]=new SpriteRect{name=names[i],rect=new Rect(minX,minY,maxX-minX+1,maxY-minY+1),pivot=new Vector2(.5f,.5f),alignment=SpriteAlignment.Center,spriteID=old==null?GUID.Generate():old.spriteID};
            }
            provider.SetSpriteRects(rects);provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));provider.Apply();ti.SaveAndReimport();
            ti.isReadable=false;ti.SaveAndReimport();
            foreach(var sprite in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())Add(sprite.name,sprite.name,sprite);
        }
        static void ImportPanels()
        {
            string path=Art+"PanelAtlas.png";AssetDatabase.ImportAsset(path);
            var ti=(TextureImporter)AssetImporter.GetAtPath(path);ti.textureType=TextureImporterType.Sprite;ti.spriteImportMode=SpriteImportMode.Multiple;ti.maxTextureSize=4096;ti.alphaIsTransparency=true;ti.mipmapEnabled=false;ti.textureCompression=TextureImporterCompression.Uncompressed;ti.SaveAndReimport();
            var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(ti);provider.InitSpriteEditorDataProvider();
            string[] names={"skin.wood","skin.cream","skin.blue","skin.navy","skin.gold","skin.inset"};
            var previous=provider.GetSpriteRects();var rects=new SpriteRect[6];
            float[] xs={31,749,1469};float[] ys={724-331,724-623};
            for(int i=0;i<6;i++){var old=previous.FirstOrDefault(r=>r.name==names[i]);rects[i]=new SpriteRect{name=names[i],rect=new Rect(xs[i%3],ys[i/3],665,251),pivot=new Vector2(.5f,.5f),alignment=SpriteAlignment.Center,border=new Vector4(65,60,65,60),spriteID=old==null?GUID.Generate():old.spriteID};}
            provider.SetSpriteRects(rects);var ids=provider.GetDataProvider<ISpriteNameFileIdDataProvider>();ids.SetNameFileIdPairs(rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));provider.Apply();ti.SaveAndReimport();
            foreach(var sprite in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())Add(sprite.name,sprite.name,sprite);
        }
        static Sprite MakePanel(string name,bool raised)
        {
            string path=Art+name+".png";
            if(!File.Exists(path))
            {var tex=new Texture2D(64,64,TextureFormat.RGBA32,false);for(int y=0;y<64;y++)for(int x=0;x<64;x++){float dx=Mathf.Max(12-x,0,x-51),dy=Mathf.Max(12-y,0,y-51);float edge=Mathf.Sqrt(dx*dx+dy*dy);float alpha=Mathf.Clamp01(12-edge);float shade=(x<3||x>60||y<3||y>60||edge>9)?.38f:Mathf.Lerp(.82f,1,y/63f);if(raised&&y>55&&edge<8)shade=1;tex.SetPixel(x,y,new Color(shade,shade,shade,alpha));}tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);}
            AssetDatabase.ImportAsset(path);var ti=(TextureImporter)AssetImporter.GetAtPath(path);ti.textureType=TextureImporterType.Sprite;ti.alphaIsTransparency=true;ti.mipmapEnabled=false;ti.SaveAndReimport();
            var factory=new SpriteDataProviderFactories();factory.Init();var provider=factory.GetSpriteEditorDataProviderFromObject(ti);provider.InitSpriteEditorDataProvider();var rects=provider.GetSpriteRects();foreach(var r in rects)r.border=new Vector4(16,16,16,16);provider.SetSpriteRects(rects);provider.Apply();ti.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
