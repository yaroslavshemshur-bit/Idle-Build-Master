using System;

namespace IBM.Presentation.UI
{
    // Presentation-only admission: one UI voice and three combat voices, no queued replay.
    public sealed class AudioCueLimiter
    {
        public const int VoiceCount = 4;
        readonly double[] busyUntil = new double[VoiceCount];
        readonly double[] nextCue = new double[5];
        double nextCombat;
        public int Acquire(string id, double now, double duration)
        {
            int cue = id == "ui.click" ? 0 : id == "hit" ? 1 : id == "hero.hit" ? 2 : id == "ui.confirm" ? 3 : id == "ui.reject" ? 4 : -1;
            if (cue < 0 || double.IsNaN(now) || double.IsInfinity(now) || now < 0 || duration <= 0 || double.IsNaN(duration) || double.IsInfinity(duration)) return -1;
            if (now < nextCue[cue]) return -1;
            bool combat = cue == 1 || cue == 2;
            if (combat && now < nextCombat) return -1;
            int slot = 0;
            if (combat)
            {
                slot = -1;
                for (int i = 1; i < VoiceCount; i++) if (busyUntil[i] <= now) { slot = i; break; }
                if (slot < 0) return -1;
                nextCombat = now + .12;
            }
            // Confirm/reject can replace the quiet click in the reserved UI voice.
            else if (cue == 0 && busyUntil[0] > now) return -1;
            busyUntil[slot] = now + duration;
            nextCue[cue] = now + (cue == 0 ? .055 : cue == 1 ? .16 : cue == 2 ? .28 : .18);
            return slot;
        }
        public void Clear()
        {
            Array.Clear(busyUntil, 0, busyUntil.Length);
            Array.Clear(nextCue, 0, nextCue.Length);
            nextCombat = 0;
        }
    }
}
