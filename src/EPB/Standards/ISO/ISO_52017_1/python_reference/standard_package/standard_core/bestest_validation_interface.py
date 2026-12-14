"""BESTEST / ANSI ASHRAE 140 external-reference validation interface for ISO 52017-1."""

from __future__ import annotations

from dataclasses import asdict, dataclass
from typing import Any


@dataclass(frozen=True)
class BestestValidationTargetInput:
    """
    Summary:
        Input record for one BESTEST validation target quantity.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Table/Equation: BESTEST / ANSI ASHRAE 140 validation-reference interface
        Audit ID: VAL-52017-001

    Fields:
        target_id:
            Type: str
            Unit: dimensionless
            Meaning: Unique target identifier inside one validation case.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        quantity_name:
            Type: str
            Unit: dimensionless
            Meaning: Name of the compared output quantity.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        unit:
            Type: str
            Unit: dimensionless
            Meaning: Unit of calculated and reference values.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        calculated_value:
            Type: float | None
            Unit: target-specific
            Meaning: Value calculated by the package or by an external model adapter.
            Required: yes
            Default: none
            Valid range: Numeric value or null when not calculated.
        reference_value:
            Type: float | None
            Unit: target-specific
            Meaning: Externally supplied BESTEST reference value.
            Required: yes
            Default: none
            Valid range: Numeric value or null when no reference is supplied.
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
            Meaning: Short reference to the external BESTEST case/result source.
            Required: yes
            Default: none
            Valid range: Non-empty string or documented placeholder.
        comments:
            Type: str
            Unit: dimensionless
            Meaning: Audit comment for the target.
            Required: no
            Default: empty string
            Valid range: Any concise text.

    Validation:
        - At least one of tolerance_abs or tolerance_rel is required for pass/fail comparison.
        - Null reference values force external_reference_required status.
        - No reference values are invented by this interface.

    Used by:
        - standard_core.bestest_validation_interface.evaluate_bestest_validation_case_c
        - standard_core.runner_support.run_case_file
    """

    target_id: str
    quantity_name: str
    unit: str
    calculated_value: float | None
    reference_value: float | None
    tolerance_abs: float | None
    tolerance_rel: float | None
    source_reference: str
    comments: str = ""


@dataclass(frozen=True)
class BestestValidationCaseInput:
    """
    Summary:
        Input data structure for one external-reference BESTEST validation case.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Table/Equation: BESTEST / ANSI ASHRAE 140 validation-reference interface
        Audit ID: VAL-52017-001

    Fields:
        validation_case_id:
            Type: str
            Unit: dimensionless
            Meaning: Validation case identifier used in reports.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        standard_reference:
            Type: str
            Unit: dimensionless
            Meaning: ISO 52017-1 and external validation reference location.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        external_suite:
            Type: str
            Unit: dimensionless
            Meaning: External validation suite name.
            Required: yes
            Default: none
            Valid range: BESTEST / ANSI ASHRAE 140 or another explicitly named external source.
        input_file:
            Type: str | None
            Unit: dimensionless
            Meaning: Path or identifier of the external validation input file.
            Required: yes
            Default: none
            Valid range: String or null when not supplied.
        targets:
            Type: tuple[BestestValidationTargetInput, ...]
            Unit: dimensionless
            Meaning: Target quantities to compare or classify.
            Required: yes
            Default: empty tuple
            Valid range: Zero or more target records.
        comments:
            Type: str
            Unit: dimensionless
            Meaning: Audit note for the case.
            Required: no
            Default: empty string
            Valid range: Any concise text.

    Validation:
        - Empty targets classify the case as external_reference_required.
        - Each target with missing reference or tolerance remains external-reference-required.
        - This structure stores traceability metadata but not copyrighted BESTEST case text.

    Used by:
        - standard_core.bestest_validation_interface.evaluate_bestest_validation_case_c
        - standard_core.runner_support.run_case_file
    """

    validation_case_id: str
    standard_reference: str
    external_suite: str
    input_file: str | None
    targets: tuple[BestestValidationTargetInput, ...]
    comments: str = ""


@dataclass(frozen=True)
class BestestValidationTargetResult:
    """
    Summary:
        Result record for one BESTEST validation target comparison or classification.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Table/Equation: BESTEST / ANSI ASHRAE 140 validation-reference interface
        Audit ID: VAL-52017-001

    Fields:
        target_id:
            Type: str
            Unit: dimensionless
            Meaning: Target identifier copied from the input record.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        quantity_name:
            Type: str
            Unit: dimensionless
            Meaning: Compared output quantity name.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        unit:
            Type: str
            Unit: dimensionless
            Meaning: Unit of calculated and reference values.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        calculated_value:
            Type: float | None
            Unit: target-specific
            Meaning: Calculated value, if supplied.
            Required: yes
            Default: none
            Valid range: Numeric value or null.
        reference_value:
            Type: float | None
            Unit: target-specific
            Meaning: External reference value, if supplied.
            Required: yes
            Default: none
            Valid range: Numeric value or null.
        absolute_error:
            Type: float | None
            Unit: target-specific
            Meaning: Absolute error calculated as calculated minus reference in magnitude.
            Required: yes
            Default: none
            Valid range: Non-negative number or null.
        relative_error:
            Type: float | None
            Unit: dimensionless
            Meaning: Absolute error divided by absolute reference value.
            Required: yes
            Default: none
            Valid range: Non-negative number or null.
        tolerance_abs:
            Type: float | None
            Unit: target-specific
            Meaning: Applied absolute tolerance.
            Required: yes
            Default: none
            Valid range: Non-negative number or null.
        tolerance_rel:
            Type: float | None
            Unit: dimensionless
            Meaning: Applied relative tolerance.
            Required: yes
            Default: none
            Valid range: Non-negative number or null.
        pass_fail:
            Type: str
            Unit: dimensionless
            Meaning: Target status.
            Required: yes
            Default: none
            Valid range: pass, fail, external_reference_required.
        comments:
            Type: str
            Unit: dimensionless
            Meaning: Audit comment explaining status.
            Required: yes
            Default: none
            Valid range: Any concise text.

    Validation:
        - pass_fail is pass or fail only when both calculated and reference data are available.
        - external_reference_required is used when data needed for comparison are missing.

    Used by:
        - standard_core.bestest_validation_interface.evaluate_bestest_validation_case_c
        - standard_core.bestest_validation_interface.bestest_validation_case_result_to_dict
    """

    target_id: str
    quantity_name: str
    unit: str
    calculated_value: float | None
    reference_value: float | None
    absolute_error: float | None
    relative_error: float | None
    tolerance_abs: float | None
    tolerance_rel: float | None
    pass_fail: str
    comments: str


@dataclass(frozen=True)
class BestestValidationCaseResult:
    """
    Summary:
        Validation interface result for one external BESTEST case.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Table/Equation: BESTEST / ANSI ASHRAE 140 validation-reference interface
        Audit ID: VAL-52017-001

    Fields:
        validation_case_id:
            Type: str
            Unit: dimensionless
            Meaning: Validation case identifier.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        standard_reference:
            Type: str
            Unit: dimensionless
            Meaning: Standard and external validation source reference.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        external_suite:
            Type: str
            Unit: dimensionless
            Meaning: External validation suite used or required.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        input_file:
            Type: str | None
            Unit: dimensionless
            Meaning: External input file path or identifier.
            Required: yes
            Default: none
            Valid range: String or null.
        target_results:
            Type: tuple[BestestValidationTargetResult, ...]
            Unit: dimensionless
            Meaning: Per-target comparison/classification results.
            Required: yes
            Default: empty tuple
            Valid range: Zero or more target results.
        pass_fail:
            Type: str
            Unit: dimensionless
            Meaning: Overall case status.
            Required: yes
            Default: none
            Valid range: pass, fail, external_reference_required.
        external_reference_required:
            Type: bool
            Unit: dimensionless
            Meaning: Whether at least one required external reference item is missing.
            Required: yes
            Default: none
            Valid range: true or false.
        comments:
            Type: str
            Unit: dimensionless
            Meaning: Case-level audit comments.
            Required: yes
            Default: none
            Valid range: Any concise text.

    Validation:
        - Overall status is external_reference_required if any target lacks required external data.
        - Overall status is fail if all target comparisons are executable and one or more fail.
        - Overall status is pass only when every target comparison passes.

    Used by:
        - standard_core.bestest_validation_interface.bestest_validation_case_result_to_dict
        - standard_core.bestest_validation_interface.bestest_validation_report_markdown_c
        - standard_core.runner_support.run_case_file
    """

    validation_case_id: str
    standard_reference: str
    external_suite: str
    input_file: str | None
    target_results: tuple[BestestValidationTargetResult, ...]
    pass_fail: str
    external_reference_required: bool
    comments: str


def evaluate_bestest_validation_case_c(case_input: BestestValidationCaseInput) -> BestestValidationCaseResult:
    """
    Summary:
        Evaluate or explicitly classify one external BESTEST validation case.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Annex: None
        Equation/Table: BESTEST / ANSI ASHRAE 140 validation-reference interface
        Audit ID: VAL-52017-001
        Normative status: external reference

    Mathematical form:
        target status = compare(calculated_value, reference_value, tolerance_abs, tolerance_rel) or external_reference_required

    Parameters:
        case_input:
            Type: BestestValidationCaseInput
            Unit: dimensionless
            Meaning: External validation case metadata and target values.
            Valid range: Case input with zero or more target records.
            Source: user input, external validation dataset, or runner JSON

    Returns:
        Type: BestestValidationCaseResult
        Unit: dimensionless
        Meaning: Per-target and overall pass/fail/external-reference classification.

    Assumptions:
        - ISO 52017-1 does not provide internal worked validation cases for direct reproduction.
        - BESTEST / ANSI ASHRAE 140 inputs, reference results and tolerances are external data.
        - Supplied tolerances are authoritative for this interface run.

    Sign convention:
        - Error is reported as absolute magnitude; signed heat-flow conventions are not changed.

    Unit convention:
        - Calculated and reference values are assumed to use the same unit declared by the target.
        - No unit conversion is performed.

    Applicability:
        - Use when external BESTEST case metadata and reference values are available or intentionally documented as missing.

    Limitations:
        - This function does not generate BESTEST geometry, schedules, weather files, reference results or tolerances.
        - This function does not certify compliance with ANSI ASHRAE 140.

    Raises:
        ValueError: If target identifiers are empty, tolerances are negative, or duplicate target identifiers are supplied.

    Examples:
        >>> target = BestestValidationTargetInput('T1', 'annual heating', 'kWh', 100.0, 100.0, 0.1, None, 'external')
        >>> evaluate_bestest_validation_case_c(BestestValidationCaseInput('VAL', 'Clause 7.2', 'BESTEST', None, (target,))).pass_fail
        'pass'

    Tests:
        Unit tests:
            - tests/test_bestest_validation_interface.py::test_bestest_validation_passes_when_reference_and_tolerance_available
            - tests/test_bestest_validation_interface.py::test_bestest_validation_classifies_missing_reference_as_external_required
        Validation cases:
            - VAL-52017-001 remains external-reference-required until external BESTEST data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    seen: set[str] = set()
    target_results: list[BestestValidationTargetResult] = []
    if not case_input.targets:
        return BestestValidationCaseResult(
            validation_case_id=case_input.validation_case_id,
            standard_reference=case_input.standard_reference,
            external_suite=case_input.external_suite,
            input_file=case_input.input_file,
            target_results=(),
            pass_fail="external_reference_required",
            external_reference_required=True,
            comments=(case_input.comments + " No target quantities were supplied; external validation data are required.").strip(),
        )
    for target in case_input.targets:
        if not target.target_id:
            raise ValueError("BESTEST validation target_id shall be non-empty.")
        if target.target_id in seen:
            raise ValueError(f"Duplicate BESTEST validation target_id: {target.target_id}")
        seen.add(target.target_id)
        if target.tolerance_abs is not None and target.tolerance_abs < 0:
            raise ValueError(f"Absolute tolerance shall be non-negative for {target.target_id}.")
        if target.tolerance_rel is not None and target.tolerance_rel < 0:
            raise ValueError(f"Relative tolerance shall be non-negative for {target.target_id}.")
        result = _evaluate_target(target)
        target_results.append(result)
    if any(item.pass_fail == "external_reference_required" for item in target_results):
        overall = "external_reference_required"
        external_required = True
    elif any(item.pass_fail == "fail" for item in target_results):
        overall = "fail"
        external_required = False
    else:
        overall = "pass"
        external_required = False
    return BestestValidationCaseResult(
        validation_case_id=case_input.validation_case_id,
        standard_reference=case_input.standard_reference,
        external_suite=case_input.external_suite,
        input_file=case_input.input_file,
        target_results=tuple(target_results),
        pass_fail=overall,
        external_reference_required=external_required,
        comments=case_input.comments,
    )


def bestest_validation_case_result_to_dict(result: BestestValidationCaseResult) -> dict[str, Any]:
    """
    Summary:
        Convert a BESTEST validation interface result to a JSON-serializable dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1 and 7.2
        Annex: None
        Equation/Table: Calculation report and BESTEST validation-reference interface
        Audit ID: CL-52017-026; VAL-52017-001
        Normative status: normative and external reference

    Mathematical form:
        dataclass result -> nested dictionary with target_results list

    Parameters:
        result:
            Type: BestestValidationCaseResult
            Unit: dimensionless
            Meaning: Validation interface result to serialize.
            Valid range: Result produced by evaluate_bestest_validation_case_c.
            Source: standard_core.bestest_validation_interface.evaluate_bestest_validation_case_c

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: JSON-serializable validation result payload.

    Assumptions:
        - Result values are already classified and require no recalculation.

    Sign convention:
        - No heat-flow sign convention is changed during serialization.

    Unit convention:
        - Units are copied from each target result.

    Applicability:
        - Use in run_case.py outputs and validation reports.

    Limitations:
        - Serialization does not verify external BESTEST source authenticity.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> target = BestestValidationTargetInput('T1', 'annual heating', 'kWh', None, None, None, None, 'external')
        >>> result = evaluate_bestest_validation_case_c(BestestValidationCaseInput('VAL', 'Clause 7.2', 'BESTEST', None, (target,)))
        >>> bestest_validation_case_result_to_dict(result)['pass_fail']
        'external_reference_required'

    Tests:
        Unit tests:
            - tests/test_bestest_validation_interface.py::test_bestest_result_serialization_contains_targets
        Validation cases:
            - VAL-52017-001 remains external-reference-required until external BESTEST data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    payload = asdict(result)
    payload["target_results"] = [asdict(item) for item in result.target_results]
    return payload


def bestest_validation_report_markdown_c(case_id: str, result: BestestValidationCaseResult) -> str:
    """
    Summary:
        Create a human-readable Markdown report for one BESTEST validation interface result.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1 and 7.2
        Annex: None
        Equation/Table: Calculation report and BESTEST validation-reference interface
        Audit ID: CL-52017-026; VAL-52017-001
        Normative status: normative and external reference

    Mathematical form:
        BestestValidationCaseResult -> Markdown table of calculated/reference/error/tolerance/status values

    Parameters:
        case_id:
            Type: str
            Unit: dimensionless
            Meaning: User-facing case identifier.
            Valid range: Non-empty string.
            Source: input JSON
        result:
            Type: BestestValidationCaseResult
            Unit: dimensionless
            Meaning: Validation interface result to report.
            Valid range: Result produced by evaluate_bestest_validation_case_c.
            Source: standard_core.bestest_validation_interface.evaluate_bestest_validation_case_c

    Returns:
        Type: str
        Unit: dimensionless
        Meaning: Markdown report body.

    Assumptions:
        - Missing external data shall remain visible in the report.

    Sign convention:
        - Absolute and relative error values are non-negative magnitudes.

    Unit convention:
        - No unit conversion is performed; units are printed as supplied.

    Applicability:
        - Use for run_case.py reports and audit review of external validation readiness.

    Limitations:
        - The report is not an ANSI ASHRAE 140 compliance certificate.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> target = BestestValidationTargetInput('T1', 'annual heating', 'kWh', None, None, None, None, 'external')
        >>> result = evaluate_bestest_validation_case_c(BestestValidationCaseInput('VAL', 'Clause 7.2', 'BESTEST', None, (target,)))
        >>> 'external_reference_required' in bestest_validation_report_markdown_c('case', result)
        True

    Tests:
        Unit tests:
            - tests/test_bestest_validation_interface.py::test_bestest_markdown_report_contains_external_status
        Validation cases:
            - VAL-52017-001 remains external-reference-required until external BESTEST data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    lines = [
        f"# BESTEST validation interface report - {case_id}",
        "",
        f"Validation case: `{result.validation_case_id}`",
        f"Standard reference: `{result.standard_reference}`",
        f"External suite: `{result.external_suite}`",
        f"Input file: `{result.input_file}`",
        f"Overall status: `{result.pass_fail}`",
        "",
        "| target_id | quantity | unit | calculated | reference | abs_error | rel_error | tolerance_abs | tolerance_rel | pass_fail |",
        "|---|---|---|---:|---:|---:|---:|---:|---:|---|",
    ]
    if result.target_results:
        for item in result.target_results:
            lines.append(
                f"| {item.target_id} | {item.quantity_name} | {item.unit} | {_format_optional(item.calculated_value)} | {_format_optional(item.reference_value)} | "
                f"{_format_optional(item.absolute_error)} | {_format_optional(item.relative_error)} | {_format_optional(item.tolerance_abs)} | {_format_optional(item.tolerance_rel)} | {item.pass_fail} |"
            )
    else:
        lines.append("| none | no target quantities supplied | - | - | - | - | - | - | - | external_reference_required |")
    lines.extend([
        "",
        "## Audit note",
        "",
        "ISO 52017-1 Clause 7.2 refers validation to external BESTEST / ANSI ASHRAE 140 material. This interface records supplied external references and comparisons; it does not invent missing reference data.",
        "",
    ])
    if result.comments:
        lines.extend(["## Case comments", "", result.comments, ""])
    return "\n".join(lines)


def bestest_validation_case_from_dict_c(payload: dict[str, Any]) -> BestestValidationCaseInput:
    """
    Summary:
        Build a BESTEST validation case input from a JSON-compatible dictionary.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 6.3, 7.1 and 7.2
        Annex: None
        Equation/Table: Table 3 input interface and BESTEST validation-reference interface
        Audit ID: TB-52017-005; CL-52017-026; VAL-52017-001
        Normative status: normative and external reference

    Mathematical form:
        dictionary targets -> BestestValidationCaseInput(targets=tuple(BestestValidationTargetInput(...)))

    Parameters:
        payload:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: JSON-compatible validation case payload.
            Valid range: Dictionary following schemas/minimal_case.schema.json for the v0.17 BESTEST branch.
            Source: user input JSON

    Returns:
        Type: BestestValidationCaseInput
        Unit: dimensionless
        Meaning: Typed validation case input.

    Assumptions:
        - Missing optional comments are treated as empty strings.
        - Numeric values are already in the declared target units.

    Sign convention:
        - No heat-flow sign convention is changed while building the input object.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use in the package runner and tests for the external validation interface.

    Limitations:
        - This function validates structure lightly; full JSON-schema validation is handled before runner dispatch.

    Raises:
        KeyError: If required payload keys are missing.
        TypeError: If target values cannot be represented by the dataclass fields.

    Examples:
        >>> payload = {'validation_case_id': 'VAL', 'standard_reference': 'Clause 7.2', 'external_suite': 'BESTEST', 'input_file': None, 'targets': []}
        >>> bestest_validation_case_from_dict_c(payload).validation_case_id
        'VAL'

    Tests:
        Unit tests:
            - tests/test_bestest_validation_interface.py::test_bestest_case_from_dict_accepts_minimal_payload
        Validation cases:
            - VAL-52017-001 remains external-reference-required until external BESTEST data are supplied.

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    targets = tuple(
        BestestValidationTargetInput(
            target_id=item["target_id"],
            quantity_name=item["quantity_name"],
            unit=item["unit"],
            calculated_value=item.get("calculated_value"),
            reference_value=item.get("reference_value"),
            tolerance_abs=item.get("tolerance_abs"),
            tolerance_rel=item.get("tolerance_rel"),
            source_reference=item.get("source_reference", "external_reference_required"),
            comments=item.get("comments", ""),
        )
        for item in payload.get("targets", [])
    )
    return BestestValidationCaseInput(
        validation_case_id=payload["validation_case_id"],
        standard_reference=payload["standard_reference"],
        external_suite=payload["external_suite"],
        input_file=payload.get("input_file"),
        targets=targets,
        comments=payload.get("comments", ""),
    )


def _evaluate_target(target: BestestValidationTargetInput) -> BestestValidationTargetResult:
    if target.calculated_value is None:
        return BestestValidationTargetResult(
            target.target_id,
            target.quantity_name,
            target.unit,
            target.calculated_value,
            target.reference_value,
            None,
            None,
            target.tolerance_abs,
            target.tolerance_rel,
            "external_reference_required",
            (target.comments + " Calculated value is not supplied.").strip(),
        )
    if target.reference_value is None:
        return BestestValidationTargetResult(
            target.target_id,
            target.quantity_name,
            target.unit,
            target.calculated_value,
            target.reference_value,
            None,
            None,
            target.tolerance_abs,
            target.tolerance_rel,
            "external_reference_required",
            (target.comments + " External reference value is not supplied.").strip(),
        )
    if target.tolerance_abs is None and target.tolerance_rel is None:
        return BestestValidationTargetResult(
            target.target_id,
            target.quantity_name,
            target.unit,
            target.calculated_value,
            target.reference_value,
            None,
            None,
            target.tolerance_abs,
            target.tolerance_rel,
            "external_reference_required",
            (target.comments + " External tolerance is not supplied.").strip(),
        )
    absolute_error = abs(target.calculated_value - target.reference_value)
    if target.reference_value == 0:
        relative_error = 0.0 if absolute_error == 0 else None
    else:
        relative_error = absolute_error / abs(target.reference_value)
    checks: list[bool] = []
    if target.tolerance_abs is not None:
        checks.append(absolute_error <= target.tolerance_abs)
    if target.tolerance_rel is not None:
        checks.append(relative_error is not None and relative_error <= target.tolerance_rel)
    status = "pass" if all(checks) else "fail"
    return BestestValidationTargetResult(
        target.target_id,
        target.quantity_name,
        target.unit,
        target.calculated_value,
        target.reference_value,
        absolute_error,
        relative_error,
        target.tolerance_abs,
        target.tolerance_rel,
        status,
        target.comments,
    )


def _format_optional(value: float | None) -> str:
    if value is None:
        return "-"
    return f"{value:.12g}"
