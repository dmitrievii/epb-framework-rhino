import json
import tempfile
import unittest
import zipfile
from pathlib import Path

from build.extract_external_evidence import geq_record


class ExternalEvidenceTests(unittest.TestCase):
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
        self.assertTrue(all(record["sourceSha256"] for record in database["records"]))
        self.assertTrue(all(record["normativeEdition"] == "UNRESOLVED_FROM_NATIVE_PAYLOAD"
                            or record["normativeEdition"] == "UNRESOLVED_FROM_NATIVE_DATABASE"
                            for record in database["records"]))


if __name__ == "__main__":
    unittest.main()
