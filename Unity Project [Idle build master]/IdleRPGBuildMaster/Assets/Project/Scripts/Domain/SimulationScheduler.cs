using System;
using System.Collections.Generic;

namespace IBM.Domain
{
    public enum ScheduledEventKind { Attack, EffectExpire, PeriodicTick, BossTransition, Revive, PetBoundary }
    public enum AdvanceStatus { ReachedTarget, Yielded, Faulted }

    public readonly struct ScheduledEvent : IComparable<ScheduledEvent>
    {
        public SimTime Due { get; }
        public int PhasePriority { get; }
        public ulong Sequence { get; }
        public ScheduledEventKind Kind { get; }
        public InstanceId Owner { get; }
        public long OwnerRevision { get; }
        public ContentId DefinitionId { get; }
        public ScheduledEvent(SimTime due, int phasePriority, ulong sequence, ScheduledEventKind kind,
            InstanceId owner, long ownerRevision, ContentId definitionId)
        {
            Due = due; PhasePriority = phasePriority; Sequence = sequence;
            Kind = kind; Owner = owner; OwnerRevision = ownerRevision; DefinitionId = definitionId;
        }
        public int CompareTo(ScheduledEvent other)
        {
            int result = Due.CompareTo(other.Due);
            if (result != 0) return result;
            result = PhasePriority.CompareTo(other.PhasePriority);
            return result != 0 ? result : Sequence.CompareTo(other.Sequence);
        }
    }

    public readonly struct AdvanceResult
    {
        public AdvanceStatus Status { get; }
        public SimTime ReachedTime { get; }
        public int ProcessedEvents { get; }
        public string Diagnostic { get; }
        public AdvanceResult(AdvanceStatus status, SimTime reachedTime, int processedEvents, string diagnostic)
        { Status = status; ReachedTime = reachedTime; ProcessedEvents = processedEvents; Diagnostic = diagnostic; }
    }

    public interface IScheduledEventHandler
    {
        void AdvanceContinuous(SimTime from, SimTime to);
        void Handle(ScheduledEvent scheduled, SimulationScheduler scheduler);
    }

    public interface IScheduledBoundary { bool StopRequested { get; } }

    public interface IContinuousStepBoundary
    {
        SimTime LimitContinuousStep(SimTime from, SimTime to);
    }

    // Mechanics choose phase priorities; this scheduler only guarantees stable key ordering.
    public sealed class SimulationScheduler
    {
        private readonly List<ScheduledEvent> _heap = new List<ScheduledEvent>();
        private ulong _nextSequence;
        public SimTime Now { get; private set; }
        public ulong NextSequence => _nextSequence;
        public int PendingCount => _heap.Count;
        public bool HasPending(Predicate<ScheduledEvent> match) => _heap.Exists(match);

        public SimulationScheduler(SimTime now, ulong nextSequence = 1)
        {
            if (nextSequence == 0) throw new ArgumentOutOfRangeException(nameof(nextSequence));
            Now = now; _nextSequence = nextSequence;
        }

        public ScheduledEvent Schedule(SimTime due, int phasePriority, ScheduledEventKind kind,
            InstanceId owner, long ownerRevision, ContentId definitionId)
        {
            if (due.CompareTo(Now) < 0) throw new ArgumentOutOfRangeException(nameof(due), "Cannot schedule into the past.");
            if (_nextSequence == ulong.MaxValue) throw new OverflowException("Scheduler sequence exhausted.");
            var entry = new ScheduledEvent(due, phasePriority, _nextSequence++, kind, owner, ownerRevision, definitionId);
            Push(entry);
            return entry;
        }

        public AdvanceResult AdvanceTo(SimTime target, int maxEvents, IScheduledEventHandler handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (target.CompareTo(Now) < 0) throw new ArgumentOutOfRangeException(nameof(target));
            if (maxEvents <= 0) throw new ArgumentOutOfRangeException(nameof(maxEvents));
            int processed = 0;
            var continuousBoundary = handler as IContinuousStepBoundary;
            var encounterBoundary = handler as IScheduledBoundary;
            while (true)
            {
                bool eventDue = _heap.Count > 0 && _heap[0].Due.CompareTo(target) <= 0;
                if (eventDue && processed >= maxEvents)
                    return new AdvanceResult(AdvanceStatus.Yielded, Now, processed, "SimulationBacklog");

                var next = eventDue ? _heap[0].Due : target;
                if (Now.CompareTo(next) < 0)
                {
                    var end = continuousBoundary?.LimitContinuousStep(Now, next) ?? next;
                    if (end.CompareTo(Now) <= 0 || end.CompareTo(next) > 0)
                        throw new InvalidOperationException("Continuous step must advance within its time window.");
                    var from = Now;
                    Now = end;
                    // Advance before dequeuing so a state transition can suspend even an event due now.
                    handler.AdvanceContinuous(from, end);
                }
                else if (eventDue)
                {
                    handler.Handle(Pop(), this);
                    processed++;
                }
                else
                    return new AdvanceResult(AdvanceStatus.ReachedTarget, Now, processed, "");

                if (encounterBoundary?.StopRequested == true)
                    return new AdvanceResult(AdvanceStatus.Yielded, Now, processed, "EncounterBoundary");
            }
        }

        public ScheduledEvent[] CapturePending()
        {
            var copy = _heap.ToArray();
            Array.Sort(copy);
            return copy;
        }

        // Suspended events keep their original keys and are absent from the active heap.
        // They can be resumed after a known pause duration without consuming new sequence IDs.
        public ScheduledEvent[] SuspendPending(Func<ScheduledEvent, bool> predicate)
        {
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            var pending = CapturePending();
            _heap.Clear();
            var suspended = new List<ScheduledEvent>();
            foreach (var entry in pending)
            {
                if (predicate(entry)) suspended.Add(entry);
                else Push(entry);
            }
            return suspended.ToArray();
        }

        public void ResumePending(IReadOnlyList<ScheduledEvent> suspended, SimDuration delay)
        {
            if (suspended == null) throw new ArgumentNullException(nameof(suspended));
            var keys = new HashSet<ulong>();
            foreach (var entry in _heap) keys.Add(entry.Sequence);
            foreach (var entry in suspended)
            {
                if (entry.Sequence == 0 || entry.Sequence >= _nextSequence || !keys.Add(entry.Sequence) ||
                    entry.Due.Add(delay).CompareTo(Now) < 0)
                    throw new ArgumentException("Invalid suspended scheduler entry.", nameof(suspended));
            }
            foreach (var entry in suspended)
                Push(new ScheduledEvent(entry.Due.Add(delay), entry.PhasePriority, entry.Sequence,
                    entry.Kind, entry.Owner, entry.OwnerRevision, entry.DefinitionId));
        }

        // Used by explicit clock policies such as freezing enemy clocks during hero downed time.
        public void ShiftPending(Func<ScheduledEvent, bool> predicate, SimDuration delay)
        {
            if (predicate == null) throw new ArgumentNullException(nameof(predicate));
            if (delay.Microseconds == 0) return;
            var pending = CapturePending();
            _heap.Clear();
            foreach (var entry in pending)
            {
                var shifted = predicate(entry)
                    ? new ScheduledEvent(entry.Due.Add(delay), entry.PhasePriority, entry.Sequence,
                        entry.Kind, entry.Owner, entry.OwnerRevision, entry.DefinitionId)
                    : entry;
                Push(shifted);
            }
        }

        public static SimulationScheduler Restore(SimTime now, ulong nextSequence, IReadOnlyList<ScheduledEvent> pending)
        {
            var scheduler = new SimulationScheduler(now, nextSequence);
            var keys = new HashSet<ulong>();
            foreach (var entry in pending)
            {
                if (entry.Due.CompareTo(now) < 0 || entry.Sequence == 0 || entry.Sequence >= nextSequence || !keys.Add(entry.Sequence))
                    throw new ArgumentException("Invalid persisted scheduler entry.", nameof(pending));
                scheduler.Push(entry);
            }
            return scheduler;
        }

        private void Push(ScheduledEvent entry)
        {
            int child = _heap.Count;
            _heap.Add(entry);
            while (child > 0)
            {
                int parent = (child - 1) / 2;
                if (_heap[parent].CompareTo(entry) <= 0) break;
                _heap[child] = _heap[parent]; child = parent;
            }
            _heap[child] = entry;
        }

        private ScheduledEvent Pop()
        {
            var result = _heap[0];
            int last = _heap.Count - 1;
            var replacement = _heap[last];
            _heap.RemoveAt(last);
            if (last == 0) return result;
            int parent = 0;
            while (true)
            {
                int left = parent * 2 + 1;
                if (left >= _heap.Count) break;
                int right = left + 1;
                int best = right < _heap.Count && _heap[right].CompareTo(_heap[left]) < 0 ? right : left;
                if (_heap[best].CompareTo(replacement) >= 0) break;
                _heap[parent] = _heap[best]; parent = best;
            }
            _heap[parent] = replacement;
            return result;
        }
    }
}
