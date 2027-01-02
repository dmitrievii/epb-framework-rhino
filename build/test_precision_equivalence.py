import unittest

from build.precision_equivalence import compare, tolerance, ulps


class PrecisionEquivalenceTests(unittest.TestCase):
    def test_sub_ulp_arithmetic_noise_is_detected_and_classified(self):
        rows = compare({"kWh": 30197.611989034012}, {"kWh": 30197.611989034005})
        self.assertEqual(rows[0]["kind"], "NUMERIC")
        self.assertTrue(rows[0]["noiseCandidate"])
        self.assertLessEqual(rows[0]["ulps"], 64)

    def test_meaningful_physical_error_is_not_noise(self):
        rows = compare({"kWh": 30197.611989034012}, {"kWh": 30197.7})
        self.assertFalse(rows[0]["noiseCandidate"])
        self.assertGreater(rows[0]["relative"], tolerance(30197.6, 30197.7)[1])

    def test_serialization_and_structure_remain_distinct(self):
        self.assertEqual(compare({"x": "1.0"}, {"x": "1.00"})[0]["kind"], "SERIALIZATION")
        self.assertEqual(compare({"x": 1}, {"y": 1})[0]["kind"], "STRUCTURAL")

    def test_zero_and_sign_are_safe(self):
        self.assertEqual(ulps(0.0, -0.0), 0)
        self.assertTrue(compare({"x": 0.0}, {"x": 1e-9})[0]["kind"] == "NUMERIC")


if __name__ == "__main__":
    unittest.main()
