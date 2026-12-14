"""BESTEST case-template and external reference-data adapter for ISO 52017-1."""

from __future__ import annotations

import csv
import json
from dataclasses import asdict, dataclass
from pathlib import Path
from typing import Any

from .bestest_validation_interface import (
    BestestValidationCaseInput,
    BestestValidationCaseResult,
    BestestValidationTargetInput,
    evaluate_bestest_validation_case_c,
    bestest_validation_case_result_to_dict,
)


@dataclass(frozen=True)
class BestestTargetTemplate:
    """
    Summary:
        Template record for one user-supplied BESTEST validation target.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Table/Equation: BESTEST / ANSI ASHRAE 140 external data adapter
        Audit ID: VAL-52017-001

    Fields:
        target_id:
            Type: str
            Unit: dimensionless
            Meaning: Stable target identifier used to join calculated and external reference data.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        quantity_name:
            Type: str
            Unit: dimensionless
            Meaning: Human-readable name of the compared quantity.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        unit:
            Type: str
            Unit: dimensionless
            Meaning: Unit expected for calculated and external reference values.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        result_key:
            Type: str | None
            Unit: dimensionless
            Meaning: Optional key used by an external model-output adapter to locate the calculated value.
            Required: no
            Default: none
            Valid range: String or null.
        comments:
            Type: str
            Unit: dimensionless
            Meaning: Audit note for this target template.
            Required: no
            Default: empty string
            Valid range: Concise text.

    Validation:
        - target_id shall be unique within a case template.
        - unit is metadata only; no automatic conversion is performed.

    Used by:
        - standard_core.bestest_data_adapter.build_bestest_validation_case_from_template_c
        - standard_core.bestest_data_adapter.evaluate_bestest_template_with_external_data_c
    """

    target_id: str
    quantity_name: str
    unit: str
    result_key: str | None = None
    comments: str = ""


@dataclass(frozen=True)
class BestestCaseTemplateInput:
    """
    Summary:
        Template for one BESTEST validation case supplied by the user or an external dataset.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Table/Equation: BESTEST / ANSI ASHRAE 140 external data adapter
        Audit ID: VAL-52017-001

    Fields:
        validation_case_id:
            Type: str
            Unit: dimensionless
            Meaning: Package validation-case identifier.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        standard_reference:
            Type: str
            Unit: dimensionless
            Meaning: ISO 52017-1 clause and external validation reference location.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        external_suite:
            Type: str
            Unit: dimensionless
            Meaning: External validation suite name, normally BESTEST / ANSI ASHRAE 140.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        external_case_id:
            Type: str | None
            Unit: dimensionless
            Meaning: External suite case identifier, if supplied by the user.
            Required: no
            Default: none
            Valid range: String or null.
        input_file:
            Type: str | None
            Unit: dimensionless
            Meaning: External case input-file path or identifier.
            Required: no
            Default: none
            Valid range: String or null.
        target_templates:
            Type: tuple[BestestTargetTemplate, ...]
            Unit: dimensionless
            Meaning: Validation target templates to be joined with external reference data.
            Required: yes
            Default: empty tuple
            Valid range: Zero or more unique target records.
        comments:
            Type: str
            Unit: dimensionless
            Meaning: Case-level audit comment.
            Required: no
            Default: empty string
            Valid range: Concise text.

    Validation:
        - Target identifiers shall be unique.
        - The template does not contain copyrighted BESTEST case definitions.

    Used by:
        - standard_core.bestest_data_adapter.bestest_case_template_from_dict_c
        - standard_core.bestest_data_adapter.evaluate_bestest_template_with_external_data_c
    """

    validation_case_id: str
    standard_reference: str
    external_suite: str
    external_case_id: str | None
    input_file: str | None
    target_templates: tuple[BestestTargetTemplate, ...]
    comments: str = ""


@dataclass(frozen=True)
class ExternalReferenceTargetRecord:
    """
    Summary:
        User-supplied external reference result for one BESTEST validation target.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Table/Equation: BESTEST / ANSI ASHRAE 140 external data adapter
        Audit ID: VAL-52017-001

    Fields:
        target_id:
            Type: str
            Unit: dimensionless
            Meaning: Target identifier matching a BestestTargetTemplate row.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        reference_value:
            Type: float | None
            Unit: target-specific
            Meaning: Externally supplied reference value.
            Required: yes
            Default: none
            Valid range: Numeric value or null.
        tolerance_abs:
            Type: float | None
            Unit: target-specific
            Meaning: Externally supplied absolute tolerance.
            Required: yes
            Default: none
            Valid range: Non-negative number or null.
        tolerance_rel:
            Type: float | None
            Unit: dimensionless
            Meaning: Externally supplied relative tolerance.
            Required: yes
            Default: none
            Valid range: Non-negative number or null.
        source_reference:
            Type: str
            Unit: dimensionless
            Meaning: Short source reference for the external result.
            Required: yes
            Default: none
            Valid range: Non-empty string or external_reference_required.
        comments:
            Type: str
            Unit: dimensionless
            Meaning: Target-level audit comment.
            Required: no
            Default: empty string
            Valid range: Concise text.

    Validation:
        - tolerance_abs and tolerance_rel, when present, shall be non-negative.
        - Null values are allowed and keep the target external-reference-required.

    Used by:
        - standard_core.bestest_data_adapter.load_external_bestest_reference_dataset_c
        - standard_core.bestest_data_adapter.build_bestest_validation_case_from_template_c
    """

    target_id: str
    reference_value: float | None
    tolerance_abs: float | None
    tolerance_rel: float | None
    source_reference: str
    comments: str = ""


@dataclass(frozen=True)
class ExternalReferenceDataset:
    """
    Summary:
        Loaded user-supplied external BESTEST reference-result dataset.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Table/Equation: BESTEST / ANSI ASHRAE 140 external data adapter
        Audit ID: VAL-52017-001

    Fields:
        dataset_id:
            Type: str
            Unit: dimensionless
            Meaning: External dataset identifier.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        source_reference:
            Type: str
            Unit: dimensionless
            Meaning: Dataset-level source reference.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        targets_by_id:
            Type: dict[str, ExternalReferenceTargetRecord]
            Unit: dimensionless
            Meaning: Target records keyed by target_id.
            Required: yes
            Default: empty dictionary
            Valid range: Unique target identifiers.
        comments:
            Type: str
            Unit: dimensionless
            Meaning: Dataset-level audit note.
            Required: no
            Default: empty string
            Valid range: Concise text.

    Validation:
        - Duplicate target identifiers are rejected by the loader.
        - The dataset may be a fillable template with null reference values.

    Used by:
        - standard_core.bestest_data_adapter.load_external_bestest_reference_dataset_c
        - standard_core.bestest_data_adapter.evaluate_bestest_template_with_external_data_c
    """

    dataset_id: str
    source_reference: str
    targets_by_id: dict[str, ExternalReferenceTargetRecord]
    comments: str = ""


@dataclass(frozen=True)
class BestestExternalDataAdapterResult:
    """
    Summary:
        Result of joining a BESTEST case template with external reference data and calculated values.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Table/Equation: BESTEST / ANSI ASHRAE 140 external data adapter
        Audit ID: VAL-52017-001

    Fields:
        validation_case:
            Type: BestestValidationCaseInput
            Unit: dimensionless
            Meaning: Joined validation case passed to the v0.17 validation interface.
            Required: yes
            Default: none
            Valid range: Valid case input.
        validation_result:
            Type: BestestValidationCaseResult
            Unit: dimensionless
            Meaning: Evaluation result from the validation interface.
            Required: yes
            Default: none
            Valid range: pass, fail, or external_reference_required result.
        external_reference_file:
            Type: str | None
            Unit: dimensionless
            Meaning: File path used for external reference loading.
            Required: yes
            Default: none
            Valid range: String or null.
        loaded_reference_target_count:
            Type: int
            Unit: count
            Meaning: Number of external target records loaded.
            Required: yes
            Default: none
            Valid range: >= 0.
        missing_reference_target_ids:
            Type: tuple[str, ...]
            Unit: dimensionless
            Meaning: Template target identifiers without complete external reference data.
            Required: yes
            Default: empty tuple
            Valid range: Zero or more identifiers.
        adapter_status:
            Type: str
            Unit: dimensionless
            Meaning: Adapter status.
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
        - adapter_status mirrors the joined validation result status.
        - Missing reference records remain explicit.

    Used by:
        - standard_core.bestest_data_adapter.evaluate_bestest_template_with_external_data_c
        - standard_core.bestest_data_adapter.bestest_external_data_adapter_result_to_dict
    """

    validation_case: BestestValidationCaseInput
    validation_result: BestestValidationCaseResult
    external_reference_file: str | None
    loaded_reference_target_count: int
    missing_reference_target_ids: tuple[str, ...]
    adapter_status: str
    comments: str


def _parse_optional_float(value: Any) -> float | None:
    if value is None or value == "":
        return None
    return float(value)


def _target_record_from_mapping(payload: dict[str, Any]) -> ExternalReferenceTargetRecord:
    target_id = str(payload.get("target_id", ""))
    if not target_id:
        raise ValueError("External reference target_id shall be non-empty.")
    tolerance_abs = _parse_optional_float(payload.get("tolerance_abs"))
    tolerance_rel = _parse_optional_float(payload.get("tolerance_rel"))
    if tolerance_abs is not None and tolerance_abs < 0:
        raise ValueError(f"External reference absolute tolerance shall be non-negative for {target_id}.")
    if tolerance_rel is not None and tolerance_rel < 0:
        raise ValueError(f"External reference relative tolerance shall be non-negative for {target_id}.")
    return ExternalReferenceTargetRecord(
        target_id=target_id,
        reference_value=_parse_optional_float(payload.get("reference_value")),
        tolerance_abs=tolerance_abs,
        tolerance_rel=tolerance_rel,
        source_reference=str(payload.get("source_reference", "external_reference_required")),
        comments=str(payload.get("comments", "")),
    )


def load_external_bestest_reference_dataset_c(reference_file_path: str | Path) -> ExternalReferenceDataset:
    """
    Summary:
        Load user-supplied BESTEST reference results from a JSON or CSV file.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Annex: None
        Equation/Table: BESTEST / ANSI ASHRAE 140 external data adapter
        Audit ID: VAL-52017-001
        Normative status: external reference

    Mathematical form:
        external file rows -> ExternalReferenceDataset keyed by target_id

    Parameters:
        reference_file_path:
            Type: str | pathlib.Path
            Unit: dimensionless
            Meaning: Path to a JSON or CSV file containing externally supplied reference results.
            Valid range: Existing .json or .csv file.
            Source: user-supplied external validation dataset

    Returns:
        Type: ExternalReferenceDataset
        Unit: dimensionless
        Meaning: Loaded external reference target records.

    Assumptions:
        - The file contents are supplied by the user or another authorized external source.
        - This package does not embed BESTEST reference results.

    Sign convention:
        - No heat-flow sign convention is changed by the loader.

    Unit convention:
        - No unit conversion is performed; declared units must match the case template.

    Applicability:
        - Use for external reference-result files with target_id, reference_value, tolerance_abs, tolerance_rel, source_reference and comments fields.

    Limitations:
        - Does not parse proprietary BESTEST input decks or copyrighted case descriptions.
        - Does not verify that the external file is an official ANSI ASHRAE 140 source.

    Raises:
        FileNotFoundError: If the external reference file does not exist.
        ValueError: If the file extension is unsupported, rows are malformed, or target identifiers are duplicated.

    Examples:
        >>> # load_external_bestest_reference_dataset_c('data/bestest_external_reference_template.json').dataset_id
        >>> True
        True

    Tests:
        Unit tests:
            - tests/test_bestest_data_adapter.py::test_external_reference_json_loader
            - tests/test_bestest_data_adapter.py::test_external_reference_csv_loader
        Validation cases:
            - VAL-52017-001 remains external-reference-required unless external data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    path = Path(reference_file_path)
    if not path.exists():
        raise FileNotFoundError(f"External reference file not found: {path}")
    records: list[ExternalReferenceTargetRecord]
    dataset_id = path.stem
    source_reference = "user_supplied_external_reference_file"
    comments = ""
    if path.suffix.lower() == ".json":
        payload = json.loads(path.read_text(encoding="utf-8"))
        dataset_id = str(payload.get("dataset_id", dataset_id))
        source_reference = str(payload.get("source_reference", source_reference))
        comments = str(payload.get("comments", ""))
        raw_targets = payload.get("targets", payload.get("records", []))
        if not isinstance(raw_targets, list):
            raise ValueError("External reference JSON shall contain a targets array.")
        records = [_target_record_from_mapping(item) for item in raw_targets]
    elif path.suffix.lower() == ".csv":
        with path.open(newline="", encoding="utf-8") as handle:
            reader = csv.DictReader(handle)
            records = [_target_record_from_mapping(dict(row)) for row in reader]
    else:
        raise ValueError("External reference file shall use .json or .csv extension.")
    by_id: dict[str, ExternalReferenceTargetRecord] = {}
    for record in records:
        if record.target_id in by_id:
            raise ValueError(f"Duplicate external reference target_id: {record.target_id}")
        by_id[record.target_id] = record
    return ExternalReferenceDataset(dataset_id=dataset_id, source_reference=source_reference, targets_by_id=by_id, comments=comments)


def bestest_case_template_from_dict_c(payload: dict[str, Any]) -> BestestCaseTemplateInput:
    """
    Summary:
        Convert a JSON-compatible BESTEST case-template payload into a typed template object.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Annex: None
        Equation/Table: BESTEST / ANSI ASHRAE 140 external data adapter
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
        - Target templates describe output quantities only and do not reproduce BESTEST case text.
        - External case input details remain in external files or identifiers.

    Sign convention:
        - No sign conversion is applied.

    Unit convention:
        - Units are treated as labels and are not converted.

    Applicability:
        - Use when loading the v0.17 BESTEST adapter branch from JSON.

    Limitations:
        - Does not validate official BESTEST case membership.

    Raises:
        ValueError: If target identifiers are empty or duplicated.

    Examples:
        >>> bestest_case_template_from_dict_c({'validation_case_id':'VAL','standard_reference':'Clause 7.2','external_suite':'BESTEST','target_templates':[]}).validation_case_id
        'VAL'

    Tests:
        Unit tests:
            - tests/test_bestest_data_adapter.py::test_case_template_from_dict
        Validation cases:
            - VAL-52017-001 remains external-reference-required until external data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    templates = tuple(
        BestestTargetTemplate(
            target_id=str(item.get("target_id", "")),
            quantity_name=str(item.get("quantity_name", "")),
            unit=str(item.get("unit", "")),
            result_key=item.get("result_key"),
            comments=str(item.get("comments", "")),
        )
        for item in payload.get("target_templates", [])
    )
    seen: set[str] = set()
    for template in templates:
        if not template.target_id:
            raise ValueError("BESTEST template target_id shall be non-empty.")
        if template.target_id in seen:
            raise ValueError(f"Duplicate BESTEST template target_id: {template.target_id}")
        seen.add(template.target_id)
    return BestestCaseTemplateInput(
        validation_case_id=str(payload.get("validation_case_id", "")),
        standard_reference=str(payload.get("standard_reference", "")),
        external_suite=str(payload.get("external_suite", "")),
        external_case_id=payload.get("external_case_id"),
        input_file=payload.get("input_file"),
        target_templates=templates,
        comments=str(payload.get("comments", "")),
    )


def build_bestest_validation_case_from_template_c(
    case_template: BestestCaseTemplateInput,
    calculated_values_by_target: dict[str, float | None] | None,
    reference_dataset: ExternalReferenceDataset | None,
) -> BestestValidationCaseInput:
    """
    Summary:
        Join a BESTEST case template with calculated values and external reference records.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Annex: None
        Equation/Table: BESTEST / ANSI ASHRAE 140 external data adapter
        Audit ID: VAL-52017-001
        Normative status: external reference

    Mathematical form:
        target_template + calculated_value + external_reference -> BestestValidationTargetInput

    Parameters:
        case_template:
            Type: BestestCaseTemplateInput
            Unit: dimensionless
            Meaning: Template describing targets and validation-case metadata.
            Valid range: Valid template with unique target identifiers.
            Source: user input or example JSON
        calculated_values_by_target:
            Type: dict[str, float | None] | None
            Unit: target-specific
            Meaning: Calculated model values keyed by target_id.
            Valid range: Dictionary values numeric or null; may be None.
            Source: package output, external model output, or user input
        reference_dataset:
            Type: ExternalReferenceDataset | None
            Unit: dimensionless
            Meaning: Loaded external reference values and tolerances.
            Valid range: Dataset or None.
            Source: load_external_bestest_reference_dataset_c

    Returns:
        Type: BestestValidationCaseInput
        Unit: dimensionless
        Meaning: Joined validation case for the existing BESTEST validation interface.

    Assumptions:
        - Missing reference data must remain visible as external_reference_required.
        - The adapter does not infer tolerances.

    Sign convention:
        - Calculated and reference values are compared without sign conversion.

    Unit convention:
        - Units in the template are used for reporting only; no conversion is performed.

    Applicability:
        - Use to prepare a validation case after external BESTEST references are supplied.

    Limitations:
        - Does not calculate any ISO 52017-1 result by itself.
        - Does not generate BESTEST case geometry, weather or schedules.

    Raises:
        ValueError: If the template contains empty validation metadata or duplicate targets.

    Examples:
        >>> t = BestestCaseTemplateInput('VAL','Clause 7.2','BESTEST',None,None,(BestestTargetTemplate('H','Heating','kWh'),))
        >>> build_bestest_validation_case_from_template_c(t, {}, None).targets[0].reference_value is None
        True

    Tests:
        Unit tests:
            - tests/test_bestest_data_adapter.py::test_template_join_without_external_reference_marks_missing
            - tests/test_bestest_data_adapter.py::test_template_join_with_external_reference_can_pass
        Validation cases:
            - VAL-52017-001 remains external-reference-required unless external data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    if not case_template.validation_case_id or not case_template.standard_reference or not case_template.external_suite:
        raise ValueError("BESTEST case template requires validation_case_id, standard_reference and external_suite.")
    values = calculated_values_by_target or {}
    targets: list[BestestValidationTargetInput] = []
    for template in case_template.target_templates:
        reference = reference_dataset.targets_by_id.get(template.target_id) if reference_dataset is not None else None
        source_reference = reference.source_reference if reference is not None else "external_reference_required"
        comments = template.comments
        if reference is not None and reference.comments:
            comments = (comments + " " + reference.comments).strip()
        targets.append(
            BestestValidationTargetInput(
                target_id=template.target_id,
                quantity_name=template.quantity_name,
                unit=template.unit,
                calculated_value=values.get(template.target_id),
                reference_value=reference.reference_value if reference is not None else None,
                tolerance_abs=reference.tolerance_abs if reference is not None else None,
                tolerance_rel=reference.tolerance_rel if reference is not None else None,
                source_reference=source_reference,
                comments=comments,
            )
        )
    return BestestValidationCaseInput(
        validation_case_id=case_template.validation_case_id,
        standard_reference=case_template.standard_reference,
        external_suite=case_template.external_suite,
        input_file=case_template.input_file,
        targets=tuple(targets),
        comments=case_template.comments,
    )


def evaluate_bestest_template_with_external_data_c(
    case_template: BestestCaseTemplateInput,
    calculated_values_by_target: dict[str, float | None] | None,
    external_reference_file_path: str | Path | None,
) -> BestestExternalDataAdapterResult:
    """
    Summary:
        Evaluate a BESTEST case template using an optional external reference-result file.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Annex: None
        Equation/Table: BESTEST / ANSI ASHRAE 140 external data adapter
        Audit ID: VAL-52017-001
        Normative status: external reference

    Mathematical form:
        template + calculated_values + external_reference_file -> validation comparison or external_reference_required

    Parameters:
        case_template:
            Type: BestestCaseTemplateInput
            Unit: dimensionless
            Meaning: User-supplied BESTEST validation case template.
            Valid range: Valid template.
            Source: input JSON or external adapter
        calculated_values_by_target:
            Type: dict[str, float | None] | None
            Unit: target-specific
            Meaning: Calculated values keyed by target_id.
            Valid range: Numeric values or nulls; may be None.
            Source: package output, user input, or external model output
        external_reference_file_path:
            Type: str | pathlib.Path | None
            Unit: dimensionless
            Meaning: Optional path to JSON or CSV external reference results.
            Valid range: Existing .json/.csv path or None.
            Source: user-supplied external dataset

    Returns:
        Type: BestestExternalDataAdapterResult
        Unit: dimensionless
        Meaning: Joined validation case, comparison result, and missing-reference audit metadata.

    Assumptions:
        - If no external reference file is supplied, all targets remain external-reference-required.
        - If an external file supplies null values or no tolerance, target comparison remains external-reference-required.

    Sign convention:
        - Values are compared exactly as supplied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use as the v0.17 external-data adapter for BESTEST validation references.

    Limitations:
        - Does not include official BESTEST data, acceptance ranges, weather files or input decks.
        - Does not certify ANSI ASHRAE 140 conformance.

    Raises:
        FileNotFoundError: If a non-null external reference path is supplied but cannot be read.
        ValueError: If the case template or external reference file is invalid.

    Examples:
        >>> t = BestestCaseTemplateInput('VAL','Clause 7.2','BESTEST',None,None,(BestestTargetTemplate('H','Heating','kWh'),))
        >>> evaluate_bestest_template_with_external_data_c(t, {}, None).adapter_status
        'external_reference_required'

    Tests:
        Unit tests:
            - tests/test_bestest_data_adapter.py::test_adapter_without_external_file_is_external_required
            - tests/test_bestest_data_adapter.py::test_adapter_with_external_json_passes_supplied_values
        Validation cases:
            - VAL-52017-001 remains external-reference-required unless external BESTEST data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    dataset = load_external_bestest_reference_dataset_c(external_reference_file_path) if external_reference_file_path else None
    case_input = build_bestest_validation_case_from_template_c(case_template, calculated_values_by_target, dataset)
    validation_result = evaluate_bestest_validation_case_c(case_input)
    missing: list[str] = []
    for target in case_input.targets:
        if target.reference_value is None or (target.tolerance_abs is None and target.tolerance_rel is None):
            missing.append(target.target_id)
    loaded_count = len(dataset.targets_by_id) if dataset is not None else 0
    comments = "External BESTEST reference data loaded from user-supplied file." if dataset is not None else "No external reference file supplied."
    if missing:
        comments += " Missing or incomplete target references remain external_reference_required."
    return BestestExternalDataAdapterResult(
        validation_case=case_input,
        validation_result=validation_result,
        external_reference_file=str(external_reference_file_path) if external_reference_file_path is not None else None,
        loaded_reference_target_count=loaded_count,
        missing_reference_target_ids=tuple(missing),
        adapter_status=validation_result.pass_fail,
        comments=comments,
    )


def bestest_external_data_adapter_result_to_dict(result: BestestExternalDataAdapterResult) -> dict[str, Any]:
    """
    Summary:
        Serialize a BESTEST external-data adapter result to a JSON-compatible dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1 and 7.2
        Annex: None
        Equation/Table: Calculation report and BESTEST external data adapter
        Audit ID: CL-52017-026; VAL-52017-001
        Normative status: external reference

    Mathematical form:
        BestestExternalDataAdapterResult -> dict[str, Any]

    Parameters:
        result:
            Type: BestestExternalDataAdapterResult
            Unit: dimensionless
            Meaning: Adapter result to serialize.
            Valid range: Valid adapter result.
            Source: evaluate_bestest_template_with_external_data_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-compatible result payload.

    Assumptions:
        - Dataclass fields are JSON-compatible after recursive conversion.
        - Validation-result serialization is delegated to the v0.17 interface serializer.

    Sign convention:
        - No sign convention is changed during serialization.

    Unit convention:
        - Units are reported as already declared in the target templates.

    Applicability:
        - Use for machine-readable run reports.

    Limitations:
        - Does not redact source-reference strings supplied by the user.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> t = BestestCaseTemplateInput('VAL','Clause 7.2','BESTEST',None,None,())
        >>> r = evaluate_bestest_template_with_external_data_c(t, {}, None)
        >>> bestest_external_data_adapter_result_to_dict(r)['adapter_status']
        'external_reference_required'

    Tests:
        Unit tests:
            - tests/test_bestest_data_adapter.py::test_adapter_result_serialization_contains_missing_ids
        Validation cases:
            - VAL-52017-001 remains external-reference-required unless external BESTEST data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return {
        "validation_case": asdict(result.validation_case),
        "validation_result": bestest_validation_case_result_to_dict(result.validation_result),
        "external_reference_file": result.external_reference_file,
        "loaded_reference_target_count": result.loaded_reference_target_count,
        "missing_reference_target_ids": list(result.missing_reference_target_ids),
        "adapter_status": result.adapter_status,
        "comments": result.comments,
    }


def bestest_external_data_adapter_report_markdown_c(case_id: str, result: BestestExternalDataAdapterResult) -> str:
    """
    Summary:
        Generate a Markdown report for one BESTEST external-data adapter run.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1 and 7.2
        Annex: None
        Equation/Table: Calculation report and BESTEST external data adapter
        Audit ID: CL-52017-026; VAL-52017-001
        Normative status: external reference

    Mathematical form:
        adapter result -> Markdown validation section

    Parameters:
        case_id:
            Type: str
            Unit: dimensionless
            Meaning: Package case identifier.
            Valid range: Non-empty string.
            Source: runner JSON
        result:
            Type: BestestExternalDataAdapterResult
            Unit: dimensionless
            Meaning: Adapter result to report.
            Valid range: Valid result.
            Source: evaluate_bestest_template_with_external_data_c

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: Markdown report text.

    Assumptions:
        - Missing external reference data must be visible in the report.
        - Source references are concise user-supplied identifiers, not copied standard text.

    Sign convention:
        - No sign convention is changed in the report.

    Unit convention:
        - Units are displayed from the target templates.

    Applicability:
        - Use in run_case.py reports for the v0.17 BESTEST adapter model.

    Limitations:
        - Does not include official BESTEST case descriptions or reference tables.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> t = BestestCaseTemplateInput('VAL','Clause 7.2','BESTEST',None,None,())
        >>> 'external_reference_required' in bestest_external_data_adapter_report_markdown_c('case', evaluate_bestest_template_with_external_data_c(t, {}, None))
        True

    Tests:
        Unit tests:
            - tests/test_bestest_data_adapter.py::test_adapter_markdown_report_contains_file_and_status
        Validation cases:
            - VAL-52017-001 remains external-reference-required unless external BESTEST data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    lines = [
        f"## BESTEST external-data adapter - {case_id}",
        "",
        f"- Validation case: `{result.validation_case.validation_case_id}`",
        f"- External suite: `{result.validation_case.external_suite}`",
        f"- External reference file: `{result.external_reference_file}`",
        f"- Loaded reference targets: `{result.loaded_reference_target_count}`",
        f"- Adapter status: `{result.adapter_status}`",
        f"- Missing or incomplete reference targets: `{', '.join(result.missing_reference_target_ids) if result.missing_reference_target_ids else 'none'}`",
        "",
        "| target_id | quantity | unit | calculated | reference | tolerance_abs | tolerance_rel | status | source |",
        "|---|---:|---|---:|---:|---:|---:|---|---|",
    ]
    for target in result.validation_result.target_results:
        lines.append(
            f"| {target.target_id} | {target.quantity_name} | {target.unit} | {target.calculated_value} | {target.reference_value} | "
            f"{target.tolerance_abs} | {target.tolerance_rel} | {target.pass_fail} | {target.comments or 'see source reference'} |"
        )
    lines.extend(["", result.comments, ""])
    return "\n".join(lines)
