using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace IBM.Editor.UI
{
    [InitializeOnLoad]
    public static class SkinWardrobePreview
    {
        const string Key = "IBM.SkinWardrobePreview.";
        const string SaveFolder = "IBM_TEST_SAVE_DIRECTORY";
        const string ContentPath = "Assets/Project/Resources/SkinWardrobePresentation.asset";
        static readonly string[] Names =
        {
            "01-HUD-1206x2622.png", "02-Veteran-1206x2622-EN.png", "03-Locked-Endless-1206x2622-EN.png",
            "04-Owned-Endless-1206x2622-EN.png", "05-Skins-1080x1920-RU.png",
            "06-Collection-Scrolled-1080x1920-RU.png", "07-Bonuses-Scrolled-1080x1920-RU.png"
        };
        static string Evidence => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../../Docs/Technical/SkinWardrobe"));
        static SkinWardrobeWindow window;
        static SkinWardrobeData fixture;
        static int step, frame;
        static double wait, deadline;
        static bool requested;

        static SkinWardrobePreview() => EditorApplication.playModeStateChanged += StateChanged;

        [MenuItem("IBM/UI/Skins/Preview")]
        static void Preview() => Start(false);

        [MenuItem("IBM/UI/Skins/Capture")]
        public static void Capture() => Start(true);

        [MenuItem("IBM/UI/Skins/Preview States/Default hero")]
        static void OnlyDefault() { if (PreviewReady()) Show(Fixture(0)); }

        [MenuItem("IBM/UI/Skins/Preview States/Veteran equipped")]
        static void Veteran() { if (PreviewReady()) Show(Fixture(1)); }

        [MenuItem("IBM/UI/Skins/Preview States/Locked Endless Conqueror")]
        static void Locked() { if (PreviewReady()) Show(Fixture(1), "skin.astral_champion"); }

        [MenuItem("IBM/UI/Skins/Preview States/Owned Endless Conqueror")]
        static void Owned() { if (PreviewReady()) Show(Fixture(2), "skin.astral_champion"); }

        [MenuItem("IBM/UI/Skins/Preview States/More skins and bonuses")]
        static void Extended() { if (PreviewReady()) Show(Fixture(3)); }

        static bool PreviewReady() => EditorApplication.isPlaying && SessionState.GetBool(Key+"active", false);

        static void Start(bool capture)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SkinWardrobeBuilder.Build();
            SessionState.SetString(Key+"oldFolder", Environment.GetEnvironmentVariable(SaveFolder) ?? "");
            SessionState.SetString(Key+"oldScene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetBool(Key+"active",true);
            SessionState.SetBool(Key+"capture",capture);
            string profile=Path.Combine(Path.GetTempPath(),"IBM-Skins-Preview-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profile);
            Environment.SetEnvironmentVariable(SaveFolder,profile);
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/HeroScreen.unity");
            try { EditorApplication.EnterPlaymode(); }
            catch { Restore(); throw; }
        }

        static void StateChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Key+"active",false)) return;
            if(state==PlayModeStateChange.EnteredEditMode) Restore();
            if(state!=PlayModeStateChange.EnteredPlayMode)return;
            step=0;requested=false;
            WaitForFrame();
            EditorApplication.update+=Advance;
        }

        static void Restore()
        {
            EditorApplication.update-=Advance;
            string dir=SessionState.GetString(Key+"oldFolder","");
            Environment.SetEnvironmentVariable(SaveFolder,dir.Length==0?null:dir);
            string scene=SessionState.GetString(Key+"oldScene","");
            EditorSceneManager.playModeStartScene=scene.Length==0?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(scene);
            SessionState.SetBool(Key+"active",false);
        }

        static void WaitForFrame()
        {
            frame=Time.frameCount;
            wait=EditorApplication.timeSinceStartup+.6;
            EditorApplication.QueuePlayerLoopUpdate();
        }

        static void Advance()
        {
            if (Time.frameCount<frame+3 || EditorApplication.timeSinceStartup<wait)return;
            try
            {
                if(!SessionState.GetBool(Key+"capture",false))
                {
                    SeasonEventPreview.SetGameViewSize(1206,2622);
                    Veteran();
                    EditorApplication.update-=Advance;
                    return;
                }
                if(step>=Names.Length)
                {
                    SeasonEventPreview.SetGameViewSize(1206,2622);
                    GameLocalization.SetPreviewLanguage("en");
                    Locked();
                    EditorApplication.update-=Advance;
                    Debug.Log("Skin wardrobe visual fixtures captured.");
                    return;
                }
                if(!requested)
                {
                    SetupShot();
                    string pending = Path.Combine(Evidence, "pending-" + Names[step]);
                    if (File.Exists(pending)) File.Delete(pending);
                    requested=true;
                    deadline=EditorApplication.timeSinceStartup+16;
                    WaitForFrame();
                    return;
                }
                string target=Path.Combine(Evidence,Names[step]);
                string candidate=Path.Combine(Evidence,"pending-"+Names[step]);
                var expected=step<=3?new Vector2Int(1206,2622):new Vector2Int(1080,1920);
                if(File.Exists(candidate) && GoodImage(candidate,expected))
                {
                    File.Copy(candidate,target,true);
                    File.Delete(candidate);
                    step++;
                    requested=false;
                }
                else if(EditorApplication.timeSinceStartup>=deadline)
                    throw new InvalidOperationException("Game View did not render "+Names[step]);
                else if(Screen.width==expected.x && Screen.height==expected.y)
                {
                    if(File.Exists(candidate))File.Delete(candidate);
                    ScreenCapture.CaptureScreenshot(candidate);
                }
                WaitForFrame();
            }
            catch(Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.update-=Advance;
            }
        }

        static bool GoodImage(string path,Vector2Int expected)
        {
            var texture=new Texture2D(2,2);
            try
            {
                return ImageConversion.LoadImage(texture,File.ReadAllBytes(path)) &&
                    texture.width==expected.x && texture.height==expected.y &&
                    (texture.GetPixel(texture.width/2,texture.height/2).maxColorComponent>.08f ||
                     texture.GetPixel(texture.width/4,texture.height/3).maxColorComponent>.08f);
            }
            catch(IOException){return false;}
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }

        static void SetupShot()
        {
            Directory.CreateDirectory(Evidence);
            string target=Path.Combine(Evidence,Names[step]);
            if(File.Exists(target))File.Delete(target);
            switch(step)
            {
                case 0: SeasonEventPreview.SetGameViewSize(1206,2622);GameLocalization.SetPreviewLanguage("en");break;
                case 1: Veteran(); RequireAction(visible: true, interactable: false); break;
                case 2:
                    Locked();
                    RequireAction(visible: false, interactable: false);
                    if (window.totalsScroll.horizontal)
                        throw new InvalidOperationException("Three bonus tiles must fit without scrolling.");
                    break;
                case 3: Owned(); RequireAction(visible: true, interactable: true); break;
                case 4:
                    SeasonEventPreview.SetGameViewSize(1080,1920);GameLocalization.SetPreviewLanguage("ru");Owned();
                    break;
                case 5:
                    Extended();Canvas.ForceUpdateCanvases();
                    window.collection.verticalNormalizedPosition=0;
                    if (window.collection.content.rect.height<=window.collection.viewport.rect.height)
                        throw new InvalidOperationException("Expected an overflowing skin grid.");
                    break;
                case 6:
                    SwipeBonusList();
                    break;
            }
        }

        static void SwipeBonusList()
        {
            var scroll = window.totalsScroll;
            if (!scroll.horizontal || scroll.vertical || scroll.content.rect.width <= scroll.viewport.rect.width)
                throw new InvalidOperationException("Expected a horizontally scrolling bonus list.");

            scroll.horizontalNormalizedPosition = 0;
            var start = scroll.viewport.TransformPoint(scroll.viewport.rect.center);
            var end = scroll.viewport.TransformPoint(scroll.viewport.rect.center - Vector2.right * scroll.viewport.rect.width);
            var drag = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, start)
            };
            scroll.OnBeginDrag(drag);
            drag.position = RectTransformUtility.WorldToScreenPoint(null, end);
            scroll.OnDrag(drag);
            scroll.OnEndDrag(drag);
            if (scroll.horizontalNormalizedPosition < .9f)
                throw new InvalidOperationException("Swipe did not reveal the additional bonus tiles.");
            scroll.StopMovement();
            scroll.horizontalNormalizedPosition = 1;
        }

        static void RequireAction(bool visible, bool interactable)
        {
            if (window.equipButton.gameObject.activeSelf != visible || (visible && window.equipButton.interactable != interactable))
                throw new InvalidOperationException("Unexpected Equip state.");
        }

        static void Show(SkinWardrobeData data,string selected=null)
        {
            if(!window)
            {
                var safe=UnityEngine.Object.FindFirstObjectByType<SafeAreaRoot>();
                var presentation=AssetDatabase.LoadAssetAtPath<SkinWardrobePresentation>(ContentPath);
                window=UnityEngine.Object.Instantiate(presentation.window,safe.transform);
            }
            window.transform.SetAsLastSibling();
            fixture=data;
            window.Open(fixture,View,Equip);
            if(selected!=null)window.Select(new ContentId(selected));
        }

        static void View(ContentId id)
        {
            fixture=new SkinWardrobeData(fixture.Skins.Select(s=>s.Id==id
                ?new WardrobeSkin(s.Id,s.Owned,false,s.UnlockKey,s.Bonuses):s).ToArray(),fixture.Equipped,fixture.Totals);
            window.Refresh(fixture);
        }

        static void Equip(ContentId id)
        {
            if(!fixture.Skins.Any(s=>s.Id==id&&s.Owned))return;
            fixture=new SkinWardrobeData(fixture.Skins,id,fixture.Totals);
            window.Refresh(fixture);
        }

        static SkinWardrobeData Fixture(int state)
        {
            var list=new List<WardrobeSkin>{SkinWardrobeData.DefaultHero};
            var catalog=new []{("skin.battle_veteran","bossFour"),("skin.royal_champion","campaignFinal"),
                ("skin.astral_champion","endless500"),("skin.snowman","seasonReward"),("skin.christmas_defender","seasonReward")};
            for(int i=0;i<catalog.Length;i++)
            {
                var (id,condition)=catalog[i];
                bool owned=state>0&&(i==0||i==3||state>=2&&i==2||state==3);
                var bonus=i switch {0=>Bonus(4,2,2),2=>Bonus(4,3,2),3=>Bonus(1,1,1),_=>Bonus(2,2,1)};
                list.Add(new WardrobeSkin(new ContentId(id),owned,owned&&(i==3||state==3&&i==4),condition,bonus));
            }
            var snowman = list[4];
            list.RemoveAt(4);
            list.Insert(2, snowman);
            if(state==3)
                for(int i=1;i<=12;i++)list.Add(new WardrobeSkin(new ContentId("preview.skin."+i),false,false,"unannounced",Bonus(2,1,1)));
            var totals=state==0?new Dictionary<CombatStat,GameNumber>():Bonus(8,5,4);
            if(state==3)
            {
                totals.Add(CombatStat.Agility,GameNumber.Create(6,-2));
                totals.Add(CombatStat.Block,GameNumber.Create(3,-2));
                totals.Add(CombatStat.Accuracy,GameNumber.Create(5,-2));
            }
            return new SkinWardrobeData(list,state==0?default:new ContentId("skin.battle_veteran"),totals);
        }

        static Dictionary<CombatStat,GameNumber> Bonus(int damage,int hp,int exp) => new()
        {
            [CombatStat.MinDamage]=GameNumber.Create(damage,-2),
            [CombatStat.MaxDamage]=GameNumber.Create(damage,-2),
            [CombatStat.MaxHp]=GameNumber.Create(hp,-2),
            [CombatStat.ExperienceMultiplier]=GameNumber.Create(exp,-2)
        };
    }
}
