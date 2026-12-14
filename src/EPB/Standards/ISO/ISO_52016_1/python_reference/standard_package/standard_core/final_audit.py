"""Final audit utilities for the ISO 52016-1 traceable package."""

from __future__ import annotations

import csv
import importlib
import inspect
import json
import pkgutil
from pathlib import Path
from typing import Any

ALLOWED_STATUSES = {
    "implemented",
    "implemented_as_data",
    "implemented_as_validation_reference",
    "no_code_informative",
    "no_code_explanatory",
    "external_reference_required",
    "not_yet_implemented",
}

REQUIRED_FUNCTION_SECTIONS = [
    "Summary:",
    "Standard reference:",
    "Parameters:",
    "Returns:",
    "Assumptions:",
    "Sign convention:",
    "Unit convention:",
    "Applicability:",
    "Limitations:",
    "Raises:",
    "Examples:",
    "Tests:",
    "Implementation notes:",
]

REQUIRED_DATACLASS_SECTIONS = [
    "Summary:",
    "Standard reference:",
    "Fields:",
    "Validation:",
    "Used by:",
]


def _read_csv(path: Path) -> list[dict[str, str]]:
    with path.open("r", encoding="utf-8", newline="") as handle:
        return list(csv.DictReader(handle))


def _write_json(path: Path, data: dict[str, Any]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")


def _audit_docstrings(package_root: Path) -> dict[str, Any]:
    import standard_core

    package_name = standard_core.__name__
    failures: list[dict[str, Any]] = []
    public_functions_checked = 0
    public_classes_checked = 0

    for module_info in pkgutil.walk_packages(standard_core.__path__, prefix=f"{package_name}."):
        module = importlib.import_module(module_info.name)
        for name, obj in inspect.getmembers(module):
            if name.startswith("_"):
                continue
            if inspect.isfunction(obj) and obj.__module__ == module.__name__:
                public_functions_checked += 1
                doc = inspect.getdoc(obj) or ""
                missing = [section for section in REQUIRED_FUNCTION_SECTIONS if section not in doc]
                if missing:
                    failures.append({"object": f"{module.__name__}.{name}", "type": "function", "missing_sections": missing})
            elif inspect.isclass(obj) and obj.__module__ == module.__name__:
                public_classes_checked += 1
                doc = inspect.getdoc(obj) or ""
                required = REQUIRED_DATACLASS_SECTIONS if hasattr(obj, "__dataclass_fields__") else REQUIRED_FUNCTION_SECTIONS
                missing = [section for section in required if section not in doc]
                if missing:
                    failures.append({"object": f"{module.__name__}.{name}", "type": "class", "missing_sections": missing})

    return {
        "public_functions_checked": public_functions_checked,
        "public_classes_checked": public_classes_checked,
        "docstrings_passed": len(failures) == 0,
        "docstrings_failed": len(failures),
        "missing_sections": failures,
    }


def run_final_audit(package_root: str | Path = ".") -> dict[str, Any]:
    """
    Summary:
        Run the package-level traceability audit over inventories, docstrings, schemas, and validation status.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Package audit procedure covering Clauses 6-8 and Annexes A-G
        Annex: A-G
        Equation/Table: None; package audit utility
        Audit ID: PACKAGE_AUDIT_FINAL
        Normative status: implementation audit, not a standard clause

    Parameters:
        package_root:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Root folder of the generated package.
            Valid range: Existing package root containing audit_inventory.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless audit data
        Meaning: Final audit summary with inventory counts, unresolved rows, docstring status, validation status, and next steps.

    Assumptions:
        - Inventory files are UTF-8 CSV files with required columns.
        - External-reference-required rows are allowed only when explicitly classified and traceable.
        - Validation evidence is case-specific unless a multi-case tolerance policy is approved.

    Sign convention:
        - Not applicable; this audit function does not calculate thermal loads.

    Unit convention:
        - Counts are dimensionless.
        - File paths are local filesystem paths.

    Applicability:
        - Valid for generated package audits following the standard-package workflow.

    Limitations:
        - The audit checks metadata consistency and stored validation evidence; it does not provide legal certification.
        - It does not complete BEST640 or unresolved BEST900 Clause 7.2 validation.

    Raises:
        FileNotFoundError: If a required inventory file is missing.
        ValueError: If inventory rows contain unsupported implementation statuses.

    Examples:
        >>> isinstance(run_final_audit('.'), dict)
        True

    Tests:
        Unit tests:
            - tests/test_validation_examples.py::test_final_audit_runs
        Validation cases:
            - package_audit_v0_91

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    root = Path(package_root)
    equation_rows = _read_csv(root / "audit_inventory" / "equation_inventory.csv")
    table_rows = _read_csv(root / "audit_inventory" / "table_inventory.csv")
    implementation_rows = _read_csv(root / "audit_inventory" / "implementation_map.csv")

    invalid_status_rows = []
    for source, rows, col in [
        ("equation", equation_rows, "implementation_status"),
        ("table", table_rows, "implementation_status"),
        ("implementation_map", implementation_rows, "status"),
    ]:
        for row in rows:
            status = row.get(col, "")
            if status not in ALLOWED_STATUSES:
                invalid_status_rows.append({"source": source, "audit_id": row.get("audit_id"), "status": status})
    if invalid_status_rows:
        raise ValueError(f"Unsupported implementation statuses found: {invalid_status_rows[:5]}")

    eq_status_counts = {status: 0 for status in sorted(ALLOWED_STATUSES)}
    for row in equation_rows:
        eq_status_counts[row["implementation_status"]] += 1
    table_status_counts = {status: 0 for status in sorted(ALLOWED_STATUSES)}
    for row in table_rows:
        table_status_counts[row["implementation_status"]] += 1

    unresolved_equations = [row["audit_id"] for row in equation_rows if row["implementation_status"] == "not_yet_implemented"]
    unresolved_tables = [row["audit_id"] for row in table_rows if row["implementation_status"] == "not_yet_implemented"]
    external_reference_rows = [row["audit_id"] for row in equation_rows if row["implementation_status"] == "external_reference_required"]

    validation_report_path = root / "reports" / "validation_freeze_after_hourly_and_monthly_xlsm_equivalence_v0_89.json"
    if validation_report_path.exists():
        validation_status = json.loads(validation_report_path.read_text(encoding="utf-8"))
    else:
        validation_status = {"summary": {"status": "not_created_yet"}}

    full_audit_path = root / "data" / "full_standard_audit_and_preprocessor_integration_roadmap_v090.json"
    if full_audit_path.exists():
        full_standard_audit = json.loads(full_audit_path.read_text(encoding="utf-8"))
    else:
        full_standard_audit = {"status": "not_created_yet"}

    preprocessor_orchestrator_path = root / "data" / "preprocessor_orchestrator_stub_v092.json"
    if preprocessor_orchestrator_path.exists():
        preprocessor_orchestrator = json.loads(preprocessor_orchestrator_path.read_text(encoding="utf-8"))
    else:
        preprocessor_orchestrator = {"status": "not_created_yet"}

    strict_ground_path = root / "data" / "strict_ground_element_node_mapper_v093.json"
    if strict_ground_path.exists():
        strict_ground = json.loads(strict_ground_path.read_text(encoding="utf-8"))
    else:
        strict_ground = {"status": "not_created_yet"}

    monthly_raw_gap_path = root / "data" / "monthly_raw_input_chain_gap_audit_v094.json"
    if monthly_raw_gap_path.exists():
        monthly_raw_gap = json.loads(monthly_raw_gap_path.read_text(encoding="utf-8"))
    else:
        monthly_raw_gap = {"status": "not_created_yet"}

    monthly_orchestrator_path = root / "data" / "monthly_preprocessor_orchestrator_and_contract_to_helper_binding_v096.json"
    if monthly_orchestrator_path.exists():
        monthly_orchestrator = json.loads(monthly_orchestrator_path.read_text(encoding="utf-8"))
    else:
        monthly_orchestrator = {"status": "not_created_yet"}

    examples_schema_status = []
    for example in sorted((root / "examples").glob("*.json")):
        examples_schema_status.append({"example_file": str(example.relative_to(root)), "schema_status": "checked_by_tests/test_schemas.py"})

    docstring_status = _audit_docstrings(root)

    return {
        "package_version": "v0.96_monthly_preprocessor_orchestrator_and_contract_to_helper_binding",
        "standard": "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1",
        "status_statement": "All audit inventory rows are classified with zero unresolved equation/table rows. The ISO 52016-1 package implements the hourly zone-solver route and monthly helper route, while external-reference-required rows are intentionally delegated to validated preprocessors. v0.96 adds a monthly preprocessor orchestrator and contract-to-helper binding that executes the existing monthly helper chain from preprocessed monthly contracts while still blocking raw workbook monthly-validation claims. This is not legal certification and not final multi-case Clause 7.2 validation.",
        "equations": {
            "total_equations": len(equation_rows),
            "implemented_equations": eq_status_counts["implemented"],
            "implemented_as_data_equations": eq_status_counts["implemented_as_data"],
            "external_reference_required_equations": eq_status_counts["external_reference_required"],
            "unresolved_equations": len(unresolved_equations),
            "status_counts": eq_status_counts,
            "external_reference_required_audit_ids": external_reference_rows,
            "unresolved_audit_ids_sample": unresolved_equations[:25],
        },
        "tables": {
            "total_tables": len(table_rows),
            "implemented_tables": table_status_counts["implemented"] + table_status_counts["implemented_as_data"],
            "reference_only_tables": table_status_counts["implemented_as_validation_reference"],
            "no_code_tables": table_status_counts["no_code_informative"] + table_status_counts["no_code_explanatory"],
            "unresolved_tables": len(unresolved_tables),
            "status_counts": table_status_counts,
            "unresolved_audit_ids_sample": unresolved_tables[:25],
        },
        "public_api_docstring_status": docstring_status,
        "validation_status": validation_status,
        "full_standard_audit": full_standard_audit,
        "preprocessor_orchestrator_stub": preprocessor_orchestrator,
        "strict_ground_element_node_mapper": strict_ground,
        "monthly_raw_input_chain_gap_audit": monthly_raw_gap,
        "monthly_preprocessor_orchestrator_binding": monthly_orchestrator,
        "examples_schema_status": examples_schema_status,
        "known_limitations": [
            "Final multi-case Clause 7.2 validation remains blocked until BEST640 and BEST900 are resolved and tolerance policy is approved.",
            "Whole-standard/full legal compliance is not claimed.",
            "Five procedure/dependency rows are intentionally external-reference-required and must be supplied through validated preprocessors or explicit inputs.",
            "Ground elements are strict-only from v0.93: the public GroundBoundaryContract rejects equivalent-boundary ground fields and maps ISO 13370 outputs through ISO 52016-1 Eq. 48/49/50.",
            "The monthly route is classified in v0.94 as a preprocessed-input helper chain; v0.96 can execute the existing monthly helper chain from monthly contracts, but full raw workbook/preprocessor input to Output_m validation remains blocked until raw xlsm extraction and long-unoccupied branches are implemented.",
            "Annex A/B default choices are inventoried as data but not applied silently; national choices must be explicit.",
            "Annex D multi-zone thermal coupling is implemented as helper/orchestration logic, not as a monolithic coupled-zone solver inside ISO 52016-1.",
            "Annex E/F/G product-property, direct/diffuse shading, and dynamic transparent-element routes now have explicit v0.91 preprocessor contract schemas and v0.92 orchestration examples but still require external validated package outputs.",
            "Excel VBA macros were not re-executed in this environment; cached workbook evidence is used for BEST600/BEST940 equivalence.",
        ],
        "next_steps": [
            "Implement v0.97 raw BEST600/BEST940 xlsm monthly input extraction to monthly contracts before claiming raw monthly validation.",
            "Use v0.96 monthly contract-to-helper execution only for preprocessed monthly contract bundles; keep long-unoccupied branch execution blocked until explicitly connected.",
            "Use the v0.92 integration smoke examples for climate/solar, envelope, ground, transparent element, use profile, and solver settings contracts.",
            "Keep ISO 52016-1 as the hourly zone solver and connect other validated standard packages only through explicit preprocessed inputs.",
            "Resume BEST640/BEST900 Clause 7.2 validation after the solver contracts are stable.",
        ],
    }


def write_audit_reports(package_root: str | Path = ".") -> dict[str, Any]:
    """
    Summary:
        Write machine-readable and human-readable final audit reports for the current package state.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Package audit procedure covering Clauses 6-8 and Annexes A-G
        Annex: A-G
        Equation/Table: None; package report writer
        Audit ID: PACKAGE_AUDIT_REPORT_WRITER
        Normative status: implementation audit, not a standard clause

    Parameters:
        package_root:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Root folder of the generated package.
            Valid range: Existing package root containing audit_inventory and reports folders.
            Source: caller

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless audit data
        Meaning: The audit dictionary written to reports/final_audit_report.json.

    Assumptions:
        - The caller has write permission to the reports folder.
        - The package follows the required audit inventory structure.

    Sign convention:
        - Not applicable; this function does not calculate heat flow.

    Unit convention:
        - Counts are dimensionless.
        - Paths are local filesystem paths.

    Applicability:
        - Valid for generated package versions using the audit workflow.

    Limitations:
        - Report generation does not replace technical validation of implemented equations.
        - The report is not legal certification.

    Raises:
        FileNotFoundError: If inventory files are missing.
        ValueError: If unsupported implementation statuses are found.

    Examples:
        >>> report = write_audit_reports('.')
        >>> 'equations' in report
        True

    Tests:
        Unit tests:
            - tests/test_validation_examples.py::test_final_audit_runs
        Validation cases:
            - package_audit_v0_91

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    root = Path(package_root)
    report = run_final_audit(root)
    reports_dir = root / "reports"
    reports_dir.mkdir(parents=True, exist_ok=True)
    _write_json(reports_dir / "final_audit_report.json", report)

    md = [
        "# Final audit report — ISO 52016-1 package",
        "",
        f"Package version: `{report['package_version']}`",
        "",
        report["status_statement"],
        "",
        "## Equation status",
        "",
        f"- Total equations/formula/procedure rows: {report['equations']['total_equations']}",
        f"- Implemented rows: {report['equations']['implemented_equations']}",
        f"- Implemented-as-data rows: {report['equations']['implemented_as_data_equations']}",
        f"- External-reference-required rows: {report['equations']['external_reference_required_equations']}",
        f"- Unresolved rows: {report['equations']['unresolved_equations']}",
        "",
        "## Table status",
        "",
        f"- Total tables: {report['tables']['total_tables']}",
        f"- Implemented/reference data tables: {report['tables']['implemented_tables']}",
        f"- Reference-only validation tables: {report['tables']['reference_only_tables']}",
        f"- No-code tables: {report['tables']['no_code_tables']}",
        f"- Unresolved tables: {report['tables']['unresolved_tables']}",
        "",
        "## Public API docstrings",
        "",
        f"- Public functions checked: {report['public_api_docstring_status']['public_functions_checked']}",
        f"- Public classes checked: {report['public_api_docstring_status']['public_classes_checked']}",
        f"- Docstrings passed: {report['public_api_docstring_status']['docstrings_passed']}",
        f"- Docstrings failed: {report['public_api_docstring_status']['docstrings_failed']}",
        "",
        "## Known limitations",
        "",
    ]
    md.extend([f"- {item}" for item in report["known_limitations"]])
    md.extend(["", "## Next steps", ""])
    md.extend([f"- {item}" for item in report["next_steps"]])
    (reports_dir / "final_audit_report.md").write_text("\n".join(md) + "\n", encoding="utf-8")
    return report
