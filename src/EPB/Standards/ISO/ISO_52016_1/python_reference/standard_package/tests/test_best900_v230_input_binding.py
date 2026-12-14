from pathlib import Path

from standard_core.best900_v230_input_binding import (
    assess_best900_v230_9504_hour_binding_completeness_v0_85,
    assess_best900_v230_binding_claim_gate_v0_85,
    build_best900_v230_9504_hour_solver_input_binding_v0_85,
    build_best900_v230_binding_status_matrix_v0_85,
    extract_best900_drycold_climate_binding_v0_85,
    extract_best900_v230_9504_hour_profile_vectors_v0_85,
    extract_best900_v230_element_table_binding_v0_85,
    load_best900_v230_input_binding_metadata_v0_85,
    summarize_best900_v230_input_binding_v0_85,
    write_best900_v230_input_binding_report_files,
)


def test_v085_metadata_loads_and_records_no_xlsm_confirmation() -> None:
    data = load_best900_v230_input_binding_metadata_v0_85()
    assert data["package_version"] == "v0.85_best900_v230_input_workbook_to_9504_hour_solver_input_binding"
    assert data["case_id"] == "BESTEST900"
    assert data["source_policy"]["iso52016_1_role"] == "hourly_zone_solver"
    assert data["source_policy"]["code_txt_used_for_validation"] is False
    assert data["workbook_sources"]["calculation_xlsm"]["available"] is False
    assert "User confirmed" in data["workbook_sources"]["calculation_xlsm"]["finding"]


def test_v085_profile_vectors_have_9504_hours_and_expected_constant_bestest_inputs() -> None:
    profile = extract_best900_v230_9504_hour_profile_vectors_v0_85()
    assert len(profile["duration_s"]) == 9504
    assert len(profile["heating_setpoint_c"]) == 9504
    assert len(profile["cooling_setpoint_c"]) == 9504
    assert len(profile["ventilation_heat_transfer_w_k"]) == 9504
    assert profile["time_axis_binding"]["initialization_hours"] == 744
    assert profile["heating_setpoint_c"][0] == 20
    assert profile["cooling_setpoint_c"][744] == 27
    assert abs(profile["internal_heat_gain_w"][744] - 200.0) < 1e-9
    assert abs(profile["ventilation_heat_transfer_w_k"][744] - 17.712) < 1e-9


def test_v085_element_binding_has_heavy_best900_elements_and_required_orientations() -> None:
    elements = extract_best900_v230_element_table_binding_v0_85()
    assert elements["active_element_count"] == 7
    names = {row["name"] for row in elements["elements"]}
    assert {"ground fl - as external element", "wall S", "window S", "flat roof"}.issubset(names)
    wall_s = next(row for row in elements["elements"] if row["name"] == "wall S")
    assert wall_s["kappa_m_j_m2k"] == 175000.0
    assert wall_s["orientation_tilt_id"] == "SV"
    assert set(elements["orientation_keys_required"]).issubset(set(elements["orientation_keys_available"]))


def test_v085_climate_binding_has_9504_hour_drycold_vectors() -> None:
    climate = extract_best900_drycold_climate_binding_v0_85()
    assert len(climate["external_air_temperature_c"]) == 9504
    assert len(climate["supply_temperature_c"]) == 9504
    solar = climate["element_incident_solar_w_m2"]
    assert set(solar) == {"HOR", "NV", "EV", "SV", "WV"}
    assert all(len(values) == 9504 for values in solar.values())
    assert climate["climate_vector_stats"]["external_air_temperature_c"]["min"] < -20.0
    assert climate["climate_vector_stats"]["SV_total_w_m2"]["max"] > 900.0


def test_v085_complete_solver_input_contract_is_ready_but_not_executed() -> None:
    binding = build_best900_v230_9504_hour_solver_input_binding_v0_85()
    assert binding["case_id"] == "BESTEST900"
    assert binding["time_axis_binding"]["profile_rows"] == 9504
    assert len(binding["solver_input_vectors"]["external_air_temperature_c"]) == 9504
    assert len(binding["solver_input_vectors"]["element_incident_solar_w_m2"]["HOR"]) == 9504
    assert binding["clause72_reference_targets"]["annual_heating_need_kwh"] == 3360.0
    complete = assess_best900_v230_9504_hour_binding_completeness_v0_85()
    assert complete["ready_for_package_solver_execution_against_clause72_reference_tables"] is True
    assert complete["package_solver_executed_in_v0_85"] is False
    assert complete["all_vector_lengths_equal_9504_recomputed"] is True


def test_v085_status_matrix_and_claim_gates_are_conservative() -> None:
    rows = {row["validation_layer"]: row for row in build_best900_v230_binding_status_matrix_v0_85()}
    assert rows["9504_hour_profile_binding"]["status"] == "passed"
    assert rows["package_solver_execution"]["status"] == "not_executed_in_v0_85"
    assert rows["cached_workbook_equivalence"]["status"] == "not_available_no_xlsm"
    gates = assess_best900_v230_binding_claim_gate_v0_85()
    assert gates["input_binding_claim_allowed"] is True
    assert gates["solver_execution_claim_allowed"] is False
    assert gates["clause72_pass_fail_claim_allowed"] is False
    assert gates["final_multi_case_validation_claim_allowed"] is False


def test_v085_summary_and_report_writer(tmp_path: Path) -> None:
    summary = summarize_best900_v230_input_binding_v0_85()
    assert summary["validation_status"] == "passed_input_to_9504_hour_solver_input_binding_no_numeric_validation_claim"
    assert summary["active_element_count"] == 7
    assert summary["recommended_next_step"] == "v0.86_best900_v230_execute_package_time_loop_against_clause72_reference_tables"
    paths = write_best900_v230_input_binding_report_files(summary, tmp_path, "best900_v230_input_binding_v0_85")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "input-workbook to 9504-hour" in Path(paths["markdown"]).read_text(encoding="utf-8")
