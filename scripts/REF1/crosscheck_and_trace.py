"""Independent checks of additional source targets and explicit trace adapter for fresh EPB receipts."""
import csv, json, sys, hashlib, collections
from pathlib import Path
from decimal import Decimal as D
import xml.etree.ElementTree as ET
root,actual,out,run,baseline=map(Path,sys.argv[1:]); out.mkdir(parents=True,exist_ok=True)
def write(name,rows):
 with (out/name).open('w',newline='',encoding='utf-8') as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def read(p):return json.loads(p.read_text())
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
cols={c.get('id'):c for c in ET.parse(actual).getroot().findall('collection')}; extra=[]
def compare(std,case,cid,ctx,period,target,actual):
 extra.append(dict(standard=std,oracle_case=case,collection=cid,context=ctx,quantity=period,oracle=target,actual=actual,status='MATCH' if D(str(target))==D(actual) else 'DIFFERENT'))
def vector(std,case,cid,ctx,months,annual=None):
 c=cols[cid].find(f"context[@name='{ctx}']"); obs=c.findall('monthly/m');assert len(obs)==len(months)==12
 for i,(a,b) in enumerate(zip(months,obs),1):compare(std,case,cid,ctx,f'month {i}',a,b.text)
 if annual is not None:compare(std,case,cid,ctx,'annual specific',annual,c.find('annual').get('val'))
mapb={'EFH_V1':'EFH_10var1','EFH_V2':'EFH_10var2','MFH_V1':'MFH_basic','MFH_V2_1':'MFH_san1','MFH_V2_2':'MFH_san2','MFH_V2_3':'MFH_san3','NWG_V1':'Buro_var1','NWG_V2':'Buro_var2'}
ctxs=['HWB RK L T real L V real f h','HWB RK L T real L V ref f h','HWB RK L T real L V real f H','HWB SK L T real L V real f H']
for k,v in mapb.items():
 p=root/'validation/B8110_6_2_2025'/f'B8110_6_2_{k}.json'; e=read(p)['expected'];cid='ON_B_8110_6_2_2025_'+v
 for x in e['heatingCases']:vector('B8110',k,cid,ctxs[x['caseNumber']-1],x['monthlyHeatingDemandKWh'],x['annualSpecificHeatingDemandKWhPerM2A'])
 if 'coolingDemand' in e:
  x=e['coolingDemand'];vector('B8110',k,cid,'KB RK',x['monthlyCoolingDemandKWh'],x['annualSpecificCoolingDemandKWhPerM2A'])
  for x in e['externalCoolingDemand']:vector('B8110',k,cid,'KB* '+('RK' if x['climateBasis']=='Reference' else 'SK'),x['monthlyExternalCoolingDemandKWh'],x['annualSpecificExternalCoolingDemandKWhPerM3A'])
for v in read(root/'validation/H5057_2_2025/h5057-2-alpha12-targets.json')['variants']:
 for climate,targets in v['targets'].items():
  cid=f"ON_H_5057_2_2025_v{v['variant']}_{'RK' if climate=='reference' else 'SK'}"
  for key,ctx in zip(['QhStar','Qc','QLFh','QLFc','QHrlt','QCrlt','QStrlt'],['Q_h,n','Q_c,n','Q_LF,h','Q_LF,c','Q_H,RLT','Q_C,RLT','Q_St,RLT']):vector('H5057',v['id'],cid,ctx,targets[key])
write('additional-source-comparison.csv',extra)
# Do not infer missing reference data from another scenario.
orig=list(csv.DictReader((out/'oracle-comparison.csv').open())); rows56=[r for r in orig if r['standard']=='H5056']; ix={(int(r['oracle_case']),int(r['context'].split()[-1]),r['quantity']):r for r in rows56}; annual=[]; month=[]
latest={r['id']:r for r in csv.DictReader((run/'H5056_2_FINAL_RECERTIFICATION_113.csv').open())}; base={r['id']:r for r in csv.DictReader(baseline.open())};
for r in latest.values():
 t,f=int(r['table']),int(r['fall']); a=ix[t,f,'annual specific HEB']; vals=[ix[t,f,f'month {m}'] for m in range(1,13)]; annual.append(dict(case_id=r['id'],table=t,fall=f,semantic_case=r['semantic_case'],baseline_union_status=base[r['id']]['status'],baseline_union_route=base[r['id']]['illustrative_mode'],baseline_union_annual_delta=base[r['id']]['illustrative_annual_delta'],official_annual=a['oracle'],aph_annual=a['actual'],aph_months_present=sum(bool(x['actual']) for x in vals),aph_months_exact=sum(x['status']=='MATCH' for x in vals),epb_current_route='consolidated',epb_current_annual=r['actual_annual_specific'],epb_current_monthly_pass=r['monthly_pass'],qualification='comparison only'))
for r in csv.DictReader((run/'H5056_2_MONTHLY_1356.csv').open()):
 a=ix[int(r['table']),int(r['fall']),f"month {r['month']}"]; month.append(dict(case_id=r['id'],month=r['month'],official_kwh=a['oracle'],aph_kwh=a['actual'],epb_consolidated_kwh=r['actual_heb_kwh'],epb_display_pass=r['numeric_pass'],aph_exact=a['status']))
write('H5056-three-way-annual.csv',annual);write('H5056-three-way-monthly.csv',month)
# Non-posting canonical trace; deliberately no synthetic device identity inferred from an aggregate.
tracepath=run/'service-balance-trace.json'; tracehash=sha(tracepath); traces=read(tracepath); trace=[]; pv=[]
resource=root/'src/IVANCALC.Eaw.Normative.At2025/Resources'; rk=next(x for x in next(x for x in read(resource/'reference-climate.json')['surfaceIrradiation'] if x['tiltDegrees']==45)['orientations'] if x['orientationGroup']=='S')['monthlyIrradiationKWhPerSquareMetre']; reg=next(x for x in read(resource/'global-irradiation-regression-coefficients.json')['regions'] if x['code']=='ZA');band=next(x for x in read(resource/'transposition-factors.json')['bands'] if x['minimumExclusiveMetres']==350 and x['maximumInclusiveMetres']==750); trans=[next(x for x in m['tilts'] if x['tiltDegrees']==45)['factorsByAbsoluteAzimuth'][0] for m in band['months']]; sk=[(a*750**2+b*750+c)*v for a,b,c,v in zip(reg['a2'],reg['a1'],reg['a0'],trans)]; profile=next(x for x in read(resource/'usage-profiles.json')['profiles'] if x['id']=='WG_1_2'); days=[31,28,31,30,31,30,31,31,30,31,30,31]; horizon=[.92,.99,1.,1.,1.,1.,1.,1.,1.,.99,.96,.89]
fields={'heatingComponent':('RH','carrier_input'),'dhwComponent':('DHW','carrier_input'),'heatingEmission':('RH','emitter_loss'),'heatingDistribution':('RH','distribution_loss'),'heatingStorage':('RH','storage_loss'),'heatingGeneration':('RH','generation_loss'),'dhwEmission':('DHW','emitter_loss'),'dhwDistribution':('DHW','distribution_loss'),'dhwStorage':('DHW','storage_loss'),'dhwGeneration':('DHW','generation_loss'),'auxHeating':('RH','auxiliary_electricity'),'auxDhw':('DHW','auxiliary_electricity'),'recoverableHeating':('RH','recoverable_heat'),'heb':('Combined','final_energy')}
for rec in traces:
 data=rec['data']; assert len(data['months'])==12
 for i,m in enumerate(data['months']):
  for name,(service,role) in fields.items():
   if m.get(name) is not None:trace.append(dict(case_id=rec['id'],standard_edition='2025',scenario=rec['semanticCase'],month=i+1,service=service,quantity=role,unit='kWh',value=m[name],carrier='Electricity' if role=='auxiliary_electricity' else 'unresolved_or_aggregate',equipment_owner='aggregate_not_declared',source_field=name,source_sha256=tracehash,source_kind='EPB_compiled_diagnostic',posting=False))
  if rec['table'] in (54,55,56,57):
   n=rec['table']; area=data['area']; cl='RK' if rec['semanticCase']=='REAL_REFERENCE' else 'SK'; rad=(rk if cl=='RK' else sk)[i]; h=m['heatingComponent']; w=m['dhwComponent'];ha=m['auxHeating'];wa=m['auxDhw']; hh=profile['internalGainsHeatingWattsPerSquareMetre']*profile['equipmentGainFraction']*area*days[i]*24/1000; assert abs(h+w+ha+wa-m['heb'])<1e-8
   pv.append(dict(case_id=rec['id'],table=n,climate=cl,month=i+1,area=area,heating=h,dhw=w,heating_aux=ha,dhw_aux=wa,household=hh,pv_compensation=rad*.76*horizon[i]*5,pv_solargebot=rad*.76*horizon[i]*(1.44 if n in (56,57) else 0),cap=.6 if n==54 else .7))
assert len(pv)==96
write('epb-canonical-trace.csv',trace);write('pv-conditional-inputs.csv',pv)
print('Additional',collections.Counter((r['standard'],r['status']) for r in extra),'Trace records',len(trace),'PV months',len(pv))
print('Previously unresolved',collections.Counter((r['baseline_union_status'], 'absent' if not r['aph_annual'] else 'annual_and_monthly_exact' if r['aph_months_exact']==12 and D(r['aph_annual'])==D(r['official_annual']) else 'present_with_difference') for r in annual if r['baseline_union_status']!='MATCH'))
