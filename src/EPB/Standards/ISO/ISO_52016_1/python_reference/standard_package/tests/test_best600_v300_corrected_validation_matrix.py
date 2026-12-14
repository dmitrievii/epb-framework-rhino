from pathlib import Path

from standard_core.best600_v300_corrected_validation_matrix import (
    assess_best600_v300_corrected_validation_claim_gate_v0_83,
    build_best600_v300_corrected_validation_status_matrix_v0_83,
    compare_best600_v300_corrected_output_details_equivalence_v0_83,
    load_best600_v300_corrected_validation_matrix_metadata_v0_83,
    summarize_best600_v300_corrected_validation_matrix_v0_83,
    write_best600_v300_corrected_validation_matrix_report_files,
)


def test_v083_metadata_loads_and_keeps_excel_only_policy() -> None:
    data = load_best600_v300_corrected_validation_matrix_metadata_v0_83()
    assert data["package_version"].startswith("v0.83_best600_v300")
    assert data["workbook_source"]["case_id"] == "BESTEST600"
    assert data["validation_source_policy"]["code_txt_used_for_validation"] is False
    assert data["validation_source_policy"]["single_xlsm_used_as_primary_validation_source"] is True


def test_v083_status_matrix_promotes_corrected_output_details_but_blocks_final_validation() -> None:
    matrix = build_best600_v300_corrected_validation_status_matrix_v0_83()
    rows = {row["validation_layer"]: row for row in matrix}
    assert rows["cached_Output_t_equivalence"]["claim_allowed"] is True
    assert rows["corrected_cached_Output_details_node_temperature_equivalence"]["claim_allowed"] is True
    assert rows["v081_discrepancy_regression"]["status"] == "resolved_and_regression_guarded"
    assert rows["Clause_7_2_reference_table_screening"]["claim_allowed"] is False
    assert rows["multi_case_Clause_7_2_validation"]["claim_allowed"] is False


def test_v083_corrected_output_details_equivalence_passes() -> None:
    comparison = compare_best600_v300_corrected_output_details_equivalence_v0_83()
    assert comparison["pass_fail"]["passed"] is True
    assert comparison["overall"]["hours_compared"] == 48
    assert comparison["overall"]["nodes_compared_per_hour"] == 33
    assert comparison["overall"]["node_temperature_values_compared"] == 1584
    assert comparison["overall"]["max_absolute_node_temperature_difference_k"] < 1.0e-6


def test_v083_claim_gate_is_conservative() -> None:
    gate = assess_best600_v300_corrected_validation_claim_gate_v0_83()
    assert gate["cached_workbook_output_t_equivalence_claim_allowed"] is True
    assert gate["corrected_output_details_equivalence_claim_allowed"] is True
    assert gate["v081_discrepancy_blocker_resolved"] is True
    assert gate["Clause_7_2_reference_table_pass_fail_claim_allowed"] is False
    assert gate["final_multi_case_Clause_7_2_validation_claim_allowed"] is False
    assert gate["legal_certification_claim_allowed"] is False
    assert gate["blocking_items"]


def test_v083_summary_and_report_writer(tmp_path: Path) -> None:
    summary = summarize_best600_v300_corrected_validation_matrix_v0_83()
    assert summary["claims"]["final_clause_7_2_validation_claimed"] is False
    assert summary["claims"]["code_txt_used_for_validation"] is False
    assert summary["claim_gates"]["corrected_output_details_equivalence_claim_allowed"] is True
    paths = write_best600_v300_corrected_validation_matrix_report_files(
        summary,
        tmp_path,
        "best600_v300_corrected_output_details_validation_matrix_v0_83_test",
    )
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    text = Path(paths["markdown"]).read_text(encoding="utf-8")
    assert "744" in text
    assert "Output_details" in text
    assert "Claim gates" in text
