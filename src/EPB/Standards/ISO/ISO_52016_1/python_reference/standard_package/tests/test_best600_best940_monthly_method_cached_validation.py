from __future__ import annotations

import json
from pathlib import Path

from standard_core.best600_best940_monthly_method_cached_validation import (
    evaluate_best600_best940_monthly_method_cached_validation_v0_88,
    load_best600_best940_monthly_method_cached_data_v0_88,
    summarize_best600_best940_monthly_method_cached_validation_v0_88,
    write_best600_best940_monthly_method_cached_validation_report_files,
)
from standard_core.monthly_energy import monthly_heating_need_no_long_unoccupied_period_kwh


def test_monthly_method_cached_data_contains_two_cases() -> None:
    data = load_best600_best940_monthly_method_cached_data_v0_88()
    assert data["source_policy"]["code_txt_used"] is False
    assert data["source_policy"]["excel_vba_executed"] is False
    assert {case["case_id"] for case in data["cases"]} == {"BEST600_v300", "BEST940_v293"}
    assert all(len(case["monthly_cached"]) == 12 for case in data["cases"])


def test_monthly_heating_helper_accepts_signed_transfer_when_guard_returns_zero() -> None:
    assert monthly_heating_need_no_long_unoccupied_period_kwh(-5.0, -200.0, -0.2, 1000.0) == 0.0


def test_monthly_method_cached_validation_passes_for_both_cases() -> None:
    result = evaluate_best600_best940_monthly_method_cached_validation_v0_88()
    assert result["overall_passed"] is True
    assert result["cases_total"] == 2
    assert result["cases_passed"] == 2
    for case in result["cases"]:
        assert case["passed"] is True
        assert abs(case["annual_heating_difference_kwh"]) <= 1.0e-6
        assert abs(case["annual_cooling_difference_kwh"]) <= 1.0e-6
        assert case["max_monthly_heating_difference_kwh"] <= 1.0e-6
        assert case["max_monthly_cooling_difference_kwh"] <= 1.0e-6


def test_summary_contains_claim_gates() -> None:
    summary = summarize_best600_best940_monthly_method_cached_validation_v0_88()
    gates = summary["claim_gates"]
    assert gates["monthly_method_cached_workbook_equivalence_claim_allowed"] is True
    assert gates["raw_input_to_monthly_solver_validation_claim_allowed"] is False
    assert gates["excel_vba_reexecution_claim_allowed"] is False
    assert gates["legal_certification_claim_allowed"] is False


def test_report_writer_creates_json_and_markdown(tmp_path: Path) -> None:
    summary = summarize_best600_best940_monthly_method_cached_validation_v0_88()
    paths = write_best600_best940_monthly_method_cached_validation_report_files(summary, tmp_path)
    assert Path(paths["json"]).exists()
    assert Path(paths["md"]).exists()
    loaded = json.loads(Path(paths["json"]).read_text(encoding="utf-8"))
    assert loaded["overall_passed"] is True
    assert "monthly calculation method" in Path(paths["md"]).read_text(encoding="utf-8")
