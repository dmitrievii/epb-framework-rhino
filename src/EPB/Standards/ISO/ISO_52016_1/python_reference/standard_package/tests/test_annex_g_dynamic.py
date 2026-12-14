import math
import pytest

from standard_core.annex_g_dynamic import (
    build_dynamic_transparent_method_b_approximation_route,
    dynamic_g_value_monthly_weighted,
    dynamic_solar_transmittance_monthly_weighted,
    dynamic_u_value_monthly_weighted_w_m2k,
    dynamic_visual_transmittance_monthly_weighted,
    get_annex_g_choice_and_default_tables,
    monthly_effective_g_value_with_movable_shading,
    monthly_effective_u_value_window_with_shutter_w_m2k,
    summarize_annex_g_dynamic_transparent_building_elements_start,
    validate_dynamic_state_property,
)


def test_validate_dynamic_state_property_fraction():
    assert validate_dynamic_state_property(0.55, "g") == 0.55
    with pytest.raises(ValueError):
        validate_dynamic_state_property(1.2, "g")
    assert validate_dynamic_state_property(1.2, "U", allow_above_one=True) == 1.2


def test_dynamic_u_value_monthly_weighted_equation_g1():
    result = dynamic_u_value_monthly_weighted_w_m2k([1.2, 0.8], [10.0, 30.0])
    assert math.isclose(result, 0.9)


def test_dynamic_u_value_monthly_weighted_zero_weight_error():
    with pytest.raises(ValueError):
        dynamic_u_value_monthly_weighted_w_m2k([1.2, 0.8], [0.0, 0.0])


def test_dynamic_g_value_monthly_weighted_equation_g2():
    result = dynamic_g_value_monthly_weighted([0.6, 0.2], [100.0, 300.0])
    assert math.isclose(result, 0.3)


def test_dynamic_g_value_rejects_fraction_above_one():
    with pytest.raises(ValueError):
        dynamic_g_value_monthly_weighted([0.6, 1.2], [100.0, 300.0])


def test_dynamic_solar_transmittance_monthly_weighted_equation_g3():
    result = dynamic_solar_transmittance_monthly_weighted([0.5, 0.1], [100.0, 300.0])
    assert math.isclose(result, 0.2)


def test_dynamic_visual_transmittance_monthly_weighted_equation_g4():
    result = dynamic_visual_transmittance_monthly_weighted([0.7, 0.2], [200.0, 300.0])
    assert math.isclose(result, 0.4)


def test_monthly_effective_u_value_window_with_shutter_equation_g5():
    result = monthly_effective_u_value_window_with_shutter_w_m2k(0.25, 1.2, 0.8)
    assert math.isclose(result, 1.1)
    assert monthly_effective_u_value_window_with_shutter_w_m2k(0.0, 1.2, 0.8) == 1.2
    assert monthly_effective_u_value_window_with_shutter_w_m2k(1.0, 1.2, 0.8) == 0.8


def test_monthly_effective_g_value_with_movable_shading_equation_g6():
    result = monthly_effective_g_value_with_movable_shading(0.5, 0.6, 0.2)
    assert math.isclose(result, 0.4)
    assert monthly_effective_g_value_with_movable_shading(0.0, 0.6, 0.2) == 0.6
    assert monthly_effective_g_value_with_movable_shading(1.0, 0.6, 0.2) == 0.2


def test_mismatched_lengths_raise_value_error():
    with pytest.raises(ValueError):
        dynamic_solar_transmittance_monthly_weighted([0.5, 0.1], [100.0])


def test_get_annex_g_choice_and_default_tables():
    data = get_annex_g_choice_and_default_tables()
    assert data["metadata"]["annex"] == "G"
    assert "table_a44" in data["tables"]
    assert data["tables"]["table_b44"]["status"] == "implemented_as_data"


def test_summarize_annex_g_dynamic_transparent_building_elements_start():
    result = summarize_annex_g_dynamic_transparent_building_elements_start({
        "temperature_weighted_u": {
            "u_values_w_m2k": [1.2, 0.8],
            "temperature_differences_k": [10.0, 30.0],
        },
        "solar_weighted_g": {
            "g_values": [0.6, 0.2],
            "solar_irradiances_w_m2": [100.0, 300.0],
        },
        "solar_weighted_tau_sol": {
            "solar_transmittances": [0.5, 0.1],
            "solar_irradiances_w_m2": [100.0, 300.0],
        },
        "illuminance_weighted_tau_vis": {
            "visual_transmittances": [0.7, 0.2],
            "daylight_illuminances_lx": [200.0, 300.0],
        },
        "movable_shutter": {
            "fraction_time_shutter_in_use": 0.25,
            "window_u_value_w_m2k": 1.2,
            "window_shutter_u_value_w_m2k": 0.8,
        },
        "movable_shading": {
            "fraction_time_shading_in_use": 0.5,
            "glazing_g_value_without_shading": 0.6,
            "glazing_g_value_with_shading": 0.2,
        },
    })
    assert math.isclose(result["temperature_weighted_u"]["monthly_dynamic_u_value_w_m2k"], 0.9)
    assert math.isclose(result["solar_weighted_g"]["monthly_dynamic_g_value"], 0.3)
    assert math.isclose(result["solar_weighted_tau_sol"]["monthly_dynamic_solar_transmittance"], 0.2)
    assert math.isclose(result["illuminance_weighted_tau_vis"]["monthly_dynamic_visual_transmittance"], 0.4)
    assert math.isclose(result["movable_shutter"]["monthly_effective_u_value_w_m2k"], 1.1)
    assert math.isclose(result["movable_shading"]["monthly_effective_g_value"], 0.4)


def test_build_dynamic_transparent_method_b_approximation_route():
    route = build_dynamic_transparent_method_b_approximation_route(
        boundary_conditions_known_a_priori=False,
        selected_state_id="closed",
        selected_property_values={"u_value_w_m2k": 0.8, "g_value": 0.2},
        correction_factors={"thermal_inertia_factor": 1.0},
    )
    assert route["method_b_required"] is True
    assert route["selected_state_id"] == "closed"
    assert route["correction_factors"]["thermal_inertia_factor"] == pytest.approx(1.0)
    method_a_route = build_dynamic_transparent_method_b_approximation_route(True)
    assert method_a_route["method_b_required"] is False
    with pytest.raises(ValueError):
        build_dynamic_transparent_method_b_approximation_route(False)
    with pytest.raises(ValueError):
        build_dynamic_transparent_method_b_approximation_route(False, "bad", {"g_value": 1.5})


def test_summarize_annex_g_dynamic_includes_method_b_route():
    result = summarize_annex_g_dynamic_transparent_building_elements_start({
        "method_b_route": {
            "boundary_conditions_known_a_priori": False,
            "selected_state_id": "closed",
            "selected_property_values": {"u_value_w_m2k": 0.8},
        }
    })
    assert result["method_b_route"]["method_b_required"] is True
    assert "G.2.2.2.1 Method B approximation route scaffold" in result["implemented_procedures"]
