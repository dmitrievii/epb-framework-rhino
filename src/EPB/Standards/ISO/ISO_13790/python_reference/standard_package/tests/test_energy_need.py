from iso13790.energy_need import (
    MonthlyNeedInputs,
    calc_monthly_or_seasonal_heating_need,
    calc_monthly_or_seasonal_cooling_need,
    eq_4_heating_need_intermittent,
    eq_6_cooling_need_intermittent,
    eq_10_heating_season_length_months,
    eq_11_heating_season_fraction_method_a,
    eq_12_heating_balance_ratio_limit,
    eq_13_cooling_season_length_months,
    eq_14_cooling_season_fraction_method_a,
    eq_15_cooling_inverse_balance_ratio_limit,
    heating_season_fractions_method_a,
    cooling_season_fractions_method_a,
    heating_season_fractions_method_b,
    cooling_season_fractions_method_b,
    simple_hourly_season_length_hours,
    two_step_system_interaction,
    get_clause_7_procedure,
    run_clause_7_self_checks,
)


def test_clause_7_table_3_route():
    assert get_clause_7_procedure("simple_hourly")["calculation_of_energy_need_for_heating_and_cooling"] == "7.2.2"


def test_monthly_heating_continuous_path():
    result = calc_monthly_or_seasonal_heating_need(
        MonthlyNeedInputs(q_tr=80.0, q_ve=20.0, q_int=10.0, q_sol=15.0, eta_h_gn=0.6)
    )
    assert result == 85.0


def test_monthly_cooling_continuous_path():
    result = calc_monthly_or_seasonal_cooling_need(
        MonthlyNeedInputs(q_tr=60.0, q_ve=20.0, q_int=100.0, q_sol=40.0, eta_c_ls=0.5)
    )
    assert result == 100.0


def test_eq_4_and_eq_6_dispatch_intermittent_values():
    assert eq_4_heating_need_intermittent(12.0) == 12.0
    assert eq_6_cooling_need_intermittent(13.0) == 13.0


def test_eq_10_and_eq_13_sum_fractions():
    assert eq_10_heating_season_length_months([1.0] * 6 + [0.0] * 6) == 6.0
    assert eq_13_cooling_season_length_months([0.0] * 8 + [0.5] * 4) == 2.0


def test_method_a_fractions():
    assert abs(eq_11_heating_season_fraction_method_a(10, 5, 3, 2) - 0.5) < 1e-12
    assert abs(eq_14_cooling_season_fraction_method_a(10, 30) - 0.75) < 1e-12
    assert heating_season_fractions_method_a([10]*12, [0]*12) == [1.0] * 12
    assert cooling_season_fractions_method_a([0]*12, [10]*12) == [1.0] * 12


def test_method_b_limits():
    assert eq_12_heating_balance_ratio_limit(2.0) == 1.5
    assert eq_15_cooling_inverse_balance_ratio_limit(2.0) == 1.5


def test_method_b_heating_and_cooling_fractions_valid():
    gamma_h = [0.5, 0.8, 1.2, 1.7, 2.4, 3.0, 2.2, 1.6, 1.0, 0.7, 0.4, 0.3]
    gamma_c = [4.0, 3.0, 2.0, 1.2, 0.8, 0.5, 0.4, 0.6, 1.0, 1.8, 3.0, 4.0]
    f_h = heating_season_fractions_method_b(gamma_h, 2.0)
    f_c = cooling_season_fractions_method_b(gamma_c, 2.0)
    assert len(f_h) == 12 and all(0 <= x <= 1 for x in f_h)
    assert len(f_c) == 12 and all(0 <= x <= 1 for x in f_c)


def test_simple_hourly_threshold():
    assert simple_hourly_season_length_hours([0]*10 + [200]*10, area_f_m2=100, window_hours=4) > 0


def test_two_step_interaction():
    def kernel(extra_gain):
        return max(0.0, 100.0 - extra_gain), 10.0 + 0.25 * extra_gain
    result = two_step_system_interaction(first_step=kernel, recoverable_gain_model=lambda h, c: 0.1*h)
    assert result.iterations_used == 2
    assert result.final_heating_need < result.first_step_heating_need


def test_clause_7_self_checks():
    checks = run_clause_7_self_checks()
    assert checks["all_checks_pass"]
