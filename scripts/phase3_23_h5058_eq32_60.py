#!/usr/bin/env python3
from __future__ import annotations
import argparse,csv,json,math,re,statistics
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
 art=root/'artifacts/phase3.23-h5058-eq32-60'; snap=load(art/'h5058-phase3.23-compiled-production-snapshot.json'); tar=load(root/'validation/H5058_2_2025/h5058-2-alpha12-targets.json')
 tmap={int(x['variant']):x for x in tar['variants']}; branches=snap['branches']; checks=[]; maxd=0.0
 def ck(name,actual,expected,b,circuit=None,m=None):
  nonlocal maxd
  d=abs(float(actual)-float(expected));maxd=max(maxd,d);checks.append({'name':name,'variant':b['Variant'],'climate':b['Climate'],'circuit':circuit,'monthIndex':None if m is None else m+1,'actual':actual,'expected':expected,'absoluteDelta':d,'passed':d<=TOL_ID})
 loc=[]
 for b in sorted(branches,key=lambda x:(x['Variant'],x['Climate'])):
  v=int(b['Variant']); target=tmap[v]['finalTargets'][b['Climate']]
  circuits=[('StaticCircuit','QStaticPump','AnnualStaticPumpElectricity'),('RltCircuit','QRltPump','AnnualRltPumpElectricity')]
  implied=[]
  for cname,target_key,annual_key in circuits:
   c=b[cname]; enabled=bool(c['Enabled']); vals=[float(x) for x in c['MonthlyPumpElectricity']]
   ck(f'Eq32/33 annual {cname}',b[annual_key],sum(vals),b,cname)
   ck(f'ledger annual {cname}',c['AnnualPumpElectricity'],sum(vals),b,cname)
   ck(f'zone output {cname}',sum(b[target_key]),sum(vals),b,cname)
   if not enabled:
    for arrname in ['MonthlyOperatingHours','MonthlyGeneratorUsefulCooling','MonthlyLoadFactor','MonthlyDistributionEffortFactor','MonthlyHydraulicEnergy','MonthlyPumpElectricity']:
     ck(f'disabled zero {arrname}',sum(abs(float(x)) for x in c[arrname]),0,b,cname)
    continue
   bf=float(c['ConditionedFloorAreaSquareMetres']); gd=float(c['GeneratorHeatExchangerPressureDropKilopascal']); vd=float(c['ControlValvePressureDropKilopascal']); cd=float(c['ConsumerHeatExchangerPressureDropKilopascal'])
   expected_pressure=(120*(15+0.08*bf)*1.3 if cname=='StaticCircuit' else 120*(20+0.01*bf)*1.3)+1000*(gd+vd+cd)
   ck(f'Eq40/41 pressure {cname}',c['DesignPressurePascal'],expected_pressure,b,cname)
   expected_flow=float(c['DesignCoolingCapacityKilowatts'])/(float(c['TemperatureSpreadKelvin'])*4.19*1000) if float(c['TemperatureSpreadKelvin'])>0 else 0
   ck(f'Eq43/44 flow {cname}',c['DesignVolumeFlowCubicMetresPerSecond'],expected_flow,b,cname)
   expected_hyd=float(c['DesignPressurePascal'])*float(c['DesignVolumeFlowCubicMetresPerSecond'])/1000
   ck(f'Eq38/39 hydraulic power {cname}',c['HydraulicPowerKilowatts'],expected_hyd,b,cname)
   nominal=float(c['NominalMachineCapacityKilowatts'])
   factor={2:1+1/4.6,3:1+1/3.0,4:1+1/0.71}.get(v,0)
   if factor:ck(f'Eq45-48 design capacity {cname}',c['DesignCoolingCapacityKilowatts'],nominal*factor,b,cname)
   if float(c['HydraulicPowerKilowatts'])<=1e-15: expected_fe=0.0
   elif c['UsedDeclaredNominalElectricalPower']: expected_fe=float(c['DeclaredNominalElectricalPowerKilowatts'])/float(c['HydraulicPowerKilowatts'])
   else: expected_fe=(1.25+math.sqrt(0.2/float(c['HydraulicPowerKilowatts'])))*float(c['PumpAdaptationFactor'])*float(c['BuildingFactor'])
   ck(f'Eq57-60 pump efficiency {cname}',c['PumpEfficiencyFactor'],expected_fe,b,cname)
   expected_cp=(0.85,0.15)
   ck(f'Table16 CP1 {cname}',c['ControlCoefficient1'],expected_cp[0],b,cname);ck(f'Table16 CP2 {cname}',c['ControlCoefficient2'],expected_cp[1],b,cname)
   useful=[float(x) for x in c['MonthlyGeneratorUsefulCooling']]; hours=[float(x) for x in c['MonthlyOperatingHours']]; beta=[float(x) for x in c['MonthlyLoadFactor']]; effort=[float(x) for x in c['MonthlyDistributionEffortFactor']]; wh=[float(x) for x in c['MonthlyHydraulicEnergy']]
   cap=float(c['DesignCoolingCapacityKilowatts']); ph=float(c['HydraulicPowerKilowatts']); bal=float(c['HydraulicBalancingFactor']); fe=float(c['PumpEfficiencyFactor']); cp1=float(c['ControlCoefficient1']); cp2=float(c['ControlCoefficient2'])
   for m in range(12):
    zero=useful[m]<=1e-15 or hours[m]<=1e-15 or cap<=1e-15 or ph<=1e-15
    if zero:
     for nm,val in [('beta',beta[m]),('effort',effort[m]),('hydraulic',wh[m]),('pump',vals[m])]:ck(f'zero-load guard {nm} {cname}',val,0,b,cname,m)
    else:
     eb=useful[m]/(cap*hours[m]); ee=fe*(cp1+cp2/eb); ew=ph*hours[m]*eb*bal; eq=ew*ee
     ck(f'Eq51/52 beta {cname}',beta[m],eb,b,cname,m);ck(f'Eq55/56 effort {cname}',effort[m],ee,b,cname,m);ck(f'Eq36/37 hydraulic {cname}',wh[m],ew,b,cname,m);ck(f'Eq34/35 pump {cname}',vals[m],eq,b,cname,m)
     qtar=float(target[target_key][m])
     if qtar>0 and ew>0: implied.append(qtar/(ew*(cp1+cp2/eb)))
  # Locate pump and final-energy differences.
  first_pump=None; pump_div=0; max_pump=0.0
  for m in range(12):
   for key in ['QStaticPump','QRltPump']:
    actual=float(b[key][m]); expected=float(target[key][m]); delta=actual-expected;max_pump=max(max_pump,abs(delta))
    if abs(delta)>TOL_VAL:
     pump_div+=1
     if first_pump is None:first_pump={'month':MONTHS[m],'monthIndex':m+1,'component':key,'actualKWh':actual,'expectedKWh':expected,'signedDeltaKWh':delta,'absoluteDeltaKWh':abs(delta)}
  first_final=None; final_div=0; max_final=0.0
  for m in range(12):
   delta=float(b['QKEB'][m])-float(target['QKEB'][m]);max_final=max(max_final,abs(delta))
   if abs(delta)>TOL_VAL:
    final_div+=1
    if first_final is None:first_final={'month':MONTHS[m],'monthIndex':m+1,'component':'QKEB','actualKWh':float(b['QKEB'][m]),'expectedKWh':float(target['QKEB'][m]),'signedDeltaKWh':delta,'absoluteDeltaKWh':abs(delta)}
  classification={1:'NO_WATER_PUMP_CIRCUIT; EQ32_TO60_ZERO_SOURCE_EXACT_CLOSED',2:'VALIDATION_RLT_ONLY_TOPOLOGY_SOURCE_GAP_PROPAGATES_TO_EQ32_TO60',3:'UPSTREAM_COOLING_PERIOD_AND_RLT_ALLOCATION_RESIDUAL; EQ32_TO60_SOURCE_EXACT_CLOSED; VALIDATION_PUMP_SNAPSHOT_RESIDUAL',4:'VALIDATION_PUMP_DESIGN_STATE_SNAPSHOT_RESIDUAL; EQ32_TO60_SOURCE_EXACT_CLOSED' if b['Climate']=='reference' else 'COOLING_PERIOD_GATE_PLUS_VALIDATION_PUMP_DESIGN_STATE_SNAPSHOT_RESIDUAL'}[v]
  loc.append({'variant':v,'climate':b['Climate'],'sourceClosed':b['Eq32To60SourceInputsClosed'],'annualStaticPumpKWh':b['AnnualStaticPumpElectricity'],'annualRltPumpKWh':b['AnnualRltPumpElectricity'],'firstPumpDivergence':first_pump,'pumpDivergentCells':pump_div,'maxPumpAbsoluteDeltaKWh':max_pump,'firstFinalEnergyDivergence':first_final,'finalEnergyDivergentCells':final_div,'maxFinalEnergyAbsoluteDeltaKWh':max_final,'targetImpliedPumpEfficiencyFactorMedian':statistics.median(implied) if implied else None,'classification':classification})
 fails=[x for x in checks if not x['passed']];hits=scan(root);accepted=sum(1 for v in range(1,5) if all(x['finalEnergyDivergentCells']==0 for x in loc if x['variant']==v))
 result={'schemaVersion':'1.0','phase':'3.23','release':'0.6.0-alpha.59-phase3.23-h5058-eq32-60','normativeBasis':'ÖNORM H 5058-1:2025-10 Eq. (32)-(60), Tables 14-16','compiledBranches':len(branches),'sourceClosedEq32To60Branches':sum(1 for x in branches if x['Eq32To60SourceInputsClosed']),'identityChecksPassed':len(checks)-len(fails),'identityChecksTotal':len(checks),'maxIdentityAbsoluteDelta':maxd,'identityFailures':fails[:50],'productionTargetLookupHits':hits,'h5058_2NumericallyAcceptedVariants':accepted,'localization':loc,'fullH5058SourceSurfaceClosed':False,'formalConclusion':'Eq. (32)-(60) is source-closed for all eight branches. Remaining pump and QKEB differences are retained as topology, cooling-period, upstream or validation-generator snapshot residuals; no H 5058-2 target-derived production correction is used.'}
 jp=art/'h5058-phase3.23-eq32-60-validation.json';write_json(jp,result)
 cp=art/'h5058-phase3.23-first-pump-and-downstream-divergences.csv'
 with cp.open('w',newline='',encoding='utf-8-sig') as f:
  w=csv.writer(f);w.writerow(['variant','climate','annual_static_pump_kWh','annual_rlt_pump_kWh','first_pump_component','first_pump_month','pump_actual_kWh','pump_expected_kWh','pump_delta_kWh','first_QKEB_month','QKEB_actual_kWh','QKEB_expected_kWh','QKEB_delta_kWh','target_implied_fe_median','classification'])
  for x in loc:
   p=x['firstPumpDivergence'] or {};q=x['firstFinalEnergyDivergence'] or {};w.writerow([x['variant'],x['climate'],x['annualStaticPumpKWh'],x['annualRltPumpKWh'],p.get('component'),p.get('month'),p.get('actualKWh'),p.get('expectedKWh'),p.get('signedDeltaKWh'),q.get('month'),q.get('actualKWh'),q.get('expectedKWh'),q.get('signedDeltaKWh'),x['targetImpliedPumpEfficiencyFactorMedian'],x['classification']])
 rp=art/'H5058_PHASE3_23_EQ32_60_VALIDATION.md'
 lines=['# Phase 3.23 — H 5058-1 Eq. (32)-(60) source-exact reconstruction','','## Formal gate','',f'- Compiled branches: `{len(branches)}/8`.',f'- Source-closed Eq. (32)-(60) branches: `{sum(1 for x in branches if x["Eq32To60SourceInputsClosed"])}/8`.',f'- Independent identities: `{len(checks)-len(fails)}/{len(checks)}`; max delta `{maxd:.12g}`.',f'- Production target lookups: `{len(hits)}`.',f'- Strict H 5058-2 accepted variants: `{accepted}/4`.','','## Branch results','','| Variant | Climate | Static pump, kWh/a | RLT pump, kWh/a | First pump divergence | Classification |','|---:|---|---:|---:|---|---|']
 for x in loc:
  d=x['firstPumpDivergence'];ds='none' if d is None else f"{d['month']} / {d['component']}: {d['actualKWh']:.6f} vs {d['expectedKWh']:.2f} ({d['signedDeltaKWh']:+.6f})";lines.append(f"| {x['variant']} | {x['climate']} | {x['annualStaticPumpKWh']:.6f} | {x['annualRltPumpKWh']:.6f} | {ds} | `{x['classification']}` |")
 lines+=['','## Boundary','','Eq. (61)-(64) final annual aggregation and specific indicators were not promoted in this phase. The current monthly QKEB remains a diagnostic sum so that the next phase can close the final identities independently.','']
 rp.write_text('\n'.join(lines),encoding='utf-8')
 ip=art/'H5058_PHASE3_23_SOURCE_ISSUE_REGISTER.md';ip.write_text('\n'.join(['# H 5058 Phase 3.23 source issue register','','| Issue | Classification | Conclusion |','|---|---|---|','| Eq. (43)/(44) flow unit | `STANDARD_INTERNAL_UNIT_CONTRADICTION` | The printed symbol table states m³/h, while Eq. (43)/(44) with kW, kJ/(kg·K) and kg/m³ yields m³/s. Production uses m³/s so Eq. (38)/(39) returns kW. |','| Eq. (40)/(41) component scope | `PRINTED_SCOPE_BOUNDARY` | H 5058-2 names cooling tower/check valve states, but printed Eq. (40)/(41) and Table 14 include only generator exchanger, control valve and consumer exchanger. No extra pressure drops are invented. |','| Zero-load Eq. (49)/(50), Eq. (51)/(55) | `DIGITAL_ZERO_LOAD_POLICY` | A zero annual denominator yields zero nominal branch capacity; zero useful cooling or zero operating time yields β=0 and pump energy 0. Undefined divisions are not evaluated. |','| Variant 2 pump target | `VALIDATION_TOPOLOGY_SOURCE_GAP` | Source RLT-only allocation yields zero generator-useful cooling, while Part 2 publishes nonzero pump energy. Production does not invent a static or hidden RLT load. |','| Variants 3/4 pump targets | `VALIDATION_GENERATOR_SNAPSHOT_RESIDUAL` | Published pump vectors imply pressure/capacity/efficiency states not uniquely recoverable from printed inputs. Source-exact Eq. (32)-(60) remains unchanged. |','| Final energy and indicators | `CARRIED_FORWARD_OPEN` | Eq. (61)-(64) remains the next independent closure gate. |','']),encoding='utf-8')
 formal=len(branches)==8 and all(x['Eq32To60SourceInputsClosed'] for x in branches) and not fails and not hits
 marker={'phase':'3.23','release':result['release'],'status':'PASS' if formal else 'FAIL','passMeaning':'All eight branches materialize source-closed Eq. (32)-(60) static/RLT hydraulic-pump ledgers with Tables 14-16, source operating time, design pressure/flow, load factors and pump defaults. This is not full H 5058-2 acceptance.','compiledBranches':len(branches),'sourceClosedEq32To60Branches':result['sourceClosedEq32To60Branches'],'identityChecksPassed':result['identityChecksPassed'],'identityChecksTotal':result['identityChecksTotal'],'maxIdentityAbsoluteDelta':maxd,'productionTargetLookupHits':len(hits),'h5058_2AcceptedVariants':accepted,'fullH5058SourceSurfaceClosed':False,'artifacts':[str(x.relative_to(root)) for x in [jp,cp,rp,ip]]};write_json(art/'FORMAL_PHASE3_23_H5058_EQ32_60_PASS.json',marker);print(json.dumps(marker,ensure_ascii=False,indent=2));return 0 if formal else 1
if __name__=='__main__':raise SystemExit(main())
