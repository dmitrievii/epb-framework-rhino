"""Hourly-method verification-case scaffold helpers for ISO 52016-1 Clause 7.2."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"

_VALID_CASE_IDS = {"600", "640", "900", "940", "600FF", "900FF"}
_REQUIRED_RESULT_FIELDS = [
    "monthly_heating_needs_kwh",
    "annual_heating_need_kwh",
    "monthly_cooling_needs_kwh",
    "annual_cooling_need_kwh",
    "monthly_average_operative_temperatures_c",
    "january_4_hourly_heating_cooling_loads_kwh",
    "january_4_hourly_operative_temperatures_c",
    "july_27_hourly_heating_cooling_loads_kwh",
    "july_27_hourly_operative_temperatures_c",
]
_REQUIRED_INPUT_PACKAGES = [
    "room_geometry_table_22",
    "opaque_component_properties_tables_23_24",
    "boundary_conditions_table_25",
    "climate_and_solar_inputs_table_26",
    "test_case_register_table_27",
    "full_hourly_solver_equations_6_5",
]


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause72_hourly_method_verification_cases_scaffold.json"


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
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative verification procedure

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: mixed verification metadata and explicit calculated-result units
            Meaning: Explicit caller input for selecting Clause 7.2 verification cases and optional calculated values.
            Valid range: Must use declared case identifiers and explicit source-status flags.
            Source: User input, upstream full hourly solver, or documented external calculation.
        case_identifier:
            Type: str
            Unit: dimensionless
            Meaning: BESTEST-derived case identifier used by Clause 7.2.
            Valid range: 600, 640, 900, 940, 600FF, or 900FF.
            Source: Table 27 metadata.

    Returns:
        Type: dict[str, object]
        Unit: {returns}
        Meaning: Verification-case scaffold, readiness status, comparison row, or generated report file paths.

    Assumptions:
        - The helper creates a scaffold for Clause 7.2 only; it does not run the full hourly thermal matrix solver.
        - Reference tables are stored as short metadata and selected reference values/placeholders, not as a reproduction of the standard.
        - Full verification remains external-reference-required until all required input tables, climate data, and the full hourly solver are available.

    Sign convention:
        - Heating/cooling signs are not changed by this scaffold.
        - Comparison helpers use the sign of the caller-supplied calculated and reference values.

    Unit convention:
        - Report field names include units where numerical values are expected.
        - No implicit unit conversion is performed.

    Applicability:
        - Applies to ISO 52016-1 Clause 7.2 hourly whole-method verification-case preparation.
        - Intended for package audit traceability before the full hourly method is assembled.

    Limitations:
        - {limitations}
        - Does not certify or validate a full ISO 52016-1 implementation.

    Raises:
        ValueError: If an unknown case identifier, malformed input mapping, negative tolerance, or missing reference value is supplied.
        OSError: If report file writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - external_reference_required_until_full_hourly_solver

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def load_hourly_verification_cases_metadata() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_hourly_verification_cases_metadata.__doc__ = _doc(
    "Load short traceability metadata for ISO 52016-1 Clause 7.2 hourly verification cases.",
    "7.2",
    "Clause 7.2 metadata and Tables 22-34 scaffold",
    "ISO52016_PROC_7_2_METADATA",
    "Read-only metadata lookup; no hourly thermal equation is evaluated.",
    "dimensionless metadata",
    "tests/test_hourly_verification_cases.py::test_metadata_loads",
    "Metadata are concise paraphrases with selected non-exhaustive reference values/placeholders.",
    "load_hourly_verification_cases_metadata()['clause']",
    "'7.2'",
)


def get_clause72_scope_and_limitations() -> dict[str, Any]:
    metadata = load_hourly_verification_cases_metadata()
    return metadata["scope_and_limitations"]


get_clause72_scope_and_limitations.__doc__ = _doc(
    "Return the Clause 7.2 scope and limitation classification used by the verification-case scaffold.",
    "7.2.1",
    "Scope and limitations procedure",
    "ISO52016_PROC_7_2_1_SCOPE_LIMITATIONS",
    "Data lookup only; included and excluded verification domains are returned as explicit lists.",
    "dimensionless scope metadata",
    "tests/test_hourly_verification_cases.py::test_scope_lists_include_latent_exclusion",
    "The scope list is a concise classification and not a replacement for the standard text.",
    "'latent_energy_needs' in get_clause72_scope_and_limitations()['excluded_topics']",
    "True",
)


def get_clause72_test_case_register() -> dict[str, Any]:
    metadata = load_hourly_verification_cases_metadata()
    return {case["case_identifier"]: case for case in metadata["test_cases_table_27"]}


get_clause72_test_case_register.__doc__ = _doc(
    "Return the Clause 7.2 verification test-case register keyed by case identifier.",
    "7.2.3",
    "Table 27 test-case register",
    "ISO52016_PROC_7_2_3_TEST_CASE_REGISTER",
    "Data lookup only; test cases are keyed by identifier with construction type and thermostat strategy.",
    "dimensionless test-case metadata",
    "tests/test_hourly_verification_cases.py::test_test_case_register_contains_six_cases",
    "The register does not contain the full BESTEST input package or climate series.",
    "get_clause72_test_case_register()['600']['construction_type']",
    "'lightweight'",
)


def get_clause72_reference_table_status() -> dict[str, Any]:
    metadata = load_hourly_verification_cases_metadata()
    return metadata["reference_tables_22_to_34_status"]


get_clause72_reference_table_status.__doc__ = _doc(
    "Return the implementation/reference status of Clause 7.2 Tables 22 to 34.",
    "7.2.2 to 7.2.4",
    "Tables 22-34 verification input and result references",
    "ISO52016_PROC_7_2_REFERENCE_TABLE_STATUS",
    "Data lookup only; table references are classified as digitized, partially digitized, placeholder, or external-reference-required.",
    "dimensionless table-status metadata",
    "tests/test_hourly_verification_cases.py::test_reference_table_status_marks_solver_dependency",
    "Full reference tables are not reproduced; this function exposes an audit scaffold and selected values only.",
    "get_clause72_reference_table_status()['tables']['28']['status']",
    "'partially_digitized_reference'",
)


def build_hourly_verification_case_scaffold_7_2(case_identifier: str) -> dict[str, Any]:
    if case_identifier not in _VALID_CASE_IDS:
        raise ValueError(f"case_identifier must be one of {sorted(_VALID_CASE_IDS)}")
    metadata = load_hourly_verification_cases_metadata()
    register = get_clause72_test_case_register()
    table_status = get_clause72_reference_table_status()
    return {
        "audit_id": "ISO52016_PROC_7_2_VERIFICATION_CASE_SCAFFOLD",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.2",
        "case_identifier": case_identifier,
        "case_definition": register[case_identifier],
        "required_input_packages": list(_REQUIRED_INPUT_PACKAGES),
        "required_output_fields": list(_REQUIRED_RESULT_FIELDS),
        "reference_table_status": table_status,
        "available_selected_reference_values": metadata["selected_reference_values"].get(case_identifier, {}),
        "full_hourly_solver_status": "not_yet_implemented",
        "verification_execution_status": "external_reference_required_until_full_hourly_solver_and_complete_reference_inputs_are_available",
    }


build_hourly_verification_case_scaffold_7_2.__doc__ = _doc(
    "Build the explicit input/output/reference scaffold for one Clause 7.2 hourly verification case.",
    "7.2.2 to 7.2.4",
    "Tables 22-34 verification-case scaffold",
    "ISO52016_PROC_7_2_VERIFICATION_CASE_SCAFFOLD",
    "Select case metadata + required input packages + required output fields + table-status metadata.",
    "mixed scaffold metadata",
    "tests/test_hourly_verification_cases.py::test_build_case_scaffold_for_600",
    "The returned scaffold is not a runnable verification model and does not contain a full climate or construction input package.",
    "build_hourly_verification_case_scaffold_7_2('600')['case_definition']['thermostat_control_strategy']",
    "'continuous'",
)


def build_hourly_verification_execution_status_7_2(
    *,
    full_hourly_solver_available: bool,
    complete_input_tables_available: bool,
    climate_series_available: bool,
    reference_outputs_available: bool,
) -> dict[str, Any]:
    blockers = []
    if not full_hourly_solver_available:
        blockers.append("full_hourly_solver_equations_6_5_not_implemented")
    if not complete_input_tables_available:
        blockers.append("complete_clause_7_2_input_tables_not_digitized")
    if not climate_series_available:
        blockers.append("hourly_climate_and_solar_series_not_available")
    if not reference_outputs_available:
        blockers.append("complete_reference_outputs_not_digitized")
    return {
        "audit_id": "ISO52016_PROC_7_2_EXECUTION_STATUS",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.2",
        "ready_to_run": len(blockers) == 0,
        "status": "ready_to_run" if len(blockers) == 0 else "external_reference_required",
        "blockers": blockers,
    }


build_hourly_verification_execution_status_7_2.__doc__ = _doc(
    "Classify whether the Clause 7.2 verification cases are ready to run or still externally blocked.",
    "7.2.2 to 7.2.4",
    "Verification execution-readiness procedure",
    "ISO52016_PROC_7_2_EXECUTION_STATUS",
    "ready_to_run = all required source-status flags are true; otherwise blockers are listed explicitly.",
    "dimensionless readiness status",
    "tests/test_hourly_verification_cases.py::test_execution_status_reports_blockers",
    "The readiness check is structural and does not inspect numerical content of climate or solver outputs.",
    "build_hourly_verification_execution_status_7_2(full_hourly_solver_available=False, complete_input_tables_available=False, climate_series_available=False, reference_outputs_available=False)['ready_to_run']",
    "False",
)


def compare_verification_scalar_result_7_2(
    *,
    case_identifier: str,
    metric_id: str,
    calculated_value: float,
    reference_value: float,
    tolerance_abs: float,
) -> dict[str, Any]:
    if case_identifier not in _VALID_CASE_IDS:
        raise ValueError(f"case_identifier must be one of {sorted(_VALID_CASE_IDS)}")
    if tolerance_abs < 0:
        raise ValueError("tolerance_abs must be non-negative")
    absolute_error = float(calculated_value) - float(reference_value)
    denominator = abs(float(reference_value))
    relative_error = None if denominator == 0 else abs(absolute_error) / denominator
    return {
        "audit_id": "ISO52016_PROC_7_2_SCALAR_COMPARISON",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.2.4",
        "case_identifier": case_identifier,
        "metric_id": metric_id,
        "calculated_value": float(calculated_value),
        "reference_value": float(reference_value),
        "absolute_error": absolute_error,
        "absolute_error_magnitude": abs(absolute_error),
        "relative_error": relative_error,
        "tolerance_abs": float(tolerance_abs),
        "pass_fail": "pass" if abs(absolute_error) <= tolerance_abs else "fail",
    }


compare_verification_scalar_result_7_2.__doc__ = _doc(
    "Compare one caller-supplied scalar verification result against one explicit reference value.",
    "7.2.4",
    "Verification result comparison row",
    "ISO52016_PROC_7_2_SCALAR_COMPARISON",
    "absolute_error = calculated - reference; pass if |absolute_error| <= tolerance_abs.",
    "same unit as caller-supplied metric",
    "tests/test_hourly_verification_cases.py::test_scalar_comparison_passes_and_preserves_sign",
    "The standard does not provide one universal tolerance here; tolerance must be explicit and caller-supplied.",
    "compare_verification_scalar_result_7_2(case_identifier='600', metric_id='annual_heating_need_kwh', calculated_value=5133, reference_value=5133, tolerance_abs=0)['pass_fail']",
    "'pass'",
)


def summarize_hourly_method_verification_cases_7_2_scaffold(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = dict(_as_mapping(input_data, "input_data"))
    requested_cases = data.get("case_identifiers", sorted(_VALID_CASE_IDS))
    if not isinstance(requested_cases, Sequence) or isinstance(requested_cases, (str, bytes)):
        raise ValueError("case_identifiers must be a list of case identifiers")
    scaffolds = [build_hourly_verification_case_scaffold_7_2(str(case_id)) for case_id in requested_cases]
    source_status = dict(data.get("source_status", {})) if isinstance(data.get("source_status"), Mapping) else {}
    execution_status = build_hourly_verification_execution_status_7_2(
        full_hourly_solver_available=bool(source_status.get("full_hourly_solver_available", False)),
        complete_input_tables_available=bool(source_status.get("complete_input_tables_available", False)),
        climate_series_available=bool(source_status.get("climate_series_available", False)),
        reference_outputs_available=bool(source_status.get("reference_outputs_available", False)),
    )
    comparisons = []
    for row in data.get("scalar_comparisons", []) or []:
        if not isinstance(row, Mapping):
            raise ValueError("scalar_comparisons rows must be objects")
        comparisons.append(
            compare_verification_scalar_result_7_2(
                case_identifier=str(row["case_identifier"]),
                metric_id=str(row["metric_id"]),
                calculated_value=float(row["calculated_value"]),
                reference_value=float(row["reference_value"]),
                tolerance_abs=float(row["tolerance_abs"]),
            )
        )
    return {
        "audit_id": "ISO52016_PROC_7_2_HOURLY_VERIFICATION_CASES_SCAFFOLD",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.2",
        "purpose": "scaffold Clause 7.2 verification cases without running the full hourly solver",
        "scope_and_limitations": get_clause72_scope_and_limitations(),
        "requested_case_count": len(scaffolds),
        "case_scaffolds": scaffolds,
        "execution_status": execution_status,
        "scalar_comparisons": comparisons,
        "verification_passed": bool(comparisons) and all(row["pass_fail"] == "pass" for row in comparisons) and execution_status["ready_to_run"],
    }


summarize_hourly_method_verification_cases_7_2_scaffold.__doc__ = _doc(
    "Summarize Clause 7.2 verification-case scaffolds, source blockers, and optional scalar comparisons.",
    "7.2",
    "Hourly method verification cases scaffold procedure",
    "ISO52016_PROC_7_2_HOURLY_VERIFICATION_CASES_SCAFFOLD",
    "Summary = selected case scaffolds + readiness status + optional scalar comparison rows.",
    "mixed scaffold and comparison metadata",
    "tests/test_hourly_verification_cases.py::test_summary_builds_two_case_scaffolds_and_blockers",
    "The summary intentionally reports external-reference-required while the full hourly solver and complete reference inputs are absent.",
    "summarize_hourly_method_verification_cases_7_2_scaffold({'case_identifiers': ['600']})['requested_case_count']",
    "1",
)


def write_verification_scaffold_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    data = dict(_as_mapping(summary, "summary"))
    output_path = Path(output_dir)
    output_path.mkdir(parents=True, exist_ok=True)
    json_path = output_path / f"{file_stem}.json"
    md_path = output_path / f"{file_stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    blockers = data.get("execution_status", {}).get("blockers", [])
    md_path.write_text(
        "# Clause 7.2 hourly verification-case scaffold\n\n"
        f"Clause: `{data.get('clause')}`\n\n"
        f"Requested cases: `{data.get('requested_case_count')}`\n\n"
        f"Execution status: `{data.get('execution_status', {}).get('status')}`\n\n"
        f"Blockers: `{', '.join(blockers) if blockers else 'none'}`\n",
        encoding="utf-8",
    )
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_verification_scaffold_report_files.__doc__ = _doc(
    "Write JSON and Markdown files for a Clause 7.2 verification-case scaffold summary.",
    "7.2",
    "Verification scaffold report output procedure",
    "ISO52016_PROC_7_2_WRITE_SCAFFOLD_REPORT",
    "Serialize summary to JSON and write a concise Markdown status report.",
    "filesystem paths",
    "tests/test_hourly_verification_cases.py::test_write_verification_scaffold_report_files",
    "Markdown output is a concise audit status report and not a full calculation report.",
    "write_verification_scaffold_report_files({'clause': '7.2'}, '.', 'tmp')['json_report_path'].endswith('.json')",
    "True",
)
