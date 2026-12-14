import json
from pathlib import Path


def test_validation_closure_is_conservative_and_complete():
    root = Path(__file__).resolve().parents[1]
    data = json.loads((root / "data" / "validation_closure_v097.json").read_text(encoding="utf-8"))
    assert data["claim_gates"]["all_current_routes_classified"] is True
    assert data["claim_gates"]["final_multi_case_clause72"] is False
    assert data["claim_gates"]["whole_standard_fully_validated"] is False
    assert data["claim_gates"]["legal_certification"] is False
    by_case = {str(row["case"]): row["status"] for row in data["cases"]}
    assert "SOURCE_ISSUE" in by_case["BEST900"]
    assert "NO_PASS_CLAIM" in by_case["BEST640"]
    assert data["monthly_method"]["status"] == "EQUATION_LEVEL_AND_AT2025_RAW_REPLAY_PASS"
