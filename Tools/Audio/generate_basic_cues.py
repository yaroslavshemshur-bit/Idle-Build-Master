"""Original CE23 procedural SFX. Standard-library only, deterministic 44.1 kHz mono PCM.
No sampled recordings, third-party works or external licenses. Run from repository root.
"""
import math, random, struct, wave, hashlib, json
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Audio/Basic"
RATE = 44100

def render(name, duration, seed, tone, decay, noise=0, second=0):
    rng = random.Random(seed)
    values = []
    smooth = 0.0
    for i in range(round(duration * RATE)):
        t = i / RATE
        attack = min(1, t / .004)
        release = min(1, (duration - t) / .025)
        env = attack * release * math.exp(-decay * t)
        smooth = .78 * smooth + .22 * rng.uniform(-1, 1)
        phase = 2 * math.pi * (tone * t - tone * .16 * t * t / duration)
        value = .18 * env * (math.sin(phase) + .25 * math.sin(phase * 2.01) + noise * smooth)
        if second:
            delay = .055
            if t > delay:
                u = t - delay
                value += .11 * min(1, u/.004) * release * math.exp(-decay*u) * math.sin(2*math.pi*second*u)
        values.append(value)
    pcm = b"".join(struct.pack("<h", round(max(-.9, min(.9, v)) * 32767)) for v in values)
    path = OUT / (name + ".wav")
    with wave.open(str(path), "wb") as stream:
        stream.setnchannels(1); stream.setsampwidth(2); stream.setframerate(RATE); stream.writeframes(pcm)
    return dict(file=path.name, frames=len(values), seconds=len(values)/RATE,
                peak=round(max(map(abs, values)), 6), sha256=hashlib.sha256(path.read_bytes()).hexdigest())

def main():
    OUT.mkdir(parents=True, exist_ok=True)
    records = [render("ui_click", .085, 23, 830, 48),
               render("enemy_hit", .145, 24, 180, 25, 1.5),
               render("hero_hit", .18, 25, 112, 22, 1.2),
               render("ui_confirm", .24, 26, 660, 13, second=990),
               render("ui_reject", .20, 27, 280, 18, second=210)]
    report = ROOT / "Docs/ContentExpansion/Evidence/CE23"
    report.mkdir(parents=True, exist_ok=True)
    (report / "AudioManifest.json").write_text(json.dumps(records, indent=2)+"\n", encoding="utf-8")
    print(json.dumps(records, indent=2))

if __name__ == "__main__": main()
