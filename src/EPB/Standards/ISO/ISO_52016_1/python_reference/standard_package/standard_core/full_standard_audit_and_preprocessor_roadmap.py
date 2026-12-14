"""Full-standard audit and preprocessor-roadmap utilities for ISO 52016-1 v0.90."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

DATA_FILE_NAME = "full_standard_audit_and_preprocessor_integration_roadmap_v090.json"


def load_full_standard_audit_and_preprocessor_roadmap_v0_90(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Load the v0.90 full-standard audit and preprocessor-integration roadmap dataset.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Package-level audit covering Clauses 6-8 and Annexes A-G
        Annex: A-G
        Equation/Table: Inventory classification, not a normative equation
        Audit ID: ISO52016_PROC_FULL_STANDARD_AUDIT_V090
        Normative status: implementation audit, not a standard clause

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional directory containing the package data file.
            Valid range: Existing package data directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit field units
        Meaning: Audit conclusion, inventory status, claim gates, preprocessor insertion points, and integration roadmap.

    Assumptions:
        - The audit dataset was generated from the package audit inventories.
        - The standard PDF is not redistributed in the package.
        - External-reference-required rows remain explicit instead of being silently implemented.

    Sign convention:
        - Not applicable for this audit loader.

    Unit convention:
        - Inventory counts are dimensionless.
        - Preprocessor contract fields state their expected units in the contract description.

    Applicability:
        - Applies to v0.90 package audit and integration-readiness review.

    Limitations:
        - The loader does not recalculate thermal results.
        - The audit is not legal certification.
        - The audit does not complete BEST640 or unresolved BEST900 Clause 7.2 validation.

    Raises:
        FileNotFoundError: If the data file is missing.
        json.JSONDecodeError: If the data file is malformed.

    Examples:
        >>> data = load_full_standard_audit_and_preprocessor_roadmap_v0_90()
        >>> data['audit_id']
        'v0.90_full_standard_audit_and_preprocessor_integration_roadmap'

    Tests:
        Unit tests:
            - tests/test_full_standard_audit_and_preprocessor_roadmap.py::test_full_audit_dataset_loads
        Validation cases:
            - full_standard_audit_v0_90

    Implementation notes:
        - This function intentionally returns stored audit evidence without applying national choices.
        - Defaults must remain explicit in downstream preprocessor contracts.
    """
    if data_dir is None:
        data_path = Path(__file__).resolve().parents[1] / "data" / DATA_FILE_NAME
    else:
        data_path = Path(data_dir) / DATA_FILE_NAME
    return json.loads(data_path.read_text(encoding="utf-8"))


def summarize_full_standard_audit_v0_90(data_dir: str | Path | None = None) -> dict[str, Any]:
    """
    Summary:
        Summarize whether ISO 52016-1 equations, methods, and annex procedures are implemented, externalized, or pending.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Clauses 6-8 and Annexes A-G, package-level audit
        Annex: A-G
        Equation/Table: Inventory classification, not a normative equation
        Audit ID: ISO52016_PROC_FULL_STANDARD_AUDIT_SUMMARY_V090
        Normative status: implementation audit, not a standard clause

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: mixed explicit field units
        Meaning: Compact audit verdict with counts, claim gates, and unresolved/externalized scope.

    Assumptions:
        - Inventory status values are already curated by the standard-package audit workflow.
        - Cached xlsm equivalence for BEST600/BEST940 is accepted as a validation checkpoint, not as complete Clause 7.2 validation.

    Sign convention:
        - Not applicable; this function summarizes audit metadata.

    Unit convention:
        - Counts are dimensionless.

    Applicability:
        - Use for release notes, final audit reports, and integration-readiness decisions.

    Limitations:
        - Does not inspect workbook files directly.
        - Does not execute Excel VBA macros.
        - Does not certify whole-standard legal compliance.

    Raises:
        FileNotFoundError: If the dataset is missing.
        json.JSONDecodeError: If the dataset is malformed.

    Examples:
        >>> summary = summarize_full_standard_audit_v0_90()
        >>> summary['all_inventory_rows_classified']
        True

    Tests:
        Unit tests:
            - tests/test_full_standard_audit_and_preprocessor_roadmap.py::test_full_audit_summary_claims_are_conservative
        Validation cases:
            - full_standard_audit_v0_90

    Implementation notes:
        - The distinction between implemented, implemented-as-data, and external-reference-required is preserved.
    """
    data = load_full_standard_audit_and_preprocessor_roadmap_v0_90(data_dir)
    gates = data["claim_gates"]
    eq = data["equation_inventory_summary"]
    tables = data["table_inventory_summary"]
    return {
        "audit_id": data["audit_id"],
        "headline_conclusion": data["headline_conclusion"],
        "all_inventory_rows_classified": gates["all_inventory_rows_classified"],
        "all_equations_integrated_in_iso52016_core": gates["all_equations_integrated_in_iso52016_core"],
        "all_equations_implemented_or_explicitly_externalized": gates["all_equations_implemented_or_explicitly_externalized"],
        "external_reference_required_count": eq["status_counts"].get("external_reference_required", 0),
        "unresolved_equation_count": len(eq["unresolved_rows"]),
        "unresolved_table_count": len(tables["unresolved_rows"]),
        "final_clause72_multi_case_validation_claim_allowed": gates["final_clause72_multi_case_validation_claim_allowed"],
        "whole_standard_fully_validated_claim_allowed": gates["whole_standard_fully_validated_claim_allowed"],
        "legal_certification_claim_allowed": gates["legal_certification_claim_allowed"],
        "preprocessor_count": len(data["preprocessor_insertion_points"]),
        "roadmap_phase_count": len(data["integration_roadmap"]),
    }


def list_preprocessor_insertion_points_v0_90(data_dir: str | Path | None = None) -> list[dict[str, Any]]:
    """
    Summary:
        List the code locations where validated external standards packages should connect to the ISO 52016-1 solver.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.3 input data, 6.5 hourly method input route, 6.6 monthly method input route, Annexes E-G
        Annex: E-G
        Equation/Table: Interface mapping, not a normative equation
        Audit ID: ISO52016_PROC_PREPROCESSOR_INSERTION_POINTS_V090
        Normative status: software integration plan, not a standard clause

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: list[dict[str, Any]]
        Unit: mixed explicit field units
        Meaning: Preprocessor package name, contract block, target code, expected outputs, phase, and integration notes.

    Assumptions:
        - ISO 52016-1 remains the hourly zone solver.
        - Other validated packages remain reusable preprocessors.
        - Preprocessor outputs include traceability metadata and explicit units.

    Sign convention:
        - Each preprocessor contract must declare its load, flux, and boundary-condition sign convention.

    Unit convention:
        - SI-derived units are required unless a contract explicitly states otherwise.

    Applicability:
        - Use before connecting ISO 52010-1, ISO 6946, ISO 13786, ISO 13370, ISO 10077, ISO 52022, ISO 52016-3, EN 16798-1, and ISO 13789 packages.

    Limitations:
        - This function does not validate external packages.
        - This function does not enforce schemas; schema hardening is the next package step.

    Raises:
        FileNotFoundError: If the dataset is missing.
        json.JSONDecodeError: If the dataset is malformed.

    Examples:
        >>> points = list_preprocessor_insertion_points_v0_90()
        >>> any(p['preprocessor'] == 'ISO 52010-1' for p in points)
        True

    Tests:
        Unit tests:
            - tests/test_full_standard_audit_and_preprocessor_roadmap.py::test_preprocessor_points_cover_expected_packages
        Validation cases:
            - preprocessor_roadmap_v0_90

    Implementation notes:
        - Code locations are descriptive targets for integration, not dynamic imports.
    """
    return load_full_standard_audit_and_preprocessor_roadmap_v0_90(data_dir)["preprocessor_insertion_points"]


def list_integration_roadmap_phases_v0_90(data_dir: str | Path | None = None) -> list[dict[str, Any]]:
    """
    Summary:
        List the phased roadmap for integrating validated standards packages around the ISO 52016-1 hourly zone solver.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Package integration architecture for Clauses 6-8
        Annex: A-G
        Equation/Table: Roadmap, not a normative equation
        Audit ID: ISO52016_PROC_INTEGRATION_ROADMAP_PHASES_V090
        Normative status: software architecture plan, not a standard clause

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory override.
            Valid range: Existing directory or None.
            Source: caller

    Returns:
        Type: list[dict[str, Any]]
        Unit: dimensionless roadmap records
        Meaning: Integration phases with goals, main actions, and exit criteria.

    Assumptions:
        - The ISO 52016-1 package is finalized as a solver component before external packages are connected.
        - Integration is performed by an orchestration layer, not by merging codebases.

    Sign convention:
        - Not applicable; roadmap metadata only.

    Unit convention:
        - Not applicable; roadmap metadata only.

    Applicability:
        - Use for planning modular tool integration after the ISO 52016-1 audit checkpoint.

    Limitations:
        - Roadmap phases do not replace implementation tickets or tests.
        - Roadmap does not close BEST640/BEST900 validation.

    Raises:
        FileNotFoundError: If the dataset is missing.
        json.JSONDecodeError: If the dataset is malformed.

    Examples:
        >>> phases = list_integration_roadmap_phases_v0_90()
        >>> phases[0]['phase'].startswith('P0')
        True

    Tests:
        Unit tests:
            - tests/test_full_standard_audit_and_preprocessor_roadmap.py::test_integration_roadmap_is_ordered
        Validation cases:
            - integration_roadmap_v0_90

    Implementation notes:
        - Each phase has explicit exit criteria to avoid uncontrolled monolithic integration.
    """
    return load_full_standard_audit_and_preprocessor_roadmap_v0_90(data_dir)["integration_roadmap"]


def write_full_standard_audit_and_preprocessor_roadmap_report_files(
    output_dir: str | Path,
    data_dir: str | Path | None = None,
) -> dict[str, str]:
    """
    Summary:
        Write the v0.90 full-standard audit and preprocessor-roadmap report to JSON and Markdown files.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Package-level audit/reporting
        Annex: A-G
        Equation/Table: Report writer, not a normative equation
        Audit ID: ISO52016_PROC_FULL_STANDARD_AUDIT_REPORT_WRITER_V090
        Normative status: implementation audit/reporting utility, not a standard clause

    Parameters:
        output_dir:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Directory where report files should be written.
            Valid range: Writable directory path.
            Source: caller
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Optional package data directory override.
            Valid range: Existing data directory or None.
            Source: caller

    Returns:
        Type: dict[str, str]
        Unit: filesystem paths
        Meaning: Paths to written JSON and Markdown report files.

    Assumptions:
        - The audit dataset is valid and contains the expected keys.
        - The caller has write permission for the output directory.

    Sign convention:
        - Not applicable; report writer only.

    Unit convention:
        - File paths are local paths.
        - Numerical counts are dimensionless.

    Applicability:
        - Use for release artifacts and audit reporting.

    Limitations:
        - Report writer does not run tests or recalculate thermal validation cases.

    Raises:
        FileNotFoundError: If the dataset is missing.
        json.JSONDecodeError: If the dataset is malformed.
        OSError: If output files cannot be written.

    Examples:
        >>> import tempfile
        >>> out = write_full_standard_audit_and_preprocessor_roadmap_report_files(tempfile.mkdtemp())
        >>> sorted(out)
        ['json', 'md']

    Tests:
        Unit tests:
            - tests/test_full_standard_audit_and_preprocessor_roadmap.py::test_report_writer_creates_files
        Validation cases:
            - full_standard_audit_v0_90

    Implementation notes:
        - The Markdown writer keeps the same conservative claim wording as the JSON dataset.
    """
    data = load_full_standard_audit_and_preprocessor_roadmap_v0_90(data_dir)
    out_dir = Path(output_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    json_path = out_dir / "full_standard_audit_and_preprocessor_integration_roadmap_v0_90.json"
    md_path = out_dir / "full_standard_audit_and_preprocessor_integration_roadmap_v0_90.md"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")

    template_path = Path(__file__).resolve().parents[1] / "docs" / "preprocessor_integration_roadmap.md"
    if template_path.exists():
        md_text = template_path.read_text(encoding="utf-8")
    else:
        lines = [
            "# Full standard audit and preprocessor integration roadmap — ISO 52016-1 v0.90",
            "",
            f"Audit ID: `{data['audit_id']}`",
            "",
            "## Headline conclusion",
            "",
            data["headline_conclusion"],
            "",
            "## Preprocessor insertion points",
            "",
            "| Preprocessor | Contract block | Target code | Phase |",
            "|---|---|---|---|",
        ]
        for point in data["preprocessor_insertion_points"]:
            lines.append(f"| {point['preprocessor']} | `{point['contract_block']}` | `{point['target_code']}` | {point['integration_phase']} |")
        lines.extend(["", "## Integration roadmap", "", "| Phase | Goal | Exit criteria |", "|---|---|---|"])
        for phase in data["integration_roadmap"]:
            lines.append(f"| {phase['phase']} | {phase['goal']} | {phase['exit_criteria']} |")
        md_text = "\n".join(lines) + "\n"
    md_path.write_text(md_text, encoding="utf-8")
    return {"json": str(json_path), "md": str(md_path)}
