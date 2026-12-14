#!/usr/bin/env python3
"""Validate frozen E4E3 winter-grid estimates on matched seasonal receipts.
No new coefficients or guarantee of general admission. Extrapolation for a
larger building is illustrative only; actual resource selection uses caller budgets.
"""
import argparse,json,pathlib
p=argparse.ArgumentParser();p.add_argument('--prior',type=pathlib.Path,required=True);p.add_argument('--evidence',type=pathlib.Path,required=True);p.add_argument('--output',type=pathlib.Path,required=True);a=p.parse_args()
prior=json.loads(a.prior.read_text());c=prior['Coefficients'];M=2**20;G=2**30

def estimate(z,h):
 return dict(RamBytes=c['RamBytesPerZoneHour']*z*h,DiskBytes=c['DiskBytesPerZoneHour']*z*h,WorkingBytes=c['WorkingBaseBytes']+c['WorkingBytesPerZone']*z+c['IndexBytesPerZoneHour']*z*h)

def compare(r,d):
 assert r['Status']==d['Status']=='PASS' and r['Seasonal'] and d['Seasonal'] and r['Hours']==d['Hours'] and r['Zones']==d['Zones']
 assert all(r[k]==d[k] for k in r if k.endswith('Sha256'))
 for k in ('ReportingHours','InitializationHours','DryShoulder','AutumnBypass','Regimes'):
  if k in r:assert r[k]==d[k],k
 e=estimate(d['Zones'],d['Hours']);o=dict(RamBytes=max(0,r['ManagedAfterCollection']-d['ManagedAfterCollection']),DiskBytes=d['DiskBytes'],WorkingBytes=d['PeakWorkingSetBytes'])
 return dict(Zones=d['Zones'],Hours=d['Hours'],ReportingHours=d['ReportingHours'],InitializationHours=d['InitializationHours'],Estimated=e,Observed=o,Covered={k:e[k]>=o[k] for k in o},RamPeakObserved=r['PeakWorkingSetBytes'],RamPeakEstimate=e['WorkingBytes']+e['RamBytes'])
held=[]
for f in sorted(a.evidence.glob('*_ram.json')):
 if f.name=='shoulder_week_ram.json' and (a.evidence/'final_week_ram.json').exists() and (a.evidence/'final_week_disk.json').exists():continue
 d=f.with_name(f.name.replace('_ram.json','_disk.json'))
 if d.exists():
  pair=compare(json.loads(f.read_text()),json.loads(d.read_text()));pair['Fixture']=f.name.removesuffix('_ram.json');held.append(pair)
if not held:raise SystemExit('No completed matched seasonal pairs')
scenarios=[]
for z,h in [(48,9504),(96,9504),(192,9504)]:
 e=estimate(z,h)
 for ram,disk in [(4*G,16*G),(8*G,16*G),(2*G,16*G),(4*G,2*G),(1*G,16*G)]:
  rr=dr=512*M;R=max(0,ram-rr);D=max(0,disk-dr)
  expect='Hold' if e['WorkingBytes']>R else 'CompactRam' if e['RamBytes']<=R-e['WorkingBytes'] else 'BinaryDisk' if e['DiskBytes']<=D else 'Hold'
  scenarios.append(dict(Zones=z,Hours=h,Estimate=e,AvailableRamBytes=ram,AvailableDiskBytes=disk,RamReserveBytes=rr,DiskReserveBytes=dr,Expected=expect))
single=[]
for f in sorted(a.evidence.glob('shoulder_annual*.json')):
 d=json.loads(f.read_text());assert d['Status']=='PASS' and d['Hours']==9504 and d['ReplayHoursVerified']==744
 e=estimate(d['Zones'],d['Hours']);disk=d['DiskBytes']>0
 o={'WorkingOrCombinedPeakBytes':d['PeakWorkingSetBytes']}
 q={'WorkingOrCombinedPeakBytes':e['WorkingBytes']+(0 if disk else e['RamBytes'])}
 if disk:o['DiskBytes']=d['DiskBytes'];q['DiskBytes']=e['DiskBytes']
 single.append(dict(Fixture=f.stem,Zones=d['Zones'],Hours=d['Hours'],Observed=o,Estimated=q,Covered={k:q[k]>=v for k,v in o.items()}))
result={'IndividualAnnualChecks':single,'Scope':'Frozen E4E3 fixture-specific estimates; seasonal holdouts; no general production guarantee. Unmeasured annual sizes are extrapolations.','Coefficients':c,'Holdout':held,'Scenarios':scenarios}
a.output.write_text(json.dumps(result,indent=2)+'\n');print('Seasonal holdouts',len(held),'covered resources',sum(sum(x['Covered'].values()) for x in held),'of',3*len(held),'scenarios',len(scenarios))
