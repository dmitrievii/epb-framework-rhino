from __future__ import annotations

import pytest

from standard_core.zoning import (
    SpaceGeometryInput,
    aggregate_thermal_zone_geometry,
    are_thermal_conditions_similar,
    has_large_opening_between_spaces,
    has_large_opening_to_outdoor,
    is_highly_ventilated_space,
    should_split_for_gain_heterogeneity,
    should_split_for_heat_capacity_class_difference,
    validate_space_geometry_input,
)


def test_validate_space_geometry_rejects_negative_values():
    validate_space_geometry_input(SpaceGeometryInput("S1", 0.0, 0.0))
    with pytest.raises(ValueError):
        validate_space_geometry_input(SpaceGeometryInput("", 1.0, 1.0))
    with pytest.raises(ValueError):
        validate_space_geometry_input(SpaceGeometryInput("S1", -0.1, 1.0))
    with pytest.raises(ValueError):
        validate_space_geometry_input(SpaceGeometryInput("S1", 1.0, -0.1))


def test_aggregate_thermal_zone_geometry_sums_area_and_volume():
    zone = aggregate_thermal_zone_geometry(
        "ZT1",
        [SpaceGeometryInput("S1", 10.0, 25.0), SpaceGeometryInput("S2", 15.0, 35.0)],
    )
    assert zone.thermal_zone_id == "ZT1"
    assert zone.space_ids == ("S1", "S2")
    assert zone.useful_floor_area_m2 == pytest.approx(25.0)
    assert zone.air_volume_m3 == pytest.approx(60.0)


def test_aggregate_thermal_zone_geometry_zero_boundary():
    zone = aggregate_thermal_zone_geometry("ZT0", [SpaceGeometryInput("S0", 0.0, 0.0)])
    assert zone.useful_floor_area_m2 == 0.0
    assert zone.air_volume_m3 == 0.0
    with pytest.raises(ValueError):
        aggregate_thermal_zone_geometry("", [SpaceGeometryInput("S1", 1.0, 1.0)])
    with pytest.raises(ValueError):
        aggregate_thermal_zone_geometry("ZT1", [])


def test_highly_ventilated_space_threshold():
    assert is_highly_ventilated_space(30.0, 10.0) is True
    assert is_highly_ventilated_space(29.99, 10.0) is False
    assert is_highly_ventilated_space(60.0, 10.0) is True
    with pytest.raises(ValueError):
        is_highly_ventilated_space(-1.0, 10.0)
    with pytest.raises(ValueError):
        is_highly_ventilated_space(1.0, 0.0)


def test_large_opening_to_outdoor_threshold():
    assert has_large_opening_to_outdoor(0.03, 10.0) is True
    assert has_large_opening_to_outdoor(0.0299, 10.0) is False
    assert has_large_opening_to_outdoor(0.10, 10.0) is True
    with pytest.raises(ValueError):
        has_large_opening_to_outdoor(-0.01, 10.0)
    with pytest.raises(ValueError):
        has_large_opening_to_outdoor(0.01, 0.0)


def test_large_opening_between_spaces_threshold():
    assert has_large_opening_between_spaces(0.03, 10.0) is True
    assert has_large_opening_between_spaces(0.0299, 10.0) is False


def test_thermal_conditions_similarity_thresholds():
    assert are_thermal_conditions_similar(3.99, 0.199, 3.0) is True
    assert are_thermal_conditions_similar(4.0, 0.1, 1.0) is False
    assert are_thermal_conditions_similar(1.0, 0.2, 1.0) is False
    assert are_thermal_conditions_similar(1.0, 0.1, 3.01) is False
    with pytest.raises(ValueError):
        are_thermal_conditions_similar(-0.1, 0.0, 0.0)


def test_gain_heterogeneity_split_thresholds():
    assert should_split_for_gain_heterogeneity(20.0, 70.0) is True
    assert should_split_for_gain_heterogeneity(20.0, 60.0) is False
    assert should_split_for_gain_heterogeneity(5.0, 20.0) is False
    assert should_split_for_gain_heterogeneity(0.0, 40.0) is True
    with pytest.raises(ValueError):
        should_split_for_gain_heterogeneity(-1.0, 10.0)


def test_heat_capacity_class_split_threshold():
    assert should_split_for_heat_capacity_class_difference(3, True) is True
    assert should_split_for_heat_capacity_class_difference(2, True) is False
    assert should_split_for_heat_capacity_class_difference(3, False) is False
    with pytest.raises(ValueError):
        should_split_for_heat_capacity_class_difference(-1, True)
