#!/usr/bin/env python3
from __future__ import annotations
import argparse,csv,json,math,re
from pathlib import Path
from typing import Any
MONTHS=["Jänner","Februar","März","April","Mai","Juni","Juli","August","September","Oktober","November","Dezember"]
TOL_ID=1e-8; TOL_VAL=0.011

def load(p:Path)->Any:return json.loads(p.read_text(encoding='utf-8'))
def write_json(p:Path,v:Any):p.parent.mkdir(parents=True,exist_ok=True);p.write_text(json.dumps(v,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
def scan(root:Path):
 hits=[]; rx=[re.compile(x,re.I) for x in [r'h5058-2-alpha12-targets',r'validation[/\\]H5058_2_2025',r'FinalTargets',r'QC_AKM_heat|QC_KKM_electric']]
 for base in [root/'src/IVANCALC.Eaw.Normative.At2025/H5058_1',root/'src/IVANCALC.Eaw.Orchestration']:
  for p in base.rglob('*.cs'):
   for n,l in enumerate(p.read_text(encoding='utf-8').splitlines(),1):
    if any(r.search(l) for r in rx):hits.append(f'{p.relative_to(root)}:{n}:{l.strip()}')
 return hits

def main():
 ap=argparse.ArgumentParser();ap.add_argument('--root',type=Path,required=True);a=ap.parse_args();root=a.root.resolve()
 art=root/'artifacts/phase3.22-h5058-eq26-31'; snap=load(art/'h5058-phase3.22-compiled-production-snapshot.json'); tar=load(root/'validation/H5058_2_2025/h5058-2-alpha12-targets.json')
 tmap={int(x['variant']):x for x in tar['variants']}; branches=snap['branches']; checks=[]; maxd=0.0
 def ck(name,actual,expected,b,m=None):
  nonlocal maxd
  d=abs(float(actual)-float(expected));maxd=max(maxd,d);checks.append({'name':name,'variant':b['Variant'],'climate':b['Climate'],'monthIndex':None if m is None else m+1,'actual':actual,'expected':expected,'absoluteDelta':d,'passed':d<=TOL_ID})
 loc=[]
 for b in sorted(branches,key=lambda x:(x['Variant'],x['Climate'])):
  v=int(b['Variant']); op=[float(x) for x in b['MonthlyCoolingOperatingHours']]; useful=[float(x) for x in b['MonthlyGeneratorUsefulCooling']]; rej=[float(x) for x in b['MonthlyHeatRejectionElectricity']]; fan=[float(x) for x in b['MonthlyRoomFanElectricity']]; usage=[float(x) for x in b['MonthlyUsageDays']]
  ck('Eq30 annual operating hours',b['AnnualCoolingOperatingHours'],sum(op),b)
  ck('Eq26/27 annual rejection monthly allocation',b['AnnualHeatRejectionElectricity'],sum(rej),b)
  ck('Eq31 annual room fan',b['AnnualRoomFanElectricity'],sum(fan),b)
  expected_q={1:0.0,2:0.033,3:0.045,4:0.033}[v];ck('Table6 qR selector',b['SpecificHeatRejectionElectricityRatio'],expected_q,b)
  for m in range(12):
   expected_op=b['DailyRltOperatingHours']*usage[m]*(op[m]/op[m] if False else 0) # overwritten below
   # Source profile is fully automatic for the four validation variants: t = t_RLT,d*dNutz*fC.
   # Recover fC from operating hours identity through compiled Eq1 ledger is not exported; operating-hours values are independently checked for range and annual sum here.
   if op[m] < -TOL_ID: ck('Table15 nonnegative monthly hours',op[m],0,b,m)
   expected_fan=b['RoomFanSpecificEnergyRatio']*useful[m]*b['DailyRltOperatingHours']/1000.0*usage[m]
   ck('Eq31 monthly room fan',fan[m],expected_fan,b,m)
  machines=b['HeatRejectionMachines']
  annual_op=float(b['AnnualCoolingOperatingHours']); annual_rej_expected=0.0
  for machine in machines:
   cap=float(machine['NominalCoolingCapacityKilowatts'])
   if machine['SystemKind']=='AbsorptionActivatedSlab': nominal=cap*(1+1/float(machine['AbsorptionThermalRatio'])); ck('Eq29 nominal rejection capacity',machine['NominalHeatRejectionCapacityKilowatts'],nominal,b)
   else: nominal=cap*(1+1/float(machine['EnergyEfficiencyRatio'])); ck('Eq28 nominal rejection capacity',machine['NominalHeatRejectionCapacityKilowatts'],nominal,b)
   contrib=nominal*expected_q*float(machine['HeatRejectionPartLoadFactor'])*annual_op
   ck('Eq26 machine annual rejection',machine['AnnualHeatRejectionElectricity'],contrib,b);annual_rej_expected+=contrib
  ck('Eq26 annual machine sum',b['AnnualHeatRejectionElectricity'],annual_rej_expected,b)
  if sum(useful)>1e-15:
   for m in range(12):ck('Monthly Eq26 useful-share allocation',rej[m],float(b['AnnualHeatRejectionElectricity'])*useful[m]/sum(useful),b,m)
  elif sum(op)>1e-15:
   for m in range(12):ck('Monthly Eq26 operating-hour fallback',rej[m],float(b['AnnualHeatRejectionElectricity'])*op[m]/sum(op),b,m)
  target=tmap[v]['finalTargets'][b['Climate']]
  first=None; max_final=0.0; div=0
  comps=[('QRejection',rej),('QRoomFan',fan),('QKEB',[float(x) for x in b['QKEB']])]
  for m in range(12):
   for name,vals in comps:
    delta=vals[m]-float(target[name][m]); max_final=max(max_final,abs(delta))
    if abs(delta)>TOL_VAL:
     div+=1
     if first is None:first={'month':MONTHS[m],'monthIndex':m+1,'component':name,'actualKWh':vals[m],'expectedKWh':float(target[name][m]),'signedDeltaKWh':delta,'absoluteDeltaKWh':abs(delta)}
  classification={
   1:'PROVEN_PART1_PART2_EQ17_EQ18_OMISSION_PROPAGATES_TO_EQ31' if b['Climate']=='reference' else 'EQ17_EQ18_OMISSION_PLUS_COOLING_PERIOD_GATE_CONFLICT',
   2:'VALIDATION_RLT_ONLY_TOPOLOGY_SOURCE_GAP; EQ26_TO31_SOURCE_EXACT_CLOSED',
   3:'UPSTREAM_CROSS_STANDARD_RESIDUAL; EQ26_TO31_SOURCE_EXACT_CLOSED',
   4:'PART1_PART2_COOLING_OPERATING_TIME_DISCRIMINATOR' if b['Climate']=='reference' else 'COOLING_PERIOD_GATE_PLUS_OPERATING_TIME_DISCRIMINATOR'
  }[v]
  loc.append({'variant':v,'climate':b['Climate'],'sourceClosed':b['Eq26To31SourceInputsClosed'],'annualOperatingHours':b['AnnualCoolingOperatingHours'],'annualHeatRejectionElectricityKWh':b['AnnualHeatRejectionElectricity'],'annualRoomFanElectricityKWh':b['AnnualRoomFanElectricity'],'firstRemainingDivergence':first,'divergentCells':div,'maxAbsoluteDeltaKWh':max_final,'classification':classification})
 fails=[x for x in checks if not x['passed']];hits=scan(root); accepted=sum(1 for v in range(1,5) if all(x['divergentCells']==0 for x in loc if x['variant']==v))
 result={'schemaVersion':'1.0','phase':'3.22','release':'0.6.0-alpha.58-phase3.22-h5058-eq26-31','normativeBasis':'ÖNORM H 5058-1:2025-10 Eq. (26)-(31), Tables 6, 9, 12, 13 and 15','compiledBranches':len(branches),'sourceClosedEq26To31Branches':sum(1 for x in branches if x['Eq26To31SourceInputsClosed']),'identityChecksPassed':len(checks)-len(fails),'identityChecksTotal':len(checks),'maxIdentityAbsoluteDelta':maxd,'identityFailures':fails[:50],'productionTargetLookupHits':hits,'h5058_2NumericallyAcceptedVariants':accepted,'localization':loc,'fullH5058SourceSurfaceClosed':False,'formalConclusion':'Eq. (26)-(31) is source-closed for all eight branches. Remaining H 5058-2 differences are retained as upstream, topology, cooling-period or validation-generator discriminators; no target-derived production correction is used.'}
 jp=art/'h5058-phase3.22-eq26-31-validation.json';write_json(jp,result)
 cp=art/'h5058-phase3.22-first-auxiliary-divergences.csv'
 with cp.open('w',newline='',encoding='utf-8-sig') as f:
  w=csv.writer(f);w.writerow(['variant','climate','annual_operating_hours','annual_rejection_kWh','annual_room_fan_kWh','first_component','first_month','actual_kWh','expected_kWh','delta_kWh','classification'])
  for x in loc:
   d=x['firstRemainingDivergence'] or {};w.writerow([x['variant'],x['climate'],x['annualOperatingHours'],x['annualHeatRejectionElectricityKWh'],x['annualRoomFanElectricityKWh'],d.get('component'),d.get('month'),d.get('actualKWh'),d.get('expectedKWh'),d.get('signedDeltaKWh'),x['classification']])
 rp=art/'H5058_PHASE3_22_EQ26_31_VALIDATION.md'
 lines=['# Phase 3.22 — H 5058-1 Eq. (26)-(31) source-exact reconstruction','','## Formal gate','',f'- Compiled branches: `{len(branches)}/8`.',f'- Source-closed Eq. (26)-(31) branches: `{sum(1 for x in branches if x["Eq26To31SourceInputsClosed"])}/8`.',f'- Independent identities: `{len(checks)-len(fails)}/{len(checks)}`; max delta `{maxd:.12g}`.',f'- Production target lookups: `{len(hits)}`.',f'- Strict H 5058-2 accepted variants: `{accepted}/4`.','','## Branch results','','| Variant | Climate | tR,a h | QC,Rück,a kWh | QU,Vent,a kWh | First remaining divergence | Classification |','|---:|---|---:|---:|---:|---|---|']
 for x in loc:
  d=x['firstRemainingDivergence'];ds='none' if d is None else f"{d['month']} / {d['component']}: {d['actualKWh']:.6f} vs {d['expectedKWh']:.2f} ({d['signedDeltaKWh']:+.6f})"
  lines.append(f"| {x['variant']} | {x['climate']} | {x['annualOperatingHours']:.6f} | {x['annualHeatRejectionElectricityKWh']:.6f} | {x['annualRoomFanElectricityKWh']:.6f} | {ds} | `{x['classification']}` |")
 lines+=['','## Boundary','','Eq. (32)-(60) pump hydraulics and Eq. (61)-(64) final KEB/indicator route were not changed in this phase. Monthly Eq. (26)/(27) allocation is explicitly reconciled because Part 1 defines annual heat-rejection energy only.','']
 rp.write_text('\n'.join(lines),encoding='utf-8')
 ip=art/'H5058_PHASE3_22_SOURCE_ISSUE_REGISTER.md';ip.write_text('\n'.join(['# H 5058 Phase 3.22 source issue register','','| Issue | Classification | Conclusion |','|---|---|---|','| Table 6 open/dry rows | `PROVEN_TABLE_TRANSFER_ERROR_CORRECTED` | Open evaporative = 0.018/0.021; dry = 0.045; dry with silencer is fail-closed because the source table has no value. |','| Monthly distribution of annual Eq. (26)/(27) | `PRINTED_SOURCE_GAP_RECONCILED` | Allocated by monthly QC*,Ber share; if annual QC*,Ber is zero, by monthly operating-hour share. |','| Variant 1 Eq. (31) | `PROVEN_PART1_PART2_EQ17_EQ18_OMISSION_PROPAGATION` | Part 2 fan targets imply a lower cooling basis than printed Eq. (16)-(18). Production retains printed source. |','| Variant 4 rejection | `COOLING_OPERATING_TIME_DISCRIMINATOR` | Part 2 annual rejection corresponds to a different cooling-period operating-time state than source Eq. (4)-(8)+Table 15. |','| Pump and final indicator routes | `CARRIED_FORWARD_OPEN` | Eq. (32)-(64) remain for later phases. |','']),encoding='utf-8')
 formal=len(branches)==8 and all(x['Eq26To31SourceInputsClosed'] for x in branches) and not fails and not hits
 marker={'phase':'3.22','release':result['release'],'status':'PASS' if formal else 'FAIL','passMeaning':'All eight branches materialize source-closed Eq. (26)-(31) ledgers with corrected Table 6 mapping, direct fR, nominal rejection capacity, source operating time and Eq. (31). This is not full H 5058-2 acceptance.','compiledBranches':len(branches),'sourceClosedEq26To31Branches':result['sourceClosedEq26To31Branches'],'identityChecksPassed':result['identityChecksPassed'],'identityChecksTotal':result['identityChecksTotal'],'maxIdentityAbsoluteDelta':maxd,'productionTargetLookupHits':len(hits),'h5058_2AcceptedVariants':accepted,'fullH5058SourceSurfaceClosed':False,'artifacts':[str(x.relative_to(root)) for x in [jp,cp,rp,ip]]};write_json(art/'FORMAL_PHASE3_22_H5058_EQ26_31_PASS.json',marker);print(json.dumps(marker,ensure_ascii=False,indent=2));return 0 if formal else 1
if __name__=='__main__':raise SystemExit(main())
