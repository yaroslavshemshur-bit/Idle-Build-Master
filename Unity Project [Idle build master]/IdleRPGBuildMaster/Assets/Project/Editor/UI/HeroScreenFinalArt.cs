using System.Linq;
using IBM.Presentation.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Editor.UI {
public static partial class HeroScreenBuilder {
static void ImportOwnerArt(){
 string[] pairs={"owner.cream|Bottom_Back_Simple|30","owner.inset|Bottom_Back_Section|24","owner.header|Плашка_название_нижней_панели|24","owner.gold|Yellow_Button|18","owner.mode|Not_selected_amount_button|13","owner.selected|Selected amount button|15","owner.nav|Nav Button|20","owner.nav.selected|Nav Button Pressed|22","owner.nav.back|Nav_Bar_Back|0","owner.wallet|Currency_Holder|14","owner.gain|+1_holder|10","owner.portrait|Hero Holder|16","owner.effect|Effect_Holder|9","owner.hud|Hud_button|45","owner.auto|Auto on button|43","owner.red|Red_Notification|0","owner.new|New_Icon_Nav_bar|0","owner.stage|Stage_Back|24","owner.expback|EXP_Back|28","helmet|Helmet icon|0","armor|Armor_icon|0","map|Map_Icon_nav|0","reset|Arrows_icon|0","collection|Cards_Icon|0","settings|Settings Icon|0","hud.lightning|PowerIcon|0","owner.play|TriangleIcon|0","exp|Exp_icon|0","owner.exp|Exp_icon|0","crystal|Crystal_icon|0","combat.back|Combat_Bar_Back|10","combat.hp|Combat_HP_Fill|0","combat.ready|Combat_Readiness_Fill|0","combat.target|Combat_Target|0"};
 foreach(var pair in pairs){var parts=pair.Split('|');Owner(parts[0],parts[1],float.Parse(parts[2]));}
 foreach(var key in new[]{"Chart","Sword","Heart","Regen","Shield","Accuracy","Evasion","AttackSpeed"})Owner("derived.icon."+key,"Derived_"+key,0);
 foreach(var key in new[]{"Sword","Heart","Shield","Fire","Boot"})Owner("effect."+key,"Effect_"+key,0);
 foreach(var mapping in new[]{"P001.strength|effect.Sword","P002.agility|effect.Boot","P004.vitality|effect.Heart"}){var pair=mapping.Split('|');var sprite=entries.First(e=>e.id==pair[1]).sprite;int index=entries.FindIndex(e=>e.id==pair[0]);if(index>=0){var e=entries[index];e.sprite=sprite;entries[index]=e;}}
 c.entries=entries.ToArray();
}
static void Owner(string id,string file,float border){
 string path=Art+"Owner/"+file+".png";AssetDatabase.ImportAsset(path);var ti=(TextureImporter)AssetImporter.GetAtPath(path);ti.textureType=TextureImporterType.Sprite;ti.spriteImportMode=SpriteImportMode.Single;ti.alphaIsTransparency=true;ti.mipmapEnabled=false;ti.textureCompression=TextureImporterCompression.Uncompressed;ti.spritePixelsPerUnit=100;ti.spriteBorder=Vector4.one*border;ti.SaveAndReimport();entries.RemoveAll(e=>e.id==id);Add(id,id,AssetDatabase.LoadAssetAtPath<Sprite>(path));
}
static TMP_FontAsset FinalFont(string name){
 string path=Art+"Fonts/"+name;AssetDatabase.ImportAsset(path+".ttf");var asset=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path+".asset");if(asset!=null)return asset;
 asset=TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(path+".ttf"),48,7,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,1024,1024,AtlasPopulationMode.Dynamic,true);AssetDatabase.CreateAsset(asset,path+".asset");foreach(var tex in asset.atlasTextures)AssetDatabase.AddObjectToAsset(tex,asset);AssetDatabase.AddObjectToAsset(asset.material,asset);return asset;
}
static void Skin(Transform t,string id,float scale=.72f){
 var image=t.GetComponent<Image>();if(image==null)return;if(image is UiRoundedPanel p){p.paletteSprites=new Sprite[10];p.paletteSprites[(int)p.palette]=c.Sprite(id);p.SetPalette(p.palette);}image.sprite=c.Sprite(id);image.color=Color.white;image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=scale;
}
static void ReplaceGlyph(Transform t,string id){
 if(t==null)return;var old=t.GetComponent<UiGlyphGraphic>();if(old!=null)UnityEngine.Object.DestroyImmediate(old);var image=t.GetComponent<Image>();if(image==null)image=t.gameObject.AddComponent<Image>();image.sprite=c.Sprite(id);image.color=Color.white;image.preserveAspect=true;image.raycastTarget=false;
}
static void ApplyOwnerSkin(HeroScreenView v){
 foreach(var path in new[]{"ExpWallet/ExpIcon","CrystalWallet/CrystalIcon"}){var r=v.panel.Find(path).GetComponent<RectTransform>();r.anchorMin=new Vector2(.035f,.10f);r.anchorMax=new Vector2(.29f,.90f);}
 var heroIcon=v.panel.Find("HeroHeader/HeroIcon").GetComponent<RectTransform>();heroIcon.anchorMin=new Vector2(.04f,.12f);heroIcon.anchorMax=new Vector2(.22f,.88f);

 Skin(v.panel,"owner.cream");Skin(v.panel.Find("HeroHeader"),"owner.header");Skin(v.panel.Find("ExpWallet"),"owner.wallet");Skin(v.panel.Find("CrystalWallet"),"owner.wallet");Skin(v.navigation,"owner.nav.back");
 var content=v.panel.Find("Viewport/Content");Skin(content.Find("PurchasePanel"),"owner.inset");Skin(content.Find("DerivedStats"),"owner.inset");var portrait=content.Find("PurchasePanel/PortraitFrame");Skin(portrait,"owner.portrait");UnityEngine.Object.DestroyImmediate(portrait.GetComponent<RectMask2D>());portrait.gameObject.AddComponent<Mask>().showMaskGraphic=true;var pic=portrait.Find("Portrait").GetComponent<RectTransform>();pic.anchorMin=new Vector2(.015f,.012f);pic.anchorMax=new Vector2(.985f,.988f);
 foreach(var row in v.purchases){Skin(row.transform,"owner.gold");Skin(row.transform.parent.Find("GainBackground"),"owner.gain");}
 for(int i=0;i<3;i++){var p=v.modes[i].GetComponent<UiRoundedPanel>();p.paletteSprites[(int)UiPanelPalette.Blue]=c.Sprite("owner.selected");p.paletteSprites[(int)UiPanelPalette.Inset]=c.Sprite("owner.mode");p.pixelsPerUnitMultiplier=.72f;p.SetPalette(i==0?UiPanelPalette.Blue:UiPanelPalette.Inset);}
 for(int i=0;i<5;i++)Skin(v.tabs[i].transform,i==0?"owner.nav.selected":"owner.nav");
 Skin(v.stageButton.transform,"owner.stage",1);Skin(v.expButton.transform,"owner.expback",1);Skin(v.settingsButton.transform,"owner.hud",2.2f);Skin(v.powersButton.transform,"owner.hud",2.2f);Skin(v.autoPushButton.transform,"owner.auto",2.2f);ReplaceGlyph(v.autoPushButton.transform.Find("Play"),"owner.play");Skin(v.powersButton.transform.Find("Badge"),"owner.red");
 v.autoPush.fontSizeMin=12;v.autoPushState.fontSizeMin=10;
 Skin(v.powerNew.transform,"owner.new");foreach(var t in v.powerNew.GetComponentsInChildren<TMP_Text>())t.gameObject.SetActive(false);
 for(int i=0;i<v.navigationBadges.Length;i++)if(v.navigationBadges[i]!=null){Skin(v.navigationBadges[i].transform,i==1?"owner.new":"owner.red");foreach(var t in v.navigationBadges[i].GetComponentsInChildren<TMP_Text>())t.gameObject.SetActive(false);}
 var header=v.derivedToggle.transform;ReplaceGlyph(header.Find("Chart"),"derived.icon.Chart");UnityEngine.Object.DestroyImmediate(v.derivedToggle);v.derivedToggle=null;header.name="DerivedHeader";
 string[] keys={"Sword","Sword","Heart","Regen","Shield","Accuracy","Evasion","AttackSpeed"};for(int i=0;i<8;i++)ReplaceGlyph(v.derivedContent.transform.GetChild(i).Find("StatIcon"),"derived.icon."+keys[i]);v.derivedContent.SetActive(true);
 RefineReferenceLayout(v);
}
static void Bounds(Transform t,float x0,float y0,float x1,float y1){var r=(RectTransform)t;r.anchorMin=new Vector2(x0,y0);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;}
static void FlatTint(Transform t,Color color){var p=t.GetComponent<UiRoundedPanel>();p.palette=UiPanelPalette.Custom;p.sprite=null;p.color=color;p.radius=0;p.SetAllDirty();}
static void RefineReferenceLayout(HeroScreenView v){
 Bounds(v.locationButton.transform.Find("Map"),.04f,.16f,.26f,.84f);
 Bounds(v.location.transform,.28f,.12f,.98f,.88f);
 Bounds(v.settingsButton.transform.Find("SettingsIcon"),.23f,.37f,.77f,.88f);
 Bounds(v.expButton.transform.Find("ExpStar"),.035f,.39f,.24f,.94f);
 Bounds(v.exp.transform,.29f,.40f,.98f,.94f);
 Bounds(v.multiplier.transform,.06f,.08f,.80f,.38f);
 Bounds(v.expButton.transform.Find("ExpInfo"),.81f,.12f,.88f,.34f);
 var inline=v.expButton.transform.Find("ExpInfo").gameObject.AddComponent<InlineTextIcon>();inline.label=v.multiplier;inline.gap=10;
 foreach(var dot in v.progressDots){dot.rectTransform.sizeDelta=new Vector2(33,33);}
 Bounds(v.stageTrack.transform.Find("TrackLine"),.02f,.38f,.98f,.62f);
 Bounds(v.powerNew.transform,.52f,-.11f,1.13f,.17f);
 v.powerNew.transform.SetAsLastSibling();
 v.autoPush.fontSizeMax=42;v.autoPushState.fontSizeMax=37;
 Bounds(v.autoPush.transform,.28f,.34f,.96f,.94f);
 Bounds(v.autoPushState.transform,.25f,.04f,.95f,.35f);
 for(int i=0;i<5;i++){
  Bounds(v.tabs[i].transform.Find("Icon"),.23f,.34f,.77f,.88f);
  Bounds(v.tabs[i].transform.Find("Label"),.025f,.10f,.975f,.32f);
  var tabLabel=v.tabs[i].transform.Find("Label").GetComponent<TMP_Text>();tabLabel.fontSizeMin=16;tabLabel.textWrappingMode=TextWrappingModes.NoWrap;
  v.tabs[i].GetComponent<Image>().pixelsPerUnitMultiplier=.60f;
 }
 for(int i=0;i<4;i++)FlatTint(v.purchases[i].transform.parent.Find("RowTint"),new Color(.46f,.34f,.24f,i%2==0?.13f:.035f));
 var derived=v.derivedContent.transform.parent;
 var divider=derived.Find("ColumnDivider");FlatTint(divider,new Color(.43f,.35f,.29f,.42f));Bounds(divider,.499f,.10f,.501f,.77f);divider.SetAsLastSibling();
 for(int i=0;i<8;i++){var line=v.derivedContent.transform.GetChild(i).Find("Divider");if(line!=null){FlatTint(line,new Color(.47f,.37f,.27f,.25f));Bounds(line,.14f,0,.98f,.022f);}}
 foreach(var label in v.panel.GetComponentsInChildren<TMP_Text>()){if(label.name=="HeroLabel"||label.name=="DerivedTitle"||label.name=="Name"||label.name=="Value"||label.name=="Label"||label.name=="Price"){label.fontSizeMax*=.88f;label.fontSizeMin*=.88f;}}
}
static void SavedOutline(TMP_Text text){
 string path=Art+"Fonts/"+text.font.name+"-Outline.mat";
 var material=AssetDatabase.LoadAssetAtPath<Material>(path);
 if(material==null){material=new Material(text.font.material);AssetDatabase.CreateAsset(material,path);}
 material.SetColor(ShaderUtilities.ID_FaceColor,Color.white);material.SetFloat(ShaderUtilities.ID_FaceDilate,.22f);material.SetColor(ShaderUtilities.ID_OutlineColor,Color.black);material.SetFloat(ShaderUtilities.ID_OutlineWidth,.15f);material.EnableKeyword("OUTLINE_ON");EditorUtility.SetDirty(material);text.fontSharedMaterial=material;text.UpdateMeshPadding();
}
static void ApplyActorSkin(ActorHudView hud){
 hud.hp.fontSizeMin=18;hud.hp.fontSizeMax=36;hud.hp.textWrappingMode=TextWrappingModes.NoWrap;
 SavedOutline(hud.title);SavedOutline(hud.hp);
 Skin(hud.health.transform.parent,"combat.back");Skin(hud.readiness.transform.parent,"combat.back");hud.health.sprite=c.Sprite("combat.hp");hud.health.color=Color.white;hud.readiness.sprite=c.Sprite("combat.ready");hud.readiness.color=Color.white;
 var target=hud.target.transform;foreach(var b in target.GetComponents<UiCatalogLabel>())UnityEngine.Object.DestroyImmediate(b);UnityEngine.Object.DestroyImmediate(target.GetComponent<TMP_Text>());ReplaceGlyph(target,"combat.target");foreach(var icon in hud.effectIcons)Skin(icon.transform.parent,"owner.effect");
}
}}
