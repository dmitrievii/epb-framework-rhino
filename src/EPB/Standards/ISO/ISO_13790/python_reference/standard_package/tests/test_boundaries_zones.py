import math

from iso13790.boundaries_zones import (
    Space,
    aggregate_area_weighted_parameter,
    aggregate_single_zone_setpoints,
    conditioned_floor_area,
    decide_zone_calculation,
    eq_1_heating_setpoint_deg_c,
    eq_2_cooling_setpoint_deg_c,
    evaluate_single_zone_criteria,
    sum_uncoupled_zone_needs,
    validate_conditioned_floor_area_partition,
)


def test_eq_1_and_eq_2_area_weighted_setpoints():
    areas = [80.0, 20.0]
    assert eq_1_heating_setpoint_deg_c([20.0, 21.0], areas) == 20.2
    assert eq_2_cooling_setpoint_deg_c([26.0, 25.0], areas) == 25.8


def test_single_zone_criteria_and_decision():
    spaces = [
        Space("A", 80.0, 20.0, 26.0, True, "H", "C", "V", 0.08),
        Space("B", 20.0, 21.0, 25.0, True, "H", "C", "V", 0.03),
    ]
    criteria = evaluate_single_zone_criteria(spaces)
    assert criteria.all_pass
    assert decide_zone_calculation(spaces, allow_uncoupled_multizone=True).calculation_type == "single_zone"


def test_failed_criteria_routes_to_coupled_if_uncoupled_not_allowed():
    spaces = [
        Space("A", 80.0, 20.0, 26.0, True, "H1", "C1", "V1", 0.08),
        Space("B", 20.0, 28.0, 22.0, True, "H2", "C2", "V2", 0.20),
    ]
    decision = decide_zone_calculation(spaces, allow_uncoupled_multizone=False)
    assert decision.calculation_type == "multi_zone_coupled"
    assert "Annex B" in decision.route


def test_failed_criteria_routes_to_uncoupled_if_allowed():
    spaces = [
        Space("A", 80.0, 20.0, None, False, "H1", None, "V1", 0.08),
        Space("B", 20.0, 28.0, None, False, "H2", None, "V2", 0.20),
    ]
    assert decide_zone_calculation(spaces, allow_uncoupled_multizone=True).calculation_type == "multi_zone_uncoupled"


def test_conditioned_floor_area_and_partition():
    spaces = [
        Space("conditioned", 90.0, 20.0, conditioned=True),
        Space("small_unconditioned_inside", 10.0, 20.0, conditioned=False, include_unconditioned_inside_boundary_as_conditioned=True),
        Space("outside", 5.0, 20.0, conditioned=False),
    ]
    assert conditioned_floor_area(spaces) == 100.0
    report = validate_conditioned_floor_area_partition(100.0, {"Z1": 70.0, "Z2": 30.0}, dimension_system="internal")
    assert report.consistent


def test_area_weighted_other_parameter_and_uncoupled_sum():
    spaces = [Space("A", 75.0, 20.0), Space("B", 25.0, 21.0)]
    assert aggregate_area_weighted_parameter([10.0, 20.0], spaces) == 12.5
    assert sum_uncoupled_zone_needs({"Z1": 100.0, "Z2": 50.0}) == 150.0


def test_aggregate_single_zone_setpoints_no_cooling_returns_nan():
    spaces = [Space("A", 50.0, 20.0), Space("B", 50.0, 22.0)]
    result = aggregate_single_zone_setpoints(spaces)
    assert result["theta_h_set_deg_c"] == 21.0
    assert math.isnan(result["theta_c_set_deg_c"])
