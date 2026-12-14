import pytest

from standard_core.bestest_validation_interface import (
    BestestValidationCaseInput,
    BestestValidationTargetInput,
    bestest_validation_case_from_dict_c,
    bestest_validation_case_result_to_dict,
    bestest_validation_report_markdown_c,
    evaluate_bestest_validation_case_c,
)


def test_bestest_validation_passes_when_reference_and_tolerance_available():
    target = BestestValidationTargetInput(
        target_id="heating",
        quantity_name="Annual heating load",
        unit="kWh",
        calculated_value=100.0,
        reference_value=100.05,
        tolerance_abs=0.1,
        tolerance_rel=None,
        source_reference="external BESTEST reference dataset",
    )
    result = evaluate_bestest_validation_case_c(
        BestestValidationCaseInput("VAL", "ISO 52017-1:2017 Clause 7.2", "BESTEST", None, (target,))
    )
    assert result.pass_fail == "pass"
    assert result.target_results[0].absolute_error == pytest.approx(0.05)


def test_bestest_validation_fails_when_tolerance_exceeded():
    target = BestestValidationTargetInput(
        target_id="cooling",
        quantity_name="Annual cooling load",
        unit="kWh",
        calculated_value=120.0,
        reference_value=100.0,
        tolerance_abs=1.0,
        tolerance_rel=0.05,
        source_reference="external BESTEST reference dataset",
    )
    result = evaluate_bestest_validation_case_c(
        BestestValidationCaseInput("VAL", "ISO 52017-1:2017 Clause 7.2", "BESTEST", None, (target,))
    )
    assert result.pass_fail == "fail"
    assert result.target_results[0].relative_error == pytest.approx(0.2)


def test_bestest_validation_classifies_missing_reference_as_external_required():
    target = BestestValidationTargetInput(
        target_id="heating",
        quantity_name="Annual heating load",
        unit="kWh",
        calculated_value=None,
        reference_value=None,
        tolerance_abs=None,
        tolerance_rel=None,
        source_reference="external_reference_required",
    )
    result = evaluate_bestest_validation_case_c(
        BestestValidationCaseInput("VAL", "ISO 52017-1:2017 Clause 7.2", "BESTEST", None, (target,))
    )
    assert result.pass_fail == "external_reference_required"
    assert result.external_reference_required is True
    assert result.target_results[0].pass_fail == "external_reference_required"


def test_bestest_result_serialization_contains_targets():
    target = BestestValidationTargetInput(
        target_id="heating",
        quantity_name="Annual heating load",
        unit="kWh",
        calculated_value=None,
        reference_value=None,
        tolerance_abs=None,
        tolerance_rel=None,
        source_reference="external_reference_required",
    )
    result = evaluate_bestest_validation_case_c(
        BestestValidationCaseInput("VAL", "ISO 52017-1:2017 Clause 7.2", "BESTEST", None, (target,))
    )
    payload = bestest_validation_case_result_to_dict(result)
    assert payload["target_results"][0]["target_id"] == "heating"


def test_bestest_markdown_report_contains_external_status():
    target = BestestValidationTargetInput(
        target_id="heating",
        quantity_name="Annual heating load",
        unit="kWh",
        calculated_value=None,
        reference_value=None,
        tolerance_abs=None,
        tolerance_rel=None,
        source_reference="external_reference_required",
    )
    result = evaluate_bestest_validation_case_c(
        BestestValidationCaseInput("VAL", "ISO 52017-1:2017 Clause 7.2", "BESTEST", None, (target,))
    )
    md = bestest_validation_report_markdown_c("case", result)
    assert "external_reference_required" in md
    assert "BESTEST" in md


def test_bestest_case_from_dict_accepts_minimal_payload():
    payload = {
        "validation_case_id": "VAL",
        "standard_reference": "ISO 52017-1:2017 Clause 7.2",
        "external_suite": "BESTEST",
        "input_file": None,
        "targets": [],
    }
    case_input = bestest_validation_case_from_dict_c(payload)
    assert case_input.validation_case_id == "VAL"
    assert case_input.targets == ()


def test_bestest_duplicate_target_ids_are_rejected():
    target = BestestValidationTargetInput("T", "Load", "kWh", 1.0, 1.0, 0.1, None, "external")
    with pytest.raises(ValueError):
        evaluate_bestest_validation_case_c(
            BestestValidationCaseInput("VAL", "ISO 52017-1:2017 Clause 7.2", "BESTEST", None, (target, target))
        )
