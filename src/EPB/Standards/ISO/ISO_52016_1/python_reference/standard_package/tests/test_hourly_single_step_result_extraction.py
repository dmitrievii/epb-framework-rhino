from pathlib import Path

import pytest

from standard_core.hourly_single_step_result_extraction import (
    build_single_step_result_extraction_summary_35_36_37,
    extract_internal_air_temperature_from_solution_37_c,
    extract_internal_surface_temperature_records_36,
    load_hourly_single_step_result_extraction_metadata,
    mean_radiant_temperature_from_surface_records_36_c,
    operative_temperature_from_air_and_radiant_35_c,
    write_hourly_single_step_result_extraction_report_files,
)
from standard_core.hourly_state_vector import build_state_vector_layout_37


def _layout():
    return build_state_vector_layout_37(
        element_node_specs=[
            {"element_id": "wall_1", "node_count": 3, "element_type": "opaque", "zone_id": "ztc_1"},
            {"element_id": "window_1", "node_count": 2, "element_type": "window", "zone_id": "ztc_1"},
        ],
        zone_id="ztc_1",
    )


def _solution():
    return [5.0, 6.0, 18.0, 19.0, 20.0, 21.0]


def _area_records():
    return [
        {"element_id": "wall_1", "area_m2": 10.0},
        {"element_id": "window_1", "area_m2": 2.0},
    ]


def test_load_hourly_single_step_result_extraction_metadata():
    metadata = load_hourly_single_step_result_extraction_metadata()
    assert metadata["package_version"].startswith("v0.56")
    assert "Clause 6.5.5.3 / Equation (35)" in metadata["implemented_references"]


def test_extract_internal_air_temperature_from_solution_37_c():
    result = extract_internal_air_temperature_from_solution_37_c(_layout(), _solution())
    assert result["state_vector_index"] == 5
    assert result["internal_air_temperature_c"] == 21.0


def test_extract_internal_surface_temperature_records_36_uses_inside_nodes():
    records = extract_internal_surface_temperature_records_36(_layout(), _solution(), _area_records())
    by_element = {record["element_id"]: record for record in records}
    assert by_element["wall_1"]["internal_surface_node_number"] == 3
    assert by_element["wall_1"]["internal_surface_temperature_c"] == 20.0
    assert by_element["window_1"]["internal_surface_node_number"] == 2
    assert by_element["window_1"]["internal_surface_temperature_c"] == 19.0


def test_extract_internal_surface_temperature_records_36_requires_all_areas():
    with pytest.raises(ValueError, match="missing areas"):
        extract_internal_surface_temperature_records_36(_layout(), _solution(), {"wall_1": 10.0})


def test_mean_radiant_temperature_from_surface_records_36_c():
    records = extract_internal_surface_temperature_records_36(_layout(), _solution(), _area_records())
    result = mean_radiant_temperature_from_surface_records_36_c(records)
    assert result["total_area_m2"] == 12.0
    assert round(result["mean_radiant_temperature_c"], 6) == round((20.0 * 10.0 + 19.0 * 2.0) / 12.0, 6)


def test_operative_temperature_from_air_and_radiant_35_c():
    result = operative_temperature_from_air_and_radiant_35_c(21.0, 19.0)
    assert result["operative_temperature_c"] == 20.0


def test_summary_from_layout_solution_reports_temperatures_and_gates():
    summary = build_single_step_result_extraction_summary_35_36_37(
        {
            "layout": _layout(),
            "solution_vector_c": _solution(),
            "element_surface_areas_m2": _area_records(),
            "combined_heating_cooling_load_w": -300.0,
        }
    )
    assert summary["internal_air_temperature"]["internal_air_temperature_c"] == 21.0
    assert summary["load_split"] == {"heating_load_w": 0.0, "cooling_load_w": 300.0}
    assert summary["complete_hourly_time_loop"] is False
    assert summary["load_control_iteration_complete"] is False
    assert summary["clause_7_2_verified"] is False


def test_summary_from_linear_solution_input_reports_temperatures_and_gates():
    layout = _layout()
    n = layout["state_vector_length"]
    identity = [[1.0 if i == j else 0.0 for j in range(n)] for i in range(n)]
    summary = build_single_step_result_extraction_summary_35_36_37(
        {
            "zone_id": "ztc_1",
            "matrix_a": identity,
            "vector_b": _solution(),
            "layout": layout,
            "element_surface_areas_m2": _area_records(),
            "combined_heating_cooling_load_w": 500.0,
        }
    )
    assert summary["ready_for_single_step_temperature_reporting"] is True
    assert summary["load_split"] == {"heating_load_w": 500.0, "cooling_load_w": 0.0}
    assert summary["operative_temperature"]["operative_temperature_c"] > 20.0


def test_write_hourly_single_step_result_extraction_report_files(tmp_path: Path):
    summary = build_single_step_result_extraction_summary_35_36_37(
        {"layout": _layout(), "solution_vector_c": _solution(), "element_surface_areas_m2": _area_records()}
    )
    paths = write_hourly_single_step_result_extraction_report_files(summary, tmp_path, "case")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
