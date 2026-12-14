"""Clause 7.2 verification-case input package manifest helpers for ISO 52016-1."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping, Sequence

from .hourly_verification_cases import (
    compare_verification_scalar_result_7_2,
    get_clause72_test_case_register,
    load_hourly_verification_cases_metadata,
)

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
_VALID_CASE_IDS = {"600", "640", "900", "940", "600FF", "900FF"}
_CONTROLLED_CASE_IDS = {"600", "640", "900", "940"}
_FREE_FLOATING_CASE_IDS = {"600FF", "900FF"}

_REQUIRED_PACKAGE_SECTIONS = [
    "case_definition",
    "geometry_input_package",
    "construction_input_package",
    "boundary_condition_input_package",
    "climate_and_solar_input_package",
    "control_input_package",
    "required_output_package",
    "reference_output_package",
    "tolerance_policy",
]

_OUTPUT_REQUIREMENTS = [
    "monthly_heating_need_kwh",
    "annual_heating_need_kwh",
    "monthly_cooling_need_kwh",
    "annual_cooling_need_kwh",
    "monthly_average_operative_temperature_c",
    "january_4_hourly_heating_cooling_energy_kwh",
    "january_4_hourly_operative_temperature_c",
    "july_27_hourly_heating_cooling_energy_kwh",
    "july_27_hourly_operative_temperature_c",
]


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "clause72_hourly_verification_input_package.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _as_case_list(value: Any | None) -> list[str]:
    if value is None:
        return sorted(_VALID_CASE_IDS)
    if not isinstance(value, Sequence) or isinstance(value, (str, bytes)):
        raise ValueError("case_identifiers must be a list of case identifiers")
    case_ids = [str(item) for item in value]
    unknown = [case_id for case_id in case_ids if case_id not in _VALID_CASE_IDS]
    if unknown:
        raise ValueError(f"unknown Clause 7.2 case identifiers: {unknown}")
    return case_ids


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
        Normative status: normative verification procedure / validation-reference metadata

    Mathematical form:
        {mathematical_form}

    Parameters:
        input_data:
            Type: dict[str, object]
            Unit: mixed verification metadata and explicit numerical units
            Meaning: Caller-supplied case identifiers, source-readiness flags, tolerance policy, and optional calculated results.
            Valid range: Only Clause 7.2 case identifiers and explicitly declared tolerance values are accepted.
            Source: User input or upstream audited solver output.
        case_identifier:
            Type: str
            Unit: dimensionless
            Meaning: BESTEST-derived verification case identifier used in ISO 52016-1 Clause 7.2.
            Valid range: 600, 640, 900, 940, 600FF, or 900FF.
            Source: Clause 7.2 Table 27 metadata.

    Returns:
        Type: dict[str, object]
        Unit: {returns}
        Meaning: Verification input-package manifest, validation status, tolerance policy, comparison rows, or generated report paths.

    Assumptions:
        - The helper prepares an auditable verification input/reference manifest; it does not reproduce full copyrighted tables.
        - Annex/Clause 7.2 data not present in the package are marked external_reference_required instead of being invented.
        - Tolerances are never inferred silently; a caller must select an explicit policy before pass/fail validation is claimed.

    Sign convention:
        - Heating and cooling signs are not changed by this metadata layer.
        - Scalar comparison rows preserve calculated minus reference error sign.

    Unit convention:
        - Field names include units where numerical values are expected.
        - No implicit conversion is performed except explicit W·h/1000 energy aggregation in upstream modules.

    Applicability:
        - Applies to Clause 7.2 hourly verification-case input/reference package preparation.
        - Intended to support later runnable verification of the implemented Clause 6.5 hourly solver.

    Limitations:
        - {limitations}
        - Does not certify, validate, or legally prove full compliance with ISO 52016-1.

    Raises:
        ValueError: If unknown case identifiers, malformed manifests, unsupported tolerance modes, or invalid comparison data are supplied.
        OSError: If report file writing fails for filesystem reasons.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - clause_7_2_input_package_manifest_only

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def load_hourly_verification_input_package_metadata() -> dict[str, Any]:
    return json.loads(_data_path().read_text(encoding="utf-8"))


load_hourly_verification_input_package_metadata.__doc__ = _doc(
    "Load concise metadata for the Clause 7.2 hourly verification input/reference package.",
    "7.2.2 to 7.2.4",
    "Tables 22-34 verification input/reference metadata",
    "ISO52016_PROC_7_2_INPUT_PACKAGE_METADATA",
    "Read-only JSON metadata lookup; no thermal equation is evaluated.",
    "dimensionless metadata",
    "tests/test_hourly_verification_input_package.py::test_metadata_loads",
    "Metadata are concise route records and selected values only, not full table reproduction.",
    "load_hourly_verification_input_package_metadata()['clause']",
    "'7.2'",
)


def get_clause72_required_input_package_sections() -> list[str]:
    return list(_REQUIRED_PACKAGE_SECTIONS)


get_clause72_required_input_package_sections.__doc__ = _doc(
    "Return the mandatory sections required in each Clause 7.2 verification case input package.",
    "7.2.2 to 7.2.4",
    "Input package section checklist",
    "ISO52016_PROC_7_2_REQUIRED_INPUT_PACKAGE_SECTIONS",
    "section_list = fixed manifest sections required for each verification case.",
    "dimensionless section identifiers",
    "tests/test_hourly_verification_input_package.py::test_required_sections_include_tolerance_policy",
    "The checklist verifies package completeness, not numerical correctness of the solver.",
    "'tolerance_policy' in get_clause72_required_input_package_sections()",
    "True",
)


def build_clause72_tolerance_policy(tolerance_input: Mapping[str, Any] | None = None) -> dict[str, Any]:
    data = dict(tolerance_input or {})
    mode = str(data.get("mode", "explicit_user_required"))
    if mode not in {"explicit_user_required", "absolute", "absolute_and_relative"}:
        raise ValueError("tolerance policy mode must be explicit_user_required, absolute, or absolute_and_relative")
    metric_tolerances = dict(data.get("metric_tolerances", {})) if isinstance(data.get("metric_tolerances", {}), Mapping) else {}
    normalized_metrics: dict[str, dict[str, Any]] = {}
    for metric_id, row in metric_tolerances.items():
        if not isinstance(row, Mapping):
            raise ValueError("metric_tolerances entries must be objects")
        abs_tol = row.get("absolute_tolerance")
        rel_tol = row.get("relative_tolerance")
        if abs_tol is not None and float(abs_tol) < 0:
            raise ValueError("absolute_tolerance values must be non-negative")
        if rel_tol is not None and float(rel_tol) < 0:
            raise ValueError("relative_tolerance values must be non-negative")
        normalized_metrics[str(metric_id)] = {
            "absolute_tolerance": None if abs_tol is None else float(abs_tol),
            "relative_tolerance": None if rel_tol is None else float(rel_tol),
            "unit": str(row.get("unit", "not_declared")),
            "source": str(row.get("source", "explicit_user_input")),
        }
    explicit = mode != "explicit_user_required" and bool(normalized_metrics)
    return {
        "audit_id": "ISO52016_PROC_7_2_TOLERANCE_POLICY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.2.4",
        "mode": mode,
        "policy_status": "explicit" if explicit else "explicit_tolerance_required_before_pass_fail_validation",
        "metric_tolerances": normalized_metrics,
        "fallback": "no_implicit_tolerance",
        "comments": "ISO 52016-1 Clause 7.2 provides reference results; this package requires explicit tolerances for pass/fail decisions.",
    }


build_clause72_tolerance_policy.__doc__ = _doc(
    "Build an explicit tolerance policy for Clause 7.2 reference-result comparisons.",
    "7.2.4",
    "Tolerance policy for Tables 28-34 comparisons",
    "ISO52016_PROC_7_2_TOLERANCE_POLICY",
    "No implicit tolerance; pass/fail validation requires explicit metric_tolerances.",
    "dimensionless policy metadata with metric units",
    "tests/test_hourly_verification_input_package.py::test_tolerance_policy_requires_explicit_metrics_by_default",
    "Does not infer universal tolerances from the standard or from previous package versions.",
    "build_clause72_tolerance_policy()['policy_status']",
    "'explicit_tolerance_required_before_pass_fail_validation'",
)


def build_case_input_manifest_7_2(case_identifier: str, tolerance_policy: Mapping[str, Any] | None = None) -> dict[str, Any]:
    case_id = str(case_identifier)
    if case_id not in _VALID_CASE_IDS:
        raise ValueError(f"case_identifier must be one of {sorted(_VALID_CASE_IDS)}")
    scaffold_metadata = load_hourly_verification_cases_metadata()
    package_metadata = load_hourly_verification_input_package_metadata()
    case_definition = get_clause72_test_case_register()[case_id]
    construction_type = case_definition["construction_type"]
    construction_table = "23" if construction_type == "lightweight" else "24"
    control_strategy = case_definition["thermostat_control_strategy"]
    control_package = dict(package_metadata["control_strategy_packages"][control_strategy])
    if case_id in _FREE_FLOATING_CASE_IDS:
        control_package["load_control_active"] = False
        control_package["available_heating_power_w"] = 0.0
        control_package["available_cooling_power_w"] = 0.0
    else:
        control_package["load_control_active"] = True
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE_INPUT_MANIFEST",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.2",
        "case_identifier": case_id,
        "case_definition": case_definition,
        "geometry_input_package": {
            "source_table": "22",
            "status": "selected_values_digitized",
            "values": scaffold_metadata["room_geometry_table_22_selected_values"],
        },
        "construction_input_package": {
            "source_table": construction_table,
            "construction_type": construction_type,
            "status": package_metadata["input_source_status"][f"table_{construction_table}"],
            "required_fields_per_element": package_metadata["required_construction_fields_per_element"],
            "external_reference_status": "external_reference_required_for_full_layer_digitization",
        },
        "boundary_condition_input_package": {
            "source_table": "25",
            "status": package_metadata["input_source_status"]["table_25"],
            "required_fields": package_metadata["required_boundary_condition_fields"],
        },
        "climate_and_solar_input_package": {
            "source_table": "26",
            "status": package_metadata["input_source_status"]["table_26"],
            "required_fields": package_metadata["required_climate_and_solar_fields"],
        },
        "control_input_package": control_package,
        "required_output_package": build_reference_output_manifest_7_2(case_id)["required_output_fields"],
        "reference_output_package": build_reference_output_manifest_7_2(case_id),
        "tolerance_policy": build_clause72_tolerance_policy(tolerance_policy),
        "runnable_status": "input_manifest_prepared_not_full_reference_digitization",
    }


build_case_input_manifest_7_2.__doc__ = _doc(
    "Build the Clause 7.2 input/reference manifest for one verification case.",
    "7.2.2 to 7.2.4",
    "Tables 22-34 case input package",
    "ISO52016_PROC_7_2_CASE_INPUT_MANIFEST",
    "manifest = case definition + geometry + construction-route + boundary/climate/control routes + reference-output requirements.",
    "mixed input and reference metadata",
    "tests/test_hourly_verification_input_package.py::test_case_600_manifest_routes_to_lightweight_table_23",
    "Full Tables 23-26 numerical digitization is not invented; unresolved numeric sources remain external-reference-required.",
    "build_case_input_manifest_7_2('600')['construction_input_package']['source_table']",
    "'23'",
)


def validate_case_input_manifest_7_2(case_manifest: Mapping[str, Any]) -> dict[str, Any]:
    manifest = dict(_as_mapping(case_manifest, "case_manifest"))
    missing_sections = [section for section in _REQUIRED_PACKAGE_SECTIONS if section not in manifest]
    case_id = str(manifest.get("case_identifier", ""))
    errors = []
    if case_id not in _VALID_CASE_IDS:
        errors.append("case_identifier is not a Clause 7.2 case")
    errors.extend([f"missing section: {section}" for section in missing_sections])
    tolerance_status = manifest.get("tolerance_policy", {}).get("policy_status") if isinstance(manifest.get("tolerance_policy"), Mapping) else None
    if tolerance_status != "explicit":
        errors.append("explicit tolerance policy is required before pass/fail validation")
    required_external = []
    for section in ["construction_input_package", "boundary_condition_input_package", "climate_and_solar_input_package"]:
        package = manifest.get(section, {})
        if isinstance(package, Mapping) and "external_reference" in str(package.get("status", "")):
            required_external.append(section)
    return {
        "audit_id": "ISO52016_PROC_7_2_CASE_INPUT_MANIFEST_VALIDATION",
        "case_identifier": case_id,
        "required_sections_checked": list(_REQUIRED_PACKAGE_SECTIONS),
        "missing_sections": missing_sections,
        "external_reference_required_sections": required_external,
        "errors": errors,
        "manifest_complete_for_runnable_verification": not errors and not required_external,
        "status": "ready" if not errors and not required_external else "external_reference_required",
    }


validate_case_input_manifest_7_2.__doc__ = _doc(
    "Validate structural completeness and external-reference blockers for one Clause 7.2 case manifest.",
    "7.2.2 to 7.2.4",
    "Verification input package validation checklist",
    "ISO52016_PROC_7_2_CASE_INPUT_MANIFEST_VALIDATION",
    "ready = required sections present and no external-reference-required sections and explicit tolerance policy present.",
    "dimensionless validation status",
    "tests/test_hourly_verification_input_package.py::test_manifest_validation_reports_external_references",
    "Validation checks manifest structure and source status only; it does not execute the full hourly model.",
    "validate_case_input_manifest_7_2(build_case_input_manifest_7_2('600'))['status']",
    "'external_reference_required'",
)


def build_reference_output_manifest_7_2(case_identifier: str) -> dict[str, Any]:
    case_id = str(case_identifier)
    if case_id not in _VALID_CASE_IDS:
        raise ValueError(f"case_identifier must be one of {sorted(_VALID_CASE_IDS)}")
    metadata = load_hourly_verification_cases_metadata()
    selected_reference_values = dict(metadata["selected_reference_values"].get(case_id, {}))
    required_fields = list(_OUTPUT_REQUIREMENTS)
    if case_id in _FREE_FLOATING_CASE_IDS:
        required_fields = [field for field in required_fields if "heating_need" not in field and "cooling_need" not in field]
    return {
        "audit_id": "ISO52016_PROC_7_2_REFERENCE_OUTPUT_MANIFEST",
        "case_identifier": case_id,
        "required_output_fields": required_fields,
        "reference_tables": ["28", "29", "30", "31", "32", "33", "34"],
        "selected_reference_values": selected_reference_values,
        "full_reference_status": "partial_selected_values_only_external_reference_required_for_complete_tables_28_to_34",
        "comparison_ready": False,
    }


build_reference_output_manifest_7_2.__doc__ = _doc(
    "Build the required-output and reference-output manifest for one Clause 7.2 case.",
    "7.2.4",
    "Tables 28-34 reference output package",
    "ISO52016_PROC_7_2_REFERENCE_OUTPUT_MANIFEST",
    "Reference manifest = required output fields + selected digitized reference values + complete-reference blocker status.",
    "mixed output/reference metadata",
    "tests/test_hourly_verification_input_package.py::test_reference_output_manifest_contains_selected_annual_values",
    "Only selected reference values are digitized; complete Tables 28-34 remain an explicit source requirement.",
    "build_reference_output_manifest_7_2('600')['selected_reference_values']['annual_heating_need_kwh_table_28']",
    "5133.0",
)


def assess_clause72_input_package_readiness(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = dict(_as_mapping(input_data, "input_data"))
    required_flags = {
        "case_input_manifests_created": bool(data.get("case_input_manifests_created", False)),
        "complete_input_tables_digitized": bool(data.get("complete_input_tables_digitized", False)),
        "full_year_hourly_climate_and_solar_series_available": bool(data.get("full_year_hourly_climate_and_solar_series_available", False)),
        "full_reference_outputs_digitized": bool(data.get("full_reference_outputs_digitized", False)),
        "explicit_tolerance_policy_defined": bool(data.get("explicit_tolerance_policy_defined", False)),
        "hourly_solver_execution_available": bool(data.get("hourly_solver_execution_available", False)),
    }
    blockers = [name for name, ok in required_flags.items() if not ok]
    return {
        "audit_id": "ISO52016_PROC_7_2_INPUT_PACKAGE_READINESS",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.2",
        "required_flags": required_flags,
        "blockers": blockers,
        "ready_for_runnable_verification": not blockers,
        "status": "ready" if not blockers else "external_reference_required",
    }


assess_clause72_input_package_readiness.__doc__ = _doc(
    "Assess whether the Clause 7.2 input/reference package is ready for runnable verification.",
    "7.2.2 to 7.2.4",
    "Verification package readiness checklist",
    "ISO52016_PROC_7_2_INPUT_PACKAGE_READINESS",
    "ready = all required source and execution flags are true.",
    "dimensionless readiness status",
    "tests/test_hourly_verification_input_package.py::test_readiness_reports_missing_reference_outputs",
    "Readiness is caller-declared and structural; it does not inspect hidden source files.",
    "assess_clause72_input_package_readiness({})['ready_for_runnable_verification']",
    "False",
)


def compare_reference_metric_set_7_2(
    *,
    case_identifier: str,
    calculated_results: Mapping[str, float],
    reference_values: Mapping[str, float],
    tolerance_policy: Mapping[str, Any],
) -> list[dict[str, Any]]:
    case_id = str(case_identifier)
    if case_id not in _VALID_CASE_IDS:
        raise ValueError(f"case_identifier must be one of {sorted(_VALID_CASE_IDS)}")
    policy = build_clause72_tolerance_policy(tolerance_policy)
    if policy["policy_status"] != "explicit":
        raise ValueError("explicit metric tolerances are required for Clause 7.2 comparisons")
    rows = []
    for metric_id, calculated in calculated_results.items():
        if metric_id not in reference_values:
            raise ValueError(f"missing reference value for metric {metric_id}")
        metric_policy = policy["metric_tolerances"].get(metric_id)
        if metric_policy is None or metric_policy.get("absolute_tolerance") is None:
            raise ValueError(f"missing absolute tolerance for metric {metric_id}")
        rows.append(
            compare_verification_scalar_result_7_2(
                case_identifier=case_id,
                metric_id=str(metric_id),
                calculated_value=float(calculated),
                reference_value=float(reference_values[metric_id]),
                tolerance_abs=float(metric_policy["absolute_tolerance"]),
            )
        )
    return rows


compare_reference_metric_set_7_2.__doc__ = _doc(
    "Compare a set of caller-supplied calculated Clause 7.2 metrics against explicit reference values.",
    "7.2.4",
    "Tables 28-34 result comparison package",
    "ISO52016_PROC_7_2_REFERENCE_METRIC_SET_COMPARISON",
    "For each metric: absolute_error = calculated - reference; pass if |absolute_error| <= explicit absolute tolerance.",
    "same units as compared metrics",
    "tests/test_hourly_verification_input_package.py::test_metric_set_comparison_requires_explicit_tolerance",
    "Only compares caller-supplied values; it does not execute the hourly solver.",
    "compare_reference_metric_set_7_2(case_identifier='600', calculated_results={'annual_heating_need_kwh': 1}, reference_values={'annual_heating_need_kwh': 1}, tolerance_policy={'mode': 'absolute', 'metric_tolerances': {'annual_heating_need_kwh': {'absolute_tolerance': 0, 'unit': 'kWh'}}})[0]['pass_fail']",
    "'pass'",
)


def summarize_hourly_method_verification_case_input_package_7_2(input_data: Mapping[str, Any]) -> dict[str, Any]:
    data = dict(_as_mapping(input_data, "input_data"))
    case_ids = _as_case_list(data.get("case_identifiers"))
    tolerance_policy_input = data.get("tolerance_policy") if isinstance(data.get("tolerance_policy"), Mapping) else None
    case_manifests = [build_case_input_manifest_7_2(case_id, tolerance_policy_input) for case_id in case_ids]
    manifest_validations = [validate_case_input_manifest_7_2(manifest) for manifest in case_manifests]
    readiness = assess_clause72_input_package_readiness(data.get("readiness_flags", {}) if isinstance(data.get("readiness_flags", {}), Mapping) else {})
    comparisons = []
    comparison_input = data.get("comparison_input")
    if isinstance(comparison_input, Mapping):
        comparisons = compare_reference_metric_set_7_2(
            case_identifier=str(comparison_input["case_identifier"]),
            calculated_results=comparison_input["calculated_results"],
            reference_values=comparison_input["reference_values"],
            tolerance_policy=comparison_input["tolerance_policy"],
        )
    return {
        "audit_id": "ISO52016_PROC_7_2_VERIFICATION_INPUT_PACKAGE_SUMMARY",
        "standard": STANDARD_NAME,
        "version": STANDARD_VERSION,
        "clause": "7.2",
        "purpose": "prepare Clause 7.2 verification case input/reference package and tolerance policy without claiming full runnable verification",
        "case_count": len(case_manifests),
        "case_manifests": case_manifests,
        "manifest_validations": manifest_validations,
        "readiness": readiness,
        "comparisons": comparisons,
        "verification_passed": bool(comparisons) and readiness["ready_for_runnable_verification"] and all(row["pass_fail"] == "pass" for row in comparisons),
        "release_gate": "clause_7_2_runnable_verification_not_claimed_until_complete_reference_inputs_and_solver_execution_are_present",
    }


summarize_hourly_method_verification_case_input_package_7_2.__doc__ = _doc(
    "Summarize Clause 7.2 case manifests, readiness blockers, tolerance policy, and optional comparisons.",
    "7.2.2 to 7.2.4",
    "Hourly method verification case input/reference package",
    "ISO52016_PROC_7_2_VERIFICATION_INPUT_PACKAGE_SUMMARY",
    "Summary = selected case manifests + manifest validations + readiness flags + optional comparison rows.",
    "mixed verification package metadata",
    "tests/test_hourly_verification_input_package.py::test_summary_builds_two_cases_and_release_gate",
    "The summary deliberately does not claim runnable verification while source data or full reference outputs are missing.",
    "summarize_hourly_method_verification_case_input_package_7_2({'case_identifiers': ['600']})['case_count']",
    "1",
)


def write_hourly_verification_input_package_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    data = dict(_as_mapping(summary, "summary"))
    output_path = Path(output_dir)
    output_path.mkdir(parents=True, exist_ok=True)
    json_path = output_path / f"{file_stem}.json"
    md_path = output_path / f"{file_stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    blockers = data.get("readiness", {}).get("blockers", [])
    md_path.write_text(
        "# Clause 7.2 hourly verification input package\n\n"
        f"Clause: `{data.get('clause')}`\n\n"
        f"Case count: `{data.get('case_count')}`\n\n"
        f"Readiness status: `{data.get('readiness', {}).get('status')}`\n\n"
        f"Release gate: `{data.get('release_gate')}`\n\n"
        f"Blockers: `{', '.join(blockers) if blockers else 'none'}`\n",
        encoding="utf-8",
    )
    return {"json_report_path": str(json_path), "markdown_report_path": str(md_path)}


write_hourly_verification_input_package_report_files.__doc__ = _doc(
    "Write JSON and Markdown reports for the Clause 7.2 verification input package summary.",
    "7.2.2 to 7.2.4",
    "Verification input package report output procedure",
    "ISO52016_PROC_7_2_WRITE_INPUT_PACKAGE_REPORT",
    "Serialize summary to JSON and write a concise Markdown status report.",
    "filesystem paths",
    "tests/test_hourly_verification_input_package.py::test_write_input_package_report_files",
    "Markdown output is a concise audit report and not a full verification report.",
    "write_hourly_verification_input_package_report_files({'clause': '7.2'}, '.', 'tmp')['json_report_path'].endswith('.json')",
    "True",
)
