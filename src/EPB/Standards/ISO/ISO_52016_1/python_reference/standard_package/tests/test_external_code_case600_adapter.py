from __future__ import annotations

import json
from pathlib import Path

from standard_core.external_code_case600_adapter import (
    build_case600_neutral_case_7_2,
    build_case600_neutral_schema_7_2,
    build_external_code_case600_execution_plan_7_2,
    load_external_code_case600_adapter_metadata_v0_68,
    map_case600_neutral_case_to_external_code_inputs_7_2,
    summarize_external_code_case600_adapter_7_2,
    validate_case600_neutral_case_7_2,
    write_external_code_case600_adapter_report_files,
)


def test_metadata_loads_and_blocks_final_validation_claim():
    metadata = load_external_code_case600_adapter_metadata_v0_68()
    assert metadata["package_version"].startswith("v0.68")
    assert metadata["case_identifier"] == "600"
    assert metadata["claims"]["case600_validation_claim_allowed"] is False
    assert metadata["external_code_case600_adapter_result"]["hours"] == 8760


def test_neutral_schema_contains_external_runtime_globals():
    schema = build_case600_neutral_schema_7_2()
    assert schema["case_identifier"] == "600"
    assert schema["hours_per_year"] == 8760
    assert schema["external_code_route"] == "hourly detailed"
    assert set(schema["required_external_code_runtime_globals"]) == {"type_calculation", "Theta_e_air", "building_data_json"}
    assert any("summed" in item for item in schema["lossy_mappings"])


def test_generated_neutral_case_has_8760_hour_weather_and_solar_routes():
    neutral_case = build_case600_neutral_case_7_2()
    weather = neutral_case["weather"]
    assert neutral_case["case_identifier"] == "600"
    assert len(weather["external_air_temperature_c"]) == 8760
    assert len(weather["solar_altitude_angle_deg"]) == 8760
    assert len(weather["direct_solar_irradiance_by_orientation_w_m2"]["south"]) == 8760
    assert len(weather["diffuse_solar_irradiance_by_orientation_w_m2"]["roof"]) == 8760
    assert len(neutral_case["elements"]) == 7
    assert neutral_case["schedules"]["internal_heat_gain_w_m2"][0] == 4.167


def test_validate_neutral_case_accepts_generated_case_with_warnings():
    status = validate_case600_neutral_case_7_2(build_case600_neutral_case_7_2())
    assert status["status"] == "valid_for_external_code_mapping"
    assert status["blockers"] == []
    assert status["hours"] == 8760
    assert any("not_final_bestest_reference_input" in warning for warning in status["warnings"])


def test_map_neutral_case_to_external_code_runtime_globals_and_json_payload():
    payload = map_case600_neutral_case_to_external_code_inputs_7_2(build_case600_neutral_case_7_2())
    globals_ = payload["runtime_globals"]
    assert payload["status"] == "mapped_to_external_code_contract"
    assert globals_["type_calculation"] == "hourly detailed"
    assert len(globals_["Theta_e_air"]) == 8760
    data = json.loads(globals_["building_data_json"])
    assert data[0]["building_id"] == "BESTEST600_NEUTRAL_ADAPTER_CANDIDATE"
    zone = data[0]["zones"]["Z_CASE600"]
    assert len(zone["elements"]) == 7
    assert len(zone["elements"][-1]["I_sol"]) == 8760
    assert zone["elements"][-1]["subtype"] == "W"


def test_execution_plan_identifies_controlled_runtime_injection():
    plan = build_external_code_case600_execution_plan_7_2()
    assert plan["status"] == "ready_for_controlled_external_code_run"
    assert plan["entrypoint"] == "main(building_data_json)"
    assert plan["hours"] == 8760
    assert set(plan["runtime_globals_required"]) == {"type_calculation", "Theta_e_air", "building_data_json"}


def test_summary_records_mapping_and_no_final_validation_claim():
    summary = summarize_external_code_case600_adapter_7_2()
    assert summary["status"] == "case600_external_code_adapter_mapped_no_final_clause72_validation_claimed"
    assert summary["neutral_case_validation"]["status"] == "valid_for_external_code_mapping"
    assert summary["external_code_mapping_summary"]["element_count"] == 7
    assert summary["external_code_adapter_result"]["status"] == "adapter_run_recorded_not_final_clause72_validation"
    assert summary["final_clause_7_2_validation_claimed"] is False
    assert summary["next_step"].startswith("v0.69")


def test_write_case600_adapter_report_files(tmp_path: Path):
    summary = summarize_external_code_case600_adapter_7_2()
    paths = write_external_code_case600_adapter_report_files(summary, tmp_path, "case600_external_adapter")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "Final Clause 7.2 validation claimed: `False`" in Path(paths["markdown"]).read_text(encoding="utf-8")
