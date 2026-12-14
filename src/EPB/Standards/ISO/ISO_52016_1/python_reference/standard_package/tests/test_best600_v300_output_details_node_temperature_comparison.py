from pathlib import Path

from standard_core.best600_v300_output_details_node_temperature_comparison import (
    compare_best600_v300_output_details_node_temperatures_v0_81,
    execute_best600_v300_selected_node_temperature_time_loop_v0_81,
    extract_best600_v300_output_details_node_temperature_reference_v0_81,
    load_best600_v300_output_details_node_temperature_metadata_v0_81,
    summarize_best600_v300_output_details_node_temperature_comparison_v0_81,
    write_best600_v300_output_details_node_temperature_report_files,
)


def test_v081_metadata_loads_and_has_source_policy() -> None:
    data = load_best600_v300_output_details_node_temperature_metadata_v0_81()
    assert data["package_version"].startswith("v0.81_best600_v300_output_details")
    assert data["workbook_source"]["case_id"] == "BESTEST600"
    assert data["validation_source_policy"]["code_txt_used_for_validation"] is False
    assert data["validation_source_policy"]["cached_excel_output_details_used_as_reference_target"] is True


def test_v081_output_details_reference_shape_and_selected_periods() -> None:
    ref = extract_best600_v300_output_details_node_temperature_reference_v0_81()
    assert len(ref["periods"]) == 2
    assert ref["periods"][0]["label"] == "m2; d1"
    assert ref["periods"][1]["label"] == "m7; d14"
    assert ref["periods"][0]["rows"][0]["excel_timestep_1_based"] == 745
    assert ref["periods"][1]["rows"][0]["excel_timestep_1_based"] == 4657
    assert len(ref["periods"][0]["rows"][0]["node_temperatures_c"]) == 33


def test_v081_comparison_records_node_temperature_discrepancy() -> None:
    comparison = compare_best600_v300_output_details_node_temperatures_v0_81()
    assert comparison["pass_fail"]["passed"] is False
    assert comparison["overall"]["hours_compared"] == 48
    assert comparison["overall"]["nodes_compared_per_hour"] == 33
    assert comparison["overall"]["node_temperature_values_compared"] == 1584
    assert comparison["overall"]["max_absolute_node_temperature_difference_k"] > 1.0
    assert comparison["status"].endswith("discrepancy_detected")


def test_v081_selected_node_time_loop_execution_returns_expected_shape() -> None:
    out = execute_best600_v300_selected_node_temperature_time_loop_v0_81()
    assert out["status"] == "executed_package_time_loop_selected_state_vectors"
    assert len(out["selected_periods"]) == 2
    assert len(out["selected_periods"][0]["rows"]) == 24
    assert len(out["selected_periods"][0]["rows"][0]["node_temperatures_c"]) == 33


def test_v081_summary_and_report_writer(tmp_path: Path) -> None:
    summary = summarize_best600_v300_output_details_node_temperature_comparison_v0_81()
    assert summary["claims"]["compared_to_cached_excel_output_details"] is True
    assert summary["claims"]["discrepancy_requires_follow_up"] is True
    paths = write_best600_v300_output_details_node_temperature_report_files(
        summary,
        tmp_path,
        "best600_v300_output_details_node_temperature_comparison_v0_81_test",
    )
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    text = Path(paths["markdown"]).read_text(encoding="utf-8")
    assert "Output_details" in text
    assert "discrepancy" in text.lower()
