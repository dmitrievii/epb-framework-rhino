
from __future__ import annotations

import json
from pathlib import Path

from standard_core.best600_single_workbook_route import (
    assess_best600_single_workbook_validation_gate_v0_79,
    compare_best600_clause72_reference_tables_screening_v0_79,
    extract_best600_cached_output_targets_v0_79,
    load_best600_single_workbook_route_metadata_v0_79,
    select_best600_single_workbook_source_v0_79,
    summarize_best600_single_workbook_route_v0_79,
    write_best600_single_workbook_route_report_files,
)


def test_best600_v079_metadata_loads() -> None:
    data = load_best600_single_workbook_route_metadata_v0_79()
    assert data["case_identifier"] == "600"
    assert data["workbook_source"]["workbook_case_id"] == "BEST600"
    assert data["source_selection"]["code_txt_used_for_validation"] is False


def test_best600_v079_source_selection_rejects_input_only_workbook() -> None:
    selection = select_best600_single_workbook_source_v0_79()
    assert selection["v2_30_best600_xlsx_role"] == "input_dataset_only_no_solver_outputs"
    assert selection["selected_source"] == "v3_00_calculated_workbook_from_official_demo_archive"


def test_best600_v079_cached_output_targets_are_registered() -> None:
    targets = extract_best600_cached_output_targets_v0_79()
    assert round(targets["annual_heating_need_kwh"], 3) == 5384.667
    assert round(targets["annual_cooling_need_kwh"], 3) == 8041.146
    assert round(targets["peak_heating_load_w"], 3) == 4303.917
    assert round(targets["peak_cooling_load_w_magnitude"], 3) == 6743.041


def test_best600_v079_clause72_screening_is_not_final_pass_fail() -> None:
    screening = compare_best600_clause72_reference_tables_screening_v0_79()
    assert screening["status"] == "screening_only_not_final_pass_fail_validation"
    assert screening["input_basis_compatible_with_iso2017_clause72_tables"] is False
    rows = {row["metric_id"]: row for row in screening["comparison_rows"]}
    assert rows["annual_heating_need_kwh"]["digitized_clause72_reference_value"] == 5133.0
    assert rows["annual_cooling_need_kwh"]["digitized_clause72_reference_value"] == 7503.0


def test_best600_v079_claim_gates_are_conservative() -> None:
    gates = assess_best600_single_workbook_validation_gate_v0_79()
    assert gates["best600_single_workbook_cached_source_claim_allowed"] is True
    assert gates["best600_package_solver_equivalence_claim_allowed"] is False
    assert gates["final_multi_case_clause_7_2_validation_claim_allowed"] is False
    assert gates["legal_certification_claim_allowed"] is False


def test_best600_v079_summary_and_report_writer(tmp_path: Path) -> None:
    summary = summarize_best600_single_workbook_route_v0_79()
    assert summary["status"] == "best600_single_workbook_cached_input_output_route_registered_solver_pending"
    written = write_best600_single_workbook_route_report_files(summary, tmp_path)
    assert Path(written["json"]).exists()
    assert Path(written["markdown"]).exists()
    parsed = json.loads(Path(written["json"]).read_text(encoding="utf-8"))
    assert parsed["case_label"] == "BESTEST600 / BEST600"
