from __future__ import annotations
from standard_core.final_audit import run_final_audit

def main() -> None:
    result=run_final_audit('.')
    print('BS EN 15316-4-3:2017 — v0.8_companion_TR_validation_and_external_reference_resolution')
    print(f"Registered equations: {result['equations']['total_registered']}")
    print(f"Implemented equations: {result['equations']['implemented']}")
    print(f"Unresolved equations: {result['equations']['unresolved']}")
    print(f"Registered tables: {result['tables']['total_registered']}")
    print(f"Implemented/reference tables: {result['tables']['implemented_or_reference']}")
    print(f"Unresolved tables: {result['tables']['unresolved']}")
    print(f"Source extraction closed: {result['source_extraction_closure']}")
    print(f"Audit gate: {result['audit_gate_status']}")
    print(f"Validation status: {result['validation']['status']}")
    print('Reports written to reports/validation_report.* and reports/final_audit_report.*')

if __name__=='__main__': main()
