import json
import math
import unittest
from decimal import Decimal
import ce09_package as package

class CE09PackageTests(unittest.TestCase):
    def setUp(self):
        self.world=package.read(package.WORLD); self.item=package.read(package.ITEM)
        self.ledger=package.read(package.LEDGER)["locations"][1]; self.result=package.build()
    def test_reproducible_composition_without_duplicate_definitions(self):
        self.assertEqual(self.result,package.read("Docs/ContentExpansion/Staging/CE09/Location02.json"))
        self.assertNotIn("enemies",self.result);self.assertNotIn("item",self.result)
        self.assertEqual(self.result["worldFixture"],package.WORLD);self.assertEqual(self.result["itemFragment"],package.ITEM)
    def test_all_profiles_actors_primaries_roles_order_and_exp_match_ledger(self):
        enemies={e["id"]:e for e in self.world["enemies"]};encounters={e["id"]:e for e in self.world["encounters"]}
        actors=0
        def value(v):return float(Decimal(v["coefficient"])*(Decimal(10)**int(v["exponent"])))
        for stage,source_stage in zip(self.world["stages"][:10],self.ledger["stages"]):
            self.assertEqual(stage["composition"],source_stage["composition"])
            for eid,source in zip(stage["encounterIds"],source_stage["profiles"]):
                meta=next(p for p in self.world["profiles"] if p["encounterId"]==eid)
                self.assertEqual(meta["sourceProfileId"],source["id"]);self.assertEqual(meta["sourceDepth"],source["sourceDepth"])
                self.assertEqual(meta["itemLevel"],math.floor(source["sourceDepth"]))
                encounter=encounters[eid];self.assertEqual(value(encounter["expBudget"]),source["baseExp"])
                self.assertEqual(meta["perEnemyBaseExp"],source["baseExp"]/len(source["enemies"]))
                self.assertEqual(len(encounter["enemyIds"]),len(source["enemies"]))
                for actor_id,expected in zip(encounter["enemyIds"],source["enemies"]):
                    actor=enemies[actor_id];actors+=1
                    self.assertEqual(actor["role"],expected["role"]);self.assertEqual(actor["distanceFromHero"],expected["targetOrder"])
                    self.assertEqual([value(actor[k]) for k in ["strength","vitality","agility","dexterity"]],expected["stats"])
        self.assertEqual(actors,240);self.assertEqual(len(self.world["profiles"]),100);self.assertEqual(len(enemies),241)
    def test_rewards_cover_every_source_exactly_once_and_reuse_stage8(self):
        extra=self.result["encounterRewardProfiles"];stage8=self.item["encounterRewardProfiles"]
        ids=[p["encounterId"] for p in extra+stage8]
        self.assertEqual(len(ids),101);self.assertEqual(len(set(ids)),101)
        self.assertEqual(set(ids),{p["id"] for p in self.world["encounters"]})
        for r in extra:
            boss=r["encounterId"]==self.world["boss"]["encounterId"]
            self.assertEqual(r["rolls"][0]["chance"],1 if boss else .2)
            self.assertEqual(r["rolls"][0]["itemLevel"],140 if boss else next(p["itemLevel"] for p in self.world["profiles"] if p["encounterId"]==r["encounterId"]))
        self.assertEqual(self.result["counts"]["additionalRewardProfiles"],91)
    def test_boss_exact_source_values_and_cycle(self):
        boss=self.ledger["boss"];row=self.world["enemies"][-1];cycle=self.world["bossCycles"][0]
        self.assertEqual([float(Decimal(row[k]["coefficient"])*(Decimal(10)**int(row[k]["exponent"]))) for k in ["strength","vitality","agility","dexterity"]],boss["stats"])
        self.assertEqual(row["stunDurationMultiplier"],.2)
        self.assertEqual((cycle["normalDurationSeconds"],cycle["fortifyBreakHits"],cycle["exposedDurationSeconds"]),(6,12,6))
        self.assertEqual(self.world["boss"]["ratios"],[1.1,2.4,.8,1.1]);self.assertFalse(self.world["boss"]["grantsC003Credit"])
    def test_all_compression_endpoints_and_milestones(self):
        for stage in self.world["stages"][:10]:
            for case in stage["compressionCases"]:
                r=case["required"];self.assertEqual(case["sourceSlots"],[math.ceil(10*i/r) for i in range(1,r+1)]);self.assertEqual(case["sourceSlots"][-1],10)
        self.assertEqual([(m["point"],m["rewardId"]) for m in self.world["location"]["milestones"][:3]],[(14,"P011"),(28,"P012"),(43,"P013")])
        self.assertEqual(self.world["location"]["milestones"][3]["point"],44)
        for path in self.result["powerFragments"]:
            unlock=package.read(path)["unlock"]["milestone"]
            self.assertIn(unlock,self.world["location"]["milestones"])
    def test_asset_index_and_ru_en_are_complete_without_invented_paths(self):
        index=self.result["artIndex"];self.assertEqual({r["role"] for r in index["roles"]},set("BFASE"))
        ids=[i for r in index["roles"] for i in r["enemyIds"]];self.assertEqual(len(ids),240);self.assertEqual(len(set(ids)),240)
        for r in index["roles"]+[index["boss"]]:
            self.assertTrue(r["labels"]["ru"]);self.assertTrue(r["labels"]["en"]);self.assertIsNone(r["assetPath"])
        self.assertEqual(index["boss"]["enemyId"],self.world["boss"]["enemyId"])
if __name__=="__main__":unittest.main()
