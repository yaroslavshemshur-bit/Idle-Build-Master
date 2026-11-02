"""Build CE13 mapping only; never edit the catalog, ledger, or runtime grants."""
import argparse
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "Docs/ContentExpansion/Staging/CE12/CE13_Handoff.json"


def read(path):
    return json.loads((ROOT / path).read_text(encoding="utf-8-sig"))


def build():
    ledger_path = "Docs/Content/World_01_04_Ledger.json"
    ledger = read(ledger_path)
    baseline = read("Docs/ContentExpansion/Fixtures/CE03/baseline-01.json")
    source_maps = list(baseline["sourceProfileMappings"])
    progress = []
    bosses = []
    sources = [ledger_path, "Docs/ContentExpansion/Fixtures/CE03/baseline-01.json"]
    for index, location in enumerate(ledger["locations"]):
        number = index + 1
        if number > 1:
            path = f"Docs/ContentExpansion/Fixtures/CE03/location-0{number}.json"
            sources.append(path)
            world = read(path)
            source_maps.extend({k: p[k] for k in ("sourceProfileId", "stageId", "encounterId")}
                               for p in world["profiles"])
            bosses.append(world["boss"])
        else:
            bosses.append({"stageId": "location-01.boss", "encounterId": "location-01.boss-encounter",
                           "grantsC003Credit": True, "rewardOncePerRun": True})
        for mi, milestone in enumerate(location["milestones"]):
            if milestone["kind"] != "progressReward":
                continue
            point = milestone["progress"]
            stage_index, slot = divmod(point - 1, 10)
            rows = []
            for required in range(1, 11):
                selected = next((10 * i + required - 1) // required
                                for i in range(1, required + 1)
                                if (10 * i + required - 1) // required >= slot + 1)
                source_progress = stage_index * 10 + selected
                rows.append({"required": required, "selectedSourceSlot": selected,
                             "encounterId": f"location-0{number}.encounter-{source_progress:03}"})
            tier = milestone["tier"]
            progress.append({"depth": milestone["depth"], "tier": tier,
                             "locationId": location["id"], "point": point,
                             "stageId": f"location-0{number}.stage-{stage_index + 1:02}",
                             "metadataKey": f"location-0{number}.progress-depth-{milestone['depth']:03}",
                             "source": f"{ledger_path}#/locations/{index}/milestones/{mi}",
                             "ledgerExpFactor": milestone["expFactor"],
                             "exactApprovedFactor": f"{100 + tier}e-2",
                             "powerUnlock": milestone.get("powerUnlock"),
                             "crossingByRequiredCount": rows,
                             "runtimeMilestoneKind": None, "grantBinding": "CE13"})
    achievements = []
    for number in range(14, 26):
        path = f"Docs/ContentExpansion/Staging/CE{'06' if number <= 19 else '07'}/P{number:03}.json"
        sources.append(path)
        fragment = read(path)
        achievements.append({"powerId": fragment["contentId"], "achievement": fragment["achievement"],
                             "parameters": fragment["balanceParameters"], "observationBinding": "CE13"})
    items = []
    for number in range(2, 5):
        path = f"Docs/ContentExpansion/Staging/CE08/I{number:03}.json"
        sources.append(path)
        fragment = read(path)
        items.append({"itemId": fragment["contentId"], "source": fragment["source"],
                      "sourceProfiles": fragment["sourceProfiles"], "claimIntegrationVerification": "CE13"})
    return {"format": "IBM.CE12.CE13Handoff.v1", "runtimeBinding": False,
            "progressGrantOrder": "After triggering battle payout, permanent once per account; no grant on decode/reset/repeat farm",
            "progressEntitlements": progress, "sourceProfileMappings": source_maps,
            "bossMappings": bosses, "achievementMappings": achievements, "namedItemMappings": items,
            "remaining": ["per-committed-action achievement observation before temporary peaks expire and before offers",
                          "opt-in cumulative committed incoming ResolvedDamage ingestion, no replay on reload",
                          "account once-only Progress EXP entitlement/grant/factor path for D10..280; preserve early rules",
                          "ordinary discovery/claim integration verification; no automatic claims or ownership"],
            "sourceHashesCanonicalLf": {p: hashlib.sha256((ROOT / p).read_text(encoding="utf-8-sig").replace("\r\n", "\n").encode()).hexdigest()
                                         for p in sources}}


def encoded():
    return (json.dumps(build(), ensure_ascii=False, indent=2) + "\n").encode("utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    data = encoded()
    if args.check:
        if not OUTPUT.exists() or OUTPUT.read_bytes() != data:
            raise SystemExit("CE12 handoff byte parity: FAIL")
        print("CE12 handoff byte parity: PASS")
    else:
        OUTPUT.parent.mkdir(parents=True, exist_ok=True)
        OUTPUT.write_bytes(data)
        print(OUTPUT.relative_to(ROOT))
