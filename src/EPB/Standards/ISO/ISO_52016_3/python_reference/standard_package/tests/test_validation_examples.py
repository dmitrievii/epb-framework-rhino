from pathlib import Path
import json

from standard_core.final_audit import run_final_audit, write_final_audit_reports

ROOT = Path(__file__).resolve().parents[1]


def test_final_audit_reports_unresolved_rows():
    summary = run_final_audit(ROOT)
    assert isinstance(summary.unresolved_equations, list)
    assert len(summary.unresolved_equations) == 0
    assert isinstance(summary.unresolved_tables, list)
    assert summary.validation_status["validation_cases_total"] == 0


def test_final_audit_report_can_be_written():
    summary = write_final_audit_reports(ROOT)
    path = ROOT / "reports" / "final_audit_report.json"
    assert path.exists()
    data = json.loads(path.read_text(encoding="utf-8"))
    assert data["package_version"] == summary.package_version
