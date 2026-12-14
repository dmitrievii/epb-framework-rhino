from pathlib import Path

from standard_core.best940_v293_validation_status_hardening import (
    assess_best940_v293_final_validation_gate_v0_78,
    build_best940_v293_validation_status_matrix_v0_78,
    compare_best940_v293_clause72_reference_tables_screening_v0_78,
    load_best940_v293_validation_status_hardening_metadata_v0_78,
    summarize_best940_v293_validation_status_hardening_v0_78,
    write_best940_v293_validation_status_hardening_report_files,
)


def test_v078_metadata_loads_and_excludes_code_txt():
    data = load_best940_v293_validation_status_hardening_metadata_v0_78()
    assert data["package_version"].startswith("v0.78_best940_v293_clause72")
    assert data["workbook_source"]["case_id"] == "BESTEST940"
    assert data["validation_source_policy"]["code_txt_used_for_validation"] is False
    assert data["validation_source_policy"]["single_xlsm_used_as_primary_validation_source"] is True


def test_v078_status_matrix_separates_equivalence_from_final_validation():
    matrix = build_best940_v293_validation_status_matrix_v0_78()
    statuses = {row["validation_layer"]: row for row in matrix}
    assert statuses["cached_Output_t_equivalence"]["claim_allowed"] is True
    assert statuses["cached_Output_details_node_temperature_equivalence"]["claim_allowed"] is True
    assert statuses["Clause_7_2_reference_table_screening"]["claim_allowed"] is False
    assert statuses["multi_case_Clause_7_2_validation"]["claim_allowed"] is False


def test_v078_clause72_screening_is_not_pass_fail():
    screening = compare_best940_v293_clause72_reference_tables_screening_v0_78()
    assert screening["status"] == "screening_only_not_final_pass_fail_validation"
    assert screening["annual_heating_kwh"]["difference"] < 0
    assert screening["annual_cooling_kwh"]["difference"] < 0
    assert screening["not_pass_fail_reason"]


def test_v078_final_validation_gate_is_conservative():
    gate = assess_best940_v293_final_validation_gate_v0_78()
    assert gate["cached_workbook_equivalence_claim_allowed"] is True
    assert gate["Clause_7_2_reference_table_pass_fail_claim_allowed"] is False
    assert gate["final_multi_case_Clause_7_2_validation_claim_allowed"] is False
    assert gate["legal_certification_claim_allowed"] is False
    assert gate["blocking_items"]


def test_v078_summary_and_report_writer(tmp_path: Path):
    summary = summarize_best940_v293_validation_status_hardening_v0_78()
    assert summary["claims"]["final_clause_7_2_validation_claimed"] is False
    assert summary["claims"]["code_txt_used_for_validation"] is False
    paths = write_best940_v293_validation_status_hardening_report_files(
        summary,
        tmp_path,
        "best940_v293_clause72_validation_status_hardening_v0_78_test",
    )
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "screening" in Path(paths["markdown"]).read_text(encoding="utf-8")
