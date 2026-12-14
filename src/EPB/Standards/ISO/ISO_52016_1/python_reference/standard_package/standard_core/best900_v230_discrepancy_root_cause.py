"""BESTEST900 v2.30 discrepancy root-cause diagnostics.

This module analyses the v0.86 BESTEST900 package-versus-Clause-7.2 discrepancy.
No Excel calculation workbook is available for BESTEST900, so the diagnostic is
conservative: it compares the package output pattern against the digitized reference
patterns and classifies likely causes without claiming validation pass.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

from .best900_v230_clause72_time_loop_execution import (
    load_best900_v230_clause72_time_loop_metadata_v0_86,
)

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.87_best900_reference_discrepancy_root_cause_solar_mass_or_reference_mapping"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best900_v230_discrepancy_root_cause_v087.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def _mae(a: list[float], b: list[float]) -> float:
    if len(a) != len(b):
        raise ValueError("Vectors must have equal length")
    return float(sum(abs(float(x) - float(y)) for x, y in zip(a, b)) / len(a))


def _max_abs(a: list[float], b: list[float]) -> float:
    if len(a) != len(b):
        raise ValueError("Vectors must have equal length")
    return float(max(abs(float(x) - float(y)) for x, y in zip(a, b)))


def load_best900_v230_discrepancy_root_cause_metadata_v0_87() -> dict[str, Any]:
    """
    Summary:
        Load the v0.87 BESTEST900 discrepancy root-cause metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 quality reporting and 7.2 hourly method verification
        Annex: None
        Equation/Table: BESTEST900 Tables 28-34 discrepancy diagnostics
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_ROOT_CAUSE_METADATA_V087
        Normative status: validation diagnostic record

    Mathematical form:
        metadata = JSON(data/best900_v230_discrepancy_root_cause_v087.json).

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed diagnostic metadata
        Meaning: Stored v0.87 root-cause evidence, candidate classifications, claim gates, and limitations.

    Assumptions:
        The stored metadata was generated from the v0.86 execution and the digitized Clause 7.2 reference tables.

    Sign convention:
        Package loads are positive for heating and negative for cooling; cooling energy is reported as positive magnitude.

    Unit convention:
        Energy values are kWh, peak loads are kW, temperatures are °C or K differences.

    Applicability:
        Applies only to BESTEST900 v2.30 without a cached calculation workbook.

    Limitations:
        This diagnostic does not re-execute Excel VBA and does not prove Clause 7.2 validation pass.

    Raises:
        OSError: If the metadata file cannot be read.
        json.JSONDecodeError: If the metadata file is malformed.
        ValueError: If the package version marker is unexpected.

    Examples:
        >>> load_best900_v230_discrepancy_root_cause_metadata_v0_87()["case_id"]
        'BESTEST900'

    Tests:
        Unit tests: tests/test_best900_v230_discrepancy_root_cause.py.

    Implementation notes:
        Stored loading is used by the report writers to avoid expensive repeated diagnostics in normal runs.
    """
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in v0.87 metadata")
    return data


def evaluate_best900_v230_discrepancy_root_cause_v0_87(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Evaluate likely causes of the BESTEST900 v0.86 reference-table discrepancy.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5 hourly method and 7.2 verification result comparison
        Annex: None
        Equation/Table: Tables 28, 29, 30, and 31 diagnostic cross-comparison for BESTEST900
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_ROOT_CAUSE_DIAGNOSTIC_V087
        Normative status: validation-support diagnostic, not a pass/fail validation claim

    Mathematical form:
        Compare package monthly heating/cooling vectors to the assigned reference heating/cooling vectors and to swapped-category alternatives.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed execution/comparison metadata
            Meaning: Optional v0.86 summary object; if omitted, v0.86 metadata is loaded.
            Valid range: Must contain execution, reference_targets, and comparison when supplied.
            Source: load_best900_v230_clause72_time_loop_metadata_v0_86 or caller.

    Returns:
        Type: dict[str, object]
        Unit: kWh, kW, K, %, and categorical classifications
        Meaning: Candidate root-cause evidence and conservative diagnostic classification.

    Assumptions:
        The v0.86 input binding correctly represents the supplied BESTEST900 v2.30 input workbook and DRYCOLD vectors.

    Sign convention:
        Positive signed load is heating; cooling energy is the magnitude of negative load.

    Unit convention:
        Monthly and annual energies are kWh; peak loads are kW; temperature differences are K.

    Applicability:
        Applies only to the no-.xlsm BESTEST900 route where only reference tables are available.

    Limitations:
        The function can identify dominant evidence patterns but cannot decide whether the standard table, input workbook, or hidden spreadsheet transformation is authoritative without an executable BESTEST900 workbook or manual standard re-digitization review.

    Raises:
        ValueError: If required v0.86 fields are missing or malformed.

    Examples:
        >>> evaluate_best900_v230_discrepancy_root_cause_v0_87()["primary_root_cause_classification"]
        'dominant_reference_energy_category_or_load_direction_mapping_issue_detected'

    Tests:
        Unit tests: tests/test_best900_v230_discrepancy_root_cause.py.

    Implementation notes:
        The diagnostic is intentionally conservative and keeps all validation-pass claim gates closed.
    """
    source = load_best900_v230_clause72_time_loop_metadata_v0_86() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    execution = _as_mapping(source["execution"], "execution")
    reference = _as_mapping(source.get("reference_targets") or source.get("clause72_reference_targets"), "reference_targets")
    comparison = _as_mapping(source["comparison"], "comparison")
    annual = _as_mapping(execution["annual"], "execution.annual")
    monthly = _as_mapping(execution["monthly"], "execution.monthly")

    package_h = [float(v) for v in monthly["heating_kwh"]]
    package_c = [float(v) for v in monthly["cooling_kwh"]]
    ref_h = [float(v) for v in reference["monthly_heating_need_kwh"]]
    ref_c = [float(v) for v in reference["monthly_cooling_need_kwh"]]

    assigned = {
        "annual_heating_difference_kwh": float(annual["heating_kwh"] - float(reference["annual_heating_need_kwh"])),
        "annual_cooling_difference_kwh": float(annual["cooling_kwh"] - float(reference["annual_cooling_need_kwh"])),
        "monthly_heating_mae_kwh": _mae(package_h, ref_h),
        "monthly_cooling_mae_kwh": _mae(package_c, ref_c),
        "monthly_heating_max_abs_kwh": _max_abs(package_h, ref_h),
        "monthly_cooling_max_abs_kwh": _max_abs(package_c, ref_c),
    }
    swapped_category = {
        "package_cooling_vs_reference_heating_annual_difference_kwh": float(annual["cooling_kwh"] - float(reference["annual_heating_need_kwh"])),
        "package_cooling_vs_reference_heating_monthly_mae_kwh": _mae(package_c, ref_h),
        "package_cooling_vs_reference_heating_monthly_max_abs_kwh": _max_abs(package_c, ref_h),
        "package_heating_vs_reference_cooling_annual_difference_kwh": float(annual["heating_kwh"] - float(reference["annual_cooling_need_kwh"])),
        "package_heating_vs_reference_cooling_monthly_mae_kwh": _mae(package_h, ref_c),
        "package_heating_vs_reference_cooling_monthly_max_abs_kwh": _max_abs(package_h, ref_c),
    }
    cooling_to_heating_improvement = abs(assigned["annual_cooling_difference_kwh"]) / max(abs(swapped_category["package_cooling_vs_reference_heating_annual_difference_kwh"]), 1e-9)
    candidates = [
        {
            "candidate": "reference_energy_category_or_load_direction_mapping",
            "classification": "dominant_cause_detected_not_auto_corrected",
            "evidence": (
                "Package cooling energy is much closer to the assigned BESTEST900 reference heating table than to the assigned reference cooling table. "
                "This points to reference-table category/sign interpretation or hidden calculation-workbook routing, not to a simple numeric tolerance issue."
            ),
            "quantitative_evidence": {
                "package_annual_cooling_kwh": float(annual["cooling_kwh"]),
                "reference_annual_heating_kwh": float(reference["annual_heating_need_kwh"]),
                "reference_annual_cooling_kwh": float(reference["annual_cooling_need_kwh"]),
                "cooling_minus_reference_heating_kwh": swapped_category["package_cooling_vs_reference_heating_annual_difference_kwh"],
                "cooling_minus_reference_cooling_kwh": assigned["annual_cooling_difference_kwh"],
                "annual_closeness_improvement_factor": float(cooling_to_heating_improvement),
                "monthly_mae_cooling_vs_reference_heating_kwh": swapped_category["package_cooling_vs_reference_heating_monthly_mae_kwh"],
            },
        },
        {
            "candidate": "solar_gain_magnitude_or_orientation_mapping",
            "classification": "not_primary_from_available_evidence_secondary_check_required",
            "evidence": (
                "A pure solar-magnitude error would normally also disturb annual operative temperature and peak-load patterns. "
                "The annual average operative-temperature difference in v0.86 is only about 0.1 K and peak-load errors are comparatively small."
            ),
            "quantitative_evidence": {
                "annual_average_operative_temperature_difference_k": comparison["metrics"]["annual_average_operative_temperature_c"]["difference"],
                "peak_heating_difference_kw": comparison["metrics"]["peak_heating_kw"]["difference"],
                "peak_cooling_difference_kw": comparison["metrics"]["peak_cooling_kw"]["difference"],
            },
        },
        {
            "candidate": "heavy_mass_areal_capacity_or_node_distribution",
            "classification": "not_primary_from_available_evidence_secondary_check_required",
            "evidence": (
                "Mass distribution may still require a later targeted check, but the observed discrepancy is dominated by heating/cooling category direction rather than by a smooth thermal-capacitance bias."
            ),
            "quantitative_evidence": {
                "package_annual_heating_kwh": float(annual["heating_kwh"]),
                "reference_annual_heating_kwh": float(reference["annual_heating_need_kwh"]),
                "package_annual_cooling_kwh": float(annual["cooling_kwh"]),
                "reference_annual_cooling_kwh": float(reference["annual_cooling_need_kwh"]),
            },
        },
        {
            "candidate": "hidden_calculation_workbook_transformation_missing",
            "classification": "open_secondary_blocker",
            "evidence": (
                "No BESTEST900 .xlsm workbook is available, so workbook-side transformations between input-only sheets and actual Output_t cannot be compared."
            ),
            "quantitative_evidence": {"cached_best900_xlsm_available": False},
        },
    ]
    return {
        "primary_root_cause_classification": "dominant_reference_energy_category_or_load_direction_mapping_issue_detected",
        "assigned_reference_comparison": assigned,
        "swapped_category_diagnostic": swapped_category,
        "candidate_classifications": candidates,
        "correction_applied": False,
        "validation_pass_claim_allowed": False,
        "recommended_action": "Re-check BESTEST900 Table 28/29 category mapping and load-sign interpretation against the source standard and/or obtain an executable BESTEST900 calculation workbook; do not tune solar or mass parameters first.",
    }


def build_best900_v230_discrepancy_status_matrix_v0_87(input_data: Mapping[str, Any] | None = None) -> list[dict[str, Any]]:
    """
    Summary:
        Build the v0.87 BESTEST900 discrepancy-status matrix.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 and 7.2
        Annex: None
        Equation/Table: BESTEST900 root-cause status matrix
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_ROOT_CAUSE_STATUS_MATRIX_V087
        Normative status: validation-status helper

    Mathematical form:
        status_matrix = f(root_cause_diagnostic, v0.86 failed comparison, unavailable cached workbook).

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed diagnostic metadata
            Meaning: Optional v0.86 summary object.
            Valid range: Must be accepted by evaluate_best900_v230_discrepancy_root_cause_v0_87.
            Source: caller or package data.

    Returns:
        Type: list[dict[str, object]]
        Unit: dimensionless status rows
        Meaning: Claim-separated evidence matrix for BESTEST900 discrepancy handling.

    Assumptions:
        Validation status must remain conservative until a corrected comparison source is available.

    Sign convention:
        Not applicable except for load-category descriptions in row text.

    Unit convention:
        Units are embedded in evidence text and referenced diagnostic fields.

    Applicability:
        Applies only to BESTEST900 v2.30 root-cause reporting.

    Limitations:
        Status rows do not modify package solver behavior.

    Raises:
        ValueError: If supplied metadata is malformed.

    Examples:
        >>> build_best900_v230_discrepancy_status_matrix_v0_87()[-1]["claim_allowed"]
        False

    Tests:
        Unit tests: tests/test_best900_v230_discrepancy_root_cause.py.

    Implementation notes:
        This matrix is intended for audit reporting and final validation gates.
    """
    diagnostic = evaluate_best900_v230_discrepancy_root_cause_v0_87(input_data)
    return [
        {"validation_layer": "input_workbook_binding", "status": "passed_from_v0_85", "claim_allowed": True},
        {"validation_layer": "package_time_loop_execution", "status": "executed_from_v0_86", "claim_allowed": True},
        {"validation_layer": "clause72_assigned_reference_comparison", "status": "failed_from_v0_86", "claim_allowed": False},
        {
            "validation_layer": "root_cause_diagnostic",
            "status": diagnostic["primary_root_cause_classification"],
            "claim_allowed": True,
        },
        {"validation_layer": "corrected_validation_pass", "status": "not_applied_in_v0_87", "claim_allowed": False},
        {"validation_layer": "final_multi_case_clause72_validation", "status": "not_claimed", "claim_allowed": False},
        {"validation_layer": "legal_certification", "status": "not_claimed", "claim_allowed": False},
    ]


def assess_best900_v230_discrepancy_claim_gate_v0_87(input_data: Mapping[str, Any] | None = None) -> dict[str, bool]:
    """
    Summary:
        Assess claim gates after the v0.87 BESTEST900 root-cause diagnostic.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 and 7.2
        Annex: None
        Equation/Table: BESTEST900 diagnostic claim gates
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_ROOT_CAUSE_CLAIM_GATE_V087
        Normative status: audit claim gate

    Mathematical form:
        claim_gates = conservative_boolean_policy(root_cause_diagnostic).

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional source summary.
            Valid range: Must be accepted by the root-cause diagnostic function.
            Source: caller or package data.

    Returns:
        Type: dict[str, bool]
        Unit: dimensionless booleans
        Meaning: Allowed and blocked claims for the BESTEST900 route.

    Assumptions:
        A root-cause diagnostic is not equivalent to a validation pass.

    Sign convention:
        Not applicable.

    Unit convention:
        Boolean flags are dimensionless.

    Applicability:
        Applies only to v0.87 BESTEST900 discrepancy status.

    Limitations:
        Claim gates must be revisited if the reference mapping is corrected or a calculation workbook is supplied.

    Raises:
        ValueError: If supplied metadata is malformed.

    Examples:
        >>> assess_best900_v230_discrepancy_claim_gate_v0_87()["best900_clause72_pass_claim_allowed"]
        False

    Tests:
        Unit tests: tests/test_best900_v230_discrepancy_root_cause.py.

    Implementation notes:
        The diagnostic claim is allowed; the validation-pass claim is blocked.
    """
    evaluate_best900_v230_discrepancy_root_cause_v0_87(input_data)
    return {
        "input_binding_claim_allowed": True,
        "package_solver_execution_claim_allowed": True,
        "root_cause_diagnostic_claim_allowed": True,
        "best900_clause72_pass_claim_allowed": False,
        "corrected_reference_mapping_claim_allowed": False,
        "final_multi_case_validation_claim_allowed": False,
        "legal_certification_claim_allowed": False,
    }


def summarize_best900_v230_discrepancy_root_cause_v0_87(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Summarize the BESTEST900 v0.87 discrepancy root-cause diagnostic.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5 hourly method and 7.2 reference-table validation
        Annex: None
        Equation/Table: BESTEST900 root-cause summary for Tables 28-34
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_ROOT_CAUSE_SUMMARY_V087
        Normative status: validation diagnostic summary

    Mathematical form:
        summary = source metadata + diagnostic + status matrix + claim gates.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed source metadata
            Meaning: Optional v0.86 source summary.
            Valid range: Must contain v0.86 execution/comparison fields if supplied.
            Source: caller or package data.

    Returns:
        Type: dict[str, object]
        Unit: mixed report data
        Meaning: Complete v0.87 diagnostic summary for reports and audit integration.

    Assumptions:
        The direct BESTEST900 v0.86 execution result is available and remains unchanged.

    Sign convention:
        Heating is positive and cooling is negative in the underlying signed-load series.

    Unit convention:
        Energies are kWh; loads are kW; temperatures are °C/K.

    Applicability:
        Applies only to the supplied BESTEST900 v2.30 input route.

    Limitations:
        The summary identifies the dominant mismatch pattern but intentionally applies no numerical correction.

    Raises:
        ValueError: If source metadata is malformed.

    Examples:
        >>> summarize_best900_v230_discrepancy_root_cause_v0_87()["validation_status"]
        'root_cause_diagnostic_completed_no_validation_pass_claim'

    Tests:
        Unit tests: tests/test_best900_v230_discrepancy_root_cause.py.

    Implementation notes:
        Loading stored metadata is the default, while supplied input_data enables deterministic recalculation tests.
    """
    if input_data is None:
        try:
            return load_best900_v230_discrepancy_root_cause_metadata_v0_87()
        except OSError:
            source = load_best900_v230_clause72_time_loop_metadata_v0_86()
    else:
        source = dict(_as_mapping(input_data, "input_data"))
    diagnostic = evaluate_best900_v230_discrepancy_root_cause_v0_87(source)
    return {
        "package_version": PACKAGE_VERSION,
        "standard": STANDARD_NAME,
        "standard_version": STANDARD_VERSION,
        "case_id": "BESTEST900",
        "source_policy": {
            "iso52016_1_role": "hourly_zone_solver",
            "other_standard_packages_role": "preprocessors_to_be_called_through_explicit_interfaces",
            "code_txt_used_for_validation": False,
            "best900_xlsm_available": False,
        },
        "previous_execution_status": source["validation_status"],
        "previous_execution": source["execution"],
        "previous_reference_targets": source["reference_targets"],
        "previous_comparison": source["comparison"],
        "diagnostic": diagnostic,
        "validation_status_matrix": build_best900_v230_discrepancy_status_matrix_v0_87(source),
        "claim_gates": assess_best900_v230_discrepancy_claim_gate_v0_87(source),
        "validation_status": "root_cause_diagnostic_completed_no_validation_pass_claim",
        "known_limitations": [
            "No BESTEST900 .xlsm workbook with cached Output_t/Output_m/Output_details is available.",
            "v0.87 does not change the solver or apply a corrected reference mapping.",
            "The dominant evidence points to heating/cooling reference category or load-direction interpretation, but manual source-table review is still required before any correction is accepted.",
            "BESTEST900 validation pass remains blocked.",
        ],
        "recommended_next_step": "v0.88_best900_reference_table_re_digitization_and_load_sign_mapping_review",
    }


def write_best900_v230_discrepancy_root_cause_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for the v0.87 BESTEST900 discrepancy root-cause diagnostic.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 and 7.2
        Annex: None
        Equation/Table: BESTEST900 root-cause diagnostic report writer
        Audit ID: ISO52016_PROC_7_2_BEST900_V230_ROOT_CAUSE_REPORT_WRITER_V087
        Normative status: validation-support report writer

    Mathematical form:
        Write summary JSON and selected diagnostic evidence as Markdown.

    Parameters:
        summary:
            Type: dict[str, object]
            Unit: mixed report data
            Meaning: Summary from summarize_best900_v230_discrepancy_root_cause_v0_87.
            Valid range: Must contain diagnostic and claim_gates.
            Source: caller.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory receiving report files.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Basename for JSON and Markdown files.
            Valid range: Non-empty filename-safe text.
            Source: caller.

    Returns:
        Type: dict[str, str]
        Unit: filesystem paths
        Meaning: Paths to written JSON and Markdown reports.

    Assumptions:
        The output directory can be created if missing.

    Sign convention:
        Report text states that cooling is handled as positive magnitude in energy tables.

    Unit convention:
        Markdown table labels include kWh, kW, K, and booleans.

    Applicability:
        Applies to v0.87 BESTEST900 diagnostic reporting.

    Limitations:
        Report writing does not alter validation status or solver outputs.

    Raises:
        OSError: If report files cannot be written.
        ValueError: If the summary object is malformed.

    Examples:
        >>> paths = write_best900_v230_discrepancy_root_cause_report_files(summarize_best900_v230_discrepancy_root_cause_v0_87(), 'reports', 'tmp_v087')
        >>> 'markdown' in paths
        True

    Tests:
        Unit tests: tests/test_best900_v230_discrepancy_root_cause.py.

    Implementation notes:
        The Markdown report highlights that no pass/fail correction is applied in v0.87.
    """
    data = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    diag = _as_mapping(data["diagnostic"], "diagnostic")
    assigned = _as_mapping(diag["assigned_reference_comparison"], "assigned_reference_comparison")
    swapped = _as_mapping(diag["swapped_category_diagnostic"], "swapped_category_diagnostic")
    md = [
        "# BESTEST900 v2.30 discrepancy root-cause diagnostic — v0.87",
        "",
        f"Package version: `{data['package_version']}`",
        f"Validation status: `{data['validation_status']}`",
        "",
        "## Main finding",
        "",
        f"Primary classification: `{diag['primary_root_cause_classification']}`",
        "",
        "The v0.86 package execution remains a failed Clause 7.2 comparison. v0.87 identifies the dominant mismatch pattern but applies no correction and claims no validation pass.",
        "",
        "## Assigned reference comparison",
        "",
        "| Metric | Difference |",
        "|---|---:|",
        f"| Annual heating vs assigned heating reference, kWh | {assigned['annual_heating_difference_kwh']:.6f} |",
        f"| Annual cooling vs assigned cooling reference, kWh | {assigned['annual_cooling_difference_kwh']:.6f} |",
        f"| Monthly heating MAE, kWh | {assigned['monthly_heating_mae_kwh']:.6f} |",
        f"| Monthly cooling MAE, kWh | {assigned['monthly_cooling_mae_kwh']:.6f} |",
        "",
        "## Swapped-category diagnostic",
        "",
        "| Diagnostic | Value |",
        "|---|---:|",
        f"| Package cooling minus reference heating, kWh | {swapped['package_cooling_vs_reference_heating_annual_difference_kwh']:.6f} |",
        f"| Monthly MAE: package cooling vs reference heating, kWh | {swapped['package_cooling_vs_reference_heating_monthly_mae_kwh']:.6f} |",
        f"| Package heating minus reference cooling, kWh | {swapped['package_heating_vs_reference_cooling_annual_difference_kwh']:.6f} |",
        "",
        "## Candidate classification",
        "",
        "| Candidate | Classification |",
        "|---|---|",
    ]
    for row in diag["candidate_classifications"]:
        md.append(f"| {row['candidate']} | `{row['classification']}` |")
    md.extend(["", "## Claim gates", ""])
    md.extend([f"- {key}: `{value}`" for key, value in data["claim_gates"].items()])
    md.extend(["", "## Limitations", ""])
    md.extend([f"- {item}" for item in data["known_limitations"]])
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}
