"""BESTEST900 validation route and source-readiness register for ISO 52016-1.

This module keeps ISO 52016-1 as the hourly zone solver and registers the currently
available BESTEST900 validation evidence.  The supplied BESTEST900 workbook is an
input-only ``.xlsx`` file; therefore cached-workbook equivalence cannot be claimed
until a BESTEST900 calculation ``.xlsm`` workbook or a package-generated 9504-hour
solver run is available.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Mapping

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"
PACKAGE_VERSION = "v0.84_best900_validation"


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "best900_validation_v084.json"


def _as_mapping(value: Any, name: str) -> Mapping[str, Any]:
    if not isinstance(value, Mapping):
        raise ValueError(f"{name} must be an object")
    return value


def load_best900_validation_metadata_v0_84() -> dict[str, Any]:
    """
    Summary:
        Load the BESTEST900 v0.84 validation-readiness metadata.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation reporting and 7.2 hourly-method verification support
        Annex: None
        Equation/Table: BESTEST900 source register and Tables 28-34 reference-target metadata
        Audit ID: ISO52016_PROC_7_2_BEST900_VALIDATION_METADATA_V084
        Normative status: validation support metadata / not final pass-fail validation

    Parameters:
        None.

    Returns:
        Type: dict[str, object]
        Unit: mixed validation metadata
        Meaning: Source availability, BESTEST900 reference targets, validation matrix, claim gates, and blockers.

    Assumptions:
        - ISO 52016-1 remains the hourly zone solver.
        - Other validated standards packages will be called later as preprocessors.
        - Code.txt is not used as validation evidence.
        - The available BESTEST900 .xlsx workbook is input-only.

    Sign convention:
        Heating loads are positive. Cooling summary targets are stored as positive magnitudes unless explicitly signed.

    Unit convention:
        Energy is kWh, peak load is kW, temperatures are °C, and Booleans are dimensionless.

    Applicability:
        Applies only to the BESTEST900 validation route registered in package v0.84.

    Limitations:
        This function does not open Excel, execute VBA, execute the package hourly solver, or claim BESTEST900 pass/fail validation.

    Raises:
        OSError: If the metadata file cannot be read.
        json.JSONDecodeError: If the metadata file is malformed.
        ValueError: If the package version marker is unexpected.

    Examples:
        >>> load_best900_validation_metadata_v0_84()["case_id"]
        'BESTEST900'

    Tests:
        Unit tests: tests/test_best900_validation.py.

    Implementation notes:
        The function is intentionally read-only so the validation source register remains reproducible.
    """
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if data.get("package_version") != PACKAGE_VERSION:
        raise ValueError("Unexpected package_version in v0.84 metadata")
    return data


def assess_best900_validation_source_availability_v0_84(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Assess whether BESTEST900 has enough supplied Excel evidence for cached-workbook equivalence.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 and 7.2 validation source control
        Annex: None
        Equation/Table: BESTEST900 workbook-source availability gate
        Audit ID: ISO52016_PROC_7_2_BEST900_SOURCE_AVAILABILITY_V084
        Normative status: validation support gate / source-control procedure

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.84 metadata object.
            Valid range: Must contain available_sources when supplied.
            Source: load_best900_validation_metadata_v0_84 or caller.

    Returns:
        Type: dict[str, object]
        Unit: dimensionless status fields
        Meaning: Availability of the input workbook, absence of a calculation workbook, and resulting equivalence status.

    Assumptions:
        Cached-workbook equivalence requires an .xlsm workbook with inputs and cached outputs.

    Sign convention:
        Not applicable.

    Unit convention:
        Booleans and labels are dimensionless.

    Applicability:
        Applies only to BESTEST900 source availability in v0.84.

    Limitations:
        Does not inspect external file systems beyond metadata already recorded in the package.

    Raises:
        ValueError: If input_data is invalid or available_sources is missing.

    Examples:
        >>> assess_best900_validation_source_availability_v0_84()["cached_workbook_equivalence_possible"]
        False

    Tests:
        Unit tests: tests/test_best900_validation.py.

    Implementation notes:
        The result separates input availability from output-reference availability.
    """
    metadata = load_best900_validation_metadata_v0_84() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    sources = _as_mapping(metadata.get("available_sources"), "available_sources")
    input_source = _as_mapping(sources.get("input_workbook_v230"), "input_workbook_v230")
    calc_source = _as_mapping(sources.get("calculation_workbook_with_inputs_and_outputs"), "calculation_workbook_with_inputs_and_outputs")
    return {
        "case_id": metadata.get("case_id"),
        "input_workbook_available": bool(input_source.get("exists_in_supplied_files")),
        "input_workbook_role": input_source.get("role"),
        "calculation_workbook_available": bool(calc_source.get("exists_in_supplied_files")),
        "cached_workbook_equivalence_possible": bool(calc_source.get("exists_in_supplied_files")),
        "status": "blocked_no_best900_calculation_workbook" if not calc_source.get("exists_in_supplied_files") else "ready_for_cached_workbook_equivalence",
        "finding": calc_source.get("finding"),
    }


def extract_best900_input_workbook_manifest_v0_84(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the recorded BESTEST900 input-workbook manifest.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data and 7.2 verification-case input support
        Annex: None
        Equation/Table: BESTEST900 input workbook sheet/dimension manifest
        Audit ID: ISO52016_PROC_7_2_BEST900_INPUT_WORKBOOK_MANIFEST_V084
        Normative status: validation support data extraction / input-source manifest

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.84 metadata object.
            Valid range: Must contain available_sources.input_workbook_v230 when supplied.
            Source: load_best900_validation_metadata_v0_84 or caller.

    Returns:
        Type: dict[str, object]
        Unit: sheet counts, cell counts, file size in bytes, and identifiers
        Meaning: Workbook name, hash, role, VBA status, output-sheet status, and sheet manifest.

    Assumptions:
        The workbook manifest was extracted without evaluating formulas or running macros.

    Sign convention:
        Not applicable.

    Unit convention:
        Cell counts and file sizes are dimensionless counts and bytes respectively.

    Applicability:
        Applies to the supplied BESTEST900 v2.30 input workbook only.

    Limitations:
        The manifest does not convert the workbook into a full solver input vector.

    Raises:
        ValueError: If input_data is invalid or the input source block is missing.

    Examples:
        >>> extract_best900_input_workbook_manifest_v0_84()["file_name"]
        'ISO_52016-1_INPUT_v2.30_BESTEST900_2023-11-21.xlsx'

    Tests:
        Unit tests: tests/test_best900_validation.py.

    Implementation notes:
        The function returns stored metadata, not live spreadsheet parsing.
    """
    metadata = load_best900_validation_metadata_v0_84() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    sources = _as_mapping(metadata.get("available_sources"), "available_sources")
    return dict(_as_mapping(sources.get("input_workbook_v230"), "input_workbook_v230"))


def get_best900_clause72_reference_targets_v0_84(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return BESTEST900 Clause 7.2 reference targets registered for future solver validation.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 hourly-method verification cases
        Annex: None
        Equation/Table: Tables 28-34, BESTEST900 reference outputs
        Audit ID: ISO52016_PROC_7_2_BEST900_REFERENCE_TARGETS_V084
        Normative status: validation-reference data / not solver result

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.84 metadata object.
            Valid range: Must contain clause72_reference_targets when supplied.
            Source: load_best900_validation_metadata_v0_84 or caller.

    Returns:
        Type: dict[str, object]
        Unit: kWh, kW, °C
        Meaning: Annual, monthly, peak, average-temperature, and selected daily reference values for BESTEST900.

    Assumptions:
        The values come from the package's digitized Clause 7.2 reference tables.

    Sign convention:
        Annual heating/cooling needs are positive magnitudes. Selected hourly loads, when later added, must keep heating positive and cooling negative.

    Unit convention:
        Energy is kWh, peak load is kW, and operative temperature is °C.

    Applicability:
        Applies to BESTEST900 future package-solver validation.

    Limitations:
        These targets are not calculated package outputs and do not prove solver correctness by themselves.

    Raises:
        ValueError: If input_data is invalid or reference targets are missing.

    Examples:
        >>> get_best900_clause72_reference_targets_v0_84()["annual_heating_need_kwh"]
        3360.0

    Tests:
        Unit tests: tests/test_best900_validation.py.

    Implementation notes:
        The data block intentionally mirrors the existing digitized reference-table package.
    """
    metadata = load_best900_validation_metadata_v0_84() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("clause72_reference_targets"), "clause72_reference_targets"))


def build_best900_validation_status_matrix_v0_84(input_data: Mapping[str, Any] | None = None) -> list[dict[str, Any]]:
    """
    Summary:
        Build the BESTEST900 v0.84 validation-status matrix.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 and 7.2 validation reporting
        Annex: None
        Equation/Table: BESTEST900 validation claim matrix
        Audit ID: ISO52016_PROC_7_2_BEST900_VALIDATION_STATUS_MATRIX_V084
        Normative status: validation support report structure

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.84 metadata object.
            Valid range: Must contain validation_status_matrix when supplied.
            Source: load_best900_validation_metadata_v0_84 or caller.

    Returns:
        Type: list[dict[str, object]]
        Unit: dimensionless status rows
        Meaning: Rows separating source availability, cached-output equivalence, reference-target registration, solver execution, and final validation claims.

    Assumptions:
        A final Clause 7.2 claim requires successful execution of all required verification cases with approved tolerances.

    Sign convention:
        Not applicable except where evidence text mentions load signs.

    Unit convention:
        Matrix flags and identifiers are dimensionless.

    Applicability:
        Applies to BESTEST900 validation status in v0.84.

    Limitations:
        The matrix is a status hardening layer, not a thermal calculation.

    Raises:
        ValueError: If input_data is invalid or the status matrix is missing.

    Examples:
        >>> len(build_best900_validation_status_matrix_v0_84()) >= 5
        True

    Tests:
        Unit tests: tests/test_best900_validation.py.

    Implementation notes:
        Claim gates remain conservative when no BESTEST900 output workbook is available.
    """
    metadata = load_best900_validation_metadata_v0_84() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    matrix = metadata.get("validation_status_matrix")
    if not isinstance(matrix, list):
        raise ValueError("validation_status_matrix must be a list")
    return [dict(_as_mapping(row, "validation_status_matrix row")) for row in matrix]


def assess_best900_validation_claim_gate_v0_84(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Return conservative BESTEST900 validation and certification claim gates.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.2 verification and package audit reporting
        Annex: None
        Equation/Table: BESTEST900 validation claim gate
        Audit ID: ISO52016_PROC_7_2_BEST900_VALIDATION_CLAIM_GATE_V084
        Normative status: validation support claim gate / not legal certification

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.84 metadata object.
            Valid range: Must contain claim_gates when supplied.
            Source: load_best900_validation_metadata_v0_84 or caller.

    Returns:
        Type: dict[str, object]
        Unit: dimensionless Boolean gates and text blockers
        Meaning: Allowed and blocked validation/certification claims for BESTEST900 in v0.84.

    Assumptions:
        A missing BESTEST900 output workbook blocks cached-workbook equivalence claims.

    Sign convention:
        Not applicable.

    Unit convention:
        Boolean flags are dimensionless.

    Applicability:
        Applies only to BESTEST900 claim wording in this package version.

    Limitations:
        The gate cannot approve final validation without future numerical solver comparisons.

    Raises:
        ValueError: If input_data is invalid or claim_gates is missing.

    Examples:
        >>> assess_best900_validation_claim_gate_v0_84()["best900_cached_workbook_equivalence_claim_allowed"]
        False

    Tests:
        Unit tests: tests/test_best900_validation.py.

    Implementation notes:
        The function prevents accidental overstatement of the BESTEST900 status.
    """
    metadata = load_best900_validation_metadata_v0_84() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    return dict(_as_mapping(metadata.get("claim_gates"), "claim_gates"))


def summarize_best900_validation_v0_84(input_data: Mapping[str, Any] | None = None) -> dict[str, Any]:
    """
    Summary:
        Build a compact BESTEST900 v0.84 validation summary for reports and audit integration.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and 7.2 verification reporting
        Annex: None
        Equation/Table: BESTEST900 validation summary
        Audit ID: ISO52016_PROC_7_2_BEST900_VALIDATION_SUMMARY_V084
        Normative status: validation support summary / audit integration

    Parameters:
        input_data:
            Type: dict[str, object] | None
            Unit: mixed metadata
            Meaning: Optional preloaded v0.84 metadata object.
            Valid range: Must follow the v0.84 metadata schema.
            Source: load_best900_validation_metadata_v0_84 or caller.

    Returns:
        Type: dict[str, object]
        Unit: mixed summary metadata
        Meaning: Package version, architecture policy, source status, reference targets, claim gates, and next step.

    Assumptions:
        The caller needs a conservative summary rather than a numerical validation pass claim.

    Sign convention:
        Heating is positive and cooling reference needs are positive magnitudes.

    Unit convention:
        Units are preserved in field names inherited from the metadata.

    Applicability:
        Applies to v0.84 BESTEST900 validation readiness and target registration.

    Limitations:
        Does not run the full 9504-hour solver and does not produce package-vs-reference residuals.

    Raises:
        ValueError: If supplied input data are malformed.

    Examples:
        >>> summarize_best900_validation_v0_84()["claims"]["final_clause_7_2_validation_claimed"]
        False

    Tests:
        Unit tests: tests/test_best900_validation.py.

    Implementation notes:
        The summary is the object written by the report writer.
    """
    metadata = load_best900_validation_metadata_v0_84() if input_data is None else dict(_as_mapping(input_data, "input_data"))
    gate = assess_best900_validation_claim_gate_v0_84(metadata)
    source = assess_best900_validation_source_availability_v0_84(metadata)
    targets = get_best900_clause72_reference_targets_v0_84(metadata)
    return {
        "package_version": metadata["package_version"],
        "case_id": metadata["case_id"],
        "validation_status": metadata["validation_status"],
        "architecture_policy": metadata["architecture_policy"],
        "source_availability": source,
        "input_workbook_manifest": extract_best900_input_workbook_manifest_v0_84(metadata),
        "clause72_reference_targets": targets,
        "validation_status_matrix": build_best900_validation_status_matrix_v0_84(metadata),
        "claim_gates": gate,
        "claims": {
            "best900_cached_workbook_equivalence_claimed": bool(gate.get("best900_cached_workbook_equivalence_claim_allowed")),
            "best900_solver_reference_table_pass_fail_claimed": bool(gate.get("best900_solver_reference_table_pass_fail_claim_allowed")),
            "final_clause_7_2_validation_claimed": bool(gate.get("final_multi_case_Clause_7_2_validation_claim_allowed")),
            "legal_certification_claimed": bool(gate.get("legal_certification_claim_allowed")),
            "code_txt_used_for_validation": bool(metadata["architecture_policy"].get("code_txt_used_for_validation")),
        },
        "recommended_next_step": metadata["recommended_next_step"],
    }


def write_best900_validation_report_files(summary: Mapping[str, Any] | None = None, package_root: str | Path = ".", stem: str = "best900_validation_v0_84") -> dict[str, str]:
    """
    Summary:
        Write BESTEST900 v0.84 validation-readiness reports as JSON and Markdown.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and 7.2 verification reporting
        Annex: None
        Equation/Table: BESTEST900 validation report writer
        Audit ID: ISO52016_PROC_7_2_WRITE_BEST900_VALIDATION_REPORT_V084
        Normative status: validation support report writer

    Parameters:
        summary:
            Type: dict[str, object] | None
            Unit: mixed summary metadata
            Meaning: Optional summary returned by summarize_best900_validation_v0_84.
            Valid range: Must contain package_version, case_id, source_availability, clause72_reference_targets, and claim_gates when supplied.
            Source: summarize_best900_validation_v0_84 or caller.
        package_root:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Root folder containing the reports directory.
            Valid range: Writable path.
            Source: Caller.
        stem:
            Type: str
            Unit: path stem
            Meaning: Base filename without extension for generated report files.
            Valid range: Non-empty filename-safe string.
            Source: Caller.

    Returns:
        Type: dict[str, str]
        Unit: filesystem paths
        Meaning: Paths to the generated JSON and Markdown reports.

    Assumptions:
        The reports directory can be created when missing.

    Sign convention:
        Reported reference targets keep heating/cooling as positive summary magnitudes.

    Unit convention:
        Units are included in field names and table headers.

    Applicability:
        Applies to BESTEST900 v0.84 report generation.

    Limitations:
        The report states that BESTEST900 numerical validation is blocked unless output evidence or solver execution is added.

    Raises:
        OSError: If the report files cannot be written.
        ValueError: If the supplied summary is malformed.

    Examples:
        >>> paths = write_best900_validation_report_files(package_root='.')
        >>> sorted(paths)
        ['json', 'markdown']

    Tests:
        Unit tests: tests/test_best900_validation.py.

    Implementation notes:
        Markdown content is intentionally concise and conservative about claims.
    """
    data = summarize_best900_validation_v0_84() if summary is None else dict(_as_mapping(summary, "summary"))
    root = Path(package_root)
    reports = root / "reports"
    reports.mkdir(parents=True, exist_ok=True)
    json_path = reports / f"{stem}.json"
    md_path = reports / f"{stem}.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    targets = _as_mapping(data.get("clause72_reference_targets"), "clause72_reference_targets")
    source = _as_mapping(data.get("source_availability"), "source_availability")
    gate = _as_mapping(data.get("claim_gates"), "claim_gates")
    matrix_lines = [
        "| Validation layer | Status | Claim allowed |",
        "|---|---|---:|",
    ]
    for row in data["validation_status_matrix"]:
        matrix_lines.append(f"| {row['validation_layer']} | {row['status']} | {row['claim_allowed']} |")
    md = "\n".join([
        "# BESTEST900 validation — v0.84",
        "",
        f"Package version: `{data['package_version']}`",
        "",
        "## Architecture policy",
        "",
        "ISO 52016-1 is kept as the hourly zone solver. Other validated standards packages are future preprocessors, not monolithic replacements for the zone solver.",
        "",
        "## Source availability",
        "",
        f"- Input workbook available: `{source['input_workbook_available']}`",
        f"- Calculation workbook available: `{source['calculation_workbook_available']}`",
        f"- Cached workbook equivalence possible: `{source['cached_workbook_equivalence_possible']}`",
        f"- Status: `{source['status']}`",
        "",
        "## Clause 7.2 reference targets registered",
        "",
        f"- Annual heating: `{targets['annual_heating_need_kwh']}` kWh",
        f"- Annual cooling: `{targets['annual_cooling_need_kwh']}` kWh",
        f"- Annual average operative temperature: `{targets['annual_average_operative_temperature_c']}` °C",
        f"- Heating peak: `{targets['heating_peak_kw']}` kW",
        f"- Cooling peak: `{targets['cooling_peak_kw']}` kW",
        "",
        "## Validation status matrix",
        "",
        *matrix_lines,
        "",
        "## Claim gates",
        "",
        f"- BESTEST900 cached-workbook equivalence claim allowed: `{gate['best900_cached_workbook_equivalence_claim_allowed']}`",
        f"- BESTEST900 solver/reference-table pass-fail claim allowed: `{gate['best900_solver_reference_table_pass_fail_claim_allowed']}`",
        f"- Final multi-case Clause 7.2 validation claim allowed: `{gate['final_multi_case_Clause_7_2_validation_claim_allowed']}`",
        f"- Legal certification claim allowed: `{gate['legal_certification_claim_allowed']}`",
        "",
        "## Next step",
        "",
        f"`{data['recommended_next_step']}`",
        "",
    ])
    md_path.write_text(md, encoding="utf-8")
    return {"json": str(json_path), "markdown": str(md_path)}
