from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.quality_control_report import (
    build_design_load_calculation_report_7_1_4,
    build_energy_need_calculation_report_7_1_2,
    build_internal_temperature_calculation_report_7_1_3,
    check_report_completeness_7_1,
    get_clause71_report_requirements,
    load_quality_control_report_metadata,
    summarize_quality_control_calculation_report_7_1,
    write_quality_control_report_files,
)


def _calculation_reference() -> dict[str, object]:
    return {
        "standard_reference": "ISO 52016-1:2017 Clause 7.1",
        "purpose": "audit precheck",
        "building_description": "single-zone test building",
        "building_location": "not a validation case",
        "method": "hourly",
        "zone_partitioning": {"ztc_1": ["space_1"]},
        "input_data_justification": [
            {"input_name": "test input", "source": "explicit test fixture", "justification": "unit test"}
        ],
    }


def _hourly_energy_report_input() -> dict[str, object]:
    return {
        "report_type": "energy_need_hourly",
        "calculation_reference": _calculation_reference(),
        "monthly_zone_results": [
            {
                "zone_id": "ztc_1",
                "month_index": 1,
                "mean_indoor_operative_temperature_c": 20.1,
                "mean_indoor_air_temperature_c": 20.0,
                "mean_outdoor_temperature_c": -1.0,
                "mean_global_solar_radiation_horizontal_w_m2": 55.0,
                "transmission_heat_transfer_kwh": 120.0,
                "ventilation_heat_transfer_kwh": 30.0,
                "internal_heat_gains_kwh": 40.0,
                "solar_heat_gains_kwh": 25.0,
                "heating_need_kwh": 85.0,
                "cooling_need_kwh": 0.0,
            }
        ],
        "whole_building_results": {
            "annual_heating_need_kwh": 850.0,
            "annual_cooling_need_kwh": 120.0,
        },
        "hourly_output_availability": {
            "outdoor_temperature": True,
            "global_solar_radiation": True,
            "internal_operative_temperature": True,
            "heating_cooling_load": True,
        },
    }


def test_metadata_loads():
    metadata = load_quality_control_report_metadata()
    assert metadata["clause"] == "7.1"
    assert "ISO52016_PROC_7_1_QUALITY_CONTROL_CALCULATION_REPORT" in metadata["implemented_audit_ids"]


def test_get_clause71_report_requirements():
    requirements = get_clause71_report_requirements()
    assert requirements["energy_need_hourly"]["method"] == "hourly"
    assert requirements["design_load"]["clause"] == "7.1.4"


def test_hourly_energy_need_report_completeness_passes():
    completeness = check_report_completeness_7_1(_hourly_energy_report_input(), "energy_need_hourly")
    assert completeness["passed"] is True
    assert completeness["missing_fields"] == []


def test_hourly_energy_need_report_completeness_fails_for_missing_hourly_availability():
    data = _hourly_energy_report_input()
    data.pop("hourly_output_availability")
    completeness = check_report_completeness_7_1(data, "energy_need_hourly")
    assert completeness["passed"] is False
    assert "hourly_output_availability" in completeness["missing_fields"]


def test_build_hourly_energy_need_report():
    report = build_energy_need_calculation_report_7_1_2(_hourly_energy_report_input())
    assert report["clause"] == "7.1.2"
    assert report["completeness"]["passed"] is True


def test_internal_temperature_report_detects_missing_time_convention():
    report = build_internal_temperature_calculation_report_7_1_3(
        {
            "calculation_reference": _calculation_reference(),
            "input_data": {
                "climatic_data_description": "hourly external air temperature and solar intensity fixture",
                "building_characteristics_description": "single-zone fixture",
                "zone_volume_m3": 250.0,
                "opaque_elements": [],
                "glazed_elements": [],
            },
            "output_data": {
                "ventilation_air_change_rate_series_available": True,
                "internal_source_heat_flow_series_available": True,
                "air_temperature_series_available": True,
                "mean_radiant_temperature_series_available": True,
                "predicted_temperatures_for_calculation_period_only": True,
            },
        }
    )
    assert report["report_type"] == "internal_temperature"
    assert report["completeness"]["passed"] is False
    assert "time_convention" in report["completeness"]["missing_fields"]


def test_design_load_report_completeness_passes():
    report = build_design_load_calculation_report_7_1_4(
        {
            "calculation_reference": _calculation_reference(),
            "hourly_method_reference": "ISO 52016-1 hourly method fixture",
            "climatic_data_specification": "design climate fixture",
            "deviations_from_energy_need_method": "none in unit test",
            "design_load_results": {
                "design_sensible_heating_load_w": 5200.0,
                "design_sensible_cooling_load_w": 6100.0,
                "design_latent_humidification_load_w": 0.0,
                "design_latent_dehumidification_load_w": 0.0,
            },
        }
    )
    assert report["clause"] == "7.1.4"
    assert report["completeness"]["passed"] is True


def test_summarize_quality_control_report_dispatches_hourly_energy_need():
    summary = summarize_quality_control_calculation_report_7_1(_hourly_energy_report_input())
    assert summary["clause"] == "7.1"
    assert summary["selected_report_type"] == "energy_need_hourly"
    assert summary["complete"] is True


def test_summarize_quality_control_report_rejects_unknown_report_type():
    with pytest.raises(ValueError, match="report_type"):
        summarize_quality_control_calculation_report_7_1({"report_type": "unknown"})


def test_write_quality_control_report_files(tmp_path: Path):
    summary = summarize_quality_control_calculation_report_7_1(_hourly_energy_report_input())
    paths = write_quality_control_report_files(summary, tmp_path, "qc_test")
    json_path = Path(paths["json_report_path"])
    md_path = Path(paths["markdown_report_path"])
    assert json.loads(json_path.read_text(encoding="utf-8"))["selected_report_type"] == "energy_need_hourly"
    assert "Quality-control calculation report" in md_path.read_text(encoding="utf-8")
