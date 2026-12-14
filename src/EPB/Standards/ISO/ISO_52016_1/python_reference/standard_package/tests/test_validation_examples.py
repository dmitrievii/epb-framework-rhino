from __future__ import annotations

import json
from pathlib import Path

from standard_core.final_audit import run_final_audit, write_audit_reports


def test_final_audit_runs():
    root = Path(__file__).resolve().parents[1]
    report = run_final_audit(root)
    assert report["equations"]["total_equations"] >= 150
    assert report["tables"]["total_tables"] >= 80
    assert report["equations"]["unresolved_equations"] == 0
    assert report["tables"]["unresolved_tables"] == 0


def test_write_audit_reports_creates_json_and_md():
    root = Path(__file__).resolve().parents[1]
    write_audit_reports(root)
    assert (root / "reports" / "final_audit_report.json").exists()
    assert (root / "reports" / "final_audit_report.md").exists()
    data = json.loads((root / "reports" / "final_audit_report.json").read_text(encoding="utf-8"))
    assert data["package_version"] == "v0.96_monthly_preprocessor_orchestrator_and_contract_to_helper_binding"
