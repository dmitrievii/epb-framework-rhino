"""Clause 7.2 case 600 execution-trial utilities for ISO 52016-1."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_verification_reference_digitization import (
    build_clause72_case_reference_dataset,
    get_clause72_reference_metric_value,
    validate_clause72_digitized_tables,
)
from .hourly_verification_runner_check import (
    build_clause72_case_verification_check,
    build_clause72_runner_metric_comparison_row,
    build_clause72_runner_series_comparison_rows,
)

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.64_clause_7_2_end_to_end_case_600_execution_trial"
CASE_ID = "600"

_SCALAR_METRICS = [
    "annual_heating_need_kwh",
    "annual_cooling_need_kwh",
    "annual_average_operative_temperature_c",
    "heating_peak_kwh",
    "cooling_peak_kwh",
]
_MONTHLY_METRICS = [
    "monthly_heating_need_kwh",
    "monthly_cooling_need_kwh",
    "monthly_average_operative_temperature_c",
]
_HOURLY_METRICS = [
    "january_4_hourly_signed_load_w",
]
_REQUIRED_DIGITIZED_CASE600_METRICS = _SCALAR_METRICS + _MONTHLY_METRICS + _HOURLY_METRICS


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause72_case600_execution_trial.json"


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
        Normative status: normative verification procedure / case-execution trial scaffold

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: mixed explicit units
            Meaning: Case 600 solver outputs, tolerance policy, readiness flags, and report settings.
            Valid range: Must use explicit metric identifiers, values, tolerances, and source labels.
            Source: User input or upstream audited ISO 52016-1 hourly solver outputs.
        solver_outputs:
            Type: dict[str, object]
            Unit: mixed explicit units
            Meaning: Case 600 calculated outputs to compare against digitized Tables 28-34 reference values.
            Valid range: Metric keys from required_case600_digitized_metrics_7_2().
            Source: Upstream package solver output or explicit external output.
        tolerance_policy:
            Type: dict[str, float]
            Unit: same as each selected metric
            Meaning: Absolute tolerance per metric identifier.
            Valid range: Non-negative finite numbers for every compared metric.
            Source: Explicit project validation policy.
        readiness_flags:
            Type: dict[str, bool]
            Unit: dimensionless
            Meaning: Explicit release-gate flags for case execution and full Clause 7.2 verification.
            Valid range: Boolean values.
            Source: Project validation workflow.

    Returns:
        Type: dict[str, object]
        Unit: {returns}
        Meaning: Case 600 manifest, comparison rows, readiness status, execution-trial summary, or report file paths.

    Assumptions:
        - Case 600 uses the lightweight, continuously controlled verification case from Clause 7.2 Table 27.
        - Reference values are taken from the package's digitized Tables 28-34 dataset.
        - July 27 hourly outputs required by Clause 7.2 remain explicitly gated because the current digitized text package does not contain those hourly reference values.

    Sign convention:
        - Heating needs and loads are positive.
        - Cooling needs are positive after load-to-need postprocessing.
        - January 4 signed-load values use the package convention where cooling load values are negative.
        - Comparison error is calculated as calculated_value - reference_value.

    Unit convention:
        - Units are explicit in metric names: kWh, W, or °C.
        - No implicit unit conversion is performed.

    Applicability:
        - Applies to a controlled end-to-end execution trial for Clause 7.2 case 600 only.
        - Intended to test the runner path before all six Clause 7.2 verification cases are claimed.

    Limitations:
        - {limitations}
        - Passing case 600 does not prove full Clause 7.2 verification for all six cases.

    Raises:
        ValueError: If solver outputs, tolerance values, metric identifiers, source labels, or readiness flags are invalid.
        OSError: If report writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - clause_7_2_case_600_execution_trial_only

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _finite_float(value: Any, name: str) -> float:
    if not isinstance(value, (int, float)) or isinstance(value, bool):
        raise ValueError(f"{name} must be numeric")
    result = float(value)
    if result != result or result in {float("inf"), float("-inf")}:
        raise ValueError(f"{name} must be finite")
    return result


def _metric_tolerance(tolerance_policy: Mapping[str, Any], metric_id: str) -> float:
    if metric_id not in tolerance_policy:
        raise ValueError(f"tolerance_policy must contain an explicit tolerance for {metric_id}")
    tolerance = _finite_float(tolerance_policy[metric_id], f"tolerance_policy.{metric_id}")
    if tolerance < 0:
        raise ValueError(f"tolerance_policy.{metric_id} must be non-negative")
    return tolerance


def _sequence(value: Any, name: str, expected_length: int) -> list[float]:
    if isinstance(value, (str, bytes)) or not isinstance(value, Sequence):
        raise ValueError(f"{name} must be a sequence")
    if len(value) != expected_length:
        raise ValueError(f"{name} must contain {expected_length} values")
    return [_finite_float(v, f"{name}[{i}]") for i, v in enumerate(value)]


def load_clause72_case600_execution_trial_metadata() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_clause72_case600_execution_trial_metadata.__doc__ = _doc(
    "Load Clause 7.2 case 600 execution-trial metadata and release-gate definitions.",
    "Clause 7.2.2 to 7.2.4; Tables 27-34",
    "ISO52016_DATA_7_2_CASE600_EXECUTION_TRIAL_METADATA",
    "metadata = JSON(case_id, required_metrics, source_tables, release_gates).",
    "dimensionless metadata",
    "tests/test_hourly_verification_case600_execution_trial.py::test_metadata_loads_case600_release_gates",
    "Metadata do not execute the hourly solver and do not prove verification.",
    "load_clause72_case600_execution_trial_metadata()['case_identifier']",
    "'600'",
)


def required_case600_digitized_metrics_7_2() -> list[str]:
    return list(_REQUIRED_DIGITIZED_CASE600_METRICS)


required_case600_digitized_metrics_7_2.__doc__ = _doc(
    "Return the digitized Clause 7.2 metric identifiers required for the case 600 execution trial.",
    "Tables 28-34",
    "ISO52016_PROC_7_2_CASE600_REQUIRED_METRICS",
    "metrics = scalar_metrics + monthly_metrics + hourly_january_4_metrics available for case 600.",
    "dimensionless metric identifiers",
    "tests/test_hourly_verification_case600_execution_trial.py::test_required_metrics_include_monthly_and_hourly_outputs",
    "July 27 hourly metrics are not listed because they are not digitized in the current reference-table package.",
    "'annual_heating_need_kwh' in required_case600_digitized_metrics_7_2()",
    "True",
)


def build_case600_reference_output_template_7_2() -> dict[str, Any]:
    dataset = build_clause72_case_reference_dataset(CASE_ID)
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_REFERENCE_OUTPUT_TEMPLATE",
        "case_identifier": CASE_ID,
        "source_tables": dataset["source_tables"],
        "metrics": dataset["metrics"],
        "metric_status": "digitized_reference_values_available_for_case_600_tables_28_31_33",
        "july_27_status": "external_reference_required_or_not_digitized_in_current_package",
    }


build_case600_reference_output_template_7_2.__doc__ = _doc(
    "Build a solver-output template for Clause 7.2 case 600 using digitized reference metric keys and units.",
    "Tables 28-31 and 33",
    "ISO52016_PROC_7_2_CASE600_REFERENCE_OUTPUT_TEMPLATE",
    "template = digitized_reference_dataset(case 600) with metric keys preserved for solver-output mapping.",
    "mixed kWh, W, and °C template values",
    "tests/test_hourly_verification_case600_execution_trial.py::test_reference_output_template_contains_case600_annual_heating",
    "The template is a mapping aid; using reference values as calculated outputs is only a smoke check, not solver verification.",
    "build_case600_reference_output_template_7_2()['metrics']['annual_heating_need_kwh']",
    "5133",
)


def build_case600_metric_comparison_rows_7_2(*, solver_outputs: Mapping[str, Any], tolerance_policy: Mapping[str, Any], source: str = "case_600_solver_output") -> list[dict[str, Any]]:
    outputs = _as_mapping(solver_outputs, "solver_outputs")
    policy = _as_mapping(tolerance_policy, "tolerance_policy")
    if not isinstance(source, str) or not source:
        raise ValueError("source must be a non-empty string")
    rows: list[dict[str, Any]] = []
    for metric_id in _SCALAR_METRICS:
        if metric_id in outputs:
            rows.append(
                build_clause72_runner_metric_comparison_row(
                    case_identifier=CASE_ID,
                    metric_id=metric_id,
                    calculated_value=_finite_float(outputs[metric_id], f"solver_outputs.{metric_id}"),
                    absolute_tolerance=_metric_tolerance(policy, metric_id),
                    source=source,
                )
            )
    for metric_id in _MONTHLY_METRICS:
        if metric_id in outputs:
            rows.extend(
                build_clause72_runner_series_comparison_rows(
                    case_identifier=CASE_ID,
                    metric_id=metric_id,
                    calculated_values=_sequence(outputs[metric_id], f"solver_outputs.{metric_id}", 12),
                    absolute_tolerance=_metric_tolerance(policy, metric_id),
                    index_kind="month",
                    source=source,
                )
            )
    for metric_id in _HOURLY_METRICS:
        if metric_id in outputs:
            rows.extend(
                build_clause72_runner_series_comparison_rows(
                    case_identifier=CASE_ID,
                    metric_id=metric_id,
                    calculated_values=_sequence(outputs[metric_id], f"solver_outputs.{metric_id}", 24),
                    absolute_tolerance=_metric_tolerance(policy, metric_id),
                    index_kind="hour",
                    source=source,
                )
            )
    if not rows:
        raise ValueError("solver_outputs must contain at least one supported case 600 metric")
    return rows


build_case600_metric_comparison_rows_7_2.__doc__ = _doc(
    "Build all available case 600 comparison rows from supplied solver outputs and explicit tolerances.",
    "Tables 28-31 and 33",
    "ISO52016_PROC_7_2_CASE600_METRIC_COMPARISON_ROWS",
    "rows = compare each supplied scalar, monthly, or hourly case 600 metric with the digitized reference value.",
    "same unit as each compared metric",
    "tests/test_hourly_verification_case600_execution_trial.py::test_reference_value_case600_outputs_pass_all_available_comparisons",
    "Only supplied metrics are compared; missing metrics remain release blockers.",
    "len(build_case600_metric_comparison_rows_7_2(solver_outputs={'annual_heating_need_kwh':5133}, tolerance_policy={'annual_heating_need_kwh':0}))",
    "1",
)


def assess_case600_execution_trial_readiness_7_2(*, comparison_rows: Sequence[Mapping[str, Any]], compared_metric_ids: Sequence[str], readiness_flags: Mapping[str, Any] | None = None) -> dict[str, Any]:
    if isinstance(comparison_rows, (str, bytes)) or not isinstance(comparison_rows, Sequence):
        raise ValueError("comparison_rows must be a sequence")
    rows = [dict(_as_mapping(row, "comparison_row")) for row in comparison_rows]
    if not rows:
        raise ValueError("comparison_rows must not be empty")
    if isinstance(compared_metric_ids, (str, bytes)) or not isinstance(compared_metric_ids, Sequence):
        raise ValueError("compared_metric_ids must be a sequence")
    compared = sorted({str(metric) for metric in compared_metric_ids})
    required = set(required_case600_digitized_metrics_7_2())
    missing_metrics = sorted(required - set(compared))
    failures = [row for row in rows if row.get("pass_fail") != "pass"]
    non_solver_sources = [str(row.get("source", "")) for row in rows if "not_solver_generated" in str(row.get("source", "")) or "reference_self_check" in str(row.get("source", ""))]
    flags = dict(readiness_flags or {})
    readiness = {
        "case_600_executed_end_to_end_by_package": bool(flags.get("case_600_executed_end_to_end_by_package", False)),
        "complete_case_600_hourly_input_data_available": bool(flags.get("complete_case_600_hourly_input_data_available", False)),
        "solver_outputs_generated_by_package": bool(flags.get("solver_outputs_generated_by_package", False)),
        "explicit_tolerance_policy_defined": bool(flags.get("explicit_tolerance_policy_defined", False)),
        "all_digitized_case_600_metrics_compared": not missing_metrics,
        "july_27_hourly_outputs_available": bool(flags.get("july_27_hourly_outputs_available", False)),
        "remaining_five_clause72_cases_executed": bool(flags.get("remaining_five_clause72_cases_executed", False)),
    }
    blockers: list[str] = []
    if failures:
        blockers.append("one_or_more_case_600_comparisons_failed")
    if non_solver_sources:
        blockers.append("comparison_rows_are_reference_self_check_not_solver_generated")
    if missing_metrics:
        blockers.append("not_all_digitized_case_600_metrics_compared")
    for flag_name in [
        "case_600_executed_end_to_end_by_package",
        "complete_case_600_hourly_input_data_available",
        "solver_outputs_generated_by_package",
        "explicit_tolerance_policy_defined",
    ]:
        if not readiness[flag_name]:
            blockers.append(f"case_600_trial_flag_false:{flag_name}")
    full_clause72_blockers: list[str] = []
    if not readiness["july_27_hourly_outputs_available"]:
        full_clause72_blockers.append("july_27_hourly_outputs_not_available_in_current_trial")
    if not readiness["remaining_five_clause72_cases_executed"]:
        full_clause72_blockers.append("remaining_cases_640_900_940_600FF_900FF_not_executed")
    case600_trial_passed = not failures and not non_solver_sources and not missing_metrics and all(
        readiness[flag_name]
        for flag_name in [
            "case_600_executed_end_to_end_by_package",
            "complete_case_600_hourly_input_data_available",
            "solver_outputs_generated_by_package",
            "explicit_tolerance_policy_defined",
        ]
    )
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_EXECUTION_TRIAL_READINESS",
        "case_identifier": CASE_ID,
        "comparison_count": len(rows),
        "failed_comparison_count": len(failures),
        "non_solver_generated_source_count": len(non_solver_sources),
        "compared_metric_ids": compared,
        "missing_digitized_metric_ids": missing_metrics,
        "readiness_flags": readiness,
        "case600_release_blockers": blockers,
        "full_clause72_release_blockers": full_clause72_blockers,
        "case600_trial_passed": case600_trial_passed,
        "full_clause72_verification_passed": False,
        "status": "case_600_trial_passed_full_clause72_still_blocked" if case600_trial_passed else "case_600_execution_trial_completed_with_release_blockers",
    }


assess_case600_execution_trial_readiness_7_2.__doc__ = _doc(
    "Assess whether the supplied case 600 execution trial is sufficient for a case-600-only trial pass.",
    "Clause 7.2.2 to 7.2.4; Tables 27-34",
    "ISO52016_PROC_7_2_CASE600_EXECUTION_TRIAL_READINESS",
    "case600_trial_passed = all supplied comparisons pass AND all digitized metrics compared AND case600 readiness flags are true.",
    "dimensionless readiness status",
    "tests/test_hourly_verification_case600_execution_trial.py::test_readiness_separates_case600_trial_from_full_clause72_verification",
    "Full Clause 7.2 remains blocked until remaining cases and July 27 outputs are handled.",
    "assess_case600_execution_trial_readiness_7_2(comparison_rows=[{'pass_fail':'pass'}], compared_metric_ids=['annual_heating_need_kwh'])['case600_trial_passed']",
    "False",
)


def summarize_clause72_case600_execution_trial(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    data = dict(input_data or {})
    metadata = load_clause72_case600_execution_trial_metadata()
    reference_validation = validate_clause72_digitized_tables()
    reference_template = build_case600_reference_output_template_7_2()
    solver_outputs_raw = data.get("solver_outputs")
    if solver_outputs_raw is None:
        return {
            "audit_id": "ISO52016_PROC_7_2_CASE600_EXECUTION_TRIAL_SUMMARY",
            "standard": STANDARD_NAME,
            "version": STANDARD_VERSION,
            "package_version": PACKAGE_VERSION,
            "clause": "7.2",
            "case_identifier": CASE_ID,
            "metadata": metadata,
            "reference_table_validation": reference_validation,
            "case600_reference_template": reference_template,
            "comparison_rows": [],
            "case_check": None,
            "readiness": {
                "case600_trial_passed": False,
                "full_clause72_verification_passed": False,
                "status": "no_case_600_solver_outputs_supplied",
                "case600_release_blockers": ["no_solver_outputs_supplied"],
                "full_clause72_release_blockers": ["remaining_cases_640_900_940_600FF_900FF_not_executed"],
            },
            "verification_passed": False,
            "status": "case_600_execution_trial_metadata_ready_no_solver_outputs_supplied",
        }
    solver_outputs = _as_mapping(solver_outputs_raw, "solver_outputs")
    tolerance_policy = _as_mapping(data.get("tolerance_policy", {}), "tolerance_policy")
    source = str(data.get("source", "case_600_solver_output"))
    rows = build_case600_metric_comparison_rows_7_2(solver_outputs=solver_outputs, tolerance_policy=tolerance_policy, source=source)
    compared_metric_ids = [metric_id for metric_id in _REQUIRED_DIGITIZED_CASE600_METRICS if metric_id in solver_outputs]
    required_metrics_complete = set(compared_metric_ids) == set(_REQUIRED_DIGITIZED_CASE600_METRICS)
    case_check = build_clause72_case_verification_check(
        case_identifier=CASE_ID,
        comparison_rows=rows,
        solver_execution_status=str(data.get("solver_execution_status", "case_600_execution_trial_outputs_supplied")),
        required_metrics_complete=required_metrics_complete,
        comments="Case 600 execution trial only; remaining Clause 7.2 cases are separate release gates.",
    )
    readiness = assess_case600_execution_trial_readiness_7_2(
        comparison_rows=rows,
        compared_metric_ids=compared_metric_ids,
        readiness_flags=data.get("readiness_flags", {}),
    )
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_EXECUTION_TRIAL_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "7.2",
        "case_identifier": CASE_ID,
        "metadata": metadata,
        "reference_table_validation": reference_validation,
        "case600_reference_template": reference_template,
        "comparison_row_count": len(rows),
        "comparison_rows": rows,
        "case_check": case_check,
        "readiness": readiness,
        "case600_trial_passed": bool(readiness["case600_trial_passed"]),
        "verification_passed": False,
        "status": "case_600_execution_trial_passed_full_clause72_still_blocked" if readiness["case600_trial_passed"] else "case_600_execution_trial_completed_without_final_verification_claim",
    }


summarize_clause72_case600_execution_trial.__doc__ = _doc(
    "Summarize a controlled Clause 7.2 case 600 execution trial against digitized reference outputs.",
    "Clause 7.2.2 to 7.2.4; Tables 27-34",
    "ISO52016_PROC_7_2_CASE600_EXECUTION_TRIAL_SUMMARY",
    "summary = reference validation + case600 comparison rows + case check + readiness gates.",
    "mixed verification metadata and pass/fail rows",
    "tests/test_hourly_verification_case600_execution_trial.py::test_summary_with_reference_smoke_outputs_passes_case600_but_not_full_clause72",
    "The summary never sets full Clause 7.2 verification_passed true in this version.",
    "summarize_clause72_case600_execution_trial()['readiness']['case600_trial_passed']",
    "False",
)


def case600_reference_smoke_solver_outputs_7_2() -> dict[str, Any]:
    metrics = build_case600_reference_output_template_7_2()["metrics"]
    return {metric_id: metrics[metric_id] for metric_id in _REQUIRED_DIGITIZED_CASE600_METRICS}


case600_reference_smoke_solver_outputs_7_2.__doc__ = _doc(
    "Return case 600 reference values in solver-output shape for runner smoke testing only.",
    "Tables 28-31 and 33",
    "ISO52016_PROC_7_2_CASE600_REFERENCE_SMOKE_OUTPUTS",
    "smoke_outputs[metric] = digitized_reference(case 600, metric).",
    "kWh, W, and °C reference-shaped values",
    "tests/test_hourly_verification_case600_execution_trial.py::test_reference_smoke_outputs_have_all_required_metrics",
    "These are not solver-generated outputs and must not be used as proof of end-to-end verification.",
    "case600_reference_smoke_solver_outputs_7_2()['annual_heating_need_kwh']",
    "5133",
)


def build_case600_zero_tolerance_policy_for_smoke_test_7_2() -> dict[str, float]:
    return {metric_id: 0.0 for metric_id in _REQUIRED_DIGITIZED_CASE600_METRICS}


build_case600_zero_tolerance_policy_for_smoke_test_7_2.__doc__ = _doc(
    "Return an explicit zero-tolerance policy for case 600 reference-value smoke tests.",
    "Tables 28-31 and 33",
    "ISO52016_PROC_7_2_CASE600_ZERO_TOLERANCE_POLICY",
    "policy[metric] = 0.0 for each digitized case 600 metric.",
    "same unit as each metric",
    "tests/test_hourly_verification_case600_execution_trial.py::test_zero_tolerance_policy_contains_all_required_metrics",
    "This policy is for exact self-checks of digitized data; final validation tolerances require project approval.",
    "build_case600_zero_tolerance_policy_for_smoke_test_7_2()['annual_heating_need_kwh']",
    "0.0",
)


def write_case600_execution_trial_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    payload = dict(_as_mapping(summary, "summary"))
    if not isinstance(file_stem, str) or not file_stem:
        raise ValueError("file_stem must be a non-empty string")
    target_dir = Path(output_dir)
    target_dir.mkdir(parents=True, exist_ok=True)
    json_path = target_dir / f"{file_stem}.json"
    md_path = target_dir / f"{file_stem}.md"
    json_path.write_text(json.dumps(payload, indent=2, ensure_ascii=False), encoding="utf-8")
    readiness = payload.get("readiness", {}) if isinstance(payload.get("readiness"), Mapping) else {}
    case_blockers = readiness.get("case600_release_blockers", []) if isinstance(readiness.get("case600_release_blockers", []), list) else []
    full_blockers = readiness.get("full_clause72_release_blockers", []) if isinstance(readiness.get("full_clause72_release_blockers", []), list) else []
    md = [
        "# ISO 52016-1 Clause 7.2 case 600 execution trial",
        "",
        f"Package version: `{payload.get('package_version')}`",
        f"Case identifier: `{payload.get('case_identifier')}`",
        f"Comparison rows: `{payload.get('comparison_row_count', 0)}`",
        f"Case 600 trial passed: `{payload.get('case600_trial_passed', readiness.get('case600_trial_passed'))}`",
        f"Full Clause 7.2 verification passed: `{payload.get('verification_passed')}`",
        f"Status: `{payload.get('status')}`",
        "",
        "Case 600 release blockers:",
    ]
    md.extend(f"- {item}" for item in case_blockers)
    md.append("")
    md.append("Full Clause 7.2 release blockers:")
    md.extend(f"- {item}" for item in full_blockers)
    md.append("")
    md.append("This report is a technical execution trial. It is not legal compliance certification.")
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_case600_execution_trial_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Clause 7.2 case 600 execution trial summary.",
    "Clause 7.2.4 verification reporting route",
    "ISO52016_PROC_7_2_WRITE_CASE600_EXECUTION_TRIAL_REPORT",
    "report_files = serialize(summary) as JSON and Markdown.",
    "filesystem paths",
    "tests/test_hourly_verification_case600_execution_trial.py::test_write_case600_execution_trial_report_files",
    "Markdown output is a case-600 trial report, not a final legal compliance statement.",
    "write_case600_execution_trial_report_files({'package_version':'x','case_identifier':'600','verification_passed':False}, '.', 'tmp')['json'].endswith('.json')",
    "True",
)
