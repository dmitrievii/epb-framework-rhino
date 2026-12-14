import json
from pathlib import Path

import pytest

from standard_core.bestest_data_adapter import (
    BestestCaseTemplateInput,
    BestestTargetTemplate,
    bestest_case_template_from_dict_c,
    bestest_external_data_adapter_report_markdown_c,
    bestest_external_data_adapter_result_to_dict,
    build_bestest_validation_case_from_template_c,
    evaluate_bestest_template_with_external_data_c,
    load_external_bestest_reference_dataset_c,
)


def _template():
    return BestestCaseTemplateInput(
        validation_case_id="VAL",
        standard_reference="ISO 52017-1:2017 Clause 7.2",
        external_suite="BESTEST / ANSI ASHRAE 140",
        external_case_id=None,
        input_file=None,
        target_templates=(BestestTargetTemplate("heating", "Annual heating", "kWh"),),
        comments="test template",
    )


def test_external_reference_json_loader(tmp_path):
    path = tmp_path / "refs.json"
    path.write_text(json.dumps({
        "dataset_id": "demo",
        "source_reference": "user_supplied",
        "targets": [{"target_id": "heating", "reference_value": 100.0, "tolerance_abs": 1.0, "tolerance_rel": None, "source_reference": "fixture", "comments": "synthetic unit-test fixture"}],
    }))
    dataset = load_external_bestest_reference_dataset_c(path)
    assert dataset.dataset_id == "demo"
    assert dataset.targets_by_id["heating"].reference_value == pytest.approx(100.0)


def test_external_reference_csv_loader(tmp_path):
    path = tmp_path / "refs.csv"
    path.write_text("target_id,reference_value,tolerance_abs,tolerance_rel,source_reference,comments\nheating,100.0,1.0,,fixture,synthetic unit-test fixture\n")
    dataset = load_external_bestest_reference_dataset_c(path)
    assert dataset.targets_by_id["heating"].tolerance_abs == pytest.approx(1.0)


def test_case_template_from_dict():
    template = bestest_case_template_from_dict_c({
        "validation_case_id": "VAL",
        "standard_reference": "ISO 52017-1:2017 Clause 7.2",
        "external_suite": "BESTEST",
        "external_case_id": None,
        "input_file": None,
        "target_templates": [{"target_id": "heating", "quantity_name": "Annual heating", "unit": "kWh", "result_key": None, "comments": ""}],
    })
    assert template.target_templates[0].target_id == "heating"


def test_template_join_without_external_reference_marks_missing():
    case_input = build_bestest_validation_case_from_template_c(_template(), {}, None)
    assert case_input.targets[0].reference_value is None
    assert case_input.targets[0].source_reference == "external_reference_required"


def test_template_join_with_external_reference_can_pass(tmp_path):
    path = tmp_path / "refs.json"
    path.write_text(json.dumps({
        "targets": [{"target_id": "heating", "reference_value": 100.0, "tolerance_abs": 0.5, "tolerance_rel": None, "source_reference": "synthetic fixture", "comments": "unit test only"}]
    }))
    result = evaluate_bestest_template_with_external_data_c(_template(), {"heating": 100.25}, path)
    assert result.adapter_status == "pass"
    assert result.loaded_reference_target_count == 1
    assert result.missing_reference_target_ids == ()


def test_adapter_without_external_file_is_external_required():
    result = evaluate_bestest_template_with_external_data_c(_template(), {"heating": 100.0}, None)
    assert result.adapter_status == "external_reference_required"
    assert result.missing_reference_target_ids == ("heating",)


def test_adapter_result_serialization_contains_missing_ids():
    result = evaluate_bestest_template_with_external_data_c(_template(), {}, None)
    payload = bestest_external_data_adapter_result_to_dict(result)
    assert payload["missing_reference_target_ids"] == ["heating"]
    assert payload["adapter_status"] == "external_reference_required"


def test_adapter_markdown_report_contains_file_and_status(tmp_path):
    result = evaluate_bestest_template_with_external_data_c(_template(), {}, None)
    md = bestest_external_data_adapter_report_markdown_c("case", result)
    assert "external_reference_required" in md
    assert "External reference file" in md


def test_duplicate_external_reference_target_ids_are_rejected(tmp_path):
    path = tmp_path / "refs.json"
    path.write_text(json.dumps({
        "targets": [
            {"target_id": "heating", "reference_value": 100.0, "tolerance_abs": 1.0, "tolerance_rel": None, "source_reference": "fixture"},
            {"target_id": "heating", "reference_value": 101.0, "tolerance_abs": 1.0, "tolerance_rel": None, "source_reference": "fixture"}
        ]
    }))
    with pytest.raises(ValueError):
        load_external_bestest_reference_dataset_c(path)
