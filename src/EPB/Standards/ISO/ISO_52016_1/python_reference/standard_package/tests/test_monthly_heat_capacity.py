from __future__ import annotations

import pytest

from standard_core.monthly_heat_capacity import (
    detailed_internal_effective_heat_capacity_j_k,
    get_internal_heat_capacity_choice_tables,
    get_table21_default_internal_effective_heat_capacity_classes,
    get_table_b32_default_internal_heat_capacity_method_choice,
    get_table_b33_internal_heat_capacity_class_specifications,
    simple_internal_effective_heat_capacity_j_k,
    summarize_monthly_internal_effective_heat_capacity_6_6_9,
    table21_specific_internal_effective_heat_capacity_j_m2k,
)


def test_detailed_internal_effective_heat_capacity_equation_126():
    result = detailed_internal_effective_heat_capacity_j_k([
        {"internal_areal_heat_capacity_j_m2k": 100_000.0, "area_m2": 10.0},
        {"internal_areal_heat_capacity_j_m2k": 50_000.0, "area_m2": 20.0},
    ])
    assert result == pytest.approx(2_000_000.0)


def test_detailed_internal_effective_heat_capacity_zero_boundary():
    assert detailed_internal_effective_heat_capacity_j_k([]) == 0.0
    assert detailed_internal_effective_heat_capacity_j_k([
        {"internal_areal_heat_capacity_j_m2k": 100_000.0, "area_m2": 0.0}
    ]) == 0.0


def test_detailed_internal_effective_heat_capacity_rejects_negative_values():
    with pytest.raises(ValueError):
        detailed_internal_effective_heat_capacity_j_k([
            {"internal_areal_heat_capacity_j_m2k": -1.0, "area_m2": 10.0}
        ])
    with pytest.raises(ValueError):
        detailed_internal_effective_heat_capacity_j_k([
            {"internal_areal_heat_capacity_j_m2k": 1.0, "area_m2": -10.0}
        ])


def test_internal_heat_capacity_choice_tables_are_exposed():
    tables = get_internal_heat_capacity_choice_tables()
    assert "table21_default_values" in tables
    assert "table_a32_method_choice_template" in tables
    assert "table_a33_simple_class_specification_template" in tables
    assert "table_b32_default_method_choice" in tables
    assert "table_b33_default_class_specifications" in tables


def test_table21_class_values_are_available():
    values = get_table21_default_internal_effective_heat_capacity_classes()
    assert values["very_light"] == pytest.approx(80_000.0)
    assert values["light"] == pytest.approx(110_000.0)
    assert values["medium"] == pytest.approx(165_000.0)
    assert values["heavy"] == pytest.approx(260_000.0)
    assert values["very_heavy"] == pytest.approx(370_000.0)


def test_table21_class_lookup_medium():
    assert table21_specific_internal_effective_heat_capacity_j_m2k("medium") == pytest.approx(165_000.0)
    assert table21_specific_internal_effective_heat_capacity_j_m2k("Very heavy") == pytest.approx(370_000.0)
    with pytest.raises(ValueError):
        table21_specific_internal_effective_heat_capacity_j_m2k("unknown")


def test_simple_internal_effective_heat_capacity_table21_medium():
    assert simple_internal_effective_heat_capacity_j_k("medium", 50.0) == pytest.approx(8_250_000.0)


def test_simple_internal_effective_heat_capacity_zero_and_negative_area():
    assert simple_internal_effective_heat_capacity_j_k("light", 0.0) == 0.0
    with pytest.raises(ValueError):
        simple_internal_effective_heat_capacity_j_k("light", -1.0)


def test_table_b32_default_method_choice():
    choice = get_table_b32_default_internal_heat_capacity_method_choice()
    assert choice == {
        "only_detailed_method_allowed": False,
        "only_simple_method_allowed": True,
        "both_methods_allowed": False,
    }


def test_table_b33_class_specifications_reference_b14():
    specs = get_table_b33_internal_heat_capacity_class_specifications()
    assert set(specs) == {"very_light", "light", "medium", "heavy", "very_heavy"}
    assert all("Table B.14" in value for value in specs.values())


def test_summarize_monthly_internal_effective_heat_capacity_simple_method():
    result = summarize_monthly_internal_effective_heat_capacity_6_6_9({
        "zone_id": "ZT1",
        "method": "simple",
        "construction_class": "medium",
        "useful_floor_area_m2": 50.0,
    })
    assert result["zone_id"] == "ZT1"
    assert result["method"] == "simple"
    assert result["internal_effective_heat_capacity_j_k"] == pytest.approx(8_250_000.0)
    assert result["details"]["specific_internal_effective_heat_capacity_j_m2k"] == pytest.approx(165_000.0)


def test_summarize_monthly_internal_effective_heat_capacity_detailed_method():
    result = summarize_monthly_internal_effective_heat_capacity_6_6_9({
        "zone_id": "ZT1",
        "method": "detailed",
        "elements": [
            {"internal_areal_heat_capacity_j_m2k": 100_000.0, "area_m2": 10.0},
            {"internal_areal_heat_capacity_j_m2k": 50_000.0, "area_m2": 20.0},
        ],
    })
    assert result["method"] == "detailed"
    assert result["internal_effective_heat_capacity_j_k"] == pytest.approx(2_000_000.0)
    assert result["details"]["elements_count"] == 2
