using System;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Presentation;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class SkinWardrobeIntegrationTests
    {
        const string PreviousSkinHash = "6ae8d4fe83ce06b60b085e08a9a4e7094e883b78926f36693b4878b9ce4c64d8";
        const string ActiveSkinHash = "3b636ad9836bb438cf56205a306b12cf72ddfe70ff75d49783a6aba8a53c37d1";
        static readonly ContentId Veteran = new("skin.battle_veteran");
        static readonly ContentId Royal = new("skin.royal_champion");
        static readonly ContentId Astral = new("skin.astral_champion");
        CE12Fixture campaign;
        ProductionCatalogBinding binding;

        [OneTimeSetUp]
        public void Load()
        {
            campaign=new CE12Fixture();
            binding=new ProductionCatalogBinding(campaign.Asset,
                AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(CE12PublicationTests.BalancePath),
                campaign.Binding.ResetTuning,Resources.Load<SkinCatalogAsset>("SkinCatalog"),
                Resources.Load<SeasonCatalogAsset>("SeasonCatalog"));
        }

        [Test]
        public void FreshWardrobeCountsDefaultHeroAndRejectsLockedItem()
        {
            var session=binding.CreateSession(campaign.State());
            var data=session.ReadSkinWardrobe();
            Assert.That(data.Skins.Count,Is.EqualTo(6));
            Assert.That(data.Skins.Single(s=>s.Owned).Id,Is.EqualTo(default(ContentId)));
            Assert.That(data.Equipped,Is.EqualTo(default(ContentId)));
            Assert.That(data.Totals,Is.Empty);
            Assert.That(data.Skins.Single(s=>s.Id==Astral).UnlockKey,Is.EqualTo("endless500"));
            var result=session.ExecutePersisted(new EquipSkinCommand("closed",session.ReadView().Revision,Astral),
                _=>Assert.Fail("A rejected command must not save."),binding.Balance);
            Assert.That(result.Status,Is.EqualTo(CommandStatus.Rejected));
        }

        [Test]
        public void PreviousCatalogBackfillsOnlyConfirmedOrdinaryMilestones()
        {
            Assert.That(binding.Skins.MechanicalHash,Is.EqualTo(ActiveSkinHash));
            var previous = campaign.State();
            CE12Fixture.Set(previous.Account,"SkinCatalogHash",PreviousSkinHash);
            previous.Account.DefeatedBosses.Add(new ContentId("location-04.boss"));
            previous.Account.DefeatedBosses.Add(EndlessContent.GateId);
            CE12Fixture.Set(previous.Account,"EndlessBest",500);
            var session=binding.CreateSession(Restore(previous));
            Assert.That(session.LegacySkinMigrationPending,Is.True);
            GameState committed=null;
            Assert.That(session.MigrateLegacySkinsPersisted(s=>committed=s),Is.True);
            Assert.That(session.ReadSkins().Owned,Is.EquivalentTo(new[]{Veteran,Royal,Astral}));
            Assert.That(session.ReadSkins().Unseen,Is.EquivalentTo(new[]{Veteran,Royal,Astral}));
            var restored=binding.CreateSession(Restore(committed));
            Assert.That(restored.LegacySkinMigrationPending,Is.False);
            Assert.That(restored.ReadSkins().Owned,Is.EquivalentTo(new[]{Veteran,Royal,Astral}));
        }

        [Test]
        public void ViewingAndEquippingPersistIndependentlyAndSurviveNormalReset()
        {
            var state=campaign.State();
            state.Account.Skins.GrantGameplay(Veteran);
            state.Account.Skins.GrantGameplay(Royal);
            CE12Fixture.Set(state.Account,"CompletedRunCount",1L);
            var session=binding.CreateSession(state);
            GameState saved=null;
            var before=session.ReadHeroHud(binding.Balance,1).Derived;
            Assert.That(session.ExecutePersisted(new MarkSkinViewedCommand("view",session.ReadView().Revision,Royal),s=>saved=s,binding.Balance).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ReadSkins().Equipped,Is.EqualTo(default(ContentId)));
            Assert.That(session.ReadSkins().Unseen,Is.EqualTo(new[]{Veteran}));
            Assert.That(session.ExecutePersisted(new EquipSkinCommand("equip",session.ReadView().Revision,Royal),s=>saved=s,binding.Balance).Status,Is.EqualTo(CommandStatus.Applied));
            session=binding.CreateSession(Restore(saved));
            Assert.That(session.ReadSkinWardrobe().Equipped,Is.EqualTo(Royal));
            Assert.That(session.ReadHeroHud(binding.Balance,1).Derived.MaxHp,Is.EqualTo(before.MaxHp));
            Assert.That(session.ReadHeroHud(binding.Balance,1).Derived.MinDamage,Is.EqualTo(before.MinDamage));
            var prep=session.ReadResetPreparation(binding.Balance);
            var reset=new ConfirmResetCommand("ordinary",session.ReadView().Revision,prep.RunId,prep.ContextId,
                Array.Empty<ContentId>(),"next-run",991,new DateTime(2026,11,29,0,0,0,DateTimeKind.Utc));
            Assert.That(session.ExecutePersisted(reset,s=>saved=s,binding.Balance).Status,Is.EqualTo(CommandStatus.Applied));
            session=binding.CreateSession(Restore(saved));
            Assert.That(session.ReadSkins().Equipped,Is.EqualTo(Royal));
            Assert.That(session.ExecutePersisted(new EquipSkinCommand("default",session.ReadView().Revision,default),
                s=>saved=s,binding.Balance).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(binding.CreateSession(Restore(saved)).ReadSkins().Equipped,Is.EqualTo(default(ContentId)));
        }

        [Test]
        public void WardrobePrefabHasOwnCardsAndUsesExistingArtAndSafeArea()
        {
            var settings=Resources.Load<SkinWardrobePresentation>("SkinWardrobePresentation");
            Assert.That(settings,Is.Not.Null);
            Assert.That(settings.window.artwork,Is.Not.Null);
            Assert.That(settings.window.cardPrefab,Is.Not.Null);
            Assert.That(settings.window.grid.constraintCount,Is.EqualTo(3));
            Assert.That(settings.window.GetComponentInChildren<CanvasDimmer>(true),Is.Not.Null);
            Assert.That(settings.entry.transform.Find("New"),Is.Not.Null);
            Assert.That(settings.art.Sprite("wardrobe.damage"),Is.Not.Null);
            Assert.That(settings.art.Sprite("wardrobe.heart"),Is.Not.Null);
            foreach(var skin in binding.Skins.All)Assert.That(settings.art.Sprite(skin.Id.Value),Is.Not.Null);
        }

        GameState Restore(GameState state) => binding.Codec.Decode(binding.Codec.Encode(state,binding.Content),binding.Content,binding.Versions);
    }
}
