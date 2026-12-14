from __future__ import annotations

from pathlib import Path

import pytest

from standard_core.monthly_preprocessor_contracts import build_monthly_solver_input_contract_from_example_v0_95
from standard_core.monthly_preprocessor_orchestrator import (
    execute_monthly_contract_to_helper_binding_v0_96,
    load_monthly_preprocessor_orchestrator_binding_v0_96,
    monthly_contract_to_integrated_monthly_cases_v0_96,
    summarize_monthly_preprocessor_orchestrator_binding_v0_96,
    validate_monthly_contract_for_helper_binding_v0_96,
    write_monthly_preprocessor_orchestrator_binding_report_files,
)


def test_v096_metadata_loads() -> None:
    data = load_monthly_preprocessor_orchestrator_binding_v0_96()
    assert data["package_version"].startswith("v0.96")
    assert data["claim_gates"]["monthly_contract_to_helper_binding_available"] is True
    assert data["claim_gates"]["monthly_raw_workbook_input_validation_claim_allowed"] is False


def test_v096_binding_validation_allows_example() -> None:
    contract = build_monthly_solver_input_contract_from_example_v0_95()
    validation = validate_monthly_contract_for_helper_binding_v0_96(contract)
    assert validation["status"] == "monthly_contract_ready_for_v0_96_contract_to_helper_binding"
    assert validation["numeric_execution_allowed"] is True


def test_contract_maps_to_twelve_integrated_cases() -> None:
    contract = build_monthly_solver_input_contract_from_example_v0_95()
    cases = monthly_contract_to_integrated_monthly_cases_v0_96(contract)
    assert len(cases) == 12
    assert cases[0]["month_index"] == 1
    assert cases[-1]["month_index"] == 12
    assert cases[0]["monthly_transmission_heat_transfer"]["zone_id"] == contract.zone_id
    assert "heating_ground_heat_transfer_adjusted_w_k" in cases[0]["control_parameters"]


def test_execute_binding_returns_result_contract() -> None:
    result = execute_monthly_contract_to_helper_binding_v0_96()
    assert result["status"] == "monthly_contract_to_helper_binding_executed_no_raw_workbook_validation_claim"
    assert result["months_checked"] == 12
    assert result["claim_gates"]["monthly_numeric_execution_from_contracts_claim_allowed"] is True
    assert result["claim_gates"]["raw_workbook_monthly_input_validation_claim_allowed"] is False
    assert result["result_contract"]["annual_summary"]["annual_heating_need_kwh"] >= 0.0
    assert result["result_contract"]["annual_summary"]["annual_cooling_need_kwh"] >= 0.0


def test_summary_reports_execution_and_claim_gates() -> None:
    summary = summarize_monthly_preprocessor_orchestrator_binding_v0_96()
    assert summary["status"] == "monthly_contract_to_helper_binding_available_no_raw_workbook_validation_claim"
    assert summary["execution_smoke_result"]["months_checked"] == 12
    assert summary["claim_gates"]["best600_best940_raw_monthly_xlsm_to_output_m_claim_allowed"] is False


def test_report_writer_creates_v096_files(tmp_path: Path) -> None:
    summary = write_monthly_preprocessor_orchestrator_binding_report_files(tmp_path)
    assert summary["package_version"].startswith("v0.96")
    assert (tmp_path / "monthly_preprocessor_orchestrator_binding_v0_96.json").exists()
    assert (tmp_path / "monthly_preprocessor_orchestrator_binding_v0_96.md").exists()


def test_long_unoccupied_branch_is_blocked() -> None:
    contract = build_monthly_solver_input_contract_from_example_v0_95()
    blocked = type(contract.control)(
        contract_id=contract.control.contract_id,
        source_standard=contract.control.source_standard,
        month_count=contract.control.month_count,
        a_h_0=contract.control.a_h_0,
        tau_h_0_h=contract.control.tau_h_0_h,
        a_c_0=contract.control.a_c_0,
        tau_c_0_h=contract.control.tau_c_0_h,
        intermittent_cooling_reduction_factor=contract.control.intermittent_cooling_reduction_factor,
        operation_mode_by_month=contract.control.operation_mode_by_month,
        has_long_unoccupied_period_by_month=(True,) + contract.control.has_long_unoccupied_period_by_month[1:],
        traceability=contract.control.traceability,
    )
    blocked_contract = type(contract)(
        case_id=contract.case_id,
        zone_id=contract.zone_id,
        climate_and_solar=contract.climate_and_solar,
        use_profile=contract.use_profile,
        element_thermal_properties=contract.element_thermal_properties,
        ground_boundary=contract.ground_boundary,
        transparent_element_properties=contract.transparent_element_properties,
        control=blocked,
    )
    validation = validate_monthly_contract_for_helper_binding_v0_96(blocked_contract)
    assert validation["numeric_execution_allowed"] is False
    with pytest.raises(ValueError):
        monthly_contract_to_integrated_monthly_cases_v0_96(blocked_contract)
