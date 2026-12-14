#!/usr/bin/env python3
"""Stage5F.1: source-provenance gate audit. Never turns blocked cases into PASS.

Consumes *real*, fresh H5050 validator outputs. Expected state is verified as a
regression assertion, not used to manufacture acceptance or alter energies.
"""
import argparse
import csv
import hashlib
import json
from pathlib import Path

EXPECTED_BLOCKERS={"24":"AUD-H5056-001;AUD-H5056-003", "41":"EAW-H5057-XSTD-015", "42":"EAW-H5056-AIR-024", "43":"AUD-H5056-010"}
EXPECTED_INCOMPLETE_43={"RealReferenceClimate", "AllowableReferenceClimate", "RealSiteClimate", "AllowableSiteClimate"}

def run(gate_dir: Path, baseline_dir: Path, destination: Path):
    c=json.loads((gate_dir/'h5050-phase3.26-scenario-closure.json').read_text())
    report=json.loads((gate_dir/'h5050-phase3.26-integrated-results.json').read_text())
    baseline_manifest=None
    if baseline_dir.is_file():
        baseline_manifest=json.loads(baseline_dir.read_text())
        assert baseline_manifest['schema']=='STAGE5F1_INDEPENDENT_BASELINE_SHA256-v1'
        assert baseline_manifest['formal_gate']=='FAIL'
        old={'Passed':False}
    else:
        old=json.loads((baseline_dir/'h5050-phase3.26-integrated-results.json').read_text())
    cases={x['Combination']:x for x in report['Cases']}
    incomplete={x['Combination'] for x in cases.values() if x['ImplementationResidualOpen']}
    assert set(EXPECTED_BLOCKERS)==incomplete, f'Changed root blockers: {sorted(incomplete)}'
    assert report['Summary']['IdentityFailed']==0
    assert report['Summary']['IdentityPassed']==1640
    assert not report['Passed']
    assert not old['Passed']
    pairs=[('h5050-phase3.26-branch-comparison.csv','monthly carrier and normalized outputs'),('h5050-phase3.26-residual-classification.csv','residual classifications')]
    parity=[]
    for name,desc in pairs:
        cur=(gate_dir/name).read_bytes()
        actual=hashlib.sha256(cur).hexdigest()
        expected=(baseline_manifest['sha256'][name] if baseline_manifest else hashlib.sha256((baseline_dir/name).read_bytes()).hexdigest())
        assert actual==expected, f'Numerical regression in {name}'
        parity.append({'artifact':name,'description':desc,'baseline_sha256':expected,'new_sha256':actual,'identical':True})
    by_com={x:[] for x in EXPECTED_BLOCKERS}
    for row in c:
        if row['Combination'] in by_com: by_com[row['Combination']].append(row)
    assert len(by_com['43'])==6
    failed={x['Scenario'] for x in by_com['43'] if not x['IsComplete']}
    assert failed==EXPECTED_INCOMPLETE_43, f'Changed 43 subset {failed}'
    for row in by_com['43']:
        if row['Scenario'] in EXPECTED_INCOMPLETE_43:
            assert 'EQ61_64' in row['CompletenessNote']
            assert 'AUD-H5056-010' in row['CompletenessNote']
            assert 'BASELINE_H5056_SOURCE_OPEN' in row['CompletenessNote']
            assert 'RERUN_H5056_SOURCE_OPEN' in row['CompletenessNote']
    for key,marker in [('24','PH53-BLOCKED'),('41','XSTD-015'),('42','AIR-024')]:
        assert len(by_com[key])==1 and by_com[key][0]['Scenario']=='UPSTREAM_BLOCKED'
        assert marker in by_com[key][0]['CompletenessNote']
    issues=[
      {'combination':'24','status':'BLOCKED','primary':'H5056-1 Annex C vs H5056-2 two-pipe semantics and pump energy heat boundary','source':EXPECTED_BLOCKERS['24'],'decision':'Require source-authored physical shared-network length, temperatures, operating periods and mutually exclusive pump heat owners; do not select Part2 equation by output residual.','scope':'H5056 Annex C; §6.3 Eq(22)-(24); pump boundary'},
      {'combination':'41','status':'BLOCKED','primary':'H5057 fan/RLT operating quantities downstream ineligible for H5056','source':EXPECTED_BLOCKERS['41'],'decision':'Require actual ventilation topology, heating-period and conditioning evidence; do not assume fan runtime or air-flow coefficients.','scope':'H5057→H5056'},
      {'combination':'42','status':'BLOCKED','primary':'Positive air heating QH,RLT or Qcorr,h without source-closed §11 topology','source':EXPECTED_BLOCKERS['42'],'decision':'Require classification as central outdoor-air indirect/direct/combined or mixed/recirculation with actual heating equipment and coil recovery.','scope':'H5056 §11 / H5057'},
      {'combination':'43','status':'BLOCKED','primary':'Annex B absorption feedback inherits two H5056 passes open on shoulder-month source conflict','source':EXPECTED_BLOCKERS['43'],'decision':'Resolve H5056 partial-month period physically; provide independent degree-hour or actual operating-period evidence and preserve thermal input carrier identity.','scope':'H5056-1 Annex B, H5056-010; H5058 Eq(61)-(64)'}]
    dest={'schema':'EPB-STAGE5F1-SOURCE-BLOCKERS-v1','formal_gate':'FAIL','observed_counts':{'combinations':f"{report['Summary']['ExecutedCombinations']}/13",'scenarios':f"{report['Summary']['ExecutedScenarios']}/78",'identities':f"{report['Summary']['IdentityPassed']}/2132",'source_open_cases':sorted(incomplete)},'issues':issues,'unchanged_numerical_outputs':parity,'scenario43':by_com['43'],'explicit_boundary':'No normative source gap was promoted to PASS; no target-based coefficients or hidden operating parameters were introduced.'}
    destination.mkdir(parents=True,exist_ok=True)
    (destination/'STAGE5F1_SOURCE_RESOLUTION_AUDIT.json').write_text(json.dumps(dest,indent=2,ensure_ascii=False)+'\n')
    md=['# Stage 5F.1 — Source Blocker Resolution / Independent Evidence','', '**Formal gate: FAIL — no source-gap promotion.**','',f"Observed: {dest['observed_counts']['combinations']} combinations; {dest['observed_counts']['scenarios']} scenarios; {dest['observed_counts']['identities']} energy identities.",'','## Four unresolved source boundaries','','| Combination | Origin | Precise required evidence |','|---|---|---|']
    for q in issues: md.append(f"| {q['combination']} | {q['source']} | {q['decision']} |")
    md+=['','## Numerical preservation','', 'Real-vs-site calculated H5050 carrier and residual CSVs are **byte-identical** to Stage5F. Full Stage5F.1 validation adds no new kWh.', '', 'Combination 43: 4/6 scenarios remain open specifically because baseline **and** rerun H5056 source-status are open (`AUD-H5056-010`); both ReferenceVentilation scenarios are complete.', '', 'The formal integrated gate must stay FAIL until upstream source inputs/method are independently established.']
    (destination/'STAGE5F1_SOURCE_RESOLUTION_AUDIT.md').write_text('\n'.join(md)+'\n')
    print('STAGE5F1_SOURCE_AUDIT: PASS (root causes reproduced, numerical outputs invariant, formal gate remains FAIL)')
    return dest

if __name__=='__main__':
    ap=argparse.ArgumentParser();ap.add_argument('gate_dir',type=Path);ap.add_argument('baseline_dir',type=Path);ap.add_argument('destination',type=Path);a=ap.parse_args();run(a.gate_dir,a.baseline_dir,a.destination)
