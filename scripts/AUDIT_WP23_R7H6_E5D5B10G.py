#!/usr/bin/env python3
"""Independent mean-dwelling pipe and combined-boiler audit. Oracle is comparison-only.
The only additional compiled input is the explicitly printed design outdoor temperature.
The inverse summer temperature interval is diagnostic only and never feeds the model.
"""
import argparse, csv, hashlib, json, math
from pathlib import Path
import AUDIT_WP23_R7H6_E5D5B8A as ref

def trace(p): return {r['id']:r['data'] for r in ref.load(p)}
def eta(g,a): return a/(a+1) if abs(g-1)<1e-12 else (1-g**a)/(1-g**(a+1))
def close(a,b): return abs(a-b)<=max(1e-8,1e-11*max(abs(a),abs(b)))

def main():
 p=argparse.ArgumentParser();p.add_argument('evidence',type=Path);p.add_argument('norms',type=Path);p.add_argument('parent',type=Path);args=p.parse_args();E=args.evidence
 S=trace(E/'target/service-balance-trace.json');G=trace(E/'target/b5-boundary-trace.json');R={(r['id'],int(r['month'])):r for r in ref.csvrows(E/'target/B10D_ANNEX_TARGETED_MONTHLY_48.csv')};assert len(S)==len(G)==4 and len(R)==48
 checks=[];pipes=[];monthly=[];inversions=[];annual=[];provenance=[]
 def ck(case,mode,month,quantity,a,b):
  delta=abs(a-b);checks.append(dict(case=case,mode=mode,month=month,quantity=quantity,independent=a,compiled=b,absError=delta));assert math.isfinite(delta) and close(a,b),(case,mode,month,quantity,a,b)
 for case,s in sorted(S.items()):
  t=G[case]['b10G'];d=t['dhwDiagnostics'];hrow=t['heatingCatalog'];wrow=t['dhwCatalog'];assert not t['sourceAdmission']
  N=36;BGF=2944.5858;B=BGF/N*.8;P=24.;site='REAL_SITE' in case;thetaN=-13.4 if site else -13.
  ck(case,'geometry',0,'BGF mean dwelling',BGF/N,d['grossFloorAreaPerSystemSquareMetres']);ck(case,'geometry',0,'BF mean dwelling',B,d['referenceFloorAreaPerSystemSquareMetres']);ck(case,'geometry',0,'units',N,d['systemUnitCount']);ck(case,'geometry',0,'declared NAT',thetaN,t['declaredNat']);assert round(BGF/N,2)==wrow['grossFloorAreaPerSystemSquareMetres']==81.79
  # H5056-1 Tables 7,8,9,10,11,26,27,28; H5056-2 Table 15 pp24–26.
  U=.0249*20+.344
  spec=[('H main',7.5+.048*B,U,1.2,'unconditioned','Table 26–28'),('H riser',.10*B,U,1.1,'unconditioned','Table 26–28'),('H branch',.70*B,.30,1.13,'conditioned','Table 26–28'),('DHW main',7+.013*B,U,1.2,'unconditioned','Table 7,10,11'),('DHW riser',.05*B,U,1.1,'unconditioned','Table 7,10,11'),('DHW branch',.20*B,2.42,1.,'temperature-change','Table 7–8')]
  for name,L,u,f,loc,source in spec:
   pipes.append(dict(case=case,section=name,meanDwellingLengthM=L,wholeBuildingLengthM=N*L,diameterMm=20 if 'branch' not in name else '',coefficient=u,equivalentFactor=f,equivalentPowerPerKOrFixedW=L*u*f,location=loc,source=source))
  for idx,key in [(3,'distributionLengthPerSystemMetres'),(4,'riserLengthPerSystemMetres'),(5,'branchLengthPerSystemMetres')]:ck(case,'geometry',0,key,spec[idx][1],d[key])
  for key,val in [('distributionPipeHeatEmissionWattsPerMetreKelvin',U),('riserPipeHeatEmissionWattsPerMetreKelvin',U),('distributionEquivalentLengthFactor',1.2),('riserEquivalentLengthFactor',1.1),('branchTemperatureChangeLossWattsPerMetre',2.42),('storageVolumePerSystemLitres',0),('circulationDistributionLengthPerSystemMetres',0),('circulationRiserLengthPerSystemMetres',0)]:ck(case,'geometry',0,key,val,d[key])
  assert not hrow['sharedTwoPipeDistribution'] and wrow['distributionAndRiserApplicable'] and not wrow['hasCirculation']
  thetaW=23+37*(1-math.exp(-B/1550));K=[L*u*f*N for _,L,u,f,_,_ in spec];
  provenance.append(dict(case=case,source='H5056-1 Eq114/Table16',storageVolume=d['storageVolumePerSystemLitres'],storageTemperaturePlaceholder=d['storageMeanTemperatureCelsius'],printedStorageTemperatureDefined=False,dhwPipeTemperature=thetaW,actualTemperatureBasis='Eq48 analogy (separate DHW boiler; not literal Eq114)',sourceAdmission=False))
  for mode in ('baseline','declared_nat'):
   ms=[];nat=t['originalNat'] if mode=='baseline' else thetaN
   for i,m in enumerate(s['months']):
    z=m['balance'];per=m['period'];dcal=per['calendarDays'];hd=z['heatingDays'];f=z['heatingFraction'];out=per['monthlyMeanOutdoorTemperatureCelsius'];amb=(20+out)/2;hr=24*dcal;g=z['baseGains'];q=z['signedHeatTransfer'];tau=per['timeConstantHeatingHours'];aa=1+tau/15;lt=m['transmissionConductance'];lv=m['ventilationConductance']
    x=m if mode=='baseline' else t['exactNatMonths'][i];c=x['circuit'];zz=x['balance'];gen=x['generation'];wmain=K[3]*(thetaW-amb)*hr/1000;wriser=K[4]*(thetaW-amb)*hr/1000;wbranch=K[5]*hr/1000;we=.083*B*N*hr/1000;wrec=wbranch+we;qw=28*BGF*dcal/1000+wmain+wriser+wbranch+we
    lim=20-(15+tau)*(g+wrec)/((30+tau)*(lt+lv)*.001*hr);load=max(0,(lim-out)/(lim-nat));mean=20+27.5*load**(1/1.3);hmain=K[0]*max(0,mean-amb)*hd*24/1000;hriser=K[1]*max(0,mean-amb)*hd*24/1000;hbranch=K[2]*max(0,mean-20)*hd*24/1000;he=1.13*B*N*24*hd/1000;hrec=he+hbranch;ql=max(0,q*f);gg=max(0,g*f)+hrec+wrec;util=eta(gg/ql,aa) if ql else 0;qh=max(0,ql+he+hmain+hriser+hbranch-util*gg)
    for name,a,b in [('NAT',nat,c['normalOutdoorTemperatureCelsius']),('monthly outdoor',out,t['fixedMonthlyOutdoor'][i]),('Eq1 ambient',amb,c['pipeAudit']['unconditionedRoomTemperatureCelsius']),('conditioned conductance',K[2],c['pipeAudit']['conditionedConductanceWattsPerKelvin']),('unconditioned conductance',K[0]+K[1],c['pipeAudit']['unconditionedConductanceWattsPerKelvin']),('Eq6 heating limit',lim,c['heatingLimitTemperatureCelsius']),('Eq5 load',load,c['heatingCircuitLoad']),('Eq2 mean circuit',mean,c['meanHeatingCircuitTemperatureCelsius']),('DHW mean pipe',thetaW,list(d['meanPipeTemperatureCelsius'].values())[i]),('DHW mains/risers',wmain+wriser,list(d['unconditionedDistributionLosses'].values())[i]),('DHW branch',wbranch,list(d['branchTemperatureChangeLosses'].values())[i]),('DHW emission',we,list(d['emissionLosses'].values())[i]),('heating distribution',hmain+hriser+hbranch,x['heatingDistribution']),('DHW distribution',wmain+wriser+wbranch,x['dhwDistribution']),('DHW recovery',wrec,zz['finalDhwRecovery']),('heating fraction',f,zz['heatingFraction']),('heating days',hd,zz['heatingDays']),('QH required',qh,zz['requiredHeating']),('QTW required',qw,zz['requiredDhw'])]:
     ck(case,mode,i+1,name,a,b)
    ms.append((i,m,x,gen,hd,hr,mean,qh,qw,amb,out,hmain,hriser,hbranch,wmain,wriser,wbranch))
   annualH=sum(y[7] for y in ms);annualHD=sum(y[4] for y in ms);total=0;err=[]
   for i,m,x,gen,hd,hr,mean,qh,qw,amb,out,hmain,hriser,hbranch,wmain,wriser,wbranch in ms:
    q=qh+qw;share=qw/q;runtime=q/N/P;lf=runtime/hr;theta=max(40,mean+(thetaW-mean)*share);eta100=(89+math.log10(P))/100;eta30=(84+math.log10(P))/100;qbb=.018*(theta-20)/50
    principal=N*ref.loss(P,hr,lf,eta100,eta30,qbb,1.11);ch=.25*.5*min(.5,150/(1.25*B)**.9)*annualH*hd/annualHD;cw=.25*.5*min(.8,5/(1.25*B)**.35)*qw;cyc=.6*(ch+cw);hp=N*.001*(45+.110*B);aux=hp*qh/N/P;heb=q+principal+cyc+aux;target=float(R[case,i+1]['expected_heb_kwh']);total+=heb;err.append(heb-target)
    for name,a,b in [('runtime',runtime,gen['runtimeHours']),('load factor',lf,gen['loadFactor']),('Eq114 inherited analogy',theta,gen['combinedBoilerMeanTemperatureCelsius']),('standby',qbb,gen['standbyLossFraction']),('Eq115/116 principal',principal,gen['boilerOrHeatExchangerLossKilowattHours']),('Eq118 cycling',cyc,gen['combinedCyclingLossKilowattHours']),('auxiliary heating',aux,x['auxHeating'] if mode=='baseline' else x['heatingAux']),('HEB',heb,x['heb'])]:ck(case,mode,i+1,name,a,b)
    assert not gen['eq114PrintedStorageTemperatureIsDefined']
    monthly.append(dict(case=case,mode=mode,month=i+1,NAT=nat,outdoorC=out,ambientC=amb,dhwPipeC=thetaW,heatingCircuitC=mean,heatingMainKWh=hmain,heatingRiserKWh=hriser,heatingBranchKWh=hbranch,dhwMainKWh=wmain,dhwRiserKWh=wriser,dhwBranchKWh=wbranch,requiredHeatKWh=qh,requiredDhwKWh=qw,boilerC=theta,principalLossKWh=principal,cyclingKWh=cyc,auxKWh=aux,independentHEB=heb,compiledHEB=x['heb'],publishedHEB=target,residual=heb-target,lowerBoundExcess=max(0,q-target-.005),sourceAdmission=False))
    if mode=='baseline' and qh==0 and hd==0 and lf<.3:
     # Linear temperature dependence of Eq116 on the active positive loss branch.
     # Never use the inferred interval as an input to a forward calculation.
     slope=N*P*hr*.018/50*(1-lf/.3);lo=theta+(target-.005-heb)/slope;hi=theta+(target+.005-heb)/slope
     inversions.append(dict(case=case,month=i+1,baselineBoilerC=theta,baselineHEB=heb,targetHEB=target,sensitivityKWhPerK=slope,conditionalLowerC=lo,conditionalUpperC=hi,feasibleWithMinimum40=hi>=40,sourceAdmission=False))
   annual.append(dict(case=case,mode=mode,annualHEB=total,annualSpecific=total/BGF,monthlyPass=sum(abs(e)<=.005 for e in err),monthlyMAE=sum(abs(e) for e in err)/12,maximumError=max(map(abs,err))))
 # Re-run only targeted computations; full census receipts compared to B10F if supplied by launcher.
 for mode in ('default','selected'):
  assert (E/mode/'H5056_2_MONTHLY_1356.csv').read_bytes()==(args.parent/mode/'H5056_2_MONTHLY_1356.csv').read_bytes()
 july=[x for x in inversions if x['month']==7];assert len(july)==4 and max(x['conditionalLowerC'] for x in july)>min(x['conditionalUpperC'] for x in july)
 for name,data in [('B10G_PIPE_SECTIONS',pipes),('B10G_MONTHLY_INTERMEDIATES',monthly),('B10G_TEMPERATURE_INVERSE',inversions),('B10G_ANNUAL',annual),('B10G_SOURCE_GAPS',provenance),('B10G_CHECKS',checks)]:ref.write(E/(name+'.csv'),data)
 summary=dict(stage='B10G',parent='B10F',targetCases=4,independentMonthlyStates=len(monthly),checks=len(checks),maxAbsError=max(r['absError'] for r in checks),baselineLowerBoundViolations=sum(r['mode']=='baseline' and r['lowerBoundExcess']>0 for r in monthly),baselineMonthlyPass=sum(r['mode']=='baseline' and abs(r['residual'])<=.005 for r in monthly),declaredNatMonthlyPass=sum(r['mode']=='declared_nat' and abs(r['residual'])<=.005 for r in monthly),julyCommonTemperatureExists=False,productionSourceChanges=0,newSourceAdmittedCases=0,parentMonthlyRowsIdentical=2712,sourceHashes={f.name:hashlib.sha256(f.read_bytes()).hexdigest() for f in args.norms.glob('*.pdf') if f.name in ['OENORM_H_5056-1_2025_10_15_de.pdf','OENORM_H_5056-2_2025_10_15_de.pdf','OENORM_B_8110-6-2_2025_10_15_de.pdf']})
 (E/'B10G_VERIFICATION_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
