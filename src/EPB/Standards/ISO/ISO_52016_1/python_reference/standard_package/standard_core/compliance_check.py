"""Compliance-check reporting helpers for ISO 52016-1 Clause 8."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"

_ALLOWED_INPUT_SOURCE_TYPES = {
    "local_input",
    "epb_standard",
    "national_regional_datasheet",
    "annex_a_b_choice",
    "external_reference",
    "calculation_output",
}
_ALLOWED_CHECK_STATUSES = {
    "checked",
    "not_checked",
    "not_applicable",
    "external_reference_required",
}


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause8_compliance_check.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _as_sequence(value: Any, name: str) -> Sequence[Any]:
    if value is None:
        return []
    if not isinstance(value, Sequence) or isinstance(value, (str, bytes, bytearray)):
        raise ValueError(f"{name} must be a list")
    return value


def _require_bool(value: Any, name: str) -> bool:
    if not isinstance(value, bool):
        raise ValueError(f"{name} must be boolean")
    return value


def _doc(
    summary: str,
    equation_table: str,
    audit_id: str,
    mathematical_form: str,
    returns: str,
    tests: str,
    limitations: str,
    example_call: str,
    example_result: str,
) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 8
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative compliance-check reporting procedure

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: mixed metadata and explicit check status flags
            Meaning: Explicit compliance-check evidence for applicability, correct application, assumptions, and input-data checks.
            Valid range: Check flags must be boolean or one of the documented status identifiers.
            Source: User input, calculation report, national/regional data sheet, external EPB standards, or independent review evidence.
        input_source_rows:
            Type: list[dict[str, object]]
            Unit: dimensionless metadata
            Meaning: Evidence rows for checking source and correctness of input data.
            Valid range: source_type must be one of the allowed Clause 8 source categories.
            Source: User input or compliance-check evidence package.
        procedure_rows:
            Type: list[dict[str, object]]
            Unit: dimensionless metadata
            Meaning: Evidence rows for checking calculation-procedure applicability and correct application.
            Valid range: Boolean applicability and application flags.
            Source: User input, implementation audit, or independent reviewer.

    Returns:
        Type: dict[str, object]
        Unit: {returns}
        Meaning: Compliance metadata, evidence rows, readiness/blocker status, or generated report paths.

    Assumptions:
        - Clause 8 is implemented as a traceable compliance-check scaffold, not as legal certification.
        - Input-data checks delegated to other EPB standards are reported explicitly and not assumed complete.
        - The helper records evidence and blockers; it does not decide national regulatory compliance.

    Sign convention:
        - Not applicable; compliance rows do not calculate heat flow or energy balance signs.
        - Boolean True means the supplied evidence indicates the check was satisfied.

    Unit convention:
        - Compliance statuses and blocker counts are dimensionless.
        - No numerical unit conversion is performed.

    Applicability:
        - Applies to ISO 52016-1 package runs where inputs, assumptions, selected methods, and procedure use must be traceable.
        - Intended to be used after calculation/report helpers have produced auditable output records.

    Limitations:
        - {limitations}
        - This function does not prove full implementation of ISO 52016-1 and does not create legal certification.

    Raises:
        ValueError: If required metadata, status identifiers, or boolean fields are invalid.
        OSError: If report file writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - no_standard_numeric_validation_case_for_clause_8

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def load_compliance_check_metadata() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_compliance_check_metadata.__doc__ = _doc(
    "Load concise traceability metadata for ISO 52016-1 Clause 8 compliance-check procedures.",
    "Clause 8",
    "ISO52016_PROC_8_METADATA",
    "Read-only metadata lookup; no thermal equation or legal compliance decision is evaluated.",
    "dimensionless metadata",
    "tests/test_compliance_check.py::test_metadata_loads_clause8_requirements",
    "Metadata are concise paraphrases and not a reproduction of the standard text.",
    "load_compliance_check_metadata()['clause']",
    "'8'",
)


def get_clause8_compliance_check_requirements() -> dict[str, Any]:
    metadata = load_compliance_check_metadata()
    return metadata["compliance_check_requirements"]


get_clause8_compliance_check_requirements.__doc__ = _doc(
    "Return the Clause 8 compliance-check requirement categories as concise metadata.",
    "Clause 8 requirement categories",
    "ISO52016_PROC_8_REQUIREMENTS",
    "Data lookup only; returns applicability, correct-application, assumption, input-data, and delegated-EPB checks.",
    "dimensionless requirement metadata",
    "tests/test_compliance_check.py::test_requirements_include_input_and_delegated_epb_checks",
    "The function lists check categories only; it does not judge whether the package passes them.",
    "'input_data_correctness' in get_clause8_compliance_check_requirements()",
    "True",
)


def build_input_source_compliance_row_8(
    *,
    input_source_id: str,
    source_type: str,
    source_reference: str,
    check_status: str,
    checked_by: str | None = None,
    evidence_reference: str | None = None,
    comments: str | None = None,
) -> dict[str, Any]:
    if not input_source_id:
        raise ValueError("input_source_id must be a non-empty string")
    if source_type not in _ALLOWED_INPUT_SOURCE_TYPES:
        raise ValueError(f"source_type must be one of {sorted(_ALLOWED_INPUT_SOURCE_TYPES)}")
    if check_status not in _ALLOWED_CHECK_STATUSES:
        raise ValueError(f"check_status must be one of {sorted(_ALLOWED_CHECK_STATUSES)}")
    if not source_reference:
        raise ValueError("source_reference must be a non-empty string")
    blocker = None
    if check_status == "not_checked":
        blocker = "input_source_not_checked"
    elif check_status == "external_reference_required":
        blocker = "input_source_requires_external_reference_check"
    return {
        "audit_id": "ISO52016_PROC_8_INPUT_SOURCE_CHECK_ROW",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "8",
        "input_source_id": input_source_id,
        "source_type": source_type,
        "source_reference": source_reference,
        "check_status": check_status,
        "checked_by": checked_by or "not_specified",
        "evidence_reference": evidence_reference or "not_specified",
        "blocker": blocker,
        "comments": comments or "",
    }


build_input_source_compliance_row_8.__doc__ = _doc(
    "Build one Clause 8 input-source compliance-check evidence row.",
    "Input data correctness check",
    "ISO52016_PROC_8_INPUT_SOURCE_CHECK_ROW",
    "row = input source identifier + source type + check status + evidence reference; blockers are emitted for not-checked or external-reference-required sources.",
    "dimensionless input-source check metadata",
    "tests/test_compliance_check.py::test_input_source_row_reports_external_reference_blocker",
    "The helper does not verify the external source itself; it records whether such verification evidence is present.",
    "build_input_source_compliance_row_8(input_source_id='climate', source_type='epb_standard', source_reference='M1-13', check_status='external_reference_required')['blocker']",
    "'input_source_requires_external_reference_check'",
)


def build_calculation_procedure_compliance_row_8(
    *,
    procedure_id: str,
    standard_reference: str,
    applicable: bool,
    applied_correctly: bool,
    evidence_reference: str | None = None,
    assumptions_checked: bool = False,
    comments: str | None = None,
) -> dict[str, Any]:
    if not procedure_id:
        raise ValueError("procedure_id must be a non-empty string")
    if not standard_reference:
        raise ValueError("standard_reference must be a non-empty string")
    applicable_value = _require_bool(applicable, "applicable")
    applied_value = _require_bool(applied_correctly, "applied_correctly")
    assumptions_value = _require_bool(assumptions_checked, "assumptions_checked")
    blockers: list[str] = []
    if not applicable_value:
        blockers.append("procedure_not_applicable")
    if applicable_value and not applied_value:
        blockers.append("procedure_not_applied_correctly")
    if applicable_value and not assumptions_value:
        blockers.append("procedure_assumptions_not_checked")
    return {
        "audit_id": "ISO52016_PROC_8_CALCULATION_PROCEDURE_CHECK_ROW",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "8",
        "procedure_id": procedure_id,
        "standard_reference": standard_reference,
        "applicable": applicable_value,
        "applied_correctly": applied_value,
        "assumptions_checked": assumptions_value,
        "evidence_reference": evidence_reference or "not_specified",
        "blockers": blockers,
        "check_status": "checked" if not blockers else "requires_attention",
        "comments": comments or "",
    }


build_calculation_procedure_compliance_row_8.__doc__ = _doc(
    "Build one Clause 8 calculation-procedure applicability and correct-application evidence row.",
    "Calculation procedure applicability and correct-application check",
    "ISO52016_PROC_8_CALCULATION_PROCEDURE_CHECK_ROW",
    "row = procedure identifier + applicability flag + applied-correctly flag + assumptions-checked flag; blockers are the failed flags.",
    "dimensionless procedure-check metadata",
    "tests/test_compliance_check.py::test_procedure_row_reports_assumption_blocker",
    "The helper checks supplied evidence flags only; it does not execute the thermal model.",
    "build_calculation_procedure_compliance_row_8(procedure_id='monthly', standard_reference='6.6', applicable=True, applied_correctly=True)['check_status']",
    "'requires_attention'",
)


def assess_compliance_check_readiness_8(
    input_source_rows: Sequence[Mapping[str, Any]] | None,
    procedure_rows: Sequence[Mapping[str, Any]] | None,
    delegated_epb_checks: Sequence[Mapping[str, Any]] | None = None,
) -> dict[str, Any]:
    source_rows = [dict(_as_mapping(row, "input_source_rows[]")) for row in _as_sequence(input_source_rows, "input_source_rows")]
    proc_rows = [dict(_as_mapping(row, "procedure_rows[]")) for row in _as_sequence(procedure_rows, "procedure_rows")]
    delegated_rows = [dict(_as_mapping(row, "delegated_epb_checks[]")) for row in _as_sequence(delegated_epb_checks, "delegated_epb_checks")]
    blockers: list[str] = []
    if not source_rows:
        blockers.append("missing_input_source_checks")
    if not proc_rows:
        blockers.append("missing_calculation_procedure_checks")
    for row in source_rows:
        if row.get("blocker"):
            blockers.append(str(row["blocker"]))
    for row in proc_rows:
        blockers.extend(str(item) for item in row.get("blockers", []) or [])
    for row in delegated_rows:
        status = row.get("check_status", "not_checked")
        if status not in _ALLOWED_CHECK_STATUSES:
            raise ValueError(f"delegated_epb_checks[].check_status must be one of {sorted(_ALLOWED_CHECK_STATUSES)}")
        if status in {"not_checked", "external_reference_required"}:
            blockers.append("delegated_epb_standard_check_incomplete")
    unique_blockers = sorted(set(blockers))
    if not unique_blockers:
        status = "complete_from_supplied_evidence"
    elif all(blocker in {"delegated_epb_standard_check_incomplete", "input_source_requires_external_reference_check"} for blocker in unique_blockers):
        status = "external_reference_required"
    else:
        status = "requires_attention"
    return {
        "audit_id": "ISO52016_PROC_8_COMPLIANCE_READINESS",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "8",
        "ready_from_supplied_evidence": status == "complete_from_supplied_evidence",
        "status": status,
        "blockers": unique_blockers,
        "input_source_row_count": len(source_rows),
        "procedure_row_count": len(proc_rows),
        "delegated_epb_check_count": len(delegated_rows),
    }


assess_compliance_check_readiness_8.__doc__ = _doc(
    "Assess whether the supplied Clause 8 compliance-check evidence is complete or still blocked.",
    "Compliance-check readiness procedure",
    "ISO52016_PROC_8_COMPLIANCE_READINESS",
    "readiness = supplied input-source checks + supplied procedure checks + delegated EPB check status; unresolved blockers prevent complete status.",
    "dimensionless readiness metadata",
    "tests/test_compliance_check.py::test_readiness_classifies_external_reference_only_blockers",
    "Readiness is limited to the supplied evidence rows and cannot verify missing EPB-standard checks by itself.",
    "assess_compliance_check_readiness_8([], [])['status']",
    "'requires_attention'",
)


def summarize_compliance_check_clause_8(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = dict(_as_mapping(input_data, "input_data"))
    source_rows: list[dict[str, Any]] = []
    for row in data.get("input_source_checks", []) or []:
        row_data = dict(_as_mapping(row, "input_source_checks[]"))
        source_rows.append(
            build_input_source_compliance_row_8(
                input_source_id=str(row_data["input_source_id"]),
                source_type=str(row_data["source_type"]),
                source_reference=str(row_data["source_reference"]),
                check_status=str(row_data["check_status"]),
                checked_by=None if row_data.get("checked_by") is None else str(row_data.get("checked_by")),
                evidence_reference=None if row_data.get("evidence_reference") is None else str(row_data.get("evidence_reference")),
                comments=None if row_data.get("comments") is None else str(row_data.get("comments")),
            )
        )
    procedure_rows: list[dict[str, Any]] = []
    for row in data.get("calculation_procedure_checks", []) or []:
        row_data = dict(_as_mapping(row, "calculation_procedure_checks[]"))
        procedure_rows.append(
            build_calculation_procedure_compliance_row_8(
                procedure_id=str(row_data["procedure_id"]),
                standard_reference=str(row_data["standard_reference"]),
                applicable=row_data.get("applicable"),
                applied_correctly=row_data.get("applied_correctly"),
                evidence_reference=None if row_data.get("evidence_reference") is None else str(row_data.get("evidence_reference")),
                assumptions_checked=bool(row_data.get("assumptions_checked", False)),
                comments=None if row_data.get("comments") is None else str(row_data.get("comments")),
            )
        )
    delegated_rows = [dict(_as_mapping(row, "delegated_epb_checks[]")) for row in data.get("delegated_epb_checks", []) or []]
    readiness = assess_compliance_check_readiness_8(source_rows, procedure_rows, delegated_rows)
    return {
        "audit_id": "ISO52016_PROC_8_COMPLIANCE_CHECK_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "8",
        "purpose": "check applicability, correct application, assumptions, input-data correctness, and delegated EPB checks",
        "metadata": load_compliance_check_metadata(),
        "input_source_checks": source_rows,
        "calculation_procedure_checks": procedure_rows,
        "delegated_epb_checks": delegated_rows,
        "readiness": readiness,
        "compliance_check_status": readiness["status"],
        "certification_statement": "This is a technical audit/compliance-check scaffold only; it is not legal certification.",
    }


summarize_compliance_check_clause_8.__doc__ = _doc(
    "Summarize Clause 8 compliance-check evidence rows and unresolved blockers.",
    "Clause 8 compliance-check summary procedure",
    "ISO52016_PROC_8_COMPLIANCE_CHECK_SUMMARY",
    "summary = metadata + normalized input-source rows + normalized procedure rows + delegated EPB checks + readiness blockers.",
    "mixed metadata and dimensionless status identifiers",
    "tests/test_compliance_check.py::test_summary_reports_external_reference_required_for_delegated_epb_checks",
    "The summary cannot make a full compliance claim when delegated EPB input checks or full solver checks are incomplete.",
    "summarize_compliance_check_clause_8({'input_source_checks': [], 'calculation_procedure_checks': []})['compliance_check_status']",
    "'requires_attention'",
)


def write_compliance_check_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    data = dict(_as_mapping(summary, "summary"))
    output_path = Path(output_dir)
    output_path.mkdir(parents=True, exist_ok=True)
    json_path = output_path / f"{file_stem}.json"
    md_path = output_path / f"{file_stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    readiness = data.get("readiness", {})
    blockers = readiness.get("blockers", [])
    md_path.write_text(
        "# Clause 8 compliance-check report scaffold\n\n"
        f"Clause: `{data.get('clause')}`\n\n"
        f"Compliance-check status: `{data.get('compliance_check_status')}`\n\n"
        f"Input-source check rows: `{len(data.get('input_source_checks', []))}`\n\n"
        f"Calculation-procedure check rows: `{len(data.get('calculation_procedure_checks', []))}`\n\n"
        f"Delegated EPB check rows: `{len(data.get('delegated_epb_checks', []))}`\n\n"
        f"Blockers: `{', '.join(blockers) if blockers else 'none'}`\n\n"
        "Statement: this is a technical audit scaffold only, not legal certification.\n",
        encoding="utf-8",
    )
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_compliance_check_report_files.__doc__ = _doc(
    "Write JSON and Markdown files for a Clause 8 compliance-check scaffold summary.",
    "Clause 8 report output procedure",
    "ISO52016_PROC_8_WRITE_COMPLIANCE_REPORT",
    "Serialize the summary to JSON and write a concise Markdown status report.",
    "filesystem paths",
    "tests/test_compliance_check.py::test_write_compliance_report_files",
    "The generated report is a status scaffold and does not replace technical review or national regulatory assessment.",
    "'json_report_path' in write_compliance_check_report_files({'clause': '8'}, '.', 'tmp_clause8')",
    "True",
)
