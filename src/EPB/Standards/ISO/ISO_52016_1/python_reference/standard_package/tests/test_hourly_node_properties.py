from __future__ import annotations

import math
import pytest

from standard_core.hourly_node_properties import (
    get_table_b14_opaque_ground_areal_heat_capacity_classes,
    get_table_b15_solar_absorption_categories,
    ground_node_conductances_48,
    ground_node_heat_capacities_50_j_m2k,
    load_hourly_node_properties_metadata,
    opaque_node_conductances_43,
    opaque_node_heat_capacities_44_to_47_j_m2k,
    summarize_hourly_node_properties_6_5_7,
    transparent_node_conductance_51_w_m2k,
    transparent_node_heat_capacities_52_j_m2k,
    virtual_ground_combined_surface_conductance_49_w_m2k,
)


def test_metadata_loads():
    metadata = load_hourly_node_properties_metadata()
    assert metadata["clause"] == "6.5.7"
    assert "ISO52016_EQ_43" in metadata["implemented_audit_ids"]
    assert "ISO52016_TBL_B_15" in metadata["implemented_audit_ids"]


def test_opaque_node_conductances_43():
    result = opaque_node_conductances_43(2.0)
    assert result == {
        "h_pl1_w_m2k": 3.0,
        "h_pl2_w_m2k": 1.5,
        "h_pl3_w_m2k": 1.5,
        "h_pl4_w_m2k": 3.0,
    }


def test_opaque_node_conductances_reject_zero_resistance():
    with pytest.raises(ValueError):
        opaque_node_conductances_43(0.0)


@pytest.mark.parametrize(
    "mass_class, expected",
    [
        ("I", [0.0, 0.0, 0.0, 0.0, 80_000.0]),
        ("E", [80_000.0, 0.0, 0.0, 0.0, 0.0]),
        ("IE", [40_000.0, 0.0, 0.0, 0.0, 40_000.0]),
        ("D", [10_000.0, 20_000.0, 20_000.0, 20_000.0, 10_000.0]),
        ("M", [0.0, 0.0, 80_000.0, 0.0, 0.0]),
    ],
)
def test_opaque_heat_capacity_classes_sum_to_total(mass_class: str, expected: list[float]):
    result = opaque_node_heat_capacities_44_to_47_j_m2k(80_000.0, mass_class)
    values = [result[f"kappa_pl{i}_j_m2k"] for i in range(1, 6)]
    assert values == expected
    assert sum(values) == 80_000.0


def test_opaque_heat_capacity_rejects_unknown_class():
    with pytest.raises(ValueError):
        opaque_node_heat_capacities_44_to_47_j_m2k(80_000.0, "unknown")


def test_ground_node_conductances_48():
    result = ground_node_conductances_48(2.0, 1.0)
    assert result["h_pl1_w_m2k"] == 2.0
    assert result["h_pl2_w_m2k"] == 1.0
    assert result["h_pl3_w_m2k"] == 1.0
    assert result["h_pl4_w_m2k"] == 2.0


def test_ground_node_conductances_reject_zero_ground_resistance():
    with pytest.raises(ValueError):
        ground_node_conductances_48(2.0, 0.0)


def test_virtual_ground_combined_surface_conductance_49():
    assert virtual_ground_combined_surface_conductance_49_w_m2k(4.0) == 0.25
    with pytest.raises(ValueError):
        virtual_ground_combined_surface_conductance_49_w_m2k(-1.0)


@pytest.mark.parametrize(
    "mass_class, expected_pl3_pl4_pl5",
    [
        ("I", [0.0, 0.0, 80_000.0]),
        ("E", [80_000.0, 0.0, 0.0]),
        ("IE", [40_000.0, 0.0, 40_000.0]),
        ("D", [20_000.0, 40_000.0, 20_000.0]),
        ("M", [0.0, 80_000.0, 0.0]),
    ],
)
def test_ground_heat_capacity_classes_include_ground_node(mass_class: str, expected_pl3_pl4_pl5: list[float]):
    result = ground_node_heat_capacities_50_j_m2k(80_000.0, 120_000.0, mass_class)
    assert result["kappa_pl1_j_m2k"] == 0.0
    assert result["kappa_pl2_j_m2k"] == 120_000.0
    assert [result[f"kappa_pl{i}_j_m2k"] for i in range(3, 6)] == expected_pl3_pl4_pl5
    assert sum(result.values()) == 200_000.0


def test_transparent_node_conductance_and_capacity():
    assert transparent_node_conductance_51_w_m2k(0.5) == 2.0
    assert transparent_node_heat_capacities_52_j_m2k() == {"kappa_pl1_j_m2k": 0.0, "kappa_pl2_j_m2k": 0.0}
    with pytest.raises(ValueError):
        transparent_node_conductance_51_w_m2k(0.0)


def test_table_b14_heat_capacity_values():
    values = get_table_b14_opaque_ground_areal_heat_capacity_classes()
    assert values["very_light"] == 50_000.0
    assert values["medium"] == 110_000.0
    assert values["very_heavy"] == 250_000.0


def test_table_b15_solar_absorption_values():
    values = get_table_b15_solar_absorption_categories()
    assert values["category_1_light_colour"] == 0.3
    assert values["category_2_intermediate_colour"] == 0.6
    assert values["category_3_dark_colour"] == 0.9


def test_summarize_hourly_node_properties():
    result = summarize_hourly_node_properties_6_5_7({
        "opaque_element": {
            "thermal_resistance_m2k_w": 2.0,
            "areal_heat_capacity_j_m2k": 80_000.0,
            "mass_distribution_class": "D",
        },
        "ground_element": {
            "effective_thermal_resistance_m2k_w": 2.0,
            "ground_layer_thermal_resistance_m2k_w": 1.0,
            "virtual_ground_layer_thermal_resistance_m2k_w": 4.0,
            "areal_heat_capacity_j_m2k": 80_000.0,
            "ground_areal_heat_capacity_j_m2k": 120_000.0,
            "mass_distribution_class": "M",
        },
        "transparent_element": {"thermal_resistance_m2k_w": 0.5},
    })
    assert result["status"] == "hourly_node_properties_precheck_completed_no_full_hourly_solver"
    assert result["opaque_element"]["node_count"] == 5
    assert math.isclose(result["ground_element"]["virtual_ground_combined_surface_conductance_w_m2k"], 0.25)
    assert result["transparent_element"]["node_count"] == 2
