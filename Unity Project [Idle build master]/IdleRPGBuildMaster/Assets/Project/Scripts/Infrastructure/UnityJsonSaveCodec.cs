using System;
using System.Security.Cryptography;
using System.Text;
using IBM.Application;
using IBM.Domain;
using UnityEngine;

namespace IBM.Infrastructure
{
    [Serializable]
    internal sealed class SaveEnvelopeDto
    {
        public string formatId;
        public int schemaVersion;
        public string payloadChecksum;
        public string payloadJson;
    }

    public sealed class UnityJsonSaveCodec : ISaveCodec
    {
        private const string FormatId = "IBM.LocalSave.JSON.v1";
        private const int MaxPayloadBytes = 16 * 1024 * 1024;
        private readonly ISaveCompatibilityHandler _compatibility;
        private readonly string _expectedResetTuningHash;
        private readonly ContentCatalog _additiveContentBase;
        private readonly string _additiveContentTarget;
        private readonly SkinBonusCatalog _skinBonuses;
        private readonly RunRulesetDefinition _winterRewardRules;

        public UnityJsonSaveCodec(ISaveCompatibilityHandler compatibility = null, string expectedResetTuningHash = null,
            ContentCatalog additiveContentBase = null, string additiveContentTarget = null, SkinBonusCatalog skinBonuses = null,
            RunRulesetDefinition winterRewardRules = null)
        {
            _compatibility = compatibility; _expectedResetTuningHash = expectedResetTuningHash;
            _additiveContentBase = additiveContentBase; _additiveContentTarget = additiveContentTarget;
            _skinBonuses = skinBonuses;
            _winterRewardRules = winterRewardRules;
        }

        public byte[] Encode(GameState snapshot, ContentCatalog catalog)
        {
            var dto = GameSnapshotDto.FromState(snapshot, catalog.MechanicalHash);
            string payload = JsonUtility.ToJson(dto);
            byte[] payloadBytes = Encoding.UTF8.GetBytes(payload);
            if (payloadBytes.Length > MaxPayloadBytes) throw new InvalidOperationException("Save payload exceeds size limit.");
            var envelope = new SaveEnvelopeDto { formatId = FormatId, schemaVersion = dto.schemaVersion,
                payloadChecksum = Sha256(payloadBytes), payloadJson = payload };
            return Encoding.UTF8.GetBytes(JsonUtility.ToJson(envelope));
        }

        public GameState Decode(byte[] bytes, ContentCatalog catalog, VersionStamp expectedVersions)
        {
            if (bytes == null || bytes.Length == 0 || bytes.Length > MaxPayloadBytes * 2)
                throw new InvalidOperationException("Save envelope is empty or too large.");
            var envelope = JsonUtility.FromJson<SaveEnvelopeDto>(Encoding.UTF8.GetString(bytes));
            if (envelope == null || string.IsNullOrEmpty(envelope.formatId) || string.IsNullOrEmpty(envelope.payloadJson))
                throw new InvalidOperationException("Unsupported save envelope.");
            byte[] payloadBytes = Encoding.UTF8.GetBytes(envelope.payloadJson);
            if (payloadBytes.Length > MaxPayloadBytes || !StringComparer.OrdinalIgnoreCase.Equals(Sha256(payloadBytes), envelope.payloadChecksum))
                throw new InvalidOperationException("Save payload checksum failed.");
            if(envelope.formatId!=FormatId)throw new IncompatibleSaveException("Unsupported save envelope version.");
            var dto = JsonUtility.FromJson<GameSnapshotDto>(envelope.payloadJson);
            if (dto == null || dto.schemaVersion != envelope.schemaVersion) throw new InvalidOperationException("Save schema header mismatch.");
            // EXP-only rebalance: keep wallet, purchases and pending payouts; only future quotes/rewards change.
            bool expRebalance = dto.resetTuningHash == "f4887269399e7b40db41fa792d61fb6537da030d5c3e74c8f14cb87258447aee"
                && _expectedResetTuningHash == "9da9767e4450f2d342a7a9c4b2c62cef031f9c33f28315921bf31f6ecd75fcb1"
                && dto.schemaVersion == 7 && dto.rulesVersion == 4 && dto.contentVersion == "content-expansion-v1";
            if (expRebalance) dto.resetTuningHash = _expectedResetTuningHash;
            if (_expectedResetTuningHash != null && dto.resetTuningHash != _expectedResetTuningHash)
                throw new IncompatibleSaveException("Reset balance changed; saved bytes retained.");
            bool needsTransform = dto.schemaVersion != expectedVersions.Schema || dto.rulesVersion != expectedVersions.Rules ||
                dto.numericVersion != expectedVersions.Numeric || dto.rngVersion != expectedVersions.Rng ||
                dto.contentVersion != expectedVersions.Content || dto.mechanicalHash != catalog.MechanicalHash;
            // The winter expansion only appends definitions. Historic transitions still validate
            // against their exact campaign successor before the full state is read on the new catalog.
            bool additive = _additiveContentBase != null && catalog.MechanicalHash == _additiveContentTarget &&
                dto.mechanicalHash != catalog.MechanicalHash;
            var comparison = additive ? _additiveContentBase : catalog;
            // The 100-Power catalog adds definitions and gates while retaining all previous IDs.
            // Permit only this verified predecessor/successor pair; ToState still validates every field.
            bool addedPowers = dto.mechanicalHash == "e1240a0c241452eed1ed5b60b2a3a4ebbc244387a67bc190c772bf7a5051acf2"
                && (comparison.MechanicalHash == "479aac5ddf105c13e6d096eec0736d22adea2a70dd0c4aaf40fe414efbbf3f23" ||
                    comparison.MechanicalHash == "c066f417fcb648bef4a787fd130e172be38765ad76bf7d95ab55b121da5e39f7" ||
                    comparison.LegacyAffixMechanicalHash == "c066f417fcb648bef4a787fd130e172be38765ad76bf7d95ab55b121da5e39f7")
                && dto.contentVersion == "content-expansion-v1" && dto.schemaVersion == 7 && dto.rulesVersion == 4
                && dto.numericVersion == expectedVersions.Numeric && dto.rngVersion == expectedVersions.Rng;
            // Only the audited 404-encounter predecessor is accepted. Enemy
            // definitions and rewards are byte-equivalent; retain the entire
            // active combat snapshot, including its 4..6 actors and clocks.
            // The next factory-created encounter uses the new catalog's 1..3.
            bool threeEnemyFormation = dto.mechanicalHash == "479aac5ddf105c13e6d096eec0736d22adea2a70dd0c4aaf40fe414efbbf3f23"
                && (comparison.MechanicalHash == "c066f417fcb648bef4a787fd130e172be38765ad76bf7d95ab55b121da5e39f7" ||
                    comparison.LegacyAffixMechanicalHash == "c066f417fcb648bef4a787fd130e172be38765ad76bf7d95ab55b121da5e39f7")
                && dto.contentVersion == expectedVersions.Content && dto.contentVersion == "content-expansion-v1"
                && dto.schemaVersion == expectedVersions.Schema && dto.schemaVersion == 7
                && dto.rulesVersion == expectedVersions.Rules && dto.rulesVersion == 4
                && dto.numericVersion == expectedVersions.Numeric && dto.rngVersion == expectedVersions.Rng;
            bool addedMultiplierAffixes = !string.IsNullOrEmpty(comparison.LegacyAffixMechanicalHash)
                && dto.mechanicalHash == comparison.LegacyAffixMechanicalHash
                && dto.contentVersion == expectedVersions.Content
                && dto.schemaVersion == expectedVersions.Schema
                && dto.rulesVersion == expectedVersions.Rules
                && dto.numericVersion == expectedVersions.Numeric && dto.rngVersion == expectedVersions.Rng;
            // November loot/recovery update retains every saved content ID and item.
            // Only this exact predecessor is accepted; old pending rewards remain payable.
            bool lootRecovery = dto.mechanicalHash == "c464c305b8d063a61fd881bac7a520a6e0ba452ecd31456a58c72c860f74a327"
                && comparison.MechanicalHash == "4563b5d8657f8684c8a8f585fc68e378cc464e2c21819e10145b8205c6358f6d"
                && dto.contentVersion == expectedVersions.Content && dto.contentVersion == "content-expansion-v1"
                && dto.schemaVersion == expectedVersions.Schema && dto.schemaVersion == 8
                && dto.rulesVersion == expectedVersions.Rules && dto.rulesVersion == 4
                && dto.numericVersion == expectedVersions.Numeric && dto.rngVersion == expectedVersions.Rng;
            // Power and early balance updates retain saved content IDs. Accept only the exact catalog transitions.
            const string deftHandCatalog = "b3539afd9ae0d614ac2e0b6d70a2142b92be324e5f1a03ae6ef083085a8095f5";
            const string kineticCatalog = "4dfc30ca506f1b5b6bc14a26dad0913c2a71d91f62f95c00b2ff566a12597564";
            const string earlyBalanceWithoutAgility = "252aac296ef70421ab4d100eab0176c6125e0f316cf247230a281f0d6d9e55a1";
            const string earlyBalanceCatalog = "01719d85cabea28944171e2de5d91fc54c33cd2426e6d7ed0f1c03977087c836";
            const string beforePowerReview = "11c64efce20b3a688d99e9e9041391e29685258462a50cfb53f1908d9c397c09";
            const string powerReviewCatalog = "3348bd326b1e1b99bb8435fe5615b91e0ef650959731b2c80cd072192b438e2d";
            bool sameVersions = dto.contentVersion == expectedVersions.Content
                && dto.schemaVersion == expectedVersions.Schema && dto.rulesVersion == expectedVersions.Rules
                && dto.numericVersion == expectedVersions.Numeric && dto.rngVersion == expectedVersions.Rng;
            bool deftHandUpdate = sameVersions
                && dto.mechanicalHash == "12d96eaa2278969a1a95e2dfbc0018feae4eda1ded25a9b23b22fc7e88472ee9"
                && (comparison.MechanicalHash == deftHandCatalog || comparison.MechanicalHash == kineticCatalog || comparison.MechanicalHash == earlyBalanceCatalog);
            bool kineticUpdate = sameVersions && dto.mechanicalHash == deftHandCatalog
                && (comparison.MechanicalHash == kineticCatalog || comparison.MechanicalHash == earlyBalanceCatalog);
            bool earlyBalanceUpdate = sameVersions && comparison.MechanicalHash == earlyBalanceCatalog
                && (dto.mechanicalHash == kineticCatalog || dto.mechanicalHash == earlyBalanceWithoutAgility);
            bool powerReviewUpdate = sameVersions && comparison.MechanicalHash == powerReviewCatalog
                && dto.mechanicalHash == beforePowerReview;
            bool agilityPowersUpdate = sameVersions
                && dto.mechanicalHash == "0aaea3d4adba3f012c030bca7e59ff3191566feca07d806d0d096133491fb98b"
                && comparison.MechanicalHash == "dc43257f119a72fff7a91da937c9d842248132e3ce787f6c949df95668ca337a";
            // 0.1.7 catalog -> P101 addition. Every existing ID and saved field is retained.
            bool bullseyeUpdate = sameVersions
                && dto.mechanicalHash == "dc43257f119a72fff7a91da937c9d842248132e3ce787f6c949df95668ca337a"
                && comparison.MechanicalHash == "ae045582171e29d8dbe6adf55749bf1b772f2b590490871e78c7a1596250e6db";
            bool addedWinter = additive && sameVersions && dto.mechanicalHash == comparison.MechanicalHash;
            bool addedWinterRewards = additive && sameVersions &&
                _winterRewardRules?.MechanicalHash == "fd44db5181172d2b67eec4f7ac75e473b8532507d293470684cb5c8d61093442" &&
                catalog.MechanicalHash == "fcee3e822d4fecd0b16516bbb7123fb1ec6110e14c169fd430576506a9721705" &&
                dto.mechanicalHash == "c70a507ad559b63838928e25502aea3c2cc061db44d81045a16950943ac28c57";
            if (addedWinterRewards) UpdateWinterRevision(dto);
            if (deftHandUpdate && dto.actors != null)
                foreach (var actor in dto.actors)
                    if (actor?.sealedPassive == "N68.minimum")
                    {
                        actor.sealedPassive = null;
                        actor.sealHits = 0;
                    }
            if(addedWinter||addedWinterRewards||lootRecovery||addedPowers||threeEnemyFormation||addedMultiplierAffixes||deftHandUpdate||kineticUpdate||earlyBalanceUpdate||powerReviewUpdate||agilityPowersUpdate||bullseyeUpdate)dto.mechanicalHash=catalog.MechanicalHash;
            else if (needsTransform)
            {
                if (expectedVersions.Content == "content-expansion-v1" ||
                    _compatibility == null || !_compatibility.CanTransform(dto, expectedVersions, catalog.MechanicalHash))
                    throw new IncompatibleSaveException("Save requires a content/rules/schema migration before activation.");
                dto = _compatibility.Transform(dto, expectedVersions, catalog.MechanicalHash);
            }
            var state=dto.ToState(catalog, expectedVersions, _skinBonuses?.PriorUnbonused(dto.skinCatalogHash) ?? _skinBonuses);state.RequiresVerifiedMigration=needsTransform||expRebalance;return state;
        }

        private void UpdateWinterRevision(GameSnapshotDto dto)
        {
            var winter = _winterRewardRules;
            if (dto.seasonId == winter.SeasonId && dto.runRulesetRevision == "2")
            {
                if (dto.runRulesetId != winter.Id ||
                    dto.runRulesetHash != "549ea082ada2799dfe816aa659b25885280202a2d2c21ac487ff6cd9a13a0fbb")
                    throw new IncompatibleSaveException("Unrecognized previous winter run ruleset.");
                dto.runRulesetRevision = winter.Revision;
                dto.runRulesetHash = winter.MechanicalHash;
            }
            foreach (var entry in dto.seasons ?? Array.Empty<SeasonProgressDto>())
                if (entry != null && entry.seasonId == winter.SeasonId && entry.rulesetRevision == "2")
                    entry.rulesetRevision = winter.Revision;
        }

        private static string Sha256(byte[] bytes)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }
}
