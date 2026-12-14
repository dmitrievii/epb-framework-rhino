"""External Code.txt case-600 reference-table comparison and tolerance draft."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

from .external_code_case600_adapter import load_external_code_case600_adapter_metadata_v0_68
from .hourly_verification_reference_digitization import get_clause72_reference_metric_value

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.69_external_code_case600_reference_table_comparison_and_tolerance_draft"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "external_code_case600_reference_comparison_v069.json"


def _doc(summary: str, audit_id: str, mathematical_form: str, returns: str, tests: str, limitations: str, example_call: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 and 7.3
        Annex: None
        Equation/Table: Tables 28 and 29 for the default scalar screening rows; Tables 28-34 as target reference set
        Audit ID: {audit_id}
        Normative status: validation support procedure / tolerance-policy draft, not a thermal equation

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed validation metadata
            Meaning: Optional external-code result, compatibility flags, or tolerance-policy overrides.
            Valid range: None or mapping compatible with summarize_external_code_case600_reference_comparison_v0_69.
            Source: caller or package metadata.
        external_result:
            Type: dict[str, object]
            Unit: kWh, °C, h, status strings
            Meaning: Normalized external Code.txt output metrics from the v0.68 controlled adapter run or a caller-supplied equivalent.
            Valid range: Contains total_heating_kwh and total_cooling_kwh for scalar annual comparison.
            Source: data/external_code_case600_adapter_v068.json or caller.
        policy:
            Type: dict[str, object]
            Unit: kWh, W, K, percent
            Meaning: Draft tolerance policy for Clause 7.2 scalar/monthly/hourly/temperature comparisons.
            Valid range: Non-negative absolute and relative tolerances.
            Source: build_clause72_tolerance_policy_draft_7_2 or caller.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory for generated JSON and Markdown reports.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Stem for generated report filenames.
            Valid range: Non-empty filename-compatible string.
            Source: caller.

    Returns:
        Type: {returns}
        Unit: kWh, W, K, percent, status strings, metadata, or report paths
        Meaning: Metadata, tolerance policy, normalized metrics, screening comparison rows, summary, or report file paths.

    Assumptions:
        - The default external-code result is the v0.68 deterministic adapter run.
        - The default input-basis compatibility flag is False because v0.68 did not use the official DRYCOLD/BESTEST hourly weather and solar input.
        - The default comparison is therefore a diagnostic screening comparison, not a pass/fail validation.
        - The draft tolerance policy is project scaffolding only and is not approved as the final Clause 7.2 acceptance policy.

    Sign convention:
        - Heating and cooling energy needs are stored as positive kWh in comparison rows.
        - Signed hourly load comparisons, when added later, shall retain heating positive and cooling negative.

    Unit convention:
        - Annual and monthly energy values are kWh.
        - Hourly loads are W.
        - Temperatures are °C and temperature differences are K.
        - Relative error is stored as percent of the reference value when the reference is non-zero.

    Applicability:
        - Applies to external-code-first validation development before Excel macro validation.
        - Applies to case 600 scalar screening against digitized Clause 7.2 reference Tables 28 and 29.

    Limitations:
        - {limitations}
        - This module does not execute external source code.
        - This module does not execute Excel VBA macros.
        - This module does not claim final Clause 7.2 verification or legal compliance.

    Raises:
        ValueError: If required result fields, tolerance values, or report filename fields are invalid.
        OSError: If report files cannot be written.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - v0_69_external_code_case600_reference_comparison_screening_only

    Implementation notes:
        - A failed or large screening delta must not be classified as a package bug until the input basis is compatible.
        - Final tolerances must be explicit and reviewed before any validation-pass claim.
    """


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _as_number(value: Any, name: str) -> float:
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        raise ValueError(f"{name} must be a number")
    return float(value)


def _relative_error_percent(calculated: float, reference: float) -> float | None:
    if reference == 0:
        return None
    return 100.0 * (calculated - reference) / reference


def load_external_code_case600_reference_comparison_metadata_v0_69() -> dict[str, Any]:
    path = _data_path()
    if not path.exists():
        return {
            "package_version": PACKAGE_VERSION,
            "standard": STANDARD_NAME,
            "standard_version": STANDARD_VERSION,
            "case_identifier": "600",
            "status": "metadata_file_not_yet_written_runtime_fallback",
            "claims": {
                "case600_validation_claim_allowed": False,
                "full_clause_7_2_validation_claim_allowed": False,
                "legal_certification": False,
            },
        }
    return json.loads(path.read_text(encoding="utf-8"))


load_external_code_case600_reference_comparison_metadata_v0_69.__doc__ = _doc(
    "Load v0.69 external-code case-600 reference comparison metadata.",
    "ISO52016_PROC_7_2_CASE600_EXTERNAL_REFERENCE_COMPARISON_METADATA",
    "metadata = JSON(data/external_code_case600_reference_comparison_v069.json).",
    "dict[str, object] metadata",
    "tests/test_external_code_case600_reference_comparison.py::test_metadata_loads_and_retains_no_validation_claim",
    "The metadata records a screening comparison and draft tolerance policy, not final validation.",
    "load_external_code_case600_reference_comparison_metadata_v0_69()['case_identifier']",
    "'600'",
)


def build_clause72_tolerance_policy_draft_7_2(overrides: Mapping[str, Any] | None = None) -> dict[str, Any]:
    policy: dict[str, Any] = {
        "policy_id": "clause72_tolerance_policy_draft_v0_69",
        "approval_status": "draft_not_approved_for_final_validation",
        "final_validation_use_allowed": False,
        "rules": {
            "annual_energy_need_kwh": {"absolute_tolerance_kwh": 50.0, "relative_tolerance_percent": 1.0, "use_larger_of_absolute_or_relative": True},
            "monthly_energy_need_kwh": {"absolute_tolerance_kwh": 10.0, "relative_tolerance_percent": 2.0, "use_larger_of_absolute_or_relative": True},
            "peak_load_kwh": {"absolute_tolerance_kwh": 0.05, "relative_tolerance_percent": 2.0, "use_larger_of_absolute_or_relative": True},
            "hourly_load_w": {"absolute_tolerance_w": 25.0, "relative_tolerance_percent": 2.0, "use_larger_of_absolute_or_relative": True},
            "annual_or_monthly_temperature_c": {"absolute_tolerance_k": 0.2, "relative_tolerance_percent": 0.0, "use_larger_of_absolute_or_relative": False},
            "hourly_temperature_c": {"absolute_tolerance_k": 0.3, "relative_tolerance_percent": 0.0, "use_larger_of_absolute_or_relative": False},
        },
        "decision_rules": [
            "If input_basis_compatible is False, scalar rows are screening_only and pass/fail is not_applicable.",
            "If the selected reference metric is missing from the external result, the row is not_available.",
            "If input_basis_compatible is True, a row passes only if the absolute error magnitude is less than or equal to the effective tolerance.",
            "The effective tolerance is the larger of the absolute tolerance and the relative tolerance where use_larger_of_absolute_or_relative is True.",
        ],
        "release_blockers_before_final_use": [
            "replace deterministic v0.68 weather/solar data with official Clause 7.2/BESTEST DRYCOLD input",
            "validate that package solver, external Code.txt, and Excel macro workbook use exactly the same neutral input case",
            "approve tolerances separately for annual, monthly, peak, hourly load, and temperature metrics",
            "extend comparisons to cases 640, 900, 940, 600FF, and 900FF",
        ],
    }
    if overrides:
        override_map = dict(_as_mapping(overrides, "overrides"))
        rules_override = override_map.pop("rules", None)
        policy.update(override_map)
        if isinstance(rules_override, Mapping):
            rules = dict(_as_mapping(policy["rules"], "rules"))
            for key, value in rules_override.items():
                base = dict(_as_mapping(rules.get(str(key), {}), f"rules[{key}]"))
                base.update(dict(_as_mapping(value, f"rules_override[{key}]")))
                rules[str(key)] = base
            policy["rules"] = rules
    return policy


build_clause72_tolerance_policy_draft_7_2.__doc__ = _doc(
    "Build the draft tolerance policy for Clause 7.2 reference-table comparisons.",
    "ISO52016_PROC_7_2_TOLERANCE_POLICY_DRAFT",
    "effective_tolerance = max(absolute_tolerance, |reference| * relative_percent / 100) where configured; otherwise absolute_tolerance.",
    "dict[str, object] tolerance policy",
    "tests/test_external_code_case600_reference_comparison.py::test_tolerance_policy_contains_annual_energy_rule",
    "The policy is explicitly draft-only and cannot be used to claim final validation.",
    "build_clause72_tolerance_policy_draft_7_2()['final_validation_use_allowed']",
    "False",
)


def extract_v068_external_code_case600_result_7_2() -> dict[str, Any]:
    metadata = load_external_code_case600_adapter_metadata_v0_68()
    result = dict(_as_mapping(metadata.get("external_code_case600_adapter_result"), "external_code_case600_adapter_result"))
    result["source_package_version"] = metadata.get("package_version")
    result["input_basis"] = "v0.68_deterministic_adapter_candidate_not_official_drycold"
    result["input_basis_compatible_with_reference_tables"] = False
    return result


extract_v068_external_code_case600_result_7_2.__doc__ = _doc(
    "Extract the recorded v0.68 external Code.txt case-600 adapter result for v0.69 screening comparison.",
    "ISO52016_PROC_7_2_EXTRACT_V068_EXTERNAL_CODE_RESULT",
    "external_result = metadata_v068['external_code_case600_adapter_result'] + provenance flags.",
    "dict[str, object] external result metadata",
    "tests/test_external_code_case600_reference_comparison.py::test_extract_v068_result_flags_input_basis_incompatible",
    "The extracted result uses deterministic adapter input, not official DRYCOLD input.",
    "extract_v068_external_code_case600_result_7_2()['input_basis_compatible_with_reference_tables']",
    "False",
)


def normalize_external_code_case600_result_to_reference_metrics_7_2(external_result: Mapping[str, Any]) -> dict[str, Any]:
    result = dict(_as_mapping(external_result, "external_result"))
    metrics = {
        "annual_heating_need_kwh": _as_number(result.get("total_heating_kwh"), "total_heating_kwh"),
        "annual_cooling_need_kwh": _as_number(result.get("total_cooling_kwh"), "total_cooling_kwh"),
    }
    optional: dict[str, float] = {}
    if "annual_average_operative_temperature_c" in result:
        optional["annual_average_operative_temperature_c"] = _as_number(result["annual_average_operative_temperature_c"], "annual_average_operative_temperature_c")
    return {
        "case_identifier": "600",
        "status": "normalized_to_available_reference_metric_subset",
        "available_metrics": metrics | optional,
        "missing_required_for_full_clause72_case600": [
            "monthly_heating_need_kwh[1..12]",
            "monthly_cooling_need_kwh[1..12]",
            "annual_average_operative_temperature_c",
            "monthly_average_operative_temperature_c[1..12]",
            "heating_peak_kwh",
            "cooling_peak_kwh",
            "january_4_hourly_signed_load_w[1..24]",
        ],
        "input_basis_compatible_with_reference_tables": bool(result.get("input_basis_compatible_with_reference_tables", False)),
        "input_basis": result.get("input_basis", "unknown"),
    }


normalize_external_code_case600_result_to_reference_metrics_7_2.__doc__ = _doc(
    "Normalize recorded external Code.txt case-600 outputs to the subset of Clause 7.2 reference metric identifiers currently available.",
    "ISO52016_PROC_7_2_NORMALIZE_EXTERNAL_CASE600_METRICS",
    "metrics = {'annual_heating_need_kwh': total_heating_kwh, 'annual_cooling_need_kwh': total_cooling_kwh, optional operative temperature metrics}.",
    "dict[str, object] normalized metric payload",
    "tests/test_external_code_case600_reference_comparison.py::test_normalize_external_result_exposes_annual_energy_metrics",
    "Only annual heating and cooling are available from the v0.68 recorded result; missing rows remain blockers.",
    "'annual_heating_need_kwh' in normalize_external_code_case600_result_to_reference_metrics_7_2(extract_v068_external_code_case600_result_7_2())['available_metrics']",
    "True",
)


def _effective_tolerance(reference: float, rule: Mapping[str, Any]) -> float:
    absolute = 0.0
    for key in ("absolute_tolerance_kwh", "absolute_tolerance_w", "absolute_tolerance_k"):
        if key in rule:
            absolute = _as_number(rule[key], key)
            break
    relative_percent = _as_number(rule.get("relative_tolerance_percent", 0.0), "relative_tolerance_percent")
    if bool(rule.get("use_larger_of_absolute_or_relative", False)):
        return max(absolute, abs(reference) * relative_percent / 100.0)
    return absolute


def _comparison_row(metric_id: str, metric_class: str, calculated: float, reference: float, policy: Mapping[str, Any], input_basis_compatible: bool) -> dict[str, Any]:
    rules = _as_mapping(policy.get("rules"), "policy.rules")
    rule = _as_mapping(rules.get(metric_class), f"policy.rules[{metric_class}]")
    tolerance = _effective_tolerance(reference, rule)
    error = calculated - reference
    within = abs(error) <= tolerance
    return {
        "case_identifier": "600",
        "metric_id": metric_id,
        "metric_class": metric_class,
        "calculated_value": calculated,
        "reference_value": reference,
        "absolute_error": error,
        "absolute_error_magnitude": abs(error),
        "relative_error_percent": _relative_error_percent(calculated, reference),
        "effective_tolerance": tolerance,
        "tolerance_rule": dict(rule),
        "within_draft_tolerance_if_basis_compatible": within,
        "input_basis_compatible": input_basis_compatible,
        "pass_fail": ("pass" if within else "fail") if input_basis_compatible else "not_applicable_screening_only",
        "classification": "screening_delta_input_mapping_not_yet_comparable" if not input_basis_compatible else ("tolerance_only" if within else "unresolved_needs_review"),
    }


def compare_external_code_case600_to_reference_tables_7_2(
    external_result: Mapping[str, Any] | None = None,
    policy: Mapping[str, Any] | None = None,
    *,
    input_basis_compatible: bool | None = None,
) -> dict[str, Any]:
    result = extract_v068_external_code_case600_result_7_2() if external_result is None else dict(_as_mapping(external_result, "external_result"))
    tolerance_policy = build_clause72_tolerance_policy_draft_7_2() if policy is None else dict(_as_mapping(policy, "policy"))
    normalized = normalize_external_code_case600_result_to_reference_metrics_7_2(result)
    basis_flag = bool(normalized["input_basis_compatible_with_reference_tables"] if input_basis_compatible is None else input_basis_compatible)
    available = _as_mapping(normalized["available_metrics"], "available_metrics")
    rows: list[dict[str, Any]] = []
    metric_map = {
        "annual_heating_need_kwh": "annual_energy_need_kwh",
        "annual_cooling_need_kwh": "annual_energy_need_kwh",
    }
    for metric_id, metric_class in metric_map.items():
        calculated = _as_number(available[metric_id], metric_id)
        reference = get_clause72_reference_metric_value("600", metric_id)
        rows.append(_comparison_row(metric_id, metric_class, calculated, reference, tolerance_policy, basis_flag))
    missing_rows = [
        {"metric_id": item, "status": "not_available_from_v0_68_recorded_external_code_result"}
        for item in normalized["missing_required_for_full_clause72_case600"]
    ]
    comparable_rows = [row for row in rows if row["input_basis_compatible"]]
    passed = bool(comparable_rows) and all(row["pass_fail"] == "pass" for row in comparable_rows) and not missing_rows
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE600_EXTERNAL_REFERENCE_COMPARISON",
        "package_version": PACKAGE_VERSION,
        "standard": STANDARD_NAME,
        "standard_version": STANDARD_VERSION,
        "case_identifier": "600",
        "status": "screening_comparison_only_input_basis_not_compatible" if not basis_flag else "draft_tolerance_comparison_not_final_validation",
        "input_basis_compatible_with_reference_tables": basis_flag,
        "normalized_external_metrics": normalized,
        "tolerance_policy": tolerance_policy,
        "comparison_rows": rows,
        "missing_rows_for_full_case600": missing_rows,
        "all_available_rows_pass_draft_tolerance": all(row["within_draft_tolerance_if_basis_compatible"] for row in rows),
        "verification_passed": passed,
        "final_clause_7_2_validation_claimed": False,
        "release_blockers": [
            "official DRYCOLD/BESTEST hourly weather and element-indexed solar input not yet used in the external-code run",
            "monthly, peak, hourly January 4, and operative-temperature outputs are not yet extracted from Code.txt",
            "draft tolerance policy is not approved for final validation",
            "cases 640, 900, 940, 600FF, and 900FF are not yet compared",
            "Excel macro workbook outputs are not yet executed/extracted",
        ],
    }


compare_external_code_case600_to_reference_tables_7_2.__doc__ = _doc(
    "Compare available external Code.txt case-600 metrics to digitized Clause 7.2 Tables 28-34 using an explicit draft tolerance policy.",
    "ISO52016_PROC_7_2_CASE600_EXTERNAL_REFERENCE_COMPARISON",
    "error = calculated - reference; relative_error_percent = 100 error/reference; row pass is disabled when input_basis_compatible is False.",
    "dict[str, object] comparison summary",
    "tests/test_external_code_case600_reference_comparison.py::test_compare_default_external_result_returns_screening_rows_not_validation_pass",
    "Default rows are screening-only because the v0.68 result used deterministic adapter input, not official reference input.",
    "compare_external_code_case600_to_reference_tables_7_2()['final_clause_7_2_validation_claimed']",
    "False",
)


def summarize_external_code_case600_reference_comparison_v0_69(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    data = dict(input_data or {})
    metadata = load_external_code_case600_reference_comparison_metadata_v0_69()
    policy = data.get("tolerance_policy") if isinstance(data.get("tolerance_policy"), Mapping) else build_clause72_tolerance_policy_draft_7_2()
    external_result = data.get("external_result") if isinstance(data.get("external_result"), Mapping) else extract_v068_external_code_case600_result_7_2()
    comparison = compare_external_code_case600_to_reference_tables_7_2(
        external_result,
        policy,
        input_basis_compatible=data.get("input_basis_compatible") if isinstance(data.get("input_basis_compatible"), bool) else None,
    )
    rows = comparison["comparison_rows"]
    return {
        "package_version": PACKAGE_VERSION,
        "standard": STANDARD_NAME,
        "standard_version": STANDARD_VERSION,
        "case_identifier": "600",
        "status": comparison["status"],
        "metadata_status": metadata.get("status"),
        "comparison": comparison,
        "headline_deltas": [
            {
                "metric_id": row["metric_id"],
                "calculated_value": row["calculated_value"],
                "reference_value": row["reference_value"],
                "absolute_error_magnitude": row["absolute_error_magnitude"],
                "relative_error_percent": row["relative_error_percent"],
                "pass_fail": row["pass_fail"],
            }
            for row in rows
        ],
        "claim_status": {
            "screening_comparison_created": True,
            "tolerance_policy_drafted": True,
            "case600_validation_claim_allowed": False,
            "full_clause_7_2_validation_claim_allowed": False,
            "legal_certification": False,
        },
        "next_step": "v0.70_external_code_case600_official_input_extraction_or_excel_macro_case600_output_details",
    }


summarize_external_code_case600_reference_comparison_v0_69.__doc__ = _doc(
    "Summarize v0.69 external-code case-600 reference-table screening comparison and draft tolerance policy status.",
    "ISO52016_PROC_7_2_CASE600_EXTERNAL_REFERENCE_COMPARISON_SUMMARY",
    "summary = comparison_rows + headline deltas + claim-status gates + next-step recommendation.",
    "dict[str, object] v0.69 summary",
    "tests/test_external_code_case600_reference_comparison.py::test_summary_contains_headline_deltas_and_next_step",
    "The summary is a screening report only and keeps final validation blocked.",
    "summarize_external_code_case600_reference_comparison_v0_69()['claim_status']['case600_validation_claim_allowed']",
    "False",
)


def write_external_code_case600_reference_comparison_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    if not isinstance(file_stem, str) or not file_stem:
        raise ValueError("file_stem must be a non-empty string")
    payload = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(payload, indent=2, ensure_ascii=False), encoding="utf-8")
    comparison = _as_mapping(payload.get("comparison"), "comparison")
    lines = [
        "# v0.69 external Code.txt case-600 reference-table comparison",
        "",
        f"Package version: `{payload.get('package_version')}`",
        f"Case identifier: `{payload.get('case_identifier')}`",
        f"Status: `{payload.get('status')}`",
        f"Input basis compatible with reference tables: `{comparison.get('input_basis_compatible_with_reference_tables')}`",
        f"Final Clause 7.2 validation claimed: `{comparison.get('final_clause_7_2_validation_claimed')}`",
        "",
        "## Headline screening deltas",
        "",
        "| Metric | Calculated | Reference | Abs. error | Rel. error % | Status |",
        "|---|---:|---:|---:|---:|---|",
    ]
    for row in payload.get("headline_deltas", []):
        rel = row.get("relative_error_percent")
        rel_text = "" if rel is None else f"{float(rel):.2f}"
        lines.append(
            f"| `{row.get('metric_id')}` | {float(row.get('calculated_value')):.3f} | {float(row.get('reference_value')):.3f} | "
            f"{float(row.get('absolute_error_magnitude')):.3f} | {rel_text} | `{row.get('pass_fail')}` |"
        )
    lines.extend([
        "",
        "## Draft tolerance policy status",
        "",
        f"- Approval status: `{comparison.get('tolerance_policy', {}).get('approval_status')}`",
        f"- Final validation use allowed: `{comparison.get('tolerance_policy', {}).get('final_validation_use_allowed')}`",
        "",
        "## Release blockers",
        "",
    ])
    lines.extend(f"- {item}" for item in comparison.get("release_blockers", []))
    lines.extend(["", "## Next step", "", f"`{payload.get('next_step')}`"])
    md_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}


write_external_code_case600_reference_comparison_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the v0.69 external Code.txt case-600 reference-table screening comparison.",
    "ISO52016_PROC_7_2_WRITE_CASE600_EXTERNAL_REFERENCE_COMPARISON_REPORT",
    "files = write(JSON(summary), Markdown(summary headline deltas and release blockers)).",
    "dict[str, str] report file paths",
    "tests/test_external_code_case600_reference_comparison.py::test_write_reference_comparison_report_files",
    "The report is a screening/draft-tolerance report, not a final validation certificate.",
    "write_external_code_case600_reference_comparison_report_files(summarize_external_code_case600_reference_comparison_v0_69(), '.', 'tmp')['markdown'].endswith('.md')",
    "True",
)
