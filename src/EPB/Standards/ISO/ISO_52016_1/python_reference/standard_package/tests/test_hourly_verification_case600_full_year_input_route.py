from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.hourly_verification_case600_full_year_input_route import (
    assess_case600_full_year_input_route_readiness_7_2,
    build_case600_full_year_hourly_input_manifest_7_2,
    case600_full_year_hourly_input_route_smoke_input_7_2,
    extract_case600_hourly_slice_7_2,
    get_case600_required_full_year_hourly_fields_7_2,
    get_case600_verification_day_hour_indices_7_2,
    load_clause72_case600_full_year_hourly_input_route_metadata,
    summarize_clause72_case600_full_year_hourly_input_route,
    validate_case600_full_year_hourly_input_route_7_2,
    write_case600_full_year_input_route_report_files,
)


def test_metadata_loads():
    metadata = load_clause72_case600_full_year_hourly_input_route_metadata()
    assert metadata["case_identifier"] == "600"
    assert metadata["required_full_year_hourly_fields"]["hours_per_year"] == 8760


def test_required_fields_include_climate_and_solar_route():
    fields = get_case600_required_full_year_hourly_fields_7_2()
    assert "external_air_temperature_c" in fields["scalar_hourly_fields"]
    assert "direct_solar_irradiance_by_element_w_m2" in fields["element_indexed_hourly_fields"]


def test_verification_day_indices():
    assert get_case600_verification_day_hour_indices_7_2("january_4")["start_hour_index_zero_based"] == 72
    july = get_case600_verification_day_hour_indices_7_2("july_27")
    assert july["end_hour_index_exclusive"] - july["start_hour_index_zero_based"] == 24
    with pytest.raises(ValueError):
        get_case600_verification_day_hour_indices_7_2("january_5")


def test_smoke_input_is_structurally_valid_not_reference_weather():
    data = case600_full_year_hourly_input_route_smoke_input_7_2()
    assert data["hours_per_year"] == 8760
    validation = validate_case600_full_year_hourly_input_route_7_2(data)
    assert validation["is_valid"] is True
    assert validation["element_ids"] == ["south_window", "opaque_wall"]


def test_validate_detects_missing_or_wrong_length_fields():
    data = {"case_id": "600", "hours_per_year": 8760, "time_step_h": 1.0, "element_ids": ["south_window"]}
    validation = validate_case600_full_year_hourly_input_route_7_2(data)
    assert validation["is_valid"] is False
    assert any("missing required scalar hourly field" in item for item in validation["errors"])
    data = case600_full_year_hourly_input_route_smoke_input_7_2()
    data["external_air_temperature_c"] = [0.0]
    validation = validate_case600_full_year_hourly_input_route_7_2(data)
    assert validation["is_valid"] is False
    assert any("length must be 8760" in item for item in validation["errors"])


def test_manifest_for_blocked_minimal_input():
    manifest = build_case600_full_year_hourly_input_manifest_7_2({"case_id": "600"})
    assert manifest["route_status"] == "blocked_input_route"
    assert manifest["validation"]["is_valid"] is False


def test_extract_january_4_and_july_27_slices():
    data = case600_full_year_hourly_input_route_smoke_input_7_2()
    jan = extract_case600_hourly_slice_7_2(data, "external_air_temperature_c", "january_4")
    assert len(jan) == 24
    jul = extract_case600_hourly_slice_7_2(data, "direct_solar_irradiance_by_element_w_m2", "july_27", element_id="south_window")
    assert len(jul) == 24
    with pytest.raises(ValueError):
        extract_case600_hourly_slice_7_2(data, "direct_solar_irradiance_by_element_w_m2", "january_4")


def test_readiness_requires_explicit_flags():
    manifest = build_case600_full_year_hourly_input_manifest_7_2(case600_full_year_hourly_input_route_smoke_input_7_2())
    blocked = assess_case600_full_year_input_route_readiness_7_2(manifest, {})
    assert blocked["case600_full_year_hourly_input_route_ready"] is False
    ready = assess_case600_full_year_input_route_readiness_7_2(
        manifest,
        {
            "full_year_hourly_weather_available": True,
            "full_year_hourly_solar_available": True,
            "calendar_indexing_confirmed": True,
            "case600_geometry_and_construction_inputs_available": True,
            "solver_input_adapter_connected": True,
        },
    )
    assert ready["case600_full_year_hourly_input_route_ready"] is True
    assert ready["full_clause72_verification_passed"] is False


def test_summary_for_smoke_input_is_ready_when_flags_are_true():
    summary = summarize_clause72_case600_full_year_hourly_input_route(case600_full_year_hourly_input_route_smoke_input_7_2())
    assert summary["case600_input_route_ready"] is True
    assert summary["verification_passed"] is False
    assert summary["verification_day_slice_status"]["january_4"]["status"] == "available"


def test_summary_for_empty_input_is_blocked():
    summary = summarize_clause72_case600_full_year_hourly_input_route({})
    assert summary["case600_input_route_ready"] is False
    assert summary["status"] == "blocked_before_case600_solver_execution"


def test_write_report_files(tmp_path: Path):
    summary = summarize_clause72_case600_full_year_hourly_input_route({})
    paths = write_case600_full_year_input_route_report_files(summary, tmp_path, "case600_input_route")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    payload = json.loads(Path(paths["json"]).read_text(encoding="utf-8"))
    assert payload["case_identifier"] == "600"
