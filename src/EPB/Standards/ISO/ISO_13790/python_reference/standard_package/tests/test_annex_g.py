from math import isclose
import pytest
from iso13790.annex_g import (
    IMPLEMENTED_ANNEX_G_EQUATION_IDS,
    IMPLEMENTED_ANNEX_G_TABLE_IDS,
    corrected_opaque_u_value_default_w_m2k,
    default_nocturnal_insulation_fshut,
    default_extra_ventilation_time_fraction,
    glazing_gn_from_table_g2,
    curtain_reduction_factor_from_table_g3,
    g_value_with_permanent_curtain,
    movable_shading_is_on,
    weighted_fwith_from_hourly_irradiance,
    table_g4_fwith,
    eq_g_2_shading_factor_external_obstacles,
    eq_g_3_horizon_shading_hourly,
    eq_g_4_overhang_direct_factor,
    eq_g_5_overhang_diffuse_factor,
    eq_g_6_overhang_total_factor,
    table_g5_horizon_factor,
    table_g6_overhang_factor,
    table_g7_fin_factor,
    residential_gain_from_table_g8,
    office_gain_from_table_g9,
    occupant_heat_flow_from_table_g10,
    appliance_heat_flow_from_table_g11,
    conventional_occupancy_input_from_table_g12,
    eq_g_7_average_internal_heat_gains,
    run_annex_g_self_checks,
)


def test_annex_g_registry_counts():
    assert len(IMPLEMENTED_ANNEX_G_EQUATION_IDS) == 7
    assert len(IMPLEMENTED_ANNEX_G_TABLE_IDS) == 12


def test_eq_g1_thermal_bridge_surcharge_defaults():
    assert corrected_opaque_u_value_default_w_m2k(0.3) == 0.4
    assert corrected_opaque_u_value_default_w_m2k(0.5) == 0.55
    assert corrected_opaque_u_value_default_w_m2k(0.8) == 0.8


def test_nocturnal_insulation_and_extra_ventilation_defaults():
    assert default_nocturnal_insulation_fshut(15, 60) == 0.25
    assert isclose(default_extra_ventilation_time_fraction(), 1 / 3)


def test_glazing_and_curtains():
    assert glazing_gn_from_table_g2("triple_glazing_two_selective_low_e") == 0.5
    reduction = curtain_reduction_factor_from_table_g3("white_curtains", 0.1, 0.7, "outside")
    assert reduction == 0.75
    assert g_value_with_permanent_curtain(0.8, reduction) == pytest.approx(0.6)


def test_movable_shading_weighting():
    assert not movable_shading_is_on(300.0)
    assert movable_shading_is_on(301.0)
    assert isclose(weighted_fwith_from_hourly_irradiance([0, 100, 400, 500]), 900 / 1000)
    assert table_g4_fwith("stockholm", "annual", "S") == 0.71


def test_eq_g2_and_eq_g3():
    assert eq_g_2_shading_factor_external_obstacles(0.9, 0.8, 0.7) == pytest.approx(0.504)
    assert eq_g_3_horizon_shading_hourly(10, 20, 25, 100) == 0.75
    assert eq_g_3_horizon_shading_hourly(21, 20, 25, 100) == 1.0


def test_eq_g4_to_g6_overhang():
    assert eq_g_4_overhang_direct_factor(0, 45) == pytest.approx(1.0)
    assert eq_g_5_overhang_diffuse_factor(30) == pytest.approx(2 / 3)
    assert eq_g_6_overhang_total_factor(0.8, 0.6, 0.5, 0.3, 1.0) == pytest.approx(0.63)


def test_monthly_shading_tables():
    assert table_g5_horizon_factor(45, 20, "S") == 0.85
    assert table_g6_overhang_factor(55, 60, "E") == 0.61
    assert table_g7_fin_factor(65, 45, "W") == 0.82


def test_occupancy_and_appliance_tables():
    assert residential_gain_from_table_g8("monday_to_friday", "17:00-23:00", "living") == 20.0
    assert office_gain_from_table_g9("average", "average", "other") == 3.1
    assert occupant_heat_flow_from_table_g10("II").conditioned_floor_area_per_person_m2 == 2.5
    assert appliance_heat_flow_from_table_g11("catering").average_heat_flow_w_m2 == 3.0


def test_table_g12_and_eq_g7():
    office = conventional_occupancy_input_from_table_g12("offices")
    assert office.area_per_person_m2_per_person == 20
    assert office.metabolic_gain_w_m2 == 4.0
    assert eq_g_7_average_internal_heat_gains(100.0, 20.0, 80.0, 0.9, 20.0) == pytest.approx(2200.0)


def test_annex_g_self_checks():
    result = run_annex_g_self_checks()
    assert result["all_checks_pass"] is True
    assert len(result["checks"]) == 19
