from __future__ import annotations

import json
from pathlib import Path

from jsonschema import Draft202012Validator

PACKAGE_ROOT = Path(__file__).resolve().parents[1]


def _load_json(rel: str):
    return json.loads((PACKAGE_ROOT / rel).read_text(encoding="utf-8"))


def test_monthly_case_example_matches_schema():
    schema = _load_json("schemas/monthly_case.schema.json")
    example = _load_json("examples/monthly_case_example.json")
    Draft202012Validator(schema).validate(example)
    assert example["zones"][0]["months"][0]["q_tr"] == 227
    assert len(example["zones"][0]["months"]) == 12


def test_simple_hourly_5r1c_example_matches_schema():
    schema = _load_json("schemas/simple_hourly_5r1c_case.schema.json")
    example = _load_json("examples/simple_hourly_5r1c_case_example.json")
    Draft202012Validator(schema).validate(example)
    assert example["method"]["calculation_method"] == "simple_hourly_5r1c"
    assert len(example["hours"]) == 2
