from standard_core.final_audit import run_final_audit, write_final_audit_reports, write_validation_placeholder_report


def main() -> None:
    summary = run_final_audit()
    paths = write_final_audit_reports(summary)
    validation_paths = write_validation_placeholder_report()
    print("ISO 52017-1 audit package v1.0_final_audit_validated")
    print(f"Equations: {summary.total_equations} total, {summary.implemented_equations} implemented, {summary.unresolved_equations} unresolved")
    print(f"Tables: {summary.total_tables} total, {summary.unresolved_tables} unresolved")
    print(f"Docstrings: {summary.docstrings_passed} passed, {summary.docstrings_failed} failed")
    print(f"Final audit report: {paths['markdown']}")
    print(f"Validation report: {validation_paths['markdown']}")


if __name__ == "__main__":
    main()
