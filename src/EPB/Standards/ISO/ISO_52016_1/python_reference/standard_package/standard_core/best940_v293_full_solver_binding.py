"""BESTEST940 v2.93 full neutral-input to package hourly-solver binding.

This module uses the single workbook ``Demo_ISO_52016-1_v2.93_BEST940_2025-08-12.xlsm``
through the v0.74 neutral extraction metadata and binds those inputs to the package hourly
solver interface. The module deliberately separates input binding from numerical equivalence:
it does not execute Excel VBA, does not use ``Code.txt`` for validation, and does not claim
that package-generated hourly temperatures/loads match cached Excel ``Output_t`` yet.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.75_best940_v293_full_neutral_input_to_hourly_solver_binding"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best940_v293_full_solver_binding_v075.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def load_best940_v293_full_solver_binding_metadata_v0_75() -> dict[str, Any]:
    """
    Summary:
        Load the BESTEST940 v2.93 full neutral-input to hourly-solver binding metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3, 6.5, 6.5.5, 6.5.6, 6.5.15, and 7.2
        Annex: None
        Equation/Table: Method_input/Input_GrFl/Input_0/Input_p/Input_t/ClimDat_t to package hourly Matrix A / Vector B route
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_FULL_SOLVER_BINDING_METADATA_V075
        Normative status: validation support procedure / solver input binding register

    Mathematical form:
        metadata = JSON(data/best940_v293_full_solver_binding_v075.json).

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Source policy, workbook-source metadata, solver binding manifest, derived solver input contract, and execution gate.

    Assumptions:
        - The single v2.93 BEST940 workbook is the validation source.
        - Cached Excel outputs are reference targets for later comparison.
        - Code.txt is ignored for validation.

    Sign convention:
        Positive hourly load is heating and negative hourly load is cooling.

    Unit convention:
        Workbook units are preserved: W, kWh, °C, m², m³, W/K, and W/(m²·K).

    Applicability:
        Applies only to the uploaded BEST940 v2.93 workbook route.

    Limitations:
        - Does not execute the full package hourly time loop.
        - Does not generate package Output_t-equivalent results.
        - Does not claim final Clause 7.2 validation.

    Raises:
        OSError: If the metadata file cannot be read.
        json.JSONDecodeError: If the metadata file is malformed.
        ValueError: If the package version marker is unexpected.

    Examples:
        >>> load_best940_v293_full_solver_binding_metadata_v0_75()["workbook_source"]["case_id"]
        'BESTEST940'

    Tests:
        Unit tests: tests/test_best940_v293_full_solver_binding.py.

    Implementation notes:
        This function is read-only and does not open or mutate the workbook.
    """
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in v0.75 metadata")
    return data


def build_best940_v293_hourly_solver_binding_manifest_v0_75(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the explicit sheet-to-package hourly-solver binding manifest for BESTEST940 v2.93.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 and 6.5 hourly calculation input route, with Clause 7.2 BEST940 validation support
        Annex: None
        Equation/Table: Workbook input sheets to package hourly solver entrypoints
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_HOURLY_SOLVER_BINDING_MANIFEST_V075
        Normative status: validation support procedure / input binding map

    Mathematical form:
        manifest = metadata.solver_binding_manifest.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.75 metadata object.
            Valid range: Must contain solver_binding_manifest when supplied.
            Source: load_best940_v293_full_solver_binding_metadata_v0_75 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Ordered package hourly-solver route, sheet mapping, required input list, and binding coverage.

    Assumptions:
        The binding manifest is a contract check, not a thermal calculation.

    Sign convention:
        Sign convention is inherited by the solver execution route.

    Unit convention:
        Units are preserved in the target package contract.

    Applicability:
        Applies to the v2.93 BEST940 workbook only.

    Limitations:
        Raw 9504-hour climate/profile vectors are not embedded in the package in v0.75.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> build_best940_v293_hourly_solver_binding_manifest_v0_75()["status"].startswith("passed")
        True

    Tests:
        Unit tests: tests/test_best940_v293_full_solver_binding.py.

    Implementation notes:
        The manifest is intentionally explicit about release-gated fields.
    """
    metadata = load_best940_v293_full_solver_binding_metadata_v0_75() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("solver_binding_manifest"), "solver_binding_manifest"))


def build_best940_v293_package_solver_input_contract_v0_75(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Build the derived package hourly-solver input contract for BESTEST940 v2.93.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.5 and 6.5.6
        Annex: None
        Equation/Table: Package Matrix A / Vector B solver input contract
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_PACKAGE_SOLVER_INPUT_CONTRACT_V075
        Normative status: validation support procedure / solver input contract

    Mathematical form:
        contract = metadata.derived_solver_input_contract.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.75 metadata object.
            Valid range: Must contain derived_solver_input_contract when supplied.
            Source: load_best940_v293_full_solver_binding_metadata_v0_75 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed workbook/package input units
        Meaning: Zone, element, profile, calculation-period, initial-state, and load-convention contract.

    Assumptions:
        The input contract comes from the v0.74 neutral extraction of the same workbook.

    Sign convention:
        Positive load is heating; negative load is cooling.

    Unit convention:
        Areas are m²; volumes are m³; loads are W; energies are kWh; temperatures are °C.

    Applicability:
        Applies to a one-zone BESTEST940 hourly route.

    Limitations:
        The contract is not a full raw time-series payload.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> build_best940_v293_package_solver_input_contract_v0_75()["thermal_zone"]["useful_floor_area_m2"]
        48.0

    Tests:
        Unit tests: tests/test_best940_v293_full_solver_binding.py.

    Implementation notes:
        This function does not silently infer missing national choices.
    """
    metadata = load_best940_v293_full_solver_binding_metadata_v0_75() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("derived_solver_input_contract"), "derived_solver_input_contract"))


def validate_best940_v293_solver_binding_completeness_v0_75(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Validate that all declared BESTEST940 workbook input blocks are assigned to the package hourly-solver interface.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input completeness and 6.5 hourly calculation route
        Annex: None
        Equation/Table: Input block completeness gate
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_SOLVER_BINDING_COMPLETENESS_CHECK_V075
        Normative status: validation support release gate

    Mathematical form:
        complete = all(required_binding_checks except numerical-run gate).

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.75 metadata object.
            Valid range: Must contain binding_checks when supplied.
            Source: load_best940_v293_full_solver_binding_metadata_v0_75 or caller.

    Returns:
        Type: dict[str, object]
        Unit: dimensionless booleans/status
        Meaning: Completeness status, raw check flags, and the numeric execution gate.

    Assumptions:
        Binding completeness is separate from numerical solver equivalence.

    Sign convention:
        Not applicable.

    Unit convention:
        Not applicable.

    Applicability:
        Applies to v0.75 validation-source binding.

    Limitations:
        Does not prove numeric equivalence with Excel Output_t.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> validate_best940_v293_solver_binding_completeness_v0_75()["binding_status"]
        'passed'

    Tests:
        Unit tests: tests/test_best940_v293_full_solver_binding.py.

    Implementation notes:
        The numeric-run readiness flag is reported separately and is expected to remain false in v0.75.
    """
    metadata = load_best940_v293_full_solver_binding_metadata_v0_75() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    checks = dict(_as_mapping(metadata.get("binding_checks"), "binding_checks"))
    required = [
        "input_blocks_present", "active_element_count_matches_v074", "time_axis_matches_workbook",
        "profile_summary_bound", "cached_reference_targets_available", "code_txt_excluded",
    ]
    missing_or_false = [key for key in required if checks.get(key) is not True]
    return {
        "binding_status": "passed" if not missing_or_false else "failed",
        "missing_or_false_checks": missing_or_false,
        "ready_for_next_numerical_solver_run": bool(checks.get("ready_for_next_numerical_solver_run")),
        "reason_not_ready_for_final_numeric_run": checks.get("reason_not_ready_for_final_numeric_run"),
        "checks": checks,
    }


def compare_best940_v293_package_solver_status_to_cached_excel_v0_75(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Report the current package hourly-solver execution status against the cached BESTEST940 Excel targets.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 verification support, linked to 6.5.4.2 and 6.5.15
        Annex: None
        Equation/Table: Cached Output_t/Output_m comparison target status
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_SOLVER_STATUS_TO_CACHED_EXCEL_V075
        Normative status: validation support release gate

    Mathematical form:
        status = metadata.package_solver_execution_status plus cached annual targets.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.75 metadata object.
            Valid range: Must contain package_solver_execution_status and cached_excel_reference_targets when supplied.
            Source: load_best940_v293_full_solver_binding_metadata_v0_75 or caller.

    Returns:
        Type: dict[str, object]
        Unit: kWh and status metadata
        Meaning: Current numerical comparison status and cached annual reference targets.

    Assumptions:
        Cached workbook values were already calculated before upload.

    Sign convention:
        Cooling target is reported as a positive annual need.

    Unit convention:
        Annual targets are kWh.

    Applicability:
        Applies to the v2.93 BEST940 workbook only.

    Limitations:
        No package-generated Output_t-equivalent result exists in v0.75.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> compare_best940_v293_package_solver_status_to_cached_excel_v0_75()["package_solver_outputs_available"]
        False

    Tests:
        Unit tests: tests/test_best940_v293_full_solver_binding.py.

    Implementation notes:
        This prevents accidental overclaiming of validation status.
    """
    metadata = load_best940_v293_full_solver_binding_metadata_v0_75() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    status = dict(_as_mapping(metadata.get("package_solver_execution_status"), "package_solver_execution_status"))
    targets = _as_mapping(metadata.get("cached_excel_reference_targets"), "cached_excel_reference_targets")
    annual = dict(_as_mapping(targets.get("annual"), "cached_excel_reference_targets.annual"))
    status["cached_excel_annual_heating_kwh"] = annual.get("heating_kwh")
    status["cached_excel_annual_cooling_kwh"] = annual.get("cooling_kwh")
    return status


def summarize_best940_v293_full_solver_binding_v0_75(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Summarize the v0.75 BESTEST940 neutral-input to package hourly-solver binding.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3, 6.5, 7.1, and 7.2
        Annex: None
        Equation/Table: Solver binding report summary
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_FULL_SOLVER_BINDING_SUMMARY_V075
        Normative status: validation support summary

    Mathematical form:
        summary = source + manifest + contract + completeness + execution_status.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.75 metadata object.
            Valid range: Must be a valid v0.75 metadata mapping.
            Source: load_best940_v293_full_solver_binding_metadata_v0_75 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed report data
        Meaning: Complete summary for JSON/Markdown reporting and audit output.

    Assumptions:
        The workbook is the single validation source and Code.txt remains ignored.

    Sign convention:
        Positive heating, negative cooling for hourly loads.

    Unit convention:
        Units are stored next to field names or inherited from the v0.74 neutral schema.

    Applicability:
        Applies to v0.75 BEST940 validation-source binding.

    Limitations:
        Does not execute the full time loop and does not prove Output_t equivalence.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> summarize_best940_v293_full_solver_binding_v0_75()["binding_completeness"]["binding_status"]
        'passed'

    Tests:
        Unit tests: tests/test_best940_v293_full_solver_binding.py.

    Implementation notes:
        The summary intentionally includes the execution gate in the same report.
    """
    metadata = load_best940_v293_full_solver_binding_metadata_v0_75() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return {
        "audit_id": metadata.get("audit_id"),
        "package_version": metadata.get("package_version"),
        "workbook_source": metadata.get("workbook_source"),
        "validation_source_policy": metadata.get("validation_source_policy"),
        "solver_binding_manifest": build_best940_v293_hourly_solver_binding_manifest_v0_75(metadata),
        "solver_input_contract": build_best940_v293_package_solver_input_contract_v0_75(metadata),
        "binding_completeness": validate_best940_v293_solver_binding_completeness_v0_75(metadata),
        "solver_execution_status": compare_best940_v293_package_solver_status_to_cached_excel_v0_75(metadata),
        "next_step": metadata.get("next_step"),
    }


def write_best940_v293_full_solver_binding_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for the v0.75 BESTEST940 solver-binding step.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and 7.2 verification support
        Annex: None
        Equation/Table: BEST940 v2.93 hourly solver-binding report
        Audit ID: ISO52016_PROC_7_2_WRITE_BEST940_V293_FULL_SOLVER_BINDING_REPORT_V075
        Normative status: validation support report writer

    Mathematical form:
        files = write(JSON(summary), Markdown(summary)).

    Parameters:
        summary:
            Type: dict[str, object]
            Unit: mixed metadata
            Meaning: Summary returned by summarize_best940_v293_full_solver_binding_v0_75.
            Valid range: Must contain workbook_source, solver_binding_manifest, binding_completeness, and solver_execution_status.
            Source: this module or caller.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory to receive report files.
            Valid range: Writable path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Stem for JSON and Markdown reports.
            Valid range: Non-empty string.
            Source: caller.

    Returns:
        Type: dict[str, str]
        Unit: path strings
        Meaning: Paths to the generated JSON and Markdown report files.

    Assumptions:
        The summary object has already been created by this module.

    Sign convention:
        Included only as text in the report.

    Unit convention:
        Numeric values retain source units.

    Applicability:
        Applies to v0.75 reporting.

    Limitations:
        Report writing performs no thermal calculation.

    Raises:
        ValueError: If summary or file_stem is invalid.
        OSError: If files cannot be written.

    Examples:
        >>> s = summarize_best940_v293_full_solver_binding_v0_75()
        >>> sorted(write_best940_v293_full_solver_binding_report_files(s, 'reports', 'tmp').keys())
        ['json', 'markdown']

    Tests:
        Unit tests: tests/test_best940_v293_full_solver_binding.py.

    Implementation notes:
        Markdown is concise; the JSON report is the full audit record.
    """
    if not isinstance(file_stem, str) or not file_stem:
        raise ValueError("file_stem must be a non-empty string")
    summary_map = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(summary_map, indent=2, ensure_ascii=False), encoding="utf-8")
    source = _as_mapping(summary_map.get("workbook_source", {}), "summary.workbook_source")
    manifest = _as_mapping(summary_map.get("solver_binding_manifest", {}), "summary.solver_binding_manifest")
    completeness = _as_mapping(summary_map.get("binding_completeness", {}), "summary.binding_completeness")
    status = _as_mapping(summary_map.get("solver_execution_status", {}), "summary.solver_execution_status")
    md = [
        "# BESTEST940 v2.93 full neutral-input to hourly-solver binding — v0.75",
        "",
        f"Workbook: `{source.get('file_name')}`",
        f"Case: `{source.get('case_id')}`",
        "",
        "## Binding status",
        "",
        f"- Binding manifest status: `{manifest.get('status')}`",
        f"- Binding completeness: `{completeness.get('binding_status')}`",
        f"- Total macro steps: {summary_map.get('solver_input_contract', {}).get('calculation_period', {}).get('total_rows_in_macro_time_axis')}",
        f"- Full-year hours: {summary_map.get('solver_input_contract', {}).get('calculation_period', {}).get('full_year_hours')}",
        "",
        "## Numerical execution gate",
        "",
        f"- Status: `{status.get('status')}`",
        f"- Package solver outputs available: `{status.get('package_solver_outputs_available')}`",
        f"- Output_t-equivalent compared to cached Excel: `{status.get('output_t_equivalent_compared_to_cached_excel')}`",
        f"- Cached Excel annual heating target: {status.get('cached_excel_annual_heating_kwh')} kWh",
        f"- Cached Excel annual cooling target: {status.get('cached_excel_annual_cooling_kwh')} kWh",
        "",
        "No Excel VBA macro was executed, Code.txt is ignored for validation, and no final Clause 7.2 validation/certification is claimed.",
        "",
        f"Next step: `{summary_map.get('next_step')}`",
    ]
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}
