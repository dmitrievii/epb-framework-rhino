#!/usr/bin/env python3
"""H 5056-2 numerical-closure gate.

Expected values live only in validation/. This script never imports expected values into production
source. In packaging environments without .NET it performs corpus/source materialization checks and
reports runtime-blocked cases. On Windows, RUN_STAGE3_H5056_ALPHA6_NUMERICAL_CLOSURE.bat first
executes the compiled production test runner, which writes h5056-2-alpha6-production-results.json;
this script then performs the independent comparison/acceptance summary.
"""
from __future__ import annotations
import json, math, re, sys, shutil
from collections import Counter
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
CORPUS=ROOT/'validation/H5056_2_2025/full/h5056-2-numerical-closure-corpus.json'
RESULTS=ROOT/'validation/H5056_2_2025/full/h5056-2-alpha6-production-results.json'
ACCEPT=ROOT/'validation/H5056_2_2025/full/h5056-2-alpha6-acceptance.json'
REPORT=ROOT/'artifacts/h5056-alpha6-numerical-closure-report.txt'
SRC=ROOT/'src/IVANCALC.Eaw.Normative.At2025/H5056_1'

def load(p): return json.loads(p.read_text(encoding='utf-8'))
def finite12(v): return isinstance(v,list) and len(v)==12 and all(isinstance(x,(int,float)) and math.isfinite(x) for x in v)

def main():
    c=load(CORPUS)
    cases=c['cases']; tol=c['tolerances']
    errors=[]
    ids=[x['id'] for x in cases]
    if len(ids)!=len(set(ids)): errors.append('duplicate case IDs')
    for x in cases:
        if not finite12(x['expectedMonthlyHEBKWh']): errors.append(f"{x['id']}: expected vector is not 12 finite values")
        if x['grossFloorAreaM2']<=0: errors.append(f"{x['id']}: invalid BGF")
        # Published annual indicator is display-rounded; monthly displayed values need only be broadly consistent.
        annual_from_display=sum(x['expectedMonthlyHEBKWh'])/x['grossFloorAreaM2']
        if abs(annual_from_display-x['expectedAnnualSpecificHEBKWhM2a'])>0.03:
            errors.append(f"{x['id']}: displayed monthly sum inconsistent with annual specific target ({annual_from_display:.5f})")
    # Production source safety: no expected case IDs or monthly target literals may be embedded in src.
    source_text='\n'.join(p.read_text(encoding='utf-8',errors='ignore') for p in SRC.rglob('*.cs'))
    leaked=[]
    for x in cases:
        if x['id'] in source_text: leaked.append(x['id'])
    # Probe a few distinctive two-decimal monthly target strings; source equations/defaults should never contain them.
    probe=[]
    for x in cases:
        for v in x['expectedMonthlyHEBKWh'][:2]:
            s=f"{v:.2f}"
            if len(s)>=6: probe.append((x['id'],s))
    leaked_numbers=sorted({f"{i}:{v}" for i,v in probe if re.search(rf'(?<![0-9.]){re.escape(v)}(?![0-9.])',source_text)})
    if leaked: errors.append('validation case IDs leaked into production source: '+', '.join(leaked))
    if leaked_numbers: errors.append('distinct validation target literals leaked into production source: '+', '.join(leaked_numbers[:10]))

    result_map={}
    compiled_results_present=RESULTS.exists()
    if compiled_results_present:
        r=load(RESULTS)
        result_map={x['Id'] if 'Id' in x else x['id']:x for x in r.get('results',[])}

    statuses=[]
    ready=0; passed=0; failed=0; blocked=0
    for x in cases:
        upstream=x['upstreamStatus']
        if upstream.startswith('READY_'):
            ready+=1
            if not compiled_results_present:
                status='BLOCKED_RUNTIME'
                reason='Compiled .NET production-run result is absent in this packaging environment.'
            else:
                rr=result_map.get(x['id'])
                if not rr:
                    status='BLOCKED_RUNTIME'; reason='Compiled result row missing.'
                else:
                    actual=rr.get('ActualMonthlyHEBKWh',rr.get('actualMonthlyHEBKWh',[]))
                    if not finite12(actual):
                        status='BLOCKED_RUNTIME'; reason=rr.get('Error',rr.get('error')) or 'Compiled result does not contain a 12-month actual HEB vector.'
                    else:
                        max_month=max(abs(a-e) for a,e in zip(actual,x['expectedMonthlyHEBKWh']))
                        annual=sum(actual)/x['grossFloorAreaM2']
                        annual_delta=abs(annual-x['expectedAnnualSpecificHEBKWhM2a'])
                        if max_month <= tol['monthlyDisplayAbsoluteKWh'] and annual_delta <= tol['annualSpecificDisplayKWhPerM2a']:
                            status='PASS'; reason=f'independent compare: max monthly |Δ|={max_month:.6g} kWh; annual-specific |Δ|={annual_delta:.6g} kWh/(m²a)'
                        else:
                            status='FAIL_NORMATIVE_CALC'; reason=f'independent compare: max monthly |Δ|={max_month:.6g} kWh; annual-specific |Δ|={annual_delta:.6g} kWh/(m²a)'
            if status=='PASS': passed+=1
            elif status=='FAIL_NORMATIVE_CALC': failed+=1
            else: blocked+=1
        else:
            status=upstream
            reason={
                'BLOCKED_REFERENCE_SCENARIO':'Fall 2 requires the H 5050/OIB reference/maximum-allowable scenario chain; B 8110 case 2 is not a valid substitute.',
                'BLOCKED_INPUT_TRANSCRIPTION':'Exact final H 5056-1/H 5056-2 system input topology or result-vector identity is not yet independently transcribed.'
            }.get(upstream,'Upstream case is not materialized.')
            blocked+=1
        statuses.append({'id':x['id'],'status':status,'reason':reason})

    defaults=(SRC/'H5056NormativeDefaults.cs').read_text(encoding='utf-8')
    candidate_default_rows=len(re.findall(r'=> Base\(',defaults))
    source_closed_rows=len(re.findall(r'=> Base\([^\n]*,true,"H 5056-2',defaults))
    all_pass=(not errors and len(cases)>0 and passed==len(cases))
    acceptance={
        'schemaVersion':'1.0','release':'v0.6.0-alpha.6','regulatoryTarget':'OIB-Richtlinie 6:2025',
        'sourceStandard':'ÖNORM H 5056-1:2025-10','validationStandard':'ÖNORM H 5056-2:2025-10',
        'claimBoundary':'Numerical closure is granted only when every registered required validation case is independently executed through production code and passes monthly/annual comparison.',
        'corpus':{'fullHebCaseVectorsLoaded':len(cases),'readyForCompiledExecution':ready,'statusCounts':dict(Counter(s['status'] for s in statuses))},
        'productionSource':{'candidateDefaultRows':candidate_default_rows,'sourceClosedFullSystemDefaultRows':source_closed_rows,'validationTargetLookupUsed':bool(leaked or leaked_numbers)},
        'runtime':{'compiledProductionResultsPresent':compiled_results_present,'dotnetAvailableInPackagingEnvironment':shutil.which('dotnet') is not None,'rhino8RuntimeChecked':False},
        'closure':{'passedCases':passed,'failedNormativeCases':failed,'blockedCases':blocked,'IsFullNormativeCoverage':all_pass},
        'blockers':[
          'Exact final-2025 H 5056-1 system default/table transcription remains incomplete for the full-system presets; candidate fractional defaults are not accepted as normative source closure.',
          'The packaging environment has no .NET SDK, so the compiled production solver cannot be executed here.',
          'Fall 2 validation cases depend on H 5050/OIB reference/maximum-allowable scenario materialization and are not equivalent to B 8110 validation case 2.',
          'PV/fuel-cell validation inputs require direct final-PDF cross-check before executable acceptance.'
        ],
        'cases':statuses,'staticErrors':errors
    }
    ACCEPT.write_text(json.dumps(acceptance,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
    lines=[
      'H 5056-2 NUMERICAL CLOSURE — v0.6.0-alpha.6','='*68,
      f"Validation vectors loaded: {len(cases)}",f"Ready for compiled production execution: {ready}",
      f"Compiled production results present: {compiled_results_present}",f"PASS: {passed}",f"FAIL_NORMATIVE_CALC: {failed}",f"BLOCKED: {blocked}",
      f"Candidate full-system default rows: {candidate_default_rows}",f"Source-closed full-system default rows: {source_closed_rows}",
      f"Validation target lookup detected in production source: {bool(leaked or leaked_numbers)}",'',
      f"IsFullNormativeCoverage = {str(all_pass).lower()}",'', 'STATUS COUNTS']
    for k,v in sorted(Counter(s['status'] for s in statuses).items()): lines.append(f'  {k}: {v}')
    if errors:
      lines += ['', 'STATIC ERRORS'] + [f'  - {e}' for e in errors]
    lines += ['', 'BLOCKERS']+[f"  - {b}" for b in acceptance['blockers']]
    lines += ['', 'CASE STATUS']+[f"  {s['id']}: {s['status']} — {s['reason']}" for s in statuses]
    REPORT.write_text('\n'.join(lines)+'\n',encoding='utf-8')
    print('\n'.join(lines[:25]))
    return 1 if errors else 0

if __name__=='__main__': sys.exit(main())
