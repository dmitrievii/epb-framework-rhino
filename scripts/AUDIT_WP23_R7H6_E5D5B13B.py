#!/usr/bin/env python3
"""Independent gas net-expenditure and matched service-boundary reconciliation; no oracle inputs to forward solver."""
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
# Additional original source inspection: only candidate applicability, not reference fitting.
pp=pages('OENORM_H_5056-1_2025_10_15_de.pdf')
for page,terms in [(39,('Tabelle 13','1,75','2,50','250','Tabelle 14','0,66','Tabelle 16','60 °C')),(40,('Gleichung (38)','Umw,WP,TW')),(50,('Gleichung (74)','Umw,WP,H'))]:
 p=' '.join(pp[page-1].split())
 for term in terms:
  check('B13B original source token',term in p,(page,term));sourcechecks.append(dict(file='OENORM_H_5056-1_2025_10_15_de.pdf',page=page,term=term))
modes=('gas-fan-loss','gas-fan-direct','gas-fan-net','gas-fan-hpstore-direct','gas-fan-hpstore-net')
by={}; summer=[]; summerdiff=[]; matched=[]; matchedannual=[]; structural=[]; storageeffects=[]
for mode in modes:
 ratio=.65 if mode.endswith('direct') else .99 if mode.endswith('net') else 1.25
 trace=json.loads((runs/mode/'service-balance-trace.json').read_text());check('four actual gas vectors',len(trace)==4,mode)
 arows={q['id']:q for q in csv.DictReader((runs/mode/'H5056_2_FINAL_RECERTIFICATION_113.csv').open())};mr={(q['id'],int(q['month'])):q for q in csv.DictReader((runs/mode/'H5056_2_MONTHLY_1356.csv').open())}
 for x in trace:
  ident=x['id'];t=x['table'];d=x['data'];z=d['zone'];l=z['ledger'];dh=z['dhwLosses'];balance=z['finalBalance'];area=d['area'];site='REAL_SITE' in ident;ht=T[t][int(site)];rr=arows[ident];local=[]
  check('statutory hold',not d['statutoryAdmission'] and not z['completeHeatingEnergyDemandCalculated'] and not z['validationCaseNumericallyAccepted'] and rr['production_execution_allowed']=='false',ident)
  bf=.8*2944.59;vol=2.5*.8*area if 'hpstore' in mode else bf*1.75;daily=.4+.2*vol**.4;pipe=23+37*(1-math.exp(-bf/1550));
  for k,val in [('referenceFloorAreaPerSystemSquareMetres',bf),('storageVolumePerSystemLitres',vol),('storageDailyStandbyLossPerSystemKilowattHours',daily),('storageMeanTemperatureCelsius',60),('storageConnectionLossPerSystemWattsPerKelvin',.66),('distributionLengthPerSystemMetres',7+.013*bf),('riserLengthPerSystemMetres',.05*bf),('branchLengthPerSystemMetres',.2*bf),('distributionPipeHeatEmissionWattsPerMetreKelvin',.2),('riserPipeHeatEmissionWattsPerMetreKelvin',.2),('distributionEquivalentLengthFactor',1.5),('riserEquivalentLengthFactor',1.25),('branchTemperatureChangeLossWattsPerMetre',1)]:eq('DHW equipment arithmetic',dh[k],val)
  if 'hpstore' in mode:check('volume candidate not source closed',not dh['sourceClosed'],ident)
  for i,bm in enumerate(balance['serviceBalanceMonths']):
   days=calendar.monthrange(2025,i+1)[1];hours=days*24; ax=z['auxiliaryEnergy']['months'][i];h=bm['requiredHeating'];w=bm['requiredDhw'];gh=ratio*h;gw=ratio*w;ha=v(l,'auxiliaryEnergyHeating',i);wa=v(l,'auxiliaryEnergyDhw',i);fan=v(l,'ventilationFanAuxiliaryElectricity',i)
   emit=.083*bf*hours/1000;branch=.2*bf*hours/1000;cond=(pipe-20)*.2*(1.5*(7+.013*bf)+1.25*.05*bf)*hours/1000;store=(daily/(24*45)+.66/1000)*40*hours
   for k,val in [('meanPipeTemperatureCelsius',pipe),('emissionLosses',emit),('branchTemperatureChangeLosses',branch),('conditionedDistributionLosses',cond),('unconditionedDistributionLosses',0),('distributionLosses',cond+branch),('storageLosses',store),('conditionedStorageLosses',store),('unconditionedStorageLosses',0),('recoverableLosses',emit+cond+branch+store)]:eq('independent DHW '+k,v(dh,k,i),val)
   eq('useful DHW',bm['usefulDhw'],area*.028*days);eq('Eq38 gross pre-environment',w,bm['usefulDhw']+emit+cond+branch+store);eq('preliminary gain replacement',bm['preBalanceDhwRecovery'],emit+cond+branch+store);eq('final gain consistency',bm['finalDhwRecovery'],emit+cond+branch+store)
   recH=v(balance,'recoverableHeatingLossesKilowattHours',i);f=bm['heatingFraction'];ql=max(0,bm['signedHeatTransfer'])*f;qg=max(0,bm['baseGains'])*f;gains=qg+recH+bm['finalDhwRecovery'];eta=bm['utilization'];
   eq('Eq74 gross pre-environment',h,max(0,ql+v(l,'heatingEmissionLosses',i)+v(l,'heatingDistributionLosses',i)+v(l,'heatingStorageLosses',i)-eta*gains))
   for k,val in [('generationFinalEnergyGaseousHeating',gh),('generationFinalEnergyGaseousDhw',gw),('heatingGenerationLosses',(ratio-.6)*h),('dhwGenerationLosses',(ratio-.6)*w),('heatPumpEnvironmentalYieldHeating',.4*h),('heatPumpEnvironmentalYieldDhw',.4*w)]:eq('independent gas '+k,v(l,k,i),val)
   eq('heating first law',gh+.4*h,h+v(l,'heatingGenerationLosses',i));eq('DHW first law',gw+.4*w,w+v(l,'dhwGenerationLosses',i))
   eq('Eq243 runtime',ax['heatingRuntimeHours'],h/ax['heatingRuntimePowerTotalKilowatts']);eq('Eq243 electricity',ax['heatingHydronicDistributionAuxiliaryKilowattHours'],ax['heatingRuntimeHours']*ax['heatingPumpPowerKilowatts']);eq('Eq227/228 charge',wa,.001*(44+.076*.8*area)*2.5*bm['usefulDhw']/ax['dhwChargingPowerKilowatts']);eq('fan once',ha,ax['heatingTotalAuxiliaryKilowattHours']+fan)
   report=d['b12Z'];check('native service scope',not report['statutoryAdmission']);vals=[gw,wa,gh,ha]
   for c,q in enumerate(report['service']):
    eq('native service energy',q['energy'][i],vals[c])
    for j,k in enumerate(('peb','peBnr','peBr','cO2')):eq('native conversion',q[k][i],vals[c]*F[j][c])
   for j,k in enumerate(('peb','peBnr','peBr','cO2')):eq('native conservation',report['scenario'][k][i],sum(vals[c]*F[j][c] for c in range(4)))
   eq('native auxiliary provenance',sum(q['energy'][i] for q in report['native']),wa+ha);heb=sum(vals);eq('HEB',heb,v(z,'heatingEnergyDemandKilowattHours',i));eq('native EEB',heb,report['scenario']['eeb'][i]);target=float(mr[ident,i+1]['expected_heb_kwh']);eq('census HEB',heb,float(mr[ident,i+1]['actual_heb_kwh']));
   rec=dict(mode=mode,id=ident,month=i+1,calendar_days=days,required_rh=h,required_dhw=w,dhw_gas=gw,rh_gas=gh,dhw_aux=wa,rh_aux=ha,fan=fan,dhw_emission=emit,dhw_distribution=cond+branch,dhw_storage=store,pre_recovery=bm['preBalanceDhwRecovery'],final_recovery=bm['finalDhwRecovery'],rh_emission=v(l,'heatingEmissionLosses',i),rh_distribution=v(l,'heatingDistributionLosses',i),signed_transfer=bm['signedHeatTransfer'],base_gains=bm['baseGains'],numerical_parameter=bm['numericalParameter'],heating_fraction=f,heb=heb,target=target,delta=heb-target);local.append(rec);monthly.append(rec)
  by[mode,ident]=local
  sums={k:sum(q[k] for q in local) for k in (*COMP,'required_dhw','required_rh','fan','heb','target','dhw_emission','dhw_distribution','dhw_storage','pre_recovery','final_recovery','rh_emission','rh_distribution','heating_fraction')};eq('annual HEB',sums['heb']/area,float(rr['actual_annual_specific']));annual.append(dict(mode=mode,id=ident,area=area,storage_volume=vol,fuel_ratio=ratio,specific=sums['heb']/area,official=float(rr['official_annual_specific']),rmse=math.sqrt(sum(q['delta']**2 for q in local)/12),monthly_pass=sum(abs(q['delta'])<=.00501 for q in local),**sums))
  ints=[limits(ht,area,c) for c in range(4)];check('annual source overlap',sum(q[0] for q in ints)<=sums['target']+.06 and sum(q[1] for q in ints)>=sums['target']-.06)
  for c,k in enumerate(COMP):
   lo,hi=ints[c];a=sums[k];req=sums['required_dhw' if c==0 else 'required_rh'] if c in (0,2) else None
   carrier.append(dict(mode=mode,id=ident,component=k,actual=a,lower=lo,upper=hi,interval_pass=lo<=a<=hi,required_heat=req,necessary_heat_low=lo/ratio if req else '',necessary_heat_high=hi/ratio if req else '',heat_delta_low=lo/ratio-req if req else '',heat_delta_high=hi/ratio-req if req else ''))
# Independently verify unchanged baselines, original source control, and matched thermal input equality.
for mode in ('gas-fan-loss','gas-fan-direct','boiler-control'):
 for name in ('H5056_2_FINAL_RECERTIFICATION_113.csv','H5056_2_MONTHLY_1356.csv'):
  a=runs/mode/name;b=parent/mode/name;check('baseline CSV byte identity',a.read_bytes()==b.read_bytes(),(mode,name));regress.append(dict(mode=mode,file=name,rows=len(list(csv.DictReader(a.open()))),byte_identical=True))
for x in json.loads((runs/'boiler-control'/'service-balance-trace.json').read_text()):
 ident=x['id'];t=x['table'];d=x['data'];area=d['area'];site='REAL_SITE' in ident;ht=T[t][int(site)];hpident=ident.replace('T31','T32').replace('T37','T38');months=d['months'];local=[];mr={(q['id'],int(q['month'])):q for q in csv.DictReader((runs/'boiler-control'/'H5056_2_MONTHLY_1356.csv').open())}
 for i,m in enumerate(months):
  bm=m['balance'];hp=by['gas-fan-net',hpident][i];eq('matched building transfer',bm['signedHeatTransfer'],hp['signed_transfer']);eq('matched base gains',bm['baseGains'],hp['base_gains']);eq('matched numerical parameter',bm['numericalParameter'],hp['numerical_parameter']);eq('matched useful DHW',bm['usefulDhw'],area*.028*hp['calendar_days']);eq('boiler carrier sum',m['heb'],sum(m[k] for k in ('dhwComponent','auxDhw','heatingComponent','auxHeating')));check('boiler monthly oracle',abs(m['heb']-float(mr[ident,i+1]['expected_heb_kwh']))<=.00501)
  rec=dict(boiler=ident,hp=hpident,month=i+1,boiler_qh=bm['requiredHeating'],hp_qh=hp['required_rh'],boiler_qtw=bm['requiredDhw'],hp_qtw=hp['required_dhw'],boiler_dhw_distribution=m['dhwDistribution'],hp_dhw_distribution=hp['dhw_distribution'],boiler_dhw_storage=m['dhwStorage'],hp_dhw_storage=hp['dhw_storage'],boiler_recoverable=bm['finalDhwRecovery'],hp_recoverable=hp['final_recovery'],boiler_rh_distribution=m['heatingDistribution'],hp_rh_distribution=hp['rh_distribution'],boiler_rh_emission=m['heatingEmission'],hp_rh_emission=hp['rh_emission'],boiler_rh_aux=m['auxHeating'],hp_rh_aux=hp['rh_aux'],boiler_dhw_aux=m['auxDhw'],hp_dhw_aux=hp['dhw_aux'],boiler_fh=bm['heatingFraction'],hp_fh=hp['heating_fraction']);local.append(rec);matched.append(rec)
 matchedannual.append(dict(boiler=ident,hp=hpident,**{k:sum(q[k] for q in local) for k in local[0] if k not in ('boiler','hp','month')}))
 for c,k in enumerate(('dhwComponent','auxDhw','heatingComponent','auxHeating')):
  actual=sum(m[k] for m in months);lo,hi=limits(ht,area,c);check('boiler carrier match',lo<=actual<=hi);boiler.append(dict(id=ident,component=COMP[c],actual=actual,lower=lo,upper=hi,interval_pass=True))
# No allocation of reference monthly carrier quantities is assumed. The directly published HEB is the bound.
for mode in modes:
 for t in (32,38):
  ids=[f'T{t}-F1-REAL_REFERENCE',f'T{t}-F3-REAL_SITE'];a,b=[by[mode,q] for q in ids]
  for i in range(12):
   for k in ('dhw_emission','dhw_distribution','dhw_storage','required_dhw','dhw_gas','dhw_aux'):eq('DHW climate invariance',a[i][k],b[i][k])
  for i in (5,6,7):
   for q in (a[i],b[i]):
    eq('summer RH heat zero',q['required_rh'],0);eq('summer RH aux zero',q['rh_aux'],0);summer.append(dict(**q))
   eq('summer HEB climate invariance',a[i]['heb'],b[i]['heb']);dref=b[i]['target']-a[i]['target'];check('nonoverlapping summer climate target intervals',dref>.01)
   summerdiff.append(dict(mode=mode,table=t,month=i+1,actual_rk=a[i]['heb'],actual_sk=b[i]['heb'],reference_rk=a[i]['target'],reference_sk=b[i]['target'],difference_min=dref-.01,difference_max=dref+.01,minimum_max_absolute_residual=(dref-.01)/2))
  for q in (a,b):
   eq('equal-length July August HEB',q[6]['heb'],q[7]['heb']);gap=abs(q[6]['target']-q[7]['target']);check('nonoverlapping July August target intervals',gap>.01)
   structural.append(dict(mode=mode,id=q[0]['id'],constraint='July/Aug equal 31 days',target_gap=gap,minimum_max_absolute_residual=(gap-.01)/2))
  aa,bb=[next(q for q in annual if q['mode']==mode and q['id']==ident) for ident in ids];ic=[next(q for q in carrier if q['mode']==mode and q['id']==ident and q['component']=='dhw_gas') for ident in ids];gap=ic[1]['lower']-ic[0]['upper'];check('annual climate reference intervals disjoint',gap>0)
  diff.append(dict(mode=mode,table=t,actual_SK_minus_RK=bb['dhw_gas']-aa['dhw_gas'],reference_low=gap,reference_high=ic[1]['upper']-ic[0]['lower'],minimum_max_absolute_residual=gap/2))
 for climate in ('F1-REAL_REFERENCE','F3-REAL_SITE'):
  a,b=[by[mode,f'T{t}-{climate}'] for t in (32,38)]
  for i in (5,6,7):
   eq('summer variant invariance',a[i]['heb'],b[i]['heb']);gap=abs(a[i]['target']-b[i]['target']);check('summer variant target intervals disjoint',gap>.01)
   structural.append(dict(mode=mode,id=climate+' month '+str(i+1),constraint='T32/T38 summer identical calculated equipment',target_gap=gap,minimum_max_absolute_residual=(gap-.01)/2))
for ident in {q['id'] for q in annual}:
 for mode in ('direct','net'):
  a,b=[next(q for q in annual if q['mode']==m and q['id']==ident) for m in ('gas-fan-'+mode,'gas-fan-hpstore-'+mode)];eq('volume change preserves DHW auxiliary',a['dhw_aux'],b['dhw_aux']);eq('DHW storage difference sole DHW thermal change',b['required_dhw']-a['required_dhw'],b['dhw_storage']-a['dhw_storage']);storageeffects.append(dict(id=ident,fuel_mode=mode,volume_before=a['storage_volume'],volume_after=b['storage_volume'],dhw_storage_increase=b['dhw_storage']-a['dhw_storage'],rh_required_change=b['required_rh']-a['required_rh'],dhw_fuel_change=b['dhw_gas']-a['dhw_gas'],annual_heb_change=b['heb']-a['heb']))
# Sort deterministically even under different hash seeds.
storageeffects.sort(key=lambda q:(q['id'],q['fuel_mode']))
for n,data in [('source-cells',source),('source-checks',sourcechecks),('monthly-ledger',monthly),('annual-comparison',annual),('carrier-intervals',carrier),('matched-boiler-hp-months',matched),('matched-boiler-hp-annual',matchedannual),('boiler-control-carriers',boiler),('summer-months',summer),('summer-climate-constraints',summerdiff),('structural-constraints',structural),('climate-differential',diff),('storage-effects',storageeffects),('regression',regress)]:dump(n+'.csv',data)
summary=dict(assertions=sum(counts.values()),groups=dict(counts),gas_monthly_states=len(monthly),gas_vectors=len(annual),gas_carrier_checks=len(carrier),gas_carrier_pass=sum(q['interval_pass'] for q in carrier),gas_monthly_pass=sum(q['monthly_pass'] for q in annual),boiler_carrier_pass=len(boiler),boiler_monthly_pass=len(matched),regression_records=sum(q['rows'] for q in regress),source_cells_unique=len(source)//2,source_hashes={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(sources.glob('*.pdf')) if '5050-2' in p.name or '5056-' in p.name});(out/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
