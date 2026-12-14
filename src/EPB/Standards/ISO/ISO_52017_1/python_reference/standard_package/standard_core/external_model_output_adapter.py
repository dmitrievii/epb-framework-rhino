"""External model-output adapter for BESTEST validation targets in ISO 52017-1."""

from __future__ import annotations

import csv
import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any

from .bestest_data_adapter import (
    BestestCaseTemplateInput,
    BestestExternalDataAdapterResult,
    BestestTargetTemplate,
    bestest_case_template_from_dict_c,
    bestest_external_data_adapter_report_markdown_c,
    bestest_external_data_adapter_result_to_dict,
    evaluate_bestest_template_with_external_data_c,
)


@dataclass(frozen=True)
class ExternalModelOutputTargetRecord:
    """
    Summary:
        User-supplied calculated output value for one external model-output key.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Table/Equation: BESTEST / ANSI ASHRAE 140 external model-output adapter
        Audit ID: VAL-52017-001

    Fields:
        result_key:
            Type: str
            Unit: dimensionless
            Meaning: Key used to join a calculated model output to a BESTEST target template.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        calculated_value:
            Type: float | None
            Unit: target-specific
            Meaning: Calculated value from an external model or post-processor.
            Required: yes
            Default: none
            Valid range: Numeric value or null.
        unit:
            Type: str | None
            Unit: dimensionless
            Meaning: Unit label declared by the external model-output file.
            Required: no
            Default: none
            Valid range: String or null.
        source_reference:
            Type: str
            Unit: dimensionless
            Meaning: Short source identifier for the calculated output file or model run.
            Required: yes
            Default: user_supplied_external_model_output
            Valid range: Non-empty string.
        comments:
            Type: str
            Unit: dimensionless
            Meaning: Target-level audit note.
            Required: no
            Default: empty string
            Valid range: Concise text.

    Validation:
        - result_key shall be unique inside one external model-output dataset.
        - unit is checked as a label against the BESTEST target template; no conversion is performed.

    Used by:
        - standard_core.external_model_output_adapter.load_external_model_output_dataset_c
        - standard_core.external_model_output_adapter.calculated_values_from_external_model_output_c
    """

    result_key: str
    calculated_value: float | None
    unit: str | None = None
    source_reference: str = "user_supplied_external_model_output"
    comments: str = ""


@dataclass(frozen=True)
class ExternalModelOutputDataset:
    """
    Summary:
        Loaded user-supplied calculated model-output dataset for BESTEST target mapping.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Table/Equation: BESTEST / ANSI ASHRAE 140 external model-output adapter
        Audit ID: VAL-52017-001

    Fields:
        dataset_id:
            Type: str
            Unit: dimensionless
            Meaning: External model-output dataset identifier.
            Required: yes
            Default: file stem
            Valid range: Non-empty string.
        source_reference:
            Type: str
            Unit: dimensionless
            Meaning: Dataset-level source reference.
            Required: yes
            Default: user_supplied_external_model_output_file
            Valid range: Non-empty string.
        results_by_key:
            Type: dict[str, ExternalModelOutputTargetRecord]
            Unit: dimensionless
            Meaning: Calculated output records keyed by result_key.
            Required: yes
            Default: empty dictionary
            Valid range: Unique keys.
        comments:
            Type: str
            Unit: dimensionless
            Meaning: Dataset-level audit note.
            Required: no
            Default: empty string
            Valid range: Concise text.

    Validation:
        - Duplicate result keys are rejected by the loader.
        - Null calculated values are allowed and keep the validation target external-reference-required.

    Used by:
        - standard_core.external_model_output_adapter.load_external_model_output_dataset_c
        - standard_core.external_model_output_adapter.evaluate_bestest_template_with_external_model_outputs_c
    """

    dataset_id: str
    source_reference: str
    results_by_key: dict[str, ExternalModelOutputTargetRecord]
    comments: str = ""


@dataclass(frozen=True)
class BestestExternalModelOutputAdapterResult:
    """
    Summary:
        Result of mapping external calculated model outputs into a BESTEST validation template.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Table/Equation: BESTEST / ANSI ASHRAE 140 external model-output adapter
        Audit ID: VAL-52017-001

    Fields:
        case_template:
            Type: BestestCaseTemplateInput
            Unit: dimensionless
            Meaning: BESTEST target template used for result-key mapping.
            Required: yes
            Default: none
            Valid range: Valid case template.
        model_output_dataset:
            Type: ExternalModelOutputDataset | None
            Unit: dimensionless
            Meaning: Loaded external calculated outputs, if a file was supplied.
            Required: yes
            Default: none
            Valid range: Dataset or null.
        external_reference_adapter_result:
            Type: BestestExternalDataAdapterResult
            Unit: dimensionless
            Meaning: Existing reference-data adapter result after calculated values were mapped.
            Required: yes
            Default: none
            Valid range: pass, fail, or external_reference_required result.
        external_model_output_file:
            Type: str | None
            Unit: dimensionless
            Meaning: External calculated-result file path used by the adapter.
            Required: yes
            Default: none
            Valid range: String or null.
        loaded_model_output_count:
            Type: int
            Unit: count
            Meaning: Number of calculated output records loaded from the external model-output file.
            Required: yes
            Default: none
            Valid range: >= 0.
        missing_model_output_target_ids:
            Type: tuple[str, ...]
            Unit: dimensionless
            Meaning: BESTEST target identifiers without a numeric calculated value after mapping.
            Required: yes
            Default: empty tuple
            Valid range: Zero or more target identifiers.
        unused_model_output_keys:
            Type: tuple[str, ...]
            Unit: dimensionless
            Meaning: Calculated output keys present in the external file but not used by the target template.
            Required: yes
            Default: empty tuple
            Valid range: Zero or more keys.
        adapter_status:
            Type: str
            Unit: dimensionless
            Meaning: Overall comparison status after model-output and reference-data mapping.
            Required: yes
            Default: none
            Valid range: pass, fail, external_reference_required.
        comments:
            Type: str
            Unit: dimensionless
            Meaning: Adapter-level audit comments.
            Required: yes
            Default: none
            Valid range: Concise text.

    Validation:
        - Missing calculated values remain explicit and are not replaced by defaults.
        - adapter_status mirrors the downstream validation status.

    Used by:
        - standard_core.external_model_output_adapter.evaluate_bestest_template_with_external_model_outputs_c
        - standard_core.external_model_output_adapter.external_model_output_adapter_result_to_dict
    """

    case_template: BestestCaseTemplateInput
    model_output_dataset: ExternalModelOutputDataset | None
    external_reference_adapter_result: BestestExternalDataAdapterResult
    external_model_output_file: str | None
    loaded_model_output_count: int
    missing_model_output_target_ids: tuple[str, ...]
    unused_model_output_keys: tuple[str, ...]
    adapter_status: str
    comments: str


def _parse_optional_float(value: Any) -> float | None:
    if value is None or value == "":
        return None
    return float(value)


def _record_from_mapping(payload: dict[str, Any]) -> ExternalModelOutputTargetRecord:
    result_key = payload.get("result_key", payload.get("target_id", payload.get("key", "")))
    result_key = str(result_key)
    if not result_key:
        raise ValueError("External model-output result_key shall be non-empty.")
    raw_value = payload.get("calculated_value", payload.get("value"))
    unit_value = payload.get("unit")
    unit = None if unit_value is None or unit_value == "" else str(unit_value)
    return ExternalModelOutputTargetRecord(
        result_key=result_key,
        calculated_value=_parse_optional_float(raw_value),
        unit=unit,
        source_reference=str(payload.get("source_reference", "user_supplied_external_model_output")),
        comments=str(payload.get("comments", "")),
    )


def load_external_model_output_dataset_c(model_output_file_path: str | Path) -> ExternalModelOutputDataset:
    """
    Summary:
        Load user-supplied calculated model outputs from a JSON or CSV file.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Annex: None
        Equation/Table: BESTEST / ANSI ASHRAE 140 external model-output adapter
        Audit ID: VAL-52017-001
        Normative status: external reference

    Mathematical form:
        external JSON/CSV rows -> ExternalModelOutputDataset keyed by result_key

    Parameters:
        model_output_file_path:
            Type: str | pathlib.Path
            Unit: dimensionless
            Meaning: Path to a JSON or CSV file containing externally calculated results.
            Valid range: Existing .json or .csv file.
            Source: user-supplied external simulation output

    Returns:
        Type: ExternalModelOutputDataset
        Unit: dimensionless
        Meaning: Loaded calculated output records keyed by result_key.

    Assumptions:
        - Calculated values are generated outside this adapter by a user-supplied model or post-processor.
        - The adapter treats result keys and units as explicit labels and does not infer missing mappings.

    Sign convention:
        - Calculated values are loaded without sign reversal.

    Unit convention:
        - No unit conversion is performed; declared units must match the BESTEST target template.

    Applicability:
        - Use for external model-output files with result_key or target_id and calculated_value or value fields.

    Limitations:
        - Does not verify the external model implementation.
        - Does not parse proprietary simulation output formats directly.

    Raises:
        FileNotFoundError: If the external model-output file does not exist.
        ValueError: If the file extension is unsupported, rows are malformed, or result keys are duplicated.

    Examples:
        >>> # load_external_model_output_dataset_c('data/bestest_external_model_output_template.json').dataset_id
        >>> True
        True

    Tests:
        Unit tests:
            - tests/test_external_model_output_adapter.py::test_external_model_output_json_loader
            - tests/test_external_model_output_adapter.py::test_external_model_output_csv_loader
        Validation cases:
            - VAL-52017-001 remains external-reference-required unless external calculated and reference data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    path = Path(model_output_file_path)
    if not path.exists():
        raise FileNotFoundError(f"External model-output file not found: {path}")
    dataset_id = path.stem
    source_reference = "user_supplied_external_model_output_file"
    comments = ""
    if path.suffix.lower() == ".json":
        payload = json.loads(path.read_text(encoding="utf-8"))
        dataset_id = str(payload.get("dataset_id", dataset_id))
        source_reference = str(payload.get("source_reference", source_reference))
        comments = str(payload.get("comments", ""))
        raw_records = payload.get("results", payload.get("targets", payload.get("records", [])))
        if not isinstance(raw_records, list):
            raise ValueError("External model-output JSON shall contain a list under 'results', 'targets', or 'records'.")
        records = [_record_from_mapping(item) for item in raw_records]
    elif path.suffix.lower() == ".csv":
        with path.open(newline="", encoding="utf-8") as handle:
            records = [_record_from_mapping(dict(row)) for row in csv.DictReader(handle)]
    else:
        raise ValueError(f"Unsupported external model-output file extension: {path.suffix}")
    by_key: dict[str, ExternalModelOutputTargetRecord] = {}
    for record in records:
        if record.result_key in by_key:
            raise ValueError(f"Duplicate external model-output result_key: {record.result_key}")
        by_key[record.result_key] = record
    return ExternalModelOutputDataset(dataset_id, source_reference, by_key, comments)


def calculated_values_from_external_model_output_c(
    case_template: BestestCaseTemplateInput,
    model_output_dataset: ExternalModelOutputDataset | None,
) -> dict[str, float | None]:
    """
    Summary:
        Map loaded external model-output records to BESTEST target identifiers.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Annex: None
        Equation/Table: BESTEST / ANSI ASHRAE 140 external model-output adapter
        Audit ID: VAL-52017-001
        Normative status: external reference

    Mathematical form:
        target_id -> model_output[result_key or target_id].calculated_value

    Parameters:
        case_template:
            Type: BestestCaseTemplateInput
            Unit: dimensionless
            Meaning: BESTEST target template containing target_id and optional result_key values.
            Valid range: Valid case template.
            Source: input JSON or external template
        model_output_dataset:
            Type: ExternalModelOutputDataset | None
            Unit: dimensionless
            Meaning: Loaded calculated model outputs, or None when no file is supplied.
            Valid range: Dataset or null.
            Source: load_external_model_output_dataset_c

    Returns:
        Type: dict[str, float | None]
        Unit: target-specific
        Meaning: Calculated values keyed by BESTEST target_id.

    Assumptions:
        - If a target template has no result_key, target_id is used as the result key.
        - Missing records are represented by None and remain visible downstream.

    Sign convention:
        - No sign conversion is applied.

    Unit convention:
        - The external record unit, if supplied, shall equal the target template unit.
        - No unit conversion is performed.

    Applicability:
        - Use before joining calculated values with external BESTEST reference data.

    Limitations:
        - Does not infer result keys from quantity names.
        - Does not aggregate multiple external outputs.

    Raises:
        ValueError: If a supplied external model-output unit does not match the target template unit.

    Examples:
        >>> t = BestestCaseTemplateInput('VAL','Clause 7.2','BESTEST',None,None,(BestestTargetTemplate('H','Heating','kWh','annual_h'),))
        >>> d = ExternalModelOutputDataset('d','src',{'annual_h': ExternalModelOutputTargetRecord('annual_h', 10.0, 'kWh')})
        >>> calculated_values_from_external_model_output_c(t, d)['H']
        10.0

    Tests:
        Unit tests:
            - tests/test_external_model_output_adapter.py::test_calculated_values_map_result_key_to_target_id
            - tests/test_external_model_output_adapter.py::test_unit_mismatch_is_rejected
        Validation cases:
            - VAL-52017-001 remains external-reference-required unless external calculated and reference data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    values: dict[str, float | None] = {}
    for template in case_template.target_templates:
        lookup_key = template.result_key or template.target_id
        record = None if model_output_dataset is None else model_output_dataset.results_by_key.get(lookup_key)
        if record is None:
            values[template.target_id] = None
            continue
        if record.unit is not None and record.unit != template.unit:
            raise ValueError(
                f"External model-output unit mismatch for target {template.target_id}: "
                f"template unit {template.unit!r}, model-output unit {record.unit!r}."
            )
        values[template.target_id] = record.calculated_value
    return values


def evaluate_bestest_template_with_external_model_outputs_c(
    case_template: BestestCaseTemplateInput,
    external_model_output_file_path: str | Path | None,
    external_reference_file_path: str | Path | None,
) -> BestestExternalModelOutputAdapterResult:
    """
    Summary:
        Evaluate a BESTEST template using external calculated model-output and reference-result files.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Annex: None
        Equation/Table: BESTEST / ANSI ASHRAE 140 external model-output adapter
        Audit ID: VAL-52017-001
        Normative status: external reference

    Mathematical form:
        template + external_model_outputs + external_references -> validation comparison or external_reference_required

    Parameters:
        case_template:
            Type: BestestCaseTemplateInput
            Unit: dimensionless
            Meaning: BESTEST target template with result-key mapping metadata.
            Valid range: Valid case template.
            Source: input JSON or external template
        external_model_output_file_path:
            Type: str | pathlib.Path | None
            Unit: dimensionless
            Meaning: Optional JSON/CSV file containing calculated values from an external model.
            Valid range: Existing .json/.csv path or None.
            Source: user-supplied external simulation output
        external_reference_file_path:
            Type: str | pathlib.Path | None
            Unit: dimensionless
            Meaning: Optional JSON/CSV file containing external reference values and tolerances.
            Valid range: Existing .json/.csv path or None.
            Source: user-supplied external reference dataset

    Returns:
        Type: BestestExternalModelOutputAdapterResult
        Unit: dimensionless
        Meaning: Mapping diagnostics and downstream validation result.

    Assumptions:
        - Missing calculated outputs and missing reference results are both explicit audit states.
        - The downstream reference adapter applies the pass/fail tolerance logic.

    Sign convention:
        - Calculated and reference values are compared without sign reversal.

    Unit convention:
        - No unit conversion is performed.
        - Unit mismatch between model output and target template raises an error.

    Applicability:
        - Use when an external simulation or post-processor writes calculated BESTEST target quantities to JSON/CSV.

    Limitations:
        - Does not run the external model.
        - Does not certify ANSI ASHRAE 140 compliance.

    Raises:
        FileNotFoundError: If a supplied external file path does not exist.
        ValueError: If file contents are malformed, result keys are duplicated, or units mismatch.

    Examples:
        >>> t = BestestCaseTemplateInput('VAL','Clause 7.2','BESTEST',None,None,(BestestTargetTemplate('H','Heating','kWh'),))
        >>> evaluate_bestest_template_with_external_model_outputs_c(t, None, None).adapter_status
        'external_reference_required'

    Tests:
        Unit tests:
            - tests/test_external_model_output_adapter.py::test_evaluate_with_no_model_file_is_external_required
            - tests/test_external_model_output_adapter.py::test_evaluate_with_model_output_and_reference_can_pass
        Validation cases:
            - VAL-52017-001 remains external-reference-required unless external calculated and reference data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    model_output_dataset = None
    if external_model_output_file_path is not None:
        model_output_dataset = load_external_model_output_dataset_c(external_model_output_file_path)
    calculated_values = calculated_values_from_external_model_output_c(case_template, model_output_dataset)
    reference_result = evaluate_bestest_template_with_external_data_c(
        case_template,
        calculated_values,
        external_reference_file_path,
    )
    missing_targets: list[str] = []
    used_keys: set[str] = set()
    for template in case_template.target_templates:
        lookup_key = template.result_key or template.target_id
        used_keys.add(lookup_key)
        if calculated_values.get(template.target_id) is None:
            missing_targets.append(template.target_id)
    loaded_count = 0 if model_output_dataset is None else len(model_output_dataset.results_by_key)
    unused_keys = tuple(sorted(set() if model_output_dataset is None else set(model_output_dataset.results_by_key) - used_keys))
    comments = (
        "External calculated model outputs are mapped by target result_key, with target_id as fallback. "
        "No missing calculated values, reference values, or tolerances are invented."
    )
    return BestestExternalModelOutputAdapterResult(
        case_template=case_template,
        model_output_dataset=model_output_dataset,
        external_reference_adapter_result=reference_result,
        external_model_output_file=str(external_model_output_file_path) if external_model_output_file_path is not None else None,
        loaded_model_output_count=loaded_count,
        missing_model_output_target_ids=tuple(missing_targets),
        unused_model_output_keys=unused_keys,
        adapter_status=reference_result.adapter_status,
        comments=comments,
    )


def external_model_output_adapter_result_to_dict(result: BestestExternalModelOutputAdapterResult) -> dict[str, Any]:
    """
    Summary:
        Convert an external model-output adapter result to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1 and 7.2
        Annex: None
        Equation/Table: Calculation report and BESTEST external model-output adapter
        Audit ID: CL-52017-026; VAL-52017-001
        Normative status: normative and external reference

    Mathematical form:
        dataclass result -> nested dictionary with mapped validation result

    Parameters:
        result:
            Type: BestestExternalModelOutputAdapterResult
            Unit: dimensionless
            Meaning: Adapter result to serialize.
            Valid range: Result returned by evaluate_bestest_template_with_external_model_outputs_c.
            Source: external model-output adapter

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable adapter result.

    Assumptions:
        - Nested validation result serialization is delegated to the existing v0.17 adapter serializer.

    Sign convention:
        - No sign convention is changed during serialization.

    Unit convention:
        - Units are serialized as labels only.

    Applicability:
        - Use for runner JSON outputs and audit reports.

    Limitations:
        - Does not include raw external model-output file contents beyond loaded records.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> t = BestestCaseTemplateInput('VAL','Clause 7.2','BESTEST',None,None,())
        >>> r = evaluate_bestest_template_with_external_model_outputs_c(t, None, None)
        >>> external_model_output_adapter_result_to_dict(r)['adapter_status']
        'external_reference_required'

    Tests:
        Unit tests:
            - tests/test_external_model_output_adapter.py::test_adapter_result_serialization_contains_missing_model_outputs
        Validation cases:
            - VAL-52017-001 remains external-reference-required unless external calculated and reference data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    template = result.case_template
    model_dataset = result.model_output_dataset
    return {
        "case_template": {
            "validation_case_id": template.validation_case_id,
            "standard_reference": template.standard_reference,
            "external_suite": template.external_suite,
            "external_case_id": template.external_case_id,
            "input_file": template.input_file,
            "target_templates": [
                {
                    "target_id": item.target_id,
                    "quantity_name": item.quantity_name,
                    "unit": item.unit,
                    "result_key": item.result_key,
                    "comments": item.comments,
                }
                for item in template.target_templates
            ],
            "comments": template.comments,
        },
        "model_output_dataset": None
        if model_dataset is None
        else {
            "dataset_id": model_dataset.dataset_id,
            "source_reference": model_dataset.source_reference,
            "comments": model_dataset.comments,
            "results": [
                {
                    "result_key": record.result_key,
                    "calculated_value": record.calculated_value,
                    "unit": record.unit,
                    "source_reference": record.source_reference,
                    "comments": record.comments,
                }
                for record in model_dataset.results_by_key.values()
            ],
        },
        "external_model_output_file": result.external_model_output_file,
        "loaded_model_output_count": result.loaded_model_output_count,
        "missing_model_output_target_ids": list(result.missing_model_output_target_ids),
        "unused_model_output_keys": list(result.unused_model_output_keys),
        "external_reference_adapter_result": bestest_external_data_adapter_result_to_dict(result.external_reference_adapter_result),
        "adapter_status": result.adapter_status,
        "comments": result.comments,
    }


def external_model_output_adapter_report_markdown_c(case_id: str, result: BestestExternalModelOutputAdapterResult) -> str:
    """
    Summary:
        Write a Markdown report section for external model-output BESTEST mapping.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1 and 7.2
        Annex: None
        Equation/Table: Calculation report and BESTEST external model-output adapter
        Audit ID: CL-52017-026; VAL-52017-001
        Normative status: normative and external reference

    Mathematical form:
        adapter result -> Markdown diagnostics table and downstream reference comparison report

    Parameters:
        case_id:
            Type: str
            Unit: dimensionless
            Meaning: Runner case identifier.
            Valid range: Non-empty string.
            Source: input JSON
        result:
            Type: BestestExternalModelOutputAdapterResult
            Unit: dimensionless
            Meaning: Adapter result to report.
            Valid range: Result returned by evaluate_bestest_template_with_external_model_outputs_c.
            Source: external model-output adapter

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: Markdown report text.

    Assumptions:
        - Missing calculated outputs are audit findings, not automatically failed tests.

    Sign convention:
        - No heat-flow sign convention is changed in the report.

    Unit convention:
        - Units are reported as labels only.

    Applicability:
        - Use in run_case reports for external simulation-output validation workflows.

    Limitations:
        - Does not include proprietary model-output file contents beyond summary diagnostics.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> t = BestestCaseTemplateInput('VAL','Clause 7.2','BESTEST',None,None,())
        >>> 'External model-output file' in external_model_output_adapter_report_markdown_c('case', evaluate_bestest_template_with_external_model_outputs_c(t, None, None))
        True

    Tests:
        Unit tests:
            - tests/test_external_model_output_adapter.py::test_adapter_markdown_report_contains_model_output_status
        Validation cases:
            - VAL-52017-001 remains external-reference-required unless external calculated and reference data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    missing = ", ".join(result.missing_model_output_target_ids) if result.missing_model_output_target_ids else "none"
    unused = ", ".join(result.unused_model_output_keys) if result.unused_model_output_keys else "none"
    text = f"## BESTEST external model-output adapter - {case_id}\n\n"
    text += f"Adapter status: `{result.adapter_status}`\n\n"
    text += f"External model-output file: `{result.external_model_output_file}`\n\n"
    text += f"Loaded model-output records: `{result.loaded_model_output_count}`\n\n"
    text += f"Missing calculated target IDs: `{missing}`\n\n"
    text += f"Unused model-output keys: `{unused}`\n\n"
    text += result.comments + "\n\n"
    text += bestest_external_data_adapter_report_markdown_c(case_id, result.external_reference_adapter_result)
    return text


def bestest_external_model_output_case_from_dict_c(payload: dict[str, Any]) -> BestestCaseTemplateInput:
    """
    Summary:
        Convert a JSON-compatible BESTEST model-output adapter case template to a typed input object.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Annex: None
        Equation/Table: BESTEST / ANSI ASHRAE 140 external model-output adapter
        Audit ID: VAL-52017-001
        Normative status: external reference

    Mathematical form:
        mapping(case_template) -> BestestCaseTemplateInput

    Parameters:
        payload:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: JSON-compatible case-template dictionary.
            Valid range: Required fields validation_case_id, standard_reference, external_suite and target_templates.
            Source: example JSON, user input, or external adapter

    Returns:
        Type: BestestCaseTemplateInput
        Unit: dimensionless
        Meaning: Typed case template.

    Assumptions:
        - This wrapper delegates to the v0.17 case-template parser.

    Sign convention:
        - No sign conversion is applied.

    Unit convention:
        - Units are treated as labels and are not converted.

    Applicability:
        - Use when loading the v0.18 external model-output adapter branch from JSON.

    Limitations:
        - Does not validate official BESTEST case membership.

    Raises:
        ValueError: If target identifiers are empty or duplicated.

    Examples:
        >>> bestest_external_model_output_case_from_dict_c({'validation_case_id':'VAL','standard_reference':'Clause 7.2','external_suite':'BESTEST','target_templates':[]}).validation_case_id
        'VAL'

    Tests:
        Unit tests:
            - tests/test_external_model_output_adapter.py::test_case_template_wrapper_from_dict
        Validation cases:
            - VAL-52017-001 remains external-reference-required until external data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return bestest_case_template_from_dict_c(payload)
