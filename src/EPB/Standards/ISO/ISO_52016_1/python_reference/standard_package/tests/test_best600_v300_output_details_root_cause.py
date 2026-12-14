from pathlib import Path

from standard_core.best600_v300_output_details_root_cause import (
    assess_best600_v300_output_details_layer_capacity_hypothesis_v0_82,
    assess_best600_v300_output_details_node_mapping_hypothesis_v0_82,
    build_best600_v300_output_details_timestep_offset_diagnosis_v0_82,
    compare_best600_v300_output_details_with_corrected_time_index_v0_82,
    load_best600_v300_output_details_root_cause_metadata_v0_82,
    summarize_best600_v300_output_details_root_cause_v0_82,
    write_best600_v300_output_details_root_cause_report_files,
)


def test_v082_metadata_loads_and_identifies_primary_root_cause() -> None:
    data = load_best600_v300_output_details_root_cause_metadata_v0_82()
    assert data["package_version"].startswith("v0.82_best600_v300_output_details")
    assert data["workbook_source"]["case_id"] == "BESTEST600"
    assert data["claims"]["time_index_offset_primary_cause"] is True
    assert data["claims"]["layer_capacity_primary_cause"] is False
    assert data["claims"]["node_mapping_primary_cause"] is False


def test_v082_timestep_offset_rule_adds_744_hour_initialization() -> None:
    diagnosis = build_best600_v300_output_details_timestep_offset_diagnosis_v0_82()
    assert diagnosis["classification"] == "confirmed_primary_root_cause"
    assert diagnosis["initialization_offset_hours"] == 744
    assert diagnosis["corrected_formula"] == "zero_based_9504_index = initialization_offset_hours + (Output_details_timestep_1_based - 1)"
    examples = diagnosis["examples"]
    assert examples[0]["output_details_timestep_cell_value_1_based"] == 745
    assert examples[0]["v081_incorrect_zero_based_index"] == 744
    assert examples[0]["v082_corrected_zero_based_9504_index"] == 1488
    assert examples[1]["v082_corrected_zero_based_9504_index"] == 5400


def test_v082_node_mapping_and_layer_capacity_are_rejected_as_primary_causes() -> None:
    node = assess_best600_v300_output_details_node_mapping_hypothesis_v0_82()
    layer = assess_best600_v300_output_details_layer_capacity_hypothesis_v0_82()
    assert node["conclusion"] == "node_mapping_not_primary_root_cause"
    assert node["reversed_within_each_element"]["mean_absolute_node_temperature_difference_k"] > node["identity_order"]["mean_absolute_node_temperature_difference_k"]
    assert layer["classification"] == "rejected_as_primary_root_cause"


def test_v082_corrected_comparison_passes_at_numerical_noise_level() -> None:
    comparison = compare_best600_v300_output_details_with_corrected_time_index_v0_82()
    assert comparison["pass_fail"]["passed"] is True
    assert comparison["overall"]["hours_compared"] == 48
    assert comparison["overall"]["nodes_compared_per_hour"] == 33
    assert comparison["overall"]["node_temperature_values_compared"] == 1584
    assert comparison["overall"]["max_absolute_node_temperature_difference_k"] < 1.0e-6


def test_v082_summary_and_report_writer(tmp_path: Path) -> None:
    summary = summarize_best600_v300_output_details_root_cause_v0_82()
    assert summary["claims"]["corrected_selected_node_comparison_passed"] is True
    paths = write_best600_v300_output_details_root_cause_report_files(
        summary,
        tmp_path,
        "best600_v300_output_details_root_cause_v0_82_test",
    )
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    text = Path(paths["markdown"]).read_text(encoding="utf-8")
    assert "744" in text
    assert "time" in text.lower()
    assert "Layer capacity" in text
