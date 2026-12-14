from __future__ import annotations

import pytest

from iso13790.internal_gains import (
    AdjacentUnconditionedInternalHeatSource,
    ISO13790InternalGainsValueError,
    InternalHeatSource,
    INTERNAL_HEAT_GAIN_CATEGORIES,
    TABLE_6_INTERNAL_HEAT_GAINS_PROCEDURE,
    calculate_monthly_or_seasonal_internal_gains_bundle,
    distribute_unconditioned_source_by_floor_area,
    eq_34_internal_heat_gains_monthly_or_seasonal_kwh_from_hours,
    eq_34_internal_heat_gains_monthly_or_seasonal_mj,
    eq_35_internal_heat_gains_simple_hourly_w,
    eq_36_internal_heat_gains_simple_hourly_from_average_w,
    internal_heat_sources_from_category_values_w,
    run_clause_10_self_checks,
)


def test_table_6_routes():
    assert TABLE_6_INTERNAL_HEAT_GAINS_PROCEDURE["seasonal_or_monthly"]["overall_internal_heat_gains"] == "10.2"
    assert TABLE_6_INTERNAL_HEAT_GAINS_PROCEDURE["simple_hourly"]["overall_internal_heat_gains"] == "10.2"
    assert TABLE_6_INTERNAL_HEAT_GAINS_PROCEDURE["detailed_simulation"]["overall_internal_heat_gains"] == "not_applicable"


def test_clause_10_3_categories_available():
    for key in ["occupants", "appliances", "lighting", "water_and_sewage", "hvac", "processes_and_goods"]:
        assert key in INTERNAL_HEAT_GAIN_CATEGORIES


def test_eq_34_monthly_or_seasonal_internal_gains():
    adjacent = [AdjacentUnconditionedInternalHeatSource(100.0, b_tr=0.25)]
    assert eq_34_internal_heat_gains_monthly_or_seasonal_mj([100.0, 200.0], adjacent, 2.592) == pytest.approx(972.0)
    assert eq_34_internal_heat_gains_monthly_or_seasonal_kwh_from_hours([100.0, 200.0], adjacent, 720.0) == pytest.approx(270.0)


def test_eq_35_simple_hourly_internal_gains():
    adjacent = [AdjacentUnconditionedInternalHeatSource(100.0, b_tr=0.25)]
    assert eq_35_internal_heat_gains_simple_hourly_w([100.0, 200.0], adjacent) == pytest.approx(375.0)


def test_eq_36_average_simple_hourly_internal_gains():
    adjacent = [AdjacentUnconditionedInternalHeatSource(100.0, b_tr=0.25)]
    assert eq_36_internal_heat_gains_simple_hourly_from_average_w([100.0, 200.0], adjacent) == pytest.approx(375.0)


def test_negative_heat_sink_is_allowed():
    sources = [InternalHeatSource(100.0), InternalHeatSource(-30.0)]
    assert eq_35_internal_heat_gains_simple_hourly_w(sources) == pytest.approx(70.0)


def test_category_helper():
    sources = internal_heat_sources_from_category_values_w(
        occupants_w=10.0,
        appliances_w=20.0,
        lighting_w=30.0,
        water_and_sewage_w=40.0,
        hvac_w=-5.0,
        processes_and_goods_w=5.0,
    )
    assert eq_35_internal_heat_gains_simple_hourly_w(sources) == pytest.approx(100.0)


def test_unconditioned_source_distribution_by_floor_area():
    assert distribute_unconditioned_source_by_floor_area(90.0, [30.0, 60.0]) == pytest.approx((30.0, 60.0))


def test_bundle():
    adjacent = [AdjacentUnconditionedInternalHeatSource(100.0, b_tr=0.25)]
    bundle = calculate_monthly_or_seasonal_internal_gains_bundle([100.0, 200.0], adjacent, 2.592)
    assert bundle["Phi_int_direct_W"] == pytest.approx(300.0)
    assert bundle["Phi_int_adjacent_effective_W"] == pytest.approx(75.0)
    assert bundle["Q_int_MJ"] == pytest.approx(972.0)


def test_invalid_reduction_factor_rejected():
    with pytest.raises(ISO13790InternalGainsValueError):
        AdjacentUnconditionedInternalHeatSource(100.0, b_tr=1.1).effective_value_w()
    with pytest.raises(ISO13790InternalGainsValueError):
        AdjacentUnconditionedInternalHeatSource(100.0, b_tr=-0.1).effective_value_w()


def test_invalid_duration_and_area_rejected():
    with pytest.raises(ISO13790InternalGainsValueError):
        eq_34_internal_heat_gains_monthly_or_seasonal_mj([100.0], [], -1.0)
    with pytest.raises(ISO13790InternalGainsValueError):
        distribute_unconditioned_source_by_floor_area(90.0, [0.0, 0.0])


def test_clause_10_self_checks_pass():
    result = run_clause_10_self_checks()
    assert result["all_checks_pass"]
    assert result["implemented_clause_10_equation_count"] == 6
    assert result["implemented_clause_10_table_count"] == 1


def test_eq_37_38_39_recoverable_system_source_helpers():
    from iso13790.internal_gains import (
        HVACRecoverableLosses,
        WaterAndSewageRecoverableLosses,
        eq_37_recoverable_water_and_sewage_heat_flow_w,
        eq_38_hot_water_circulation_heat_flow_w,
        eq_39_recoverable_hvac_heat_flow_w,
    )

    phi_circ = eq_38_hot_water_circulation_heat_flow_w(4.0, 20.0)
    assert phi_circ == pytest.approx(80.0)
    assert eq_37_recoverable_water_and_sewage_heat_flow_w(phi_circ, 30.0, -10.0) == pytest.approx(100.0)
    assert WaterAndSewageRecoverableLosses(4.0, 20.0, 30.0, -10.0).total_heat_flow_w() == pytest.approx(100.0)
    assert eq_39_recoverable_hvac_heat_flow_w(100.0, -25.0, 15.0) == pytest.approx(90.0)
    assert HVACRecoverableLosses(100.0, -25.0, 15.0).total_heat_flow_w() == pytest.approx(90.0)


def test_clause_10_self_checks_count_after_completion_patch():
    result = run_clause_10_self_checks()
    assert result["all_checks_pass"]
    assert result["implemented_clause_10_equation_count"] == 6
