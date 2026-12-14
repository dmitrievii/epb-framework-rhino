from __future__ import annotations

import pytest

from standard_core.thermal_coupling import (
    is_thermally_uncoupled_selection,
    summarize_thermal_coupling_input,
    validate_thermal_coupling_properties,
    validate_thermal_coupling_selection,
)


def test_validate_thermal_coupling_selection_normal_and_invalid():
    assert validate_thermal_coupling_selection("thermally_uncoupled") == "thermally_uncoupled"
    assert validate_thermal_coupling_selection("THERMALLY_COUPLED") == "thermally_coupled"
    with pytest.raises(ValueError):
        validate_thermal_coupling_selection("automatic_guess")


def test_is_thermally_uncoupled_selection():
    assert is_thermally_uncoupled_selection("thermally_uncoupled") is True
    assert is_thermally_uncoupled_selection("thermally_coupled") is False


def test_validate_thermal_coupling_properties_normal_boundary_and_sign():
    props = validate_thermal_coupling_properties("Z1", "Z2", 10.0, 1.0, 0.5, ["Z1", "Z2"])
    assert props.transmission_heat_transfer_w_k == pytest.approx(10.0)
    zero = validate_thermal_coupling_properties("Z1", "Z2", 0.0, 0.0, 0.0, ["Z1", "Z2"])
    assert zero.ventilation_heat_transfer_from_to_w_k == pytest.approx(0.0)
    with pytest.raises(ValueError):
        validate_thermal_coupling_properties("Z1", "Z2", -1.0, 0.0, 0.0, ["Z1", "Z2"])
    with pytest.raises(ValueError):
        validate_thermal_coupling_properties("Z1", "Z1", 0.0, 0.0, 0.0, ["Z1", "Z2"])
    with pytest.raises(ValueError):
        validate_thermal_coupling_properties("Z1", "Z3", 0.0, 0.0, 0.0, ["Z1", "Z2"])


def test_summarize_uncoupled_input():
    result = summarize_thermal_coupling_input("thermally_uncoupled", ["Z1", "Z2"])
    assert result["status"] == "thermally_uncoupled_no_interzone_heat_transfer_modelled"
    assert result["annex_d_solver_required"] is False
    assert result["coupling_properties"] == []
    with pytest.raises(ValueError):
        summarize_thermal_coupling_input("thermally_uncoupled", ["Z1", "Z2"], [{"zone_from_id": "Z1", "zone_to_id": "Z2"}])


def test_summarize_coupled_input_requires_annex_d_solver():
    result = summarize_thermal_coupling_input(
        "thermally_coupled",
        ["Z1", "Z2"],
        [{
            "zone_from_id": "Z1",
            "zone_to_id": "Z2",
            "transmission_heat_transfer_w_k": 20.0,
            "ventilation_heat_transfer_from_to_w_k": 2.0,
            "ventilation_heat_transfer_to_from_w_k": 1.0,
        }],
    )
    assert result["annex_d_solver_required"] is True
    assert result["annex_d_solver_implemented"] is False
    assert result["coupling_properties"][0]["transmission_heat_transfer_w_k"] == pytest.approx(20.0)
    with pytest.raises(ValueError):
        summarize_thermal_coupling_input("thermally_coupled", ["Z1"])
    with pytest.raises(ValueError):
        summarize_thermal_coupling_input("thermally_coupled", ["Z1", "Z2"])


def test_summarize_both_methods_allowed_policy():
    result = summarize_thermal_coupling_input("both_methods_allowed", ["Z1", "Z2"])
    assert result["status"] == "policy_allows_both_methods_no_calculation_method_selected"
    assert result["annex_d_solver_required"] == "depends_on_selected_method"
