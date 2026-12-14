from pathlib import Path

from standard_core.best900_v230_clause72_time_loop_execution import (
    assess_best900_v230_clause72_claim_gate_v0_86,
    build_best900_v230_clause72_validation_status_matrix_v0_86,
    build_best900_v230_executable_neutral_case_v0_86,
    compare_best900_v230_time_loop_against_clause72_reference_v0_86,
    execute_best900_v230_package_time_loop_v0_86,
    load_best900_v230_clause72_time_loop_metadata_v0_86,
    summarize_best900_v230_clause72_time_loop_execution_v0_86,
    write_best900_v230_clause72_time_loop_execution_report_files,
)


def test_v086_metadata_loads_and_preserves_discrepancy_status() -> None:
    data = load_best900_v230_clause72_time_loop_metadata_v0_86()
    assert data["package_version"] == "v0.86_best900_v230_execute_package_time_loop_against_clause72_reference_tables"
    assert data["case_id"] == "BESTEST900"
    assert data["validation_status"] == "failed_clause72_reference_table_comparison_discrepancy_detected"
    assert data["claim_gates"]["clause72_pass_fail_claim_allowed"] is False


def test_v086_executable_neutral_case_has_9504_hour_vectors_and_active_elements() -> None:
    case = build_best900_v230_executable_neutral_case_v0_86()
    assert case["case_id"] == "BESTEST900"
    assert case["time_axis_binding"]["macro_hours"] == 9504
    assert case["time_axis_binding"]["full_year_output_slice_zero_based"] == [744, 9504]
    assert len(case["elements"]) == 7
    assert len(case["input_vectors"]["external_air_temperature_c"]) == 9504
    assert len(case["input_vectors"]["element_incident_solar_w_m2"]) == 7
    assert case["zone"]["c_int_total_j_k"] == 480000.0


def test_v086_executes_package_time_loop_and_returns_expected_current_result() -> None:
    result = execute_best900_v230_package_time_loop_v0_86()
    assert result["macro_hours_executed"] == 9504
    assert abs(result["annual"]["heating_kwh"] - 1725.2267421486) < 1e-6
    assert abs(result["annual"]["cooling_kwh"] - 3297.177703145755) < 1e-6
    assert abs(result["annual"]["average_operative_temperature_c"] - 24.300313085426353) < 1e-9
    assert len(result["monthly"]["heating_kwh"]) == 12
    assert len(result["monthly"]["cooling_kwh"]) == 12


def test_v086_reference_table_comparison_fails_conservatively_and_records_deltas() -> None:
    comparison = compare_best900_v230_time_loop_against_clause72_reference_v0_86()
    assert comparison["overall_passed"] is False
    assert comparison["metrics"]["annual_heating_kwh"]["passed"] is False
    assert comparison["metrics"]["annual_cooling_kwh"]["passed"] is False
    assert comparison["metrics"]["annual_average_operative_temperature_c"]["passed"] is True
    assert abs(comparison["metrics"]["annual_heating_kwh"]["difference"] + 1634.7732578514) < 1e-6
    assert abs(comparison["metrics"]["annual_cooling_kwh"]["difference"] - 3221.177703145755) < 1e-6
    assert max(abs(v) for v in comparison["monthly_differences"]["cooling_kwh"]) > 600.0


def test_v086_status_matrix_and_claim_gates_block_clause72_pass_claim() -> None:
    matrix = {row["validation_layer"]: row for row in build_best900_v230_clause72_validation_status_matrix_v0_86()}
    assert matrix["input_workbook_binding"]["status"] == "passed"
    assert matrix["package_time_loop_execution"]["status"] == "executed"
    assert matrix["cached_workbook_equivalence"]["status"] == "not_available_no_xlsm"
    assert matrix["clause72_reference_table_comparison"]["claim_allowed"] is False
    gates = assess_best900_v230_clause72_claim_gate_v0_86()
    assert gates["package_solver_execution_claim_allowed"] is True
    assert gates["cached_workbook_equivalence_claim_allowed"] is False
    assert gates["clause72_pass_fail_claim_allowed"] is False
    assert gates["final_multi_case_validation_claim_allowed"] is False


def test_v086_summary_and_report_writer(tmp_path: Path) -> None:
    summary = summarize_best900_v230_clause72_time_loop_execution_v0_86()
    assert summary["validation_status"] == "failed_clause72_reference_table_comparison_discrepancy_detected"
    assert summary["recommended_next_step"] == "v0.87_best900_reference_discrepancy_root_cause_solar_mass_or_reference_mapping"
    paths = write_best900_v230_clause72_time_loop_execution_report_files(summary, tmp_path, "best900_v230_clause72_time_loop_execution_v0_86")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    text = Path(paths["markdown"]).read_text(encoding="utf-8")
    assert "Reference-table comparison" in text
    assert "failed_clause72_reference_table_comparison_discrepancy_detected" in text
