#!/usr/bin/env python3
"""Annex D Table 15 source-row replay, H5057 Eq36/37/38/44-46 and Eq244 transfer.
The input thermal state, heating days and fH are fixed compiled upstream quantities.
The instantaneous DHW temperature analogy is explicitly source-open. No oracle value
is used as a model input. Both RLT SFP classes are conditional, not selected by fit.
"""
import argparse, csv, json, math, hashlib
from pathlib import Path
import AUDIT_WP23_R7H6_E5D5B8A as ref

def trace(folder,name): return {r['id']:r['data'] for r in ref.load(folder/name)}
def eta(g,a): return a/(a+1) if abs(g-1)<1e-12 else (1-g**a)/(1-g**(a+1))
def monthly(d): return list(d.values())
def flow(ledger,use): return [sum(x['energy'][i] for x in ledger['flows'] if x['use']==use) for i in range(12)]
def close(x,y): return math.isfinite(x) and math.isfinite(y) and abs(x-y)<=max(1e-8,1e-11*max(abs(x),abs(y)))

def main():
 p=argparse.ArgumentParser();p.add_argument('evidence',type=Path);p.add_argument('norms',type=Path);p.add_argument('parent_default',type=Path);args=p.parse_args();E=args.evidence;T=E/'target'
 gas=trace(T,'gas-equation-trace.json');serv=trace(T,'service-balance-trace.json');fan={k:v['b10D'] for k,v in trace(T,'b5-boundary-trace.json').items()};raw={(r['id'],int(r['month'])):r for r in ref.csvrows(T/'B10D_ANNEX_TARGETED_MONTHLY_48.csv')};parent={(r['id'],int(r['month'])):r for r in ref.csvrows(args.parent_default/'H5056_2_MONTHLY_1356.csv')}
 refs={year:ref.read_tables(args.norms/f'OENORM_H_5050-2_{year}_{date}_de.pdf') for year,date in [(2025,'10_15'),(2026,'11_01')]}
 assert len(gas)==len(serv)==len(fan)==4 and len(raw)==48
 checks=[];months=[];fanrows=[];annual=[];intervals=[];lower=[]
 def ck(k,i,n,x,y):
  delta=abs(x-y);checks.append(dict(case=k,month=i,quantity=n,independent=x,compiled=y,absError=delta));assert close(x,y),(k,i,n,x,y,delta)
 for k in sorted(gas):
  D,S,F=gas[k],serv[k],fan[k];ad=D['annexD'];N=36;P=24.;bgf=D['area'];bf=.8*bgf/N;bgfu=bgf/N;G=F['baselineLedger'];bH=flow(G,'SpaceHeating');bW=flow(G,'DomesticHotWater');assert all(x['carrier']=='GaseousFossil' for x in G['flows'] if x['use'] in ['SpaceHeating','DomesticHotWater']);bAux=flow(G,'HeatingAuxiliary');bFan=flow(G,'Ventilation');
  ck(k,0,'Annex D count',ad['unitCount'],N);ck(k,0,'equipment count',D['systemUnitCount'],N);ck(k,0,'mean area',ad['meanUnitGrossFloorAreaSquareMetres'],bgfu);ck(k,0,'mean reference area',ad['meanUnitReferenceFloorAreaSquareMetres'],bf)
  # Tables 7,8,9,10,26,27: lengths and heat emission per mean unit. No pipe deletion.
  Lhd=7.5+.048*bf;Lhr=.10*bf;Lhb=.70*bf;Lwd=7+.013*bf;Lwr=.05*bf;Lwb=.20*bf
  U=.0249*20+.344;ghd=Lhd*1.2*U;ghr=Lhr*1.1*U;ghb=Lhb*1.13*.30;gwd=Lwd*1.2*U;gwr=Lwr*1.1*U;theta=23+37*(1-math.exp(-bf/1550));
  ms=[]
  for i,(m,gm) in enumerate(zip(S['months'],D['months']),1):
   z=m['balance'];c=m['circuit'];p=m['period'];d=p['calendarDays'];hd=z['heatingDays'];f=z['heatingFraction'];t=p['monthlyMeanOutdoorTemperatureCelsius'];hr=24*d;amb=(20+t)/2;Q=z['signedHeatTransfer'];g=z['baseGains'];tau=p['timeConstantHeatingHours'];aa=1+tau/15;lt=m['transmissionConductance'];lv=m['ventilationConductance'];
   # Table 15: unconditioned uninsulated mains and risers, 2/3 insulated heating branch, steel DHW branch, no tanks/circulation.
   we=.083*bf*hr/1000*N;wb=Lwb*2.42*hr/1000*N;wd=gwd*max(0,theta-amb)*hr/1000*N;wr=gwr*max(0,theta-amb)*hr/1000*N;wrec=we+wb;qw=28*bgfu*d/1000*N+we+wb+wd+wr
   lim=20-(15+tau)*(g+wrec)/((30+tau)*(lt+lv)*.001*hr);load=max(0,(lim-t)/(lim-c['normalOutdoorTemperatureCelsius']));mean=20+27.5*load**(1/1.3)
   he=1.13*bf*24*hd/1000*N;hc=ghb*max(0,mean-20)*24*hd/1000*N;hm=ghd*max(0,mean-amb)*24*hd/1000*N;hs=ghr*max(0,mean-amb)*24*hd/1000*N;hrec=he+hc;ql=max(0,Q*f);gg=max(0,g*f)+hrec+wrec;util=eta(gg/ql,aa) if ql else 0;qh=max(0,ql+he+hc+hm+hs-util*gg)
   for name,x,y in [('numerical a',aa,z['numericalParameter']),('DHW emission',we,m['dhwEmission']),('DHW branch',wb,m['dhwBranch']),('DHW unconditioned distribution',wd+wr,m['unconditionedDhwDistribution']),('DHW recoverable',wrec,z['finalDhwRecovery']),('DHW required Eq38',qw,z['requiredDhw']),('heating circuit mean Eq2-6',mean,c['meanHeatingCircuitTemperatureCelsius']),('heating branch conductance',ghb*N,c['pipeAudit']['conditionedConductanceWattsPerKelvin']),('heating mains conductance',(ghd+ghr)*N,c['pipeAudit']['unconditionedConductanceWattsPerKelvin']),('heating emission',he,m['heatingEmission']),('heating branch loss',hc,c['conditionedDistributionLossKilowattHours']),('heating distribution',hc+hm+hs,m['heatingDistribution']),('heating recovery Eq20',hrec,m['recoverableHeating']),('utilization Eq17-19',util,z['utilization']),('heating required Eq74',qh,z['requiredHeating']),('Annex D useful heating',monthly(ad['meanUnitHeatingDemand'])[i-1]*N,monthly(ad['wholeBuildingHeatingDemand'])[i-1]),('Annex D useful DHW',monthly(ad['meanUnitDhwDemand'])[i-1]*N,monthly(ad['wholeBuildingDhwDemand'])[i-1]),('Annex D HEB',monthly(ad['meanUnitHeatingEnergyDemand'])[i-1]*N,gm['heb']),('parent actual HEB',float(parent[k,i]['actual_heb_kwh']),gm['heb'])]:ck(k,i,name,x,y)
   ms.append((qh,qw,mean,hm,hs,hc,wd,wr,wb,we,he,hd,hr,gm,m))
  annualH=sum(m[0] for m in ms);annualHD=sum(m[11] for m in ms)
  for i,(qh,qw,mean,hm,hs,hc,wd,wr,wb,we,he,hd,hr,gm,m) in enumerate(ms,1):
   g=gm['generation'];aux=gm['auxiliary'];q=qh+qw;share=qw/q;runtime=q/N/P;lf=runtime/hr;T=max(40,(1-share)*mean+share*theta);eta100=(89+math.log10(P))/100;eta30=(84+math.log10(P))/100;qbb=.018*(T-20)/50
   # Table 65, Eq115/116. Eq114 has no explicit temperature for the storage-free case;
   # this independently replays the inherited Eq48 analogy, not a normative admission.
   principal=N*ref.loss(P,hr,lf,eta100,eta30,qbb,1.11);fH=min(.5,150/(1.25*bf)**.9);fW=min(.8,5/(1.25*bf)**.35);ch=.25*.5*fH*annualH*hd/annualHD;cw=.25*.5*fW*qw;cycling=.6*(ch+cw);gen=principal+cycling;hf=qh+gen*(1-share);wf=qw+gen*share;hp=N*.001*(45+.110*bf);hydro=hp*qh/N/P;heb=hf+wf+hydro
   expected=float(raw[k,i]['expected_heb_kwh']);actual=float(raw[k,i]['actual_heb_kwh']);
   for name,x,y in [('power per unit',P,g['nominalPowerPerSystemKilowatts']),('runtime Eq107',runtime,g['runtimeHours']),('load Eq117',lf,g['loadFactor']),('temperature Eq114 analogy',T,g['combinedBoilerMeanTemperatureCelsius']),('eta100',eta100,g['eta100']),('eta30',eta30,g['eta30']),('standby Eq82',qbb,g['standbyLossFraction']),('principal Eq115/116',principal,g['boilerOrHeatExchangerLossKilowattHours']),('heating cycling Eq92',ch,g['heatingCyclingLossKilowattHours']),('DHW cycling Eq52',cw,g['dhwCyclingLossKilowattHours']),('combined cycling Eq118',cycling,g['combinedCyclingLossKilowattHours']),('gas heating',hf,bH[i-1]),('gas DHW',wf,bW[i-1]),('hydronic pump Table56',hp,aux['heatingPumpPowerKilowatts']),('hydronic auxiliary Eq243',hydro,gm['auxHeating']),('DHW aux',0,gm['auxDhw']),('HEB independent',heb,actual),('H5050 HEB carrier sum',sum(flow(G,u)[i-1] for u in ['SpaceHeating','DomesticHotWater','HeatingAuxiliary','Ventilation']),actual),('H5050 base fan',0,bFan[i-1])]:ck(k,i,name,x,y)
   months.append(dict(case=k,month=i,units=N,bgfUnit=bgfu,bfUnit=bf,calendarDays=hr/24,heatingDays=hd,heatingFraction=m['balance']['heatingFraction'],designOutdoor=m['circuit']['normalOutdoorTemperatureCelsius'],usefulHeating=gm['usefulHeating'],usefulDhw=gm['usefulDhw'],heatingEmission=he,heatingMainLoss=hm,heatingRiserLoss=hs,heatingBranchLoss=hc,dhwMainLoss=wd,dhwRiserLoss=wr,dhwBranchLoss=wb,dhwEmission=we,requiredHeating=qh,requiredDhw=qw,requiredCombined=qh+qw,requiredCombinedPerUnit=q/N,nominalPowerPerUnit=P,combinedRuntimePerUnit=runtime,boilerTemperature=T,principalGenerationLoss=principal,combinedCyclingLoss=cycling,gasHeating=hf,gasDhw=wf,auxHeating=hydro,independentHEB=heb,compiledHEB=actual,referenceHEB=expected,residual=actual-expected,minimumExcessBeforeGeneration=max(0,q-(expected+.005)),sourceAdmission=False))
   assert abs(heb-expected)>.005
  t=int(k.split('-')[0][1:]);site='REAL_SITE' in k;tab=ref.TABLES[t]+int(site)
  for year,R in refs.items():
   _,values=R[tab];components=[sum(bW),sum(flow(G,'HeatingAuxiliary'))*0,sum(bH),sum(bAux)+sum(bFan)]
   for j,name in enumerate(ref.NAMES):
    fs=ref.FACTORS['Electricity' if j in [1,3] else 'GaseousFossil'];lo,hi=ref.bounds(values,j,fs,bgf);act=components[j];intervals.append(dict(case=k,edition=year,table=tab,variant='baseline',component=name,actual=act,lower=lo,upper=hi,passInterval=lo<=act<=hi))
    if j in (0,2):
     req=sum(x[1 if j==0 else 0] for x in ms);lower.append(dict(case=k,edition=year,component=name,requiredThermal=req,referenceFuelUpper=hi,excessBeforeGeneration=max(0,req-hi)))
  assert F['baselineRltDefinitions']==0 and F['baselineRltZones']==0
  for v in F['variants']:
   assert v['originalTypedPreBalanceZoneCount']==1 and not v['postBalanceSourceClosed']
   assert v['noResidentialAchTransfer'] and v['duplicateRejected'] and v['invalidInputProbes']==5 and v['runtimeAbsenceProbe'] and v['integratedOrchestrationVerified'] and v['integratedH5050FanLedgerVerified'] and v['integratedH5050AdmissionHeld']
   for i in range(12):
    # Eq38 hygienic flow (conditional no mechanical night operation), Eq36/37 power,
    # Eq3 operating days, Eq44-46 heating fan energy. Source classes are tested separately.
    flowRate=F['referenceVolume']*F['ach'];power=flowRate*(v['supplySfp']+v['extractSfp'])/3600000;duration=F['dailyHours']*F['usageDays'][i]*F['heatingDays'][i]/F['calendar'][i];qfan=power*duration;orig=float(raw[k,i+1]['actual_heb_kwh']);cand=v['heb'][i];ledger=v['ledger'];
    for name,x,y in [('independent H5057 fan',qfan,v['heatingFan'][i]),('Eq244 ledger fan',qfan,v['heatingFanLedger'][i]),('Eq244 H5056 HEB delta',qfan,cand-orig),('Eq244 heating auxiliary delta',qfan,v['heatingAux'][i]-bAux[i]),('H5050 ventilation flow',qfan,flow(ledger,'Ventilation')[i]),('unchanged heating gas',bH[i],flow(ledger,'SpaceHeating')[i]),('unchanged DHW gas',bW[i],flow(ledger,'DomesticHotWater')[i]),('H5050 sum',cand,sum(flow(ledger,u)[i] for u in ['SpaceHeating','DomesticHotWater','HeatingAuxiliary','Ventilation']))]:ck(k,i+1,v['sfpClass']+' '+name,x,y)
    fanrows.append(dict(case=k,month=i+1,sfpClass=v['sfpClass'],volume=F['referenceVolume'],ach=F['ach'],declaredFixtureFlow=F['fixtureFlow'],flow=flowRate,power=power,heatingDays=F['heatingDays'][i],heatingHours=duration,independentFan=qfan,compiledFan=v['heatingFan'][i],transferredFan=v['heatingFanLedger'][i],baselineHEB=orig,diagnosticHEB=cand,referenceHEB=float(raw[k,i+1]['expected_heb_kwh']),sourceAdmission=False))
   for year,R in refs.items():
    lo,hi=ref.bounds(R[tab][1],3,ref.FACTORS['Electricity'],bgf);act=sum(v['heatingAux']);intervals.append(dict(case=k,edition=year,table=tab,variant=v['sfpClass'],component='heating_electricity',actual=act,lower=lo,upper=hi,passInterval=lo<=act<=hi))
   annual.append(dict(case=k,sfpClass=v['sfpClass'],annualFan=sum(v['heatingFan']),annualHeatingAux=sum(v['heatingAux']),annualHeatingAuxSpecific=sum(v['heatingAux'])/bgf,sourceAdmission=False))
 for name,data in [('monthly_annex_d_trace',months),('fan_monthly',fanrows),('fan_annual',annual),('service_intervals',intervals),('thermal_lower_bounds',lower),('checks',checks)]:ref.write(E/(name+'.csv'),data)
 summary=dict(stage='B10E',parent='B10D_FROM_B10A',targetCases=4,baselineMonths=len(months),baselineMatches=0,fanAlternativeMonths=len(fanrows),checks=len(checks),maxAbsError=max(x['absError'] for x in checks),januaryLowerBoundViolations=sum(x['month']==1 and x['minimumExcessBeforeGeneration']>0 for x in months),monthsLowerBoundViolations=sum(x['minimumExcessBeforeGeneration']>0 for x in months),normativelyAdmittedNewCases=0,sourceAdmission=False,productionSourceChanges=5,sourceHashes={f.name:hashlib.sha256(f.read_bytes()).hexdigest() for f in sorted(args.norms.glob('*.pdf')) if f.name in ['OENORM_H_5056-1_2025_10_15_de.pdf','OENORM_H_5056-2_2025_10_15_de.pdf','OENORM_H_5057-1_2025_10_15_de.pdf','OENORM_B_8110-6-2_2025_10_15_de.pdf','OENORM_H_5050-2_2025_10_15_de.pdf','OENORM_H_5050-2_2026_11_01_de.pdf']})
 (E/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
