"""CE10 reference-composed Location03 staging; no source/generator writes."""
import argparse
import hashlib
import json
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Docs/ContentExpansion/Staging/CE10/Location03.json"
WORLD = "Docs/ContentExpansion/Fixtures/CE03/location-03.json"
ITEM = "Docs/ContentExpansion/Staging/CE08/I003.json"
LEDGER = "Docs/Content/World_01_04_Ledger.json"
def read(path):
    return json.loads((ROOT / path).read_text(encoding="utf-8-sig"))
def build():
    world, item, ledger = read(WORLD), read(ITEM), read(LEDGER)["locations"][2]
    assert world["location"]["id"] == ledger["id"] == "location-03"
    profiles = {p["encounterId"]: p for p in world["profiles"]}
    stage8 = {p["encounterId"] for p in item["encounterRewardProfiles"]}
    extra = []
    for encounter in world["encounters"]:
        eid = encounter["id"]
        if eid in stage8:
            continue
        boss = eid == world["boss"]["encounterId"]
        extra.append({"encounterId": eid, "rolls": [{
            "lootTableId": "location-03.procedural", "chance": 1 if boss else .2,
            "rollCount": 1, "itemLevel": 210 if boss else profiles[eid]["itemLevel"],
            "procedural": True, "rarityWeights": [0,0,60,30,9,1] if boss else [60,25,10,4,.9,.1]}]})
    role_assets = []
    for role in world["labels"]["roles"]:
        actors = [e["id"] for e in world["enemies"] if e["role"] == role["code"]]
        role_assets.append({"role": role["code"], "labels": role, "enemyIds": actors,
            "assetKey": "location-03.role-" + role["code"], "assetPath": None,
            "status": "CE15 supply / CE16 bind", "reuse": world["art"]["reuse"]})
    inputs = [WORLD, ITEM, LEDGER, "Docs/ContentExpansion/Staging/CE09/Location02.json"]
    return {"format": "IBM.CE10.LocationPackage.v1", "contentId": "location-03",
        "sourceContract": "Docs/Content/Locations_02_04.md", "worldFixture": WORLD,
        "itemFragment": ITEM, "powerFragments": [], "upstreamPackage": inputs[3],
        "inputHashes": [{"path": p, "canonicalLfSha256": hashlib.sha256((ROOT/p).read_bytes().replace(b"\r\n",b"\n")).hexdigest()} for p in inputs],
        "composition": {"worldRecords": "CE03 location/stages/encounters/enemies/bossCycles/profiles/navigation/progressRewards",
            "stage8": "CE08 I003 effects/item/lootTables/encounterRewardProfiles (10), do not duplicate",
            "milestones": "CE03 location.milestones D151/P15 and D201/P87 choices; no duplicate insertion",
            "fallback": "CombatMath.Baseline with compiled BalanceCatalog; authored primaries unchanged",
            "publication": "CE12 only; progress EXP and production access binding CE12/CE13"},
        "counts": {"ordinaryStages": 10, "ordinaryProfiles": 100, "ordinaryActors": 310, "bosses": 1,
            "additionalRewardProfiles": len(extra), "importedStage8RewardProfiles": len(stage8)},
        "encounterRewardProfiles": extra, "labels": world["labels"],
        "artIndex": {"location": {"labels": world["labels"]["location"], "theme": world["art"], "backgroundAsset": None},
            "roles": role_assets, "boss": {"enemyId": world["boss"]["enemyId"], "cycleId": world["boss"]["cycleId"],
                "labels": world["labels"]["boss"], "assetKey": "location-03.boss", "assetPath": None,
                "status": "CE15 supply / CE16 bind"}}}
def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--check", action="store_true"); args = ap.parse_args()
    expected = (json.dumps(build(), ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    if args.check:
        assert OUT.read_bytes().replace(b"\r\n", b"\n") == expected, "CE10 package differs; regenerate"
        print("CE10 package byte parity: PASS")
    else:
        OUT.parent.mkdir(parents=True, exist_ok=True); OUT.write_bytes(expected)
        print("CE10 Location03 package written")
if __name__ == "__main__": main()
