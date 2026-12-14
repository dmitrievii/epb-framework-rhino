"""Clause 7.2 hourly-method verification runner check utilities for ISO 52016-1."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_verification_reference_digitization import (
    compare_calculated_metric_to_digitized_reference_7_2,
    get_clause72_reference_metric_value,
    list_clause72_digitized_reference_metrics,
    validate_clause72_digitized_tables,
)

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.63_hourly_method_verification_runner_clause_7_2_check"
_VALID_CASE_IDS = {"600", "640", "900", "940", "600FF", "900FF"}
_REQUIRED_CASE_IDS = ["600", "640", "900", "940", "600FF", "900FF"]


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause72_hourly_method_verification_runner_check.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2.2 to 7.2.4
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative verification procedure / validation-reference comparison scaffold

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: mixed explicit units
            Meaning: Solver-output comparison records, case readiness flags, tolerance policy, or report settings.
            Valid range: Must use explicit case identifiers, metric identifiers, values, and tolerances.
            Source: User input or upstream audited ISO 52016-1 solver outputs.
        case_identifier:
            Type: str
            Unit: dimensionless
            Meaning: Clause 7.2 / Table 27 verification case identifier.
            Valid range: 600, 640, 900, 940, 600FF, or 900FF.
            Source: ISO 52016-1 Table 27.
        metric_id:
            Type: str
            Unit: dimensionless
            Meaning: Digitized Clause 7.2 reference-output metric identifier.
            Valid range: Values returned by list_clause72_digitized_reference_metrics().
            Source: Digitized ISO 52016-1 Tables 28-34.
        calculated_value:
            Type: float
            Unit: same as selected metric
            Meaning: Solver output or externally supplied result to compare with the digitized reference value.
            Valid range: Finite numeric value.
            Source: Audited solver output, external model output, or explicit user input.
        absolute_tolerance:
            Type: float
            Unit: same as selected metric
            Meaning: Absolute pass/fail tolerance for this scalar comparison.
            Valid range: >= 0.
            Source: Explicit project tolerance policy.

    Returns:
        Type: dict[str, object]
        Unit: {returns}
        Meaning: Verification runner-check metadata, scalar comparison rows, per-case status, readiness status, summary, or report paths.

    Assumptions:
        - Reference values are taken from the package's digitized Clause 7.2 Tables 28-34 dataset.
        - This module checks supplied outputs against references; it does not itself generate full-year hourly solver inputs.
        - Final verification requires all six cases and all required reported metrics to be evaluated with an explicit tolerance policy.

    Sign convention:
        - Heating loads and needs are positive.
        - Cooling loads in signed-load metrics are negative where the digitized reference table is signed.
        - Comparison error is calculated as calculated_value - reference_value.

    Unit convention:
        - Units follow the selected metric: kWh, W, or °C.
        - No implicit unit conversion is performed.

    Applicability:
        - Applies to Clause 7.2 hourly-method verification runner checks after solver outputs have been generated or supplied explicitly.
        - Intended for pre-final verification reporting before a final all-case BESTEST-style validation claim.

    Limitations:
        - {limitations}
        - Passing one scalar or one partial case does not prove full Clause 7.2 verification.

    Raises:
        ValueError: If case identifiers, metrics, tolerances, series lengths, or readiness data are invalid.
        OSError: If report writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - clause_7_2_runner_check_partial_comparison_only

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _case_id(case_identifier: str) -> str:
    case_id = str(case_identifier)
    if case_id not in _VALID_CASE_IDS:
        raise ValueError(f"case_identifier must be one of {sorted(_VALID_CASE_IDS)}")
    return case_id


def _finite_float(value: Any, name: str) -> float:
    if not isinstance(value, (int, float)) or isinstance(value, bool):
        raise ValueError(f"{name} must be numeric")
    result = float(value)
    if result != result or result in {float("inf"), float("-inf")}:
        raise ValueError(f"{name} must be finite")
    return result


def _optional_int(value: Any, name: str) -> int | None:
    if value is None:
        return None
    if not isinstance(value, int) or isinstance(value, bool):
        raise ValueError(f"{name} must be an integer when supplied")
    return value


def _comparison_key(row: Mapping[str, Any]) -> str:
    month = row.get("month_index")
    hour = row.get("hour_index")
    suffix = ""
    if month is not None:
        suffix = f"_m{month}"
    if hour is not None:
        suffix = f"_h{hour}"
    return f"{row.get('case_identifier')}::{row.get('metric_id')}{suffix}"


def load_hourly_method_verification_runner_check_metadata() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_hourly_method_verification_runner_check_metadata.__doc__ = _doc(
    "Load Clause 7.2 verification-runner check metadata and release-gate definitions.",
    "Clause 7.2.2 to 7.2.4; Tables 27-34",
    "ISO52016_DATA_7_2_VERIFICATION_RUNNER_CHECK_METADATA",
    "metadata = JSON(runner_check_scope, required_cases, required_reference_tables, release_gates).",
    "dimensionless metadata",
    "tests/test_hourly_verification_runner_check.py::test_metadata_loads_required_cases_and_tables",
    "Metadata are routing/check records only; they are not a full verification execution.",
    "load_hourly_method_verification_runner_check_metadata()['clause']",
    "'7.2'",
)


def build_clause72_runner_metric_comparison_row(*, case_identifier: str, metric_id: str, calculated_value: float, absolute_tolerance: float, month_index: int | None = None, hour_index: int | None = None, source: str = "explicit_solver_output") -> dict[str, Any]:
    case_id = _case_id(case_identifier)
    metric = str(metric_id)
    if metric not in list_clause72_digitized_reference_metrics():
        raise ValueError("metric_id is not available in the digitized Clause 7.2 reference dataset")
    tolerance = _finite_float(absolute_tolerance, "absolute_tolerance")
    if tolerance < 0:
        raise ValueError("absolute_tolerance must be non-negative")
    calculated = _finite_float(calculated_value, "calculated_value")
    month = _optional_int(month_index, "month_index")
    hour = _optional_int(hour_index, "hour_index")
    if not isinstance(source, str) or not source:
        raise ValueError("source must be a non-empty string")
    comparison = compare_calculated_metric_to_digitized_reference_7_2(
        case_identifier=case_id,
        metric_id=metric,
        calculated_value=calculated,
        absolute_tolerance=tolerance,
        month_index=month,
        hour_index=hour,
    )
    comparison["audit_id"] = "ISO52016_PROC_7_2_RUNNER_METRIC_COMPARISON_ROW"
    comparison["source"] = source
    comparison["comparison_key"] = _comparison_key(comparison)
    return comparison


build_clause72_runner_metric_comparison_row.__doc__ = _doc(
    "Build one Clause 7.2 runner comparison row from a calculated scalar and the digitized reference value.",
    "Tables 28-34",
    "ISO52016_PROC_7_2_RUNNER_METRIC_COMPARISON_ROW",
    "reference = reference_table[case, metric, optional month/hour]; error = calculated - reference; pass if |error| <= tolerance.",
    "same unit as selected metric",
    "tests/test_hourly_verification_runner_check.py::test_metric_comparison_row_passes_against_digitized_reference",
    "Only one scalar comparison is checked; this is not an all-case verification result.",
    "build_clause72_runner_metric_comparison_row(case_identifier='600', metric_id='annual_heating_need_kwh', calculated_value=5133, absolute_tolerance=0)['pass_fail']",
    "'pass'",
)


def build_clause72_runner_series_comparison_rows(*, case_identifier: str, metric_id: str, calculated_values: Sequence[float], absolute_tolerance: float, index_kind: str, source: str = "explicit_solver_output_series") -> list[dict[str, Any]]:
    if isinstance(calculated_values, (str, bytes)) or not isinstance(calculated_values, Sequence):
        raise ValueError("calculated_values must be a sequence of numbers")
    kind = str(index_kind)
    if kind not in {"month", "hour"}:
        raise ValueError("index_kind must be 'month' or 'hour'")
    expected_length = 12 if kind == "month" else 24
    if len(calculated_values) != expected_length:
        raise ValueError(f"calculated_values must contain {expected_length} values for {kind} comparisons")
    rows: list[dict[str, Any]] = []
    for i, value in enumerate(calculated_values, start=1):
        rows.append(
            build_clause72_runner_metric_comparison_row(
                case_identifier=case_identifier,
                metric_id=metric_id,
                calculated_value=_finite_float(value, f"calculated_values[{i - 1}]"),
                absolute_tolerance=absolute_tolerance,
                month_index=i if kind == "month" else None,
                hour_index=i if kind == "hour" else None,
                source=source,
            )
        )
    return rows


build_clause72_runner_series_comparison_rows.__doc__ = _doc(
    "Build month-by-month or hour-by-hour Clause 7.2 comparison rows from a calculated result series.",
    "Tables 28-34",
    "ISO52016_PROC_7_2_RUNNER_SERIES_COMPARISON_ROWS",
    "rows[i] = scalar comparison(case, metric, calculated_values[i], tolerance, month/hour = i + 1).",
    "same unit as selected metric series",
    "tests/test_hourly_verification_runner_check.py::test_series_comparison_rows_for_monthly_heating",
    "The function only compares one metric series for one case; it does not execute the solver.",
    "len(build_clause72_runner_series_comparison_rows(case_identifier='600', metric_id='monthly_heating_need_kwh', calculated_values=[1005,849,636,358,154,63,6,11,95,375,644,938], absolute_tolerance=0, index_kind='month'))",
    "12",
)


def build_clause72_case_verification_check(*, case_identifier: str, comparison_rows: Sequence[Mapping[str, Any]], solver_execution_status: str = "solver_outputs_supplied_explicitly", required_metrics_complete: bool = False, comments: str | None = None) -> dict[str, Any]:
    case_id = _case_id(case_identifier)
    if isinstance(comparison_rows, (str, bytes)) or not isinstance(comparison_rows, Sequence):
        raise ValueError("comparison_rows must be a sequence of comparison mappings")
    rows = [dict(_as_mapping(row, "comparison_row")) for row in comparison_rows]
    if not rows:
        raise ValueError("comparison_rows must not be empty")
    for row in rows:
        if row.get("case_identifier") != case_id:
            raise ValueError("all comparison rows must match case_identifier")
        if row.get("pass_fail") not in {"pass", "fail"}:
            raise ValueError("comparison rows must contain pass_fail equal to 'pass' or 'fail'")
    if not isinstance(solver_execution_status, str) or not solver_execution_status:
        raise ValueError("solver_execution_status must be a non-empty string")
    failures = [row for row in rows if row["pass_fail"] == "fail"]
    status = "passed_for_supplied_metrics" if not failures else "failed_for_supplied_metrics"
    if not required_metrics_complete:
        status += "_not_full_case_verification"
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE_VERIFICATION_CHECK",
        "case_identifier": case_id,
        "solver_execution_status": solver_execution_status,
        "comparison_count": len(rows),
        "passed_count": len(rows) - len(failures),
        "failed_count": len(failures),
        "all_supplied_comparisons_passed": not failures,
        "required_metrics_complete": bool(required_metrics_complete),
        "comparison_rows": rows,
        "status": status,
        "comments": comments or "Partial case check unless all required Clause 7.2 metrics are present.",
    }


build_clause72_case_verification_check.__doc__ = _doc(
    "Build a per-case Clause 7.2 verification check from supplied comparison rows.",
    "Clause 7.2.3 Table 27 and Clause 7.2.4 Tables 28-34",
    "ISO52016_PROC_7_2_CASE_VERIFICATION_CHECK",
    "case_status = aggregate(pass/fail rows, required_metrics_complete flag).",
    "dimensionless pass/fail metadata",
    "tests/test_hourly_verification_runner_check.py::test_case_check_marks_partial_not_full_case_verification",
    "A case is not treated as fully verified unless required_metrics_complete is true.",
    "build_clause72_case_verification_check(case_identifier='600', comparison_rows=[build_clause72_runner_metric_comparison_row(case_identifier='600', metric_id='annual_heating_need_kwh', calculated_value=5133, absolute_tolerance=0)])['all_supplied_comparisons_passed']",
    "True",
)


def assess_clause72_runner_readiness(*, case_checks: Sequence[Mapping[str, Any]], readiness_flags: Mapping[str, Any] | None = None) -> dict[str, Any]:
    if isinstance(case_checks, (str, bytes)) or not isinstance(case_checks, Sequence):
        raise ValueError("case_checks must be a sequence")
    checks = [dict(_as_mapping(check, "case_check")) for check in case_checks]
    if not checks:
        raise ValueError("case_checks must not be empty")
    flags = dict(readiness_flags or {})
    defaulted = {
        "complete_hourly_input_data_available": bool(flags.get("complete_hourly_input_data_available", False)),
        "all_six_cases_executed_end_to_end": bool(flags.get("all_six_cases_executed_end_to_end", False)),
        "all_required_metrics_compared": bool(flags.get("all_required_metrics_compared", False)),
        "explicit_tolerance_policy_defined": bool(flags.get("explicit_tolerance_policy_defined", False)),
        "solver_outputs_generated_by_package": bool(flags.get("solver_outputs_generated_by_package", False)),
    }
    covered_cases = sorted({str(check.get("case_identifier")) for check in checks})
    missing_cases = [case_id for case_id in _REQUIRED_CASE_IDS if case_id not in covered_cases]
    supplied_failures = sum(int(check.get("failed_count", 0)) for check in checks)
    partial_case_checks = [check.get("case_identifier") for check in checks if not bool(check.get("required_metrics_complete"))]
    blockers: list[str] = []
    if missing_cases:
        blockers.append("not_all_six_clause_7_2_cases_are_checked")
    if supplied_failures:
        blockers.append("one_or_more_supplied_comparisons_failed")
    if partial_case_checks:
        blockers.append("one_or_more_cases_have_only_partial_metric_coverage")
    for flag, value in defaulted.items():
        if not value:
            blockers.append(f"readiness_flag_false:{flag}")
    verification_passed = not blockers
    return {
        "audit_id": "ISO52016_PROC_7_2_RUNNER_READINESS_ASSESSMENT",
        "covered_case_identifiers": covered_cases,
        "missing_case_identifiers": missing_cases,
        "case_check_count": len(checks),
        "supplied_failure_count": supplied_failures,
        "partial_case_checks": partial_case_checks,
        "readiness_flags": defaulted,
        "release_blockers": blockers,
        "verification_passed": verification_passed,
        "status": "all_case_checks_ready_and_passed" if verification_passed else "verification_runner_check_completed_with_release_blockers",
    }


assess_clause72_runner_readiness.__doc__ = _doc(
    "Assess whether the supplied Clause 7.2 case checks are sufficient for an end-to-end verification claim.",
    "Clause 7.2.2 to 7.2.4; Tables 27-34",
    "ISO52016_PROC_7_2_RUNNER_READINESS_ASSESSMENT",
    "verification_passed = all six cases covered AND all required metrics complete AND all comparisons pass AND readiness flags true.",
    "dimensionless readiness status",
    "tests/test_hourly_verification_runner_check.py::test_readiness_reports_release_blockers_for_partial_case_set",
    "The assessment depends on caller-supplied flags for complete input data and end-to-end solver execution.",
    "assess_clause72_runner_readiness(case_checks=[build_clause72_case_verification_check(case_identifier='600', comparison_rows=[build_clause72_runner_metric_comparison_row(case_identifier='600', metric_id='annual_heating_need_kwh', calculated_value=5133, absolute_tolerance=0)])])['verification_passed']",
    "False",
)


def summarize_hourly_method_verification_runner_clause_7_2_check(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    data = dict(input_data or {})
    metadata = load_hourly_method_verification_runner_check_metadata()
    rows: list[dict[str, Any]] = []
    for raw in data.get("comparison_rows", []) or []:
        raw_map = _as_mapping(raw, "comparison_row")
        rows.append(
            build_clause72_runner_metric_comparison_row(
                case_identifier=str(raw_map["case_identifier"]),
                metric_id=str(raw_map["metric_id"]),
                calculated_value=_finite_float(raw_map["calculated_value"], "comparison_row.calculated_value"),
                absolute_tolerance=_finite_float(raw_map["absolute_tolerance"], "comparison_row.absolute_tolerance"),
                month_index=raw_map.get("month_index"),
                hour_index=raw_map.get("hour_index"),
                source=str(raw_map.get("source", "explicit_solver_output")),
            )
        )
    for raw_series in data.get("series_comparisons", []) or []:
        series_map = _as_mapping(raw_series, "series_comparison")
        rows.extend(
            build_clause72_runner_series_comparison_rows(
                case_identifier=str(series_map["case_identifier"]),
                metric_id=str(series_map["metric_id"]),
                calculated_values=series_map["calculated_values"],
                absolute_tolerance=_finite_float(series_map["absolute_tolerance"], "series_comparison.absolute_tolerance"),
                index_kind=str(series_map["index_kind"]),
                source=str(series_map.get("source", "explicit_solver_output_series")),
            )
        )
    if not rows:
        # Provide a harmless reference-dataset structural precheck when no solver values are supplied.
        reference_validation = validate_clause72_digitized_tables()
        return {
            "audit_id": "ISO52016_PROC_7_2_VERIFICATION_RUNNER_CHECK_SUMMARY",
            "standard": STANDARD_NAME,
            "version": STANDARD_VERSION,
            "package_version": PACKAGE_VERSION,
            "clause": "7.2",
            "metadata": metadata,
            "reference_table_validation": reference_validation,
            "case_checks": [],
            "readiness": {
                "verification_passed": False,
                "status": "no_solver_outputs_supplied_for_runner_check",
                "release_blockers": ["no_solver_output_comparison_rows_supplied"],
            },
            "verification_passed": False,
            "status": "runner_check_metadata_ready_no_solver_outputs_supplied",
        }
    rows_by_case: dict[str, list[dict[str, Any]]] = {}
    for row in rows:
        rows_by_case.setdefault(str(row["case_identifier"]), []).append(row)
    requested_complete_cases = set(str(x) for x in data.get("required_metrics_complete_case_identifiers", []) or [])
    case_checks = [
        build_clause72_case_verification_check(
            case_identifier=case_id,
            comparison_rows=case_rows,
            solver_execution_status=str(data.get("solver_execution_status", "solver_outputs_supplied_explicitly")),
            required_metrics_complete=case_id in requested_complete_cases,
        )
        for case_id, case_rows in sorted(rows_by_case.items())
    ]
    readiness = assess_clause72_runner_readiness(case_checks=case_checks, readiness_flags=data.get("readiness_flags", {}))
    reference_validation = validate_clause72_digitized_tables()
    return {
        "audit_id": "ISO52016_PROC_7_2_VERIFICATION_RUNNER_CHECK_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "7.2",
        "metadata": metadata,
        "reference_table_validation": reference_validation,
        "comparison_row_count": len(rows),
        "case_checks": case_checks,
        "readiness": readiness,
        "verification_passed": bool(readiness["verification_passed"]),
        "status": "clause_7_2_runner_check_passed_for_all_required_cases" if readiness["verification_passed"] else "clause_7_2_runner_check_completed_without_final_verification_claim",
    }


summarize_hourly_method_verification_runner_clause_7_2_check.__doc__ = _doc(
    "Summarize a Clause 7.2 verification-runner check using supplied solver-output comparison rows.",
    "Clause 7.2.2 to 7.2.4; Tables 27-34",
    "ISO52016_PROC_7_2_VERIFICATION_RUNNER_CHECK_SUMMARY",
    "summary = reference-table structural check + comparison rows grouped by case + readiness gate assessment.",
    "mixed verification metadata and pass/fail rows",
    "tests/test_hourly_verification_runner_check.py::test_summary_builds_partial_runner_check",
    "A summary without all six cases and complete metric coverage remains blocked from final verification.",
    "summarize_hourly_method_verification_runner_clause_7_2_check({'comparison_rows':[{'case_identifier':'600','metric_id':'annual_heating_need_kwh','calculated_value':5133,'absolute_tolerance':0}]})['verification_passed']",
    "False",
)


def write_hourly_verification_runner_check_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    payload = dict(_as_mapping(summary, "summary"))
    if not isinstance(file_stem, str) or not file_stem:
        raise ValueError("file_stem must be a non-empty string")
    target_dir = Path(output_dir)
    target_dir.mkdir(parents=True, exist_ok=True)
    json_path = target_dir / f"{file_stem}.json"
    md_path = target_dir / f"{file_stem}.md"
    json_path.write_text(json.dumps(payload, indent=2, ensure_ascii=False), encoding="utf-8")
    readiness = payload.get("readiness", {}) if isinstance(payload.get("readiness"), Mapping) else {}
    blockers = readiness.get("release_blockers", []) if isinstance(readiness.get("release_blockers", []), list) else []
    md = [
        "# ISO 52016-1 Clause 7.2 hourly-method verification runner check",
        "",
        f"Package version: `{payload.get('package_version')}`",
        f"Clause: `{payload.get('clause')}`",
        f"Comparison rows: `{payload.get('comparison_row_count', 0)}`",
        f"Case checks: `{len(payload.get('case_checks', []))}`",
        f"Verification passed: `{payload.get('verification_passed')}`",
        f"Status: `{payload.get('status')}`",
        "",
        "Release blockers:",
    ]
    md.extend(f"- {item}" for item in blockers)
    md.append("")
    md.append("This report is a technical runner check. It is not legal compliance certification.")
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_hourly_verification_runner_check_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for a Clause 7.2 verification-runner check summary.",
    "Clause 7.2.4 verification reporting route",
    "ISO52016_PROC_7_2_WRITE_VERIFICATION_RUNNER_CHECK_REPORT",
    "report_files = serialize(summary) as JSON and Markdown.",
    "filesystem paths",
    "tests/test_hourly_verification_runner_check.py::test_write_runner_check_report_files",
    "Markdown output is a runner-check report, not a final legal compliance statement.",
    "write_hourly_verification_runner_check_report_files({'package_version':'x','clause':'7.2','verification_passed':False}, '.', 'tmp')['json'].endswith('.json')",
    "True",
)
