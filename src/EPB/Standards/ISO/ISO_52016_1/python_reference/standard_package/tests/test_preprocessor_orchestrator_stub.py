from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.preprocessor_contracts import SolverInputContract
from standard_core.preprocessor_orchestrator_stub import (
    build_solver_input_contract_from_example_v0_92,
    load_orchestrator_minimal_example_v0_92,
    load_preprocessor_orchestrator_stub_v0_92,
    run_iso52016_hourly_solver_orchestrator_stub_v0_92,
    summarize_preprocessor_orchestrator_stub_v0_92,
    validate_orchestrator_contract_bundle_v0_92,
    write_preprocessor_orchestrator_stub_report_files,
)


def test_v092_dataset_loads() -> None:
    data = load_preprocessor_orchestrator_stub_v0_92()
    assert data["audit_id"] == "v0.92_preprocessor_contract_examples_and_orchestrator_stub_for_iso52016_hourly_solver"
    assert data["architecture_decision"]["iso52016_role"] == "hourly_zone_solver"
    assert data["claim_gates"]["orchestrator_stub_available"] is True
    assert data["claim_gates"]["hourly_solver_numerical_execution_claim_allowed"] is False
    assert len(data["example_files"]) == 3


def test_minimal_orchestrator_example_loads() -> None:
    example = load_orchestrator_minimal_example_v0_92()
    assert example["case_id"] == "preprocessor_contract_orchestrator_minimal_2h_v092"
    assert example["orchestrator_target"]["numeric_solver_execution_expected"] is False
    assert example["hourly_climate_and_solar"]["time_axis"]["total_hours"] == 2


def test_orchestrator_contract_bundle_validation_passes() -> None:
    result = validate_orchestrator_contract_bundle_v0_92()
    assert result["passed"] is True
    assert result["failures"] == []
    assert result["hourly_time_axis_total_hours"] == 2
    assert result["solar_orientations"] == ["HOR", "SV"]


def test_orchestrator_contract_bundle_detects_time_axis_failure() -> None:
    example = load_orchestrator_minimal_example_v0_92()
    example["use_profile"] = dict(example["use_profile"])
    example["use_profile"]["time_axis"] = dict(example["use_profile"]["time_axis"])
    example["use_profile"]["time_axis"]["total_hours"] = 3
    result = validate_orchestrator_contract_bundle_v0_92(example)
    assert result["passed"] is False
    assert any(item.startswith("time_axis_mismatch") for item in result["failures"])


def test_solver_input_contract_assembly() -> None:
    contract = build_solver_input_contract_from_example_v0_92()
    assert isinstance(contract, SolverInputContract)
    assert contract.settings.calculation_method == "hourly_zone_solver"
    assert contract.climate_and_solar.total_hours == 2
    assert contract.use_profile.total_hours == 2
    assert contract.element_thermal_properties.elements[0]["element_id"] == "WALL_S"
    assert contract.transparent_element_properties is not None
    assert contract.transparent_element_properties.transparent_elements[0]["g_value"] == 0.55


def test_orchestrator_stub_run_returns_call_plan() -> None:
    result = run_iso52016_hourly_solver_orchestrator_stub_v0_92()
    assert result["validation_passed"] is True
    assert result["solver_execution_status"] == "not_executed_stub_only"
    assert result["future_solver_facade"] == "future_execute_iso52016_hourly_zone_solver_from_contract"
    assert result["assembled_contract_type"] == "SolverInputContract"
    assert result["claim_gates"]["external_package_runtime_integration_claim_allowed"] is False


def test_orchestrator_stub_rejects_invalid_bundle() -> None:
    example = load_orchestrator_minimal_example_v0_92()
    example["hourly_climate_and_solar"] = dict(example["hourly_climate_and_solar"])
    example["hourly_climate_and_solar"]["outdoor_air_temperature_c"] = [0.0]
    with pytest.raises(ValueError):
        run_iso52016_hourly_solver_orchestrator_stub_v0_92(example)


def test_v092_summary_has_conservative_claims() -> None:
    summary = summarize_preprocessor_orchestrator_stub_v0_92()
    assert summary["example_files_total"] == 3
    assert summary["contract_blocks_reused_total"] == 8
    assert summary["orchestrator_stub_available"] is True
    assert summary["hourly_solver_numerical_execution_claim_allowed"] is False
    assert summary["stub_solver_execution_status"] == "not_executed_stub_only"


def test_report_writer_creates_v092_files(tmp_path: Path) -> None:
    paths = write_preprocessor_orchestrator_stub_report_files(tmp_path)
    assert set(paths) == {"json", "md"}
    payload = json.loads(Path(paths["json"]).read_text(encoding="utf-8"))
    assert payload["summary"]["audit_id"] == "v0.92_preprocessor_contract_examples_and_orchestrator_stub_for_iso52016_hourly_solver"
    md = Path(paths["md"]).read_text(encoding="utf-8")
    assert "Actual solver execution performed" in md
    assert "hourly_solver_numerical_execution_claim_allowed" in md


def test_v092_example_files_exist_and_are_json() -> None:
    root = Path(__file__).resolve().parents[1]
    data = load_preprocessor_orchestrator_stub_v0_92()
    for item in data["example_files"]:
        path = root / item["path"]
        assert path.exists()
        assert json.loads(path.read_text(encoding="utf-8"))["case_id"]
