#!/usr/bin/env python3
"""Independent comparison of exported HEB values with immutable Part-2 evidence."""
import csv, hashlib, json, math, pathlib, sys, statistics
root=pathlib.Path(__file__).resolve().parents[1]
p=root/'validation/AT2025_IMMUTABLE_ORACLE/H5056_2_2025/oracle.json'
sha=hashlib.sha256(p.read_bytes()).hexdigest()
assert sha=='6ea485e4dede71c2837d19d5d24edbe3c5df1f4699901940a2eb2941a043ccee'
o=json.loads(p.read_text()); cases={}
for t in o['resultTables']:
 for v in t['vectors']:
  key=(t['tableNumber'],v['fall'],v['semanticCase'])
  assert key not in cases
  cases[key]=(t['grossFloorAreaM2'],v['annualSpecificHEBKWhM2a'],v['monthlyHEBKWh'])
assert len(cases)==113
out=pathlib.Path(sys.argv[1]); r=json.loads((out/'H5056_2_FINAL_RECERTIFICATION_113.json').read_text()); rows=list(csv.DictReader((out/'H5056_2_MONTHLY_1356.csv').open()))
assert len(rows)==1356 and len({(x['id'],x['month']) for x in rows})==1356
assert len(r['cases'])==113 and len({x['id'] for x in r['cases']})==113
by_id={x['id']:x for x in r['cases']}; actual={}; cell_pass=0
for x in rows:
 key=(int(x['table']),int(x['fall']),x['semantic_case']); bgf,target,months=cases[key]; i=int(x['month'])-1
 expected=float(x['expected_heb_kwh']); assert expected==months[i]
 assert by_id[x['id']]['officialAnnualSpecificKWhM2a']==target
 if x['actual_heb_kwh']:
  val=float(x['actual_heb_kwh']); delta=val-expected; assert math.isfinite(val) and math.isclose(delta,float(x['delta_kwh']),abs_tol=1e-10)
  passed=abs(delta)<=0.011; assert passed==(x['numeric_pass']=='True'); cell_pass+=passed
  actual.setdefault(x['id'],[]).append((i,val,delta,bgf))
 else: assert x['delta_kwh']=='' and x['numeric_pass']==''
for id, cells in actual.items():
 assert len(cells)==12
 row=by_id[id]; bgf=cells[0][3]; annual=sum(c[1] for c in cells)/bgf; max_delta=max(abs(c[2]) for c in cells)
 assert math.isclose(annual,row['actualAnnualSpecificKWhM2a'],abs_tol=1e-8)
 assert math.isclose(max_delta,row['monthlyMaxDeltaKWh'],abs_tol=1e-10)
 assert row['monthlyPass']==(max_delta<=0.011)
for id,row in by_id.items():
 if id not in actual: assert row['actualAnnualSpecificKWhM2a'] is None and row['monthlyPass'] is None
executed=[by_id[id] for id in actual]; assert len(executed)==r['executedProductionVectors']
assert sum(c['classification']=='SOURCE_EXACT_PASS' for c in r['cases'])==r['sourceExactPassCount']
print(json.dumps({'status':'PASS_INDEPENDENT_EXPORT_RECONCILIATION_ONLY','oracleSha256':sha,'vectors':len(cases),'monthlyCells':len(rows),'executedVectors':len(executed),'evaluatedCells':12*len(executed),'numericCellsWithinTolerance':cell_pass,'monthlyVectorsWithinTolerance':sum(c['monthlyPass'] for c in executed),'annualNumericWithinTolerance':sum(abs(c['annualDeltaKWhM2a'])<=0.00501 for c in executed),'strictSourceAndNumericalPass':r['sourceExactPassCount'],'annualMAE':statistics.mean(abs(c['annualDeltaKWhM2a']) for c in executed),'monthlyToleranceKWh':0.011,'annualToleranceKWhM2a':0.00501},indent=2))
