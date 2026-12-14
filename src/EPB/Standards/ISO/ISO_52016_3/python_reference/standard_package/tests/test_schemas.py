from pathlib import Path
import json

from standard_core.schema_validation import load_json_file, validate_minimal_case

ROOT = Path(__file__).resolve().parents[1]


def test_minimal_case_schema_file_exists_and_is_json():
    path = ROOT / "schemas" / "minimal_case.schema.json"
    data = json.loads(path.read_text(encoding="utf-8"))
    assert data["title"].startswith("ISO 52016-3")


def test_minimal_case_example_validates():
    data = load_json_file(ROOT / "examples" / "minimal_case_example.json")
    assert validate_minimal_case(data) == []
