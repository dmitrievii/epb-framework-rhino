from __future__ import annotations

from pathlib import Path

from standard_core.monthly_raw_input_chain_gap_audit import (
    assess_monthly_raw_input_claim_gates_v0_94,
    build_monthly_integration_roadmap_v0_94,
    build_monthly_missing_implementation_matrix_v0_94,
    build_monthly_raw_input_chain_status_matrix_v0_94,
    load_monthly_raw_input_chain_gap_audit_v0_94,
    summarize_monthly_raw_input_chain_gap_audit_v0_94,
    write_monthly_raw_input_chain_gap_audit_report_files,
)


def test_v094_dataset_loads() -> None:
    data = load_monthly_raw_input_chain_gap_audit_v0_94()
    assert data["summary"]["status"] == "monthly_raw_input_chain_gap_audit_completed"
    assert data["current_monthly_input_builder_classification"]["recommended_name"] == "monthly_preprocessed_input_builder"


def test_status_matrix_blocks_raw_input_claim() -> None:
    matrix = build_monthly_raw_input_chain_status_matrix_v0_94()
    assert matrix["monthly_core_equations"] == "implemented"
    assert matrix["monthly_cached_xlsm_validation"] == "passed_for_best600_v300_and_best940_v293"
    assert matrix["raw_input_chain_claim_allowed"] is False


def test_missing_matrix_lists_monthly_contracts_and_facade() -> None:
    missing = build_monthly_missing_implementation_matrix_v0_94()
    block_ids = {row["block_id"] for row in missing}
    assert "monthly_contract_schemas" in block_ids
    assert "monthly_solver_facade" in block_ids
    assert "best600_best940_raw_xlsm_monthly_input_validation" in block_ids


def test_claim_gates_are_conservative() -> None:
    gates = assess_monthly_raw_input_claim_gates_v0_94()
    assert gates["monthly_cached_xlsm_equivalence_claim_allowed"] is True
    assert gates["raw_workbook_input_to_monthly_method_claim_allowed"] is False
    assert gates["full_clause66_monthly_raw_chain_validation_claim_allowed"] is False


def test_roadmap_contains_v095_to_v098() -> None:
    roadmap = build_monthly_integration_roadmap_v0_94()
    assert [item["version"] for item in roadmap] == ["v0.95", "v0.96", "v0.97", "v0.98"]


def test_summary_reports_preprocessed_not_full_raw_chain() -> None:
    summary = summarize_monthly_raw_input_chain_gap_audit_v0_94()
    assert summary["package_version"].startswith("v0.94")
    assert summary["current_classification"]["recommended_name"] == "monthly_preprocessed_input_builder"
    assert summary["missing_blocks_count"] == 8
    assert summary["claim_gates"]["monthly_solver_facade_claim_allowed"] is False


def test_report_writer_creates_files(tmp_path: Path) -> None:
    paths = write_monthly_raw_input_chain_gap_audit_report_files(tmp_path)
    assert set(paths) == {"json", "md"}
    text = Path(paths["md"]).read_text(encoding="utf-8")
    assert "Monthly raw-input chain gap audit" in text
    assert "monthly_solver_facade" in text
