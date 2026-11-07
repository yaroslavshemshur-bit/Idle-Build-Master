using System;
using System.IO;
using System.Linq;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IBM.Editor.UI
{
    public static class CombatParticipantBuilder
    {
        const string Folder="Assets/Project/Resources/CombatParticipant/";
        static HeroScreenCatalog shared;
        static CombatParticipantArt artBounds;
        static void BuildArtBounds()
        {
            artBounds=AssetDatabase.LoadAssetAtPath<CombatParticipantArt>(Folder+"ArtBounds.asset");
            if(artBounds==null){artBounds=ScriptableObject.CreateInstance<CombatParticipantArt>();AssetDatabase.CreateAsset(artBounds,Folder+"ArtBounds.asset");}
            var world=AssetDatabase.LoadAssetAtPath<WorldScreenCatalog>("Assets/Project/Content/Authoring/Presentation/WorldScreenCatalog.asset");
            var sprites=shared.entries.Where(e=>new[]{"hero","hero.portrait"}.Contains(e.id)).Select(e=>e.sprite).Concat(world.art.Where(e=>e.id.StartsWith("portrait.")).Select(e=>e.sprite)).Where(s=>s!=null).Distinct();
            var entries=new System.Collections.Generic.List<CombatParticipantArt.Entry>();
            foreach(var sprite in sprites)
            {
                var texture=new Texture2D(2,2);ImageConversion.LoadImage(texture,File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite.texture)));
                var rect=sprite.rect;int x0=Mathf.CeilToInt(rect.xMin),y0=Mathf.CeilToInt(rect.yMin),x1=Mathf.FloorToInt(rect.xMax),y1=Mathf.FloorToInt(rect.yMax);
                int l=x1,b=y1,r=x0,t=y0;var pixels=texture.GetPixels32();
                for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++)if(pixels[y*texture.width+x].a>16){l=Mathf.Min(l,x);b=Mathf.Min(b,y);r=Mathf.Max(r,x+1);t=Mathf.Max(t,y+1);}
                if(r>l&&t>b)entries.Add(new CombatParticipantArt.Entry{sprite=sprite,bounds=new Rect((l-rect.x)/rect.width,(b-rect.y)/rect.height,(r-l)/rect.width,(t-b)/rect.height)});
                UnityEngine.Object.DestroyImmediate(texture);
            }
            artBounds.entries=entries.ToArray();EditorUtility.SetDirty(artBounds);AssetDatabase.SaveAssetIfDirty(artBounds);
        }
        static Color Cream=Hex("F4E4D1"),Gold=Hex("FFE0AA"),Purple=Hex("DCD5F7"),Border=Hex("E4CBB0");
        static Color Hex(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
        static RectTransform Node(string name,Transform parent)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.localScale=Vector3.one;return r;}
        static void Fill(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        static Image Art(string name,Transform parent,string skin,Color? tint=null)
        {var r=Node(name,parent);var image=r.gameObject.AddComponent<Image>();image.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(Folder+"Sprites/"+skin+".png");image.type=Image.Type.Sliced;image.color=tint??Color.white;image.raycastTarget=false;return image;}
        static LayoutElement Size(Component c,float height=-1,float width=-1)
        {var e=c.GetComponent<LayoutElement>()??c.gameObject.AddComponent<LayoutElement>();e.preferredHeight=height;e.preferredWidth=width;return e;}
        static TMP_Text Text(string name,Transform parent,float size=38,bool bold=false,string text="")
        {var t=Node(name,parent).gameObject.AddComponent<TextMeshProUGUI>();t.font=bold?shared.font:shared.bodyFont??shared.font;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;t.fontSize=size;t.color=shared.ink;t.text=text;t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.Normal;t.overflowMode=TextOverflowModes.Overflow;return t;}
        static VerticalLayoutGroup Vertical(RectTransform root,int padding=0,float gap=12)
        {var l=root.gameObject.AddComponent<VerticalLayoutGroup>();l.padding=new RectOffset(padding,padding,padding,padding);l.spacing=gap;l.childControlWidth=true;l.childControlHeight=true;l.childForceExpandWidth=true;l.childForceExpandHeight=false;return l;}
        static HorizontalLayoutGroup Horizontal(RectTransform root,int padding=0,float gap=12)
        {var l=root.gameObject.AddComponent<HorizontalLayoutGroup>();l.padding=new RectOffset(padding,padding,padding,padding);l.spacing=gap;l.childControlWidth=true;l.childControlHeight=true;l.childForceExpandWidth=false;l.childForceExpandHeight=false;l.childAlignment=TextAnchor.MiddleLeft;return l;}
        static RectTransform Card(string name,Transform parent,Color color,int padding=20)
        {var r=Art(name,parent,"card_surface",color).rectTransform;Vertical(r,padding);return r;}
        static Image ContentIcon(string name,Transform parent,Sprite sprite,float size)
        {var r=Node(name,parent);Image i;if(name=="Portrait"){var portrait=r.gameObject.AddComponent<CombatParticipantImage>();portrait.art=artBounds;i=portrait;}else i=r.gameObject.AddComponent<Image>();i.sprite=sprite;i.preserveAspect=true;i.raycastTarget=false;Size(i,size,size);return i;}
        static Button Button(string name,Transform parent,string skin)
        {var im=Art(name,parent,skin);im.raycastTarget=true;var b=im.gameObject.AddComponent<Button>();b.targetGraphic=im;return b;}
        static T Save<T>(T component,string name) where T:Component
        {var asset=PrefabUtility.SaveAsPrefabAsset(component.gameObject,Folder+name+".prefab");UnityEngine.Object.DestroyImmediate(component.gameObject);return asset.GetComponent<T>();}
        static T Instance<T>(T prefab,Transform parent)where T:Component=>((GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject,parent)).GetComponent<T>();
        static CombatParticipantRow BuildRow(bool effect)
        {
            var bg=Art(effect?"EffectRow":"StatRow",null,effect?"card_surface":"pixel_white");if(!effect)bg.type=Image.Type.Simple;
            var row=bg.gameObject.AddComponent<CombatParticipantRow>();row.background=bg;row.size=Size(bg,90);Horizontal(bg.rectTransform,16,20);
            row.icon=ContentIcon("Icon",bg.transform,shared.Sprite("derived.icon.Sword"),effect?112:64);row.iconSize=row.icon.GetComponent<LayoutElement>();
            row.label=Text("Label",bg.transform,52,effect);row.value=Text("Value",bg.transform,48,true);row.value.alignment=TextAlignmentOptions.TopRight;
            row.labelSize=Size(row.label,-1,400);row.valueSize=Size(row.value,-1,300);
            row.labelSize.minWidth=0;row.valueSize.minWidth=0;
            if(effect){row.button=bg.gameObject.AddComponent<Button>();bg.raycastTarget=true;row.button.targetGraphic=bg;}
            return Save(row,effect?"EffectRow":"StatRow");
        }
        static CombatPhaseCard BuildPhase()
        {
            var root=Node("PhaseCard",null);Horizontal(root,0,28);var p=root.gameObject.AddComponent<CombatPhaseCard>();p.size=Size(root,190);
            var rail=Node("Rail",root);Vertical(rail,0,4);Size(rail,-1,104);
            p.disc=Art("Disc",rail,"phase_disc");p.disc.type=Image.Type.Simple;p.disc.preserveAspect=true;Size(p.disc,104,104);
            p.number=Text("Number",p.disc.transform,58,true);p.number.color=Color.white;p.number.alignment=TextAlignmentOptions.Center;Fill(p.number.rectTransform);
            p.arrow=Text("NextPhase",rail,46,true,"↓");p.arrow.alignment=TextAlignmentOptions.Center;
            var body=Card("DescriptionCard",root,Cream,18);Size(body).flexibleWidth=1;
            p.title=Text("Title",body,52,true);p.description=Text("Description",body,48);
            return Save(p,"PhaseCard");
        }
        static RectTransform Table(string name,Transform parent,CombatParticipantRow prefab,int count,out CombatParticipantRow[] rows)
        {
            var image=Art(name,parent,"rounded_mask");var root=image.rectTransform;image.raycastTarget=false;var mask=root.gameObject.AddComponent<Mask>();mask.showMaskGraphic=false;
            Vertical(root,0,0);rows=new CombatParticipantRow[count];for(int i=0;i<count;i++)rows[i]=Instance(prefab,root);
            var border=Art("Border",root,"rounded_frame",Border);Size(border).ignoreLayout=true;Fill(border.rectTransform);return root;
        }
        static Image Progress(string name,Transform parent,Color color)
        {
            var track=Art(name,parent,"progress_track");Size(track,64);
            var mask=Art("Mask",track.transform,"rounded_mask");Fill(mask.rectTransform);mask.rectTransform.offsetMin=new Vector2(6,6);mask.rectTransform.offsetMax=new Vector2(-6,-6);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            var fill=Art("Fill",mask.transform,"pixel_white",color);Fill(fill.rectTransform);fill.type=Image.Type.Filled;fill.fillMethod=Image.FillMethod.Horizontal;return fill;
        }
        [MenuItem("IBM/UI/Build R20 Combat Participant")]
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first.");
            // Generate assets in an owned temporary scene, without dirtying the owner's open scene.
            var previous=SceneManager.GetActiveScene();
            var temporary=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try {SceneManager.SetActiveScene(temporary);BuildInScene();}
            finally {SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(temporary,true);}
        }
        static void BuildInScene()
        {
            shared=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            BuildArtBounds();
            var row=BuildRow(false);var effect=BuildRow(true);var phase=BuildPhase();
            var root=Node("CombatParticipant",null);Fill(root);var v=root.gameObject.AddComponent<CombatParticipantView>();v.catalog=shared;v.rowPrefab=row;v.effectPrefab=effect;v.phasePrefab=phase;
            v.powers=AssetDatabase.LoadAssetAtPath<PowerPresentationCatalog>("Assets/Project/Content/Authoring/Presentation/PowerChoicePresentation.asset");
            v.card=Node("Card",root);v.card.anchorMin=new Vector2(.03f,.035f);v.card.anchorMax=new Vector2(.97f,.965f);v.card.offsetMin=v.card.offsetMax=Vector2.zero;v.card.gameObject.AddComponent<InformationPopupSurface>();
            v.header=Art("Header",v.card,"header_blue_flat").rectTransform;v.header.GetComponent<Image>().raycastTarget=true;
            var info=ContentIcon("Information",v.header,Resources.Load<Sprite>("InfoPopup/icon_info"),80);info.rectTransform.anchorMin=info.rectTransform.anchorMax=new Vector2(0,.5f);info.rectTransform.pivot=new Vector2(0,.5f);info.rectTransform.anchoredPosition=new Vector2(34,0);info.rectTransform.sizeDelta=new Vector2(80,80);
            v.title=Text("Title",v.header,76,true);v.title.color=Color.white;Fill(v.title.rectTransform);v.title.rectTransform.offsetMin=new Vector2(134,14);v.title.rectTransform.offsetMax=new Vector2(-140,-14);v.title.enableAutoSizing=true;v.title.fontSizeMin=60;v.title.fontSizeMax=76;v.title.alignment=TextAlignmentOptions.MidlineLeft;
            v.close=Button("Close",v.header,"pixel_white");v.close.GetComponent<Image>().sprite=Resources.Load<Sprite>("InfoPopup/button_close");var cr=(RectTransform)v.close.transform;cr.anchorMin=cr.anchorMax=new Vector2(1,.5f);cr.pivot=new Vector2(1,.5f);cr.anchoredPosition=new Vector2(-28,0);cr.sizeDelta=new Vector2(104,104);
            v.body=Art("Body",v.card,"panel_cream_flat").rectTransform;v.body.GetComponent<Image>().raycastTarget=true;
            v.viewport=Node("Viewport",v.body);var hit=v.viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;v.viewport.gameObject.AddComponent<RectMask2D>();
            v.content=Node("Content",v.viewport);v.content.anchorMin=new Vector2(0,1);v.content.anchorMax=Vector2.one;v.content.pivot=new Vector2(.5f,1);v.content.sizeDelta=Vector2.zero;
            Vertical(v.content,20,20);v.content.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            v.scroll=v.viewport.gameObject.AddComponent<ScrollRect>();v.scroll.viewport=v.viewport;v.scroll.content=v.content;v.scroll.horizontal=false;v.scroll.scrollSensitivity=50;v.scroll.movementType=ScrollRect.MovementType.Clamped;
            var track=Art("Scrollbar",v.body,"scroll_track",Hex("D3B998"));track.raycastTarget=true;var tr=track.rectTransform;tr.anchorMin=new Vector2(1,0);tr.anchorMax=Vector2.one;tr.pivot=new Vector2(1,.5f);tr.offsetMin=new Vector2(-26,190);tr.offsetMax=new Vector2(-10,-34);
            var slide=Node("SlidingArea",tr);Fill(slide);var thumb=Art("Thumb",slide,"scroll_thumb");thumb.raycastTarget=true;Fill(thumb.rectTransform);
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;bar.handleRect=thumb.rectTransform;bar.targetGraphic=thumb;v.scroll.verticalScrollbar=bar;v.scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
            v.okay=Button("Acknowledge",v.body,"button_gold_flat");var label=Text("Label",v.okay.transform,64,true);label.alignment=TextAlignmentOptions.Center;Fill(label.rectTransform);
            v.introduction=Node("Introduction",v.content);Horizontal(v.introduction,0,24);v.introSize=Size(v.introduction,360);
            v.portraitRect=Art("PortraitSocket",v.introduction,"card_surface",Hex("DFC5A4")).rectTransform;v.portraitSize=Size(v.portraitRect,360,380);
            v.portrait=ContentIcon("Portrait",v.portraitRect,null,100);Fill(v.portrait.rectTransform);v.portrait.rectTransform.offsetMin=new Vector2(12,12);v.portrait.rectTransform.offsetMax=new Vector2(-12,-12);
            v.identityRect=Node("Identity",v.introduction);Vertical(v.identityRect,0,16);Size(v.identityRect).flexibleWidth=1;
            v.nameLabel=Text("Name",v.identityRect,62,true);var badgeLine=Node("TypeBadgeLine",v.identityRect);Horizontal(badgeLine,0,0);var badge=Card("TypeBadge",badgeLine,Gold,12);Size(badge).preferredWidth=250;Size(badge).flexibleWidth=0;v.typeLabel=Text("Type",badge,52,true);v.typeLabel.alignment=TextAlignmentOptions.Center;
            var target=Node("Target",v.identityRect);Horizontal(target);v.targetIcon=ContentIcon("TargetIcon",target,shared.Sprite("combat.target"),68);v.targetLabel=Text("Label",target,48);Size(v.targetLabel).flexibleWidth=1;
            v.status=Text("Status",v.identityRect,38);
            var hp=Card("Health",v.content,Cream,16);var hpRow=Node("Labels",hp);Horizontal(hpRow);v.hpLabel=Text("Label",hpRow,52,true);Size(v.hpLabel).flexibleWidth=1;v.hpValue=Text("Value",hpRow,52,true);Size(v.hpValue).flexibleWidth=1;v.hpValue.alignment=TextAlignmentOptions.TopRight;v.hpFill=Progress("HealthBar",hp,Hex("36DE13"));
            v.primaryRoot=Node("PrimaryStats",v.content);Horizontal(v.primaryRoot,0,12);v.primaryRows=new CombatParticipantRow[4];
            for(int i=0;i<4;i++)
            {
                var card=Art("Primary_"+i,v.primaryRoot,"card_surface",Cream).rectTransform;Horizontal(card,12,12);var pr=card.gameObject.AddComponent<CombatParticipantRow>();pr.background=card.GetComponent<Image>();pr.size=Size(card,166);pr.size.flexibleWidth=1;pr.size.preferredWidth=0;
                pr.icon=ContentIcon("Icon",card,null,76);
                var texts=Node("Texts",card);Vertical(texts,0,2);Size(texts).flexibleWidth=1;Size(texts).minWidth=0;Size(texts).preferredWidth=0;
                pr.label=Text("Label",texts,38,true);Size(pr.label).minWidth=0;
                pr.value=Text("Value",texts,50,true);Size(pr.value).minWidth=0;v.primaryRows[i]=pr;
            }
            v.statsTitle=Text("StatsHeading",v.content,62,true);v.statsRoot=Table("StatsTable",v.content,row,7,out v.statRows);
            var strip=Art("PhaseStripCard",v.content,"card_surface",Purple).rectTransform;Horizontal(strip,18,20);ContentIcon("Shield",strip,shared.Sprite("derived.icon.Shield"),70);v.phaseStrip=Text("PhaseStrip",strip,50,true);Size(v.phaseStrip).flexibleWidth=1;
            v.comparisonTitle=Text("ComparisonHeading",v.content,62,true);v.comparisonRoot=Table("ComparisonTable",v.content,row,4,out v.comparisonRows);
            v.bossTitle=Text("BossHeading",v.content,62,true);v.bossRoot=Card("BossCurrent",v.content,Gold,22);
            var current=Node("Current",v.bossRoot);Horizontal(current,0,22);v.phaseIcon=ContentIcon("PhaseIcon",current,shared.Sprite("derived.icon.Shield"),150);
            var currentText=Node("Texts",current);Vertical(currentText,0,12);Size(currentText).flexibleWidth=1;
            v.currentPhase=Text("Phase",currentText,58,true);v.currentBlock=Text("Block",currentText,50);v.currentProgress=Text("ProgressText",currentText,48);
            v.breakFill=Progress("BreakProgress",currentText,Hex("06C9F5"));
            v.cycleTitle=Text("CycleHeading",v.content,62,true);v.cycleRoot=Node("Cycle",v.content);Vertical(v.cycleRoot,0,20);v.phases=new CombatPhaseCard[3];for(int i=0;i<3;i++)v.phases[i]=Instance(phase,v.cycleRoot);
            var hintCard=Art("HintCard",v.content,"card_surface",Purple).rectTransform;Horizontal(hintCard,24,24);ContentIcon("Information",hintCard,Resources.Load<Sprite>("InfoPopup/icon_info"),100);v.hint=Text("Hint",hintCard,48);Size(v.hint).flexibleWidth=1;
            v.featuresTitle=Text("FeaturesHeading",v.content,62,true);v.featuresText=Text("Features",Card("FeaturesCard",v.content,Cream,20),48);
            v.resistanceTitle=Text("ResistanceHeading",v.content,62,true);v.resistanceRoot=Node("Resistances",v.content);Vertical(v.resistanceRoot);v.resistance=Instance(effect,v.resistanceRoot);v.resistance.button.enabled=false;
            v.effectsTitle=Text("EffectsHeading",v.content,62,true);v.effectsRoot=Node("Effects",v.content);Vertical(v.effectsRoot);v.noEffects=Text("NoEffects",v.effectsRoot,48);
            Save(v,"Window");AssetDatabase.Refresh();
        }
    }
}
