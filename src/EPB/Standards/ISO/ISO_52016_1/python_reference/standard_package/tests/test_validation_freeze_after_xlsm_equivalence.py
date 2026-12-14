from pathlib import Path

from standard_core.validation_freeze_after_xlsm_equivalence import (
    assess_validation_freeze_claim_gates_v0_89,
    build_preprocessor_contract_scaffold_v0_89,
    build_validation_freeze_matrix_v0_89,
    load_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89,
    summarize_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89,
    write_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_report_files,
)


def test_freeze_dataset_loads():
    data = load_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89()
    assert data["freeze_id"] == "v0.89_validation_freeze_after_hourly_and_monthly_xlsm_equivalence"
    assert data["active_architecture_decision"]["iso52016_role"] == "hourly zone solver"
    assert data["active_architecture_decision"]["code_txt_validation_route_active"] is False


def test_freeze_matrix_contains_passed_and_pending_layers():
    matrix = build_validation_freeze_matrix_v0_89()
    statuses = {row["status"] for row in matrix}
    assert "passed" in statuses
    assert "pending" in statuses
    assert "failed" in statuses
    assert sum(1 for row in matrix if row["case_id"] == "BEST600_v300" and row["status"] == "passed") == 3
    assert sum(1 for row in matrix if row["case_id"] == "BEST940_v293" and row["status"] == "passed") == 3


def test_preprocessor_contract_scaffold_records_solver_role():
    scaffold = build_preprocessor_contract_scaffold_v0_89()
    assert scaffold["solver_role"] == "ISO 52016-1 hourly zone solver"
    blocks = {block["input_block"]: block for block in scaffold["input_blocks"]}
    assert blocks["hourly_climate"]["expected_preprocessor"] == "ISO 52010-1"
    assert "ISO 6946" in blocks["opaque_element_thermal_properties"]["expected_preprocessor"]
    assert scaffold["integration_rule"].startswith("Other validated standard packages")


def test_claim_gates_block_final_validation():
    gates = assess_validation_freeze_claim_gates_v0_89()
    assert gates["cached_xlsm_equivalence_for_best600_best940_claim_allowed"] is True
    assert gates["monthly_method_cached_xlsm_equivalence_for_best600_best940_claim_allowed"] is True
    assert gates["final_multi_case_clause72_validation_claim_allowed"] is False
    assert gates["whole_standard_fully_validated_claim_allowed"] is False


def test_summary_counts_passed_layers():
    summary = summarize_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89()
    assert summary["overall_status"] == "frozen_partial_validation_checkpoint_not_final_clause72_validation"
    assert summary["status_counts"]["passed"] == 6
    assert len(summary["passed_claimable_layers"]) == 6
    assert len(summary["pending_or_nonclaim_layers"]) >= 4


def test_report_writer_creates_files(tmp_path: Path):
    summary = summarize_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89()
    paths = write_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_report_files(summary, tmp_path)
    assert Path(paths["json"]).exists()
    assert Path(paths["md"]).exists()
    assert "Validation matrix" in Path(paths["md"]).read_text(encoding="utf-8")
