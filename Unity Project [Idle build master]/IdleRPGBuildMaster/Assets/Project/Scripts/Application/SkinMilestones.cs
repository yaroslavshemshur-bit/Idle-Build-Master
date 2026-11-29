using System;
using IBM.Domain;

namespace IBM.Application
{
    public sealed partial class GameSession
    {
        private bool IsFinalBossOf(StageDefinition stage,string locationId)
        {
            if(!stage.IsBossStage||stage.LocationId.Value!=locationId||
                !_catalog.Locations.TryGetValue(stage.LocationId,out var location)||location.StageIds.Count==0)return false;
            return location.StageIds[location.StageIds.Count-1]==stage.Id;
        }

        private bool GrantBossBaseSkin(GameState draft,StageDefinition stage)
        {
            if(draft.Run.ProgressScopeId!=RunRulesetDefinition.StandardScope)return false;
            var skins=draft.Account.SkinBonuses;
            if(IsFinalBossOf(stage,"location-04")&&!string.IsNullOrEmpty(skins.BossFourSkinId.Value))
                return draft.Account.Skins.GrantGameplay(skins.BossFourSkinId);
            if(IsFinalBossOf(stage,"location-08")&&!string.IsNullOrEmpty(skins.CampaignFinalSkinId.Value))
                return draft.Account.Skins.GrantGameplay(skins.CampaignFinalSkinId);
            return false;
        }

        private static bool GrantEndlessBaseSkin(GameState draft) =>
            draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope && draft.Run.EndlessCleared>=500 &&
            !string.IsNullOrEmpty(draft.Account.SkinBonuses.Endless500SkinId.Value) &&
            draft.Account.Skins.GrantGameplay(draft.Account.SkinBonuses.Endless500SkinId);

        private void ReconcileSkinBuild(GameState before,GameState after)
        {
            if(!RequiresBuildTransition(after.Combat))return;
            var balance=_catalog.Balance;
            int Priority(string id)=>checked((int)balance.Require(new ContentId(id),BalanceValueKind.Integer).Number.ToBoundedDouble());
            var transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(_catalog,balance),
                new RelativeCombatClockAdjustment(balance,Priority("gameplay.priority.attack"),Priority("gameplay.priority.revive")));
            transition.ApplySkin(before,after);
        }

        public bool LegacySkinMigrationPending=>_skinMigrationPending;

        // Run only after any pre-update offline interval has been settled under its frozen terms.
        // The writer validates and commits the entire migrated snapshot before publication.
        public bool MigrateLegacySkinsPersisted(Action<GameState> persist)
        {
            if(!_skinMigrationPending)return false;
            if(persist==null)throw new ArgumentNullException(nameof(persist));
            if(PersistenceRecoveryRequired)throw new SaveRecoveryRequiredException("Restore before skin migration.");
            if(_state.Combat.IsResolving)throw new InvalidOperationException("Cannot migrate during combat resolution.");
            var before=_state;
            var draft=before.Copy();
            var skins = _skinCatalog;
            draft.Account.SkinBonuses = skins;
            bool granted=false;
            foreach(var id in draft.Account.DefeatedBosses)
                if(_catalog.Stages.TryGetValue(id,out var stage))granted|=GrantBossBaseSkin(draft,stage);
            if (!string.IsNullOrEmpty(skins.Endless500SkinId.Value) && draft.Account.EndlessBest >= 500)
                granted |= draft.Account.Skins.GrantGameplay(skins.Endless500SkinId);
            granted |= GrantEndlessBaseSkin(draft);
            draft.Account.SkinCatalogHash=skins.MechanicalHash;
            if (granted || before.Account.SkinBonuses.MechanicalHash != skins.MechanicalHash)
                ReconcileSkinBuild(before,draft);
            draft.Revision=checked(draft.Revision+1);
            try{persist(draft.Copy());}
            catch(SaveRecoveryRequiredException){PersistenceRecoveryRequired=true;throw;}
            _state=draft;
            _skinMigrationPending=false;
            return true;
        }
    }
}
