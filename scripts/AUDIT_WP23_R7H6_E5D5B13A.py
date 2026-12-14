#!/usr/bin/env python3
"""Independent gas carrier/seasonal reconciliation; no oracle inputs to forward solver."""
import calendar,csv,hashlib,json,math,re,subprocess,sys
from pathlib import Path
from collections import Counter
runs,sources,out,parent=map(Path,sys.argv[1:]);out.mkdir(parents=True,exist_ok=True)
M=[calendar.month_name[i].lower() for i in range(1,13)]
T={31:(52,53),32:(55,56),37:(70,71),38:(73,74)}
COMP=('dhw_gas','dhw_aux','rh_gas','rh_aux'); MET=('PEB','PEBnr','PEBr','CO2')
F=((1.1,1.43,1.1,1.43),(1.1,.43,1.1,.43),(0,1,0,1),(.201,.074,.201,.074))
counts=Counter(); source=[]; carrier=[]; annual=[]; monthly=[]; diff=[]; bounds=[]; controls=[]; refs=[]; regress=[]; sourcechecks=[]; boiler=[]; thermal=[]; invariance={}; certificates=[]
def check(k,b,context=None):
 if not b: raise AssertionError((k,context))
 counts[k]+=1
def eq(k,a,b,tol=1e-7):check(k,math.isclose(a,b,abs_tol=tol,rel_tol=1e-12),(a,b))
def v(o,k,i):return o[k][M[i]]
def dump(name,rows):
 with (out/name).open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def pages(fn):return subprocess.check_output(['pdftotext','-layout',str(sources/fn),'-'],text=True).split('\f')
def tables(fn):
 pg=pages(fn);result={}
 for t in sum((list(x) for x in T.values()),[]):
  pat=rf'Tabelle {t}\s+—\s+Ergebnisse';matches=[(i,p) for i,p in enumerate(pg,1) if re.search(pat,p)];check('unique original table',len(matches)==1,t)
  n,text=matches[0];block=re.split(pat,text,maxsplit=1)[1];block=re.split(r'(?:Tabelle \d+\s+—\s+Ergebnisse|Spezifische Werte|In Analogie)',block,maxsplit=1)[0]
  vals=[re.findall(r'\d+,\d{2}',l) for l in block.splitlines()];rows=[[float(x.replace(',','.')) for x in r] for r in vals if len(r)==9];check('four original indicator rows',len(rows)==4,t);result[t]=(n,rows)
 return result
orig={2025:tables('OENORM_H_5050-2_2025_10_15_de.pdf'),2026:tables('OENORM_H_5050-2_2026_11_01_de.pdf')}
root=Path(__file__).resolve().parents[1]
O=json.loads((root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json').read_text())
archived={int(v['tableNumber']):v for x in O['resultSets'] for v in x['tables'].values() if 'rows' in v}
for t in orig[2025]:
 for j,k in enumerate(('PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq')):
  for c,col in enumerate(('HEB_TW','HEB_TW_HE','HEB_RH','HEB_RH_HE','HEB','HHSB','BelEB','KEB','EEB')):
   eq('source edition agreement',orig[2025][t][1][j][c],orig[2026][t][1][j][c],1e-12);eq('immutable oracle cell agreement',orig[2025][t][1][j][c],archived[t]['rows'][k][col],1e-12)
   for year in orig:source.append(dict(edition=year,table=t,page=orig[year][t][0],metric=MET[j],column=col,value=orig[year][t][1][j][c]))
for year,fn in [(2019,'OENORM_H_5056-1_2019_01_15_de.pdf'),(2024,'OENORM_H_5056-1_2024_03_01_de.pdf'),(2025,'OENORM_H_5056-1_2025_10_15_de.pdf')]:
 pp=pages(fn); hit=[(i,' '.join(p.split())) for i,p in enumerate(pp,1) if 'Gas-Absorptions-Wärmepumpe' in p];check('unique gas normative paragraph',len(hit)==1,year);i,p=hit[0]
 for term in ('0,65','40','0,80','0,75'):
  check('historical coefficient token',term in p,(year,term));sourcechecks.append(dict(file=fn,page=i,term=term))
for year in (2025,2026):
 pp=pages(f'OENORM_H_5050-2_{year}_'+('10_15' if year==2025 else '11_01')+'_de.pdf')
 for t in (57,75):
  pat=rf'Tabelle {t}\s+—\s+Ergebnisse'; hit=[(i,p) for i,p in enumerate(pp,1) if re.search(pat,p)];check('certificate original table',len(hit)==1,t);i,p=hit[0];block=re.split(pat,p,maxsplit=1)[1];block=re.split(r'Tabelle \d+\s+—\s+Ergebnisse',block,maxsplit=1)[0];m=re.search(r'EEBRK,zul\s+(\d+,\d{2})',block);check('certificate original EEBzul',m is not None and m[1]=='49,88',(year,t));certificates.append(dict(edition=year,table=t,page=i,EEBzul=49.88))
pp=pages('OENORM_H_5056-2_2025_10_15_de.pdf');p=' '.join(' '.join(pp[33:36]).split())
for term in ('220,00 kW','Gas-Absorptions-Wärmepumpe','RH-Wärmepumpe, monovalent','Flächenheizung','Heizkörper (40 °C/30 °C)','ohne Zirkulation','dezentral'):
 check('original Table20 equipment',term in p,term);sourcechecks.append(dict(file='OENORM_H_5056-2_2025_10_15_de.pdf',page='34–36',term=term))
def limits(t,area,c):
 rows=orig[2026][t][1];lo=0;hi=math.inf
 for j in range(4):
  f=F[j][c];r=rows[j][c]
  if f:lo=max(lo,(r-.005)*area/f);hi=min(hi,(r+.005)*area/f)
  else:check('zero-factor target',abs(r)<=.005,(t,c,j))
 check('nonempty indicator interval',lo<=hi,(t,c,lo,hi));return lo,hi
modes=('gas-fan-loss','gas-fan-direct','gas-fan-rated-loss','gas-fan-rated-direct','gas-fan-reference-loss','gas-fan-reference-direct','gas-loss','gas-direct')
for mode in modes:
 isref=mode in ('gas-loss','gas-direct');ratio=.65 if mode.endswith('direct') else 1.25
 trace=json.loads((runs/mode/('maximum-reference-trace.json' if isref else 'service-balance-trace.json')).read_text());check('expected vectors',len(trace)==(2 if isref else 4),mode)
 arows={x['id']:x for x in csv.DictReader((runs/mode/'H5056_2_FINAL_RECERTIFICATION_113.csv').open())};mr={(x['id'],int(x['month'])):x for x in csv.DictReader((runs/mode/'H5056_2_MONTHLY_1356.csv').open())}
 for x in trace:
  ident=x['id'];d=x['data']; t=x['table']; r=arows[ident]; check('held case',r['production_execution_allowed']=='false' and r['classification']=='SOURCE_GAP' and not d['statutoryAdmission']);z=d['reference']['heating']['zones'][0] if isref else d['zone'];area=d['reference']['scenario']['grossFloorAreaSquareMetres'] if isref else d['area']; l=z['ledger'];local=[];site='REAL_SITE' in ident
  for i in range(12):
   bm=z['finalBalance']['serviceBalanceMonths'][i];ax=z['auxiliaryEnergy']['months'][i];h=bm['requiredHeating'];w=bm['requiredDhw'];gh=ratio*h;gw=ratio*w;ha=v(l,'auxiliaryEnergyHeating',i);wa=v(l,'auxiliaryEnergyDhw',i);fan=v(l,'ventilationFanAuxiliaryElectricity',i)
   for a,k in [(gh,'generationFinalEnergyGaseousHeating'),(gw,'generationFinalEnergyGaseousDhw'),(.4*h,'heatPumpEnvironmentalYieldHeating'),(.4*w,'heatPumpEnvironmentalYieldDhw'),((ratio-.6)*h,'heatingGenerationLosses'),((ratio-.6)*w,'dhwGenerationLosses'),(0,'generationFinalEnergyElectricityHeating'),(0,'generationFinalEnergyElectricityDhw')]:eq(k,a,v(l,k,i))
   eq('heating first law',gh+.4*h,h+v(l,'heatingGenerationLosses',i));eq('DHW first law',gw+.4*w,w+v(l,'dhwGenerationLosses',i));eq('Eq243 runtime',ax['heatingRuntimeHours'],h/ax['heatingRuntimePowerTotalKilowatts']);eq('Eq243 pump',ax['heatingHydronicDistributionAuxiliaryKilowattHours'],ax['heatingRuntimeHours']*ax['heatingPumpPowerKilowatts']);eq('Eq227/228 charge',wa,.001*(44+.076*.8*area)*2.5*bm['usefulDhw']/ax['dhwChargingPowerKilowatts']);eq('fan once',ha,ax['heatingTotalAuxiliaryKilowattHours']+fan)
   if 'rated' in mode:eq('declared 220 kW runtime rating',ax['heatingRuntimePowerTotalKilowatts'],220)
   if not isref:
    key=(ident,i);state=(h,w,bm['usefulDhw'],v(z['dhwLosses'],'emissionLosses',i),v(z['dhwLosses'],'distributionLosses',i),v(z['dhwLosses'],'storageLosses',i))
    if key in invariance:
     for old,new in zip(invariance[key],state):eq('gas alternatives thermal input invariance',old,new)
    else:invariance[key]=state
    if mode=='gas-fan-loss':thermal.append(dict(id=ident,month=i+1,useful_dhw=bm['usefulDhw'],emission_loss=state[3],distribution_loss=state[4],storage_loss=state[5],required_dhw=w))
    if d.get('b12GFan'):
     fanr=d['b12GFan'];power=fanr['flow']*(fanr['supplySFP']+fanr['extractSFP'])/3600000;eq('B12G fan independent',fan,power*fanr['dailyHours']*fanr['usageDays'][i]*fanr['heatingDays'][i]/fanr['calendarDays'][i])
    if d.get('b12XFan'):
     fanr=d['b12XFan'];power=fanr['volume']*fanr['ach']*(fanr['supplySfp']+fanr['extractSfp'])/3600000;eq('B12X fan independent',fan,power*fanr['dailyHours']*fanr['usage'][i]*fanr['days'][i]/fanr['calendar'][i])
    report=d['b12Z'];check('native gas projection scope',not report['statutoryAdmission'] and [q['carrier'] for q in report['service']]==['GaseousFossil','Electricity','GaseousFossil','Electricity']); vals=[gw,wa,gh,ha]
    for c,q in enumerate(report['service']):
     eq('native service energy',q['energy'][i],vals[c])
     for j,k in enumerate(('peb','peBnr','peBr','cO2')):eq('native conversion',q[k][i],vals[c]*F[j][c])
    for j,k in enumerate(('peb','peBnr','peBr','cO2')):eq('native scenario conservation',report['scenario'][k][i],sum(vals[c]*F[j][c] for c in range(4)))
    eq('native auxiliary provenance',sum(q['energy'][i] for q in report['native']),wa+ha)
    eq('native EEB',report['scenario']['eeb'][i],gw+wa+gh+ha)
   else:
    sc=d['reference']['scenario'];hh=v(sc,'householdOrOperationalElectricity',i);eq('reference EEB',v(sc,'finalEnergyDemand',i),gw+wa+gh+ha+hh)
    for j,k in enumerate(('primaryEnergyDemand','primaryEnergyNonRenewable','primaryEnergyRenewable','carbonDioxideEquivalentKilograms')):eq('reference conversion',v(sc,k,i),(gw+gh)*F[j][0]+(wa+ha+hh)*F[j][1])
   heb=gw+wa+gh+ha;rr=mr[ident,i+1];target=float(rr['expected_heb_kwh']);eq('monthly HEB',heb,float(rr['actual_heb_kwh']));eq('monthly residual',heb-target,float(rr['delta_kwh']));eq('zone HEB',heb,v(z,'heatingEnergyDemandKilowattHours',i))
   rec=dict(mode=mode,id=ident,month=i+1,required_dhw=w,required_rh=h,dhw_gas=gw,dhw_aux=wa,rh_gas=gh,rh_aux=ha,fan=fan,days=bm['heatingDays'],pump_kw=ax['heatingPumpPowerKilowatts'],rating=ax['heatingRuntimePowerTotalKilowatts'],pump=ax['heatingHydronicDistributionAuxiliaryKilowattHours'],heb=heb,target=target,delta=heb-target);local.append(rec);monthly.append(rec)
  sums={k:sum(q[k] for q in local) for k in (*COMP,'required_dhw','required_rh','fan','heb','target','days','pump')};eq('annual HEB',sums['heb']/area,float(r['actual_annual_specific']));annual.append(dict(mode=mode,id=ident,area=area,specific=sums['heb']/area,official=float(r['official_annual_specific']),rmse=math.sqrt(sum(q['delta']**2 for q in local)/12),monthly_pass=sum(abs(q['delta'])<=.00501 for q in local),**sums))
  if isref:
   sc=d['reference']['scenario'];cert=next(y['tables']['certificate'] for y in O['resultSets'] if y['combination']==str(20 if t==32 else 26));target=next(q['value'] for q in cert['metrics'] if q['quantity']=='EEBRK,zul');refs.append(dict(mode=mode,id=ident,eeb=sc['finalEnergyKilowattHoursPerSquareMetreYear'],official_eeb=target,heb=sums['heb']/area));continue
  ht=T[t][int(site)];intervals=[limits(ht,area,c) for c in range(4)];check('source HEB aggregate overlap',sum(q[0] for q in intervals)<=sums['target']+.06 and sum(q[1] for q in intervals)>=sums['target']-.06)
  for c,k in enumerate(COMP):
   lo,hi=intervals[c];actual=sums[k];req=sums['required_dhw' if c==0 else 'required_rh'] if c in (0,2) else None
   carrier.append(dict(mode=mode,id=ident,table=ht,component=k,actual=actual,lower=lo,upper=hi,delta_mid=actual-(lo+hi)/2,interval_pass=lo<=actual<=hi,required_heat=req,necessary_ratio_low=lo/req if req else '',necessary_ratio_high=hi/req if req else ''))
  if mode=='gas-fan-loss':
   full=sum(q['days']*24*q['pump_kw'] for q in local);reflo,refhi=intervals[3];fixedfan=sums['fan'];bounds.append(dict(id=ident,heating_days=sums['days'],actual_hydronic=sums['pump'],fan=fixedfan,full_calendar_hydronic_upper=full,total_upper=full+fixedfan,reference_low=reflo,reference_high=refhi,remaining_minimum=max(0,reflo-full-fixedfan)))
for mode in modes[:6]:
 for t in (32,38):
  for k in COMP:
   a,b=sorted([q for q in carrier if q['mode']==mode and q['id'].startswith(f'T{t}-') and q['component']==k],key=lambda q:'REAL_SITE' in q['id']);diff.append(dict(mode=mode,table=t,component=k,actual_SK_minus_RK=b['actual']-a['actual'],reference_low=b['lower']-a['upper'],reference_high=b['upper']-a['lower']))
area=annual[0]['area']
for t in T:
 for c,k in enumerate(COMP):
  a,b=[limits(i,area,c) for i in T[t]];controls.append(dict(table=t,component=k,RK_low=a[0],RK_high=a[1],SK_low=b[0],SK_high=b[1],difference_low=b[0]-a[1],difference_high=b[1]-a[0]))
# Fresh conventional neighboring boiler controls: same independently reconstructed carrier intervals.
control=json.loads((runs/'boiler-control'/'service-balance-trace.json').read_text());check('four fresh control vectors',len(control)==4)
for x in control:
 ident=x['id'];t=x['table'];d=x['data'];a=d['area'];site='REAL_SITE' in ident;ht=T[t][int(site)];months=d['months'];targets={(q['id'],int(q['month'])):q for q in csv.DictReader((runs/'boiler-control'/'H5056_2_MONTHLY_1356.csv').open())}
 for i,m in enumerate(months,1):
  eq('boiler carrier sum',m['heb'],sum(m[k] for k in ('dhwComponent','auxDhw','heatingComponent','auxHeating')));eq('boiler receipt comparison',m['heb'],float(targets[ident,i]['actual_heb_kwh']));check('boiler monthly oracle agreement',abs(m['heb']-float(targets[ident,i]['expected_heb_kwh']))<=.00501)
 for c,k in enumerate(('dhwComponent','auxDhw','heatingComponent','auxHeating')):
  actual=sum(m[k] for m in months);lo,hi=limits(ht,a,c);boiler.append(dict(id=ident,component=COMP[c],actual=actual,lower=lo,upper=hi,interval_pass=lo<=actual<=hi))
# Verify source-independent invariance of all DHW thermal components across RK/SK for gas.
for t in (32,38):
 for i in range(1,13):
  a,b=sorted([q for q in thermal if q['id'].startswith(f'T{t}-') and q['month']==i],key=lambda q:'REAL_SITE' in q['id'])
  for k in ('useful_dhw','emission_loss','distribution_loss','storage_loss','required_dhw'):eq('gas DHW climate invariance',a[k],b[k])
# No one gas ratio can satisfy both services with the frozen compiled thermal loads.
for row in annual:
 if row['mode']!='gas-fan-loss':continue
 a,b=[q for q in carrier if q['mode']==row['mode'] and q['id']==row['id'] and q['component'] in ('dhw_gas','rh_gas')];check('disjoint frozen service ratio intervals',max(a['necessary_ratio_low'],b['necessary_ratio_low'])>min(a['necessary_ratio_high'],b['necessary_ratio_high']),row['id'])
# Reference runs should preserve the last B12T reference outputs; district control uses B12Z.
for mode in ('gas-loss','gas-direct','printed'):
 for name in ('H5056_2_FINAL_RECERTIFICATION_113.csv','H5056_2_MONTHLY_1356.csv'):
  old=(parent/'printed'/name) if mode=='printed' else (parent/'reference-parent'/mode/name);new=runs/mode/name;check('baseline CSV byte identity',old.read_bytes()==new.read_bytes(),(mode,name));regress.append(dict(mode=mode,file=name,rows=len(list(csv.DictReader(new.open()))),byte_identical=True))
for name in ('H5056_2_FINAL_RECERTIFICATION_113.csv','H5056_2_MONTHLY_1356.csv'):
 a=list(csv.DictReader((runs/'boiler-control'/name).open()));b=[q for q in csv.DictReader((parent/'boiler-control'/name).open()) if q['id'] in {v['id'] for v in a}];check('boiler parent record equality',a==b,name);regress.append(dict(mode='boiler-control',file=name,rows=len(a),byte_identical=False))
for n,data in [('boiler-control-carriers',boiler),('dhw-thermal-invariance',thermal),('original-certificates',certificates),('source-cells',source),('source-checks',sourcechecks),('monthly-ledger',monthly),('annual-comparison',annual),('carrier-intervals',carrier),('climate-differential',diff),('auxiliary-feasibility',bounds),('cross-technology-controls',controls),('reference-eeb',refs),('regression',regress)]:dump(n+'.csv',data)
summary=dict(assertions=sum(counts.values()),groups=dict(counts),monthly_states=len(monthly),annual_vectors=len(annual),boiler_control_checks=len(boiler),boiler_control_pass=sum(q['interval_pass'] for q in boiler),carrier_checks=len(carrier),carrier_pass=sum(q['interval_pass'] for q in carrier),monthly_pass=sum(q['monthly_pass'] for q in annual),original_unique_numeric_cells=len(source)//2,regression_records=sum(q['rows'] for q in regress),reference_eeb=refs,source_hashes={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(sources.glob('*.pdf')) if '5050-2' in p.name or '5056-' in p.name});(out/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
