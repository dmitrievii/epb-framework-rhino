#!/usr/bin/env python3
from pathlib import Path
import csv, json, re, sys, os
root=Path(sys.argv[1] if len(sys.argv)>1 else Path(__file__).resolve().parents[1])
art=root/'artifacts/phase3.34-final-cross-standard-certification'
expected_suffix=os.environ.get('EXPECTED_FINAL_CERT_VERSION_SUFFIX','alpha.70-final-cross-standard-certification')
assert expected_suffix in (root/'Directory.Build.props').read_text(), expected_suffix
c=json.loads((art/'FORMAL_FINAL_CROSS_STANDARD_CERTIFICATION.json').read_text())
assert c['status']=='CERTIFIED_WITH_DECLARED_NORMATIVE_EXCEPTIONS'
assert c['productionTargetLookupHits']==0
rows=list(csv.DictReader((art/'platform-independent-build-68.csv').open(encoding='utf-8-sig')))
assert len(rows)==68 and all(r['status']=='PASS' and r['warnings']=='0' and r['errors']=='0' for r in rows)
issues=list(csv.DictReader((art/'AT2025_NORMATIVE_ISSUE_MATRIX.csv').open(encoding='utf-8-sig')))
assert len(issues)==15
for f in ['AT2025_FINAL_CROSS_STANDARD_CERTIFICATION_REPORT.md','TECHNISCHE_ANFRAGE_AT2025_NORMENPAKET.docx','TECHNISCHE_ANFRAGE_AT2025_NORMENPAKET.pdf','FINAL_CERTIFICATION_EVIDENCE_INDEX.md']:
    assert (art/f).exists() and (art/f).stat().st_size>0, f
census=json.loads((root/'artifacts/phase3.31-3.33-renewables-fuel-cell/full-census/h5050-phase3.33-execution-census.json').read_text())
s=census['summary']; assert census['passed'] and s['registered']==44 and s['executedComplete']==44 and s['completeScenarios']==264 and s['blocked']==0 and s['productionTargetLookupHits']==0 and s['openBlockers']==4
print('FINAL CROSS-STANDARD CERTIFICATION VERIFY PASS')
