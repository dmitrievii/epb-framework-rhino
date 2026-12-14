#!/usr/bin/env python3
"""Reconcile reference and held exports without relying on the C# exporter."""
import json,sys,zipfile,subprocess
from pathlib import Path
reference,held=map(Path,sys.argv[1:3])
report='reporting/at_national_contract.json'
projection='reporting/at_reference_projection.json'
with zipfile.ZipFile(reference) as good,zipfile.ZipFile(held) as bad:
    assert good.testzip() is None and bad.testzip() is None
    assert set(good.namelist())==set(bad.namelist())
    physical=sorted(set(good.namelist())-{report,projection})
    assert all(good.read(n)==bad.read(n) for n in physical)
    g,b=[json.loads(z.read(report)) for z in (good,bad)]
    assert g['acceptedEvidenceFingerprint']==b['acceptedEvidenceFingerprint']
    assert g['geometricFloorArea']==b['geometricFloorArea']
    assert b['conditionedArea'] is None and b['physicalSpecific'] is None
    assert b['status']=='REFERENCE_ONLY_NATIONAL_ADMISSION_HOLD' and b['compliance']=='Not evaluated'
    assert json.loads(bad.read(projection))['basis']=='NoConversion' and not b['normativeScenarios']
    assert any('Duplicate monthly carrier profile' in h for h in b['holds'])
    for k in ('physicalPurchasedKwh','humidificationExcludedKwh','eebScopeSubtotalKwh'):
        assert g['physicalTotals'][k]==b['physicalTotals'][k]
    for k in ('grossPrimaryKwh','grossNonRenewableKwh','grossRenewableKwh','grossCo2Kg'):
        assert b['physicalTotals'][k] is None
    assert all(s['acceptedInput'] is not None and s['inputFingerprint'] for s in g['normativeScenarios'])
    print(json.dumps({'status':'PASS','byte_identical_non_national_datasets':len(physical),'accepted_evidence_fingerprint':g['acceptedEvidenceFingerprint'],'physical_purchase_kwh':g['physicalTotals']['physicalPurchasedKwh'],'national_hold_preserved':True}))
subprocess.run([sys.executable,str(Path(__file__).with_name('AUDIT_R7H6_E3B_NATIONAL.py')),str(reference),*sys.argv[3:]],check=True)
