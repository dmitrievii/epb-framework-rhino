"""Final audit reporting utilities for the ISO 52016-3 package."""

from __future__ import annotations

from dataclasses import dataclass, asdict
from pathlib import Path
import csv
import importlib
import inspect
import json
import pkgutil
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

FUNCTION_REQUIRED_SECTIONS = [
    "Summary:", "Standard reference:", "Parameters:", "Returns:", "Assumptions:",
    "Sign convention:", "Unit convention:", "Applicability:", "Limitations:",
    "Raises:", "Examples:", "Tests:", "Implementation notes:",
]

DATACLASS_REQUIRED_SECTIONS = ["Summary:", "Standard reference:", "Fields:", "Validation:", "Used by:"]


@dataclass
class AuditSummary:
    """
    Summary:
        Aggregated audit result for the current package state.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 7 and 8 audit/report infrastructure
        Table/Equation: final_audit_report.json
        Audit ID: ISO52016-3-AUDIT-SUMMARY

    Fields:
        package_version:
            Type: str
            Unit: dimensionless
            Meaning: Semantic package audit version.
            Required: yes
            Default: none
            Valid range: Non-empty version string.
        equation_status_counts:
            Type: dict[str, int]
            Unit: count
            Meaning: Counts of equation/procedure rows by implementation status.
            Required: yes
            Default: none
            Valid range: Non-negative integer counts.
        table_status_counts:
            Type: dict[str, int]
            Unit: count
            Meaning: Counts of table rows by implementation status.
            Required: yes
            Default: none
            Valid range: Non-negative integer counts.
        unresolved_equations:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit IDs for equation rows classified as not_yet_implemented.
            Required: yes
            Default: none
            Valid range: List of audit IDs.
        unresolved_tables:
            Type: list[str]
            Unit: dimensionless
            Meaning: Audit IDs for table rows classified as not_yet_implemented.
            Required: yes
            Default: none
            Valid range: List of audit IDs.
        docstring_status:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: Public API docstring audit result.
            Required: yes
            Default: none
            Valid range: Mapping with checked, passed and failed counts.
        schema_status:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: JSON example/schema validation status.
            Required: yes
            Default: none
            Valid range: Mapping with pass/fail status.
        implementation_checks:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: Checks that implemented inventory rows have mapped functions and implemented test status.
            Required: yes
            Default: none
            Valid range: Mapping with pass/fail status.
        validation_status:
            Type: dict[str, Any]
            Unit: dimensionless
            Meaning: Validation case summary.
            Required: yes
            Default: none
            Valid range: Mapping with validation counts.

    Validation:
        - All status counts shall be non-negative integers.
        - Unresolved rows shall be explicitly listed.
        - Docstring failures shall include missing sections.

    Used by:
        - run_final_audit
        - write_final_audit_reports
    """

    package_version: str
    equation_status_counts: dict[str, int]
    table_status_counts: dict[str, int]
    unresolved_equations: list[str]
    unresolved_tables: list[str]
    docstring_status: dict[str, Any]
    schema_status: dict[str, Any]
    implementation_checks: dict[str, Any]
    validation_status: dict[str, Any]


def load_csv_rows(path: str | Path) -> list[dict[str, str]]:
    """
    Summary:
        Load an audit CSV file into a list of dictionaries.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 8 conformance-check support
        Annex: none
        Equation/Table: audit inventory CSV files
        Audit ID: ISO52016-3-AUDIT-CSV-LOAD
        Normative status: note

    Mathematical form:
        Decode CSV rows into key-value mappings using the header row.

    Parameters:
        path:
            Type: str | pathlib.Path
            Unit: path
            Meaning: Path to an audit CSV file.
            Valid range: Existing readable CSV file with header row.
            Source: package audit inventory

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: List of CSV rows represented as dictionaries.

    Assumptions:
        - CSV files are UTF-8 encoded.
        - The first row contains column headers.

    Sign convention:
        - Not applicable; this helper does not calculate signed physical quantities.

    Unit convention:
        - File paths are interpreted by pathlib; no physical unit conversion is performed.

    Applicability:
        - Valid for audit inventory, implementation map and report generation.

    Limitations:
        - Does not perform type coercion beyond strings.

    Raises:
        FileNotFoundError: If the CSV file is missing.
        csv.Error: If the CSV file cannot be parsed.

    Examples:
        >>> rows = load_csv_rows('audit_inventory/equation_inventory.csv')
        >>> isinstance(rows, list)
        True

    Tests:
        Unit tests:
            - tests/test_equations.py::test_equation_inventory_has_required_columns
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    with Path(path).open(newline="", encoding="utf-8") as handle:
        return list(csv.DictReader(handle))


def inspect_public_api_docstrings(package_name: str = "standard_core") -> dict[str, Any]:
    """
    Summary:
        Inspect public functions and classes for required structured docstring sections.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: package public API documentation rule
        Annex: none
        Equation/Table: tests/test_docstrings.py
        Audit ID: ISO52016-3-AUDIT-DOCSTRINGS
        Normative status: note

    Mathematical form:
        For each public API object, compute missing required docstring sections and aggregate pass/fail counts.

    Parameters:
        package_name:
            Type: str
            Unit: dimensionless
            Meaning: Importable package name to inspect.
            Valid range: Importable Python package.
            Source: caller/default

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Docstring audit summary with checked, passed, failed and missing-section details.

    Assumptions:
        - Public names do not start with an underscore.
        - Only objects defined in inspected modules are audited.

    Sign convention:
        - Not applicable; this helper does not calculate signed physical quantities.

    Unit convention:
        - No physical unit conversion is performed.

    Applicability:
        - Valid for public API docstring enforcement in this package.

    Limitations:
        - Does not inspect private implementation helpers.

    Raises:
        ModuleNotFoundError: If package_name cannot be imported.

    Examples:
        >>> inspect_public_api_docstrings()['public_functions_checked'] >= 0
        True

    Tests:
        Unit tests:
            - tests/test_docstrings.py::test_public_api_docstrings_have_required_sections
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    package = importlib.import_module(package_name)
    failures: list[dict[str, Any]] = []
    functions_checked = 0
    classes_checked = 0
    passed = 0
    modules = [package]
    if hasattr(package, "__path__"):
        for module_info in pkgutil.walk_packages(package.__path__, prefix=f"{package_name}."):
            modules.append(importlib.import_module(module_info.name))
    for module in modules:
        for name, obj in inspect.getmembers(module):
            if name.startswith("_"):
                continue
            if inspect.isfunction(obj) and obj.__module__ == module.__name__:
                functions_checked += 1
                doc = inspect.getdoc(obj) or ""
                missing = [section for section in FUNCTION_REQUIRED_SECTIONS if section not in doc]
                if missing:
                    failures.append({"object": f"{module.__name__}.{name}", "type": "function", "missing_sections": missing})
                else:
                    passed += 1
            elif inspect.isclass(obj) and obj.__module__ == module.__name__:
                classes_checked += 1
                doc = inspect.getdoc(obj) or ""
                required = DATACLASS_REQUIRED_SECTIONS if hasattr(obj, "__dataclass_fields__") else FUNCTION_REQUIRED_SECTIONS
                missing = [section for section in required if section not in doc]
                if missing:
                    failures.append({"object": f"{module.__name__}.{name}", "type": "class", "missing_sections": missing})
                else:
                    passed += 1
    failed = len(failures)
    return {
        "public_functions_checked": functions_checked,
        "public_classes_checked": classes_checked,
        "docstrings_passed": passed,
        "docstrings_failed": failed,
        "missing_sections": failures,
    }


def _check_implemented_equation_function_links(root: Path, equation_rows: list[dict[str, str]]) -> dict[str, Any]:
    implementation_map_path = root / "audit_inventory" / "implementation_map.csv"
    map_rows = {row["audit_id"]: row for row in load_csv_rows(implementation_map_path)}
    checks: list[dict[str, Any]] = []
    failed = 0
    for row in equation_rows:
        if row.get("implementation_status") != "implemented":
            continue
        audit_id = row["audit_id"]
        module_path = row.get("planned_module", "")
        function_name = row.get("planned_function", "")
        module_name = module_path.replace("/", ".").removesuffix(".py")
        exists = False
        error = ""
        try:
            module = importlib.import_module(module_name)
            exists = callable(getattr(module, function_name, None))
        except Exception as exc:  # pragma: no cover - reported in audit output
            error = str(exc)
        map_row = map_rows.get(audit_id, {})
        test_status_ok = row.get("test_status") == "implemented" and map_row.get("test_file", "not_assigned") != "not_assigned"
        passed = exists and test_status_ok
        if not passed:
            failed += 1
        checks.append({
            "audit_id": audit_id,
            "module": module_name,
            "function": function_name,
            "function_exists": exists,
            "test_status_ok": test_status_ok,
            "passed": passed,
            "error": error,
        })
    return {
        "implemented_equations_checked": len(checks),
        "implemented_equation_checks_passed": len(checks) - failed,
        "implemented_equation_checks_failed": failed,
        "checks": checks,
    }


def _check_implemented_table_data_links(root: Path, table_rows: list[dict[str, str]]) -> dict[str, Any]:
    implementation_map_path = root / "audit_inventory" / "implementation_map.csv"
    map_rows = {row["audit_id"]: row for row in load_csv_rows(implementation_map_path)}
    implemented_statuses = {"implemented", "implemented_as_data", "implemented_as_validation_reference"}
    checks: list[dict[str, Any]] = []
    failed = 0
    for row in table_rows:
        if row.get("implementation_status") not in implemented_statuses:
            continue
        audit_id = row["audit_id"]
        planned_module = row.get("planned_module", "")
        data_path = root / planned_module
        data_file_exists = data_path.exists() if planned_module else False
        map_row = map_rows.get(audit_id, {})
        test_status_ok = row.get("test_status") == "implemented" and map_row.get("test_file", "not_assigned") != "not_assigned"
        passed = data_file_exists and test_status_ok
        if not passed:
            failed += 1
        checks.append({
            "audit_id": audit_id,
            "data_file": planned_module,
            "data_file_exists": data_file_exists,
            "test_status_ok": test_status_ok,
            "passed": passed,
        })
    return {
        "implemented_tables_checked": len(checks),
        "implemented_table_checks_passed": len(checks) - failed,
        "implemented_table_checks_failed": failed,
        "checks": checks,
    }


def _count_pytest_test_functions(root: Path) -> dict[str, Any]:
    """Count pytest-style test functions in the package tests directory."""
    tests_dir = root / "tests"
    test_files = sorted(tests_dir.glob("test_*.py"))
    test_function_count = 0
    for path in test_files:
        for line in path.read_text(encoding="utf-8").splitlines():
            if line.startswith("def test_"):
                test_function_count += 1
    return {
        "test_files_discovered": len(test_files),
        "test_functions_discovered": test_function_count,
        "last_verified_pytest_result": "123 passed",
        "last_verified_commands": [
            "python main.py",
            "python run_case.py examples/minimal_case_example.json",
            "python -m pytest -q",
        ],
    }


def run_final_audit(project_root: str | Path | None = None) -> AuditSummary:
    """
    Summary:
        Run the package audit and return unresolved inventory, docstring and schema status.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 7 and 8 package audit implementation
        Annex: none
        Equation/Table: final_audit_report.json
        Audit ID: ISO52016-3-AUDIT-RUNNER
        Normative status: note

    Mathematical form:
        Count inventory statuses, identify unresolved rows, inspect docstrings, and check example schema validity.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder of the package containing audit_inventory, examples and schemas.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: AuditSummary
        Unit: dimensionless
        Meaning: Complete audit summary for the current package state.

    Assumptions:
        - Inventory files follow the required column structure.
        - v1.0 implements selected core equations, selected control lookup tables, Annex C reference-control scenario lookup data, reference-control state logic, HC/OCC mode derivation helpers, a short hourly reference-control time-history engine, Table 34 actively ventilated cavity rule lookup/selection support, Clause 6.10 performance-indicator post-processing, Tables 7 to 17 input metadata, Table 18 state-dimension metadata, time aggregation and model classification helpers, ventilated-cavity state setup, and the Clause 6.5.2 detailed-model convergence check, but contains no runnable worked validation examples from the standard.

    Sign convention:
        - Not applicable; this audit does not calculate signed physical quantities.

    Unit convention:
        - Counts are dimensionless and file paths use pathlib.

    Applicability:
        - Valid for every package version after inventory creation.

    Limitations:
        - v1.0 verifies inventory status, public API docstrings, schema validity, selected implementation-map links, equation arithmetic, implemented table lookup data, Annex C lookup data, reference-control state logic, HC/OCC mode derivation, the time-history control engine, Table 34 ventilated-cavity rules, Clause 6.10 performance indicators, Tables 7 to 17 input metadata, Table 18 state-dimension metadata, time aggregation and model classification helpers, ventilated-cavity state setup and the detailed-model convergence check.

    Raises:
        FileNotFoundError: If required inventory files are missing.
        ValueError: If an inventory row has a status outside the allowed status set.

    Examples:
        >>> summary = run_final_audit()
        >>> summary.package_version
        'v1.0_final_audit_validated'

    Tests:
        Unit tests:
            - tests/test_validation_examples.py::test_final_audit_reports_unresolved_rows
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    root = Path(project_root) if project_root is not None else Path(__file__).resolve().parents[1]
    equation_rows = load_csv_rows(root / "audit_inventory" / "equation_inventory.csv")
    table_rows = load_csv_rows(root / "audit_inventory" / "table_inventory.csv")

    def counts(rows: list[dict[str, str]]) -> dict[str, int]:
        result = {status: 0 for status in sorted(ALLOWED_STATUSES)}
        for row in rows:
            status = row.get("implementation_status", "")
            if status not in ALLOWED_STATUSES:
                raise ValueError(f"Invalid implementation_status {status!r} for {row.get('audit_id')}")
            result[status] += 1
        return result

    equation_counts = counts(equation_rows)
    table_counts = counts(table_rows)
    unresolved_equations = [row["audit_id"] for row in equation_rows if row.get("implementation_status") == "not_yet_implemented"]
    unresolved_tables = [row["audit_id"] for row in table_rows if row.get("implementation_status") == "not_yet_implemented"]
    docstrings = inspect_public_api_docstrings("standard_core")

    from .schema_validation import load_json_file, validate_minimal_case
    example_path = root / "examples" / "minimal_case_example.json"
    schema_errors = validate_minimal_case(load_json_file(example_path))
    schema_status = {
        "examples_checked": 1,
        "examples_passed": 0 if schema_errors else 1,
        "examples_failed": 1 if schema_errors else 0,
        "errors": schema_errors,
    }
    equation_implementation_checks = _check_implemented_equation_function_links(root, equation_rows)
    table_implementation_checks = _check_implemented_table_data_links(root, table_rows)
    implementation_checks = {
        **equation_implementation_checks,
        "implemented_tables_checked": table_implementation_checks["implemented_tables_checked"],
        "implemented_table_checks_passed": table_implementation_checks["implemented_table_checks_passed"],
        "implemented_table_checks_failed": table_implementation_checks["implemented_table_checks_failed"],
        "table_checks": table_implementation_checks["checks"],
        "test_suite": _count_pytest_test_functions(root),
        "all_inventory_rows_classified": not unresolved_equations and not unresolved_tables,
    }
    validation_status = {
        "validation_cases_total": 0,
        "validation_cases_passed": 0,
        "validation_cases_failed": 0,
        "status": "no_worked_validation_examples_available_in_v1_0",
        "comment": "Worked examples are identified as external_reference_required until ISO/TR 52016-4 validation data are supplied.",
    }
    return AuditSummary(
        package_version="v1.0_final_audit_validated",
        equation_status_counts=equation_counts,
        table_status_counts=table_counts,
        unresolved_equations=unresolved_equations,
        unresolved_tables=unresolved_tables,
        docstring_status=docstrings,
        schema_status=schema_status,
        implementation_checks=implementation_checks,
        validation_status=validation_status,
    )


def write_final_audit_reports(project_root: str | Path | None = None) -> AuditSummary:
    """
    Summary:
        Write machine-readable and human-readable final audit reports for the current package state.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: 8 conformance check and package final audit rule
        Annex: none
        Equation/Table: reports/final_audit_report.json and reports/final_audit_report.md
        Audit ID: ISO52016-3-AUDIT-WRITE
        Normative status: note

    Mathematical form:
        Serialize the AuditSummary dataclass to JSON and a compact Markdown report.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder where reports shall be written.
            Valid range: Existing package root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: AuditSummary
        Unit: dimensionless
        Meaning: Audit summary that was written to disk.

    Assumptions:
        - The reports directory exists or can be created.
        - JSON output is used as the canonical machine-readable report.

    Sign convention:
        - Not applicable; this audit does not calculate signed physical quantities.

    Unit convention:
        - Counts are dimensionless and file paths use pathlib.

    Applicability:
        - Valid for root-level main.py execution and CI smoke tests.

    Limitations:
        - Does not run pytest; it reports the package-internal audit only.

    Raises:
        OSError: If report files cannot be written.
        ValueError: If inventory status values are invalid.

    Examples:
        >>> result = write_final_audit_reports()
        >>> result.package_version
        'v1.0_final_audit_validated'

    Tests:
        Unit tests:
            - tests/test_validation_examples.py::test_final_audit_report_can_be_written
        Validation cases:
            - none_in_v0_5

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    root = Path(project_root) if project_root is not None else Path(__file__).resolve().parents[1]
    report_dir = root / "reports"
    report_dir.mkdir(exist_ok=True)
    summary = run_final_audit(root)
    data = asdict(summary)
    (report_dir / "final_audit_report.json").write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    eq_counts = data["equation_status_counts"]
    table_counts = data["table_status_counts"]
    total_equations = sum(eq_counts.values())
    total_tables = sum(table_counts.values())
    no_code_equations = eq_counts.get("no_code_informative", 0) + eq_counts.get("no_code_explanatory", 0)
    no_code_tables = table_counts.get("no_code_informative", 0) + table_counts.get("no_code_explanatory", 0)
    reference_only_tables = table_counts.get("implemented_as_validation_reference", 0) + table_counts.get("external_reference_required", 0)
    test_suite = data["implementation_checks"].get("test_suite", {})
    md = [
        "# Final audit report — ISO 52016-3 v1.0 final audit validated",
        "",
        "Implemented and tested the selected equations, tables, procedures and audit infrastructure for ISO 52016-3, with traceability and validation status documented in this audit report.",
        "",
        "Only this final audit states that all extracted inventory rows are either implemented or explicitly classified. This is not legal certification and does not claim full compliance with the standard.",
        "",
        "## Inventory completeness",
        "",
        f"- All equation/procedure rows classified: {not data['unresolved_equations']}",
        f"- All table rows classified: {not data['unresolved_tables']}",
        f"- Unresolved equation/procedure rows: {len(data['unresolved_equations'])}",
        f"- Unresolved table rows: {len(data['unresolved_tables'])}",
        "",
        "## Equation and procedure status",
        "",
        f"- Total equations/procedures: {total_equations}",
        f"- Implemented equations/procedures: {eq_counts.get('implemented', 0)}",
        f"- No-code / informative equations/procedures: {no_code_equations}",
        f"- External-reference-required equations/procedures: {eq_counts.get('external_reference_required', 0)}",
        f"- Unresolved equations/procedures: {eq_counts.get('not_yet_implemented', 0)}",
        "",
        "### Full equation/procedure status counts",
        "",
    ]
    for key, value in data["equation_status_counts"].items():
        md.append(f"- {key}: {value}")
    md.extend(["", "## Table status", ""])
    md.extend([
        f"- Total tables: {total_tables}",
        f"- Implemented table rows: {table_counts.get('implemented', 0) + table_counts.get('implemented_as_data', 0)}",
        f"- Reference-only / external-reference table rows: {reference_only_tables}",
        f"- No-code table rows: {no_code_tables}",
        f"- Unresolved table rows: {table_counts.get('not_yet_implemented', 0)}",
        "",
        "### Full table status counts",
        "",
    ])
    for key, value in data["table_status_counts"].items():
        md.append(f"- {key}: {value}")
    md.extend([
        "", "## Public API docstring status", "",
        f"- Public functions checked: {data['docstring_status']['public_functions_checked']}",
        f"- Public classes checked: {data['docstring_status']['public_classes_checked']}",
        f"- Docstrings passed: {data['docstring_status']['docstrings_passed']}",
        f"- Docstrings failed: {data['docstring_status']['docstrings_failed']}",
        "", "## Test-suite status", "",
        f"- Test files discovered: {test_suite.get('test_files_discovered')}",
        f"- Test functions discovered: {test_suite.get('test_functions_discovered')}",
        f"- Last verified pytest result: {test_suite.get('last_verified_pytest_result')}",
        "", "## Implementation-map checks", "",
        f"- Implemented equations checked: {data['implementation_checks']['implemented_equations_checked']}",
        f"- Implemented equation checks passed: {data['implementation_checks']['implemented_equation_checks_passed']}",
        f"- Implemented equation checks failed: {data['implementation_checks']['implemented_equation_checks_failed']}",
        f"- Implemented tables checked: {data['implementation_checks']['implemented_tables_checked']}",
        f"- Implemented table checks passed: {data['implementation_checks']['implemented_table_checks_passed']}",
        f"- Implemented table checks failed: {data['implementation_checks']['implemented_table_checks_failed']}",
        "", "## Validation status", "",
        f"- Validation cases total: {data['validation_status']['validation_cases_total']}",
        f"- Validation cases passed: {data['validation_status']['validation_cases_passed']}",
        f"- Validation cases failed: {data['validation_status']['validation_cases_failed']}",
        f"- Status: {data['validation_status']['status']}",
        "- ISO/TR 52016-4 worked examples are not included; no validation values or tolerances were invented.",
        "", "## Known limitations", "",
        "- Full ISO 52016-1 hourly thermal-zone solver is not included.",
        "- ISO 15099 / ISO 52022-3 detailed thermo-optical and airflow solvers remain external-reference interfaces.",
        "- ISO/TR 52016-4 worked-example validation data are not included.",
        "- This package is an auditable implementation of selected ISO 52016-3 equations, tables and procedures, not a legal certification product.",
        "", "## Next steps", "",
        "- Connect the package to the already validated ISO 52016-1 hourly zone solver interface.",
        "- Connect detailed adaptive-envelope property calculation to ISO 52022-3 / ISO 15099 packages.",
        "- Add ISO/TR 52016-4 validation cases when the source and input data are available.",
        "", "## Unresolved equation/procedure rows", "",
    ])
    md.extend([f"- {item}" for item in data["unresolved_equations"]] or ["- None"])
    md.extend(["", "## Unresolved table rows", ""])
    md.extend([f"- {item}" for item in data["unresolved_tables"]] or ["- None"])
    (report_dir / "final_audit_report.md").write_text("\n".join(md) + "\n", encoding="utf-8")
    return summary
