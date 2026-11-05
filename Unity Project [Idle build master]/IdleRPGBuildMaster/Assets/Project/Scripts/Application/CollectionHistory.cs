using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    // Discovery and build history are independent of claimed rewards.
    public sealed class CollectionHistory
    {
        public HashSet<ContentId> NamedItems { get; } = new HashSet<ContentId>();
        public HashSet<ContentId> ChosenPowers { get; } = new HashSet<ContentId>();
        public HashSet<ContentId> BossPowers { get; } = new HashSet<ContentId>();
        public List<string> Builds { get; } = new List<string>();
        public long NamedFinds;
        public CollectionHistory Copy()
        {
            var copy = new CollectionHistory { NamedFinds = NamedFinds };
            copy.NamedItems.UnionWith(NamedItems); copy.ChosenPowers.UnionWith(ChosenPowers);
            copy.BossPowers.UnionWith(BossPowers); copy.Builds.AddRange(Builds); return copy;
        }
        public void ObserveFirstBoss(IEnumerable<ContentId> powers)
        {
            if (Builds.Count >= 8) return;
            var current = new HashSet<string>(powers.Select(p => p.Value), StringComparer.Ordinal);
            foreach (var previous in Builds)
            {
                var difference = new HashSet<string>(current, StringComparer.Ordinal);
                difference.SymmetricExceptWith(previous.Length == 0 ? Array.Empty<string>() : previous.Split('|'));
                if (difference.Count < 2) return;
            }
            Builds.Add(string.Join("|", current.OrderBy(p => p, StringComparer.Ordinal)));
        }
    }

    [Serializable] public sealed class CollectionHistoryDto
    {
        public string[] namedItems, chosenPowers, bossPowers, builds;
        public long namedFinds;
        public static CollectionHistoryDto From(CollectionHistory h) => new CollectionHistoryDto {
            namedItems=h.NamedItems.OrderBy(x=>x).Select(x=>x.Value).ToArray(),
            chosenPowers=h.ChosenPowers.OrderBy(x=>x).Select(x=>x.Value).ToArray(),
            bossPowers=h.BossPowers.OrderBy(x=>x).Select(x=>x.Value).ToArray(), builds=h.Builds.ToArray(), namedFinds=h.NamedFinds };
        public CollectionHistory Restore(ContentCatalog catalog)
        {
            if(namedItems==null||chosenPowers==null||bossPowers==null||builds==null||namedFinds<0||builds.Length>8)
                throw new InvalidOperationException("Invalid collection history.");
            var h=new CollectionHistory {NamedFinds=namedFinds};
            void Add(string[] source,HashSet<ContentId> target,bool items=false)
            {foreach(var value in source){var id=new ContentId(value);if(!target.Add(id)||(items?!CollectionRules.IsNamedItem(id):!catalog.Powers.ContainsKey(id)))throw new InvalidOperationException("Invalid collection discovery.");}}
            Add(namedItems,h.NamedItems,true);Add(chosenPowers,h.ChosenPowers);Add(bossPowers,h.BossPowers);
            if(namedFinds<h.NamedItems.Count)throw new InvalidOperationException("Invalid named item count.");
            foreach(var build in builds)
            {
                if(build==null)throw new InvalidOperationException("Missing collection build.");
                var ids=build.Length==0?Array.Empty<ContentId>():build.Split('|').Select(x=>new ContentId(x)).ToArray();
                if(ids.Distinct().Count()!=ids.Length||ids.Any(x=>!catalog.Powers.ContainsKey(x)))throw new InvalidOperationException("Unknown collection build power.");
                int count=h.Builds.Count;h.ObserveFirstBoss(ids);
                if(h.Builds.Count!=count+1||h.Builds[count]!=build)throw new InvalidOperationException("Invalid collection build history.");
            }
            return h;
        }
    }

    // Encounter-local achievements, copied/serialized with the combat transaction.
    public sealed class CollectionCombatRecord
    {
        public long StartedAt, DownedMicros;
        public int Dodges, Blocks, Streak, BestStreak;
        public ulong StreakTarget;
        public bool Died, LowHpFinisher;
        public GameNumber HpLost;
        public CollectionCombatRecord Copy() => (CollectionCombatRecord)MemberwiseClone();
        public void Attack(ActorState attacker, ActorState target, BasicAttackResult attack, bool ordinary)
        {
            if(attacker.IsHero && ordinary)
            {
                if(StreakTarget!=target.InstanceId){Streak=0;StreakTarget=target.InstanceId;}
                Streak=attack.Hit?Math.Min(20,Streak+1):0;
                BestStreak=Math.Max(BestStreak,Streak);
                if(attack.Hit && attack.Damage.FinalHp.IsZero)
                    LowHpFinisher=attacker.Hp.Multiply(GameNumber.FromInt64(10)).CompareTo(attacker.MaxHp)<0;
            }
            if(!attacker.IsHero && target.IsHero)
            {
                if(!attack.Hit)Dodges=Math.Min(10,Dodges+1);
                else if(!attack.Damage.FinalHp.IsZero && !attack.RolledDamage.IsZero &&
                    attack.Damage.ResolvedDamage.Multiply(GameNumber.FromInt64(2)).CompareTo(attack.RolledDamage)<=0)
                    Blocks=Math.Min(20,Blocks+1);
            }
        }
    }
    [Serializable] public sealed class CollectionCombatDto
    {
        public long startedAt, downedMicros;
        public int dodges, blocks, streak, bestStreak;
        public string streakTarget;
        public bool died, lowHpFinisher;
        public NumberDto hpLost;
        public static CollectionCombatDto From(CollectionCombatRecord r)=>new CollectionCombatDto {
            startedAt=r.StartedAt,downedMicros=r.DownedMicros,dodges=r.Dodges,blocks=r.Blocks,streak=r.Streak,bestStreak=r.BestStreak,
            streakTarget=r.StreakTarget.ToString(System.Globalization.CultureInfo.InvariantCulture),died=r.Died,lowHpFinisher=r.LowHpFinisher,
            hpLost=new NumberDto {coefficient=r.HpLost.Coefficient.ToString(System.Globalization.CultureInfo.InvariantCulture),exponent=r.HpLost.Exponent.ToString(System.Globalization.CultureInfo.InvariantCulture)} };
        public CollectionCombatRecord Restore(long now)
        {
            if(startedAt<0||startedAt>now||downedMicros<0||downedMicros>now-startedAt||dodges<0||dodges>10||blocks<0||blocks>20||streak<0||streak>bestStreak||bestStreak>20||hpLost==null)
                throw new InvalidOperationException("Invalid collection combat record.");
            var loss=GameNumber.ParseCanonical(hpLost.coefficient,hpLost.exponent);
            if(loss.CompareTo(GameNumber.Zero)<0)throw new InvalidOperationException("Invalid HP loss.");
            return new CollectionCombatRecord {StartedAt=startedAt,DownedMicros=downedMicros,Dodges=dodges,Blocks=blocks,Streak=streak,BestStreak=bestStreak,
                StreakTarget=ulong.Parse(streakTarget,System.Globalization.CultureInfo.InvariantCulture),Died=died,LowHpFinisher=lowHpFinisher,HpLost=loss};
        }
    }
}
