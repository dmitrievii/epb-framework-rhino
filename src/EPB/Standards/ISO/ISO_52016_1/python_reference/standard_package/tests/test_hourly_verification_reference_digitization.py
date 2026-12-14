from __future__ import annotations

from pathlib import Path

import pytest

from standard_core.hourly_verification_reference_digitization import (
    build_clause72_case_reference_dataset,
    compare_calculated_metric_to_digitized_reference_7_2,
    get_clause72_digitized_input_table,
    get_clause72_digitized_reference_table,
    get_clause72_monthly_climate_value_26,
    get_clause72_reference_metric_value,
    list_clause72_digitized_reference_metrics,
    load_clause72_digitized_verification_tables,
    summarize_hourly_method_verification_reference_tables_23_26_and_28_34_digitization,
    validate_clause72_digitized_tables,
    write_hourly_verification_reference_digitization_report_files,
)


def test_digitized_metadata_loads_expected_tables():
    metadata = load_clause72_digitized_verification_tables()
    assert metadata["clause"] == "7.2"
    assert metadata["digitized_tables"] == ["23", "24", "25", "26", "28", "29", "30", "31", "32", "33", "34"]


def test_input_table_23_lightweight_layer_data():
    table = get_clause72_digitized_input_table("23")
    wall = table["components"]["external_wall"]
    assert wall["total_surface_to_surface_resistance_m2k_w"] == pytest.approx(1.789)
    assert wall["layers_inside_to_outside"][1]["layer"] == "fiberglass_quilt"
    assert wall["layers_inside_to_outside"][1]["resistance_m2k_w"] == pytest.approx(1.650)


def test_input_table_24_heavyweight_floor_data():
    table = get_clause72_digitized_input_table("24")
    floor = table["components"]["floor"]
    assert floor["iso52016_class_specific_heat_capacity"] == "medium"
    assert floor["layers_inside_to_outside"][0]["layer"] == "concrete_slab"
    assert floor["total_surface_to_surface_resistance_m2k_w"] == pytest.approx(25.246)


def test_input_table_25_boundary_coefficients():
    table = get_clause72_digitized_input_table("25")
    assert table["coefficients"]["convective_internal_surface_hc_i"]["upwards"] == pytest.approx(5.0)
    assert table["coefficients"]["radiative_external_surface_hlr_e"]["horizontal"] == pytest.approx(4.14)


def test_table_26_south_total_solar_march():
    assert get_clause72_monthly_climate_value_26(metric_id="total_solar_irradiation_kwh_m2", orientation="S", month_index=3) == pytest.approx(151.4)
    assert get_clause72_monthly_climate_value_26(metric_id="external_air_temperature_c", month_index=1) == pytest.approx(-1.7)


def test_table_26_rejects_invalid_orientation():
    with pytest.raises(ValueError, match="orientation"):
        get_clause72_monthly_climate_value_26(metric_id="total_solar_irradiation_kwh_m2", orientation="SE", month_index=1)


def test_reference_table_28_annual_heating_value():
    table = get_clause72_digitized_reference_table("28")
    assert table["annual"]["600"] == pytest.approx(5133)
    assert table["monthly"]["940"][0] == pytest.approx(350)


def test_reference_table_29_annual_cooling_value():
    table = get_clause72_digitized_reference_table("29")
    assert table["annual"]["640"] == pytest.approx(7057)
    assert table["monthly"]["900"][5] == pytest.approx(0)


def test_reference_table_30_free_float_annual_average():
    table = get_clause72_digitized_reference_table("30")
    assert table["annual"]["900FF"] == pytest.approx(25.9)
    assert table["monthly"]["600FF"][6] == pytest.approx(35.0)


def test_reference_table_31_peak_loads():
    table = get_clause72_digitized_reference_table("31")
    assert table["heating_peak_kwh"]["940"] == pytest.approx(9.793)
    assert table["cooling_peak_kwh"]["600"] == pytest.approx(6.363)


def test_reference_table_32_temperature_stats():
    table = get_clause72_digitized_reference_table("32")
    assert table["max_c"]["600FF"] == pytest.approx(63.5)
    assert table["min_c"]["900FF"] == pytest.approx(-2.4)


def test_reference_table_33_january_4_hourly_loads():
    table = get_clause72_digitized_reference_table("33")
    assert len(table["hourly_signed_load_w"]["600"]) == 24
    assert table["hourly_signed_load_w"]["600"][10] == pytest.approx(-1478)
    assert table["day_heating_kwh"]["600"] == pytest.approx(60.983)


def test_reference_table_34_january_4_free_float_temperature():
    table = get_clause72_digitized_reference_table("34")
    assert len(table["hourly_operative_temperature_c"]["900FF"]) == 24
    assert table["hourly_operative_temperature_c"]["600FF"][6] == pytest.approx(-16.9)


def test_metric_list_contains_peak_and_hourly_metrics():
    metrics = list_clause72_digitized_reference_metrics()
    assert "heating_peak_kwh" in metrics
    assert "january_4_hourly_signed_load_w" in metrics


def test_case_600_dataset_contains_monthly_and_peak_outputs():
    dataset = build_clause72_case_reference_dataset("600")
    assert dataset["metrics"]["annual_heating_need_kwh"] == pytest.approx(5133)
    assert dataset["metrics"]["heating_peak_kwh"] == pytest.approx(4.351)
    assert len(dataset["metrics"]["january_4_hourly_signed_load_w"]) == 24


def test_case_900ff_dataset_contains_free_float_temperature_outputs():
    dataset = build_clause72_case_reference_dataset("900FF")
    assert dataset["metrics"]["free_float_min_operative_temperature_c"] == pytest.approx(-2.4)
    assert len(dataset["metrics"]["january_4_hourly_operative_temperature_c"]) == 24
    assert "34" in dataset["source_tables"]


def test_reference_metric_value_getters():
    assert get_clause72_reference_metric_value("600", "monthly_heating_need_kwh", month_index=1) == pytest.approx(1005.0)
    assert get_clause72_reference_metric_value("640", "january_4_hourly_signed_load_w", hour_index=8) == pytest.approx(6690.0)
    assert get_clause72_reference_metric_value("900FF", "free_float_average_operative_temperature_c") == pytest.approx(26.0)


def test_reference_metric_value_rejects_ambiguous_series_access():
    with pytest.raises(ValueError, match="month_index or hour_index"):
        get_clause72_reference_metric_value("600", "monthly_heating_need_kwh")


def test_digitized_table_validation_passes():
    validation = validate_clause72_digitized_tables()
    assert validation["valid"] is True
    assert validation["errors"] == []


def test_digitized_reference_comparison_passes_with_explicit_tolerance():
    row = compare_calculated_metric_to_digitized_reference_7_2(
        case_identifier="600",
        metric_id="annual_heating_need_kwh",
        calculated_value=5133.5,
        absolute_tolerance=1.0,
    )
    assert row["pass_fail"] == "pass"
    assert row["absolute_error"] == pytest.approx(0.5)


def test_digitized_reference_comparison_fails_outside_tolerance():
    row = compare_calculated_metric_to_digitized_reference_7_2(
        case_identifier="600",
        metric_id="annual_heating_need_kwh",
        calculated_value=5135.0,
        absolute_tolerance=1.0,
    )
    assert row["pass_fail"] == "fail"


def test_summary_builds_all_case_datasets():
    summary = summarize_hourly_method_verification_reference_tables_23_26_and_28_34_digitization({})
    assert summary["validation"]["valid"] is True
    assert len(summary["case_reference_datasets"]) == 6
    assert summary["verification_passed"] is False
    assert "28" in summary["digitized_reference_output_tables"]


def test_summary_optional_comparison():
    summary = summarize_hourly_method_verification_reference_tables_23_26_and_28_34_digitization(
        {
            "case_identifiers": ["600"],
            "comparison": {
                "case_identifier": "600",
                "metric_id": "annual_heating_need_kwh",
                "calculated_value": 5133.0,
                "absolute_tolerance": 0.0,
            },
        }
    )
    assert summary["comparison"]["pass_fail"] == "pass"


def test_write_reference_digitization_report_files(tmp_path: Path):
    summary = summarize_hourly_method_verification_reference_tables_23_26_and_28_34_digitization({"case_identifiers": ["600"]})
    paths = write_hourly_verification_reference_digitization_report_files(summary, tmp_path, "digitization")
    assert Path(paths["json_report_path"]).exists()
    assert Path(paths["markdown_report_path"]).read_text(encoding="utf-8").startswith("# Clause 7.2")
