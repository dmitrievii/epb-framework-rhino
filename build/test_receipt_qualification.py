import math
import unittest
from build.receipt_qualification import differences, is_blocking


class ReceiptTests(unittest.TestCase):
    def test_scientific_gate_preserves_diagnostic_semantics(self):
        old = {"Diagnostics": [{"Code": "A", "Severity": "Warning", "Message": "Old wording"}]}
        new = {"Diagnostics": [{"Code": "A", "Severity": "Warning", "Message": "New wording"}]}
        self.assertFalse(any(map(is_blocking, differences(old, new))))
        new["Diagnostics"][0]["Code"] = "B"
        self.assertTrue(any(map(is_blocking, differences(old, new))))
        del new["Diagnostics"][0]["Message"]
        self.assertTrue(any(r["kind"] == "MISSING_OR_EXTRA_FIELD" and is_blocking(r)
                            for r in differences(old, new)))

    def kind(self, old, new):
        return next(differences(old, new))["kind"]

    def test_energy_boundaries(self):
        for field, limit in (("MonthlyKilowattHours", 1e-6), ("PublishedEnergy", .01)):
            key = "January" if field == "MonthlyKilowattHours" else "FinalEnergyKilowattHoursPerSquareMetreYear"
            def receipt(value):
                return {field: {key: value}}
            for value in (1e-12, 1e-9, limit):
                self.assertEqual(self.kind(receipt(0.), receipt(value)), "ENGINEERING_EQUIVALENT")
            self.assertEqual(self.kind(receipt(0.), receipt(math.nextafter(limit, math.inf))), "MATERIAL")

    def test_structure(self):
        for key in ("Carrier", "Scenario", "SourceClosed", "EquipmentId", "Service", "Topology"):
            self.assertEqual(self.kind({key: 1}, {key: True}), "STRUCTURAL_OR_EXACT_VALUE")
            self.assertEqual(self.kind({key: "A"}, {key: "B"}), "STRUCTURAL_OR_EXACT_VALUE")
        self.assertEqual(self.kind({"Evidence": []}, {}), "MISSING_OR_EXTRA_FIELD")
        self.assertEqual(self.kind({"Rating": 1.}, {"Rating": 1.+1e-12}), "EXACT_QUANTITY_MISMATCH")

    def test_invalid_and_equal(self):
        self.assertFalse(list(differences([1.], [1.])))
        for value in (math.inf, -math.inf, math.nan):
            self.assertEqual(self.kind([value], [value]), "NON_FINITE")

    def test_exact_numeric_representation_and_pointer(self):
        left, right = 35.54928641470404, 35.549286414704056
        def receipt(value):
            return {"plant/~1": {"EnergyKilowattHours": {"January": value}}}
        row, = differences(receipt(left), receipt(right))
        self.assertEqual(row["path"], "/plant~1~01/EnergyKilowattHours/January")
        self.assertEqual(float.fromhex(row["expectedBinary64"]), left)
        self.assertEqual(float.fromhex(row["actualBinary64"]), right)
        self.assertEqual(row["ulps"], 2)
        self.assertEqual(row["kind"], "ENGINEERING_EQUIVALENT")

