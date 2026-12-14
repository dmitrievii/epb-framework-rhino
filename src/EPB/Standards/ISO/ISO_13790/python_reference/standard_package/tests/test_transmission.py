import pytest

from iso13790.transmission import (
    AreaUValueTerm,
    LinearThermalBridgeTerm,
    TransmissionPathTerms,
    ISO13790TransmissionValueError,
    TABLE_4_THERMAL_TRANSMISSION_PROCEDURE,
    calculate_transmission_paths_w_k,
    eq_16_transmission_heat_transfer_kwh_from_hours,
    eq_16_transmission_heat_transfer_mj,
    eq_17_overall_transmission_heat_transfer_coefficient_w_k,
    eq_18_from_numeric_terms_w_k,
    eq_18_transmission_path_coefficient_w_k,
    eq_19_reduced_window_u_value_with_shutter_w_m2k,
    run_clause_8_self_checks,
    select_hourly_window_u_value_w_m2k,
)


def test_table_4_routes_are_present():
    assert TABLE_4_THERMAL_TRANSMISSION_PROCEDURE["seasonal_or_monthly"]["total_heat_transfer_by_transmission"] == "8.2"
    assert TABLE_4_THERMAL_TRANSMISSION_PROCEDURE["simple_hourly"]["total_heat_transfer_by_transmission"] == "not_applicable"
    assert TABLE_4_THERMAL_TRANSMISSION_PROCEDURE["detailed_simulation"]["input_data_and_boundary_conditions"] == "8.4"


def test_eq_16_monthly_transmission_heat_transfer_mj_and_sign():
    # 100 W/K * (20 - 5) K * 2.592 Ms = 3888 MJ
    assert eq_16_transmission_heat_transfer_mj(100.0, 20.0, 5.0, 2.592) == pytest.approx(3888.0)
    assert eq_16_transmission_heat_transfer_mj(100.0, 20.0, 25.0, 2.592) == pytest.approx(-1296.0)


def test_eq_16_kwh_wrapper():
    assert eq_16_transmission_heat_transfer_kwh_from_hours(100.0, 20.0, 5.0, 720.0) == pytest.approx(1080.0)


def test_eq_17_overall_coefficient():
    assert eq_17_overall_transmission_heat_transfer_coefficient_w_k(20.0, 10.0, 5.0, 1.0) == pytest.approx(36.0)


def test_eq_18_transmission_path_from_dataclasses():
    h = eq_18_transmission_path_coefficient_w_k(
        b_tr_x=0.8,
        area_terms=(AreaUValueTerm(10.0, 0.2), AreaUValueTerm(5.0, 1.0)),
        linear_bridge_terms=(LinearThermalBridgeTerm(4.0, 0.1),),
        point_chi_w_k=(0.2,),
    )
    assert h == pytest.approx(6.08)


def test_eq_18_numeric_wrapper_and_length_validation():
    assert eq_18_from_numeric_terms_w_k(
        b_tr_x=1.0,
        area_m2=[10.0],
        u_w_m2k=[0.3],
        length_m=[2.0],
        psi_w_mk=[0.1],
        point_chi_w_k=[0.1],
    ) == pytest.approx(3.3)
    with pytest.raises(ISO13790TransmissionValueError):
        eq_18_from_numeric_terms_w_k(b_tr_x=1.0, area_m2=[10.0], u_w_m2k=[])


def test_eq_19_nocturnal_insulation_reduced_u_value():
    assert eq_19_reduced_window_u_value_with_shutter_w_m2k(1.5, 1.0, 0.4) == pytest.approx(1.3)
    assert eq_19_reduced_window_u_value_with_shutter_w_m2k(1.5, 1.0, 0.0) == pytest.approx(1.5)
    assert eq_19_reduced_window_u_value_with_shutter_w_m2k(1.5, 1.0, 1.0) == pytest.approx(1.0)
    with pytest.raises(ISO13790TransmissionValueError):
        eq_19_reduced_window_u_value_with_shutter_w_m2k(1.5, 1.0, 1.2)


def test_simple_hourly_shutter_selection():
    assert select_hourly_window_u_value_w_m2k(False, 1.5, 1.0) == pytest.approx(1.5)
    assert select_hourly_window_u_value_w_m2k(True, 1.5, 1.0) == pytest.approx(1.0)


def test_path_bundle_combines_eq_18_and_eq_17():
    result = calculate_transmission_paths_w_k(
        h_d=TransmissionPathTerms(b_tr_x=1.0, area_terms=(AreaUValueTerm(100.0, 0.2),)),
        h_g=TransmissionPathTerms(b_tr_x=0.7, area_terms=(AreaUValueTerm(50.0, 0.3),)),
        h_u=TransmissionPathTerms(b_tr_x=0.5, area_terms=(AreaUValueTerm(10.0, 1.0),)),
        h_a=None,
    )
    assert result["H_D_w_k"] == pytest.approx(20.0)
    assert result["H_g_w_k"] == pytest.approx(10.5)
    assert result["H_U_w_k"] == pytest.approx(5.0)
    assert result["H_tr_adj_w_k"] == pytest.approx(35.5)


def test_clause_8_self_checks_pass():
    result = run_clause_8_self_checks()
    assert result["all_checks_pass"] is True
    assert result["implemented_clause_8_equation_count"] == 4
    assert result["implemented_clause_8_table_count"] == 1
