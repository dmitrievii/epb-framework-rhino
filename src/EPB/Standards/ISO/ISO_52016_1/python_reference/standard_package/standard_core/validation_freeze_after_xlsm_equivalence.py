"""Validation-freeze report after hourly and monthly cached xlsm equivalence."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

DATA_FILE_NAME = "validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v089.json"


def load_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89(
    data_dir: str | Path | None = None,
) -> dict[str, Any]:
    """
    Summary:
        Load the v0.89 validation-freeze dataset for the ISO 52016-1 package.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report / quality-control documentation; 7.2 hourly validation status; 6.5 and 6.6 validation support
        Annex: None
        Equation/Table: None; validation-status dataset and claim-gate policy
        Audit ID: ISO52016_PROC_VALIDATION_FREEZE_DATA_V089
        Normative status: validation documentation support, not a normative equation

    Mathematical form:
        No thermal equation is evaluated. The function loads a JSON register of passed, failed, blocked, pending, and non-claimed validation layers.

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory containing the v0.89 JSON dataset.
            Valid range: Existing directory or None for the package-local data directory.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit field units
        Meaning: Validation-freeze evidence, claim gates, pending work, and preprocessor-interface scaffold.

    Assumptions:
        - The referenced xlsm evidence is based on cached workbook values already extracted in earlier package versions.
        - Excel VBA was not re-executed in the package runtime.
        - Code.txt routes remain historical and are excluded from active validation.

    Sign convention:
        - Heating and cooling energy quantities are reported as positive needs in validation summaries.
        - Signed hourly loads retain the package sign convention stated in the originating reports.

    Unit convention:
        - Energy quantities are in kWh.
        - Power quantities are in W or kW as explicitly labelled in the dataset.
        - Temperature differences are in K.

    Applicability:
        - Applies to the v0.89 validation checkpoint after cached xlsm equivalence for BEST600 v3.00 and BEST940 v2.93.

    Limitations:
        - Does not complete BEST640 or BEST900 Clause 7.2 validation.
        - Does not claim legal certification or full standard compliance.
        - Does not validate every optional extension route.

    Raises:
        FileNotFoundError: If the package data file is missing.
        json.JSONDecodeError: If the package data file is not valid JSON.

    Examples:
        >>> data = load_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89()
        >>> data['freeze_id']
        'v0.89_validation_freeze_after_hourly_and_monthly_xlsm_equivalence'

    Tests:
        Unit tests:
            - tests/test_validation_freeze_after_xlsm_equivalence.py::test_freeze_dataset_loads
        Validation cases:
            - BEST600_v300_cached_xlsm_hourly_and_monthly_equivalence
            - BEST940_v293_cached_xlsm_hourly_and_monthly_equivalence

    Implementation notes:
        - The loader intentionally does not open or mutate spreadsheet files.
        - Defaults must be explicit in the data file.
    """
    if data_dir is None:
        root = Path(__file__).resolve().parents[1]
        data_path = root / "data" / DATA_FILE_NAME
    else:
        data_path = Path(data_dir) / DATA_FILE_NAME
    return json.loads(data_path.read_text(encoding="utf-8"))


def build_validation_freeze_matrix_v0_89(data_dir: str | Path | None = None) -> list[dict[str, Any]]:
    """
    Summary:
        Build the validation-freeze matrix for the v0.89 ISO 52016-1 checkpoint.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 and 7.2 validation reporting; 6.5 hourly method; 6.6 monthly method
        Annex: None
        Equation/Table: None; validation matrix derived from prior workbook-equivalence reports
        Audit ID: ISO52016_PROC_VALIDATION_FREEZE_MATRIX_V089
        Normative status: validation-status matrix, not a normative equation

    Mathematical form:
        The matrix is assembled from stored validation-layer records without recalculating thermal results.

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: list[dict[str, Any]]
        Unit: dimensionless status records
        Meaning: One row per validation layer with case id, source, method route, status, and claim permission.

    Assumptions:
        - Prior BEST600 and BEST940 workbook-equivalence reports are accepted as the frozen evidence base.
        - Pending routes are intentionally retained in the matrix.

    Sign convention:
        - Not applicable; this function assembles status records only.

    Unit convention:
        - Not applicable except where evidence fields already carry units in their names.

    Applicability:
        - Valid for package-level v0.89 validation-status review.

    Limitations:
        - The matrix is not a substitute for additional numerical validation cases.

    Raises:
        FileNotFoundError: If the data file is missing.
        json.JSONDecodeError: If the data file is malformed.

    Examples:
        >>> matrix = build_validation_freeze_matrix_v0_89()
        >>> any(row['case_id'] == 'BEST600_v300' for row in matrix)
        True

    Tests:
        Unit tests:
            - tests/test_validation_freeze_after_xlsm_equivalence.py::test_freeze_matrix_contains_passed_and_pending_layers
        Validation cases:
            - validation_freeze_v0_89

    Implementation notes:
        - Claim permission is intentionally separate from numerical status.
        - Defaults must be explicit in the data file.
    """
    return load_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89(data_dir)["validation_matrix"]


def build_preprocessor_contract_scaffold_v0_89(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Return the preprocessor-contract scaffold for keeping ISO 52016-1 as the hourly zone solver.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data, 6.4 calculation objects, 6.5 hourly method input route, and 6.6 monthly method input route
        Annex: None
        Equation/Table: None; interface architecture scaffold
        Audit ID: ISO52016_PROC_PREPROCESSOR_CONTRACT_SCAFFOLD_V089
        Normative status: software interface scaffold, not a normative equation

    Mathematical form:
        No equation is evaluated. The function returns a structured list of input contracts expected from external validated standards packages.

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit field units
        Meaning: Solver-role statement, preprocessor package mapping, required input blocks, and non-monolithic integration rule.

    Assumptions:
        - ISO 52016-1 remains the hourly zone solver and does not absorb external standards packages monolithically.
        - External package outputs are validated before being passed into this solver.

    Sign convention:
        - Boundary-condition and load sign conventions must be declared by each contract block.

    Unit convention:
        - SI-derived units are used in all contract fields unless explicitly noted.
        - Hourly series are expected to use 8760 h annual vectors plus optional initialization periods where required.

    Applicability:
        - Applies to future modular integration of ISO 52010-1, ISO 6946, ISO 13786, ISO 13370, ISO 10077, ISO 52022, EN 16798-1, and related packages.

    Limitations:
        - This is a scaffold, not a full schema implementation for every preprocessor.
        - Versioned schema validation is still required before final multi-package integration.

    Raises:
        FileNotFoundError: If the data file is missing.
        json.JSONDecodeError: If the data file is malformed.

    Examples:
        >>> scaffold = build_preprocessor_contract_scaffold_v0_89()
        >>> scaffold['solver_role']
        'ISO 52016-1 hourly zone solver'

    Tests:
        Unit tests:
            - tests/test_validation_freeze_after_xlsm_equivalence.py::test_preprocessor_contract_scaffold_records_solver_role
        Validation cases:
            - preprocessor_contract_scaffold_v0_89

    Implementation notes:
        - The scaffold should be converted into strict schemas in a later package version.
        - Defaults must be explicit in the data file.
    """
    return load_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89(data_dir)["preprocessor_contract_scaffold"]


def assess_validation_freeze_claim_gates_v0_89(data_dir: str | Path | None = None) -> dict[str, bool]:
    """
    Summary:
        Assess the conservative claim gates for the frozen v0.89 validation checkpoint.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and validation-status reporting; 7.2 reference-case status
        Annex: None
        Equation/Table: None; validation claim-gate policy
        Audit ID: ISO52016_PROC_VALIDATION_FREEZE_CLAIM_GATES_V089
        Normative status: audit claim-gate policy, not a normative equation

    Mathematical form:
        Boolean claim gates are loaded and checked for consistency with validation matrix rows.

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: dict[str, bool]
        Unit: dimensionless booleans
        Meaning: Allowed and disallowed package claims at the v0.89 checkpoint.

    Assumptions:
        - Only claims backed by passed workbook-equivalence layers are allowed.
        - Final Clause 7.2 and legal/certification claims remain blocked.

    Sign convention:
        - Not applicable; this function evaluates boolean claim states only.

    Unit convention:
        - Not applicable.

    Applicability:
        - Valid for release notes, final audit drafts, and integration-readiness decisions at v0.89.

    Limitations:
        - A true workbook-equivalence claim is case-specific and must not be generalized to all Clause 7.2 cases.

    Raises:
        FileNotFoundError: If the data file is missing.
        json.JSONDecodeError: If the data file is malformed.
        ValueError: If the dataset allows final validation while pending layers remain open.

    Examples:
        >>> gates = assess_validation_freeze_claim_gates_v0_89()
        >>> gates['final_multi_case_clause72_validation_claim_allowed']
        False

    Tests:
        Unit tests:
            - tests/test_validation_freeze_after_xlsm_equivalence.py::test_claim_gates_block_final_validation
        Validation cases:
            - validation_freeze_v0_89

    Implementation notes:
        - Claim gates are intentionally redundant with the matrix to make final-report wording audit-safe.
        - Defaults must be explicit in the data file.
    """
    data = load_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89(data_dir)
    gates = data["claim_gates"]
    pending_or_failed = [
        row for row in data["validation_matrix"]
        if row["status"] in {"pending", "failed", "blocked", "screening_only"}
    ]
    if pending_or_failed and gates.get("final_multi_case_clause72_validation_claim_allowed", False):
        raise ValueError("Final validation claim cannot be allowed while pending, failed, blocked, or screening-only rows remain.")
    return {key: bool(value) for key, value in gates.items()}


def summarize_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89(
    data_dir: str | Path | None = None,
) -> dict[str, Any]:
    """
    Summary:
        Summarize the v0.89 validation freeze after hourly and monthly cached xlsm equivalence.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 validation report, 7.2 validation case reporting, 6.5 hourly route, and 6.6 monthly route
        Annex: None
        Equation/Table: None; package validation-freeze summary
        Audit ID: ISO52016_PROC_VALIDATION_FREEZE_SUMMARY_V089
        Normative status: validation report support, not a normative equation

    Mathematical form:
        Counts matrix rows by status and returns selected evidence values; no thermal balance is recalculated.

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit field units
        Meaning: Freeze id, status counts, passed evidence, pending work, claim gates, and preprocessor scaffold.

    Assumptions:
        - BEST600 v3.00 and BEST940 v2.93 cached workbook equivalence reports are trusted as frozen evidence.
        - The goal is integration readiness, not legal compliance certification.

    Sign convention:
        - Heating and cooling evidence is reported as positive needs where annual values are given.

    Unit convention:
        - Energy quantities are in kWh.
        - Temperature differences are in K.
        - Hourly time vectors are in hours.

    Applicability:
        - Applies to the v0.89 release checkpoint.

    Limitations:
        - The summary does not execute additional validation cases.
        - Pending BEST640 and BEST900 work remains explicitly visible.

    Raises:
        FileNotFoundError: If the data file is missing.
        json.JSONDecodeError: If the data file is malformed.
        ValueError: If claim gates are inconsistent with pending rows.

    Examples:
        >>> summary = summarize_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89()
        >>> summary['overall_status']
        'frozen_partial_validation_checkpoint_not_final_clause72_validation'

    Tests:
        Unit tests:
            - tests/test_validation_freeze_after_xlsm_equivalence.py::test_summary_counts_passed_layers
        Validation cases:
            - validation_freeze_v0_89

    Implementation notes:
        - The function centralizes release wording for README and final audit reports.
        - Defaults must be explicit in the data file.
    """
    data = load_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89(data_dir)
    matrix = data["validation_matrix"]
    status_counts: dict[str, int] = {}
    for row in matrix:
        status_counts[row["status"]] = status_counts.get(row["status"], 0) + 1
    return {
        "freeze_id": data["freeze_id"],
        "package_version": data["package_version"],
        "overall_status": data["overall_status"],
        "status_counts": status_counts,
        "passed_claimable_layers": [row for row in matrix if row["status"] == "passed" and row["claim_allowed"]],
        "pending_or_nonclaim_layers": [row for row in matrix if not row["claim_allowed"]],
        "claim_gates": assess_validation_freeze_claim_gates_v0_89(data_dir),
        "preprocessor_contract_scaffold": data["preprocessor_contract_scaffold"],
        "recommended_next_steps": data["recommended_next_steps"],
        "validation_matrix": matrix,
    }


def write_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_report_files(
    summary: dict[str, Any],
    reports_dir: str | Path,
    stem: str = "validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89",
) -> dict[str, str]:
    """
    Summary:
        Write JSON and Markdown reports for the v0.89 validation-freeze summary.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 7.1 calculation report and validation documentation
        Annex: None
        Equation/Table: None; report writer
        Audit ID: ISO52016_PROC_VALIDATION_FREEZE_REPORT_WRITER_V089
        Normative status: reporting utility, not a normative equation

    Mathematical form:
        No equation is evaluated. The function serializes a previously computed summary.

    Parameters:
        summary:
            Type: dict[str, Any]
            Unit: mixed explicit field units
            Meaning: Summary returned by summarize_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89.
            Valid range: Dictionary with freeze_id, claim_gates, validation_matrix, and recommended_next_steps.
            Source: package validation-freeze summarizer
        reports_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Output directory for report files.
            Valid range: Writable directory path.
            Source: caller
        stem:
            Type: str
            Unit: filename stem
            Meaning: Base filename without extension for JSON and Markdown reports.
            Valid range: Non-empty filename-safe string.
            Source: caller

    Returns:
        Type: dict[str, str]
        Unit: filesystem paths
        Meaning: Paths to the written JSON and Markdown reports.

    Assumptions:
        - The summary has already passed claim-gate consistency checks.
        - Markdown output is intended for human audit review.

    Sign convention:
        - Not applicable; only report serialization is performed.

    Unit convention:
        - Units are embedded in field names and report text.

    Applicability:
        - Valid for v0.89 package report generation.

    Limitations:
        - Existing report files with the same stem are overwritten.

    Raises:
        OSError: If the reports directory cannot be created or written.
        TypeError: If summary contains values that cannot be serialized to JSON.

    Examples:
        >>> summary = summarize_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89()
        >>> paths = write_validation_freeze_after_hourly_and_monthly_xlsm_equivalence_report_files(summary, 'reports')
        >>> 'json' in paths and 'md' in paths
        True

    Tests:
        Unit tests:
            - tests/test_validation_freeze_after_xlsm_equivalence.py::test_report_writer_creates_files
        Validation cases:
            - validation_freeze_v0_89

    Implementation notes:
        - The writer keeps claim-gate wording conservative.
        - Defaults must be explicit in the data file.
    """
    out = Path(reports_dir)
    out.mkdir(parents=True, exist_ok=True)
    json_path = out / f"{stem}.json"
    md_path = out / f"{stem}.md"
    json_path.write_text(json.dumps(summary, indent=2, ensure_ascii=False), encoding="utf-8")

    rows = summary["validation_matrix"]
    matrix_md = "\n".join(
        f"| {row['case_id']} | {row['route']} | {row['status']} | {row['claim_allowed']} | {row['evidence']} |"
        for row in rows
    )
    gates_md = "\n".join(
        f"| {key} | {value} |" for key, value in summary["claim_gates"].items()
    )
    next_md = "\n".join(f"- {item}" for item in summary["recommended_next_steps"])
    pre = summary["preprocessor_contract_scaffold"]
    contract_md = "\n".join(
        f"| {block['input_block']} | {block['expected_preprocessor']} | {block['unit_basis']} | {block['status']} |"
        for block in pre["input_blocks"]
    )
    md_path.write_text(
        "# v0.89 validation freeze after hourly and monthly xlsm equivalence\n\n"
        f"Package version: `{summary['package_version']}`\n\n"
        f"Overall status: `{summary['overall_status']}`\n\n"
        "## Validation matrix\n\n"
        "| Case | Route | Status | Claim allowed | Evidence |\n"
        "|---|---|---:|---:|---|\n"
        f"{matrix_md}\n\n"
        "## Claim gates\n\n"
        "| Claim gate | Allowed |\n"
        "|---|---:|\n"
        f"{gates_md}\n\n"
        "## Preprocessor contract scaffold\n\n"
        f"Solver role: `{pre['solver_role']}`\n\n"
        "| Input block | Expected preprocessor | Unit basis | Status |\n"
        "|---|---|---|---|\n"
        f"{contract_md}\n\n"
        "## Recommended next steps\n\n"
        f"{next_md}\n",
        encoding="utf-8",
    )
    return {"json": str(json_path), "md": str(md_path)}
