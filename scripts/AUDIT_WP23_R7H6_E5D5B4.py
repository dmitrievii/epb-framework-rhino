#!/usr/bin/env python3
"""Independent fixed-input arithmetic and matched-census audit. Targets are comparisons only."""
import csv,json,math,pathlib,sys,hashlib,collections
root,ev,parent=map(pathlib.Path,sys.argv[1:4]); checks=0; errors=[]
def check(label,ok):
 global checks
 checks+=1
 if not ok: errors.append(label)
def near(label,a,b):check(label,math.isfinite(a) and math.isfinite(b) and abs(a-b)<=1e-8*max(1,abs(a),abs(b)))
def load(p):return json.loads(p.read_text())
def rows(p):return list(csv.DictReader(p.open()))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def save(name,data):
 with (ev/name).open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(data[0]));w.writeheader();w.writerows(data)
monthly='H5056_2_MONTHLY_1356.csv'; annual='H5056_2_FINAL_RECERTIFICATION_113.csv'; report='H5056_2_FINAL_RECERTIFICATION_113.json'
modes=['default','scoped','diagnostic','b4-hp-double-dhw','b4-hp-double-heating','b4-hp-double-both','b4-hp-double-both-2017','b4-hp-double-both-2023','b4-hp-double-both-2025']
base={(x['id'],int(x['month'])):x for x in rows(ev/'default'/monthly)}
for mode in modes:
 d=ev/mode; r=load(d/report); cells=rows(d/monthly)
 check(mode+' vectors',len(r['cases'])==113);check(mode+' no admission',r['sourceExactPassCount']==0);check(mode+' expected exit',(ev/(mode+'.exit')).read_text().strip()=='2');check(mode+' coverage',len(cells)==1356 and len({(x['id'],x['month']) for x in cells})==1356);check(mode+' executed',sum(bool(x['actual_heb_kwh']) for x in cells)==1176)
 for x in cells:
  b=base[x['id'],int(x['month'])];near('oracle immutable',float(x['expected_heb_kwh']),float(b['expected_heb_kwh']));check('execution mask',bool(x['actual_heb_kwh'])==bool(b['actual_heb_kwh']))
  if x['actual_heb_kwh']:
   near('residual',float(x['actual_heb_kwh'])-float(x['expected_heb_kwh']),float(x['delta_kwh']))
   if mode.startswith('b4-hp') and x['table']!='46':near('non HP unaffected',float(x['actual_heb_kwh']),float(b['actual_heb_kwh']))
   if mode in ['scoped','diagnostic'] and x['semantic_case']!='MAX_REFERENCE':near('actual case unaffected',float(x['actual_heb_kwh']),float(b['actual_heb_kwh']))
check('parent default bytes',sha(ev/'final-default'/monthly)==sha(ev/'default'/monthly)==sha(parent/'replay-default'/monthly))
j=load(ev/'generator-boundary.json');check('compiled tests',j['checks']==2513);check('district coverage',len(j['district'])==240);check('boiler coverage',len(j['boiler'])==576)
comp=[]; implied=[]; lower={}
for a in j['district']:
 x=a['input'];r=a['receipt'];bf=x['ReferenceAreaM2'];p=r['ExchangerPowerKW'];q=x['UsefulDhwKWh'];gross=q+x['EmissionKWh']+x['DistributionKWh']+x['StorageKWh'];circ=.001*(27+.011*bf)*24*x['CalendarDays'];runtime=2.5*q/p;wt=.005*(44+.076*bf)*runtime;credit=.5*(circ+wt);inlet=max(0,gross-credit);loss=.02*inlet;dhw=max(0,gross+loss-credit);heb=x['HeatingComponentKWh']+x['HeatingAuxKWh']+dhw+circ+wt
 for k,v in [('CirculationAuxKWh',circ),('ExchangerRuntimeHours',runtime),('ExchangerAuxKWh',wt),('AuxiliaryHeatCreditKWh',credit),('RequiredDhwKWh',inlet),('GenerationLossKWh',loss),('DhwComponentKWh',dhw),('HebKWh',heb)]:near(k,r[k],v)
 check('district no admission',not r['Admitted']);target=float(base[a['id'],a['month']]['expected_heb_kwh'])
 if a['mode']=='Eq44_DHW':
  near('district baseline',heb,a['baseline']); alt=wt-(heb-target)/.49
  if a['month']==7 and alt>0:implied.append(dict(id=a['id'],implied_power_kw=p*wt/alt,baseline_power_kw=p,conditional_on_aux_only=True))
 comp.append(dict(family='district',id=a['id'],month=a['month'],mode=a['mode'],expected=target,actual=heb,delta=heb-target))
for a in j['boiler']:
 x=a['input'];r=a['receipt'];qh=x['RequiredHeatingKWh'];qt=x['RequiredDhwKWh'];q=qh+qt;power=x['Units']*x['NominalPowerPerUnitKW'];hours=r['AvailableHours'];share=qt/q if q else 0;mean=max(40,x['HeatingCircuitC']+(r['DhwTemperatureC']-x['HeatingCircuitC'])*share);qbb=max(0,x['TestStandbyFraction']*(mean-x['RoomC'])/50);runtime=q/power;f=min(1,q/(power*hours)) if hours else 0;hhv=x['HigherLowerRatio'];eta=x['Eta100'];eta30=x['Eta30'];bracket=(f-.3)/.7*(hhv/eta-.3*hhv/eta30-.7)+.3*hhv/eta30-.3 if f>.3 else f*(hhv/eta30-1-qbb/.3)+qbb;principal=max(0,power*hours*bracket);cycling=0 if a['mode']=='no_cycling_negative_control' else x['CyclingKWh'];heb=x['FixedNonGenerationHebKWh']+principal+cycling
 for k,v in [('BoilerTemperatureC',mean),('StandbyFraction',qbb),('RuntimeHours',runtime),('StandbyHours',max(0,hours-runtime)),('LoadFactor',f),('PrincipalLossKWh',principal),('CyclingKWh',cycling),('HebKWh',heb)]:near(k,r[k],v)
 near('allocated',r['HeatingLossKWh']+r['DhwLossKWh'],principal+cycling);check('boiler nonposting',not r['Admitted']);check('capacity',r['CapacityExceeded']==(runtime>hours+1e-9));target=float(base[a['id'],a['month']]['expected_heb_kwh'])
 if a['mode']=='inherited_Eq48_analogy':
  near('gas baseline',heb,a['baseline']); lower.setdefault(a['id'],0);lower[a['id']]+=x['FixedNonGenerationHebKWh']>target+.0050001
 comp.append(dict(family='boiler',id=a['id'],month=a['month'],mode=a['mode'],expected=target,actual=heb,delta=heb-target))
save('generator_comparison.csv',comp)
hp=[]
for mode in [modes[0],*modes[3:]]:
 for r in rows(ev/mode/annual):
  if r['table']=='46':hp.append(dict(mode=mode,id=r['id'],annual_delta=r['annual_delta'],max_monthly_residual=r['monthly_max_delta_kwh']))
save('hp_comparison.csv',hp)
traces={m:{r['id']:r['data'] for r in load(ev/m/'maximum-reference-trace.json')} for m in modes[:3]};allow=[];counts=collections.Counter()
for id,b in traces['default'].items():
 for m in traces:check('allowable not admitted',not traces[m][id]['statutoryAdmission']);check('gain state unresolved',not traces[m][id]['stateIdentity']['gainStateSourceResolved'])
 for m in ['scoped','diagnostic']:
  a=traces[m][id];check('allowable building same',a['buildingDemand']==b['buildingDemand']);check('allowable vs global',traces['scoped'][id]['heb']==traces['diagnostic'][id]['heb'])
  for x,y in zip(b['siblingStates'],a['siblingStates']):
   sid=x['stateIdentity']['id'];check('identity same',x['stateIdentity']==y['stateIdentity']);check('building same',x['buildingDemand']==y['buildingDemand']);changed=x['heb']!=y['heb'];counts[m+('_allowable' if sid.startswith('ALLOWABLE') else '_other')]+=changed
   if m=='scoped' and not sid.startswith('ALLOWABLE'):check('scoped no spill',not changed)
 target=[float(base[id,i]['expected_heb_kwh']) for i in range(1,13)]
 if b['heb'] and traces['scoped'][id]['heb']:
  old=max(abs(x-y) for x,y in zip(b['heb'],target));new=max(abs(x-y) for x,y in zip(traces['scoped'][id]['heb'],target));allow.append(dict(id=id,old=old,scoped=new,change=new-old))
save('allowable_comparison.csv',allow)
for f in ['e5d5b.json','e5d5b2.json','monthly_comparison.csv']:
 check('B2 exact '+f,sha(ev/'fresh-b2'/f)==sha(parent/'fresh-b2'/f))
for m in ['default','mode1']:
 for f in ['h5057-2-alpha32-production-results.json','h5058-2-alpha32-production-results.json']:check('B2 exact '+m+f,sha(ev/'fresh-b2'/m/f)==sha(parent/'fresh-b2'/m/f))
b2=load(ev/'fresh-b2/independent_audit.json');check('fresh B2 controls',b2['selected_pass']==672 and b2['frozen_h5057_cells']==672 and not b2['errors'])
summary=dict(checks=checks,errors=errors,distinct_census_modes=len(modes),executed_month_cells=len(modes)*1176,district_receipts=240,boiler_receipts=576,implied_aux_only_power=implied,zero_generation_above_target=lower,allowable_states=len(allow),allowable_change_counts=dict(counts),allowable_improved=sum(x['change']< -1e-8 for x in allow),allowable_worse=sum(x['change']>1e-8 for x in allow),frozen_h5057=672,frozen_h5058=672,production_admission='HOLD')
(ev/'independent_audit.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2));sys.exit(bool(errors))
