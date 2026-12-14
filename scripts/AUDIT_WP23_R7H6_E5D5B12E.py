#!/usr/bin/env python3
"""Independent receipt reconciliation; published values enter only post-calculation checks."""
import csv, json, math, sys, hashlib, shutil
from pathlib import Path
E=Path(sys.argv[1]); P=Path(sys.argv[2]); root=Path(__file__).resolve().parents[1]
checks=0; maxerr=0.
def require(v,msg):
 global checks
 checks+=1
 if not v: raise AssertionError(msg)
def close(a,b,msg):
 global maxerr
 maxerr=max(maxerr,abs(a-b));require(math.isclose(a,b,abs_tol=1e-8,rel_tol=1e-12),(msg,a,b))
def rows(p):
 with p.open(newline='') as f:return list(csv.DictReader(f))
def write(name,data):
 with (E/name).open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(data[0]));w.writeheader();w.writerows(data)
def annual(d):return sum(d.values())
A='H5056_2_FINAL_RECERTIFICATION_113.csv';M='H5056_2_MONTHLY_1356.csv'
months='january february march april may june july august september october november december'.split()
factors={4:(1.13,.10,1.03,.009),5:(1.43,.43,1.,.074),7:(1.19,.80,.39,.118)}
comb={25:'13',30:'18',36:'24',50:'34',46:'32',48:'33',54:'35-without-storage',55:'35-with-storage',56:'35-with-storage-and-solar-mandate',57:'35-monthly-conversion-factors'}
oracle={s['combination']:{m['quantity']:m['value'] for m in s['tables']['certificate']['metrics']} for s in json.loads((root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json').read_text())['resultSets']}
results=[]; monthly=[]; reg=[]
for mode in ('conventional','hp12','hp-default-rating'):
 ar={r['id']:r for r in rows(E/mode/A)}; mr={(r['id'],int(r['month'])):r for r in rows(E/mode/M)}
 trace=json.loads((E/mode/'maximum-reference-trace.json').read_text());require(len(trace)==len(ar)==(4 if mode=='conventional' else 6),mode)
 for t in trace:
  id=t['id']; table=t['table']; p=t['data']['parent']; r=p.get('b9',p.get('reference')); s=r['scenario']; z=r['heating']['zones'][0]; l=z['ledger']; b=r['allowableBenchmark']; flows=r['carrierLedger']['flows']; f={x['use']:x for x in flows}; area=b['bgf']; require(len(f)==len(flows)==4 and set(f)=={0,1,2,7},id);require(not any(x['isExport'] for x in flows),id)
  require(not t['data']['statutoryAdmission'] and not r['statutoryAdmission'] and not s['isComplete'],id);require(ar[id]['classification']=='SOURCE_GAP',id);require(not r['definition']['dhwTopology']['lossInput']['sourceTranscribed'],id)
  hd=r['definition']['heatingDistributionAuthoring'];require(not hd['sharedTwoPipeDistribution'],id)
  close(hd['designFlowTemperatureCelsius'],60 if table in (25,30,36) else 55 if table==50 else 40,id);close(hd['designReturnTemperatureCelsius'],35 if table in (25,30,36) else 45 if table==50 else 30,id)
  if mode!='conventional':close(r['definition']['overrides']['heatPumpThermodynamicQualityFactor'],.36,id)
  close(area,s['grossFloorAreaSquareMetres'],id);it=b['iteration'];require(it['converged'] and it['absoluteDemandResidual']<=.01,id);close(sum(b['monthlyUsefulHeating'])/area,it['achievedAnnualHeatingDemand'],id);close(abs(it['achievedAnnualHeatingDemand']-b['targetHwb']),it['absoluteDemandResidual'],id)
  hp=(r['designTransmissionWK']+r['designVentilationWK'])*33/1000;dp=r['preBalance']['annualUsefulDhwHeatDemandKilowattHours'];dhwp=.1*(r['preBalance']['zones'][0]['referenceFloorAreaSquareMetres']*({'WG_1_2':21,'WG_10_PLUS':28}[r['preBalance']['zones'][0]['usageProfileId']['value']])/1000/.036)**.7;close(hp,r['heatingPowerKw'],id);close(dhwp,r['dhwPowerKw'],id);close(12 if mode=='hp12' else hp+dhwp,r['combinedPowerKw'],id)
  mpass=0
  for i,m in enumerate(months,1):
   a={u:x['energyKilowattHours'][m] for u,x in f.items()}; h=a[0]+a[1]+a[2]; e=h+a[7]; auxh=l['auxiliaryEnergyHeating'][m];auxd=l['auxiliaryEnergyDhw'][m];close(a[0],z['finalBalance']['heatingComponentKilowattHours'][m],id);close(a[1],z['finalBalance']['dhwComponentKilowattHours'][m],id);close(a[2],auxh+auxd,id)
   if f[2]['nativeAuxiliaryComponents']:close(a[2],sum(x['monthlyKilowattHours'][m] for x in f[2]['nativeAuxiliaryComponents']),id)
   close(h,z['heatingEnergyDemandKilowattHours'][m],id);close(h,s['heatingEnergyDemand'][m],id);close(e,s['finalEnergyDemand'][m],id)
   for j,k in enumerate(('primaryEnergyDemand','primaryEnergyNonRenewable','primaryEnergyRenewable','carbonDioxideEquivalentKilograms')):close(sum(a[u]*factors[x['carrier']][j] for u,x in f.items()),s[k][m],(id,k,m))
   v=mr[id,i];expected=float(v['expected_heb_kwh']);close(h,float(v['actual_heb_kwh']),id);close(h-expected,float(v['delta_kwh']),id);ok=abs(h-expected)<=.005;require(ok==(v['numeric_pass']=='True'),id);mpass+=ok
   monthly.append(dict(mode=mode,id=id,month=i,heating=a[0],dhw=a[1],heating_aux=auxh,dhw_aux=auxd,household=a[7],heb=h,eeb=e,expected_heb=expected,delta=h-expected,rounding_pass=ok))
  H=annual(f[0]['energyKilowattHours']);D=annual(f[1]['energyKilowattHours']);AH=annual(l['auxiliaryEnergyHeating']);AD=annual(l['auxiliaryEnergyDhw']);HH=annual(f[7]['energyKilowattHours']);HEB=(H+D+AH+AD)/area;EEB=HEB+HH/area;close(HEB,float(ar[id]['actual_annual_specific']),id);close(EEB,s['finalEnergyKilowattHoursPerSquareMetreYear'],id)
  awzh=(H+AH)/(b['targetHwb']*area);awzd=(D+AD)/dp;close(awzh*b['targetHwb']+awzd*dp/area+HH/area,EEB,id)
  o=oracle[comb[table]];eebref=o['EEBRK,zul'];hwref=o['HWBRef,RK,zul'];require(abs(b['targetHwb']-hwref)<=.005,id);apass=abs(HEB-float(ar[id]['official_annual_specific']))<=.005;epass=abs(EEB-eebref)<=.005;require((mpass==12 and apass and epass)==(mode=='conventional'),id)
  results.append(dict(mode=mode,id=id,combination=comb[table],area=area,clause=t['data']['plan']['clause'],scaffold=t['data']['plan']['scaffoldTable'],heating_kw=hp,dhw_kw=dhwp,rating_kw=r['combinedPowerKw'],target_hwb=b['targetHwb'],achieved_hwb=it['achievedAnnualHeatingDemand'],heating=H,dhw=D,heating_aux=AH,dhw_aux=AD,household=HH,awz_heating_diagnostic=awzh,awz_dhw_diagnostic=awzd,heb=HEB,official_heb=float(ar[id]['official_annual_specific']),monthly_matches=mpass,annual_pass=apass,eeb=EEB,official_eeb=eebref,eeb_pass=epass,source_admitted=False,open_inheritance=t['data']['plan']['openInheritance']))
for mode in ('default','consolidated','h5050'):
 for name in ([A,M] if mode!='h5050' else ['h5050-phase3.33-case-census.csv','h5050-phase3.33-branch-comparison.csv','h5050-phase3.33-blocker-matrix.csv']):
  a=(E/mode/name).read_bytes();b=(P/mode/name).read_bytes();require(a==b,(mode,name));reg.append(dict(mode=mode,file=name,records=len(rows(E/mode/name)),sha256=hashlib.sha256(a).hexdigest(),identical=True))
base=rows(E/'consolidated'/A);new={r['id']:r for r in results if r['mode'] in ('conventional','hp-default-rating')};coverage=[]
for r in base:
 executed=bool(r['actual_annual_specific'].strip());match=executed and r['monthly_pass']=='True' and abs(float(r['annual_delta']))<=.005
 n=new.get(r['id']);coverage.append(dict(id=r['id'],semantic_case=r['semantic_case'],baseline_executed=executed,baseline_match=match,additional_executed=n is not None,additional_match=bool(n and n['annual_pass'] and n['monthly_matches']==12),union_executed=executed or n is not None,union_match=match or bool(n and n['annual_pass'] and n['monthly_matches']==12),source_admitted=False))
require(len(coverage)==113,'coverage');require(sum(x['union_executed'] for x in coverage)==103,'union exec');require(sum(x['union_match'] for x in coverage)==82,'union match')
h=rows(E/'h5050'/'h5050-phase3.33-case-census.csv');require(len(h)==44,'h5050');g=[dict(id=x['Id'],status=x['ExecutionStatus'],states=x['ScenarioCount'],complete_states=x['CompleteScenarioCount'],reference_gate='OIB_REFERENCE_EQUIPMENT_ADMISSION_HOLD' in x['IncompleteScenarioNotes'],strict=x['StrictPart2Accepted']) for x in h];require(sum(x['reference_gate'] for x in g)==36,'reference gate');require(all(x['strict']=='false' for x in g),'strict')
for name,data in [('B12E_ANNUAL.csv',results),('B12E_MONTHLY.csv',monthly),('B12E_COVERAGE.csv',coverage),('B12E_H5050_GATES.csv',g),('B12E_REGRESSION.csv',reg)]:write(name,data)
summary=dict(checks=checks,max_arithmetic_delta=maxerr,targeted_annual=len(results),targeted_months=len(monthly),conventional_matches=4,reference_heat_pump_matches=0,union_executable=103,union_numerical_matches=82,reference_union_executable=sum(x['union_executed'] for x in coverage if x['semantic_case']=='MAX_REFERENCE'),reference_union_matches=sum(x['union_match'] for x in coverage if x['semantic_case']=='MAX_REFERENCE'),h5050_reference_gates=36,strict_admission=0,regression_records=sum(x['records'] for x in reg),status='HOLD')
(E/'B12E_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
