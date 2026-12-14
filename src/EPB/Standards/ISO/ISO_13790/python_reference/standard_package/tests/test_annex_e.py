from iso13790.annex_e import (
    TABLE_E1_TRANSPARENT_INSULATION_COEFFICIENTS,
    TABLE_E2_VENTILATED_ENVELOPE_REQUIREMENTS,
    SunspaceAbsorbingSurface,
    eq_e1_sunspace_total_solar_gains_mj,
    eq_e2_sunspace_direct_solar_gains_mj,
    eq_e3_sunspace_indirect_solar_gains_mj,
    eq_e4_transparent_insulation_frame_fraction,
    eq_e5_transparent_insulation_transmittances_w_m2k,
    eq_e6_effective_g_transparent_insulation,
    eq_e7_effective_g_transparent_insulation_with_absorber,
    eq_e8_transparent_insulation_effective_collecting_area_m2,
    eq_e9_ventilated_solar_wall_heat_transfer_coefficient_w_k,
    eq_e10_additional_heat_transfer_coefficient_w_k,
    eq_e11_ventilated_solar_wall_transmittances_w_m2k,
    eq_e12_delta_ventilation_on_ratio,
    eq_e13_k_sw,
    eq_e14_z_parameter_w_m2k,
    eq_e15_solar_wall_collecting_area_opaque_layer_m2,
    eq_e16_omega_solar_radiation_open_air_layer,
    eq_e17_u0_wall_transmittance_w_m2k,
    eq_e18_solar_wall_collecting_area_glazing_m2,
    eq_e19_equivalent_heat_exchanger_efficiency,
    eq_e20_ventilated_envelope_collecting_area_opaque_layer_m2,
    eq_e21_ventilated_envelope_collecting_area_glazing_m2,
    run_annex_e_self_checks,
    table_e1_coefficient,
    table_e2_requirement,
    ventilated_solar_wall_bundle,
)


def test_tables_e1_e2():
    assert TABLE_E1_TRANSPARENT_INSULATION_COEFFICIENTS["S"][0] == -0.105
    assert table_e1_coefficient("N", 7) == 0.042
    assert TABLE_E2_VENTILATED_ENVELOPE_REQUIREMENTS["moderate"] == "mechanical_exhaust_or_supply"
    assert table_e2_requirement("no_shielding") == "mechanical_exhaust_and_supply"


def test_e1_e2_e3_sunspace():
    qsd = eq_e2_sunspace_direct_solar_gains_mj(
        f_sh_e=0.8, frame_fraction_e=0.2, g_e=0.7, frame_fraction_w=0.25,
        g_w=0.6, area_w_m2=4.0, alpha_p=0.7, area_p_m2=8.0,
        h_p_tot_w_k=2.0, h_p_e_w_k=4.0, irradiance_p_w_m2=100.0,
        duration_megaseconds=2.0,
    )
    qsi = eq_e3_sunspace_indirect_solar_gains_mj(
        b_tr=0.4, f_sh_e=0.8, frame_fraction_e=0.2, g_e=0.7,
        absorbing_surfaces=[SunspaceAbsorbingSurface(100.0, 0.6, 10.0)],
        alpha_p=0.7, area_p_m2=8.0, h_p_tot_w_k=2.0, h_p_e_w_k=4.0,
        irradiance_p_w_m2=100.0, duration_megaseconds=2.0,
    )
    assert qsd > 0
    assert eq_e1_sunspace_total_solar_gains_mj(qsd, qsi) == qsd + qsi


def test_e4_to_e8_transparent_insulation():
    ff = eq_e4_transparent_insulation_frame_fraction(6.0, 10.0)
    u_te, u = eq_e5_transparent_insulation_transmittances_w_m2k(
        r_se_m2k_w=0.04, r_t_m2k_w=0.5, r_al_m2k_w=0.17, r_i_m2k_w=2.0, r_si_m2k_w=0.13
    )
    c = table_e1_coefficient("S", 1)
    g_eff = eq_e6_effective_g_transparent_insulation(alpha=0.9, g_t_hem=0.55, c_j_m=c, g_t_perpendicular=0.65)
    g_abs = eq_e7_effective_g_transparent_insulation_with_absorber(
        r_se_m2k_w=0.04, r_t_m2k_w=0.5, r_g_m2k_w=0.1, g_t_h=0.5, c_j_m=c, g_t_perpendicular=0.65
    )
    asol = eq_e8_transparent_insulation_effective_collecting_area_m2(
        area_m2=10.0, f_sh=0.9, frame_fraction=0.2, u_w_m2k=u, u_te_w_m2k=u_te, g_t_j_m=g_eff
    )
    assert ff == 0.6
    assert u_te > u > 0
    assert g_eff > 0 and g_abs > 0 and asol > 0


def test_e9_to_e14_ventilated_solar_wall_heat_transfer():
    trans = eq_e11_ventilated_solar_wall_transmittances_w_m2k(r_i_m2k_w=1.5, r_e_m2k_w=0.2, r_l_m2k_w=0.15)
    z = eq_e14_z_parameter_w_m2k(h_c_w_m2k=3.0, h_r_w_m2k=5.0, u_i_w_m2k=trans.u_i_w_m2k, u_e_w_m2k=trans.u_e_w_m2k)
    k = eq_e13_k_sw(area_sw_m2=12.0, z_w_m2k=z, rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05)
    delta = eq_e12_delta_ventilation_on_ratio(1.0)
    dh = eq_e10_additional_heat_transfer_coefficient_w_k(
        rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05, u_e_w_m2k=trans.u_e_w_m2k,
        u_i_w_m2k=trans.u_i_w_m2k, delta=delta, k_sw=k,
    )
    h = eq_e9_ventilated_solar_wall_heat_transfer_coefficient_w_k(20.0, dh)
    assert trans.u_i_w_m2k > 0 and trans.u_e_w_m2k > 0
    assert z > 0 and 0 < k < 1 and delta > 0 and h > 20


def test_e15_to_e18_solar_wall_collecting_area():
    trans = eq_e11_ventilated_solar_wall_transmittances_w_m2k(r_i_m2k_w=1.5, r_e_m2k_w=0.2, r_l_m2k_w=0.15)
    z = eq_e14_z_parameter_w_m2k(h_c_w_m2k=3.0, h_r_w_m2k=5.0, u_i_w_m2k=trans.u_i_w_m2k, u_e_w_m2k=trans.u_e_w_m2k)
    k = eq_e13_k_sw(area_sw_m2=12.0, z_w_m2k=z, rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05)
    gamma = 0.5
    omega = eq_e16_omega_solar_radiation_open_air_layer(gamma)
    u0 = eq_e17_u0_wall_transmittance_w_m2k(r_i_m2k_w=1.5, r_l_m2k_w=0.15, r_e_m2k_w=0.2)
    opaque = eq_e15_solar_wall_collecting_area_opaque_layer_m2(
        area_sw_m2=12.0, alpha=0.8, f_sh=0.9, frame_fraction=0.1, u0_w_m2k=u0,
        h_e_w_m2k=25.0, u_i_w_m2k=trans.u_i_w_m2k, rho_c_air_j_m3k=1200.0,
        q_ve_sw_m3_s=0.05, k_sw=k, omega=omega,
    )
    glazing = eq_e18_solar_wall_collecting_area_glazing_m2(
        area_sw_m2=12.0, alpha=0.8, f_sh=0.9, frame_factor=0.9, g_w=0.7,
        u0_w_m2k=u0, r_e_m2k_w=0.2, r_i_m2k_w=1.5, u_i_w_m2k=trans.u_i_w_m2k,
        u_e_w_m2k=trans.u_e_w_m2k, rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05,
        k_sw=k, omega=omega,
    )
    assert 0 < omega < 1 and u0 > 0 and opaque > 0 and glazing > 0


def test_e19_to_e21_ventilated_envelope():
    trans = eq_e11_ventilated_solar_wall_transmittances_w_m2k(r_i_m2k_w=1.5, r_e_m2k_w=0.2, r_l_m2k_w=0.15)
    z = eq_e14_z_parameter_w_m2k(h_c_w_m2k=3.0, h_r_w_m2k=5.0, u_i_w_m2k=trans.u_i_w_m2k, u_e_w_m2k=trans.u_e_w_m2k)
    k = eq_e13_k_sw(area_sw_m2=12.0, z_w_m2k=z, rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05)
    u0 = eq_e17_u0_wall_transmittance_w_m2k(r_i_m2k_w=1.5, r_l_m2k_w=0.15, r_e_m2k_w=0.2)
    eta = eq_e19_equivalent_heat_exchanger_efficiency(u0_w_m2k=u0, u_i_w_m2k=trans.u_i_w_m2k, u_e_w_m2k=trans.u_e_w_m2k, k_sw=k)
    opaque = eq_e20_ventilated_envelope_collecting_area_opaque_layer_m2(
        area_m2=12.0, alpha=0.8, f_sh=0.9, frame_fraction=0.1, u0_w_m2k=u0,
        h_e_w_m2k=25.0, u_i_w_m2k=trans.u_i_w_m2k, rho_c_air_j_m3k=1200.0,
        q_ve_sw_m3_s=0.05, k_sw=k,
    )
    glazing = eq_e21_ventilated_envelope_collecting_area_glazing_m2(
        area_m2=12.0, alpha=0.8, f_sh=0.9, frame_fraction=0.1, g_w=0.7,
        u0_w_m2k=u0, r_e_m2k_w=0.2, r_i_m2k_w=1.5, u_i_w_m2k=trans.u_i_w_m2k,
        u_e_w_m2k=trans.u_e_w_m2k, rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05,
        k_sw=k,
    )
    assert eta >= 0 and opaque > 0 and glazing > 0


def test_bundle_and_self_checks():
    bundle = ventilated_solar_wall_bundle(
        h0_w_k=20.0, area_sw_m2=12.0, r_i_m2k_w=1.5, r_e_m2k_w=0.2,
        r_l_m2k_w=0.15, h_c_w_m2k=3.0, h_r_w_m2k=5.0,
        rho_c_air_j_m3k=1200.0, q_ve_sw_m3_s=0.05, gamma_al=1.0,
    )
    assert bundle.h_total_w_k > 20.0
    report = run_annex_e_self_checks()
    assert report["all_checks_pass"]
    assert report["implemented_annex_e_equation_count"] == 21
    assert report["implemented_annex_e_table_count"] == 2
