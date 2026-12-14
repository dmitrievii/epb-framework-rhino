from iso13790.annex_b import (
    HeatTransferElementForMeanTemperature,
    airflow_coupling_instruction,
    eq_b_1_actual_mean_temperature_heating_deg_c,
    eq_b_2_actual_mean_temperature_cooling_deg_c,
    eq_b_3_h_ve_z_to_y_w_k,
    eq_b_4_h_ve_y_to_z_w_k,
    equivalent_boundary_temperature_deg_c,
    interzone_monthly_transfer,
    iterate_monthly_coupled_zone_temperatures,
    simple_hourly_coupled_boundary_conditions,
)


def test_equivalent_boundary_temperature():
    assert equivalent_boundary_temperature_deg_c(0.0, 10.0, 20.0, 5.0) == 100.0 / 15.0


def test_simple_hourly_coupled_boundary_conditions():
    result = simple_hourly_coupled_boundary_conditions(
        theta_e_deg_c=0.0,
        theta_az_prev_deg_c=20.0,
        h_tr_w_w_k=10.0,
        h_tr_iw_w_k=5.0,
        h_tr_em_w_k=30.0,
        h_tr_if_w_k=10.0,
    )
    assert result.theta_es_deg_c == 100.0 / 15.0
    assert result.theta_em_deg_c == 5.0
    assert result.h_tr_w_augmented_w_k == 15.0
    assert result.h_tr_em_augmented_w_k == 40.0


def test_airflow_coupling_instruction():
    assert airflow_coupling_instruction(0.0, 0.0) == "none"
    assert airflow_coupling_instruction(0.05, 0.0) == "one_direction"
    assert airflow_coupling_instruction(0.05, 0.02) == "both_directions_merge_zones"


def test_annex_b_actual_mean_temperatures():
    elements = [HeatTransferElementForMeanTemperature(100.0, 1.0, 0.0, 2.592)]
    assert eq_b_1_actual_mean_temperature_heating_deg_c(q_h_gn_mj=500.0, q_h_nd_mj=1000.0, elements=elements) == 1500.0 / 259.2
    assert eq_b_2_actual_mean_temperature_cooling_deg_c(q_c_gn_mj=500.0, q_c_nd_mj=100.0, elements=elements) == 400.0 / 259.2


def test_interzone_monthly_transfer():
    result = interzone_monthly_transfer(
        h_tr_zy_w_k=20.0,
        h_ve_z_to_y_w_k=12.0,
        theta_z_set_deg_c=20.0,
        theta_y_mn_deg_c=18.0,
        duration_megaseconds=2.592,
    )
    assert result.q_tr_zy_mj == 103.68
    assert result.q_ve_z_to_y_mj == 62.208
    assert result.theta_difference_k == 2.0


def test_b3_b4_ventilation_coefficients():
    assert eq_b_3_h_ve_z_to_y_w_k(0.05) == 60.0
    assert eq_b_4_h_ve_y_to_z_w_k(0.02) == 24.0


def test_monthly_iteration_controller_converges():
    def update(values):
        return {"Z1": 20.0 + 0.2 * (values["Z2"] - 18.0), "Z2": 18.0 + 0.2 * (values["Z1"] - 20.0)}

    result = iterate_monthly_coupled_zone_temperatures({"Z1": 21.0, "Z2": 17.0}, update, tolerance_deg_c=0.3, max_iterations=20)
    assert result.converged
    assert result.iterations <= 3
