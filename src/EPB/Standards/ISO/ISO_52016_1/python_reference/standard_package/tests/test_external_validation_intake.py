from __future__ import annotations

import json
from pathlib import Path

from standard_core.external_validation_intake import (
    assess_external_code_execution_readiness_7_3,
    build_external_code_static_inventory_7_3,
    build_external_excel_source_manifest_7_3,
    build_external_validation_plan_7_3,
    build_validation_discrepancy_taxonomy_7_3,
    load_external_validation_intake_metadata_v0_67,
    normalize_external_code_output_json_7_3,
    summarize_external_validation_intake_v0_67,
    write_external_validation_intake_report_files,
)


def test_metadata_loads_and_records_code_first_order():
    metadata = load_external_validation_intake_metadata_v0_67()
    assert metadata["package_version"].startswith("v0.67")
    assert metadata["validation_order"][0] == "external_code_first"
    assert metadata["external_code_static_inventory"]["syntax_valid"] is True
    assert metadata["external_code_smoke_result"]["status"] == "smoke_passed"


def test_code_static_inventory_detects_entrypoints_and_globals():
    code = """
import numpy as np
ISO_CONSTANTS = {}
def load_input_data():
    return type_calculation
def run_simulation():
    return 'hourly detailed'
def main():
    return building_data_json, Theta_e_air
"""
    inventory = build_external_code_static_inventory_7_3(code)
    assert inventory["syntax_valid"] is True
    assert set(inventory["entrypoints_present"]) == {"load_input_data", "run_simulation", "main"}
    assert "type_calculation" in inventory["runtime_globals_not_defined_at_module_level"]
    assert "hourly detailed" in inventory["supported_route_literals_found"]


def test_readiness_blocks_missing_entrypoint_and_accepts_smoke_pass():
    blocked = assess_external_code_execution_readiness_7_3({"syntax_valid": True, "entrypoints_present": ["main"]})
    assert blocked["status"] == "blocked"
    assert any(item.startswith("missing_expected_entrypoints") for item in blocked["blockers"])

    ready = assess_external_code_execution_readiness_7_3(
        {
            "syntax_valid": True,
            "entrypoints_present": ["load_input_data", "run_simulation", "main"],
            "runtime_globals_not_defined_at_module_level": ["type_calculation"],
        },
        {"status": "smoke_passed"},
    )
    assert ready["status"] == "ready_for_controlled_adapter_run"
    assert ready["requires_runtime_injection"] is True


def test_normalize_external_output_json():
    payload = [
        {
            "building_id": "B1",
            "zones": {
                "Z1": {
                    "simulation_results": {
                        "heating_load_w": [1000.0, 0.0, 500.0],
                        "cooling_load_w": [0.0, 2000.0, 0.0],
                        "indoor_air_temperature_c": [20.0, 27.0, 19.5],
                    }
                }
            },
        }
    ]
    result = normalize_external_code_output_json_7_3(json.dumps(payload))
    assert result["status"] == "smoke_passed"
    assert result["total_heating_kwh"] == 1.5
    assert result["total_cooling_kwh"] == 2.0
    assert result["indoor_air_temperature_min_c"] == 19.5


def test_excel_source_manifest_classifies_macro_and_input_files():
    manifest = build_external_excel_source_manifest_7_3(
        [
            {"file_name": "Code.txt"},
            {"file_name": "Input_ISO_52016-1_v2.40_BESTEST600.xlsx"},
            {"file_name": "DemoCalc_ISO_52016-1_v3.00_BEST600.xlsm"},
            {"file_name": "Demo_XLS_on_ISO_52016-1_v3.00.zip"},
        ]
    )
    assert manifest["counts"]["code_files"] == 1
    assert manifest["counts"]["xlsx_input_files"] == 1
    assert manifest["counts"]["xlsm_macro_workbooks"] == 1
    assert manifest["counts"]["zip_archives"] == 1
    assert manifest["counts"]["macro_enabled_declared"] == 1


def test_discrepancy_taxonomy_contains_mapping_error():
    taxonomy = build_validation_discrepancy_taxonomy_7_3()
    assert any(row["class"] == "INPUT_MAPPING_ERROR" for row in taxonomy)
    assert any(row["class"] == "EXCEL_REFERENCE_ISSUE" for row in taxonomy)


def test_validation_plan_is_code_first_then_excel():
    plan = build_external_validation_plan_7_3()
    assert [item["name"] for item in plan[:3]] == [
        "source_register",
        "external_code_static_intake",
        "external_code_smoke_adapter",
    ]
    assert plan[4]["name"] == "excel_macro_workbook_validation"


def test_summary_uses_metadata_manifest_and_does_not_claim_validation():
    summary = summarize_external_validation_intake_v0_67()
    assert summary["status"] == "external_validation_intake_created_no_final_clause72_pass_claimed"
    assert summary["external_code_readiness"]["status"] == "ready_for_controlled_adapter_run"
    assert summary["source_manifest"]["counts"]["total"] >= 10
    assert summary["next_step"].startswith("v0.68")


def test_write_report_files(tmp_path: Path):
    summary = summarize_external_validation_intake_v0_67()
    paths = write_external_validation_intake_report_files(summary, tmp_path, "external_validation_intake")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "Final Clause 7.2 validation claimed: `False`" in Path(paths["markdown"]).read_text(encoding="utf-8")
