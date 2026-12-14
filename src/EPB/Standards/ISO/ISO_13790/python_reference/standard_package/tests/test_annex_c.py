from iso13790.annex_c import (
    AnnexCNetwork,
    AnnexCHourInput,
    calculate_actual_load_one_hour,
    eq_63_h_tr_em,
    eq_64_h_tr_ms,
    eq_65_effective_mass_area_m2,
    eq_66_internal_heat_capacity_j_k,
)


def _network():
    cm = eq_66_internal_heat_capacity_j_k([110000.0], [50.0])
    am = eq_65_effective_mass_area_m2(cm, [110000.0], [50.0])
    return AnnexCNetwork.from_basic_inputs(
        area_floor_m2=20.0,
        area_total_internal_m2=90.0,
        area_mass_m2=am,
        heat_capacity_m_j_k=cm,
        h_tr_w_w_k=10.0,
        h_tr_op_w_k=30.0,
        h_ve_w_k=20.0,
    )


def test_clause_12_helpers_are_consistent():
    cm = eq_66_internal_heat_capacity_j_k([110000.0], [50.0])
    assert cm == 5_500_000.0
    am = eq_65_effective_mass_area_m2(cm, [110000.0], [50.0])
    assert abs(am - 50.0) < 1e-9
    hms = eq_64_h_tr_ms(9.1, am)
    hem = eq_63_h_tr_em(30.0, hms)
    assert hms > 0
    assert hem > 0


def test_heating_unrestricted_reaches_air_setpoint():
    net = _network()
    hour = AnnexCHourInput(
        theta_e_deg_c=0.0,
        theta_sup_deg_c=0.0,
        phi_int_w=100.0,
        phi_sol_w=0.0,
        theta_air_h_set_deg_c=20.0,
        theta_air_c_set_deg_c=26.0,
        phi_h_max_w=5000.0,
        phi_c_max_w=-5000.0,
    )
    result = calculate_actual_load_one_hour(network=net, hour=hour, theta_m_t_prev_deg_c=20.0)
    assert result.mode == "heating"
    assert result.limited_by_available_power is False
    assert abs(result.theta_air_ac_deg_c - 20.0) < 1e-9
    assert result.phi_hc_nd_ac_w > 0


def test_cooling_unrestricted_reaches_air_setpoint():
    net = _network()
    hour = AnnexCHourInput(
        theta_e_deg_c=0.0,
        theta_sup_deg_c=0.0,
        phi_int_w=100.0,
        phi_sol_w=0.0,
        theta_air_h_set_deg_c=20.0,
        theta_air_c_set_deg_c=26.0,
        phi_h_max_w=5000.0,
        phi_c_max_w=-5000.0,
    )
    result = calculate_actual_load_one_hour(network=net, hour=hour, theta_m_t_prev_deg_c=30.0)
    assert result.mode == "cooling"
    assert result.limited_by_available_power is False
    assert abs(result.theta_air_ac_deg_c - 26.0) < 1e-9
    assert result.phi_hc_nd_ac_w < 0


def test_limited_heating_does_not_reach_setpoint():
    net = _network()
    hour = AnnexCHourInput(
        theta_e_deg_c=0.0,
        theta_sup_deg_c=0.0,
        phi_int_w=100.0,
        phi_sol_w=0.0,
        theta_air_h_set_deg_c=20.0,
        theta_air_c_set_deg_c=26.0,
        phi_h_max_w=100.0,
        phi_c_max_w=-5000.0,
    )
    result = calculate_actual_load_one_hour(network=net, hour=hour, theta_m_t_prev_deg_c=20.0)
    assert result.mode == "heating"
    assert result.limited_by_available_power is True
    assert result.phi_hc_nd_ac_w == 100.0
    assert result.theta_air_ac_deg_c < 20.0
