"""BESTEST600 v3.00 corrected Output_details equivalence hardening.

This module consolidates the BESTEST600 v3.00 cached-workbook evidence from v0.79-v0.82
into a validation-status matrix.  It records the corrected ``Output_details`` time-index
rule, promotes the resolved selected-node comparison into the validation matrix, and keeps
Clause 7.2 and certification claims deliberately conservative.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.83_best600_v300_harden_corrected_output_details_equivalence_and_add_to_validation_matrix"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best600_v300_corrected_output_details_validation_matrix_v083.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def load_best600_v300_corrected_validation_matrix_metadata_v0_83() -> dict[str, Any]:
    """
    Summary:
        Load the BESTEST600 v3.00 corrected Output_details validation-matrix metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 and 7.2 validation reporting support
        Annex: None
        Equation/Table: BESTEST600 v3.00 cached Output_t and corrected Output_details validation matrix
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_CORRECTED_VALIDATION_MATRIX_METADATA_V083
        Normative status: validation-support metadata / audit-status procedure

    Mathematical form:
        metadata = JSON(data/best600_v300_corrected_output_details_validation_matrix_v083.json).

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Source policy, validation matrix, corrected Output_details evidence, claim gates, and limitations.

    Assumptions:
        - v0.80 Output_t equivalence and v0.82 corrected Output_details equivalence are the upstream evidence blocks.
        - Excel VBA is not executed in this package environment.
        - Code.txt is excluded from validation evidence.

    Sign convention:
        Heating/cooling load signs follow the package convention; temperature differences are package minus cached Excel.

    Unit convention:
        Energy is kWh, load is W, temperature differences are K, and initialization offset is h.

    Applicability:
        Applies only to the supplied BESTEST600 v3.00 calculated workbook route.

    Limitations:
        Does not execute new workbook extraction or a new thermal solver run; it hardens and summarizes existing evidence.

    Raises:
        OSError: If the metadata file cannot be read.
        json.JSONDecodeError: If the metadata file is malformed.
        ValueError: If the package-version marker is unexpected.

    Examples:
        >>> load_best600_v300_corrected_validation_matrix_metadata_v0_83()["case_identifier"]
        '600'

    Tests:
        Unit tests: tests/test_best600_v300_corrected_validation_matrix.py.

    Implementation notes:
        The function is intentionally read-only and performs no Excel workbook I/O.
    """
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in v0.83 metadata")
    return data


def build_best600_v300_corrected_validation_status_matrix_v0_83(input_data: Mapping[str, Any] | None = None) -> list[dict[str, Any]]:
    """
    Summary:
        Return the hardened BESTEST600 v3.00 validation-status matrix.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and 7.2 hourly-method verification reporting
        Annex: None
        Equation/Table: Validation matrix for cached Output_t and corrected Output_details equivalence
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_CORRECTED_VALIDATION_STATUS_MATRIX_V083
        Normative status: validation-support report structure

    Mathematical form:
        status_matrix = metadata.validation_status_matrix.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional metadata object already loaded by the caller.
            Valid range: Must contain validation_status_matrix when supplied.
            Source: load_best600_v300_corrected_validation_matrix_metadata_v0_83 or caller.

    Returns:
        Type: list[dict[str, object]]
        Unit: dimensionless status rows
        Meaning: Source, equivalence, screening, macro-execution, multi-case, and certification status rows.

    Assumptions:
        Each matrix row has validation_layer, status, evidence, claim_allowed, and claim_text.

    Sign convention:
        Not applicable except inside evidence fields inherited from prior comparisons.

    Unit convention:
        Units are carried explicitly in the evidence fields.

    Applicability:
        Applies to the supplied BESTEST600 v3.00 validation route only.

    Limitations:
        The matrix is not a substitute for executing all ISO 52016-1 Clause 7.2 verification cases.

    Raises:
        ValueError: If input_data is invalid or the status matrix is missing.

    Examples:
        >>> len(build_best600_v300_corrected_validation_status_matrix_v0_83()) >= 6
        True

    Tests:
        Unit tests: tests/test_best600_v300_corrected_validation_matrix.py.

    Implementation notes:
        Claim gates remain conservative even when cached-workbook equivalence is passed.
    """
    metadata = load_best600_v300_corrected_validation_matrix_metadata_v0_83() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    matrix = metadata.get("validation_status_matrix")
    if not isinstance(matrix, list):
        raise ValueError("validation_status_matrix must be a list")
    return [dict(_as_mapping(row, "validation_status_matrix row")) for row in matrix]


def compare_best600_v300_corrected_output_details_equivalence_v0_83(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the corrected BESTEST600 v3.00 Output_details selected-node equivalence evidence.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.5.6 and 7.2 verification support
        Annex: None
        Equation/Table: Output_details selected-node comparison with 744 h initialization offset
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_CORRECTED_OUTPUT_DETAILS_EQUIVALENCE_V083
        Normative status: validation-support comparison / not legal certification

    Mathematical form:
        zero_based_9504_index = 744 + (Output_details_timestep_1_based - 1), then ΔT = T_package - T_cached_excel.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional v0.83 metadata object.
            Valid range: Must contain evidence_summary.corrected_output_details_equivalence when supplied.
            Source: load_best600_v300_corrected_validation_matrix_metadata_v0_83 or caller.

    Returns:
        Type: dict[str, object]
        Unit: K and h
        Meaning: Corrected selected-period node-temperature comparison metrics and pass/fail metadata.

    Assumptions:
        The upstream v0.82 corrected comparison was generated from the same workbook and v0.80 9504-hour time-loop vector.

    Sign convention:
        Temperature difference is package minus cached Excel.

    Unit convention:
        Temperature differences are K; initialization offset is h.

    Applicability:
        Applies only to the v3.00 BESTEST600 selected Output_details periods.

    Limitations:
        The evidence is cached-workbook equivalence, not fresh Excel macro re-execution.

    Raises:
        ValueError: If input_data is invalid or the corrected-equivalence block is missing.

    Examples:
        >>> compare_best600_v300_corrected_output_details_equivalence_v0_83()["pass_fail"]["passed"]
        True

    Tests:
        Unit tests: tests/test_best600_v300_corrected_validation_matrix.py.

    Implementation notes:
        The full 48 x 33 comparison table is not duplicated in this compact evidence file.
    """
    metadata = load_best600_v300_corrected_validation_matrix_metadata_v0_83() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    evidence = _as_mapping(metadata.get("evidence_summary"), "evidence_summary")
    return dict(_as_mapping(evidence.get("corrected_output_details_equivalence"), "corrected_output_details_equivalence"))


def assess_best600_v300_corrected_validation_claim_gate_v0_83(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return conservative claim gates for the BESTEST600 v3.00 corrected validation matrix.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 hourly-method verification and validation-status reporting guardrail
        Annex: None
        Equation/Table: Claim gate separating cached-workbook equivalence from final Clause 7.2 validation
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_CORRECTED_VALIDATION_CLAIM_GATE_V083
        Normative status: validation guardrail

    Mathematical form:
        final_validation_allowed = false unless remaining cases, macro/state policy, and tolerances are complete.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.83 metadata object.
            Valid range: Must contain claim_gates when supplied.
            Source: load_best600_v300_corrected_validation_matrix_metadata_v0_83 or caller.

    Returns:
        Type: dict[str, object]
        Unit: dimensionless Boolean gates and text blockers
        Meaning: Allowed and disallowed validation/certification claims for BESTEST600 v3.00.

    Assumptions:
        Cached workbook equivalence can be claimed narrowly, but Clause 7.2 final validation requires more cases and explicit tolerances.

    Sign convention:
        Not applicable.

    Unit convention:
        Boolean flags are dimensionless.

    Applicability:
        Applies only to the BESTEST600 v3.00 validation matrix in v0.83.

    Limitations:
        Does not inspect external evidence not already represented in the metadata.

    Raises:
        ValueError: If input_data is invalid or the claim gates are missing.

    Examples:
        >>> assess_best600_v300_corrected_validation_claim_gate_v0_83()["final_multi_case_Clause_7_2_validation_claim_allowed"]
        False

    Tests:
        Unit tests: tests/test_best600_v300_corrected_validation_matrix.py.

    Implementation notes:
        Blocking items are appended to make the machine-readable gate self-explanatory.
    """
    metadata = load_best600_v300_corrected_validation_matrix_metadata_v0_83() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    gates = dict(_as_mapping(metadata.get("claim_gates"), "claim_gates"))
    gates["blocking_items"] = [
        "Excel VBA macro was not re-executed in the package environment.",
        "The v3.00 BESTEST600 basis is screening-only against ISO 52016-1:2017 Clause 7.2 tables because documented assumptions changed.",
        "Remaining BESTEST cases and final tolerance policy are not complete.",
        "No legal/compliance certification authority is represented by the package.",
    ]
    return gates


def summarize_best600_v300_corrected_validation_matrix_v0_83(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Build the v0.83 BESTEST600 corrected Output_details validation-matrix summary.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 and 7.2 validation reporting support
        Annex: None
        Equation/Table: BESTEST600 v3.00 corrected validation-status summary
        Audit ID: ISO52016_PROC_7_2_BEST600_V300_CORRECTED_VALIDATION_MATRIX_SUMMARY_V083
        Normative status: validation-support summary

    Mathematical form:
        summary = selected metadata + validation matrix + evidence summary + claim gates + limitations.

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.83 metadata.
            Valid range: Must have the v0.83 metadata schema when supplied.
            Source: load_best600_v300_corrected_validation_matrix_metadata_v0_83 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed report data
        Meaning: Consolidated BESTEST600 v3.00 corrected validation matrix and conservative claims.

    Assumptions:
        v0.80 and v0.82 evidence remains valid and source-consistent.

    Sign convention:
        Difference values are package minus cached Excel.

    Unit convention:
        Energy is kWh, load is W, temperature difference is K, and offset is h.

    Applicability:
        Applies only to the BESTEST600 v3.00 cached single-workbook route.

    Limitations:
        Does not claim multi-case Clause 7.2 validation.

    Raises:
        ValueError: If input_data is invalid.

    Examples:
        >>> summarize_best600_v300_corrected_validation_matrix_v0_83()["claims"]["final_clause_7_2_validation_claimed"]
        False

    Tests:
        Unit tests: tests/test_best600_v300_corrected_validation_matrix.py.

    Implementation notes:
        The summary is intended for final-audit and user-facing report integration.
    """
    metadata = load_best600_v300_corrected_validation_matrix_metadata_v0_83() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return {
        "package_version": metadata["package_version"],
        "audit_id": metadata["audit_id"],
        "case_identifier": metadata["case_identifier"],
        "case_label": metadata["case_label"],
        "workbook_source": metadata["workbook_source"],
        "validation_source_policy": metadata["validation_source_policy"],
        "validation_status_matrix": build_best600_v300_corrected_validation_status_matrix_v0_83(metadata),
        "evidence_summary": metadata["evidence_summary"],
        "claim_gates": assess_best600_v300_corrected_validation_claim_gate_v0_83(metadata),
        "claims": metadata["claims"],
        "known_limitations": metadata["known_limitations"],
        "next_step": metadata["next_step"],
    }


def write_best600_v300_corrected_validation_matrix_report_files(summary: Mapping[str, Any], output_dir: str | Path, file_stem: str) -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for the v0.83 BESTEST600 corrected validation matrix.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 quality-control reporting and 7.2 verification support
        Annex: None
        Equation/Table: Report writer for corrected BESTEST600 v3.00 Output_details validation matrix
        Audit ID: ISO52016_PROC_7_2_WRITE_BEST600_V300_CORRECTED_VALIDATION_MATRIX_REPORT_V083
        Normative status: validation-support report writer

    Mathematical form:
        Write summary to <file_stem>.json and selected fields to <file_stem>.md.

    Parameters:
        summary:
            Type: dict[str, object]
            Unit: mixed report data
            Meaning: Summary returned by summarize_best600_v300_corrected_validation_matrix_v0_83.
            Valid range: Must contain validation_status_matrix and evidence_summary.
            Source: caller.
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Target directory for report files.
            Valid range: Writable directory path.
            Source: caller.
        file_stem:
            Type: str
            Unit: filename stem
            Meaning: Basename for JSON and Markdown reports.
            Valid range: Non-empty filename-safe string.
            Source: caller.

    Returns:
        Type: dict[str, str]
        Unit: file paths
        Meaning: JSON and Markdown report paths.

    Assumptions:
        The output directory can be created when missing.

    Sign convention:
        Difference values are package minus cached Excel.

    Unit convention:
        K, W, kWh, and h units are written explicitly.

    Applicability:
        Applies to v0.83 report generation only.

    Limitations:
        Report writing does not execute the package solver or Excel VBA.

    Raises:
        OSError: If writing fails.
        ValueError: If summary is invalid.

    Examples:
        >>> paths = write_best600_v300_corrected_validation_matrix_report_files(summarize_best600_v300_corrected_validation_matrix_v0_83(), 'reports', 'tmp_v083')
        >>> 'markdown' in paths
        True

    Tests:
        Unit tests: tests/test_best600_v300_corrected_validation_matrix.py.

    Implementation notes:
        The Markdown report emphasizes claim boundaries and the corrected 744 h Output_details offset rule.
    """
    data = dict(_as_mapping(summary, "summary"))
    out = Path(output_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{file_stem}.json"
    md_path = out / f"{file_stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")

    output_t = _as_mapping(data["evidence_summary"]["output_t_equivalence"], "output_t_equivalence")
    details = _as_mapping(data["evidence_summary"]["corrected_output_details_equivalence"], "corrected_output_details_equivalence")
    details_overall = _as_mapping(details["overall"], "corrected Output_details overall")
    gates = _as_mapping(data["claim_gates"], "claim_gates")

    md = [
        "# BESTEST600 v3.00 corrected validation matrix — v0.83",
        "",
        f"Package version: `{data['package_version']}`",
        "",
        "## Source",
        "",
        f"- Workbook: `{data['workbook_source']['file_name']}`",
        "- Excel VBA executed in package environment: `False`",
        "- Code.txt used for validation: `False`",
        "",
        "## Cached Output_t equivalence",
        "",
        f"- Status: `{output_t['status']}`",
        f"- Annual heating difference: {output_t['heating_difference_kwh']:.12g} kWh",
        f"- Annual cooling difference: {output_t['cooling_difference_kwh']:.12g} kWh",
        f"- Max hourly signed-load difference: {output_t['max_absolute_signed_load_difference_w']:.12g} W",
        f"- Max operative-temperature difference: {output_t['max_absolute_operative_temperature_difference_k']:.12g} K",
        "",
        "## Corrected Output_details equivalence",
        "",
        f"- Status: `{details['status']}`",
        f"- Hours compared: {details_overall['hours_compared']}",
        f"- Nodes per hour: {details_overall['nodes_compared_per_hour']}",
        f"- Values compared: {details_overall['node_temperature_values_compared']}",
        f"- Max absolute node-temperature difference: {details_overall['max_absolute_node_temperature_difference_k']:.12g} K",
        "- Corrected timestep rule: `zero_based_9504_index = 744 + (Output_details_timestep_1_based - 1)`",
        "",
        "## Validation matrix",
        "",
    ]
    for row in data["validation_status_matrix"]:
        md.append(f"- `{row['validation_layer']}`: `{row['status']}`; claim allowed = `{row['claim_allowed']}`")
    md.extend(["", "## Claim gates", ""])
    for key, value in gates.items():
        if key != "blocking_items":
            md.append(f"- {key}: `{value}`")
    md.extend(["", "## Blocking items", ""])
    md.extend([f"- {item}" for item in gates["blocking_items"]])
    md.extend(["", "## Limitations", ""])
    md.extend([f"- {item}" for item in data["known_limitations"]])
    md_path.write_text("\n".join(md) + "\n", encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}
