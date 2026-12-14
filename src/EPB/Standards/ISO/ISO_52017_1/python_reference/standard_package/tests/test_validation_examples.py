import json
from pathlib import Path

from standard_core.final_audit import write_validation_placeholder_report

ROOT = Path(__file__).resolve().parents[1]


def test_validation_report_classifies_external_reference():
    paths = write_validation_placeholder_report(ROOT)
    data = json.loads(Path(paths['json']).read_text(encoding='utf-8'))
    case = data['validation_cases'][0]
    assert case['pass_fail'] == 'external_reference_required'
    assert case['validation_case_id'] == 'VAL-52017-001'
