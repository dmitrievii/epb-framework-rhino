from pathlib import Path

from standard_core.best900_validation import (
    assess_best900_validation_claim_gate_v0_84,
    assess_best900_validation_source_availability_v0_84,
    build_best900_validation_status_matrix_v0_84,
    extract_best900_input_workbook_manifest_v0_84,
    get_best900_clause72_reference_targets_v0_84,
    load_best900_validation_metadata_v0_84,
    summarize_best900_validation_v0_84,
    write_best900_validation_report_files,
)


def test_v084_metadata_loads_and_keeps_hourly_zone_solver_architecture() -> None:
    data = load_best900_validation_metadata_v0_84()
    assert data["package_version"] == "v0.84_best900_validation"
    assert data["case_id"] == "BESTEST900"
    assert data["architecture_policy"]["iso52016_1_role"] == "hourly_zone_solver"
    assert data["architecture_policy"]["other_standard_packages_role"].startswith("preprocessors")
    assert data["architecture_policy"]["code_txt_used_for_validation"] is False


def test_v084_source_availability_blocks_cached_workbook_equivalence() -> None:
    source = assess_best900_validation_source_availability_v0_84()
    assert source["input_workbook_available"] is True
    assert source["input_workbook_role"] == "input_dataset_only"
    assert source["calculation_workbook_available"] is False
    assert source["cached_workbook_equivalence_possible"] is False
    assert source["status"] == "blocked_no_best900_calculation_workbook"


def test_v084_input_manifest_has_expected_sheets_and_no_outputs() -> None:
    manifest = extract_best900_input_workbook_manifest_v0_84()
    assert manifest["file_name"] == "ISO_52016-1_INPUT_v2.30_BESTEST900_2023-11-21.xlsx"
    assert manifest["contains_vba"] is False
    assert manifest["contains_cached_output_t"] is False
    assert manifest["contains_cached_output_m"] is False
    sheets = {row["sheet"] for row in manifest["sheet_manifest"]}
    assert {"Method_input", "Input_0", "Input_p", "Input_GrFl"}.issubset(sheets)


def test_v084_reference_targets_registered_for_best900() -> None:
    targets = get_best900_clause72_reference_targets_v0_84()
    assert targets["annual_heating_need_kwh"] == 3360.0
    assert targets["annual_cooling_need_kwh"] == 76.0
    assert targets["annual_average_operative_temperature_c"] == 24.2
    assert targets["heating_peak_kw"] == 4.067
    assert targets["cooling_peak_kw"] == 4.043
    assert len(targets["monthly_heating_need_kwh"]) == 12
    assert len(targets["monthly_cooling_need_kwh"]) == 12


def test_v084_status_matrix_and_claim_gate_are_conservative() -> None:
    rows = {row["validation_layer"]: row for row in build_best900_validation_status_matrix_v0_84()}
    assert rows["cached_Output_t_equivalence"]["claim_allowed"] is False
    assert rows["cached_Output_details_node_temperature_equivalence"]["claim_allowed"] is False
    assert rows["Clause_7_2_reference_target_registration"]["claim_allowed"] is True
    assert rows["solver_execution_against_reference_tables"]["claim_allowed"] is False
    gate = assess_best900_validation_claim_gate_v0_84()
    assert gate["best900_input_source_registered"] is True
    assert gate["best900_reference_targets_registered"] is True
    assert gate["best900_cached_workbook_equivalence_claim_allowed"] is False
    assert gate["final_multi_case_Clause_7_2_validation_claim_allowed"] is False
    assert gate["blocking_items"]


def test_v084_summary_and_report_writer(tmp_path: Path) -> None:
    summary = summarize_best900_validation_v0_84()
    assert summary["claims"]["final_clause_7_2_validation_claimed"] is False
    assert summary["claims"]["code_txt_used_for_validation"] is False
    assert summary["source_availability"]["cached_workbook_equivalence_possible"] is False
    paths = write_best900_validation_report_files(summary, tmp_path, "best900_validation_v0_84_test")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    text = Path(paths["markdown"]).read_text(encoding="utf-8")
    assert "BESTEST900" in text
    assert "blocked_no_best900_calculation_workbook" in text
    assert "hourly zone solver" in text
