from __future__ import annotations

from pathlib import Path
import json

from standard_core.final_audit import write_final_audit_reports


def write_validation_report(root: Path) -> None:
    reports = root / "reports"
    reports.mkdir(exist_ok=True)
    data = {
        "package_version": "v1.0_final_audit_validated",
        "validation_cases": [],
        "summary": {
            "validation_cases_total": 0,
            "validation_cases_passed": 0,
            "validation_cases_failed": 0,
            "status": "no_worked_validation_examples_available_in_v1_0"
        },
        "comments": [
            "Core equations, implemented table lookups, Annex C data, reference-control state logic, HC/OCC mode derivation helpers, the time-history engine, Table 34 ventilated-cavity rules, Clause 6.10 performance indicators, Table 18 state-dimension metadata, DAY/RAD/GLARE/DAYL mode derivation helpers, Clause 6.2 aggregation support, Clause 6.4.2 model classification, Clause 6.4.3.3 ventilated-cavity state setup, and Clause 6.5.2 detailed-model convergence checking are covered by unit tests in v1.0.",
            "ISO 52016-3 states that worked examples are provided in ISO/TR 52016-4; this source is not included in v1.0.",
            "No validation input values or tolerances were invented."
        ]
    }
    (reports / "validation_report.json").write_text(json.dumps(data, indent=2), encoding="utf-8")
    report_md = (
        "# Validation report - ISO 52016-3 v1.0 final audit validated\n\n"
        "No runnable worked validation examples are implemented in v1.0. "
        "Formula arithmetic, control lookup data, Annex C logic, Table 34 rules, Clause 6.10 performance indicators, Table 18 state-dimension metadata, DAY/RAD/GLARE/DAYL mode derivation helpers, Clause 6.2 aggregation support, Clause 6.4.2 model classification, Clause 6.4.3.3 state setup, and Clause 6.5.2 convergence checking are covered by unit tests, while worked examples remain classified as "
        "external-reference required until ISO/TR 52016-4 validation data are available.\n"
    )
    (reports / "validation_report.md").write_text(report_md, encoding="utf-8")


def main() -> None:
    root = Path(__file__).resolve().parent
    summary = write_final_audit_reports(root)
    write_validation_report(root)
    print("ISO 52016-3 audit package")
    print(f"Package version: {summary.package_version}")
    print(f"Equation/procedure rows unresolved: {len(summary.unresolved_equations)}")
    print(f"Table rows unresolved: {len(summary.unresolved_tables)}")
    print("Reports written to reports/final_audit_report.* and reports/validation_report.*")


if __name__ == "__main__":
    main()
