"""Scoped process regressions. Uses saved reports; launches no simulation or Unity."""
import copy
import hashlib
import json
import pathlib
import subprocess
import uuid

root = pathlib.Path(__file__).resolve().parents[2]
bots = root / "Tools/Bots"
output = bots / "results" / ("summary-check-" + uuid.uuid4().hex)
output.mkdir(parents=True)
dll = bots / "bin/Debug/net9.0/Bots.dll"
sample = json.loads((bots / "Evidence/sample/report.json").read_text(encoding="utf-8-sig"))
early = bots / "Evidence/Management/early-watchdog-report.json"
results = []


def fixture(name, report):
    path = output / (name + ".json")
    path.write_text(json.dumps(report), encoding="utf-8")
    return path


def check(name, files, valid=True, contains=(), excludes=()):
    run = subprocess.run(["dotnet", str(dll), "summarize", *map(str, files)],
                         cwd=root, capture_output=True, text=True, timeout=15)
    passed = (run.returncode == (0 if valid else 1)
              and all(text in run.stdout for text in contains)
              and all(text not in run.stdout for text in excludes)
              and (valid or (not run.stdout and "Invalid report" in run.stderr)))
    results.append(dict(name=name, passed=passed, exit=run.returncode,
                        stdout=run.stdout, stderr=run.stderr))
    print(("PASS " if passed else "FAIL ") + name)


success = fixture("success", sample)
error = copy.deepcopy(sample)
error.pop("deterministicDigest")
error["result"] = {"Stop": "error", "Error": "injected read failure"}
error_file = fixture("error-no-observations", error)
check("early loading watchdog", [early], contains=("total=1, completedHorizonOrWorld=0, interrupted=1", "observationsUnknown=1", "incomplete; isolated report"), excludes=("conditional median",))
check("error without milestones or digest", [error_file], contains=("interrupted=1", "observationsUnknown=1", "provenance=confirmed"), excludes=("conditional median",))
check("mixed successful and interrupted confirmed runs", [success, error_file], contains=("total=2, completedHorizonOrWorld=1, interrupted=1", "reached=1/2, unknownOrCensored=1", "conditional median=394, range=[394,394]", "observationsUnknown=1"), excludes=("range=[0,",))
check("mixed early partial remains isolated", [success, early], contains=("All reports: total=2, completedHorizonOrWorld=1, interrupted=1", "incomplete; isolated report", "reached=1/1"), excludes=("reached=1/2",))
checkpoint = copy.deepcopy(error)
checkpoint["result"] = {"Stop": "wall_limit", "Milestones": {"feature:reset": 400000000}, "VirtualMicroseconds": 400000000}
checkpoint["partialDataProvenance"] = {"Hashes": checkpoint.pop("dataHashes"), "Versions": checkpoint.pop("versions"), "contentHash": checkpoint.pop("contentHash"), "balanceHash": checkpoint.pop("balanceHash")}
check("observed watchdog checkpoint joins matching experiment", [success, fixture("checkpoint", checkpoint)], contains=("reached=2/2, unknownOrCensored=0, conditional median=397, range=[394,400]",))
incomplete = copy.deepcopy(error)
incomplete["versions"].pop("Rng")
incomplete_file = fixture("incomplete-version", incomplete)
check("incomplete versions do not pool even with each other", [success, incomplete_file, incomplete_file], contains=("incomplete-report-2", "incomplete-report-3", "reached=1/1"), excludes=("reached=1/3",))
missing_hash = copy.deepcopy(error)
missing_hash["dataHashes"].pop(next(iter(missing_hash["dataHashes"])))
check("partial asset manifest stays isolated", [success, fixture("missing-hash", missing_hash)], contains=("incomplete; isolated report", "reached=1/1"))
nulls = copy.deepcopy(error)
nulls["result"]["Milestones"] = None
check("explicit null observations remain unknown", [fixture("nulls", nulls)], contains=("observationsUnknown=1",), excludes=("conditional median",))
for name, mutate in [
    ("unknown stop", lambda x: x["result"].update(Stop="finished-maybe")),
    ("negative milestone", lambda x: x["result"]["Milestones"].update(bad=-1)),
    ("string observations", lambda x: x["result"].update(Milestones="unavailable")),
    ("missing successful digest", lambda x: x.pop("deterministicDigest")),
    ("missing successful observations", lambda x: x["result"].pop("Milestones")),
    ("malformed version", lambda x: x["versions"].update(Rng="one")),
    ("invalid source hash", lambda x: x["provenance"].update(sourceHash="bad")),
    ("invalid config", lambda x: x["config"].update(Strategy="unknown")),
    ("incomplete config", lambda x: x["config"].pop("Seed")),
    ("missing observation time", lambda x: x["result"].pop("VirtualMicroseconds")),
]:
    bad = copy.deepcopy(sample)
    mutate(bad)
    check(name, [success, fixture(name.replace(" ", "-"), bad)], valid=False)
duplicate = output / "duplicate.json"
duplicate.write_text(json.dumps(error)[:-1] + ',"result":{"Stop":"error"}}', encoding="utf-8")
check("duplicate result rejected", [duplicate], valid=False)
broken = output / "broken.json"
broken.write_text('{"config":', encoding="utf-8")
check("broken JSON rejected", [broken], valid=False)

# CE17 report-only fixtures; no engine or campaign is launched here.
ce17 = copy.deepcopy(sample)
ce17["labFormat"] = 2
ce17["config"].update(CampaignGoal="account_lifecycle", PostWorldAction="wait",
                      TimeService="unavailable", AdService="unavailable", DailyClaims=False,
                      CarrySlots=0, UseCarryAd=False, UseOfflineAd=False, ResetOnlyAfterWorld=False,
                      FarmStage="", ShopPriority=[], ResetUpgradePriority=[])
ce17.update(collectionRules=2, resetTuningHash="D" * 64, shopSignature="synthetic-lab-shop",
            shopSignatureHash=hashlib.sha256(b"synthetic-lab-shop").hexdigest(),
            catalogTargets=["power-eligible:P025", "stage:location-04.boss"])
ce17["result"].update(MetricsObserved=True, ShopPurchases=0, ResetUpgradePurchases=0, FarmCommands=0,
                      GuaranteedSelected=0, IdleMicroseconds=0,
                      Services={"dailyClaims": None, "offlineSettlements": 0,
                                "offlineClears": 0, "verifiedLabAds": None})
ce17["result"]["Final"]["progressExpTier"] = 0
current = fixture("ce17-known-zero", ce17)
check("CE17 declared but unreached target stays censored", [current],
      contains=("power-eligible:P025: reached=0/1, unknownOrCensored=1, conditional median/range=unavailable",))
check("CE17 zero differs from unavailable service", [current],
      contains=("metric:ShopPurchases: known=1/1, knownZero=1, unknown=0, sumKnown=0",
                "metric:Services.dailyClaims: known=0/1, knownZero=0, unknown=1"))
partial17 = copy.deepcopy(ce17)
partial17["result"] = {"Stop": "wall_limit"}
check("CE17 partial metrics remain unknown", [current, fixture("ce17-partial", partial17)],
      contains=("known=1/2, knownZero=1, unknown=1", "reached=0/2, unknownOrCensored=2"))
missing17 = copy.deepcopy(ce17)
missing17["config"].pop("TimeService")
check("CE17 config needs explicit service policy", [fixture("ce17-missing-service", missing17)], valid=False)
metadata17 = copy.deepcopy(ce17)
metadata17.pop("resetTuningHash")
check("CE17 missing rule metadata isolated", [current, fixture("ce17-incomplete", metadata17)],
      contains=("incomplete; isolated report",), excludes=("reached=0/2",))
other17 = copy.deepcopy(ce17)
other17["shopSignature"] = "other-lab-shop"
other17["shopSignatureHash"] = hashlib.sha256(b"other-lab-shop").hexdigest()
check("CE17 different shop signature never pooled", [current, fixture("ce17-other-shop", other17)],
      excludes=("reached=0/2",))
negative17 = copy.deepcopy(ce17)
negative17["result"]["FarmCommands"] = -1
check("CE17 negative counters rejected", [fixture("ce17-negative", negative17)], valid=False)
invalid_tier = copy.deepcopy(ce17)
invalid_tier["result"]["Final"]["progressExpTier"] = 29
check("CE17 invalid Progress marker rejected", [fixture("ce17-invalid-tier", invalid_tier)], valid=False)
premature = copy.deepcopy(ce17)
premature["result"]["Stop"] = "authored_world_complete"
check("CE17 world boundary does not complete account goal", [fixture("ce17-account-world-stop", premature)],
      contains=("completedHorizonOrWorld=0, interrupted=1",))
premature["config"]["CampaignGoal"] = "first_world_complete"
check("CE17 world boundary completes first-world goal", [fixture("ce17-first-world-stop", premature)],
      contains=("completedHorizonOrWorld=1, interrupted=0",))
short_horizon = copy.deepcopy(ce17)
short_horizon["config"]["VirtualSeconds"] += 1
check("CE17 false horizon completion rejected", [fixture("ce17-short-horizon", short_horizon)], valid=False)
evidence = {"command": "python Tools/Bots/verify_summary.py",
            "sourceFilesSha256": {name: hashlib.sha256((bots / name).read_bytes()).hexdigest() for name in ("Program.cs", "ReportSummary.cs", "verify_summary.py")},
            "passed": sum(x["passed"] for x in results), "total": len(results), "results": results}
(output / "checks.json").write_text(json.dumps(evidence, indent=2), encoding="utf-8")
print(f'{evidence["passed"]}/{len(results)} passed; evidence: {output / "checks.json"}')
raise SystemExit(0 if all(x["passed"] for x in results) else 1)
