from pathlib import Path
import csv
import math

import pytest

from standard_core.control import environmental_property_linear_hysteresis
from standard_core.daylight import (
    daylight_glare_probability,
    external_illuminance_from_irradiance,
    internal_desk_illuminance,
)
from standard_core.equations import implemented_equation_ids

ROOT = Path(__file__).resolve().parents[1]


def test_equation_inventory_has_required_columns():
    path = ROOT / "audit_inventory" / "equation_inventory.csv"
    with path.open(newline="", encoding="utf-8") as handle:
        reader = csv.DictReader(handle)
        columns = set(reader.fieldnames or [])
    required = {
        "audit_id", "standard", "clause", "annex", "page", "equation_number",
        "topic", "normative_status", "short_description", "input_variables",
        "output_variables", "units", "time_basis", "planned_module", "planned_function",
        "implementation_status", "test_status", "validation_status", "comments"
    }
    assert required.issubset(columns)


def test_equation_inventory_statuses_are_allowed():
    allowed = {
        "implemented", "implemented_as_data", "implemented_as_validation_reference",
        "no_code_informative", "no_code_explanatory", "external_reference_required",
        "not_yet_implemented"
    }
    path = ROOT / "audit_inventory" / "equation_inventory.csv"
    with path.open(newline="", encoding="utf-8") as handle:
        for row in csv.DictReader(handle):
            assert row["implementation_status"] in allowed


def test_implemented_equation_ids_returns_set():
    implemented = implemented_equation_ids(ROOT)
    assert isinstance(implemented, set)
    assert {"ISO52016-3-EQ-001", "ISO52016-3-EQ-002", "ISO52016-3-EQ-003", "ISO52016-3-EQ-004"}.issubset(implemented)


def test_formula_1_environmental_property_linear_hysteresis_normal_case():
    result = environmental_property_linear_hysteresis(
        environmental_parameter_current_x_unit=25.0,
        environmental_parameter_previous_x_unit=24.0,
        environmental_parameter_min_x_unit=20.0,
        environmental_parameter_max_x_unit=30.0,
        property_min_dimensionless=0.6,
        property_max_dimensionless=0.2,
        hysteresis_difference_x_unit=0.0,
    )
    assert result == pytest.approx(0.4)


def test_formula_1_environmental_property_linear_hysteresis_boundary_states():
    at_min = environmental_property_linear_hysteresis(20.0, 20.0, 20.0, 30.0, 0.6, 0.2, 0.0)
    at_max = environmental_property_linear_hysteresis(30.0, 30.0, 20.0, 30.0, 0.6, 0.2, 0.0)
    increasing_with_hysteresis = environmental_property_linear_hysteresis(25.0, 24.0, 20.0, 30.0, 0.6, 0.2, 2.0)
    decreasing_with_hysteresis = environmental_property_linear_hysteresis(25.0, 26.0, 20.0, 30.0, 0.6, 0.2, 2.0)
    assert at_min == pytest.approx(0.6)
    assert at_max == pytest.approx(0.2)
    assert increasing_with_hysteresis == pytest.approx(0.36)
    assert decreasing_with_hysteresis == pytest.approx(0.44)


def test_formula_1_environmental_property_linear_hysteresis_rejects_invalid_ranges():
    with pytest.raises(ValueError):
        environmental_property_linear_hysteresis(25.0, 24.0, 20.0, 20.0, 0.6, 0.2, 0.0)
    with pytest.raises(ValueError):
        environmental_property_linear_hysteresis(25.0, 24.0, 20.0, 30.0, 0.6, 0.2, -1.0)
    with pytest.raises(ValueError):
        environmental_property_linear_hysteresis(25.0, 24.0, 20.0, 30.0, 1.2, 0.2, 0.0)


def test_formula_2_external_illuminance_normal_case():
    assert external_illuminance_from_irradiance(100.0) == pytest.approx(11500.0)
    assert external_illuminance_from_irradiance(200.0, 100.0) == pytest.approx(20000.0)


def test_formula_2_external_illuminance_zero_boundary():
    assert external_illuminance_from_irradiance(0.0) == 0.0


def test_formula_2_external_illuminance_rejects_invalid_units_and_sign():
    with pytest.raises(ValueError):
        external_illuminance_from_irradiance(-1.0)
    with pytest.raises(ValueError):
        external_illuminance_from_irradiance(10.0, 0.0)


def test_formula_3_daylight_glare_probability_printed_formula():
    expected = 0.25 * 6.22e-5 * 10000.0 + 0.184
    assert daylight_glare_probability(10000.0) == pytest.approx(expected)


def test_formula_3_daylight_glare_probability_zero_boundary():
    assert daylight_glare_probability(0.0) == pytest.approx(0.184)


def test_formula_3_daylight_glare_probability_rejects_negative_illuminance():
    with pytest.raises(ValueError):
        daylight_glare_probability(-0.1)


def test_formula_4_internal_desk_illuminance_normal_case():
    result = internal_desk_illuminance(
        external_illuminance_lx=10000.0,
        daylight_transmittance_tau_v=0.5,
        height_above_1m_m=1.2,
        a_dayl_1_m=0.1,
        b_dayl_lx=50.0,
    )
    assert result == pytest.approx(650.0)


def test_formula_4_internal_desk_illuminance_external_cap_boundary():
    result = internal_desk_illuminance(
        external_illuminance_lx=500.0,
        daylight_transmittance_tau_v=1.0,
        height_above_1m_m=10.0,
        a_dayl_1_m=1.0,
        b_dayl_lx=500.0,
    )
    assert result == pytest.approx(500.0)


def test_formula_4_internal_desk_illuminance_rejects_invalid_ranges():
    invalid_cases = [
        dict(external_illuminance_lx=-1.0, daylight_transmittance_tau_v=0.5, height_above_1m_m=1.0, a_dayl_1_m=0.1, b_dayl_lx=0.0),
        dict(external_illuminance_lx=1.0, daylight_transmittance_tau_v=1.5, height_above_1m_m=1.0, a_dayl_1_m=0.1, b_dayl_lx=0.0),
        dict(external_illuminance_lx=1.0, daylight_transmittance_tau_v=0.5, height_above_1m_m=-1.0, a_dayl_1_m=0.1, b_dayl_lx=0.0),
        dict(external_illuminance_lx=1.0, daylight_transmittance_tau_v=0.5, height_above_1m_m=1.0, a_dayl_1_m=-0.1, b_dayl_lx=0.0),
        dict(external_illuminance_lx=1.0, daylight_transmittance_tau_v=0.5, height_above_1m_m=1.0, a_dayl_1_m=0.1, b_dayl_lx=-1.0),
    ]
    for kwargs in invalid_cases:
        with pytest.raises(ValueError):
            internal_desk_illuminance(**kwargs)
