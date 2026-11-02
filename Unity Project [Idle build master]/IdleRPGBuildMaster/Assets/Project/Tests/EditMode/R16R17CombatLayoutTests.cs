using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using System.Linq;
namespace IBM.Tests.EditMode
{
    public sealed class R16R17CombatLayoutTests
    {
        [TestCase(1206,2622,180,102)]
        [TestCase(1080,1920,72,48)]
        [TestCase(1206,2622,0,0)]
        [TestCase(1080,1920,144,96)]
        public void FeetStayOnRevision04GroundAndAbovePanel(int w,int h,int top,int bottom)
        {
            var safe=new Rect(0,bottom,w,h-top-bottom);float panel=safe.y+safe.height*.525f;
            var cover=CombatComposition.Cover(new Rect(0,0,w,h),panel,1);
            var hero=CombatComposition.Foot(safe,-1,false,out float heroHeight);
            var upper=CombatComposition.Foot(safe,3,false,out _);var lower=CombatComposition.Foot(safe,0,false,out _);
            Assert.That(hero.y,Is.EqualTo((upper.y+lower.y)/2).Within(.01));Assert.That(heroHeight,Is.GreaterThan(0));
            for(int i=-1;i<6;i++)
            {var p=CombatComposition.Foot(safe,i,false,out _);Assert.That(p.y,Is.GreaterThan(panel));Assert.That(p.y+6*w/1206f,Is.LessThanOrEqualTo(cover.yMax-.61f*cover.height));}
            var boss=CombatComposition.Foot(safe,0,true,out float bossHeight);Assert.That(boss.y,Is.EqualTo(hero.y));Assert.That(bossHeight,Is.EqualTo(safe.height*.16f).Within(.01));
            Assert.That(cover.yMin,Is.EqualTo(panel));Assert.That(cover.center.x,Is.EqualTo(w/2f));
        }
        [TestCase(1206,2340)][TestCase(1080,1800)][TestCase(1206,2622)][TestCase(1080,1680)]
        public void RowsClearAutoTabAndLowerHealthBarWithoutResizing(int width,int height)
        {
            var safe=new Rect(0,0,width,height);float s=width/1206f;
            var lower=CombatComposition.Foot(safe,0,false,out float size);
            var upper=CombatComposition.Foot(safe,3,false,out float upperSize);
            Assert.That(lower.y-(height*.525f+92*s),Is.EqualTo(12*s).Within(.01));
            Assert.That(upper.y-(lower.y+size+62*s),Is.EqualTo(12*s).Within(.01));
            float oldLower=.475f*height-10*s;
            float oldSize=Mathf.Min(.085f*height,(oldLower-.218f*height-16*s-116*s-8*width/360f)/2);
            Assert.That(size,Is.EqualTo(oldSize).Within(.01));Assert.That(upperSize,Is.EqualTo(size));
        }
        [TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)][TestCase(5)][TestCase(6)]
        public void FormationUsesWedgeForNewFightsAndColumnsForLegacy(int count)
        {
            var safe=new Rect(0,0,1206,2340);var hero=CombatComposition.Foot(safe,-1,false,out _,count);
            for(int i=0;i<count;i++)
            {
                var foot=CombatComposition.Foot(safe,i,false,out _,count);int column=count<=3?i:i/2;
                Assert.That(foot.x,Is.EqualTo((count<=3?(i==0?.63f:.81f):new[]{.45f,.66f,.86f}[column])*safe.width).Within(.01));
                if(count<=3){if(i==0)Assert.That(foot.y,Is.EqualTo(hero.y));else if(i==1)Assert.That(foot.y,Is.GreaterThan(hero.y));else Assert.That(foot.y,Is.LessThan(hero.y));}
                else if(i%2==0)Assert.That(foot.y,Is.LessThan(hero.y));else Assert.That(foot.y,Is.GreaterThan(hero.y));
                Assert.That(CombatComposition.UpperRow(i,count),Is.EqualTo(count<=3?i==1:i%2==1));
            }
        }
        [Test] public void DeathDoesNotCollapseTwoRowsAndNewEncounterSelectsOneRow()
        {
            var slots=new CombatSlots();var token=new object();slots.Begin("run",token,6);
            for(ulong i=1;i<=6;i++)Assert.That(slots.Get(i),Is.EqualTo((int)i-1));
            slots.Begin("run",token,2);Assert.That(slots.InitialEnemyCount,Is.EqualTo(6));Assert.That(slots.Get(6),Is.EqualTo(5));
            slots.Begin("run",new object(),2);Assert.That(slots.InitialEnemyCount,Is.EqualTo(2));Assert.That(slots.Get(6),Is.Zero);
        }
        [Test] public void SlotsSurviveRemovalAndResetForNewEncounter()
        {var slots=new CombatSlots();var token=new object();slots.Begin("run",token);Assert.That(slots.Get(10),Is.EqualTo(0));Assert.That(slots.Get(20),Is.EqualTo(1));slots.Begin("run",token);Assert.That(slots.Get(20),Is.EqualTo(1));Assert.That(slots.Get(30),Is.EqualTo(2));slots.Begin("run",new object());Assert.That(slots.Get(20),Is.EqualTo(0));slots.Begin("new run",token);Assert.That(slots.Get(30),Is.EqualTo(0));}
        [TestCase("Этап","location-03",2,"Этап 3-2")]
        [TestCase("Stage","location-01",6,"Stage 1-6")]
        public void StageUsesLocationAndStage(string prefix,string location,int stage,string expected)
        {Assert.That(CombatHeaderView.StageLabel(prefix,location,stage),Is.EqualTo(expected));}
        [Test] public void AuthoredHeaderUsesRequiredGroupsAndCurrentAutoState()
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            try
            {
                var view=root.GetComponentInChildren<HeroScreenView>(true);var header=view.combatHeader;Assert.That(header,Is.Not.Null);
                header.Refresh(10,3,true);var dots=header.dotsRoot.GetComponentsInChildren<Image>();Assert.That(dots.Length,Is.EqualTo(10));Assert.That(dots.Count(d=>d.sprite==header.complete),Is.EqualTo(3));Assert.That(header.autoIcon.sprite,Is.EqualTo(header.autoOn));
                header.Refresh(7,2,false);dots=header.dotsRoot.GetComponentsInChildren<Image>();Assert.That(dots.Length,Is.EqualTo(7));Assert.That(dots.Count(d=>d.sprite==header.complete),Is.EqualTo(2));Assert.That(header.autoIcon.sprite,Is.EqualTo(header.autoOff));
                header.Refresh(10,0,true);Assert.That(header.dotsRoot.GetComponentsInChildren<Image>().Length,Is.EqualTo(10));
                Assert.That(header.collections,Is.Not.Null);Assert.That(view.autoPush.gameObject.activeSelf,Is.True);
            }finally{Object.DestroyImmediate(root);}
        }
        [Test] public void CompactPrefabKeepsInspectAndBakedAlphaBounds()
        {
            var hud=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/ActorHud.prefab").GetComponent<ActorHudView>();
            Assert.That(hud.compactRoot.sizeDelta,Is.EqualTo(new Vector2(205,76)));Assert.That(hud.inspect,Is.Not.Null);Assert.That(hud.title.gameObject.activeSelf,Is.False);Assert.That(hud.hp.gameObject.activeSelf,Is.False);
            var cat=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");Assert.That(cat.actorBounds.Any(b=>b.sprite==cat.Sprite("hero")),Is.True);Assert.That(cat.backdrop.name,Is.EqualTo("location_01_green_fields_2560"));
            var hero=cat.Sprite("hero");var bounds=cat.VisibleBounds(hero);Assert.That(bounds.width*hero.pixelsPerUnit,Is.EqualTo(354).Within(.01));Assert.That(bounds.height*hero.pixelsPerUnit,Is.EqualTo(307).Within(.01));
        }
    }
}
