from __future__ import annotations

import json
from pathlib import Path

from standard_core.preprocessor_contracts import (
    HourlyClimateAndSolarContract,
    PreprocessorTraceabilityReference,
    SolverInputContract,
    SolverSettingsContract,
    UseProfileContract,
    ElementThermalPropertiesContract,
    list_preprocessor_contract_blocks_v0_91,
    list_preprocessor_schema_files_v0_91,
    list_public_api_objects_v0_91,
    load_preprocessor_contract_schema_hardening_v0_91,
    summarize_preprocessor_contract_schema_hardening_v0_91,
    validate_preprocessor_contract_example_v0_91,
    write_preprocessor_contract_schema_hardening_report_files,
)


def test_v091_dataset_loads() -> None:
    data = load_preprocessor_contract_schema_hardening_v0_91()
    assert data["audit_id"] == "v0.91_preprocessor_contract_schema_hardening_and_public_api_stabilization"
    assert data["schema_hardening"]["schema_files_total"] == 8
    assert data["claim_gates"]["preprocessor_contract_schema_hardened"] is True


def test_contract_blocks_cover_required_preprocessors() -> None:
    blocks = list_preprocessor_contract_blocks_v0_91()
    names = {block["contract_block"] for block in blocks}
    assert {
        "hourly_climate_and_solar",
        "use_profile",
        "element_thermal_properties",
        "ground_boundary",
        "transparent_element_properties",
        "adaptive_state",
        "solver_settings",
        "solver_result",
    }.issubset(names)
    for block in blocks:
        assert block["required_units"]
        assert block["sign_convention"]
        assert "traceability" in block["required_fields"]


def test_schema_files_exist_and_are_hardened() -> None:
    root = Path(__file__).resolve().parents[1]
    for rel_path in list_preprocessor_schema_files_v0_91():
        path = root / rel_path
        assert path.exists(), rel_path
        schema = json.loads(path.read_text(encoding="utf-8"))
        assert schema["additionalProperties"] is False
        assert "traceability" in schema["required"]
        assert schema["properties"]["traceability"]["additionalProperties"] is False


def test_contract_example_lightweight_validation_passes() -> None:
    result = validate_preprocessor_contract_example_v0_91()
    assert result["passed"] is True
    assert result["failures"] == []
    assert result["checked_contract_blocks"] == 8


def test_public_api_objects_are_registered() -> None:
    api = set(list_public_api_objects_v0_91())
    assert "SolverInputContract" in api
    assert "HourlyClimateAndSolarContract" in api
    assert "write_preprocessor_contract_schema_hardening_report_files" in api


def test_public_api_dataclasses_can_be_instantiated() -> None:
    trace = PreprocessorTraceabilityReference(
        source_package="test",
        source_standard="test standard",
        source_version="v0",
        validation_status="validation_pending",
        audit_reference="test_ref",
    )
    settings = SolverSettingsContract(
        contract_id="settings",
        calculation_method="hourly_zone_solver",
        initialization_hours=1,
        annual_hours=8760,
        time_step_hours=1.0,
        traceability=trace,
    )
    climate = HourlyClimateAndSolarContract(
        contract_id="climate",
        source_standard="ISO 52010-1",
        total_hours=2,
        outdoor_air_temperature_c=(0.0, 1.0),
        solar_irradiance_by_orientation_w_m2={"SV": (0.0, 100.0)},
        traceability=trace,
    )
    profile = UseProfileContract(
        contract_id="profile",
        source_standard="EN 16798-1",
        total_hours=2,
        heating_setpoint_c=(20.0, 20.0),
        cooling_setpoint_c=(27.0, 27.0),
        internal_gains_w=(200.0, 200.0),
        ventilation_airflow_m3_s=(0.01, 0.01),
        traceability=trace,
    )
    elements = ElementThermalPropertiesContract(
        contract_id="opaque",
        source_standard="ISO 6946 / ISO 13786",
        elements=({"element_id": "E1", "area_m2": 10.0, "u_value_w_m2k": 0.3, "areal_heat_capacity_j_m2k": 100000.0, "node_count": 5},),
        traceability=trace,
    )
    solver_input = SolverInputContract(
        settings=settings,
        climate_and_solar=climate,
        use_profile=profile,
        element_thermal_properties=elements,
    )
    assert solver_input.settings.calculation_method == "hourly_zone_solver"
    assert solver_input.climate_and_solar.total_hours == 2


def test_summary_claim_gates_are_conservative() -> None:
    summary = summarize_preprocessor_contract_schema_hardening_v0_91()
    assert summary["contract_blocks_total"] == 8
    assert summary["schema_files_total"] == 8
    assert summary["public_api_stabilized"] is True
    assert summary["preprocessor_numeric_validation_claim_allowed"] is False
    assert summary["external_package_integration_claim_allowed"] is False
    assert summary["whole_standard_fully_validated_claim_allowed"] is False


def test_report_writer_creates_v091_files(tmp_path: Path) -> None:
    paths = write_preprocessor_contract_schema_hardening_report_files(tmp_path)
    assert Path(paths["json"]).exists()
    assert Path(paths["md"]).exists()
    text = Path(paths["md"]).read_text(encoding="utf-8")
    assert "Contract blocks" in text
    assert "Claim gates" in text
