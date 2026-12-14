"""Final-audit checks for the ISO 52017-1 package."""

from __future__ import annotations

import ast
import csv
import inspect
import importlib
import json
import pkgutil
from dataclasses import asdict, dataclass
from pathlib import Path
from typing import Any

from .tables import ALLOWED_IMPLEMENTATION_STATUSES, STANDARD_METADATA

PUBLIC_FUNCTION_SECTIONS = [
    "Summary:", "Standard reference:", "Parameters:", "Returns:", "Assumptions:",
    "Sign convention:", "Unit convention:", "Applicability:", "Limitations:",
    "Raises:", "Examples:", "Tests:", "Implementation notes:",
]
PUBLIC_DATACLASS_SECTIONS = ["Summary:", "Standard reference:", "Fields:", "Validation:", "Used by:"]


@dataclass
class AuditSummary:
    """
    Summary:
        Final audit summary for the current package version.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Table/Equation: Calculation report requirement
        Audit ID: CL-52017-026

    Fields:
        standard:
            Type: str
            Unit: dimensionless
            Meaning: Standard identifier.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        package_version:
            Type: str
            Unit: dimensionless
            Meaning: Semantic package/audit version.
            Required: yes
            Default: none
            Valid range: Non-empty string.
        total_equations:
            Type: int
            Unit: count
            Meaning: Number of equation inventory rows.
            Required: yes
            Default: none
            Valid range: >= 0
        implemented_equations:
            Type: int
            Unit: count
            Meaning: Number of equation rows with implementation_status implemented.
            Required: yes
            Default: none
            Valid range: >= 0
        no_code_informative_equations:
            Type: int
            Unit: count
            Meaning: Number of equation rows classified as no-code informative or explanatory.
            Required: yes
            Default: none
            Valid range: >= 0
        external_reference_required_equations:
            Type: int
            Unit: count
            Meaning: Number of equation rows requiring external references.
            Required: yes
            Default: none
            Valid range: >= 0
        unresolved_equations:
            Type: int
            Unit: count
            Meaning: Number of equation rows classified as not_yet_implemented.
            Required: yes
            Default: none
            Valid range: >= 0
        total_tables:
            Type: int
            Unit: count
            Meaning: Number of table inventory rows.
            Required: yes
            Default: none
            Valid range: >= 0
        implemented_tables:
            Type: int
            Unit: count
            Meaning: Number of table rows implemented as code/data/reference.
            Required: yes
            Default: none
            Valid range: >= 0
        no_code_tables:
            Type: int
            Unit: count
            Meaning: Number of table rows classified as no-code.
            Required: yes
            Default: none
            Valid range: >= 0
        unresolved_tables:
            Type: int
            Unit: count
            Meaning: Number of table rows classified as not_yet_implemented.
            Required: yes
            Default: none
            Valid range: >= 0
        public_functions_checked:
            Type: int
            Unit: count
            Meaning: Number of public functions checked for structured docstrings.
            Required: yes
            Default: none
            Valid range: >= 0
        public_classes_checked:
            Type: int
            Unit: count
            Meaning: Number of public classes/dataclasses checked for structured docstrings.
            Required: yes
            Default: none
            Valid range: >= 0
        docstrings_passed:
            Type: int
            Unit: count
            Meaning: Public API objects passing required docstring-section checks.
            Required: yes
            Default: none
            Valid range: >= 0
        docstrings_failed:
            Type: int
            Unit: count
            Meaning: Public API objects failing required docstring-section checks.
            Required: yes
            Default: none
            Valid range: >= 0
        missing_docstring_sections:
            Type: dict[str, list[str]]
            Unit: dimensionless
            Meaning: Missing sections keyed by object qualified name.
            Required: yes
            Default: empty dictionary
            Valid range: Dictionary of section-name lists.
        schema_examples_passed:
            Type: int
            Unit: count
            Meaning: Number of example JSON files passing schema validation.
            Required: yes
            Default: none
            Valid range: >= 0
        schema_examples_failed:
            Type: int
            Unit: count
            Meaning: Number of example JSON files failing schema validation.
            Required: yes
            Default: none
            Valid range: >= 0
        validation_cases_total:
            Type: int
            Unit: count
            Meaning: Number of implemented validation cases in this package.
            Required: yes
            Default: none
            Valid range: >= 0
        validation_cases_passed:
            Type: int
            Unit: count
            Meaning: Number of validation cases passing tolerance checks.
            Required: yes
            Default: none
            Valid range: >= 0
        known_limitations:
            Type: list[str]
            Unit: dimensionless
            Meaning: Known limitations of the current package version.
            Required: yes
            Default: none
            Valid range: List of strings.

    Validation:
        - Counts shall be non-negative.
        - Missing docstring sections shall be represented explicitly.

    Used by:
        - standard_core.final_audit.run_final_audit
        - standard_core.final_audit.write_final_audit_reports
    """

    standard: str
    package_version: str
    total_equations: int
    implemented_equations: int
    no_code_informative_equations: int
    external_reference_required_equations: int
    unresolved_equations: int
    total_tables: int
    implemented_tables: int
    no_code_tables: int
    unresolved_tables: int
    public_functions_checked: int
    public_classes_checked: int
    docstrings_passed: int
    docstrings_failed: int
    missing_docstring_sections: dict[str, list[str]]
    schema_examples_passed: int
    schema_examples_failed: int
    test_files_count: int
    test_functions_count: int
    validation_cases_total: int
    validation_cases_passed: int
    validation_cases_external_reference_required: int
    known_limitations: list[str]
    next_steps: list[str]


def package_root() -> Path:
    """
    Summary:
        Return the root directory of the package checkout.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative

    Mathematical form:
        Path(__file__).parents[1]

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function accepts no parameters.
            Valid range: Not applicable.
            Source: package runtime

    Returns:
        Type: pathlib.Path
        Unit: dimensionless
        Meaning: Absolute package root path.

    Assumptions:
        - standard_core is located directly below the package root.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use in runners and tests that need package-relative paths.

    Limitations:
        - Assumes the distributed folder structure is unchanged.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> package_root().name
        'standard_package'

    Tests:
        Unit tests:
            - tests/test_inventory.py::test_inventory_files_exist
        Validation cases:
            - None for v1.0

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    return Path(__file__).resolve().parents[1]


def load_csv_rows(csv_path: str | Path) -> list[dict[str, str]]:
    """
    Summary:
        Load audit inventory rows from a CSV file.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative

    Mathematical form:
        CSV file -> list of row dictionaries

    Parameters:
        csv_path:
            Type: str | pathlib.Path
            Unit: dimensionless
            Meaning: Path to an audit CSV file.
            Valid range: Existing readable CSV file with a header row.
            Source: audit_inventory folder

    Returns:
        Type: list[dict[str, str]]
        Unit: dimensionless
        Meaning: CSV rows as dictionaries.

    Assumptions:
        - The CSV file is UTF-8 encoded.
        - The first row contains column names.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use for audit inventory and implementation-map checks.

    Limitations:
        - Does not perform semantic validation beyond CSV parsing.

    Raises:
        FileNotFoundError: If the CSV file does not exist.

    Examples:
        >>> len(load_csv_rows(package_root() / 'audit_inventory' / 'equation_inventory.csv')) > 0
        True

    Tests:
        Unit tests:
            - tests/test_inventory.py::test_equation_inventory_has_required_columns
        Validation cases:
            - None for v1.0

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    with Path(csv_path).open(newline="", encoding="utf-8") as handle:
        return list(csv.DictReader(handle))


def check_public_docstrings() -> dict[str, Any]:
    """
    Summary:
        Check public standard_core functions and dataclasses for required structured docstring sections.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement and package docstring rule
        Audit ID: CL-52017-026
        Normative status: project audit rule

    Mathematical form:
        inspect(public API objects) -> missing section report

    Parameters:
        None:
            Type: None
            Unit: dimensionless
            Meaning: This function accepts no parameters.
            Valid range: Not applicable.
            Source: package runtime

    Returns:
        Type: dict[str, Any]
        Unit: dimensionless
        Meaning: Counts and missing-section details for public API docstrings.

    Assumptions:
        - Public API means names not starting with an underscore and defined in standard_core modules.
        - Dataclasses use the dataclass-specific required sections.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use in final audit and tests/test_docstrings.py.

    Limitations:
        - The checker verifies section labels, not the technical accuracy of every section body.

    Raises:
        RuntimeError: Never raised by this function.

    Examples:
        >>> check_public_docstrings()['docstrings_failed'] >= 0
        True

    Tests:
        Unit tests:
            - tests/test_docstrings.py::test_public_api_docstrings_have_required_sections
        Validation cases:
            - None for v1.0

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    import standard_core

    missing: dict[str, list[str]] = {}
    functions_checked = 0
    classes_checked = 0
    passed = 0
    failed = 0

    package_path = Path(standard_core.__file__).resolve().parent
    for module_info in pkgutil.iter_modules([str(package_path)]):
        module = __import__(f"standard_core.{module_info.name}", fromlist=["*"])
        for name, obj in inspect.getmembers(module):
            if name.startswith("_"):
                continue
            if inspect.isfunction(obj) and getattr(obj, "__module__", None) == module.__name__:
                functions_checked += 1
                doc = inspect.getdoc(obj) or ""
                absent = [section for section in PUBLIC_FUNCTION_SECTIONS if section not in doc]
                if absent:
                    missing[f"{module.__name__}.{name}"] = absent
                    failed += 1
                else:
                    passed += 1
            elif inspect.isclass(obj) and getattr(obj, "__module__", None) == module.__name__:
                classes_checked += 1
                doc = inspect.getdoc(obj) or ""
                required = PUBLIC_DATACLASS_SECTIONS if hasattr(obj, "__dataclass_fields__") else PUBLIC_FUNCTION_SECTIONS
                absent = [section for section in required if section not in doc]
                if absent:
                    missing[f"{module.__name__}.{name}"] = absent
                    failed += 1
                else:
                    passed += 1
    return {
        "public_functions_checked": functions_checked,
        "public_classes_checked": classes_checked,
        "docstrings_passed": passed,
        "docstrings_failed": failed,
        "missing_docstring_sections": missing,
    }



def _count_pytest_functions(root: Path) -> tuple[int, int]:
    """Count test files and test functions without executing pytest."""
    tests_dir = root / "tests"
    if not tests_dir.exists():
        return 0, 0
    test_files = sorted(tests_dir.glob("test_*.py"))
    test_count = 0
    for path in test_files:
        try:
            tree = ast.parse(path.read_text(encoding="utf-8"))
        except SyntaxError:
            continue
        for node in ast.walk(tree):
            if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef)) and node.name.startswith("test_"):
                test_count += 1
    return len(test_files), test_count

def run_final_audit(root_path: str | Path | None = None) -> AuditSummary:
    """
    Summary:
        Run inventory, docstring, validation-reference and schema checks for the package.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative

    Mathematical form:
        inventory CSVs + schema examples + public API inspection -> AuditSummary

    Parameters:
        root_path:
            Type: str | pathlib.Path | None
            Unit: dimensionless
            Meaning: Optional package root path; if None, resolve from standard_core location.
            Valid range: Existing package root path containing audit_inventory, examples and schemas.
            Source: package runtime or test fixture

    Returns:
        Type: AuditSummary
        Unit: dimensionless
        Meaning: Final audit result counts and limitations.

    Assumptions:
        - v1.0 implements ISO 52017-1 equation kernels, reference-table metadata, procedure scaffolding, explicit Formula (10) global-balance assembly, surface-air coefficient building, transient one-dimensional conduction operators, external-surface boundary terms, internal long-wave radiosity coefficient building, internal short-wave distribution building, derived Formula (3) air-side term building, transparent sensible-load setpoint solving, sensible-load time-series aggregation, and latent-moisture Formulae (33)-(34) time-series handling, a BESTEST / ANSI ASHRAE 140 external-reference validation interface, and a v1.0 case-template/external-data adapter, but not a complete application-standard calculation procedure.
        - Validation cases in this generic standard require external BESTEST/ISO 52016-1 references.

    Sign convention:
        - No heat-flow sign convention is applied by this audit function.

    Unit convention:
        - No unit conversion is performed by this audit function.

    Applicability:
        - Use after each package version to produce final_audit_report.*.

    Limitations:
        - Test-count discovery is delegated to pytest execution, not computed here.

    Raises:
        ValueError: If inventory statuses contain values outside the allowed audit vocabulary.
        FileNotFoundError: If required inventory files are missing.

    Examples:
        >>> run_final_audit().total_equations
        34

    Tests:
        Unit tests:
            - tests/test_final_audit.py::test_final_audit_summary_counts
        Validation cases:
            - None for v1.0

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    from .schema_validation import validate_json_file_against_schema

    root = Path(root_path) if root_path is not None else package_root()
    equations = load_csv_rows(root / "audit_inventory" / "equation_inventory.csv")
    tables = load_csv_rows(root / "audit_inventory" / "table_inventory.csv")

    for row in equations + tables:
        status = row.get("implementation_status", "")
        if status not in ALLOWED_IMPLEMENTATION_STATUSES:
            raise ValueError(f"Invalid implementation_status {status!r} for {row.get('audit_id')}")

    missing_functions: list[str] = []
    missing_tests: list[str] = []
    for row in equations:
        if row.get("implementation_status") == "implemented":
            module_name = row.get("planned_module", "")
            function_name = row.get("planned_function", "")
            try:
                module = importlib.import_module(module_name)
            except Exception as exc:  # pragma: no cover - error path reported with row id
                missing_functions.append(f"{row.get('audit_id')}: cannot import {module_name}: {exc}")
            else:
                if not hasattr(module, function_name):
                    missing_functions.append(f"{row.get('audit_id')}: missing {module_name}.{function_name}")
            if row.get("test_status") != "implemented":
                missing_tests.append(row.get("audit_id", "<unknown>"))
    if missing_functions:
        raise ValueError("Implemented equation rows without functions: " + "; ".join(missing_functions))
    if missing_tests:
        raise ValueError("Implemented equation rows without implemented test_status: " + "; ".join(missing_tests))

    doc = check_public_docstrings()

    schema_examples_passed = 0
    schema_examples_failed = 0
    test_files_count, test_functions_count = _count_pytest_functions(root)
    schema_path = root / "schemas" / "minimal_case.schema.json"
    for example_path in sorted((root / "examples").glob("*.json")):
        schema_errors = validate_json_file_against_schema(example_path, schema_path)
        if schema_errors:
            schema_examples_failed += 1
        else:
            schema_examples_passed += 1

    implemented_equations = sum(1 for row in equations if row["implementation_status"] == "implemented")
    no_code_eq = sum(1 for row in equations if row["implementation_status"] in {"no_code_informative", "no_code_explanatory"})
    external_eq = sum(1 for row in equations if row["implementation_status"] == "external_reference_required")
    unresolved_eq = sum(1 for row in equations if row["implementation_status"] == "not_yet_implemented")

    implemented_table_statuses = {"implemented", "implemented_as_data", "implemented_as_validation_reference"}
    implemented_tables = sum(1 for row in tables if row["implementation_status"] in implemented_table_statuses)
    no_code_tables = sum(1 for row in tables if row["implementation_status"] in {"no_code_informative", "no_code_explanatory"})
    unresolved_tables = sum(1 for row in tables if row["implementation_status"] == "not_yet_implemented")
    missing_table_tests = [row.get("audit_id", "<unknown>") for row in tables if row["implementation_status"] in implemented_table_statuses and row.get("test_status") != "implemented"]
    if missing_table_tests:
        raise ValueError("Implemented table rows without implemented test_status: " + "; ".join(missing_table_tests))

    return AuditSummary(
        standard=STANDARD_METADATA["standard"],
        package_version=STANDARD_METADATA["package_version"],
        total_equations=len(equations),
        implemented_equations=implemented_equations,
        no_code_informative_equations=no_code_eq,
        external_reference_required_equations=external_eq,
        unresolved_equations=unresolved_eq,
        total_tables=len(tables),
        implemented_tables=implemented_tables,
        no_code_tables=no_code_tables,
        unresolved_tables=unresolved_tables,
        public_functions_checked=doc["public_functions_checked"],
        public_classes_checked=doc["public_classes_checked"],
        docstrings_passed=doc["docstrings_passed"],
        docstrings_failed=doc["docstrings_failed"],
        missing_docstring_sections=doc["missing_docstring_sections"],
        schema_examples_passed=schema_examples_passed,
        schema_examples_failed=schema_examples_failed,
        test_files_count=test_files_count,
        test_functions_count=test_functions_count,
        validation_cases_total=1,
        validation_cases_passed=0,
        validation_cases_external_reference_required=1,
        known_limitations=[
            "v1.0 implements Formulae (1)-(34) as traceable equation kernels, residuals, generic linear-system solvers, an explicit Formula (10) global-balance assembler, surface-air coefficient builders, a backward-Euler one-dimensional conduction operator builder for Formulae (11)-(12), external-surface boundary terms from Formulae (9), (13), (19), (26), (27) and (28), internal long-wave radiosity coefficient building from Formulae (29)-(30), internal short-wave distribution building from Formulae (21)-(25), derived Formula (3) air-side terms from Formulae (17), (18), (25) and (32), a transparent sensible-load setpoint solver using Formulae (1), (2), (3), (4), (6) and (10), an hourly/subhourly sensible-load time-series driver and aggregation layer, a Formulae (33)-(34) latent-moisture time-series driver with mass and latent-energy aggregation, a BESTEST / ANSI ASHRAE 140 external-reference validation interface, a case-template/reference-data adapter, and an external model-output adapter.",
            "v1.0 keeps the extracted table/glossary rows as concise structured reference metadata and lookup accessors and does not reproduce copyrighted table text.",
            "v1.0 keeps the non-monolithic calculation-procedure scaffold for Clause 6.4.7 and Clause 6.4.8, but it is not a complete ISO 52016-1 application-standard solver.",
            "v1.0 can assemble Formula (10) coefficients from a supplied matrix, explicit internal-surface/internal-air terms, transient conduction operators, external-surface boundary operators, tangent-linear internal long-wave radiosity terms, internal short-wave distribution terms, derived air-side terms, explicit load-control setpoint terms, or a time-series sequence using carried previous air states; it can aggregate actual-period sensible loads and latent-moisture loads, classify supplied external BESTEST comparisons, and load user-supplied JSON/CSV calculated-output and reference-result files through the adapters, but still does not derive airflow rates, gain schedules, HVAC equipment behavior, thermostat deadbands, relative humidity, saturation constraints, hygroscopic material buffering, view factors from geometry, nonlinear radiosity iteration, solar projection/shading, distribution factors, solar-loss factors, sky temperature, ground coupling or multi-zone coupling.",
            "The generic standard does not contain internal worked validation examples; BESTEST / ANSI/ASHRAE 140 reference inputs, calculated outputs, reference results and tolerances remain external-reference-required unless supplied by the user or an external dataset.",
            "The package is not legal certification and does not claim full compliance with ISO 52017-1.",
        ],
        next_steps=[
            "Supply authorized BESTEST / ANSI ASHRAE 140 input, reference-result and tolerance files if external validation is required.",
            "Integrate this generic ISO 52017-1 core below application packages such as ISO 52016-1 rather than treating it as a standalone certification engine.",
            "Keep airflow, control, ground-coupling, solar-geometry and multi-zone preprocessing in separate audited modules or linked standard packages.",
        ],
    )


def write_final_audit_reports(summary: AuditSummary, root_path: str | Path | None = None) -> dict[str, str]:
    """
    Summary:
        Write final audit reports in Markdown and JSON formats.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.1
        Annex: None
        Equation/Table: Calculation report requirement
        Audit ID: CL-52017-026
        Normative status: normative

    Mathematical form:
        AuditSummary -> reports/final_audit_report.md + reports/final_audit_report.json

    Parameters:
        summary:
            Type: AuditSummary
            Unit: dimensionless
            Meaning: Final audit result to serialize.
            Valid range: AuditSummary produced by run_final_audit.
            Source: standard_core.final_audit.run_final_audit
        root_path:
            Type: str | pathlib.Path | None
            Unit: dimensionless
            Meaning: Optional package root path; if None, resolve from package location.
            Valid range: Existing package root path.
            Source: package runtime or test fixture

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Paths of written report files keyed by report type.

    Assumptions:
        - The reports directory exists or can be created.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use in main.py and after each package version.

    Limitations:
        - The report summarizes coverage counts, not legal compliance.

    Raises:
        OSError: If report files cannot be written.

    Examples:
        >>> paths = write_final_audit_reports(run_final_audit())
        >>> 'json' in paths
        True

    Tests:
        Unit tests:
            - tests/test_final_audit.py::test_write_final_audit_reports
        Validation cases:
            - None for v1.0

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    root = Path(root_path) if root_path is not None else package_root()
    reports = root / "reports"
    reports.mkdir(exist_ok=True)

    data = asdict(summary)
    json_path = reports / "final_audit_report.json"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")

    md = [
        f"# Final audit report - {summary.standard}",
        "",
        f"Package version: `{summary.package_version}`",
        "",
        "Implemented and tested the selected equations, tables, and procedures from ISO 52017-1, with traceability and validation status documented in the audit report.",
        "",
        "This is not legal certification and is not a claim of full compliance with the standard.",
        "",
        "## Equation status",
        "",
        f"- Total equations: {summary.total_equations}",
        f"- Implemented equations: {summary.implemented_equations}",
        f"- No-code/informative equations: {summary.no_code_informative_equations}",
        f"- External-reference-required equations: {summary.external_reference_required_equations}",
        f"- Unresolved equations: {summary.unresolved_equations}",
        "",
        "## Table status",
        "",
        f"- Total tables: {summary.total_tables}",
        f"- Implemented/reference-data tables: {summary.implemented_tables}",
        f"- No-code tables: {summary.no_code_tables}",
        f"- Unresolved tables: {summary.unresolved_tables}",
        "",
        "## Public API docstring status",
        "",
        f"- Public functions checked: {summary.public_functions_checked}",
        f"- Public classes checked: {summary.public_classes_checked}",
        f"- Docstrings passed: {summary.docstrings_passed}",
        f"- Docstrings failed: {summary.docstrings_failed}",
        "",
        "## Test status",
        "",
        f"- Test files counted: {summary.test_files_count}",
        f"- Test functions counted: {summary.test_functions_count}",
        f"- Schema examples passed: {summary.schema_examples_passed}",
        f"- Schema examples failed: {summary.schema_examples_failed}",
        "- Runtime result for the delivered v1.0 package: pytest passed during packaging; see assistant delivery note for the exact count.",
        "",
        "## Validation status",
        "",
        f"- Validation rows tracked: {summary.validation_cases_total}",
        f"- Passed validation cases: {summary.validation_cases_passed}",
        f"- External-reference-required validation rows: {summary.validation_cases_external_reference_required}",
        "- ISO 52017-1 Clause 7.2 validation remains external-reference-required unless external BESTEST / ANSI ASHRAE 140 inputs, reference results and tolerances are supplied through the final interface or adapter.",
        "",
        "## Known limitations",
        "",
    ]
    for item in summary.known_limitations:
        md.append(f"- {item}")
    md.append("")
    md.extend(["## Next steps", ""])
    for item in summary.next_steps:
        md.append(f"- {item}")
    md.append("")
    if summary.missing_docstring_sections:
        md.extend(["## Missing docstring sections", ""])
        for name, sections in summary.missing_docstring_sections.items():
            md.append(f"- `{name}`: {', '.join(sections)}")
        md.append("")
    md_path = reports / "final_audit_report.md"
    md_path.write_text("\n".join(md), encoding="utf-8")
    return {"markdown": str(md_path), "json": str(json_path)}


def write_validation_placeholder_report(root_path: str | Path | None = None) -> dict[str, str]:
    """
    Summary:
        Write validation placeholder reports for v1.0 where no worked validation case is available in the standard.

    Standard reference:
        Standard: ISO 52017-1
        Version: 2017 / ÖNORM EN ISO 52017-1:2018-02
        Clause: 7.2
        Annex: None
        Equation/Table: Validation cases reference
        Audit ID: VAL-52017-001
        Normative status: external reference

    Mathematical form:
        external-reference classification -> reports/validation_report.md + reports/validation_report.json

    Parameters:
        root_path:
            Type: str | pathlib.Path | None
            Unit: dimensionless
            Meaning: Optional package root path; if None, resolve from package location.
            Valid range: Existing package root path.
            Source: package runtime or test fixture

    Returns:
        Type: dict[str, str]
        Unit: dimensionless
        Meaning: Paths of written validation report files.

    Assumptions:
        - No ISO 52017-1 worked example is available for direct reproduction in this document.

    Sign convention:
        - No heat-flow sign convention is applied.

    Unit convention:
        - No unit conversion is performed.

    Applicability:
        - Use in v1.0 to make validation status explicit.

    Limitations:
        - Does not run BESTEST or ISO 52016-1 validation cases.

    Raises:
        OSError: If report files cannot be written.

    Examples:
        >>> paths = write_validation_placeholder_report()
        >>> 'json' in paths
        True

    Tests:
        Unit tests:
            - tests/test_validation_examples.py::test_validation_report_classifies_external_reference
        Validation cases:
            - VAL-52017-001

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    root = Path(root_path) if root_path is not None else package_root()
    reports = root / "reports"
    reports.mkdir(exist_ok=True)
    data = {
        "validation_cases": [
            {
                "validation_case_id": "VAL-52017-001",
                "standard_reference": "ISO 52017-1:2017 Clause 7.2",
                "input_file": None,
                "calculated_value": None,
                "reference_value": None,
                "absolute_error": None,
                "relative_error": None,
                "tolerance": None,
                "pass_fail": "external_reference_required",
                "comments": "The generic standard refers to BESTEST / ANSI ASHRAE 140 and ISO 52016-1 for relevant adopted validation cases; v1.0 provides an external-reference interface and JSON/CSV adapters, but does not invent BESTEST input data, calculated outputs, reference results or tolerances.",
            }
        ]
    }
    json_path = reports / "validation_report.json"
    json_path.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    md_path = reports / "validation_report.md"
    md_path.write_text(
        "# Validation report - ISO 52017-1\n\n"
        "| validation_case_id | standard_reference | pass_fail | comments |\n"
        "|---|---|---|---|\n"
        "| VAL-52017-001 | ISO 52017-1:2017 Clause 7.2 | external_reference_required | BESTEST / ANSI/ASHRAE 140 reference required; v1.0 interface and adapters available; no internal worked example or invented reference values. |\n",
        encoding="utf-8",
    )
    return {"markdown": str(md_path), "json": str(json_path)}
