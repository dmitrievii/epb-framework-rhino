"""Monthly raw-input chain gap audit and contract plan for ISO 52016-1 v0.94."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

DATA_FILE_NAME = "monthly_raw_input_chain_gap_audit_v094.json"
PACKAGE_VERSION = "v0.94_monthly_raw_input_chain_gap_audit_and_contract_plan"


def _package_root() -> Path:
    return Path(__file__).resolve().parents[1]


def _write_json(path: Path, data: dict[str, Any]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")


def _doc(summary: str, math_form: str, parameters_meaning: str, returns_meaning: str, limitations: str, example_call: str, example_result: str, tests: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: 6.6 monthly method, 6.3 input interface, 7.1 reporting/audit, package-level modular integration
        Annex: A-G where monthly method inputs depend on annex/product routes
        Equation/Table: No new equation; audit wrapper for the implemented monthly helper chain and missing raw-input facade
        Audit ID: ISO52016_PROC_V094_MONTHLY_RAW_INPUT_CHAIN_GAP_AUDIT
        Normative status: implementation audit and integration plan, not a new standard equation

    Mathematical form:
        {math_form}

    Parameters:
        data_dir:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: {parameters_meaning}
            Valid range: Existing package data directory or None.
            Source: caller or package default data directory

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless metadata with explicit nested field units
        Meaning: {returns_meaning}

    Assumptions:
        - The monthly helper equations remain implemented and audited independently.
        - Cached xlsm monthly-method equivalence for BEST600 and BEST940 remains valid evidence for the core monthly equations.
        - A full raw-input monthly facade requires preprocessor contracts and workbook/preprocessor extraction that are not yet complete in v0.94.
        - ISO 52016-1 remains the solver; other standards supply preprocessed climate, solar, envelope, ground, transparent-element, and use-profile data.

    Sign convention:
        - Heating need is positive heat supplied to the zone.
        - Cooling need is positive heat extracted from the zone.
        - Monthly heat-transfer and gain terms keep the helper-module sign conventions already implemented.

    Unit convention:
        - Monthly energy terms use kWh.
        - Heat-transfer coefficients use W/K.
        - Heat capacity uses J/K.
        - Monthly climate temperatures use °C and durations use h.

    Applicability:
        - Use this audit before claiming raw monthly input to Output_m equivalence.
        - Use it to plan the monthly contract/facade route for external preprocessor integration.

    Limitations:
        - {limitations}
        - This audit does not execute a monthly solver from raw workbook sheets.
        - This audit is not legal certification and does not complete multi-case Clause 7.2 validation.

    Raises:
        FileNotFoundError: If the v0.94 metadata file is requested and missing.
        json.JSONDecodeError: If the metadata file is malformed.

    Examples:
        >>> {example_call}
        {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - monthly_raw_input_chain_gap_audit_v0_94

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def load_monthly_raw_input_chain_gap_audit_v0_94(data_dir: str | Path | None = None) -> dict[str, Any]:
    path = (Path(data_dir) if data_dir is not None else _package_root() / "data") / DATA_FILE_NAME
    return json.loads(path.read_text(encoding="utf-8"))


load_monthly_raw_input_chain_gap_audit_v0_94.__doc__ = _doc(
    "Load the v0.94 monthly raw-input chain gap audit metadata.",
    "Read the stored audit matrix for monthly helper status, missing raw-input chain steps, claim gates, and roadmap.",
    "Optional data directory that contains monthly_raw_input_chain_gap_audit_v094.json.",
    "Release metadata for the v0.94 monthly raw-input chain gap audit and contract plan.",
    "Loads static release metadata only; it does not calculate monthly energy needs.",
    "load_monthly_raw_input_chain_gap_audit_v0_94()['summary']['status']",
    "'monthly_raw_input_chain_gap_audit_completed'",
    "tests/test_monthly_raw_input_chain_gap_audit.py::test_v094_dataset_loads",
)


def build_monthly_raw_input_chain_status_matrix_v0_94(data_dir: str | Path | None = None) -> dict[str, Any]:
    data = load_monthly_raw_input_chain_gap_audit_v0_94(data_dir)
    return {
        "status": data["summary"]["status"],
        "monthly_core_equations": data["implemented_chain"]["monthly_core_equations"],
        "monthly_cached_xlsm_validation": data["implemented_chain"]["cached_xlsm_monthly_validation"],
        "monthly_input_builder_classification": data["current_monthly_input_builder_classification"],
        "raw_input_chain_claim_allowed": data["claim_gates"]["raw_workbook_input_to_monthly_method_claim_allowed"],
        "implemented_modules": data["implemented_chain"]["modules"],
        "missing_blocks": data["missing_implementation_matrix"],
    }


build_monthly_raw_input_chain_status_matrix_v0_94.__doc__ = _doc(
    "Build the v0.94 monthly raw-input chain status matrix.",
    "Classify implemented monthly helper modules versus missing raw-input facade, schema, preprocessor-binding, and validation steps.",
    "Optional data directory for the v0.94 metadata file.",
    "Status matrix indicating which monthly components are implemented and which raw-input claims remain blocked.",
    "The matrix summarizes status only; it does not infer missing preprocessor outputs.",
    "build_monthly_raw_input_chain_status_matrix_v0_94()['raw_input_chain_claim_allowed']",
    "False",
    "tests/test_monthly_raw_input_chain_gap_audit.py::test_status_matrix_blocks_raw_input_claim",
)


def build_monthly_missing_implementation_matrix_v0_94(data_dir: str | Path | None = None) -> list[dict[str, Any]]:
    data = load_monthly_raw_input_chain_gap_audit_v0_94(data_dir)
    return list(data["missing_implementation_matrix"])


build_monthly_missing_implementation_matrix_v0_94.__doc__ = _doc(
    "Return the explicit list of missing monthly raw-input chain implementation blocks.",
    "Expose each missing block as a row with target files, source preprocessors, required fields, and claim impact.",
    "Optional data directory for the v0.94 metadata file.",
    "List of missing implementation rows for monthly contracts, facade, orchestrator, intermittency, and raw xlsm validation.",
    "Rows are planning/audit rows, not executable code changes.",
    "build_monthly_missing_implementation_matrix_v0_94()[0]['block_id']",
    "'monthly_contract_schemas'",
    "tests/test_monthly_raw_input_chain_gap_audit.py::test_missing_matrix_lists_monthly_contracts_and_facade",
)


def build_monthly_integration_roadmap_v0_94(data_dir: str | Path | None = None) -> list[dict[str, Any]]:
    data = load_monthly_raw_input_chain_gap_audit_v0_94(data_dir)
    return list(data["roadmap"])


build_monthly_integration_roadmap_v0_94.__doc__ = _doc(
    "Return the staged roadmap for closing the monthly raw-input chain.",
    "Sequence v0.95 to v0.98 tasks from monthly contract schemas through raw xlsm input validation.",
    "Optional data directory for the v0.94 metadata file.",
    "Ordered implementation roadmap for the monthly preprocessor contract and facade route.",
    "The roadmap is not a validation result and must not be treated as completed work.",
    "build_monthly_integration_roadmap_v0_94()[0]['version']",
    "'v0.95'",
    "tests/test_monthly_raw_input_chain_gap_audit.py::test_roadmap_contains_v095_to_v098",
)


def assess_monthly_raw_input_claim_gates_v0_94(data_dir: str | Path | None = None) -> dict[str, bool]:
    data = load_monthly_raw_input_chain_gap_audit_v0_94(data_dir)
    return dict(data["claim_gates"])


assess_monthly_raw_input_claim_gates_v0_94.__doc__ = _doc(
    "Return conservative claim gates for the monthly raw-input chain.",
    "Separate allowed cached monthly-method equivalence claims from blocked raw-workbook and full monthly facade claims.",
    "Optional data directory for the v0.94 metadata file.",
    "Boolean claim-gate map for monthly helper, cached validation, raw input, facade, and certification statements.",
    "Claim gates do not replace numerical validation; they only prevent overstated claims.",
    "assess_monthly_raw_input_claim_gates_v0_94()['monthly_cached_xlsm_equivalence_claim_allowed']",
    "True",
    "tests/test_monthly_raw_input_chain_gap_audit.py::test_claim_gates_are_conservative",
)


def summarize_monthly_raw_input_chain_gap_audit_v0_94(data_dir: str | Path | None = None) -> dict[str, Any]:
    data = load_monthly_raw_input_chain_gap_audit_v0_94(data_dir)
    return {
        "package_version": PACKAGE_VERSION,
        "status": data["summary"]["status"],
        "current_classification": data["current_monthly_input_builder_classification"],
        "implemented_chain": data["implemented_chain"],
        "missing_blocks_count": len(data["missing_implementation_matrix"]),
        "missing_block_ids": [row["block_id"] for row in data["missing_implementation_matrix"]],
        "claim_gates": assess_monthly_raw_input_claim_gates_v0_94(data_dir),
        "roadmap_versions": [row["version"] for row in data["roadmap"]],
        "recommended_next_step": data["recommended_next_step"],
    }


summarize_monthly_raw_input_chain_gap_audit_v0_94.__doc__ = _doc(
    "Summarize the v0.94 monthly raw-input chain gap audit for main.py and final audit integration.",
    "Combine implemented-chain status, missing implementation rows, conservative claim gates, and roadmap versions.",
    "Optional data directory for the v0.94 metadata file.",
    "Compact v0.94 audit summary suitable for reports and release status messages.",
    "This summary is not a raw-input monthly validation result.",
    "summarize_monthly_raw_input_chain_gap_audit_v0_94()['missing_blocks_count']",
    "8",
    "tests/test_monthly_raw_input_chain_gap_audit.py::test_summary_reports_preprocessed_not_full_raw_chain",
)


def write_monthly_raw_input_chain_gap_audit_report_files(output_dir: str | Path | None = None) -> dict[str, str]:
    data = load_monthly_raw_input_chain_gap_audit_v0_94()
    summary = summarize_monthly_raw_input_chain_gap_audit_v0_94()
    reports_dir = Path(output_dir) if output_dir is not None else _package_root() / "reports"
    reports_dir.mkdir(parents=True, exist_ok=True)
    json_path = reports_dir / "monthly_raw_input_chain_gap_audit_v0_94.json"
    md_path = reports_dir / "monthly_raw_input_chain_gap_audit_v0_94.md"
    _write_json(json_path, {"summary": summary, "data": data})
    md_lines = [
        "# v0.94 Monthly raw-input chain gap audit and contract plan",
        "",
        f"Package version: `{PACKAGE_VERSION}`",
        "",
        f"Status: `{summary['status']}`",
        "",
        "## Current classification",
        "",
        f"- Current monthly input builder: `{data['current_monthly_input_builder_classification']['recommended_name']}`",
        f"- Full raw workbook input claim allowed: `{summary['claim_gates']['raw_workbook_input_to_monthly_method_claim_allowed']}`",
        "",
        "## Implemented monthly chain",
        "",
    ]
    for module in data["implemented_chain"]["modules"]:
        md_lines.append(f"- `{module['module']}` — {module['status']}")
    md_lines.extend(["", "## Missing implementation matrix", ""])
    md_lines.append("| Block | Target files | Claim impact |")
    md_lines.append("|---|---|---|")
    for row in data["missing_implementation_matrix"]:
        md_lines.append(f"| `{row['block_id']}` | `{', '.join(row['target_files'])}` | {row['claim_impact']} |")
    md_lines.extend(["", "## Roadmap", ""])
    for item in data["roadmap"]:
        md_lines.append(f"- **{item['version']}** — {item['title']}: {item['deliverable']}")
    md_lines.extend(["", "## Claim gates", ""])
    for key, value in summary["claim_gates"].items():
        md_lines.append(f"- `{key}` = `{value}`")
    md_path.write_text("\n".join(md_lines) + "\n", encoding="utf-8")
    return {"json": str(json_path), "md": str(md_path)}


write_monthly_raw_input_chain_gap_audit_report_files.__doc__ = _doc(
    "Write v0.94 monthly raw-input chain gap audit JSON and Markdown reports.",
    "Serialize the v0.94 audit metadata, missing implementation matrix, claim gates, and roadmap into report files.",
    "Optional output directory for report files; defaults to the package reports directory.",
    "Paths to written JSON and Markdown report files.",
    "Report writing does not execute any monthly calculation.",
    "write_monthly_raw_input_chain_gap_audit_report_files()['md'].endswith('.md')",
    "True",
    "tests/test_monthly_raw_input_chain_gap_audit.py::test_report_writer_creates_files",
)
