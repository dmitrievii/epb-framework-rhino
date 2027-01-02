import unittest

from build.independent_normative_oracle import (
    absorption_supply,
    recovery_boundaries,
    run,
    table44_part_load,
)


class IndependentNormativeOracleTests(unittest.TestCase):
    def test_table44_executed_rating(self):
        self.assertAlmostEqual(table44_part_load(0.9999999989892385, 5889.1716, 92.92580510344536),
                               0.9989999997756105, places=12)

    def test_table44_rejects_out_of_domain(self):
        with self.assertRaises(ValueError):
            table44_part_load(1.01, 5889.1716, 92.28619791269617)

    def test_annex_b_multiplier(self):
        self.assertAlmostEqual(absorption_supply(100.0, 30.0, 32.1), 107.1, places=12)

    def test_recovery_boundaries_are_separate(self):
        self.assertEqual(recovery_boundaries(10.0, 5.0, 2.0), {
            "eq26Recoverable": 15.0,
            "eq184ExchangerLoss": 2.0,
            "eq26PlusEq184Diagnostic": 17.0,
        })

    def test_report_contains_negative_controls(self):
        report = run()
        self.assertTrue(report["negativeCases"]["overloadedDesignRating"])
        self.assertTrue(report["negativeCases"]["negativeMachineHeatRejected"])
        self.assertTrue(report["negativeCases"]["exchangerNotImplicitlyCredited"])


if __name__ == "__main__":
    unittest.main()
