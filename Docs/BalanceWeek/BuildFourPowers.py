"""Generate an experimental catalog for --catalog. Run from the repository root."""
import re
import argparse
from pathlib import Path

base = Path("Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Content/Authoring/GameContent.asset")
catalog = base.read_text(encoding="utf-8")
parser = argparse.ArgumentParser()
parser.add_argument("--tuned", action="store_true")
tuned = parser.parse_args().tuned

def record(key):
    return re.compile(r"(?m)(^  - id: " + re.escape(key) + r"\n)((?:    .*\n)+)")

def effect(template, **values):
    body = record(template).search(catalog)[2]
    for key, value in values.items():
        body, count = re.subn(r"(?m)^( +" + key + r": )[^\n]+", lambda m: m[1] + str(value), body)
        assert count == 1, key
    return body

# source -> target conversion; the oath slot pays the cost instead of its school bonus.
for power, source, target, coeff, exponent, penalty in [
    ("P033", 7, 5, 15, -1, 9),    # block -> max damage, half evasion
    ("P052", 11, 4, 20 if tuned else 2, 0, 7),     # regeneration -> min damage, half block
    ("P067", 9, 8, 6 if tuned else 75, 0 if tuned else -2, 6),    # evasion -> accuracy, half HP
    ("P093", 8, 5, 4, 0 if tuned else -1, 9),     # accuracy -> max damage, half evasion
]:
    for suffix, body in [
        ("art", effect("P017.min", sourceStat=source, statTarget=target, coefficient=coeff, exponent=exponent)),
        ("oath", effect("P018.ev", statTarget=penalty)),
    ]:
        catalog, count = record(power + "." + suffix).subn(lambda m: m[1] + body, catalog)
        assert count == 1, power

out = Path("Tools/Bots/results") / ("four-powers-tuned.asset" if tuned else "four-powers.asset")
out.parent.mkdir(parents=True, exist_ok=True)
out.write_text(catalog, encoding="utf-8")
