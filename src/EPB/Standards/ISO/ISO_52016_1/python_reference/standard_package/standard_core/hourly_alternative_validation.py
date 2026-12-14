"""Alternative hourly-procedure validation helpers for ISO 52016-1 Clause 7.3."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"

_ALLOWED_ALTERNATIVE_KEYS = (
    "actual_temperature_and_load_solution_6_5_5_2",
    "longwave_radiation_exchange_6_5_6_3_1",
    "node_layer_conversion_6_5_7_1",
)

_DEFAULT_STANDARD_CHOICES = {key: True for key in _ALLOWED_ALTERNATIVE_KEYS}
_REQUIRED_CLAUSE72_CASES = ("600", "640", "900", "940", "600FF", "900FF")


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause73_hourly_alternative_validation.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _doc(summary: str, clause: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: {clause}
        Annex: None, Annex A, Annex B
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative validation/reporting procedure with informative default-choice metadata

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: mixed metadata and explicit result units
            Meaning: Explicit declaration of alternative modelling choices and associated Clause 7.2 deviation results.
            Valid range: Alternative method keys must be one of the three Clause 7.3/Table A.10 choices.
            Source: User input, national/regional data sheet, alternative solver documentation, or Clause 7.2 verification output.
        alternative_choices:
            Type: dict[str, bool]
            Unit: dimensionless
            Meaning: True means the standard/default method is used; False means an alternative procedure is declared.
            Valid range: Boolean per declared choice key.
            Source: Table A.10/B.10 explicit method-selection data.
        deviation_rows:
            Type: list[dict[str, object]]
            Unit: same as each reported metric
            Meaning: Caller-supplied deviations between alternative-method results and Clause 7.2 reference results.
            Valid range: Case identifiers 600, 640, 900, 940, 600FF, 900FF; finite numeric values.
            Source: Clause 7.2 verification cases or documented external validation run.

    Returns:
        Type: dict[str, object]
        Unit: {returns}
        Meaning: Alternative-method declaration, readiness status, deviation-report row, or generated report file paths.

    Assumptions:
        - The helper records and checks the validation workflow required when a non-standard hourly modelling option is used.
        - It does not run the full hourly matrix solver or recreate Clause 7.2 BESTEST-style simulations.
        - Informative default choices from Table B.10 are exposed as metadata only and are not applied silently.

    Sign convention:
        - Deviation equals calculated alternative-method value minus reference value.
        - Positive deviation means the calculated value is larger than the reference value in the supplied metric unit.

    Unit convention:
        - Numerical metric units are supplied by the caller in each deviation row.
        - No implicit unit conversion is performed.

    Applicability:
        - Applies when the ISO 52016-1 hourly method is replaced by one of the specific alternative procedures listed in Clause 7.3/Table A.10.
        - Intended as an audit/reporting hook linked to the Clause 7.2 verification-case scaffold.

    Limitations:
        - {limitations}
        - Does not certify that an alternative procedure is equivalent to the reference method.

    Raises:
        ValueError: If method keys, case identifiers, boolean flags, or tolerances are invalid.
        OSError: If report file writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - external_reference_required_until_clause_7_2_execution

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def load_hourly_alternative_validation_metadata() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_hourly_alternative_validation_metadata.__doc__ = _doc(
    "Load short traceability metadata for ISO 52016-1 Clause 7.3 alternative hourly-method validation.",
    "7.3",
    "Clause 7.3, Table A.10, Table B.10",
    "ISO52016_PROC_7_3_METADATA",
    "Read-only metadata lookup; no thermal equation or validation simulation is evaluated.",
    "dimensionless metadata",
    "tests/test_hourly_alternative_validation.py::test_metadata_loads_and_lists_three_alternatives",
    "Metadata are concise paraphrases and not a reproduction of the standard text.",
    "load_hourly_alternative_validation_metadata()['clause']",
    "'7.3'",
)


def get_allowed_alternative_methods_7_3() -> dict[str, Any]:
    metadata = load_hourly_alternative_validation_metadata()
    return metadata["allowed_alternative_methods"]


get_allowed_alternative_methods_7_3.__doc__ = _doc(
    "Return the three specific hourly modelling alternatives that trigger Clause 7.3 validation reporting.",
    "7.3",
    "Clause 7.3 allowed alternatives",
    "ISO52016_PROC_7_3_ALLOWED_ALTERNATIVES",
    "Data lookup only; allowed alternatives are keyed by their related calculation-procedure clauses.",
    "dimensionless method metadata",
    "tests/test_hourly_alternative_validation.py::test_allowed_methods_include_solution_and_node_choices",
    "The function does not decide whether an alternative is acceptable; it only exposes the allowed validation route.",
    "'node_layer_conversion_6_5_7_1' in get_allowed_alternative_methods_7_3()",
    "True",
)


def get_table_a10_b10_alternative_choice_metadata() -> dict[str, Any]:
    metadata = load_hourly_alternative_validation_metadata()
    return metadata["table_a10_b10_choice_metadata"]


get_table_a10_b10_alternative_choice_metadata.__doc__ = _doc(
    "Return concise Table A.10/B.10 metadata for alternative hourly modelling choices.",
    "Annex A / Annex B / 7.3",
    "Tables A.10 and B.10",
    "ISO52016_PROC_7_3_TABLE_A10_B10_METADATA",
    "Data lookup only; normative choice template and informative defaults are exposed as explicit metadata.",
    "dimensionless table metadata",
    "tests/test_hourly_alternative_validation.py::test_table_a10_b10_defaults_are_yes",
    "Table text is not reproduced; only short identifiers and default-choice booleans are stored.",
    "get_table_a10_b10_alternative_choice_metadata()['informative_default_choices']['actual_temperature_and_load_solution_6_5_5_2']",
    "True",
)


def build_alternative_method_declaration_7_3(alternative_choices: Mapping[str, Any], alternative_method_references: Mapping[str, Any] | None = None) -> dict[str, Any]:
    choices = dict(_as_mapping(alternative_choices, "alternative_choices"))
    unknown = sorted(set(choices) - set(_ALLOWED_ALTERNATIVE_KEYS))
    if unknown:
        raise ValueError(f"Unknown alternative choice keys: {unknown}")
    for key, value in choices.items():
        if not isinstance(value, bool):
            raise ValueError(f"alternative_choices[{key!r}] must be boolean")
    completed_choices = {key: bool(choices.get(key, _DEFAULT_STANDARD_CHOICES[key])) for key in _ALLOWED_ALTERNATIVE_KEYS}
    references = dict(alternative_method_references or {})
    missing_references = [key for key, uses_standard_method in completed_choices.items() if not uses_standard_method and not references.get(key)]
    alternatives_declared = [key for key, uses_standard_method in completed_choices.items() if not uses_standard_method]
    return {
        "audit_id": "ISO52016_PROC_7_3_ALTERNATIVE_METHOD_DECLARATION",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.3",
        "alternative_choices": completed_choices,
        "alternative_method_references": references,
        "alternatives_declared": alternatives_declared,
        "alternative_count": len(alternatives_declared),
        "requires_clause_7_2_validation": bool(alternatives_declared),
        "missing_alternative_method_references": missing_references,
        "declaration_status": "alternative_declared_requires_clause_7_2_validation" if alternatives_declared else "standard_methods_declared_no_clause_7_3_alternative_validation_triggered",
    }


build_alternative_method_declaration_7_3.__doc__ = _doc(
    "Build an explicit Clause 7.3 declaration for standard versus alternative hourly modelling choices.",
    "7.3",
    "Clause 7.3 and Table A.10/B.10 choice declaration",
    "ISO52016_PROC_7_3_ALTERNATIVE_METHOD_DECLARATION",
    "Declare three booleans; if any value is False, Clause 7.2 validation and deviation reporting are required.",
    "dimensionless declaration metadata",
    "tests/test_hourly_alternative_validation.py::test_alternative_declaration_requires_reference_for_false_choice",
    "This helper does not evaluate the alternative method; it checks whether the reporting/validation route is triggered.",
    "build_alternative_method_declaration_7_3({'actual_temperature_and_load_solution_6_5_5_2': False})['requires_clause_7_2_validation']",
    "True",
)


def report_alternative_method_deviation_7_3(
    *,
    case_identifier: str,
    metric_id: str,
    metric_unit: str,
    alternative_calculated_value: float,
    reference_value: float,
    tolerance_abs: float | None = None,
) -> dict[str, Any]:
    if case_identifier not in _REQUIRED_CLAUSE72_CASES:
        raise ValueError(f"case_identifier must be one of {list(_REQUIRED_CLAUSE72_CASES)}")
    if tolerance_abs is not None and tolerance_abs < 0:
        raise ValueError("tolerance_abs must be non-negative when supplied")
    deviation = float(alternative_calculated_value) - float(reference_value)
    denominator = abs(float(reference_value))
    relative_deviation = None if denominator == 0 else abs(deviation) / denominator
    if tolerance_abs is None:
        pass_fail = "reported_without_pass_fail_tolerance"
    else:
        pass_fail = "pass" if abs(deviation) <= float(tolerance_abs) else "fail"
    return {
        "audit_id": "ISO52016_PROC_7_3_DEVIATION_REPORT_ROW",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.3",
        "case_identifier": case_identifier,
        "metric_id": metric_id,
        "metric_unit": metric_unit,
        "alternative_calculated_value": float(alternative_calculated_value),
        "reference_value": float(reference_value),
        "deviation": deviation,
        "absolute_deviation": abs(deviation),
        "relative_deviation": relative_deviation,
        "tolerance_abs": None if tolerance_abs is None else float(tolerance_abs),
        "pass_fail": pass_fail,
    }


report_alternative_method_deviation_7_3.__doc__ = _doc(
    "Create one explicit deviation-report row for an alternative hourly procedure against a Clause 7.2 reference value.",
    "7.3",
    "Deviation reporting against Clause 7.2 reference results",
    "ISO52016_PROC_7_3_DEVIATION_REPORT_ROW",
    "deviation = alternative_calculated_value - reference_value; optional pass/fail only if explicit tolerance_abs is supplied.",
    "same unit as the reported metric",
    "tests/test_hourly_alternative_validation.py::test_deviation_row_reports_without_tolerance_and_with_sign",
    "The standard text here requires deviations to be reported but does not provide a universal tolerance; no tolerance is invented.",
    "report_alternative_method_deviation_7_3(case_identifier='600', metric_id='annual_heating_need', metric_unit='kWh', alternative_calculated_value=5134, reference_value=5133)['deviation']",
    "1.0",
)


def assess_clause73_validation_readiness(alternative_declaration: Mapping[str, Any], clause72_execution_status: Mapping[str, Any], deviation_rows: Sequence[Mapping[str, Any]] | None = None) -> dict[str, Any]:
    declaration = dict(_as_mapping(alternative_declaration, "alternative_declaration"))
    clause72_status = dict(_as_mapping(clause72_execution_status, "clause72_execution_status"))
    rows = list(deviation_rows or [])
    blockers: list[str] = []
    if declaration.get("missing_alternative_method_references"):
        blockers.append("alternative_method_reference_missing")
    if declaration.get("requires_clause_7_2_validation") and not clause72_status.get("ready_to_run", False):
        blockers.append("clause_7_2_verification_not_ready_or_not_executed")
    if declaration.get("requires_clause_7_2_validation") and not rows:
        blockers.append("no_deviation_rows_reported")
    if rows and any(row.get("pass_fail") == "fail" for row in rows):
        blockers.append("one_or_more_deviation_rows_failed_explicit_tolerance")
    if rows and any(row.get("pass_fail") == "reported_without_pass_fail_tolerance" for row in rows):
        blockers.append("one_or_more_deviation_rows_without_explicit_tolerance")
    ready = not blockers and bool(declaration.get("requires_clause_7_2_validation"))
    if not declaration.get("requires_clause_7_2_validation"):
        status = "not_applicable_no_alternative_method_declared"
    elif ready:
        status = "ready_with_reported_clause_7_2_deviations"
    else:
        status = "external_reference_required"
    return {
        "audit_id": "ISO52016_PROC_7_3_VALIDATION_READINESS",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.3",
        "requires_clause_7_2_validation": bool(declaration.get("requires_clause_7_2_validation")),
        "ready_to_accept_alternative_validation_report": ready,
        "status": status,
        "blockers": blockers,
        "deviation_row_count": len(rows),
    }


assess_clause73_validation_readiness.__doc__ = _doc(
    "Assess whether the Clause 7.3 alternative-method validation report has the required Clause 7.2 linkage and deviation rows.",
    "7.3",
    "Alternative hourly-method validation readiness procedure",
    "ISO52016_PROC_7_3_VALIDATION_READINESS",
    "Readiness = alternative declared + Clause 7.2 ready/executed + deviation rows reported + no missing references or failed explicit tolerance rows.",
    "dimensionless readiness metadata",
    "tests/test_hourly_alternative_validation.py::test_readiness_reports_blockers_when_clause72_not_ready",
    "Readiness is a reporting completeness check; it does not run or validate a thermal calculation model.",
    "assess_clause73_validation_readiness({'requires_clause_7_2_validation': True}, {'ready_to_run': False})['status']",
    "'external_reference_required'",
)


def summarize_hourly_method_validation_alternative_procedures_7_3(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = dict(_as_mapping(input_data, "input_data"))
    declaration = build_alternative_method_declaration_7_3(
        data.get("alternative_choices", _DEFAULT_STANDARD_CHOICES),
        data.get("alternative_method_references", {}),
    )
    deviation_rows = []
    for row in data.get("deviation_rows", []) or []:
        row_map = dict(_as_mapping(row, "deviation_rows[]"))
        deviation_rows.append(
            report_alternative_method_deviation_7_3(
                case_identifier=str(row_map["case_identifier"]),
                metric_id=str(row_map["metric_id"]),
                metric_unit=str(row_map.get("metric_unit", "not_specified")),
                alternative_calculated_value=float(row_map["alternative_calculated_value"]),
                reference_value=float(row_map["reference_value"]),
                tolerance_abs=None if row_map.get("tolerance_abs") is None else float(row_map["tolerance_abs"]),
            )
        )
    source_status = dict(data.get("clause72_execution_status", {})) if isinstance(data.get("clause72_execution_status"), Mapping) else {}
    if "ready_to_run" not in source_status:
        source_status["ready_to_run"] = False
        source_status.setdefault("status", "external_reference_required")
        source_status.setdefault("blockers", ["clause_7_2_status_not_supplied"])
    readiness = assess_clause73_validation_readiness(declaration, source_status, deviation_rows)
    return {
        "audit_id": "ISO52016_PROC_7_3_ALTERNATIVE_VALIDATION_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.3",
        "purpose": "report and check Clause 7.3 alternative hourly-method validation linkage to Clause 7.2",
        "allowed_alternative_methods": get_allowed_alternative_methods_7_3(),
        "table_a10_b10_choice_metadata": get_table_a10_b10_alternative_choice_metadata(),
        "alternative_declaration": declaration,
        "clause72_execution_status": source_status,
        "deviation_rows": deviation_rows,
        "readiness": readiness,
        "validation_status": readiness["status"],
    }


summarize_hourly_method_validation_alternative_procedures_7_3.__doc__ = _doc(
    "Summarize Clause 7.3 alternative hourly-method validation declarations, Clause 7.2 readiness, and reported deviations.",
    "7.3",
    "Alternative hourly-method validation summary procedure",
    "ISO52016_PROC_7_3_ALTERNATIVE_VALIDATION_SUMMARY",
    "Summary = allowed alternatives + declaration + Clause 7.2 readiness + deviation rows + blockers.",
    "mixed metadata and supplied metric units",
    "tests/test_hourly_alternative_validation.py::test_summary_marks_external_reference_required_for_alternative_without_clause72",
    "The summary intentionally reports external-reference-required while Clause 7.2 is not executable by the package.",
    "summarize_hourly_method_validation_alternative_procedures_7_3({'alternative_choices': {'node_layer_conversion_6_5_7_1': False}})['validation_status']",
    "'external_reference_required'",
)


def write_alternative_validation_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    data = dict(_as_mapping(summary, "summary"))
    output_path = Path(output_dir)
    output_path.mkdir(parents=True, exist_ok=True)
    json_path = output_path / f"{file_stem}.json"
    md_path = output_path / f"{file_stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    declaration = data.get("alternative_declaration", {})
    readiness = data.get("readiness", {})
    alternatives = declaration.get("alternatives_declared", [])
    blockers = readiness.get("blockers", [])
    md_path.write_text(
        "# Clause 7.3 alternative hourly-method validation report scaffold\n\n"
        f"Clause: `{data.get('clause')}`\n\n"
        f"Alternatives declared: `{', '.join(alternatives) if alternatives else 'none'}`\n\n"
        f"Validation status: `{data.get('validation_status')}`\n\n"
        f"Deviation rows: `{len(data.get('deviation_rows', []))}`\n\n"
        f"Blockers: `{', '.join(blockers) if blockers else 'none'}`\n",
        encoding="utf-8",
    )
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_alternative_validation_report_files.__doc__ = _doc(
    "Write JSON and Markdown files for a Clause 7.3 alternative hourly-method validation scaffold summary.",
    "7.3",
    "Alternative validation report output procedure",
    "ISO52016_PROC_7_3_WRITE_ALTERNATIVE_VALIDATION_REPORT",
    "Serialize summary to JSON and write a concise Markdown status report.",
    "filesystem paths",
    "tests/test_hourly_alternative_validation.py::test_write_alternative_validation_report_files",
    "Markdown output is a concise audit status report and not a full validation report.",
    "write_alternative_validation_report_files({'clause': '7.3'}, '.', 'tmp')['json_report_path'].endswith('.json')",
    "True",
)
