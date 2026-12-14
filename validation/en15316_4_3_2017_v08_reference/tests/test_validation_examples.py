from __future__ import annotations
import json
from pathlib import Path
from standard_core.final_audit import run_final_audit
ROOT=Path(__file__).resolve().parents[1]

def test_v08_validation_report_uses_companion_tr_without_invented_tolerance():
    from standard_core.companion_tr_validation import run_companion_tr_validation
    report=run_companion_tr_validation(ROOT)
    assert report['status']=='COMPANION_TR_REFERENCE_REPLAYED_SOURCE_CONFLICTS_NO_NORMATIVE_TOLERANCE'
    assert len(report['cases'])==3
    assert all(case['tolerance'] is None and case['pass_fail']=='NOT_ASSESSED_NO_SOURCE_TOLERANCE' for case in report['cases'])

def test_final_audit_reports_selected_equations_and_explicit_blockers():
    result=run_final_audit(ROOT)
    assert result['audit_gate_status']=='INCOMPLETE_PHASE_EXPECTED'
    assert result['equations']['implemented']==result['equations']['total_registered']; assert result['equations']['unresolved']==0
    assert result['source_extraction_closure'] is False
    assert 'EN15316-4-3-SRC-TBL-B02-CELL' in result['source_extraction_gaps']
    assert 'EN15316-4-3-SRC-EQ-038' not in result['source_extraction_gaps']

def test_final_audit_gates_pass_and_never_claim_full_compliance():
    result=run_final_audit(ROOT); assert all(result['gates'].values()); assert 'Fully compliant with the standard' not in json.dumps(result)

def test_required_validation_and_audit_report_files_exist():
    for name in ('validation_report.json','validation_report.md','final_audit_report.json','final_audit_report.md'):
        assert (ROOT/'reports'/name).is_file()
