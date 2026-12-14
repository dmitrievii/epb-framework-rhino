"""Final whole-package audit helpers for the ISO 13790 package.

The audit does not reproduce ISO 13790 equation/table text. It checks the local
inventory rows and classifies every non-header row as implemented, explicitly
no-code/documentation, or unresolved.
"""
from __future__ import annotations

from dataclasses import dataclass, asdict
import json
from pathlib import Path
from typing import Iterable, Any

from .equations import IMPLEMENTED_EQUATION_IDS

# Table implementation sets are held by module-level registries.
from .transmission import IMPLEMENTED_CLAUSE_8_TABLE_IDS
from .ventilation import IMPLEMENTED_CLAUSE_9_TABLE_IDS
from .internal_gains import IMPLEMENTED_CLAUSE_10_TABLE_IDS
from .solar_gains import IMPLEMENTED_CLAUSE_11_TABLE_IDS
from .dynamic_parameters import IMPLEMENTED_CLAUSE_12_TABLE_IDS
from .indoor_conditions import IMPLEMENTED_CLAUSE_13_TABLE_IDS
from .energy_use import IMPLEMENTED_CLAUSE_14_TABLE_IDS
from .energy_need import IMPLEMENTED_CLAUSE_7_TABLE_IDS
from .boundaries_zones import IMPLEMENTED_CLAUSE_6_TABLE_IDS
from .annex_b import IMPLEMENTED_ANNEX_B_TABLE_IDS
from .annex_d import IMPLEMENTED_ANNEX_D_TABLE_IDS
from .annex_e import IMPLEMENTED_ANNEX_E_TABLE_IDS
from .annex_f import IMPLEMENTED_ANNEX_F_TABLE_IDS
from .annex_g import IMPLEMENTED_ANNEX_G_TABLE_IDS
from .annex_i import IMPLEMENTED_ANNEX_I_TABLE_IDS
from .annex_a import IMPLEMENTED_ANNEX_A_TABLE_IDS
from .reporting import IMPLEMENTED_CLAUSE_15_TABLE_IDS
from .annex_h import IMPLEMENTED_ANNEX_H_TABLE_IDS
from .annex_k import IMPLEMENTED_ANNEX_K_TABLE_IDS

from .annex_j import (
    TABLE_J1_AREAS_M2,
    TABLE_J2_CLIMATE,
    TABLE_J3_SIMPLE_HOURLY_RESULTS_KWH,
    TABLE_J4_MONTHLY_HEATING,
    TABLE_J5_MONTHLY_COOLING,
)

PACKAGE_ROOT = Path(__file__).resolve().parents[1]
DATA_DIR = PACKAGE_ROOT / "data"


HEADER_MARKERS = {"Audit ID", "Equation ref", "Table ref"}


@dataclass(frozen=True)
class AuditClassification:
    audit_id: str
    item_type: str
    reference: str
    clause_or_annex: str
    normative_status: str
    code_module: str
    classification: str
    implementation_status: str
    reason: str


def _load_registry(name: str) -> list[dict[str, Any]]:
    rows = json.loads((DATA_DIR / name).read_text(encoding="utf-8"))
    normalized: list[dict[str, Any]] = []
    if not rows:
        return normalized
    if isinstance(rows[0], list):
        headers = rows[0]
        for r in rows[1:]:
            normalized.append(dict(zip(headers, r)))
    else:
        normalized = [dict(r) for r in rows]
    return [r for r in normalized if str(r.get("Audit ID", "")).strip() not in HEADER_MARKERS]


def _alias_table_id(table_id: str) -> set[str]:
    """Return alternative names used in the package for historical table IDs."""
    aliases = {table_id}
    if table_id.startswith("TBL_"):
        suffix = table_id.removeprefix("TBL_")
        aliases.add("TABLE_" + suffix)
    if table_id.startswith("TABLE_"):
        suffix = table_id.removeprefix("TABLE_")
        aliases.add("TBL_" + suffix)
    return aliases


def implemented_table_ids() -> set[str]:
    ids: set[str] = set()
    for s in [
        IMPLEMENTED_CLAUSE_6_TABLE_IDS,
        IMPLEMENTED_CLAUSE_7_TABLE_IDS,
        IMPLEMENTED_CLAUSE_8_TABLE_IDS,
        IMPLEMENTED_CLAUSE_9_TABLE_IDS,
        IMPLEMENTED_CLAUSE_10_TABLE_IDS,
        IMPLEMENTED_CLAUSE_11_TABLE_IDS,
        IMPLEMENTED_CLAUSE_12_TABLE_IDS,
        IMPLEMENTED_CLAUSE_13_TABLE_IDS,
        IMPLEMENTED_CLAUSE_14_TABLE_IDS,
        IMPLEMENTED_CLAUSE_15_TABLE_IDS,
        IMPLEMENTED_ANNEX_A_TABLE_IDS,
        IMPLEMENTED_ANNEX_B_TABLE_IDS,
        IMPLEMENTED_ANNEX_D_TABLE_IDS,
        IMPLEMENTED_ANNEX_E_TABLE_IDS,
        IMPLEMENTED_ANNEX_F_TABLE_IDS,
        IMPLEMENTED_ANNEX_G_TABLE_IDS,
        IMPLEMENTED_ANNEX_H_TABLE_IDS,
        IMPLEMENTED_ANNEX_I_TABLE_IDS,
        IMPLEMENTED_ANNEX_K_TABLE_IDS,
    ]:
        ids.update(s)
    # Annex J worked-example tables are validation/reference data, not normative calculation tables.
    # They are nevertheless transcribed into iso13790.annex_j and used by validation.
    if TABLE_J1_AREAS_M2 and TABLE_J2_CLIMATE and TABLE_J3_SIMPLE_HOURLY_RESULTS_KWH:
        ids.update({"TBL_J_1", "TBL_J_2", "TBL_J_3"})
    if TABLE_J4_MONTHLY_HEATING and TABLE_J5_MONTHLY_COOLING:
        ids.update({"TBL_J_4", "TBL_J_5"})
    # Add aliases for historical TABLE_* names.
    with_aliases: set[str] = set(ids)
    for table_id in ids:
        with_aliases.update(_alias_table_id(table_id))
    return with_aliases


NO_CODE_TABLE_IDS: dict[str, str] = {
    "TBL_1": "Symbols and units table: treated as documentation/symbol dictionary, not executable equation logic.",
    "TBL_2": "Subscripts table: treated as documentation/naming convention, not executable equation logic.",
}


def classify_equation_rows() -> list[AuditClassification]:
    rows = _load_registry("equation_registry.json")
    result: list[AuditClassification] = []
    for row in rows:
        audit_id = str(row.get("Audit ID", "")).strip()
        implemented = audit_id in IMPLEMENTED_EQUATION_IDS
        result.append(
            AuditClassification(
                audit_id=audit_id,
                item_type="equation",
                reference=str(row.get("Equation ref", "")),
                clause_or_annex=str(row.get("Clause/Annex", "")),
                normative_status=str(row.get("Normative status", "")),
                code_module=str(row.get("Code module", "")),
                classification="implemented" if implemented else "unresolved",
                implementation_status="implemented" if implemented else "missing_or_header_artifact",
                reason="Equation row ID is present in IMPLEMENTED_EQUATION_IDS." if implemented else "No implementation ID match found.",
            )
        )
    return result


def classify_table_rows() -> list[AuditClassification]:
    rows = _load_registry("table_registry.json")
    ids = implemented_table_ids()
    result: list[AuditClassification] = []
    for row in rows:
        audit_id = str(row.get("Audit ID", "")).strip()
        implemented = any(alias in ids for alias in _alias_table_id(audit_id))
        no_code_reason = NO_CODE_TABLE_IDS.get(audit_id)
        if implemented:
            classification = "implemented"
            status = "implemented_as_python_data_or_validation_reference"
            reason = "Table row ID or alias is present in implemented table/data registries."
        elif no_code_reason:
            classification = "no_code_documentation"
            status = "explicitly_classified_no_code"
            reason = no_code_reason
        else:
            classification = "unresolved"
            status = "missing_table_classification"
            reason = "No implementation ID match and no no-code classification."
        result.append(
            AuditClassification(
                audit_id=audit_id,
                item_type="table",
                reference=str(row.get("Table ref", "")),
                clause_or_annex=str(row.get("Clause/Annex", "")),
                normative_status=str(row.get("Normative status", "")),
                code_module=str(row.get("Code module", "")),
                classification=classification,
                implementation_status=status,
                reason=reason,
            )
        )
    return result


def run_final_audit() -> dict[str, Any]:
    eq = classify_equation_rows()
    tbl = classify_table_rows()
    rows = eq + tbl
    unresolved = [r for r in rows if r.classification == "unresolved"]
    no_code = [r for r in rows if r.classification.startswith("no_code")]
    implemented = [r for r in rows if r.classification == "implemented"]
    return {
        "equations_total_non_header": len(eq),
        "equations_implemented": sum(1 for r in eq if r.classification == "implemented"),
        "equations_unresolved": sum(1 for r in eq if r.classification == "unresolved"),
        "tables_total_non_header": len(tbl),
        "tables_implemented": sum(1 for r in tbl if r.classification == "implemented"),
        "tables_no_code": sum(1 for r in tbl if r.classification.startswith("no_code")),
        "tables_unresolved": sum(1 for r in tbl if r.classification == "unresolved"),
        "total_rows": len(rows),
        "implemented_or_no_code_rows": len(implemented) + len(no_code),
        "unresolved_rows": len(unresolved),
        "pass": len(unresolved) == 0,
        "unresolved_items": [asdict(r) for r in unresolved],
        "classifications": [asdict(r) for r in rows],
    }


def write_final_audit_artifacts(report_dir: Path | None = None) -> dict[str, Any]:
    report_dir = report_dir or PACKAGE_ROOT / "reports"
    report_dir.mkdir(exist_ok=True)
    audit = run_final_audit()
    (report_dir / "final_audit_report.json").write_text(json.dumps(audit, indent=2, ensure_ascii=False), encoding="utf-8")

    # CSV classification matrix.
    import csv
    csv_path = report_dir / "final_audit_classification_matrix.csv"
    fields = [
        "audit_id", "item_type", "reference", "clause_or_annex", "normative_status",
        "code_module", "classification", "implementation_status", "reason"
    ]
    with csv_path.open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=fields)
        w.writeheader()
        for r in audit["classifications"]:
            w.writerow({k: r.get(k, "") for k in fields})

    md = []
    md.append("# ISO 13790 final whole-package audit\n\n")
    md.append("## Summary\n\n")
    md.append(f"- Equations, non-header rows: {audit['equations_total_non_header']}\n")
    md.append(f"- Equations implemented: {audit['equations_implemented']}\n")
    md.append(f"- Equation unresolved rows: {audit['equations_unresolved']}\n")
    md.append(f"- Tables, non-header rows: {audit['tables_total_non_header']}\n")
    md.append(f"- Tables implemented as Python data or validation references: {audit['tables_implemented']}\n")
    md.append(f"- Tables explicitly classified as no-code/documentation: {audit['tables_no_code']}\n")
    md.append(f"- Table unresolved rows: {audit['tables_unresolved']}\n")
    md.append(f"- Overall audit pass: {audit['pass']}\n\n")
    md.append("## Explicit no-code classifications\n\n")
    md.append("| Audit ID | Classification | Reason |\n|---|---|---|\n")
    for r in audit["classifications"]:
        if r["classification"].startswith("no_code"):
            md.append(f"| {r['audit_id']} | {r['classification']} | {r['reason']} |\n")
    md.append("\n## Unresolved rows\n\n")
    if audit["unresolved_rows"] == 0:
        md.append("None. Every non-header equation/table inventory row is implemented or explicitly classified as no-code/documentation.\n")
    else:
        md.append("| Audit ID | Type | Reference | Clause/Annex | Reason |\n|---|---|---|---|---|\n")
        for r in audit["unresolved_items"]:
            md.append(f"| {r['audit_id']} | {r['item_type']} | {r['reference']} | {r['clause_or_annex']} | {r['reason']} |\n")
    md.append("\n## EN 15265 integration readiness\n\n")
    md.append("This package contains a data contract and loader for the EN 15265 Test Case 6 hourly climate data needed to reproduce Annex J Table J.3 from raw hourly inputs. The actual EN 15265 hourly climate file is not bundled. Place it under `data/en15265/` using the documented CSV schema, then run `python main.py`.\n")
    (report_dir / "final_audit_report.md").write_text("".join(md), encoding="utf-8")
    return audit


if __name__ == "__main__":
    result = write_final_audit_artifacts()
    print(json.dumps({k: v for k, v in result.items() if k != "classifications"}, indent=2, ensure_ascii=False))
