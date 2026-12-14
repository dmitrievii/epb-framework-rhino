import pytest

from standard_core.air_balance_terms import (
    DerivedAirBalanceTermsInput,
    PrescribedSensibleLoadInput,
    ThermalBridgeAirTermInput,
    VentilationAirTermInput,
    build_derived_air_balance_terms_c,
    build_surface_air_system_with_derived_air_balance_terms_c,
    calculate_convective_sensible_load_component_w,
    calculate_thermal_bridge_air_term_c,
    calculate_ventilation_air_term_c,
    derived_air_balance_terms_to_air_balance_input_c,
    surface_air_derived_air_terms_build_result_to_dict,
)
from standard_core.coefficient_builder import InternalSurfaceBalanceInput


def test_calculate_ventilation_air_term_linearization():
    term = calculate_ventilation_air_term_c(VentilationAirTermInput(1000.0, 1.0, 0.05, 10.0, 20.0))
    assert term.known_heat_flow_to_air_w == pytest.approx(500.0)
    assert term.air_temperature_coefficient_w_k == pytest.approx(-50.0)
    assert term.heat_flow_at_reference_w == pytest.approx(-500.0)


def test_calculate_thermal_bridge_air_term_linearization():
    term = calculate_thermal_bridge_air_term_c(ThermalBridgeAirTermInput([2.0], [0.5], [], 0.0, 20.0))
    assert term.known_heat_flow_to_air_w == pytest.approx(0.0)
    assert term.air_temperature_coefficient_w_k == pytest.approx(1.0)
    assert term.heat_flow_at_reference_w == pytest.approx(20.0)


def test_calculate_convective_sensible_load_component():
    assert calculate_convective_sensible_load_component_w(PrescribedSensibleLoadInput(100.0, 0.8)) == pytest.approx(80.0)
    assert calculate_convective_sensible_load_component_w(PrescribedSensibleLoadInput(-50.0, 0.6)) == pytest.approx(-30.0)


def test_build_derived_air_balance_terms_aggregates_components():
    result = build_derived_air_balance_terms_c(
        DerivedAirBalanceTermsInput(
            ventilation_terms=[VentilationAirTermInput(1000.0, 1.0, 0.05, 10.0)],
            thermal_bridge_terms=[ThermalBridgeAirTermInput([2.0], [0.5], [], 0.0)],
            convective_internal_gain_w=300.0,
            solar_to_air_heat_flow_w=100.0,
            ventilated_air_layer_heat_flow_w=0.0,
            prescribed_sensible_load=PrescribedSensibleLoadInput(100.0, 0.8),
        )
    )
    assert result.known_heat_flow_to_air_w == pytest.approx(980.0)
    assert result.additional_air_temperature_coefficient_w_k == pytest.approx(-49.0)
    assert result.components["convective_sensible_load_w"] == pytest.approx(80.0)


def test_convert_derived_terms_to_air_balance_input():
    result = build_derived_air_balance_terms_c(DerivedAirBalanceTermsInput(ventilation_terms=[VentilationAirTermInput(1000.0, 1.0, 0.05, 10.0)]))
    air_balance = derived_air_balance_terms_to_air_balance_input_c(result)
    assert air_balance.known_heat_flow_to_air_w == pytest.approx(500.0)
    assert air_balance.additional_air_temperature_coefficient_w_k == pytest.approx(-50.0)


def test_build_surface_air_system_with_derived_air_balance_terms_solves():
    surfaces = [
        InternalSurfaceBalanceInput(1, 10.0, 3.0),
        InternalSurfaceBalanceInput(2, 15.0, 2.0),
    ]
    air_terms = DerivedAirBalanceTermsInput(
        ventilation_terms=[VentilationAirTermInput(1000.0, 1.0, 0.05, 10.0)],
        thermal_bridge_terms=[ThermalBridgeAirTermInput([2.0], [0.5], [], 0.0)],
        convective_internal_gain_w=300.0,
        solar_to_air_heat_flow_w=100.0,
        prescribed_sensible_load=PrescribedSensibleLoadInput(100.0, 0.8),
    )
    result = build_surface_air_system_with_derived_air_balance_terms_c(surfaces, air_terms, solve=True)
    assert result.derived_air_terms.known_heat_flow_to_air_w == pytest.approx(980.0)
    assert result.surface_air_result.solution.temperatures_c == pytest.approx([20.0, 20.0, 20.0])
    assert max(abs(x) for x in result.surface_air_result.solution.residuals) < 1e-10


def test_surface_air_derived_air_terms_build_result_to_dict():
    surfaces = [InternalSurfaceBalanceInput(1, 10.0, 2.0)]
    result = build_surface_air_system_with_derived_air_balance_terms_c(surfaces, DerivedAirBalanceTermsInput(), solve=False)
    payload = surface_air_derived_air_terms_build_result_to_dict(result)
    assert "derived_air_terms" in payload
    assert "surface_air_result" in payload


def test_air_term_validation_boundaries():
    with pytest.raises(ValueError):
        calculate_ventilation_air_term_c(VentilationAirTermInput(0.0, 1.0, 0.05, 10.0))
    with pytest.raises(ValueError):
        calculate_convective_sensible_load_component_w(PrescribedSensibleLoadInput(10.0, 1.2))
    with pytest.raises(ValueError):
        calculate_thermal_bridge_air_term_c(ThermalBridgeAirTermInput([1.0], [0.5, 0.6], [], 0.0))
