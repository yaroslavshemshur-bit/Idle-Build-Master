using System;
using System.Collections.Generic;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class R102SaveTests
    {
        ContentCatalog content;
        [SetUp] public void Setup() { content=R10Fixture.Content(R10Fixture.Balance()); }
        GameState State()
        {
            var state=R10Fixture.State(content,GameNumber.Create(123456789,1000));
            R10Fixture.Set(state.Account,"ResetPoints",GameNumber.Create(999,2000));
            state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)]=1234567890123456L;
            state.Combat.Actors.Add(new ActorState { InstanceId=1,DefinitionId=new ContentId("hero"),IsHero=true,
                Hp=GameNumber.Create(1,999),MaxHp=GameNumber.Create(1,1000),RegenAnchorHp=GameNumber.Create(1,999),Life=ActorLifeState.Alive });
            R10Fixture.Set(state.Combat,"NextActorSequence",2UL);
            state.RecentOperationIds.Add("already-paid");
            R10Fixture.Set(state.Account,"LastReset",new ResetReceipt("receipt","prior","r10-run",GameNumber.One,
                GameNumber.Create(999,2000),0,Array.Empty<ContentId>(),Array.Empty<ResetEquipmentOutcome>(),0,false));
            return state;
        }
        [Test] public void NumericV2RoundTripPreservesNumbersCountersRngAndReceipt()
        {
            Assert.That(GameNumber.NumericVersion,Is.EqualTo(2));
            var codec=new UnityJsonSaveCodec();var state=State();var bytes=codec.Encode(state,content);
            var loaded=codec.Decode(bytes,content,new VersionStamp(3,ResetRules.RulesVersion,2,1,"first-location-v1"));
            Assert.That(loaded.Run.Exp,Is.EqualTo(state.Run.Exp));
            Assert.That(loaded.Account.ResetPoints,Is.EqualTo(state.Account.ResetPoints));
            Assert.That(loaded.Combat.Actors[0].RegenAnchorHp,Is.EqualTo(state.Combat.Actors[0].RegenAnchorHp));
            Assert.That(loaded.Run.PurchasedStats,Is.EqualTo(state.Run.PurchasedStats));
            Assert.That(loaded.RecentOperationIds,Is.EqualTo(state.RecentOperationIds));
            Assert.That(loaded.Account.LastReset.OperationId,Is.EqualTo("receipt"));
            Assert.That(codec.Encode(loaded,content),Is.EqualTo(bytes),"All serialized state, including four RNG streams, must round-trip unchanged");
        }
        [TestCase(1)] [TestCase(3)]
        public void UnsupportedNumericVersionFailsWithoutWritingOrChangingSource(int numeric)
        {
            var state=State();var old=new GameState(state.Account,state.Run,state.Combat,
                new VersionStamp(3,ResetRules.RulesVersion,numeric,1,"first-location-v1"),state.Random,state.Offline);
            var codec=new UnityJsonSaveCodec();var bytes=codec.Encode(old,content);var copy=(byte[])bytes.Clone();
            var store=new MemoryStore(bytes);var coordinator=new SaveCoordinator(codec,store,content,new VersionStamp(3,ResetRules.RulesVersion,2,1,"first-location-v1"));
            Assert.Throws<IncompatibleSaveException>(()=>coordinator.RestoreOrThrow());
            Assert.That(store.Writes,Is.Zero);Assert.That(bytes,Is.EqualTo(copy));
        }
        [TestCase("exp")] [TestCase("resetPoints")] [TestCase("hp")]
        [TestCase("maxHp")] [TestCase("anchor")] [TestCase("receiptReward")] [TestCase("receiptBalance")]
        public void EverySavedGameNumberRejectsNoncanonicalInput(string field)
        {
            var dto=GameSnapshotDto.FromState(State(),content.MechanicalHash);
            var bad=new NumberDto { coefficient="10",exponent="0" };
            switch(field)
            {
                case "exp":dto.exp=bad;break;
                case "resetPoints":dto.resetPoints=bad;break;
                case "hp":dto.actors[0].hpCoefficient="10";dto.actors[0].hpExponent="0";break;
                case "maxHp":dto.actors[0].maxHpCoefficient="10";dto.actors[0].maxHpExponent="0";break;
                case "anchor":dto.actors[0].regenAnchorHpCoefficient="10";dto.actors[0].regenAnchorHpExponent="0";break;
                case "receiptReward":dto.lastReset.reward=bad;break;
                case "receiptBalance":dto.lastReset.balanceAfter=bad;break;
            }
            Assert.Throws<FormatException>(()=>dto.ToState(content,R10Fixture.Versions),field);
        }
        [TestCase("exp")] [TestCase("resetPoints")] [TestCase("anchor")]
        public void MissingCurrentNumberIsNotSilentlyDefaulted(string field)
        {
            var dto=GameSnapshotDto.FromState(State(),content.MechanicalHash);
            if(field=="exp")dto.exp=null;
            if(field=="resetPoints")dto.resetPoints=null;
            if(field=="anchor")dto.actors[0].regenAnchorHpCoefficient=null;
            Assert.Throws<FormatException>(()=>dto.ToState(content,R10Fixture.Versions));
        }
        sealed class MemoryStore:ISaveStore
        {
            readonly byte[] bytes;internal int Writes;
            internal MemoryStore(byte[] source) { bytes=source; }
            public IReadOnlyList<byte[]> ReadCandidatesNewestFirst()=>new[]{bytes};
            public void Commit(byte[] value) { Writes++; }
        }
    }
}
