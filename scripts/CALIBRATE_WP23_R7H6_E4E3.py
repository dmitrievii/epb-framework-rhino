#!/usr/bin/env python3
"""Fixture-specific resource calibration, not a general production estimator.
Train on 24-hour winter grid size runs and archived 24-zone full-year pair.
Use the actual E4E2C EvidenceResourceAdmission.Select via the E4E3 test probe.
"""
import argparse, json, math, pathlib
MIB=2**20; GIB=2**30
p=argparse.ArgumentParser(); p.add_argument('--evidence',type=pathlib.Path,required=True);p.add_argument('--annual-ram',type=pathlib.Path,required=True);p.add_argument('--annual-disk',type=pathlib.Path,required=True);p.add_argument('--output',type=pathlib.Path,required=True); a=p.parse_args()
read=lambda f:json.loads(f.read_text())
def pair(z,h):
 r,d=[read(a.evidence/f'scale_{z}_{h}_{mode}.json') for mode in ('ram','disk')]
 assert r['Status']==d['Status']=='PASS' and r['Zones']==d['Zones']==z and r['Hours']==d['Hours']==h
 assert all(r[k]==d[k] for k in r if k.endswith('Sha256'))
 return r,d
train=[pair(z,24) for z in (24,48,96,192)]
annual=(read(a.annual_ram),read(a.annual_disk))
assert annual[0]['Zones']==annual[1]['Zones']==24 and annual[0]['Hours']==annual[1]['Hours']==8760
assert all(annual[0][k]==annual[1][k] for k in annual[0] if k.endswith('Sha256'))
train.append(annual)
zh=lambda d:d['Zones']*d['Hours']
# Round upward to KiB and 25% margin; not a statistical confidence bound.
disk_rate=math.ceil(max(d['DiskBytes']/zh(d) for r,d in train)*1.25/1024)*1024
ram_rate=math.ceil(max((r['ManagedAfterCollection']-d['ManagedAfterCollection'])/zh(d) for r,d in train)*1.25/1024)*1024
# Provisional fixed runtime allowance and per-zone source/setup envelope.
# 128 bytes/zone-hour covers measured disk index growth only for this fixture.
base=256*MIB; indexed=128
zone_rate=math.ceil(max(max(0,d['PeakWorkingSetBytes']-base-indexed*zh(d))/d['Zones'] for r,d in train)*1.25/MIB)*MIB

def estimate(z,h):return dict(RamBytes=ram_rate*z*h,DiskBytes=disk_rate*z*h,WorkingBytes=base+zone_rate*z+indexed*z*h)
def compare(r,d):
 e=estimate(d['Zones'],d['Hours']); o=dict(RamBytes=max(0,r['ManagedAfterCollection']-d['ManagedAfterCollection']),DiskBytes=d['DiskBytes'],WorkingBytes=d['PeakWorkingSetBytes'])
 return dict(zones=d['Zones'],hours=d['Hours'],estimated=e,observed=o,covered={k:e[k]>=v for k,v in o.items()})
held=[]
for z,h in [(48,168),(192,168)]:
 if all((a.evidence/f'scale_{z}_{h}_{m}.json').exists() for m in ('ram','disk')):held.append(compare(*pair(z,h)))
scenarios=[]
for z in (24,48,96,192):
 e=estimate(z,8760)
 for ram,disk in [(4*GIB,16*GIB),(8*GIB,16*GIB),(4*GIB,2*GIB),(1*GIB,16*GIB)]:
  rr=512*MIB;dr=512*MIB; R=max(0,ram-rr);D=max(0,disk-dr)
  expect='Hold' if e['WorkingBytes']>R else 'CompactRam' if e['RamBytes']<=R-e['WorkingBytes'] else 'BinaryDisk' if e['DiskBytes']<=D else 'Hold'
  scenarios.append(dict(Zones=z,Hours=8760,Estimate=e,AvailableRamBytes=ram,AvailableDiskBytes=disk,RamReserveBytes=rr,DiskReserveBytes=dr,Expected=expect))
result=dict(Scope='Specific connected winter grid fixture; no general production or annual extrapolation guarantee',Coefficients=dict(RamBytesPerZoneHour=ram_rate,DiskBytesPerZoneHour=disk_rate,WorkingBaseBytes=base,WorkingBytesPerZone=zone_rate,IndexBytesPerZoneHour=indexed),Training=[compare(r,d) for r,d in train],Holdout=held,Scenarios=scenarios)
a.output.write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result['Coefficients']),len(held),'holdouts',len(scenarios),'scenarios')
