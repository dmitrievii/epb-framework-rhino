from pathlib import Path

from standard_core.best900_v230_discrepancy_root_cause import (
    assess_best900_v230_discrepancy_claim_gate_v0_87,
    build_best900_v230_discrepancy_status_matrix_v0_87,
    evaluate_best900_v230_discrepancy_root_cause_v0_87,
    load_best900_v230_discrepancy_root_cause_metadata_v0_87,
    summarize_best900_v230_discrepancy_root_cause_v0_87,
    write_best900_v230_discrepancy_root_cause_report_files,
)


def test_v087_metadata_loads() -> None:
    data = load_best900_v230_discrepancy_root_cause_metadata_v0_87()
    assert data["package_version"] == "v0.87_best900_reference_discrepancy_root_cause_solar_mass_or_reference_mapping"
    assert data["case_id"] == "BESTEST900"
    assert data["validation_status"] == "root_cause_diagnostic_completed_no_validation_pass_claim"


def test_v087_diagnostic_identifies_dominant_energy_category_issue() -> None:
    diagnostic = evaluate_best900_v230_discrepancy_root_cause_v0_87()
    assert diagnostic["primary_root_cause_classification"] == "dominant_reference_energy_category_or_load_direction_mapping_issue_detected"
    swapped = diagnostic["swapped_category_diagnostic"]
    assigned = diagnostic["assigned_reference_comparison"]
    assert abs(swapped["package_cooling_vs_reference_heating_annual_difference_kwh"]) < 100.0
    assert abs(assigned["annual_cooling_difference_kwh"]) > 3000.0
    assert diagnostic["validation_pass_claim_allowed"] is False


def test_v087_candidate_classifications_are_conservative() -> None:
    diagnostic = evaluate_best900_v230_discrepancy_root_cause_v0_87()
    by_name = {row["candidate"]: row for row in diagnostic["candidate_classifications"]}
    assert by_name["reference_energy_category_or_load_direction_mapping"]["classification"] == "dominant_cause_detected_not_auto_corrected"
    assert by_name["solar_gain_magnitude_or_orientation_mapping"]["classification"] == "not_primary_from_available_evidence_secondary_check_required"
    assert by_name["heavy_mass_areal_capacity_or_node_distribution"]["classification"] == "not_primary_from_available_evidence_secondary_check_required"
    assert by_name["hidden_calculation_workbook_transformation_missing"]["classification"] == "open_secondary_blocker"


def test_v087_status_matrix_and_claim_gates_block_pass_claims() -> None:
    matrix = build_best900_v230_discrepancy_status_matrix_v0_87()
    gates = assess_best900_v230_discrepancy_claim_gate_v0_87()
    assert any(row["validation_layer"] == "root_cause_diagnostic" and row["claim_allowed"] for row in matrix)
    assert gates["root_cause_diagnostic_claim_allowed"] is True
    assert gates["best900_clause72_pass_claim_allowed"] is False
    assert gates["final_multi_case_validation_claim_allowed"] is False


def test_v087_summary_and_report_writer(tmp_path: Path) -> None:
    summary = summarize_best900_v230_discrepancy_root_cause_v0_87()
    assert summary["recommended_next_step"] == "v0.88_best900_reference_table_re_digitization_and_load_sign_mapping_review"
    paths = write_best900_v230_discrepancy_root_cause_report_files(summary, tmp_path, "v087")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "dominant_reference_energy_category" in Path(paths["markdown"]).read_text(encoding="utf-8")
