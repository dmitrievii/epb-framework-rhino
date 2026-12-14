"""Clause 7.2 case 600 solver-generated execution binding utilities for ISO 52016-1."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_energy_need_postprocessing import summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15
from .hourly_verification_case600_execution_trial import (
    assess_case600_execution_trial_readiness_7_2,
    build_case600_metric_comparison_rows_7_2,
    build_case600_reference_output_template_7_2,
    build_case600_zero_tolerance_policy_for_smoke_test_7_2,
    case600_reference_smoke_solver_outputs_7_2,
    required_case600_digitized_metrics_7_2,
)
from .hourly_verification_runner_check import build_clause72_case_verification_check

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.65_clause_7_2_case_600_solver_generated_execution_binding"
CASE_ID = "600"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause72_case600_solver_generated_execution_binding.json"


def _doc(summary: str, equation_table: str, audit_id: str, mathematical_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2.2 to 7.2.4, linked to Clauses 6.5.4.2, 6.5.5, 6.5.6, and 6.5.15
        Annex: None
        Equation/Table: {equation_table}
        Audit ID: {audit_id}
        Normative status: normative verification procedure binding / solver-output mapping scaffold

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: mixed explicit units
            Meaning: Case 600 binding input containing package-generated hourly result summaries, explicit solver output metrics, tolerance policy, and readiness flags.
            Valid range: Must contain explicit values; no hidden reference values or national choices are applied.
            Source: upstream package solver/postprocessing modules or caller.
        hourly_energy_need_postprocessing_input:
            Type: dict[str, object]
            Unit: W, h, month index, kWh after aggregation
            Meaning: Input accepted by the audited Clause 6.5.4.2/6.5.15 hourly energy-need postprocessor.
            Valid range: Explicit load series and month indices with matching lengths.
            Source: Clause 6.5.5 load-control iteration output or caller.
        operative_temperature_series_c:
            Type: sequence[float]
            Unit: °C
            Meaning: Solver-generated hourly operative-temperature series for deriving monthly/annual average operative temperatures.
            Valid range: Finite values; length must match month_index_series when monthly aggregation is requested.
            Source: Clause 6.5.5/6.5.6 result extraction route.
        january_4_hourly_signed_load_w:
            Type: sequence[float]
            Unit: W
            Meaning: Solver-generated signed hourly sensible load series for January 4 comparison with Table 33.
            Valid range: 24 finite values; positive heating, negative cooling.
            Source: package hourly solver execution for case 600.
        tolerance_policy:
            Type: dict[str, float]
            Unit: metric-specific units
            Meaning: Absolute tolerance per compared metric identifier.
            Valid range: Non-negative finite numbers.
            Source: explicit project validation policy.
        readiness_flags:
            Type: dict[str, bool]
            Unit: dimensionless
            Meaning: Release-gate flags separating case-600 binding from final Clause 7.2 verification.
            Valid range: Boolean values.
            Source: project validation workflow.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory for generated report files.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Stem used for JSON and Markdown report files.
            Valid range: Non-empty filename-compatible string.
            Source: caller.
        summary:
            Type: dict[str, object]
            Unit: mixed summary data
            Meaning: Summary returned by summarize_clause72_case600_solver_generated_execution_binding.
            Valid range: Mapping returned by this module.
            Source: this module.

    Returns:
        Type: {returns}
        Unit: mixed kWh, W, °C, dimensionless statuses, or filesystem paths
        Meaning: Solver-output metric mapping, comparison rows, readiness status, or report file paths.

    Assumptions:
        - Case 600 is treated as a single-zone Clause 7.2 verification case.
        - Heating/cooling need metrics are derived from package hourly load-control/postprocessing outputs when provided.
        - Operative-temperature and January 4 outputs are accepted only as explicit solver-generated series or explicit supplied metrics.
        - Full-year hourly weather/solar input availability is still a separate release gate.

    Sign convention:
        - Signed load is positive for heating and negative for cooling.
        - Heating and cooling energy needs are reported as positive kWh magnitudes.
        - Comparison error is calculated as calculated_value - reference_value.

    Unit convention:
        - Energy need metrics are kWh.
        - Load metrics are W or one-hour kWh peak values, as encoded in metric names.
        - Temperatures are °C.

    Applicability:
        - Applies to Clause 7.2 case 600 solver-output binding after the package hourly solver has produced result series.
        - Does not apply to cases 640, 900, 940, 600FF, or 900FF.

    Limitations:
        - {limitations}
        - Final Clause 7.2 verification remains blocked until all six cases and all required outputs are executed and compared.

    Raises:
        ValueError: If supplied series, metrics, tolerance policy, readiness flags, or report inputs are invalid.
        OSError: If report writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - clause_7_2_case_600_solver_binding_only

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


def _finite_series(value: Any, name: str) -> list[float]:
    if isinstance(value, (str, bytes)) or not isinstance(value, Sequence):
        raise ValueError(f"{name} must be a sequence")
    if len(value) == 0:
        raise ValueError(f"{name} must not be empty")
    return [_finite_float(item, f"{name}[{index}]") for index, item in enumerate(value)]


def _month_indices(value: Any, expected_length: int, name: str) -> list[int]:
    if isinstance(value, (str, bytes)) or not isinstance(value, Sequence):
        raise ValueError(f"{name} must be a sequence")
    if len(value) != expected_length:
        raise ValueError(f"{name} length must match the operative-temperature series length")
    result: list[int] = []
    for index, item in enumerate(value):
        if not isinstance(item, int) or isinstance(item, bool) or not 1 <= item <= 12:
            raise ValueError(f"{name}[{index}] must be an integer month index 1..12")
        result.append(item)
    return result


def _annual_average(values: Sequence[float]) -> float:
    if not values:
        raise ValueError("value series must not be empty")
    return sum(values) / float(len(values))


def _monthly_average(values: Sequence[float], months: Sequence[int]) -> list[float]:
    buckets: dict[int, list[float]] = {month: [] for month in range(1, 13)}
    for value, month in zip(values, months, strict=True):
        buckets[month].append(value)
    if any(not buckets[month] for month in range(1, 13)):
        raise ValueError("operative_temperature_series_c must contain at least one value for every month to create a 12-month comparison series")
    return [_annual_average(buckets[month]) for month in range(1, 13)]


def load_clause72_case600_solver_binding_metadata() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in case 600 solver-binding metadata")
    return data


load_clause72_case600_solver_binding_metadata.__doc__ = _doc(
    "Load Clause 7.2 case 600 solver-generated execution-binding metadata.",
    "Clause 7.2.2 to 7.2.4; Tables 28-34",
    "ISO52016_PROC_7_2_CASE600_SOLVER_BINDING_METADATA",
    "metadata = JSON(case_id, binding_routes, release_gates).",
    "dict[str, object] metadata",
    "tests/test_hourly_verification_case600_solver_binding.py::test_metadata_loads_binding_routes",
    "Metadata do not execute the hourly solver and do not prove final Clause 7.2 verification.",
    "load_clause72_case600_solver_binding_metadata()['case_identifier']",
    "'600'",
)


def build_case600_solver_binding_manifest_7_2() -> dict[str, Any]:
    reference_template = build_case600_reference_output_template_7_2()
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_SOLVER_BINDING_MANIFEST",
        "case_identifier": CASE_ID,
        "package_version": PACKAGE_VERSION,
        "accepted_input_routes": [
            "hourly_energy_need_postprocessing_input",
            "operative_temperature_series_c + operative_temperature_month_index_series",
            "january_4_hourly_signed_load_w",
            "solver_generated_outputs",
        ],
        "reference_metric_ids": required_case600_digitized_metrics_7_2(),
        "reference_source_tables": reference_template["source_tables"],
        "status": "case_600_solver_output_binding_ready_no_final_clause72_claim",
    }


build_case600_solver_binding_manifest_7_2.__doc__ = _doc(
    "Build the manifest connecting package solver outputs to Clause 7.2 case 600 reference metrics.",
    "Tables 28-34",
    "ISO52016_PROC_7_2_CASE600_SOLVER_BINDING_MANIFEST",
    "manifest = accepted_routes + required_reference_metrics + source_tables.",
    "dict[str, object] manifest",
    "tests/test_hourly_verification_case600_solver_binding.py::test_binding_manifest_lists_required_routes",
    "Manifest creation does not run case 600 end-to-end.",
    "'annual_heating_need_kwh' in build_case600_solver_binding_manifest_7_2()['reference_metric_ids']",
    "True",
)


def build_case600_solver_generated_output_metrics_7_2(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = _as_mapping(input_data, "input_data")
    metrics: dict[str, Any] = {}
    nested: dict[str, Any] = {}

    if "solver_generated_outputs" in data:
        explicit = _as_mapping(data["solver_generated_outputs"], "input_data.solver_generated_outputs")
        for key, value in explicit.items():
            if key in required_case600_digitized_metrics_7_2():
                if isinstance(value, Sequence) and not isinstance(value, (str, bytes)):
                    metrics[key] = [_finite_float(item, f"solver_generated_outputs.{key}[{index}]") for index, item in enumerate(value)]
                else:
                    metrics[key] = _finite_float(value, f"solver_generated_outputs.{key}")
        nested["explicit_solver_generated_outputs_used"] = sorted(metrics)

    if "hourly_energy_need_postprocessing_input" in data:
        energy_summary = summarize_hourly_energy_need_postprocessing_6_5_4_2_6_5_15(
            _as_mapping(data["hourly_energy_need_postprocessing_input"], "input_data.hourly_energy_need_postprocessing_input")
        )
        metrics["annual_heating_need_kwh"] = energy_summary["annual_sensible_heating_energy_need_kwh"]
        metrics["annual_cooling_need_kwh"] = energy_summary["annual_sensible_cooling_energy_need_kwh"]
        monthly_rows = {int(row["month"]): row for row in energy_summary["monthly_energy_needs"]}
        if set(monthly_rows) == set(range(1, 13)):
            metrics["monthly_heating_need_kwh"] = [monthly_rows[month]["sensible_heating_energy_need_kwh"] for month in range(1, 13)]
            metrics["monthly_cooling_need_kwh"] = [monthly_rows[month]["sensible_cooling_energy_need_kwh"] for month in range(1, 13)]
        heating_loads = energy_summary.get("heating_load_series_w", [])
        cooling_loads = energy_summary.get("cooling_load_series_w", [])
        time_interval_h = _finite_float(energy_summary.get("time_interval_h"), "energy_summary.time_interval_h")
        if heating_loads:
            metrics["heating_peak_kwh"] = max(_finite_series(heating_loads, "energy_summary.heating_load_series_w")) * time_interval_h / 1000.0
        if cooling_loads:
            metrics["cooling_peak_kwh"] = max(_finite_series(cooling_loads, "energy_summary.cooling_load_series_w")) * time_interval_h / 1000.0
        nested["hourly_energy_need_postprocessing_summary"] = energy_summary

    if "operative_temperature_series_c" in data:
        op_values = _finite_series(data["operative_temperature_series_c"], "input_data.operative_temperature_series_c")
        metrics["annual_average_operative_temperature_c"] = _annual_average(op_values)
        if "operative_temperature_month_index_series" in data:
            months = _month_indices(data["operative_temperature_month_index_series"], len(op_values), "input_data.operative_temperature_month_index_series")
            metrics["monthly_average_operative_temperature_c"] = _monthly_average(op_values, months)

    if "january_4_hourly_signed_load_w" in data:
        january = _finite_series(data["january_4_hourly_signed_load_w"], "input_data.january_4_hourly_signed_load_w")
        if len(january) != 24:
            raise ValueError("january_4_hourly_signed_load_w must contain 24 hourly values")
        metrics["january_4_hourly_signed_load_w"] = january

    if not metrics:
        raise ValueError("input_data must contain at least one solver-output binding route")

    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_SOLVER_GENERATED_OUTPUT_METRICS",
        "case_identifier": CASE_ID,
        "package_version": PACKAGE_VERSION,
        "metrics": metrics,
        "metric_ids": sorted(metrics),
        "nested_summaries": nested,
        "complete_digitized_metric_set": set(metrics) == set(required_case600_digitized_metrics_7_2()),
        "status": "case_600_solver_generated_metrics_bound_to_reference_metric_ids",
    }


build_case600_solver_generated_output_metrics_7_2.__doc__ = _doc(
    "Build case 600 reference-metric outputs from package-generated solver/postprocessing routes.",
    "Tables 28-34 metric route linked to Clauses 6.5.4.2, 6.5.5, 6.5.6, and 6.5.15",
    "ISO52016_PROC_7_2_CASE600_SOLVER_GENERATED_OUTPUT_METRICS",
    "metrics = f(hourly_energy_need_postprocessing, operative_temperature_series, January_4_load_series, explicit_solver_outputs).",
    "dict[str, object] with metric values",
    "tests/test_hourly_verification_case600_solver_binding.py::test_build_solver_generated_metrics_from_postprocessing_and_temperature_series",
    "The function binds available metrics only; missing metrics remain release blockers.",
    "build_case600_solver_generated_output_metrics_7_2({'solver_generated_outputs': {'annual_heating_need_kwh': 1.0}})['metrics']['annual_heating_need_kwh']",
    "1.0",
)


def compare_case600_solver_generated_outputs_7_2(*, solver_output_metrics: Mapping[str, Any], tolerance_policy: Mapping[str, Any], source: str = "case_600_solver_generated_by_package") -> list[dict[str, Any]]:
    metrics = _as_mapping(solver_output_metrics, "solver_output_metrics")
    policy = _as_mapping(tolerance_policy, "tolerance_policy")
    if not isinstance(source, str) or not source:
        raise ValueError("source must be a non-empty string")
    return build_case600_metric_comparison_rows_7_2(solver_outputs=metrics, tolerance_policy=policy, source=source)


compare_case600_solver_generated_outputs_7_2.__doc__ = _doc(
    "Compare bound case 600 solver-generated metrics against the digitized Clause 7.2 reference tables.",
    "Tables 28-34",
    "ISO52016_PROC_7_2_CASE600_SOLVER_GENERATED_COMPARISON_ROWS",
    "comparison_rows = compare(metrics, references, absolute_tolerance).",
    "list[dict[str, object]] comparison rows",
    "tests/test_hourly_verification_case600_solver_binding.py::test_compare_solver_generated_reference_shape_outputs_pass_with_zero_tolerance",
    "Comparison is limited to supplied metrics unless all required metrics are provided.",
    "compare_case600_solver_generated_outputs_7_2(solver_output_metrics={'annual_heating_need_kwh':5133}, tolerance_policy={'annual_heating_need_kwh':0.0})[0]['pass_fail']",
    "'pass'",
)


def assess_case600_solver_binding_readiness_7_2(*, solver_output_metrics: Mapping[str, Any], comparison_rows: Sequence[Mapping[str, Any]], readiness_flags: Mapping[str, Any] | None = None) -> dict[str, Any]:
    metrics = _as_mapping(solver_output_metrics, "solver_output_metrics")
    compared_metric_ids = sorted(metrics)
    base = assess_case600_execution_trial_readiness_7_2(
        comparison_rows=comparison_rows,
        compared_metric_ids=compared_metric_ids,
        readiness_flags=readiness_flags or {},
    )
    flags = dict(readiness_flags or {})
    binding_blockers: list[str] = []
    if not bool(flags.get("case_600_solver_binding_executed", False)):
        binding_blockers.append("case_600_solver_binding_flag_false:case_600_solver_binding_executed")
    if not bool(flags.get("full_year_case_600_hourly_series_available", False)):
        binding_blockers.append("case_600_solver_binding_flag_false:full_year_case_600_hourly_series_available")
    if not bool(flags.get("solver_outputs_generated_by_package", False)):
        binding_blockers.append("case_600_solver_binding_flag_false:solver_outputs_generated_by_package")
    missing_required = sorted(set(required_case600_digitized_metrics_7_2()) - set(compared_metric_ids))
    case600_solver_binding_passed = bool(base.get("case600_trial_passed")) and not binding_blockers and not missing_required
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_SOLVER_BINDING_READINESS",
        "case_identifier": CASE_ID,
        "comparison_count": len(comparison_rows),
        "compared_metric_ids": compared_metric_ids,
        "missing_digitized_metric_ids": missing_required,
        "base_case600_readiness": base,
        "solver_binding_release_blockers": binding_blockers,
        "case600_solver_binding_passed": case600_solver_binding_passed,
        "full_clause72_verification_passed": False,
        "status": "case_600_solver_binding_passed_full_clause72_still_blocked" if case600_solver_binding_passed else "case_600_solver_binding_completed_with_release_blockers",
    }


assess_case600_solver_binding_readiness_7_2.__doc__ = _doc(
    "Assess whether the case 600 solver-output binding is sufficient for a case-600-only solver-binding pass.",
    "Clause 7.2.2 to 7.2.4; Tables 28-34",
    "ISO52016_PROC_7_2_CASE600_SOLVER_BINDING_READINESS",
    "solver_binding_passed = base_case600_trial_passed AND all solver-binding flags true AND all digitized metrics compared.",
    "dict[str, object] readiness status",
    "tests/test_hourly_verification_case600_solver_binding.py::test_readiness_blocks_incomplete_solver_binding",
    "Full Clause 7.2 remains blocked until all six cases are executed.",
    "assess_case600_solver_binding_readiness_7_2(solver_output_metrics={'annual_heating_need_kwh':5133}, comparison_rows=[{'pass_fail':'pass'}])['case600_solver_binding_passed']",
    "False",
)


def summarize_clause72_case600_solver_generated_execution_binding(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    data = dict(input_data or {})
    metadata = load_clause72_case600_solver_binding_metadata()
    manifest = build_case600_solver_binding_manifest_7_2()
    if not data:
        return {
            "audit_id": "ISO52016_PROC_7_2_CASE600_SOLVER_BINDING_SUMMARY",
            "standard": STANDARD_NAME,
            "version": STANDARD_VERSION,
            "package_version": PACKAGE_VERSION,
            "clause": "7.2",
            "case_identifier": CASE_ID,
            "metadata": metadata,
            "manifest": manifest,
            "solver_output_metrics": {},
            "comparison_rows": [],
            "readiness": {
                "case600_solver_binding_passed": False,
                "full_clause72_verification_passed": False,
                "status": "no_case_600_solver_binding_input_supplied",
                "solver_binding_release_blockers": ["no_solver_binding_input_supplied"],
            },
            "verification_passed": False,
            "status": "case_600_solver_binding_metadata_ready_no_solver_input_supplied",
        }
    metric_summary = build_case600_solver_generated_output_metrics_7_2(data)
    tolerance_policy = _as_mapping(data.get("tolerance_policy", {}), "input_data.tolerance_policy")
    source = str(data.get("source", "case_600_solver_generated_by_package"))
    rows = compare_case600_solver_generated_outputs_7_2(
        solver_output_metrics=metric_summary["metrics"],
        tolerance_policy=tolerance_policy,
        source=source,
    )
    case_check = build_clause72_case_verification_check(
        case_identifier=CASE_ID,
        comparison_rows=rows,
        solver_execution_status=str(data.get("solver_execution_status", "case_600_solver_binding_outputs_generated_by_package_route")),
        required_metrics_complete=bool(metric_summary["complete_digitized_metric_set"]),
        comments="Case 600 solver-generated execution binding only; remaining Clause 7.2 cases remain separate release gates.",
    )
    readiness = assess_case600_solver_binding_readiness_7_2(
        solver_output_metrics=metric_summary["metrics"],
        comparison_rows=rows,
        readiness_flags=data.get("readiness_flags", {}),
    )
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_SOLVER_BINDING_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "package_version": PACKAGE_VERSION,
        "clause": "7.2",
        "case_identifier": CASE_ID,
        "metadata": metadata,
        "manifest": manifest,
        "solver_output_metric_summary": metric_summary,
        "solver_output_metrics": metric_summary["metrics"],
        "comparison_rows": rows,
        "comparison_row_count": len(rows),
        "case_check": case_check,
        "readiness": readiness,
        "case600_solver_binding_passed": readiness["case600_solver_binding_passed"],
        "verification_passed": False,
        "status": readiness["status"],
    }


summarize_clause72_case600_solver_generated_execution_binding.__doc__ = _doc(
    "Summarize the Clause 7.2 case 600 solver-generated execution binding and comparison status.",
    "Clause 7.2.2 to 7.2.4; Tables 28-34",
    "ISO52016_PROC_7_2_CASE600_SOLVER_BINDING_SUMMARY",
    "summary = bind_solver_outputs_to_reference_metrics + compare + assess_release_gates.",
    "dict[str, object] summary",
    "tests/test_hourly_verification_case600_solver_binding.py::test_summary_without_input_is_blocked",
    "A passing case-600 binding is not final Clause 7.2 verification.",
    "summarize_clause72_case600_solver_generated_execution_binding({})['verification_passed']",
    "False",
)


def case600_reference_shaped_solver_binding_smoke_input_7_2() -> dict[str, Any]:
    outputs = case600_reference_smoke_solver_outputs_7_2()
    return {
        "solver_generated_outputs": outputs,
        "tolerance_policy": build_case600_zero_tolerance_policy_for_smoke_test_7_2(),
        "source": "case_600_solver_generated_by_package_binding_smoke_not_real_case_execution",
        "solver_execution_status": "binding_smoke_check_not_full_case600_hourly_execution",
        "readiness_flags": {
            "case_600_solver_binding_executed": True,
            "full_year_case_600_hourly_series_available": False,
            "case_600_executed_end_to_end_by_package": False,
            "complete_case_600_hourly_input_data_available": False,
            "solver_outputs_generated_by_package": False,
            "explicit_tolerance_policy_defined": True,
            "july_27_hourly_outputs_available": False,
            "remaining_five_clause72_cases_executed": False,
        },
    }


case600_reference_shaped_solver_binding_smoke_input_7_2.__doc__ = _doc(
    "Return a reference-shaped smoke input for testing the case 600 solver-binding comparison pipeline.",
    "Tables 28-34 smoke-check route",
    "ISO52016_PROC_7_2_CASE600_SOLVER_BINDING_SMOKE_INPUT",
    "smoke_input = digitized_reference_values + zero_tolerance + blocked readiness flags.",
    "dict[str, object] smoke input",
    "tests/test_hourly_verification_case600_solver_binding.py::test_reference_shaped_smoke_input_is_blocked_not_verified",
    "This is deliberately not a real solver-generated case 600 execution.",
    "case600_reference_shaped_solver_binding_smoke_input_7_2()['readiness_flags']['solver_outputs_generated_by_package']",
    "False",
)


def write_case600_solver_binding_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    payload = dict(_as_mapping(summary, "summary"))
    if not isinstance(file_stem, str) or not file_stem:
        raise ValueError("file_stem must be a non-empty string")
    target_dir = Path(output_dir)
    target_dir.mkdir(parents=True, exist_ok=True)
    json_path = target_dir / f"{file_stem}.json"
    md_path = target_dir / f"{file_stem}.md"
    json_path.write_text(json.dumps(payload, indent=2, ensure_ascii=False), encoding="utf-8")
    readiness = _as_mapping(payload.get("readiness", {}), "summary.readiness")
    md = [
        "# ISO 52016-1 Clause 7.2 case 600 solver-generated execution binding report",
        "",
        f"Package version: `{payload.get('package_version')}`",
        f"Case identifier: `{payload.get('case_identifier')}`",
        f"Comparison rows: `{payload.get('comparison_row_count', 0)}`",
        f"Case 600 solver binding passed: `{readiness.get('case600_solver_binding_passed')}`",
        f"Full Clause 7.2 verification passed: `{readiness.get('full_clause72_verification_passed')}`",
        f"Status: `{payload.get('status')}`",
        "",
        "Solver-binding release blockers:",
    ]
    blockers = readiness.get("solver_binding_release_blockers", [])
    if blockers:
        md.extend(f"- {item}" for item in blockers)
    else:
        md.append("- none for case-600 binding, but full Clause 7.2 still requires all six cases")
    md.append("")
    md.append("This report is a technical solver-binding check. It is not final Clause 7.2 verification and not legal compliance certification.")
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_case600_solver_binding_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Clause 7.2 case 600 solver-generated execution binding summary.",
    "Clause 7.2.4 verification reporting route",
    "ISO52016_PROC_7_2_WRITE_CASE600_SOLVER_BINDING_REPORT",
    "report_files = serialize(summary) as JSON and Markdown.",
    "dict[str, str] filesystem paths",
    "tests/test_hourly_verification_case600_solver_binding.py::test_write_case600_solver_binding_report_files",
    "Markdown output is a case-600 solver-binding report, not a final legal compliance statement.",
    "write_case600_solver_binding_report_files({'package_version':'x','case_identifier':'600'}, '.', 'tmp')['json'].endswith('.json')",
    "True",
)
