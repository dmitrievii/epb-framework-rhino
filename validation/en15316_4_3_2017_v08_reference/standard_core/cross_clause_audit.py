"""Cross-clause traceability audit for BS EN 15316-4-3:2017 Methods 1-6."""
from __future__ import annotations

import csv
import json
from pathlib import Path


def run_cross_clause_traceability_audit(root_dir: str | Path = "."):
    """Audit each method across inputs, equations, outputs, Clause 7, and Clause 8.

    Summary:
        Verify that every Method 1-6 row in the package cross-clause map resolves to registered input/output tables, implemented equation functions, the implemented Clause 7 quality-control procedure, and the implemented Clause 8 compliance-check procedure.

    Standard reference:
        Clauses 6, 7 and 8 of BS EN 15316-4-3:2017; main-body Tables 6-29.

    Parameters:
        root_dir: Package root directory. Source: caller. Unit: path/no physical unit.

    Returns:
        dict containing per-method traceability checks, unresolved mappings, external runtime evidence, and package_local_pass.

    Assumptions:
        Inventory CSV and method_cross_clause_map.json files are the authoritative package traceability registers for this release.

    Sign convention:
        Not applicable; this audit performs no physical energy calculation.

    Unit convention:
        Not applicable to the audit itself; mapped calculation functions and tables retain their own declared units.

    Applicability:
        Package-internal traceability closure for Methods 1-6 in v0.8_companion_TR_validation_and_external_reference_resolution.

    Limitations:
        A local PASS means that package artifacts are traceably connected. It does not satisfy external test-report, companion-TR conflict adjudication/spreadsheet, national-choice, storage-module, upstream solar-module, product-data, or qualitative manual-review requirements.

    Raises:
        FileNotFoundError: If required inventory/map files are absent. ValueError: If the map contains unsupported method identifiers or duplicate/missing inventory identifiers.

    Examples:
        >>> run_cross_clause_traceability_audit('.')['package_local_pass']
        True

    Tests:
        Per-method mapping, missing-artifact detection through register consistency, external-evidence retention, and all-method closure are registered in tests/test_compliance_and_cross_clause_audit_v07.py.

    Implementation notes:
        External/runtime evidence is reported but does not make a local software mapping fail. The audit separately verifies that the Clause 7 and Clause 8 procedure rows are classified as implemented.
    """
    root = Path(root_dir).resolve()
    with (root / "audit_inventory/equation_inventory.csv").open(encoding="utf-8", newline="") as handle:
        equations = list(csv.DictReader(handle))
    with (root / "audit_inventory/table_inventory.csv").open(encoding="utf-8", newline="") as handle:
        tables = list(csv.DictReader(handle))
    with (root / "audit_inventory/implementation_map.csv").open(encoding="utf-8", newline="") as handle:
        implementation = list(csv.DictReader(handle))
    mapping = json.loads((root / "data/method_cross_clause_map.json").read_text(encoding="utf-8"))

    eq_by_id = {row["audit_id"]: row for row in equations}
    table_by_id = {row["audit_id"]: row for row in tables}
    map_by_id = {row["audit_id"]: row for row in implementation}
    if len(eq_by_id) != len(equations) or len(table_by_id) != len(tables) or len(map_by_id) != len(implementation):
        raise ValueError("duplicate audit_id detected in package registers")

    qrow = map_by_id.get("EN15316-4-3-PROC-QUALITY-CONTROL")
    crow = map_by_id.get("EN15316-4-3-PROC-COMPLIANCE")
    method_results = {}
    unresolved = []
    for method_id, item in mapping.get("methods", {}).items():
        if method_id not in {"1", "2", "3", "4", "5", "6"}:
            raise ValueError(f"unsupported method identifier in cross-clause map: {method_id}")
        input_checks = []
        output_checks = []
        equation_checks = []
        for audit_id in item.get("input_table_ids", []):
            row = table_by_id.get(audit_id)
            ok = row is not None and row.get("implementation_status") in {"implemented", "implemented_as_data", "implemented_as_validation_reference"}
            input_checks.append({"audit_id": audit_id, "pass": ok})
            if not ok:
                unresolved.append(f"method {method_id} input table {audit_id}")
        for audit_id in item.get("output_table_ids", []):
            row = table_by_id.get(audit_id)
            ok = row is not None and row.get("implementation_status") in {"implemented", "implemented_as_data", "implemented_as_validation_reference"}
            output_checks.append({"audit_id": audit_id, "pass": ok})
            if not ok:
                unresolved.append(f"method {method_id} output table {audit_id}")
        for audit_id in item.get("equation_audit_ids", []):
            row = eq_by_id.get(audit_id)
            ok = row is not None and row.get("implementation_status") == "implemented" and bool(row.get("planned_module")) and bool(row.get("planned_function"))
            equation_checks.append({"audit_id": audit_id, "pass": ok})
            if not ok:
                unresolved.append(f"method {method_id} equation {audit_id}")
        qc_ok = qrow is not None and qrow.get("status") == "implemented"
        compliance_ok = crow is not None and crow.get("status") == "implemented"
        if not qc_ok:
            unresolved.append(f"method {method_id} Clause 7 procedure")
        if not compliance_ok:
            unresolved.append(f"method {method_id} Clause 8 procedure")
        local_pass = all(x["pass"] for x in input_checks + output_checks + equation_checks) and qc_ok and compliance_ok
        method_results[method_id] = {
            "name": item["name"],
            "calculation_clause": item["calculation_clause"],
            "input_tables": input_checks,
            "equations": equation_checks,
            "output_tables": output_checks,
            "quality_control_clause": item["quality_control_clause"],
            "quality_control_procedure_implemented": qc_ok,
            "compliance_clause": item["compliance_clause"],
            "compliance_procedure_implemented": compliance_ok,
            "runtime_external_evidence": item.get("runtime_external_evidence", []),
            "package_local_pass": local_pass,
        }
    return {
        "standard": mapping.get("standard"),
        "package_version": mapping.get("package_version"),
        "methods": method_results,
        "unresolved_local_mappings": unresolved,
        "package_local_pass": not unresolved and len(method_results) == 6 and all(x["package_local_pass"] for x in method_results.values()),
        "legal_compliance_or_certification_claimed": False,
    }
