import json

import pytest

from standard_core.bestest_data_adapter import BestestCaseTemplateInput, BestestTargetTemplate
from standard_core.external_model_output_adapter import (
    ExternalModelOutputDataset,
    ExternalModelOutputTargetRecord,
    bestest_external_model_output_case_from_dict_c,
    calculated_values_from_external_model_output_c,
    evaluate_bestest_template_with_external_model_outputs_c,
    external_model_output_adapter_report_markdown_c,
    external_model_output_adapter_result_to_dict,
    load_external_model_output_dataset_c,
)


def _template():
    return BestestCaseTemplateInput(
        validation_case_id="VAL",
        standard_reference="ISO 52017-1:2017 Clause 7.2",
        external_suite="BESTEST / ANSI ASHRAE 140",
        external_case_id="600",
        input_file="external/bestest_case_600.inp",
        target_templates=(
            BestestTargetTemplate("heating", "Annual heating", "kWh", "annual_heating_kwh"),
            BestestTargetTemplate("cooling", "Annual cooling", "kWh", None),
        ),
        comments="unit-test template",
    )


def test_external_model_output_json_loader(tmp_path):
    path = tmp_path / "model_outputs.json"
    path.write_text(json.dumps({
        "dataset_id": "demo_run",
        "source_reference": "external simulation fixture",
        "results": [
            {"result_key": "annual_heating_kwh", "calculated_value": 100.0, "unit": "kWh", "source_reference": "fixture"}
        ],
    }))
    dataset = load_external_model_output_dataset_c(path)
    assert dataset.dataset_id == "demo_run"
    assert dataset.results_by_key["annual_heating_kwh"].calculated_value == pytest.approx(100.0)


def test_external_model_output_csv_loader(tmp_path):
    path = tmp_path / "model_outputs.csv"
    path.write_text("result_key,calculated_value,unit,source_reference,comments\nannual_heating_kwh,100.0,kWh,fixture,synthetic unit-test fixture\n")
    dataset = load_external_model_output_dataset_c(path)
    assert dataset.results_by_key["annual_heating_kwh"].unit == "kWh"


def test_case_template_wrapper_from_dict():
    template = bestest_external_model_output_case_from_dict_c({
        "validation_case_id": "VAL",
        "standard_reference": "ISO 52017-1:2017 Clause 7.2",
        "external_suite": "BESTEST",
        "target_templates": [{"target_id": "heating", "quantity_name": "Annual heating", "unit": "kWh", "result_key": "annual_heating_kwh"}],
    })
    assert template.target_templates[0].result_key == "annual_heating_kwh"


def test_calculated_values_map_result_key_to_target_id():
    dataset = ExternalModelOutputDataset(
        "demo",
        "fixture",
        {
            "annual_heating_kwh": ExternalModelOutputTargetRecord("annual_heating_kwh", 100.0, "kWh"),
            "cooling": ExternalModelOutputTargetRecord("cooling", 50.0, "kWh"),
        },
    )
    values = calculated_values_from_external_model_output_c(_template(), dataset)
    assert values["heating"] == pytest.approx(100.0)
    assert values["cooling"] == pytest.approx(50.0)


def test_missing_model_output_maps_to_none():
    values = calculated_values_from_external_model_output_c(_template(), None)
    assert values == {"heating": None, "cooling": None}


def test_unit_mismatch_is_rejected():
    dataset = ExternalModelOutputDataset(
        "demo",
        "fixture",
        {"annual_heating_kwh": ExternalModelOutputTargetRecord("annual_heating_kwh", 100.0, "MJ")},
    )
    with pytest.raises(ValueError):
        calculated_values_from_external_model_output_c(_template(), dataset)


def test_duplicate_model_output_keys_are_rejected(tmp_path):
    path = tmp_path / "model_outputs.json"
    path.write_text(json.dumps({
        "results": [
            {"result_key": "annual_heating_kwh", "calculated_value": 100.0, "unit": "kWh"},
            {"result_key": "annual_heating_kwh", "calculated_value": 101.0, "unit": "kWh"},
        ]
    }))
    with pytest.raises(ValueError):
        load_external_model_output_dataset_c(path)


def test_evaluate_with_no_model_file_is_external_required():
    result = evaluate_bestest_template_with_external_model_outputs_c(_template(), None, None)
    assert result.adapter_status == "external_reference_required"
    assert result.missing_model_output_target_ids == ("heating", "cooling")


def test_evaluate_with_model_output_and_reference_can_pass(tmp_path):
    model_path = tmp_path / "model_outputs.json"
    model_path.write_text(json.dumps({
        "results": [
            {"result_key": "annual_heating_kwh", "calculated_value": 100.25, "unit": "kWh"},
            {"result_key": "cooling", "calculated_value": 49.75, "unit": "kWh"},
        ]
    }))
    ref_path = tmp_path / "refs.json"
    ref_path.write_text(json.dumps({
        "targets": [
            {"target_id": "heating", "reference_value": 100.0, "tolerance_abs": 0.5, "tolerance_rel": None, "source_reference": "synthetic fixture"},
            {"target_id": "cooling", "reference_value": 50.0, "tolerance_abs": 0.5, "tolerance_rel": None, "source_reference": "synthetic fixture"},
        ]
    }))
    result = evaluate_bestest_template_with_external_model_outputs_c(_template(), model_path, ref_path)
    assert result.adapter_status == "pass"
    assert result.missing_model_output_target_ids == ()
    assert result.external_reference_adapter_result.validation_result.pass_fail == "pass"


def test_adapter_result_serialization_contains_missing_model_outputs():
    result = evaluate_bestest_template_with_external_model_outputs_c(_template(), None, None)
    payload = external_model_output_adapter_result_to_dict(result)
    assert payload["missing_model_output_target_ids"] == ["heating", "cooling"]
    assert payload["adapter_status"] == "external_reference_required"


def test_adapter_markdown_report_contains_model_output_status():
    result = evaluate_bestest_template_with_external_model_outputs_c(_template(), None, None)
    md = external_model_output_adapter_report_markdown_c("case", result)
    assert "External model-output file" in md
    assert "external_reference_required" in md
