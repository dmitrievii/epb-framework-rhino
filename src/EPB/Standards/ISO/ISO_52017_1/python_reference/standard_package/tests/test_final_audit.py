import json
from pathlib import Path

from standard_core.final_audit import run_final_audit, write_final_audit_reports

ROOT = Path(__file__).resolve().parents[1]


def test_final_audit_summary_counts():
    summary = run_final_audit(ROOT)
    assert summary.total_equations == 34
    assert summary.implemented_equations == 34
    assert summary.unresolved_equations == 0
    assert summary.total_tables >= 5
    assert summary.docstrings_failed == 0


def test_write_final_audit_reports(tmp_path):
    summary = run_final_audit(ROOT)
    paths = write_final_audit_reports(summary, ROOT)
    assert Path(paths['markdown']).exists()
    assert Path(paths['json']).exists()
    data = json.loads(Path(paths['json']).read_text(encoding='utf-8'))
    assert data['total_equations'] == 34
    assert data['implemented_equations'] == 34
