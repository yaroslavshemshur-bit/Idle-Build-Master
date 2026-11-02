import unittest
import ce12_handoff as handoff


class HandoffTests(unittest.TestCase):
    def setUp(self):
        self.data = handoff.build()

    def test_exact_28_progress_thresholds_and_factors(self):
        rows = self.data["progressEntitlements"]
        self.assertEqual([p["depth"] for p in rows], list(range(10, 281, 10)))
        for tier, row in enumerate(rows, 1):
            self.assertEqual(row["tier"], tier)
            self.assertEqual(row["exactApprovedFactor"], f"{100+tier}e-2")
            self.assertIsNone(row["runtimeMilestoneKind"])
            self.assertEqual(row["grantBinding"], "CE13")

    def test_all_400_source_ids_map_to_unique_runtime_encounters(self):
        rows = self.data["sourceProfileMappings"]
        self.assertEqual(len(rows), 400)
        self.assertEqual(len({p["sourceProfileId"] for p in rows}), 400)
        self.assertEqual(len({p["encounterId"] for p in rows}), 400)

    def test_compression_crossing_uses_actual_selected_source(self):
        for row in self.data["progressEntitlements"]:
            point = row["point"]
            stage, slot = divmod(point-1, 10)
            for crossing in row["crossingByRequiredCount"]:
                required = crossing["required"]
                samples = [(10*i+required-1)//required for i in range(1, required+1)]
                expected = min(p for p in samples if p >= slot+1)
                self.assertEqual(crossing["selectedSourceSlot"], expected)
                self.assertTrue(crossing["encounterId"].endswith(f"{stage*10+expected:03}"))

    def test_achievement_and_item_mappings_are_complete_and_not_wired(self):
        self.assertEqual(len(self.data["achievementMappings"]), 12)
        self.assertEqual(len(self.data["namedItemMappings"]), 3)
        self.assertEqual(len(self.data["bossMappings"]), 4)
        self.assertFalse(self.data["runtimeBinding"])
        for item in self.data["namedItemMappings"]:
            self.assertEqual(len(item["sourceProfiles"]), 10)

    def test_checked_in_bytes_are_reproducible(self):
        self.assertEqual(handoff.OUTPUT.read_bytes(), handoff.encoded())


if __name__ == "__main__":
    unittest.main()
