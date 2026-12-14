from pathlib import Path

from standard_core.best940_v293_output_details_node_temperature_comparison import (
    compare_best940_v293_output_details_node_temperatures_v0_77,
    execute_best940_v293_selected_node_temperature_time_loop_v0_77,
    extract_best940_v293_output_details_node_temperature_reference_v0_77,
    load_best940_v293_output_details_node_temperature_metadata_v0_77,
    summarize_best940_v293_output_details_node_temperature_comparison_v0_77,
    write_best940_v293_output_details_node_temperature_report_files,
)


def test_v077_metadata_loads_and_has_source_policy():
    data = load_best940_v293_output_details_node_temperature_metadata_v0_77()
    assert data["package_version"].startswith("v0.77_best940_v293_output_details")
    assert data["workbook_source"]["case_id"] == "BESTEST940"
    assert data["validation_source_policy"]["code_txt_used_for_validation"] is False
    assert data["validation_source_policy"]["cached_excel_output_details_used_as_reference_target"] is True


def test_v077_output_details_reference_shape_and_selected_days():
    ref = extract_best940_v293_output_details_node_temperature_reference_v0_77()
    assert len(ref["periods"]) == 2
    assert ref["periods"][0]["label"] == "m1; d4"
    assert ref["periods"][1]["label"] == "m7; d27"
    assert ref["periods"][0]["rows"][0]["excel_timestep_1_based"] == 817
    assert ref["periods"][1]["rows"][0]["excel_timestep_1_based"] == 5713
    assert len(ref["periods"][0]["rows"][0]["node_temperatures_c"]) == 33


def test_v077_comparison_passes_cached_output_details_equivalence():
    comparison = compare_best940_v293_output_details_node_temperatures_v0_77()
    assert comparison["pass_fail"]["passed"] is True
    assert comparison["overall"]["hours_compared"] == 48
    assert comparison["overall"]["nodes_compared_per_hour"] == 33
    assert comparison["overall"]["node_temperature_values_compared"] == 1584
    assert comparison["overall"]["max_absolute_node_temperature_difference_k"] < 1.0e-6


def test_v077_selected_node_time_loop_execution_returns_expected_shape():
    out = execute_best940_v293_selected_node_temperature_time_loop_v0_77()
    assert out["status"] == "executed_package_time_loop_selected_state_vectors"
    assert len(out["selected_periods"]) == 2
    assert len(out["selected_periods"][0]["rows"]) == 24
    assert len(out["selected_periods"][0]["rows"][0]["node_temperatures_c"]) == 33


def test_v077_summary_and_report_writer(tmp_path: Path):
    summary = summarize_best940_v293_output_details_node_temperature_comparison_v0_77()
    assert summary["claims"]["compared_to_cached_excel_output_details"] is True
    paths = write_best940_v293_output_details_node_temperature_report_files(
        summary,
        tmp_path,
        "best940_v293_output_details_node_temperature_comparison_v0_77_test",
    )
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "Output_details" in Path(paths["markdown"]).read_text(encoding="utf-8")
