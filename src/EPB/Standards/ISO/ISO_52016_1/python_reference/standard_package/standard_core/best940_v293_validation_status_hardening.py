"""BESTEST940 v2.93 Clause 7.2 reference-table report and validation-status hardening.

This module consolidates the BESTEST940 v2.93 evidence created in v0.73-v0.77 into
one explicit status matrix.  It separates cached-workbook equivalence, Clause 7.2
reference-table screening, Excel macro-execution status, multi-case validation
readiness, and certification claims.  ``Code.txt`` is not used as validation
evidence.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.78_best940_v293_clause72_reference_tables_report_and_validation_status_hardening"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best940_v293_clause72_validation_status_hardening_v078.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def load_best940_v293_validation_status_hardening_metadata_v0_78() -> dict[str, Any]:
    """
    Summary:
        Load the BESTEST940 v2.93 Clause 7.2 reference-table and validation-status hardening metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 and 7.2 validation reporting support
        Annex: None
        Equation/Table: Clause 7.2 Tables 28-34 screening and cached workbook equivalence status
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_VALIDATION_STATUS_HARDENING_METADATA_V078
        Normative status: validation support metadata / audit-status procedure

    Mathematical form:
        metadata = JSON(data/best940_v293_clause72_validation_status_hardening_v078.json).

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Consolidated evidence matrix, source policy, reference-table screening summary, claim gates, and limitations.

    Assumptions:
        - v0.73, v0.76 and v0.77 evidence files were generated from the same uploaded BESTEST940 v2.93 workbook.
        - The workbook values are cached outputs, not newly calculated Excel VBA outputs.
        - Code.txt is excluded from validation evidence.

    Sign convention:
        Heating/cooling load signs follow the package convention used in prior reports: positive means heating and negative means cooling.

    Unit convention:
        Energy is kWh, load is W or kW-equivalent where explicitly stated, and temperature difference is K.

    Applicability:
        Applies only to the supplied BESTEST940 v2.93 workbook validation-status route.

    Limitations:
        Does not execute any new thermal calculation; it hardens and summarizes existing evidence.

    Raises:
        OSError: If the metadata file cannot be read.
        json.JSONDecodeError: If the metadata file is malformed.
        ValueError: If the package version marker is unexpected.

    Examples:
        >>> load_best940_v293_validation_status_hardening_metadata_v0_78()["workbook_source"]["case_id"]
        'BESTEST940'

    Tests:
        Unit tests: tests/test_best940_v293_validation_status_hardening.py.

    Implementation notes:
        This loader is read-only and intentionally avoids opening the Excel workbook.
    """
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in v0.78 metadata")
    return data


def build_best940_v293_validation_status_matrix_v0_78(input_data: Mapping[str, Any] | None = None) -> list[dict[str, Any]]:
    """
    Summary:
        Return the hardened BESTEST940 v2.93 validation status matrix.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and 7.2 hourly-method verification reporting
        Annex: None
        Equation/Table: Validation matrix separating cached equivalence and reference-table screening
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_VALIDATION_STATUS_MATRIX_V078
        Normative status: validation support report structure

    Mathematical form:
        status_matrix = metadata.validation_status_matrix.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional metadata object already loaded by the caller.
            Valid range: Must contain validation_status_matrix when supplied.
            Source: load_best940_v293_validation_status_hardening_metadata_v0_78 or caller.

    Returns:
        Type: list[dict[str, object]]
        Unit: dimensionless status rows
        Meaning: Rows describing source policy, cached Output_t equivalence, Output_details equivalence, Clause 7.2 screening, macro status, multi-case gate, and certification status.

    Assumptions:
        Each matrix row has a validation_layer, status, evidence, claim_allowed, and claim_text.

    Sign convention:
        Not applicable except inside evidence fields inherited from prior comparisons.

    Unit convention:
        Units are carried explicitly in row evidence fields.

    Applicability:
        Applies to the supplied BESTEST940 v2.93 validation route only.

    Limitations:
        The matrix is not a substitute for executing all Clause 7.2 verification cases.

    Raises:
        ValueError: If input_data is invalid or the status matrix is missing.

    Examples:
        >>> len(build_best940_v293_validation_status_matrix_v0_78()) >= 5
        True

    Tests:
        Unit tests: tests/test_best940_v293_validation_status_hardening.py.

    Implementation notes:
        The claim_allowed flag is deliberately conservative for Clause 7.2 final validation.
    """
    metadata = load_best940_v293_validation_status_hardening_metadata_v0_78() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    matrix = metadata.get("validation_status_matrix")
    if not isinstance(matrix, list):
        raise ValueError("validation_status_matrix must be a list")
    return [dict(_as_mapping(row, "validation_status_matrix row")) for row in matrix]


def compare_best940_v293_clause72_reference_tables_screening_v0_78(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the BESTEST940 cached-workbook versus digitized Clause 7.2 reference-table screening summary.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 hourly method verification cases
        Annex: None
        Equation/Table: Tables 28-34 screening summary for BESTEST940
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_REFERENCE_TABLE_SCREENING_V078
        Normative status: validation support screening / not final pass-fail validation

    Mathematical form:
        delta = cached_workbook_value - digitized_reference_value for annual, monthly, peak, and selected hourly quantities.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional v0.78 metadata object.
            Valid range: Must contain clause72_reference_table_screening when supplied.
            Source: load_best940_v293_validation_status_hardening_metadata_v0_78 or caller.

    Returns:
        Type: dict[str, object]
        Unit: kWh, W, K, percent where applicable
        Meaning: Screening deltas against digitized Clause 7.2 reference-table values.

    Assumptions:
        Cached workbook outputs and digitized reference tables are treated as already extracted upstream.

    Sign convention:
        Differences are cached workbook minus digitized reference value.

    Unit convention:
        Energy is kWh; load is W for hourly rows and kW-equivalent for peak rows; temperature differences are K.

    Applicability:
        Applies only to the BESTEST940 v2.93 workbook screening route.

    Limitations:
        The returned status is screening-only and must not be interpreted as final Clause 7.2 pass/fail validation.

    Raises:
        ValueError: If input_data is invalid or the screening block is missing.

    Examples:
        >>> compare_best940_v293_clause72_reference_tables_screening_v0_78()["status"]
        'screening_only_not_final_pass_fail_validation'

    Tests:
        Unit tests: tests/test_best940_v293_validation_status_hardening.py.

    Implementation notes:
        Full monthly/hourly row tables remain stored in the v0.73 evidence file; this function returns the hardened summary.
    """
    metadata = load_best940_v293_validation_status_hardening_metadata_v0_78() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("clause72_reference_table_screening"), "clause72_reference_table_screening"))


def assess_best940_v293_final_validation_gate_v0_78(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return conservative claim gates for BESTEST940 and Clause 7.2 validation status.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 hourly method verification cases and 8 compliance check guardrail
        Annex: None
        Equation/Table: Final validation claim gate for BESTEST940 status hardening
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_FINAL_VALIDATION_GATE_V078
        Normative status: validation gate / audit guardrail

    Mathematical form:
        final_validation_allowed = all(required multi-case gates are passed); currently False.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional v0.78 metadata object.
            Valid range: Must contain claim_gates when supplied.
            Source: load_best940_v293_validation_status_hardening_metadata_v0_78 or caller.

    Returns:
        Type: dict[str, object]
        Unit: boolean flags and text evidence
        Meaning: Explicit claim permissions and blockers for cached equivalence, Clause 7.2 pass/fail, final multi-case validation, and certification.

    Assumptions:
        Single-case cached workbook equivalence is useful validation evidence but insufficient for final Clause 7.2 validation.

    Sign convention:
        Not applicable.

    Unit convention:
        Boolean flags are dimensionless.

    Applicability:
        Applies to the package's current BESTEST940 v2.93 validation state.

    Limitations:
        The gate does not execute missing cases; it only prevents over-claiming.

    Raises:
        ValueError: If input_data is invalid or the claim gates block is missing.

    Examples:
        >>> assess_best940_v293_final_validation_gate_v0_78()["final_multi_case_Clause_7_2_validation_claim_allowed"]
        False

    Tests:
        Unit tests: tests/test_best940_v293_validation_status_hardening.py.

    Implementation notes:
        This guardrail is intentionally stricter than the cached-workbook equivalence checks.
    """
    metadata = load_best940_v293_validation_status_hardening_metadata_v0_78() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("claim_gates"), "claim_gates"))


def summarize_best940_v293_validation_status_hardening_v0_78(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Build the v0.78 BESTEST940 validation-status hardening summary.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1, 7.2, and 8 validation/compliance-status reporting
        Annex: None
        Equation/Table: BESTEST940 v2.93 validation matrix and Clause 7.2 screening report
        Audit ID: ISO52016_PROC_7_2_BEST940_V293_VALIDATION_STATUS_HARDENING_SUMMARY_V078
        Normative status: validation support summary

    Mathematical form:
        summary = selected(metadata.source_policy, cached_equivalence, reference_screening, validation_status_matrix, claim_gates, limitations).

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional v0.78 metadata object.
            Valid range: Must follow the v0.78 metadata schema.
            Source: load_best940_v293_validation_status_hardening_metadata_v0_78 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed report data
        Meaning: Human/machine-readable validation-status hardening summary.

    Assumptions:
        v0.78 does not add new numerical solver evidence; it consolidates and hardens existing BEST940 evidence.

    Sign convention:
        Differences in screening evidence are cached workbook minus digitized reference.

    Unit convention:
        Units are carried in each evidence block.

    Applicability:
        Applies only to BESTEST940 v2.93 single-workbook validation status.

    Limitations:
        Not a final multi-case Clause 7.2 validation report.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> summarize_best940_v293_validation_status_hardening_v0_78()["claims"]["final_clause_7_2_validation_claimed"]
        False

    Tests:
        Unit tests: tests/test_best940_v293_validation_status_hardening.py.

    Implementation notes:
        The summary is intentionally compact; full vector data remain in prior evidence files.
    """
    metadata = load_best940_v293_validation_status_hardening_metadata_v0_78() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    gates = assess_best940_v293_final_validation_gate_v0_78(metadata)
    return {
        "package_version": metadata["package_version"],
        "workbook_source": metadata["workbook_source"],
        "validation_source_policy": metadata["validation_source_policy"],
        "hardened_status_statement": metadata["hardened_status_statement"],
        "cached_output_t_equivalence": metadata["cached_workbook_equivalence"]["output_t"]["pass_fail"],
        "cached_output_details_equivalence": metadata["cached_workbook_equivalence"]["output_details"]["pass_fail"],
        "clause72_reference_table_screening": compare_best940_v293_clause72_reference_tables_screening_v0_78(metadata),
        "validation_status_matrix": build_best940_v293_validation_status_matrix_v0_78(metadata),
        "claim_gates": gates,
        "claims": {
            "cached_workbook_equivalence_claimed": gates["cached_workbook_equivalence_claim_allowed"],
            "clause72_reference_table_pass_fail_claimed": False,
            "final_clause_7_2_validation_claimed": False,
            "legal_certification_claimed": False,
            "code_txt_used_for_validation": False,
        },
        "known_limitations": list(metadata["known_limitations"]),
        "next_step": metadata["next_step"],
    }


def write_best940_v293_validation_status_hardening_report_files(summary: Mapping[str, Any] | None = None, output_dir: str | Path = "reports", stem: str = "best940_v293_clause72_validation_status_hardening_v0_78") -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for the v0.78 BESTEST940 validation-status hardening summary.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and 7.2 verification reporting support
        Annex: None
        Equation/Table: BESTEST940 v2.93 validation-status hardening report writer
        Audit ID: ISO52016_PROC_7_2_WRITE_BEST940_V293_VALIDATION_STATUS_HARDENING_REPORT_V078
        Normative status: validation support report writer

    Mathematical form:
        report_files = serialize(summary) to JSON and Markdown.

    Parameters:
        summary:
            Type: dict[str, object] | None
            Unit: mixed report data
            Meaning: Optional precomputed summary; if None, it is generated by summarize_best940_v293_validation_status_hardening_v0_78.
            Valid range: Must contain package_version and validation_status_matrix when supplied.
            Source: caller or summarize function.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory where report files are written.
            Valid range: Writable local filesystem path.
            Source: caller.
        stem:
            Type: str
            Unit: filename stem
            Meaning: Base filename without extension.
            Valid range: Non-empty string.
            Source: caller.

    Returns:
        Type: dict[str, str]
        Unit: paths
        Meaning: Paths to written JSON and Markdown report files.

    Assumptions:
        The output directory is writable or can be created.

    Sign convention:
        Reported screening differences are cached workbook minus digitized reference.

    Unit convention:
        Units are shown in the report headings and evidence labels where applicable.

    Applicability:
        Valid for v0.78 BESTEST940 validation-status reports.

    Limitations:
        Report generation does not run Excel VBA or additional Clause 7.2 cases.

    Raises:
        OSError: If report files cannot be written.
        ValueError: If the supplied summary is invalid.

    Examples:
        >>> paths = write_best940_v293_validation_status_hardening_report_files(output_dir='reports')
        >>> 'json' in paths and 'markdown' in paths
        True

    Tests:
        Unit tests: tests/test_best940_v293_validation_status_hardening.py.

    Implementation notes:
        Markdown output is intentionally concise and references prior detailed evidence files.
    """
    data = summarize_best940_v293_validation_status_hardening_v0_78() if summary is None else dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{stem}.json"
    md_path = out / f"{stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")

    screen = data["clause72_reference_table_screening"]
    md = [
        "# BESTEST940 v2.93 Clause 7.2 validation-status hardening — v0.78",
        "",
        f"Package version: `{data['package_version']}`",
        "",
        data["hardened_status_statement"],
        "",
        "## Source policy",
        "",
        f"- Workbook: `{data['workbook_source']['file_name']}`",
        f"- Code.txt used for validation: `{data['validation_source_policy']['code_txt_used_for_validation']}`",
        f"- Excel VBA re-executed: `{data['validation_source_policy']['excel_vba_macro_executed_in_package_environment']}`",
        "",
        "## Cached workbook equivalence",
        "",
        f"- Output_t equivalence passed: `{data['cached_output_t_equivalence']['passed']}`",
        f"- Output_details node-temperature equivalence passed: `{data['cached_output_details_equivalence']['passed']}`",
        "",
        "## Clause 7.2 reference-table screening",
        "",
        f"- Status: `{screen['status']}`",
        f"- Annual heating difference: {screen['annual_heating_kwh']['difference']:.6g} kWh",
        f"- Annual cooling difference: {screen['annual_cooling_kwh']['difference']:.6g} kWh",
        f"- Peak heating difference: {screen['peak_heating_kw_equivalent']['difference']:.6g} kW-equivalent",
        f"- Peak cooling difference: {screen['peak_cooling_kw_equivalent_magnitude']['difference']:.6g} kW-equivalent",
        "",
        "## Validation matrix",
        "",
        "| Layer | Status | Claim allowed |",
        "|---|---:|---:|",
    ]
    for row in data["validation_status_matrix"]:
        md.append(f"| {row['validation_layer']} | `{row['status']}` | `{row['claim_allowed']}` |")
    md.extend([
        "",
        "## Claim gates",
        "",
        f"- Cached workbook equivalence claim allowed: `{data['claim_gates']['cached_workbook_equivalence_claim_allowed']}`",
        f"- Clause 7.2 reference-table pass/fail claim allowed: `{data['claim_gates']['Clause_7_2_reference_table_pass_fail_claim_allowed']}`",
        f"- Final multi-case Clause 7.2 validation claim allowed: `{data['claim_gates']['final_multi_case_Clause_7_2_validation_claim_allowed']}`",
        f"- Legal certification claim allowed: `{data['claim_gates']['legal_certification_claim_allowed']}`",
        "",
        "## Known limitations",
        "",
    ])
    md.extend([f"- {item}" for item in data["known_limitations"]])
    md.extend(["", "## Next step", "", f"`{data['next_step']}`", ""])
    md_path.write_text("\n".join(md), encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}
