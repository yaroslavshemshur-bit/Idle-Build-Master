using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace IBM.Tests.EditMode
{
    public sealed class CombatParticipantTests
    {
        ContentCatalog content;BalanceCatalog balance;VersionStamp versions;
        GameObject root;HeroScreenPresenter hero;string language;
        [SetUp] public void Setup()
        {
            language=GameLocalization.Language;
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            var authored=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            content=authored.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,authored.contentVersion);
        }
        [TearDown] public void Cleanup(){if(root!=null)UnityEngine.Object.DestroyImmediate(root);GameLocalization.SetLanguage(language);}
        static void Set(object obj,string prop,object value)=>obj.GetType().GetProperty(prop).SetValue(obj,value);
        static void AssertPortraitCropMatchesVisiblePixels(CombatParticipantImage portrait)
        {
            var sprite=portrait.sprite;Assert.That(sprite,Is.Not.Null);
            var crop=portrait.art.Bounds(sprite);
            var texture=new Texture2D(2,2);
            try
            {
                ImageConversion.LoadImage(texture,File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite.texture)));
                var rect=sprite.rect;var pixels=texture.GetPixels32();
                int x0=Mathf.CeilToInt(rect.xMin),y0=Mathf.CeilToInt(rect.yMin);
                int x1=Mathf.FloorToInt(rect.xMax),y1=Mathf.FloorToInt(rect.yMax);
                int left=x1,bottom=y1,right=x0,top=y0;
                for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++)if(pixels[y*texture.width+x].a>16)
                {left=Mathf.Min(left,x);bottom=Mathf.Min(bottom,y);right=Mathf.Max(right,x+1);top=Mathf.Max(top,y+1);}
                Assert.That(right,Is.GreaterThan(left),"Portrait has no visible pixels.");
                Assert.That(top,Is.GreaterThan(bottom),"Portrait has no visible pixels.");
                Assert.That(crop.x*rect.width+rect.x,Is.EqualTo(left).Within(.01f));
                Assert.That(crop.y*rect.height+rect.y,Is.EqualTo(bottom).Within(.01f));
                Assert.That(crop.width*rect.width,Is.EqualTo(right-left).Within(.01f));
                Assert.That(crop.height*rect.height,Is.EqualTo(top-bottom).Within(.01f));
            }
            finally{UnityEngine.Object.DestroyImmediate(texture);}
        }
        GameState State(bool boss=true,bool powers=false,string stageId=null)
        {
            var stage=stageId!=null?new ContentId(stageId):boss?content.Stages.Values.First(s=>s.IsBossStage).Id:content.StartingStageId;
            var run=new RunState("r20-run",stage);if(powers)foreach(var p in content.Powers.Values.Where(p=>p.EffectIds.Any(id=>content.Effects[id].Operation==EffectOperation.IgnoreBlock)))run.OwnedPowers.Add(p.Id);
            var account=new AccountState("r20-account");account.DiscoveredStages.Add(stage);
            var state=new GameState(account,run,new CombatState(),versions,SessionRandomState.Create(19),new OfflineAccountingState());
            var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            return new GameState(account,run,combat,versions,state.Random,state.Offline);
        }
        HeroScreenData Read(GameState state)=>new GameSession(state,content).ReadHeroScreen(balance,1);
        byte[] Encode(GameSession session)=>new UnityJsonSaveCodec().Encode(session.CaptureAtSafePoint(),content);
        void View(HeroScreenData data,int width=1206,int height=2622,bool inset=false)
        {
            root=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            root.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;root.transform.localScale=Vector3.one;
            ((RectTransform)root.transform).sizeDelta=new Vector2(1206,height*1206f/width);
            hero=root.GetComponentInChildren<HeroScreenPresenter>(true);hero.combatFeedback=null;hero.settingsRuntime=null;
            typeof(HeroScreenPresenter).GetMethod("Awake",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hero,null);
            if(inset)LowerWindowLayout.Bounds((RectTransform)hero.view.transform.parent,.02f,.04f,.98f,.96f);
            Model(data);Canvas.ForceUpdateCanvases();
        }
        void Model(HeroScreenData data)=>typeof(HeroScreenPresenter).GetField("model",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(hero,data);
        InformationPopup Popup=>hero.view.dialog.GetComponent<InformationPopup>();
        [TestCase("str")][TestCase("vit")][TestCase("agi")][TestCase("dex")]
        public void PrimarySourceIconsAreTightAndHeroUsesThemWithoutUvAdjustment(string id)
        {
            var catalog=AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            var sprite=catalog.Sprite(id);string path=AssetDatabase.GetAssetPath(sprite);
            Assert.That(path,Does.Contain("/PrimaryIcons/"));
            var texture=new Texture2D(2,2);
            try
            {
                ImageConversion.LoadImage(texture,System.IO.File.ReadAllBytes(path));var pixels=texture.GetPixels32();
                Assert.That(Enumerable.Range(0,texture.width).Any(x=>pixels[x].a>0),Is.True,"empty bottom source row");
                Assert.That(Enumerable.Range(0,texture.width).Any(x=>pixels[(texture.height-1)*texture.width+x].a>0),Is.True,"empty top source row");
                Assert.That(Enumerable.Range(0,texture.height).Any(y=>pixels[y*texture.width].a>0),Is.True,"empty left source column");
                Assert.That(Enumerable.Range(0,texture.height).Any(y=>pixels[y*texture.width+texture.width-1].a>0),Is.True,"empty right source column");
                Assert.That(sprite.rect.size,Is.EqualTo(new Vector2(texture.width,texture.height)));
            }
            finally {UnityEngine.Object.DestroyImmediate(texture);}
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab");
            var icons=prefab.GetComponentsInChildren<Image>(true).Where(i=>i.sprite==sprite).ToArray();
            Assert.That(icons,Is.Not.Empty,"Hero must reference the prepared source");
            Assert.That(icons.All(i=>i.GetType()==typeof(Image)&&i.preserveAspect),Is.True);
        }
        [TestCase(false)][TestCase(true)] public void ProjectionMatchesCombatProvidersAndDoesNotChangeSave(bool boss)
        {
            var state=State(boss,true);var session=new GameSession(state,content);var before=Encode(session);var model=session.ReadHeroScreen(balance,1);
            var provider=new CatalogCombatStatsProvider(state.Run,content,balance,new CatalogEnemyStatsProvider(content,balance),state.Account);
            var heroProvider=new CatalogHeroStatSnapshotProvider(content,balance);
            foreach(var a in model.Actors)
            {
                var original=state.Combat.Actors.Single(x=>x.InstanceId==a.Id);var expected=provider.Resolve(original,state.Combat);
                Assert.That(a.Participant.Stats.MinDamage,Is.EqualTo(expected.MinDamage));Assert.That(a.Participant.Stats.AttacksPerSecond,Is.EqualTo(expected.AttacksPerSecond));
                Assert.That(a.Participant.Stats.MaxHp,Is.EqualTo(a.MaxHp));
                if(a.Hero)Assert.That(a.Participant.Primary.Value.Strength,Is.EqualTo(heroProvider.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength,state.Account)));
                else Assert.That(a.Participant.Primary.Value.Dexterity,Is.EqualTo(content.Enemies[original.DefinitionId].Primary.Value.Dexterity));
            }
            var target=model.Actors.First(a=>a.Target);var h=model.Actors.First(a=>a.Hero);
            Assert.That(target.Participant.Comparison.HeroHitChance,Is.EqualTo(CombatMath.HitChance(h.Participant.Stats,target.Participant.Stats,balance)));
            Assert.That(target.Participant.Comparison.EnemyHitChance,Is.EqualTo(CombatMath.HitChance(target.Participant.Stats,h.Participant.Stats,balance)));
            Assert.That(h.Participant.Comparison.OpponentId,Is.EqualTo(target.Id));
            Assert.That(Encode(session),Is.EqualTo(before));
        }
        [TestCase("location-01.stage-01", 1)]
        [TestCase("location-04.stage-01", 211)]
        [TestCase("location-08.stage-01", 491)]
        public void PopupScalesOnlyHeroBlockAndKeepsEnemyPiercing(string stageId, int level)
        {
            var state = State(stageId: stageId);
            state.Run.OwnedPowers.Add(new ContentId("P007"));
            var model = Read(state);
            var target = model.Actors.First(actor => actor.Target).Participant;
            var heroData = model.Actors.First(actor => actor.Hero).Participant;
            double heroBlock = heroData.Stats.Block.ToBoundedDouble();
            double enemyBlock = target.Stats.Block.ToBoundedDouble();
            double enemyAbsorption = Math.Min(0.95, enemyBlock / (enemyBlock + 100));
            Assert.That(target.Comparison.HeroBlockReduction,
                Is.EqualTo(Math.Min(0.95, heroBlock / (heroBlock + 400 + 42.5 * level))).Within(1e-10));
            Assert.That(target.Comparison.OrdinaryReduction, Is.EqualTo(enemyAbsorption).Within(1e-10));
            Assert.That(target.Comparison.EffectiveReduction, Is.EqualTo(enemyAbsorption * 0.95).Within(1e-10));
        }

        [Test]
        public void CombatUsesLevelForHeroButKeepsLegacyEnemyMitigation()
        {
            var state = State(stageId: "location-04.stage-01");
            var actors = new[] { state.Combat.Actors.First(actor => actor.IsHero), state.Combat.Actors.First(actor => !actor.IsHero) };
            var hp = GameNumber.FromInt64(1000000);
            foreach (var actor in actors) actor.Hp = actor.MaxHp = hp;
            var stats = new FixedBlockStats(hp);
            var targets = new NearestCombatTargetPolicy();
            var combat = CombatTimeline.StartOrdinaryAttacks(new CombatState(state.Combat.EncounterId, new SimTime(0), actors), stats, 0);
            var result = CombatTimeline.Advance(combat, state.Random, new SimTime(4000000), 100, stats,
                targets, balance, 0, 1, HeroDownedAttackClockPolicy.PauseRemaining,
                attackModifiers: new CatalogAttackModifierPolicy(content, state.Run));
            var outgoing = result.Attacks.First(attack => attack.AttackerId == actors[0].InstanceId && attack.Result.Hit);
            var incoming = result.Attacks.First(attack => attack.AttackerId == actors[1].InstanceId && attack.Result.Hit);
            Assert.That(outgoing.Result.Damage.ResolvedDamage.ToBoundedDouble(), Is.EqualTo(200).Within(1e-8));
            Assert.That(incoming.Result.Damage.ResolvedDamage.ToBoundedDouble(),
                Is.EqualTo(1000 * 9367.5 / (400 + 9367.5)).Within(1e-8));

            OverkillDamage.Apply(combat, GameNumber.FromInt64(1000), stats, targets, balance, 1, catalog: content);
            Assert.That(combat.Actors.First(actor => !actor.IsHero).Hp, Is.EqualTo(GameNumber.FromInt64(999800)));
        }

        private sealed class FixedBlockStats : ICombatStatsProvider
        {
            private readonly DerivedStats _stats;

            public FixedBlockStats(GameNumber hp)
            {
                var damage = GameNumber.FromInt64(1000);
                _stats = new DerivedStats(damage, damage, hp, GameNumber.FromInt64(400),
                    GameNumber.FromInt64(1000), GameNumber.One, GameNumber.Zero, 1);
            }

            public DerivedStats Resolve(ActorState actor) => _stats;
        }

        [Test] public void BossCycleNumbersAndTransitionsFollowAuthoredMechanics()
        {
            var state=State();var boss=state.Combat.Actors.First(a=>!a.IsHero);var c=content.BossCycles[content.Enemies[boss.DefinitionId].BehaviorId];
            var controller=new BossCycleController(c,boss.InstanceId,1);var raw=new CatalogEnemyStatsProvider(content,balance).Resolve(boss);
            foreach(var phase in new[]{c.NormalPhaseId,c.FortifyPhaseId,c.ExposedPhaseId})
            {
                state.Combat.Boss.PhaseId=phase;state.Combat.Boss.Counter=3;
                var data=Read(state).Actors.First(a=>!a.Hero).Participant;
                Assert.That(data.Stats.Block,Is.EqualTo(controller.EffectiveBlock(state.Combat,boss,raw.Block)));
                Assert.That(data.Boss.Cycle.FortifyBreakHits,Is.EqualTo(c.FortifyBreakHits));Assert.That(data.Boss.Hits,Is.EqualTo(3));
                Assert.That(data.Boss.RemainingSeconds.HasValue,Is.EqualTo(phase!=c.FortifyPhaseId));
            }
            state.Combat.Boss.PhaseId=c.FortifyPhaseId;state.Combat.Boss.Counter=c.FortifyBreakHits-1;
            var scheduler=SimulationScheduler.Restore(state.Combat.Time,state.Combat.NextScheduleSequence,state.Combat.PendingEvents);
            controller.OnSuccessfulDirectHeroHit(state.Combat,scheduler,boss.InstanceId);
            var after=Read(state).Actors.First(a=>!a.Hero).Participant.Boss;
            Assert.That(after.PhaseId,Is.EqualTo(c.ExposedPhaseId.Value));Assert.That(after.BlockMultiplier,Is.EqualTo(c.ExposedBlockMultiplier));
        }
        [Test] public void DownedHeroUsesRealRecoveryAndFrozenEnemyTimers()
        {
            var state=State();var boss=state.Combat.Actors.First(a=>!a.IsHero);var h=state.Combat.Actors.First(a=>a.IsHero);
            state.Combat.Effects.Add(new EffectInstanceState{InstanceId=1,DefinitionId=new ContentId("P005.stun"),OwnerActorId=boss.InstanceId,SourceActorId=h.InstanceId,CreatedAt=new SimTime(0),ExpiresAt=new SimTime(1000000),Stacks=1});
            h.Life=ActorLifeState.Downed;Set(state.Combat,"DownedStartedAt",new SimTime(500000));Set(state.Combat,"Time",new SimTime(4000000));
            var data=Read(state);var b=data.Actors.First(a=>!a.Hero);
            Assert.That(b.Effects[0].Seconds,Is.EqualTo(.5));Assert.That(b.Participant.Boss.Paused,Is.True);
            Assert.That(b.Participant.Boss.RemainingSeconds,Is.EqualTo(b.Participant.Boss.Cycle.NormalDuration.Microseconds/1000000d-.5));
            var raw=new CatalogHeroStatSnapshotProvider(content,balance).Resolve(state);
            Assert.That(data.Actors.First(a=>a.Hero).Participant.Stats.RegenPerSecond,Is.EqualTo(CombatMath.DeathRegenerationPerSecond(raw,balance).Multiply(ResetRules.DeathFactor(state.Account)).Add(GameNumber.FromInt64(100))));
        }
        [Test] public void ExpectedBlockBypassUsesActualPolicyOutcomesWithoutRng()
        {
            // Current authored powers contain no bypass; use a supported synthetic effect to verify this conditional path.
            var effect=new EffectDefinition(new ContentId("test.bypass"),EffectTrigger.OnAttack,EffectOperation.IgnoreBlock,GameNumber.Parse("5","-1"),.35,Array.Empty<ContentId>());
            var power=new PowerDefinition(new ContentId("test.power.bypass"),new[]{effect.Id});
            var previewCatalog=new ContentCatalog(content.Locations.Values,content.Stages.Values,content.Encounters.Values,content.Enemies.Values,
                content.Effects.Values.Concat(new[]{effect}),content.Powers.Values.Concat(new[]{power}),content.Items.Values,content.LootTables.Values,
                content.StartingStageId,balance,content.BossCycles.Values);
            var run=new RunState("preview",content.StartingStageId);run.OwnedPowers.Add(power.Id);
            var policy=new CatalogAttackModifierPolicy(previewCatalog,run);var h=new ActorState{IsHero=true};var e=new ActorState();var block=GameNumber.FromInt64(1000);
            var hit=policy.ModifyBlock(h,e,block,new FixedRandom(0));var miss=policy.ModifyBlock(h,e,block,new FixedRandom(.999999));
            double expected=effect.Probability*(1-CombatMath.ApplyBlock(GameNumber.One,hit,balance).ToBoundedDouble())+(1-effect.Probability)*(1-CombatMath.ApplyBlock(GameNumber.One,miss,balance).ToBoundedDouble());
            Assert.That(policy.PreviewReduction(block,balance),Is.EqualTo(expected).Within(1e-10));
        }
        sealed class FixedRandom:IRandomStream
        {readonly double value;public FixedRandom(double v){value=v;}public uint NextUInt32()=>0;public uint NextBounded(uint bound)=>0;public double NextUnitDouble()=>value;}
        [Test]
        public void NewAgilityCardsHaveDistinctPackedSpritesAndAllLocalizedFields()
        {
            var atlas = AssetDatabase.LoadAssetAtPath<UnityEngine.U2D.SpriteAtlas>("Assets/Project/Art/UI/Atlases/PowerIcons.spriteatlas");
            UnityEditor.U2D.SpriteAtlasUtility.PackAtlases(new[] { atlas }, EditorUserBuildSettings.activeBuildTarget);
            var powerChoice = AssetDatabase.LoadAssetAtPath<PowerPresentationCatalog>("Assets/Project/Content/Authoring/Presentation/PowerChoicePresentation.asset");
            var browser = AssetDatabase.LoadAssetAtPath<PowerPresentationCatalog>("Assets/Project/Content/Authoring/Presentation/PowersBrowserPresentation.asset");
            var sprites = new HashSet<Sprite>();
            foreach (var id in new[] { "N85", "N86", "N87" })
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Project/Art/UI/ContentExpansion/power_" + id + ".png");
                Assert.That(sprite, Is.Not.Null);
                Assert.That(sprites.Add(sprite), Is.True);
                Assert.That(atlas.CanBindTo(sprite), Is.True, id);
                foreach (var presentation in new[] { powerChoice, browser })
                {
                    var cardIcon = presentation.Find(id)?.icon;
                    Assert.That(cardIcon, Is.Not.Null, id);
                    Assert.That(AssetDatabase.GetAssetPath(cardIcon), Is.EqualTo(AssetDatabase.GetAssetPath(sprite)), id);
                    Assert.That(atlas.CanBindTo(cardIcon), Is.True, id);
                }
                foreach (var locale in GameLocalization.SupportedLanguages)
                {
                    GameLocalization.SetLanguage(locale);
                    foreach (var suffix in new[] { "", ".description", ".detail", ".unlock", ".agi.format" })
                        Assert.That(GameLocalization.Text(id + suffix, ""), Is.Not.Empty, locale + " " + id + suffix);
                }
            }
        }

        [UnityTest]
        public IEnumerator HeroBarrierRendersRightToLeftAndClearsInPlayMode()
        {
            yield return new EnterPlayMode();
            Assert.That(UnityEngine.Application.isPlaying, Is.True);
            var fixture = new CE12Fixture();
            var state = fixture.Prepare(fixture.State(1, "N03", "N72"));
            var heroActor = state.Combat.Actors.Single(actor => actor.IsHero);
            heroActor.Hp = heroActor.MaxHp.Multiply(GameNumber.Create(6, -1));
            CE12Fixture.Set(state.Combat, "GuardBarrier", heroActor.MaxHp.Multiply(GameNumber.Create(1, -1)));
            root = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab"));
            var presenter = root.GetComponentInChildren<HeroScreenPresenter>(true);
            presenter.enabled = false;
            presenter.combatFeedback = null;
            presenter.worldRoot = root.transform;
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var modelField = typeof(HeroScreenPresenter).GetField("model", flags);
            var sync = typeof(HeroScreenPresenter).GetMethod("SyncActors", flags);

            void Render()
            {
                modelField.SetValue(presenter, new GameSession(state, fixture.Catalog).ReadHeroHud(fixture.Balance, 1));
                sync.Invoke(presenter, null);
                Canvas.ForceUpdateCanvases();
            }

            Render();
            yield return null;
            var hud = presenter.view.actorHudLayer.GetComponentsInChildren<ActorHudView>().First();
            var track = (RectTransform)hud.health.transform.parent.parent;
            var overlay = track.Find("BarrierOverlay").GetComponent<Image>();
            Assert.That(hud.health.fillAmount, Is.EqualTo(.6f).Within(.001f));
            Assert.That(overlay.enabled, Is.True);
            Assert.That(overlay.raycastTarget, Is.False);
            Assert.That(overlay.rectTransform.pivot.x, Is.EqualTo(1));
            Assert.That(overlay.color.g, Is.GreaterThan(overlay.color.r));
            float fillWidth = hud.health.rectTransform.rect.width;
            Assert.That(fillWidth, Is.GreaterThan(0));
            Assert.That(overlay.rectTransform.rect.width, Is.EqualTo(fillWidth * .5f).Within(.02f));
            var overlayRight = overlay.rectTransform.TransformPoint(overlay.rectTransform.rect.xMax, 0, 0).x;
            var fillRight = hud.health.rectTransform.TransformPoint(hud.health.rectTransform.rect.xMax, 0, 0).x;
            Assert.That(overlayRight, Is.EqualTo(fillRight).Within(.02f));

            CE12Fixture.Set(state.Combat, "GuardBarrier", heroActor.MaxHp.Multiply(GameNumber.Create(15, -1)));
            Render();
            Assert.That(overlay.rectTransform.rect.width, Is.EqualTo(fillWidth).Within(.02f));
            heroActor.PowerAmounts.Clear();
            CE12Fixture.Set(state.Combat, "GuardBarrier", GameNumber.Zero);
            Render();
            Assert.That(overlay.enabled, Is.False);
            UnityEngine.Object.Destroy(root);
            root = null;
            yield return new ExitPlayMode();
        }

        [Test] public void NewFightWithSameIdsCannotReplaceSelectedParticipant()
        {
            var first=Read(State());var second=Read(State());Assert.That(first.EncounterId,Is.EqualTo(second.EncounterId));Assert.That(first.EncounterToken,Is.Not.SameAs(second.EncounterToken));
            View(first);var selected=first.Actors.First(a=>!a.Hero);hero.ShowActorInformation(selected);
            Model(second);Popup.RefreshContent();Assert.That(Popup.Data.Participant.EncounterChanged,Is.True);Assert.That(Popup.ParticipantView.EffectRows.Count(r=>r.gameObject.activeSelf),Is.Zero);
            Assert.That(Popup.ParticipantView.currentProgress.text,Is.EqualTo(GameLocalization.Text("participant.ended")));
        }
        [Test] public void EffectDetailsReturnToSameParticipantAndScrollWithoutRebuildingRows()
        {
            var state=State();var enemy=state.Combat.Actors.First(a=>!a.IsHero);state.Combat.Effects.Add(new EffectInstanceState{InstanceId=1,DefinitionId=new ContentId("P005.stun"),OwnerActorId=enemy.InstanceId,SourceActorId=1,CreatedAt=new SimTime(0),ExpiresAt=new SimTime(1000000),Stacks=1});
            var data=Read(state);View(data);hero.ShowActorInformation(data.Actors.First(a=>!a.Hero));var popup=Popup;var view=popup.ParticipantView;
            Canvas.ForceUpdateCanvases();view.RestoreScroll(450);float y=view.content.anchoredPosition.y;var rows=view.statRows.Select(r=>r.GetEntityId()).ToArray();
            var effect=view.EffectRows[0];
            Assert.That(effect.button.isActiveAndEnabled&&effect.background.raycastTarget,Is.True);
            Assert.That(effect.label.transform.parent,Is.EqualTo(effect.icon.transform.parent));
            Assert.That(effect.value.transform.parent,Is.EqualTo(effect.label.transform.parent.parent));
            Assert.That(effect.value.rectTransform.rect.width,Is.GreaterThan(effect.label.rectTransform.rect.width));
            Assert.That(effect.value.rectTransform.rect.height,Is.GreaterThanOrEqualTo(
                effect.value.GetPreferredValues(effect.value.text,effect.value.rectTransform.rect.width,Mathf.Infinity).y-.5f));
            effect.button.onClick.Invoke();Assert.That(popup.Data.Participant,Is.Null);Assert.That(popup.Data.Title,Is.EqualTo(hero.catalog.Text("P005.stun")));
            popup.Close();Assert.That(popup.Data.Participant.Actor.Id,Is.EqualTo(enemy.InstanceId));Assert.That(view.content.anchoredPosition.y,Is.EqualTo(y).Within(.1));
            popup.RefreshContent();Assert.That(view.statRows.Select(r=>r.GetEntityId()),Is.EqualTo(rows));
        }
        [Test] public void DefeatAndEndStopEffectsAndComparisonAndDoNotPersistInspection()
        {
            var state=State();var enemy=state.Combat.Actors.First(a=>!a.IsHero);
            state.Combat.Effects.Add(new EffectInstanceState{InstanceId=1,DefinitionId=new ContentId("P005.stun"),OwnerActorId=enemy.InstanceId,SourceActorId=1,CreatedAt=new SimTime(0),ExpiresAt=new SimTime(1000000),Stacks=1});
            var data=Read(state);View(data);hero.ShowActorInformation(data.Actors.First(a=>!a.Hero));
            Assert.That(hero.CaptureView().dialog,Is.False);
            Popup.ParticipantView.EffectRows[0].button.onClick.Invoke();Assert.That(hero.CaptureView().dialog,Is.False);
            Set(state.Combat,"Active",false);Model(Read(state));Popup.RefreshContent();
            Assert.That(Popup.Data.Parameters[1].Value,Is.EqualTo(GameLocalization.Text("info.ended")));
            Popup.Close();Assert.That(Popup.ParticipantView.comparisonRoot.gameObject.activeSelf,Is.False);
            Assert.That(Popup.ParticipantView.EffectRows.All(r=>!r.gameObject.activeSelf),Is.True);
            enemy.Life=ActorLifeState.Dead;Model(Read(state));Popup.RefreshContent();
            Assert.That(Popup.ParticipantView.status.text,Is.EqualTo(GameLocalization.Text("participant.defeated")));
            Assert.That(Read(state).Actors.First(a=>a.Hero).Participant.Comparison,Is.Null);
        }
        [TestCase(1206,2622,"ru",false)][TestCase(1080,1920,"en",false)]
        [TestCase(1206,2622,"en",true)][TestCase(1080,1920,"ru",true)]
        public void PrefabLayoutFitsSafeAreaAndRowsFitTheirTexts(int width,int height,string lang,bool insets)
        {
            GameLocalization.SetLanguage(lang);var state=State(true,true);var enemy=state.Combat.Actors.First(a=>!a.IsHero);
            state.Combat.Boss.PhaseId=content.BossCycles[content.Enemies[enemy.DefinitionId].BehaviorId].FortifyPhaseId;
            state.Combat.Effects.Add(new EffectInstanceState{InstanceId=1,DefinitionId=new ContentId("P005.stun"),OwnerActorId=enemy.InstanceId,SourceActorId=1,CreatedAt=new SimTime(0),ExpiresAt=new SimTime(1000000),Stacks=1});
            var data=Read(state);View(data,width,height,insets);hero.ShowActorInformation(data.Actors.First(a=>!a.Hero));var v=Popup.ParticipantView;
            Canvas.ForceUpdateCanvases();v.Reflow();Canvas.ForceUpdateCanvases();
            Assert.That(v.card.rect.width,Is.GreaterThan(0));Assert.That(v.content.rect.height,Is.GreaterThan(v.viewport.rect.height));
            Assert.That(v.statsRoot.GetComponent<Mask>(),Is.Not.Null);Assert.That(v.statsRoot.GetComponent<RectMask2D>(),Is.Null);
            Assert.That(v.scroll.verticalScrollbar,Is.Not.Null);Assert.That(v.hpFill.type,Is.EqualTo(Image.Type.Filled));
            Assert.That(v.statRows.Select(r=>r.background.sprite).Distinct().Count(),Is.EqualTo(1));Assert.That(v.statRows[0].background.color,Is.Not.EqualTo(v.statRows[1].background.color));
            Assert.That(v.statRows.All(r=>r.icon.sprite!=null&&r.icon.gameObject.activeSelf),Is.True,"All seven combat icons must resolve catalog IDs");
            Assert.That(v.statsTitle.fontSize/v.card.rect.width,Is.GreaterThan(.05f));
            Assert.That(v.statRows[0].label.fontStyle,Is.EqualTo(FontStyles.Normal));
            Assert.That(v.primaryRows.All(r=>r.icon.rectTransform.rect.width>=76),Is.True);
            Assert.That(v.GetComponentsInChildren<CombatParticipantImage>(true).All(i=>i==v.portrait),Is.True,"Icons must use ordinary Images; only portraits may crop");
            Assert.That(v.typeLabel.transform.parent.GetComponent<RectTransform>().rect.width,Is.LessThan(v.identityRect.rect.width*.8f));
            Assert.That(v.portrait,Is.TypeOf<CombatParticipantImage>());
            AssertPortraitCropMatchesVisiblePixels((CombatParticipantImage)v.portrait);
            foreach(var text in new[]{v.hint,v.currentProgress,v.currentPhase,v.nameLabel}.Concat(v.phases.SelectMany(p=>new[]{p.title,p.description})))
                Assert.That(text.rectTransform.rect.height,Is.GreaterThanOrEqualTo(text.GetPreferredValues(text.text,text.rectTransform.rect.width,Mathf.Infinity).y-.5f),text.name);
            Assert.That(v.breakFill.transform.parent.parent.parent,Is.EqualTo(v.currentProgress.transform.parent));
            Assert.That(v.phases[0].arrow.gameObject.activeSelf&&v.phases[1].arrow.gameObject.activeSelf&&!v.phases[2].arrow.gameObject.activeSelf,Is.True);
            Assert.That(UiNumber.Format(GameNumber.Parse("10367","-2"),1),Is.EqualTo(lang=="ru"?"103,7":"103.7"));
            Assert.That(UiNumber.Format(GameNumber.Parse("12345","0"),1),Is.EqualTo(lang=="ru"?"12,3K":"12.3K"));
            string compactDamage=v.statRows[0].value.text;
            v.statRows[0].button.onClick.Invoke();
            var damage=v.Data.Actor.Participant.Stats;
            Assert.That(v.statRows[0].value.text,Is.EqualTo(UiNumber.Range(damage.MinDamage,damage.MaxDamage,NumberProfile.Detail,lang)));
            v.statRows[0].button.onClick.Invoke();Assert.That(v.statRows[0].value.text,Is.EqualTo(compactDamage));
            var decimals=new[]{"74.1","103.7","9999.9","38.5"};
            for(int i=0;i<4;i++)v.primaryRows[i].value.text=decimals[i];
            v.statRows[0].value.text="24.3–172.4";v.Reflow();Canvas.ForceUpdateCanvases();
            foreach(var row in v.primaryRows.Concat(new[]{v.statRows[0]}))
            {
                row.value.ForceMeshUpdate();Assert.That(row.value.textInfo.lineCount,Is.EqualTo(1),row.name+" decimal value must stay whole");
                var r=row.GetComponent<RectTransform>();var imageCorners=new Vector3[4];row.icon.rectTransform.GetWorldCorners(imageCorners);
                foreach(var corner in imageCorners){var local=r.InverseTransformPoint(corner);Assert.That(local.x,Is.InRange(r.rect.xMin-.5f,r.rect.xMax+.5f),row.name+" icon must stay in card");}
            }
            var corners=new Vector3[4];v.viewport.GetWorldCorners(corners);float bottom=corners[0].y;((RectTransform)v.okay.transform).GetWorldCorners(corners);Assert.That(corners[1].y,Is.LessThan(bottom));
            foreach(var row in v.statRows.Concat(v.comparisonRows).Where(r=>r.gameObject.activeInHierarchy))
            {
                Assert.That(row.GetComponent<RectTransform>().rect.height,Is.GreaterThanOrEqualTo(row.label.GetPreferredValues(row.label.text,row.label.rectTransform.rect.width,Mathf.Infinity).y),row.name);
                Assert.That(row.GetComponent<RectTransform>().rect.height,Is.GreaterThanOrEqualTo(row.value.GetPreferredValues(row.value.text,row.value.rectTransform.rect.width,Mathf.Infinity).y),row.name);
            }
            v.statRows[0].Bind(string.Join(" ",Enumerable.Repeat("Long длинная характеристика",8)),"9999999999999999999999999999999999999e999",null,Color.white);v.Reflow();Canvas.ForceUpdateCanvases();
            Assert.That(v.statRows[0].size.preferredHeight,Is.GreaterThan(100));
            Assert.That(v.GetComponentsInChildren<TMP_Text>().All(t=>t.overflowMode!=TextOverflowModes.Ellipsis&&t.overflowMode!=TextOverflowModes.Truncate),Is.True);
        }

        [TestCase(true,"ru")][TestCase(false,"en")]
        public void PowerCardsGroupEffectsAndFitDescriptionsBelowTheHeading(bool isHero,string lang)
        {
            GameLocalization.SetLanguage(lang);
            var state=State(false);
            var power=new ContentId("P017");
            if(isHero)state.Run.OwnedPowers.Add(power);
            else state.Combat.Actors.First(a=>!a.IsHero).ExtraPowers=new[]{power};
            var data=Read(state);View(data);hero.ShowActorInformation(data.Actors.First(a=>a.Hero==isHero));
            var view=Popup.ParticipantView;
            Canvas.ForceUpdateCanvases();view.Reflow();Canvas.ForceUpdateCanvases();
            var row=view.content.GetComponentsInChildren<CombatParticipantRow>()
                .Single(r=>r.label.text==GameLocalization.Text(power.Value));
            Assert.That(row.icon.sprite,Is.Not.Null);
            Assert.That(row.label.transform.parent,Is.EqualTo(row.icon.transform.parent));
            Assert.That(row.value.transform.parent,Is.EqualTo(row.label.transform.parent.parent));
            Assert.That(row.value.rectTransform.rect.width,Is.GreaterThan(row.label.rectTransform.rect.width));
            Assert.That(row.value.rectTransform.rect.height,Is.GreaterThanOrEqualTo(
                row.value.GetPreferredValues(row.value.text,row.value.rectTransform.rect.width,Mathf.Infinity).y-.5f));
            Assert.That(row.value.text,Does.Contain(UiNumber.Multiplier(GameNumber.FromInt64(5),lang)));
            Assert.That(row.value.text,Does.Contain("20"));
        }
    }
}
