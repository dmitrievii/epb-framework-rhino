import json
import tempfile
import unittest
import zipfile
from pathlib import Path

from build.extract_external_evidence import geq_record
from build.compare_archiphysik_heating import compare


class ExternalEvidenceTests(unittest.TestCase):
    def test_heating_replay_rejects_missing_calculate_evidence(self):
        database = {'records': [{'qualification': 'EXTRACTED_NATIVE_VALIDATION_EXPORT'}]}
        # A report with the right configuration name still needs route evidence.
        database['records'][0]['records'] = []
        report = {'cases': [{'group': 'conventional', 'configuration': '1--base',
                             'FromCalculate': False}]}
        with self.assertRaisesRegex(ValueError, 'missing ordinary Calculate evidence'):
            compare(database, report)

    def test_geq_container_extracts_member_hash_and_tokens(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "sample.geqx"
            with zipfile.ZipFile(path, "w") as archive:
                archive.writestr("sample.geqxu", b"Building 42.5 kWh 2025")
            result = geq_record(path)
            self.assertEqual(result["source"], "GEQ")
            self.assertEqual(result["records"][0]["member"], "sample.geqxu")
            self.assertIn("42.5", result["records"][0]["numericTokens"])
            self.assertTrue(result["records"][0]["sha256"])

    def test_external_database_keeps_native_sources_non_admitted(self):
        database = json.loads(Path("validation/ExternalSoftware/evidence-database.json").read_text(encoding="utf-8"))
        self.assertEqual(database["summary"]["geqContainers"], 13)
        self.assertEqual(database["summary"]["archiphysikAccessibleDatabases"], 0)
        self.assertEqual(database["summary"]["archiphysikExportedNumericalRecords"], 838)
        self.assertTrue(all(record["sourceSha256"] for record in database["records"]))
        self.assertTrue(all(record["normativeEdition"] in ("UNRESOLVED_FROM_NATIVE_PAYLOAD",
                            "UNRESOLVED_FROM_NATIVE_DATABASE")
                            or isinstance(record["normativeEdition"], list)
                            for record in database["records"]))
        xml = next(record for record in database["records"]
                   if record["qualification"] == "EXTRACTED_NATIVE_VALIDATION_EXPORT")
        self.assertEqual(len(xml["records"]), 240)
        numerical = [item for context in xml["records"] for item in context["numericalRecords"]]
        self.assertEqual(sum("/scalar/" in item["sourceLocator"] for item in numerical), 266)
        self.assertEqual(sum(item["period"].startswith("month-") for item in numerical), 528)
        self.assertEqual(len({item["sourceLocator"] for item in numerical}), 838)
        self.assertTrue(all(item.get("quantity") and item.get("unit") and item.get("period")
                            for item in numerical))
        self.assertIn("OENORM H 5056-2:2025", xml["normativeEdition"])
        self.assertIn("OENORM H 5050-2:2025", xml["normativeEdition"])
        self.assertIn("OENORM B 8110-6-2:2025", xml["normativeEdition"])


if __name__ == "__main__":
    unittest.main()
