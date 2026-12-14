#!/usr/bin/env python3
"""Independent B5 receipts audit. No reference values are supplied to calculation operators."""
import csv,json,math,pathlib,sys,hashlib
p,prior=map(pathlib.Path,sys.argv[1:3]); modes=['default','b5-local-heating','b5-local-dhw','b5-local-both','b4-hp-double-both','calendar-fw-both-pipes-full-fraction'];checks=0; residential=[]; design=[];hp=[]
def check(ok,msg):
 global checks
 checks+=1
 if not ok: raise AssertionError(msg)
def near(a,b,msg):check(math.isfinite(a) and math.isfinite(b) and abs(a-b)<=1e-8*max(1,abs(b)),(msg,a,b))
def readcsv(f):return list(csv.DictReader(f.open()))
def same(a,b):check(a.read_bytes()==b.read_bytes(),f'byte identity {a} {b}')
def write(name,rows):
 with (p/name).open('w') as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
base=p/'final-default'; monthly='H5056_2_MONTHLY_1356.csv'; census='H5056_2_FINAL_RECERTIFICATION_113.csv'
for mode in modes:
 folder=p/('final-'+mode);check((p/('final-'+mode+'.exit')).read_text().strip()=='2','census hold exit');c=readcsv(folder/census);m=readcsv(folder/monthly)
 check(len(c)==113 and len({x['id'] for x in c})==113,'113 unique cases');check(len(m)==1356 and len({(x['id'],x['month']) for x in m})==1356,'monthly coverage');check(sum(bool(x['actual_annual_specific']) for x in c)==98,'98 executable');check(not any(x['classification']=='SOURCE_EXACT_PASS' for x in c),'no false admission');
 refs={(x['id'],int(x['month'])):float(x['expected_heb_kwh']) for x in m}; actual={(x['id'],int(x['month'])):float(x['actual_heb_kwh']) for x in m if x['actual_heb_kwh']};check(len(actual)==1176,'executed cells')
 for x in m:
  if x['actual_heb_kwh']:near(float(x['actual_heb_kwh'])-float(x['expected_heb_kwh']),float(x['delta_kwh']),'delta')
 receipts=json.loads((folder/'b5-boundary-trace.json').read_text());check(len(receipts)==10,'10 branches');
 for row in receipts:
  id=row['id']; t=row['table']; d=row['data']
  if t in (29,35):
   n=d['dwellingCount'];a=d['unitBf'];check(n==36 and d['equipmentCount']==36 and not d['admitted'],'count and gate');near(d['unitBgf']*n,d['wholeBgf'],'BGF');near(a*n,d['wholeBf'],'BF');near(d['unitBgf'],81.79405,'Table15 rounding')
   for k,v in dict(heatingDistributionLength=7.5+.048*a,heatingRiserLength=.10*a,heatingBranchLength=.70*a,dhwDistributionLength=7+.013*a,dhwRiserLength=.05*a,dhwBranchLength=.20*a).items():near(d[k],v,k)
  elif t in (43,44):
   ds=d['design'];lv=.34*ds['effectiveVolumeM3']*ds['hygienicRatePerHour'];near(ds['grossHygienicVentilationWK'],lv,'hygienic conductance');near(ds['grossHygienicPowerKW'],(ds['transmissionWK']+lv)*(ds['indoorC']-ds['designOutdoorC'])/1000,'Eq76 gross');near(ds['effectiveProxyPowerKW'],(ds['transmissionWK']+ds['effectiveJanuaryVentilationWK'])*(ds['indoorC']-ds['designOutdoorC'])/1000,'Eq76 proxy');check(not ds['admitted'],'design gate')
   for mm in d['months']:
    x=mm['input'];month=mm['month'];circ=.001*(27+.011*x['referenceAreaM2'])*24*x['calendarDays'];
    for policy,r in mm['receipts'].items():
     q=x['usefulDhwKWh'];runtime=2.5*q/r['exchangerPowerKW'];wt=.005*(44+.076*x['referenceAreaM2'])*runtime;credit=.5*(wt+circ);inlet=q+x['emissionKWh']+x['distributionKWh']+x['storageKWh']-credit;loss=.02*inlet;heb=x['heatingComponentKWh']+inlet+loss+x['heatingAuxKWh']+wt+circ
     for k,v in dict(circulationAuxKWh=circ,exchangerRuntimeHours=runtime,exchangerAuxKWh=wt,auxiliaryHeatCreditKWh=credit,requiredDhwKWh=inlet,generationLossKWh=loss,hebKWh=heb).items():near(r[k],v,k)
     check(not r['admitted'],'district gate');
     if policy=='Eq44_DHW':near(heb,actual[id,month],'baseline')
     if mode=='calendar-fw-both-pipes-full-fraction':design.append(dict(id=id,month=month,policy=policy,power_kw=r['exchangerPowerKW'],actual_kwh=heb,reference_kwh=refs[id,month],delta_kwh=heb-refs[id,month]))
  elif t==46:
   for mm in d['months']:
    month=mm['month'];r=mm['receipt'];near(r['requiredHeatingKWh'],r['electricityHeatingKWh']+r['environmentHeatingKWh'],'HP heat');near(r['requiredDhwKWh']+r['dhwGenerationLossKWh'],r['electricityDhwKWh'],'DHW separate electric');near(r['hebKWh'],r['electricityHeatingKWh']+r['electricityDhwKWh']+r['auxiliaryHeatingKWh']+r['auxiliaryDhwKWh'],'HEB');near(r['hebKWh'],actual[id,month],'HP baseline');check(not r['admitted'],'HP gate');
    if r['heatingDays']==0:
     for k in ('requiredHeatingKWh','electricityHeatingKWh','environmentHeatingKWh','auxiliaryHeatingKWh'):near(r[k],0,'inactive '+k)
    if mode=='b4-hp-double-both':
     days=[31,28,31,30,31,30,31,31,30,31,30,31][month-1];standby=.29+.019*(1.5*153.6)**.8;storage=(standby+.54*45*24/1000)*days;near(mm['dhwStorage'],storage,'Table12-16 storage loss');
     hp.append(dict(id=id,month=month,heating_days=r['heatingDays'],required_heat_kwh=r['requiredHeatingKWh'],electricity_heating_kwh=r['electricityHeatingKWh'],environment_kwh=r['environmentHeatingKWh'],dhw_electricity_kwh=r['electricityDhwKWh'],aux_heating_kwh=r['auxiliaryHeatingKWh'],storage_loss_kwh=storage,actual_kwh=r['hebKWh'],reference_kwh=refs[id,month],delta_kwh=r['hebKWh']-refs[id,month]))
  else:raise AssertionError(t)
 if mode in modes[:4]:
  tr=json.loads((folder/'service-balance-trace.json').read_text());g=json.loads((folder/'gas-equation-trace.json').read_text());g={r['id']:r['data'] for r in g};
  for row in tr:
   if row['table'] not in (29,35):continue
   id=row['id'];d=row['data'];a=d['annexD'];n=a['unitCount'];check(n==36 and a['equipmentMultiplicity']==36,'Annex D');
   for i,mm in enumerate(d['months']):
    b=mm['balance'];c=mm['circuit'];pipe=c['pipeAudit'];month=i+1; gm=g[id]['months'][i];near(gm['heb'],mm['heb'],'trace match');near(gm['heb'],list(a['meanUnitHeatingEnergyDemand'].values())[i]*n,'AnnexD HEB');near(list(a['wholeBuildingHeatingDemand'].values())[i],list(a['meanUnitHeatingDemand'].values())[i]*n,'Annex D HWB');near(list(a['wholeBuildingDhwDemand'].values())[i],list(a['meanUnitDhwDemand'].values())[i]*n,'Annex D WWWB');
    hloss=(pipe['conditionedPipePowerWatts']+pipe['unconditionedPipePowerWatts'])*c['heatingDays']*pipe['dailyOperatingHours']/1000;near(hloss,mm['heatingDistribution'],'Eq66');near(mm['recoverableHeating'],mm['heatingEmission']+c['conditionedDistributionLossKilowattHours']+mm['conditionedHeatingStorage'],'Eq20');near(mm['dhwDistribution'],mm['conditionedDhwDistribution']+mm['unconditionedDhwDistribution']+mm['dhwBranch'],'DHW distribution');near(b['preBalanceDhwRecovery'],b['finalDhwRecovery'],'pre/post recovery');near(b['finalDhwRecovery'],mm['dhwEmission']+mm['conditionedDhwDistribution']+mm['dhwBranch']+mm['conditionedDhwStorage'],'Eq21');near(mm['heb'],mm['heatingComponent']+mm['dhwComponent']+mm['auxHeating']+mm['auxDhw'],'Eq14');
    if mode in ('b5-local-heating','b5-local-both'):near(pipe['unconditionedPipePowerWatts'],0,'local heating exclusion')
    if mode in ('b5-local-dhw','b5-local-both'):near(mm['unconditionedDhwDistribution'],0,'local DHW exclusion')
    residential.append(dict(mode=mode,id=id,month=month,heating_distribution_kwh=mm['heatingDistribution'],dhw_distribution_kwh=mm['dhwDistribution'],recoverable_heating_kwh=mm['recoverableHeating'],recoverable_dhw_kwh=b['finalDhwRecovery'],actual_kwh=mm['heb'],reference_kwh=refs[id,month],delta_kwh=mm['heb']-refs[id,month]))
same(base/monthly,prior/'default'/monthly)
for f in ['gas-equation-trace.json','service-balance-trace.json','maximum-reference-trace.json']:same(base/f,prior/'default'/f)
for mode in modes[1:4]:same(p/mode/monthly,p/('final-'+mode)/monthly)
same(p/'final-b4-hp-double-both'/monthly,prior/'b4-hp-double-both'/monthly)
check((p/'fresh-b2.exit').read_text().strip()=='0','fresh B2 exit');b2=json.loads((p/'fresh-b2/independent_audit.json').read_text());check(b2['frozen_h5057_cells']==672 and b2['selected_pass']==672 and not b2['errors'],'frozen controls')
for f in ['e5d5b.json','e5d5b2.json','default/h5057-2-alpha32-production-results.json','default/h5058-2-alpha32-production-results.json','mode1/h5057-2-alpha32-production-results.json','mode1/h5058-2-alpha32-production-results.json']:same(p/'fresh-b2'/f,prior/'fresh-b2'/f)
check(len(residential)==192 and len(design)==144 and len(hp)==24,'selected receipt counts')
write('residential_comparison.csv',residential);write('nwg_design_comparison.csv',design);write('hp_seasonal_comparison.csv',hp)
result=dict(checks=checks,census_modes=6,executed_monthly_cells=6*1176,residential_cells=len(residential),design_cells=len(design),hp_cells=len(hp),h5057_frozen=672,h5058_frozen=672,strict_h5056_pass=0,source_admission='HOLD')
(p/'independent_audit.json').write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result,indent=2))
