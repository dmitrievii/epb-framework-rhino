from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.hourly_alternative_validation import (
    assess_clause73_validation_readiness,
    build_alternative_method_declaration_7_3,
    get_allowed_alternative_methods_7_3,
    get_table_a10_b10_alternative_choice_metadata,
    load_hourly_alternative_validation_metadata,
    report_alternative_method_deviation_7_3,
    summarize_hourly_method_validation_alternative_procedures_7_3,
    write_alternative_validation_report_files,
)


def test_metadata_loads_and_lists_three_alternatives():
    metadata = load_hourly_alternative_validation_metadata()
    assert metadata["clause"] == "7.3"
    assert len(metadata["allowed_alternative_methods"]) == 3
    assert "ISO52016_PROC_7_3_ALTERNATIVE_VALIDATION_SUMMARY" in metadata["implemented_audit_ids"]


def test_allowed_methods_include_solution_and_node_choices():
    methods = get_allowed_alternative_methods_7_3()
    assert "actual_temperature_and_load_solution_6_5_5_2" in methods
    assert "node_layer_conversion_6_5_7_1" in methods
    assert methods["actual_temperature_and_load_solution_6_5_5_2"]["related_clause"] == "6.5.5.2"


def test_table_a10_b10_defaults_are_yes():
    metadata = get_table_a10_b10_alternative_choice_metadata()
    defaults = metadata["informative_default_choices"]
    assert defaults["actual_temperature_and_load_solution_6_5_5_2"] is True
    assert defaults["longwave_radiation_exchange_6_5_6_3_1"] is True
    assert defaults["node_layer_conversion_6_5_7_1"] is True


def test_alternative_declaration_requires_reference_for_false_choice():
    declaration = build_alternative_method_declaration_7_3(
        {"actual_temperature_and_load_solution_6_5_5_2": False},
        {},
    )
    assert declaration["requires_clause_7_2_validation"] is True
    assert declaration["alternative_count"] == 1
    assert declaration["missing_alternative_method_references"] == ["actual_temperature_and_load_solution_6_5_5_2"]


def test_declaration_rejects_unknown_key():
    with pytest.raises(ValueError, match="Unknown alternative choice"):
        build_alternative_method_declaration_7_3({"unknown": False})


def test_declaration_rejects_non_boolean_choice():
    with pytest.raises(ValueError, match="must be boolean"):
        build_alternative_method_declaration_7_3({"node_layer_conversion_6_5_7_1": "No"})


def test_deviation_row_reports_without_tolerance_and_with_sign():
    row = report_alternative_method_deviation_7_3(
        case_identifier="600",
        metric_id="annual_heating_need_kwh",
        metric_unit="kWh",
        alternative_calculated_value=5134.0,
        reference_value=5133.0,
    )
    assert row["deviation"] == pytest.approx(1.0)
    assert row["pass_fail"] == "reported_without_pass_fail_tolerance"


def test_deviation_row_passes_with_explicit_tolerance():
    row = report_alternative_method_deviation_7_3(
        case_identifier="600",
        metric_id="annual_heating_need_kwh",
        metric_unit="kWh",
        alternative_calculated_value=5134.0,
        reference_value=5133.0,
        tolerance_abs=2.0,
    )
    assert row["pass_fail"] == "pass"


def test_deviation_row_rejects_unknown_case_and_negative_tolerance():
    with pytest.raises(ValueError, match="case_identifier"):
        report_alternative_method_deviation_7_3(
            case_identifier="601",
            metric_id="x",
            metric_unit="kWh",
            alternative_calculated_value=1.0,
            reference_value=1.0,
        )
    with pytest.raises(ValueError, match="tolerance_abs"):
        report_alternative_method_deviation_7_3(
            case_identifier="600",
            metric_id="x",
            metric_unit="kWh",
            alternative_calculated_value=1.0,
            reference_value=1.0,
            tolerance_abs=-1.0,
        )


def test_readiness_reports_blockers_when_clause72_not_ready():
    declaration = build_alternative_method_declaration_7_3(
        {"node_layer_conversion_6_5_7_1": False},
        {"node_layer_conversion_6_5_7_1": "finite-volume node splitter v1"},
    )
    readiness = assess_clause73_validation_readiness(declaration, {"ready_to_run": False}, [])
    assert readiness["status"] == "external_reference_required"
    assert "clause_7_2_verification_not_ready_or_not_executed" in readiness["blockers"]
    assert "no_deviation_rows_reported" in readiness["blockers"]


def test_summary_marks_external_reference_required_for_alternative_without_clause72():
    summary = summarize_hourly_method_validation_alternative_procedures_7_3(
        {
            "alternative_choices": {"node_layer_conversion_6_5_7_1": False},
            "alternative_method_references": {"node_layer_conversion_6_5_7_1": "explicit alternative node conversion method"},
            "clause72_execution_status": {"ready_to_run": False, "status": "external_reference_required"},
            "deviation_rows": [
                {
                    "case_identifier": "600",
                    "metric_id": "annual_heating_need_kwh",
                    "metric_unit": "kWh",
                    "alternative_calculated_value": 5134.0,
                    "reference_value": 5133.0,
                    "tolerance_abs": 2.0,
                }
            ],
        }
    )
    assert summary["validation_status"] == "external_reference_required"
    assert summary["alternative_declaration"]["alternative_count"] == 1
    assert summary["deviation_rows"][0]["pass_fail"] == "pass"


def test_summary_no_alternative_is_not_applicable():
    summary = summarize_hourly_method_validation_alternative_procedures_7_3({"alternative_choices": {}})
    assert summary["validation_status"] == "not_applicable_no_alternative_method_declared"
    assert summary["alternative_declaration"]["requires_clause_7_2_validation"] is False


def test_write_alternative_validation_report_files(tmp_path: Path):
    summary = summarize_hourly_method_validation_alternative_procedures_7_3(
        {"alternative_choices": {"actual_temperature_and_load_solution_6_5_5_2": False}}
    )
    paths = write_alternative_validation_report_files(summary, tmp_path, "clause73")
    assert json.loads(Path(paths["json_report_path"]).read_text(encoding="utf-8"))["clause"] == "7.3"
    assert "Clause 7.3 alternative hourly-method validation" in Path(paths["markdown_report_path"]).read_text(encoding="utf-8")
