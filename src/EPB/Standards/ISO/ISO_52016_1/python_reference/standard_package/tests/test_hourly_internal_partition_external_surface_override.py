from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.hourly_internal_partition_external_surface_override import (
    build_internal_partition_external_surface_override_matrix_row_spec_42,
    evaluate_internal_partition_external_surface_override_residual_42,
    get_internal_partition_external_surface_override_parameters_42,
    get_internal_partition_external_surface_state_vector_indices_42,
    load_internal_partition_external_surface_override_metadata,
    summarize_hourly_solver_internal_partition_external_surface_override_6_5_6_3,
    write_internal_partition_external_surface_override_report_files,
)
from standard_core.hourly_state_vector import build_state_vector_layout_37


def _layout():
    return build_state_vector_layout_37([{"element_id": "partition", "node_count": 5}])


def _sample_input() -> dict[str, object]:
    return {
        "zone_id": "ztc_1",
        "element_node_specs": [{"element_id": "partition", "node_count": 5, "element_type": "internal_partition"}],
        "element_id": "partition",
        "external_surface_node_number": 1,
        "areal_heat_capacity_j_m2k": 7200.0,
        "time_step_s": 3600.0,
        "conductance_to_next_node_w_m2k": 1.0,
        "previous_external_surface_temperature_c": 20.0,
        "external_environment_temperature_c": 99.0,
        "state_vector_temperatures_c": [20.0, 20.0, 20.0, 20.0, 20.0, 20.0],
    }


def test_load_internal_partition_external_surface_override_metadata():
    metadata = load_internal_partition_external_surface_override_metadata()
    assert metadata["equation"] == "42"
    assert metadata["clause"] == "6.5.6.3.6"
    assert len(metadata["implemented_functions"]) == 7


def test_get_internal_partition_external_surface_override_parameters_42():
    params = get_internal_partition_external_surface_override_parameters_42()
    assert params["equation"] == "42"
    assert params["external_convective_heat_transfer_coefficient_w_m2k"] == 0.0
    assert params["external_radiative_heat_transfer_coefficient_w_m2k"] == 0.0
    assert params["solar_absorption_coefficient"] == 0.0
    assert params["sky_heat_flow_rate_w_m2"] == 0.0


def test_internal_partition_indices_select_external_side_and_next_nodes():
    indices = get_internal_partition_external_surface_state_vector_indices_42(_layout(), "partition")
    assert indices["external_surface_index"] == 0
    assert indices["next_construction_node_index"] == 1
    assert indices["external_surface_node_number"] == 1
    assert indices["equation"] == "42"


def test_internal_partition_indices_reject_non_external_side_node():
    with pytest.raises(ValueError, match="must be 1"):
        get_internal_partition_external_surface_state_vector_indices_42(_layout(), "partition", external_surface_node_number=2)


def test_internal_partition_indices_reject_missing_element():
    with pytest.raises(ValueError):
        get_internal_partition_external_surface_state_vector_indices_42(_layout(), "missing")


def test_build_internal_partition_external_surface_override_matrix_row_spec_42():
    row = build_internal_partition_external_surface_override_matrix_row_spec_42(
        _layout(),
        "partition",
        areal_heat_capacity_j_m2k=7200.0,
        time_step_s=3600.0,
        conductance_to_next_node_w_m2k=1.0,
        previous_external_surface_temperature_c=20.0,
        external_environment_temperature_c=99.0,
    )
    assert row.equation_reference == "42"
    assert row.row_kind == "internal_partition_external_surface_override"
    assert row.row_index == 0
    assert row.coefficient_by_index == {0: 3.0, 1: -1.0}
    assert row.rhs_value == pytest.approx(40.0)
    assert "h_ce=0.0" in row.notes


def test_build_internal_partition_external_surface_override_zero_boundary():
    row = build_internal_partition_external_surface_override_matrix_row_spec_42(
        _layout(),
        "partition",
        0.0,
        3600.0,
        0.0,
        20.0,
    )
    assert row.coefficient_by_index == {0: 0.0, 1: -0.0}
    assert row.rhs_value == 0.0


def test_build_internal_partition_external_surface_override_rejects_negative_conductance():
    with pytest.raises(ValueError, match="conductance_to_next_node_w_m2k"):
        build_internal_partition_external_surface_override_matrix_row_spec_42(_layout(), "partition", 0.0, 3600.0, -1.0, 20.0)


def test_build_internal_partition_external_surface_override_rejects_row_index_mismatch():
    with pytest.raises(ValueError, match="row_index"):
        build_internal_partition_external_surface_override_matrix_row_spec_42(_layout(), "partition", 0.0, 3600.0, 0.0, 20.0, row_index=1)


def test_evaluate_internal_partition_external_surface_override_residual_42():
    assert evaluate_internal_partition_external_surface_override_residual_42({"coefficient_by_index": {"0": 2.0}, "rhs_value": 4.0}, [3.0]) == 2.0


def test_evaluate_internal_partition_external_surface_override_residual_rejects_short_vector():
    row = build_internal_partition_external_surface_override_matrix_row_spec_42(_layout(), "partition", 0.0, 3600.0, 1.0, 20.0)
    with pytest.raises(ValueError, match="out of state-vector range"):
        evaluate_internal_partition_external_surface_override_residual_42(row, [20.0])


def test_summary_builds_partial_matrix_with_equation_42_row():
    summary = summarize_hourly_solver_internal_partition_external_surface_override_6_5_6_3(_sample_input())
    assert summary["equation"] == "42"
    assert summary["inserted_row_count"] == 1
    assert summary["override_parameters"]["solar_absorption_coefficient"] == 0.0
    assert summary["matrix_row_spec"]["coefficient_by_index"]["0"] == pytest.approx(3.0)
    assert "no_complete_element_row_set" in summary["release_gate"]


def test_summary_can_include_matrix_values():
    data = _sample_input()
    data["include_matrix_values"] = True
    summary = summarize_hourly_solver_internal_partition_external_surface_override_6_5_6_3(data)
    assert summary["matrix_a"][0][0] == pytest.approx(3.0)
    assert summary["vector_b"][0] == pytest.approx(40.0)


def test_write_internal_partition_external_surface_override_report_files(tmp_path: Path):
    summary = summarize_hourly_solver_internal_partition_external_surface_override_6_5_6_3(_sample_input())
    paths = write_internal_partition_external_surface_override_report_files(summary, tmp_path, "eq42")
    assert Path(paths["json_report_path"]).exists()
    assert Path(paths["markdown_report_path"]).exists()
    data = json.loads(Path(paths["json_report_path"]).read_text(encoding="utf-8"))
    assert data["equation"] == "42"
