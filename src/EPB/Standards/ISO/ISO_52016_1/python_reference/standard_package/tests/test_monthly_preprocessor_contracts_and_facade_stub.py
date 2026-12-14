from __future__ import annotations

import json
from pathlib import Path

from standard_core.monthly_preprocessor_contracts import (
    MonthlySolverInputContract,
    build_monthly_solver_input_contract_from_example_v0_95,
    list_monthly_contract_blocks_v0_95,
    load_monthly_preprocessor_contract_example_v0_95,
    load_monthly_preprocessor_contract_schema_hardening_v0_95,
    summarize_monthly_preprocessor_contract_schema_hardening_v0_95,
    validate_monthly_solver_input_contract_v0_95,
    write_monthly_preprocessor_contract_schema_hardening_report_files,
)
from standard_core.monthly_solver_facade_stub import (
    list_monthly_facade_stub_handoff_fields_v0_95,
    prepare_monthly_solver_facade_stub_v0_95,
    summarize_monthly_solver_facade_stub_v0_95,
    write_monthly_solver_facade_stub_report_files,
)


def test_v095_metadata_loads():
    data = load_monthly_preprocessor_contract_schema_hardening_v0_95()
    assert data["audit_id"] == "v0.95_monthly_preprocessor_contract_schemas_and_facade_stub"
    assert data["claim_gates"]["monthly_contract_schemas_available"] is True
    assert data["claim_gates"]["monthly_numeric_execution_claim_allowed"] is False


def test_monthly_contract_blocks_cover_required_sources():
    blocks = list_monthly_contract_blocks_v0_95()
    names = {block["contract_block"] for block in blocks}
    assert {
        "monthly_climate_and_solar",
        "monthly_use_profile",
        "monthly_element_thermal_properties",
        "monthly_ground_boundary",
        "monthly_transparent_element_properties",
        "monthly_control",
    }.issubset(names)


def test_v095_schema_files_exist_and_are_valid_json():
    root = Path(__file__).resolve().parents[1]
    data = load_monthly_preprocessor_contract_schema_hardening_v0_95()
    for schema_file in data["schema_files"]:
        payload = json.loads((root / schema_file).read_text(encoding="utf-8"))
        assert payload["$schema"].endswith("2020-12/schema")
        assert payload["type"] == "object"
        assert payload["additionalProperties"] is False


def test_v095_example_loads():
    example = load_monthly_preprocessor_contract_example_v0_95()
    assert example["case_id"] == "monthly_preprocessor_contract_example_v095"
    assert example["month_count"] == 12
    assert len(example["monthly_climate_and_solar"]["month_durations_h"]) == 12


def test_build_monthly_solver_input_contract_from_example():
    contract = build_monthly_solver_input_contract_from_example_v0_95()
    assert isinstance(contract, MonthlySolverInputContract)
    assert contract.case_id == "monthly_preprocessor_contract_example_v095"
    assert contract.climate_and_solar.month_count == 12
    assert set(contract.climate_and_solar.monthly_solar_irradiation_by_orientation_kwh_m2) == {"HOR", "SV"}


def test_validate_monthly_solver_input_contract():
    contract = build_monthly_solver_input_contract_from_example_v0_95()
    result = validate_monthly_solver_input_contract_v0_95(contract)
    assert result["status"] == "monthly_solver_input_contract_structurally_ready_for_facade_stub"
    assert result["numeric_execution_allowed"] is False


def test_facade_stub_returns_solver_call_plan():
    plan = prepare_monthly_solver_facade_stub_v0_95()
    assert plan["status"] == "monthly_solver_facade_stub_ready_numeric_execution_blocked"
    assert plan["numeric_execution_allowed"] is False
    assert "monthly_input_builder.build_annual_monthly_subresults_from_raw_zone_data" in plan["future_call_sequence"]


def test_handoff_fields_include_monthly_ground():
    fields = list_monthly_facade_stub_handoff_fields_v0_95()
    assert "monthly_ground_boundary" in fields
    assert "ground_heat_transfer_coefficient_w_k" in fields["monthly_ground_boundary"]


def test_summary_reports_stub_not_numeric_execution():
    summary = summarize_monthly_preprocessor_contract_schema_hardening_v0_95()
    assert summary["claim_gates"]["monthly_facade_stub_available"] is True
    assert summary["claim_gates"]["monthly_numeric_execution_claim_allowed"] is False


def test_facade_summary_blocks_numeric_claim():
    summary = summarize_monthly_solver_facade_stub_v0_95()
    assert summary["claim_gates"]["monthly_facade_stub_available"] is True
    assert summary["claim_gates"]["monthly_numeric_execution_claim_allowed"] is False


def test_report_writer_creates_files(tmp_path: Path):
    summary = write_monthly_preprocessor_contract_schema_hardening_report_files(tmp_path)
    assert summary["package_version"].startswith("v0.95")
    assert (tmp_path / "monthly_preprocessor_contract_schema_hardening_v0_95.json").exists()
    assert (tmp_path / "monthly_preprocessor_contract_schema_hardening_v0_95.md").exists()


def test_facade_report_writer_creates_files(tmp_path: Path):
    summary = write_monthly_solver_facade_stub_report_files(tmp_path)
    assert summary["status"] == "monthly_solver_facade_stub_available_numeric_execution_blocked"
    assert (tmp_path / "monthly_solver_facade_stub_v0_95.json").exists()
    assert (tmp_path / "monthly_solver_facade_stub_v0_95.md").exists()
