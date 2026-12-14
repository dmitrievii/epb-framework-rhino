from pathlib import Path

from standard_core.external_code_case600_excel_v3_exact_input_mapping import (
    assess_case600_excel_v3_external_code_exactness_7_3,
    build_case600_excel_v3_input_source_manifest_7_2,
    build_case600_excel_v3_to_external_code_payload_contract_7_3,
    load_case600_excel_v3_exact_input_mapping_metadata_v0_71,
    summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71,
    write_case600_excel_v3_to_external_code_exact_input_mapping_report_files,
)


def test_metadata_loads_case600_excel_v3_mapping():
    metadata = load_case600_excel_v3_exact_input_mapping_metadata_v0_71()
    assert metadata["case_identifier"] == "600"
    assert metadata["method_input_values"]["case_id"] == "BEST600"
    assert metadata["exactness_assessment"]["hourly_profile_rows_extracted"] == 8760
    assert metadata["exactness_assessment"]["hourly_climate_rows_extracted"] == 8760


def test_source_manifest_identifies_v3_case600_input_and_climate():
    manifest = build_case600_excel_v3_input_source_manifest_7_2()
    assert manifest["input_case_id"] == "BEST600"
    assert manifest["input_workbook"].endswith("BESTEST600_2026-02-12.xlsx")
    assert "DRYCOLD" in manifest["climate_workbook"]
    assert manifest["useful_floor_area_m2"] == 48
    assert manifest["ready_for_exact_external_code_rerun"] is False


def test_payload_contract_records_runtime_injections_and_required_patches():
    contract = build_case600_excel_v3_to_external_code_payload_contract_7_3()
    assert contract["case_identifier"] == "600"
    assert any("Theta_e_air" in item for item in contract["runtime_injections"])
    assert "window_g_value_parameterization" in contract["required_patch_classes"]
    assert contract["external_code_exact_input_comparison_allowed"] is False


def test_exactness_assessment_blocks_direct_rerun_until_code_contract_is_patched():
    assessment = assess_case600_excel_v3_external_code_exactness_7_3()
    assert assessment["source_input_extracted"] is True
    assert assessment["direct_external_code_rerun_allowed"] is False
    assert assessment["blocking_mismatch_count"] >= 2
    assert "window_g_value" in assessment["blocking_mismatch_fields"]


def test_summary_contains_reference_output_target_and_next_step():
    summary = summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71()
    assert summary["case_identifier"] == "600"
    assert summary["reference_output_target_from_v070_cached_excel"]["annual_heating_need_kwh"] > 5000
    assert summary["final_clause_7_2_validation_claimed"] is False
    assert summary["next_step"].startswith("v0.72")


def test_write_v071_report_files(tmp_path: Path):
    summary = summarize_case600_excel_v3_to_external_code_exact_input_mapping_v0_71()
    paths = write_case600_excel_v3_to_external_code_exact_input_mapping_report_files(summary, tmp_path, "case600_v071")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "Blocking mismatch" in Path(paths["markdown"]).read_text(encoding="utf-8")
