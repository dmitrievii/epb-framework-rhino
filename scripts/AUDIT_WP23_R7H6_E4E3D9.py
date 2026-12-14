#!/usr/bin/env python3
"""Independent native regression audit and historical physical-summary comparison."""
import argparse, json, pathlib, math, zipfile, hashlib, sys, time
p=argparse.ArgumentParser();p.add_argument('--root',type=pathlib.Path,required=True);p.add_argument('--native',type=pathlib.Path,required=True);p.add_argument('--out',type=pathlib.Path,required=True);p.add_argument('--wait-seconds',type=int,default=0);p.add_argument('--prior',type=pathlib.Path);args=p.parse_args();sys.path.insert(0,str(args.root/'scripts'))
from AUDIT_R7H6_E2_SERVICE import verify
from AUDIT_R7H6_E2B_INTERACTIONS import audit as interaction
from AUDIT_R7H6_E3B_NATIONAL import check as national
ref={}
for n in ('E1','E2','E2B'):
 d=json.loads((args.root/'reports'/f'R7H6{n}_campaign_results.json').read_text());rows=[x['native'] for x in d] if n=='E2B' else d['cases'];ref.update({x['Case']:x for x in rows})
keys='Carrier InitCarrier Heating Cooling Pump Fans Lighting Dhw StorageInventory RequestShortfallKwh DeliveryAboveRequestKwh SimultaneousHeatingCoolingHours RequestedDhwLitres DeliveredDhwLitres CoilHeatingKwh CoilCoolingKwh CondensateKg HumidifierWaterKg'.split()
prior={x['case']:x for x in json.loads(args.prior.read_text())} if args.prior else {}
output=[]
for c,r in ref.items():
 s=args.native/(c+'.json');z=args.native/(c+'.physical.zip');e=args.native/(c+'.exit');row={'case':c,'referenceStatus':r['Status']}
 deadline=time.monotonic()+args.wait_seconds
 while not e.exists() and time.monotonic()<deadline:time.sleep(2)
 if not (e.exists() and s.exists() and z.exists()):
  row['status']='FAILED_EXECUTION' if e.exists() else 'NOT_COMPLETED';row['exit']=e.read_text().strip() if e.exists() else None;output.append(row);continue
 try:
  d=json.loads(s.read_text());assert e.read_text().strip()=='0' and d['Status']=='PASS' and d['AcceptedHours']==9504 and d['InitializationHours']==744 and d['ReportingHours']==8760
  cached=prior.get(c)
  if cached and cached.get('status')=='PASS' and cached.get('summary')==d and cached['physical']['sha256']==hashlib.file_digest(z.open('rb'),'sha256').hexdigest():
   row=cached.copy();row['reusedByteVerifiedAudit']=True;output.append(row);print(c,'PASS (verified existing audit)',flush=True);continue
  row['physical']=interaction(z) if c.startswith('e2b-') else verify(z)
  row['national']=national(z)
  diffs={k:{'historic':r[k],'candidate':d[k],'absDifference':abs(r[k]-d[k])} for k in keys if k in r and k in d}
  row['summaryDifferences']=diffs;row['historicalScalarParity']=all(math.isclose(x['historic'],x['candidate'],abs_tol=1e-7,rel_tol=1e-9) for x in diffs.values())
  row['historicSeconds']=r.get('Seconds');row['candidateSeconds']=d['Seconds'];row['candidatePeakBytes']=d['PeakWorkingSetBytes'];row['summary']=d;row['status']='PASS' if row['historicalScalarParity'] else 'HISTORICAL_DIFFERENCE';
 except Exception as ex:row.update(status='FAIL',error=repr(ex))
 output.append(row);print(c,row['status'],row.get('error',''),flush=True)
args.out.write_text(json.dumps(output,indent=2,allow_nan=False)+'\n');print('audit statuses:',{k:sum(x['status']==k for x in output) for k in set(x['status'] for x in output)},flush=True)
raise SystemExit(0 if all(x['status']=='PASS' for x in output) else 1)
