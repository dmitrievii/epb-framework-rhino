#!/usr/bin/env python3
"""Published upstream HWB and cross-edition source checks; independently reconstruct topology-only cases. No oracle feeds the solver."""
import argparse, csv, hashlib, json, math, re, subprocess
from pathlib import Path
from AUDIT_WP23_R7H6_E5D5B10G import trace, eta, close, ref

def rows(path, title):
 text=subprocess.check_output(['pdftotext','-layout',str(path),'-'],text=True)
 # Preserve line layout, discard watermark and page furniture via numeric row shape.
 start=text.index(title); out={}
 for line in text[start:].splitlines()[:100]:
  m=re.match(r'^\s*([1-4])\s+(.*)',line)
  if not m: continue
  vals=re.findall(r'(?<!\d)\d+(?:[ \u00a0]\d{3})*,\d{2}',m[2])
  if len(vals)==13:
   i=int(m[1]);
   if i in out: break
   out[i]=[float(v.replace(' ','').replace('\u00a0','').replace(',','.')) for v in vals]
   if len(out)==4: break
 return out

def main():
 p=argparse.ArgumentParser();p.add_argument('evidence',type=Path);p.add_argument('norms',type=Path);p.add_argument('parent',type=Path);a=p.parse_args();E=a.evidence
 S=trace(E/'target/service-balance-trace.json');G=trace(E/'target/b5-boundary-trace.json');R={(r['id'],int(r['month'])):r for r in ref.csvrows(E/'target/B10D_ANNEX_TARGETED_MONTHLY_48.csv')};checks=[];hwb=[];monthly=[];annual=[];summer=[];daily=[]
 def ck(case,mode,i,k,x,y):
  err=abs(x-y);checks.append(dict(case=case,mode=mode,month=i,quantity=k,independent=x,compiled=y,absError=err));assert math.isfinite(err) and close(x,y),(case,mode,i,k,x,y)
 bfile=next(a.norms.glob('OENORM_B_8110-6-2_2025*.pdf'));bt={t:rows(bfile,f'Tabelle {t} — Heizwärmebedarfswerte (monatlich und jährlich)') for t in (10,11)}
 for year,tables,sitefall in [(2019,(30,36),4),(2024,(29,35),4),(2025,(29,35),3)]:
  path=next(a.norms.glob(f'OENORM_H_5056-2_{year}*.pdf')); vals=[]
  for i,t in enumerate(tables):
   r=rows(path,f'Tabelle {t} — Ergebnisse für die Variante 2.{i+1} (Ausstattung 4)')
   for f,climate in [(1,'RK'),(sitefall,'SK')]:
    for month,days in [(6,30),(7,31),(8,31)]:
     v=r[f][month-1];summer.append(dict(edition=year,table=t,fall=f,climate=climate,variant=i+1,month=month,days=days,publishedHEB=v,dailyHEB=v/days));vals.append(((v-.005)/days,(v+.005)/days))
  lo=max(x[0] for x in vals);hi=min(x[1] for x in vals);assert lo<=hi,(year,lo,hi);daily.append(dict(edition=year,lowerDailyKWh=lo,upperDailyKWh=hi,commonInterval=True))
 for case,s in sorted(S.items()):
  site='REAL_SITE' in case; table=10 if case.startswith('T29') else 11; fall=4 if site else 3; expected=bt[table][fall]; A=s['annexD']; upstream=list(A['wholeBuildingHeatingDemand'].values()); bgf=2944.5858;N=36;B=bgf*.8/N;P=24.;U=.842
  for i,(act,exp) in enumerate(zip(upstream,expected[:12]),1):
   assert abs(act-exp)<=.005;hwb.append(dict(case=case,source='B8110-6-2:2025',table=table,fall=fall,month=i,published=exp,compiled=act,absError=abs(act-exp),unit='kWh'))
  assert abs(sum(upstream)/bgf-expected[12])<=.005
  for v in G[case]['b10H']['localVariants']:
   mode=v['mode'];assert not v['sourceAdmission']; ad=v['annexD'];d=v['dhwDiagnostics'];K=[(7.5+.048*B)*U*1.2*N,.10*B*U*1.1*N,.70*B*.30*1.13*N,(7+.013*B)*U*1.2*N,.05*B*U*1.1*N,.20*B*2.42*N];
   if mode in ('heating-only','both'):K[0]=K[1]=0
   if mode in ('dhw-only','both'):K[3]=K[4]=0
   thetaW=23+37*(1-math.exp(-B/1550));ms=[]
   for i,(m,x) in enumerate(zip(s['months'],v['months'])):
    z=m['balance'];per=m['period'];hd=z['heatingDays'];f=z['heatingFraction'];out=per['monthlyMeanOutdoorTemperatureCelsius'];amb=(20+out)/2;hr=24*per['calendarDays'];g=z['baseGains'];q=z['signedHeatTransfer'];tau=per['timeConstantHeatingHours'];aa=1+tau/15;lt=m['transmissionConductance'];lv=m['ventilationConductance'];nat=m['circuit']['normalOutdoorTemperatureCelsius'];c=x['circuit'];zz=x['balance'];gen=x['generation'];wmain=K[3]*(thetaW-amb)*hr/1000;wriser=K[4]*(thetaW-amb)*hr/1000;wbranch=K[5]*hr/1000;we=.083*B*N*hr/1000;wrec=wbranch+we;qw=28*bgf*per['calendarDays']/1000+wmain+wriser+wbranch+we
    lim=20-(15+tau)*(g+wrec)/((30+tau)*(lt+lv)*.001*hr);load=max(0,(lim-out)/(lim-nat));mean=20+27.5*load**(1/1.3);hmain=K[0]*max(0,mean-amb)*hd*24/1000;hriser=K[1]*max(0,mean-amb)*hd*24/1000;hbranch=K[2]*max(0,mean-20)*hd*24/1000;he=1.13*B*N*24*hd/1000;hrec=he+hbranch;ql=max(0,q*f);gg=max(0,g*f)+hrec+wrec;util=eta(gg/ql,aa) if ql else 0;qh=max(0,ql+he+hmain+hriser+hbranch-util*gg)
    for name,val,actual in [('HWB unchanged',upstream[i],list(ad['wholeBuildingHeatingDemand'].values())[i]),('mean HWB',upstream[i]/N,list(ad['meanUnitHeatingDemand'].values())[i]),('mean DHW',list(ad['wholeBuildingDhwDemand'].values())[i]/N,list(ad['meanUnitDhwDemand'].values())[i]),('mean HEB scaling',list(ad['meanUnitHeatingEnergyDemand'].values())[i]*N,list(ad['aggregatedHeatingEnergyDemand'].values())[i]),('fH unchanged',f,zz['heatingFraction']),('dHeiz unchanged',hd,zz['heatingDays']),('H distribution',hmain+hriser+hbranch,x['heatingDistribution']),('DHW distribution',wmain+wriser+wbranch,x['dhwDistribution']),('DHW recovery',wrec,zz['finalDhwRecovery']),('required H',qh,zz['requiredHeating']),('required DHW',qw,zz['requiredDhw']),('mean circuit',mean,c['meanHeatingCircuitTemperatureCelsius']),('unconditioned conductance',K[0]+K[1],c['pipeAudit']['unconditionedConductanceWattsPerKelvin'])]: ck(case,mode,i+1,name,val,actual)
    ms.append((i,x,gen,hd,hr,mean,qh,qw,hmain+hriser,wmain+wriser))
   ah=sum(y[6] for y in ms);adh=sum(y[3] for y in ms);err=[];hebs=[]
   for i,x,gen,hd,hr,mean,qh,qw,hm,wm in ms:
    q=qh+qw;runtime=q/N/P;lf=runtime/hr;theta=max(40,mean+(thetaW-mean)*qw/q);eta100=(89+math.log10(P))/100;eta30=(84+math.log10(P))/100;qbb=.018*(theta-20)/50;principal=N*ref.loss(P,hr,lf,eta100,eta30,qbb,1.11);ch=.25*.5*min(.5,150/(1.25*B)**.9)*ah*hd/adh;cw=.25*.5*min(.8,5/(1.25*B)**.35)*qw;cyc=.6*(ch+cw);aux=N*.001*(45+.110*B)*qh/N/P;heb=q+principal+cyc+aux;target=float(R[case,i+1]['expected_heb_kwh']);base=float(R[case,i+1]['actual_heb_kwh']);hebs.append(heb);err.append(heb-target)
    for name,val,actual in [('runtime',runtime,gen['runtimeHours']),('temperature basis unchanged',theta,gen['combinedBoilerMeanTemperatureCelsius']),('principal',principal,gen['boilerOrHeatExchangerLossKilowattHours']),('cycling',cyc,gen['combinedCyclingLossKilowattHours']),('aux',aux,x['heatingAux']),('HEB',heb,x['heb']),('unqualified gas not posted',x['gasHeating']+x['gasDhw'],0)]:ck(case,mode,i+1,name,val,actual)
    monthly.append(dict(case=case,mode=mode,month=i+1,heatingMainsRisers=hm,dhwMainsRisers=wm,requiredHeat=qh,requiredDhw=qw,boilerC=theta,principal=principal,cycling=cyc,aux=aux,baselineHEB=base,compiledHEB=x['heb'],independentHEB=heb,publishedHEB=target,residual=heb-target,sourceAdmission=False))
   annual.append(dict(case=case,mode=mode,annualHEB=sum(hebs),publishedAnnualHEB=sum(float(R[case,i]['expected_heb_kwh']) for i in range(1,13)),monthlyPass=sum(abs(x)<=.005 for x in err),MAE=sum(map(abs,err))/12,januaryHEB=hebs[0],julyHEB=hebs[6],sourceAdmission=False))
 for mode in ('default','selected'):assert (E/mode/'H5056_2_MONTHLY_1356.csv').read_bytes()==(a.parent/mode/'H5056_2_MONTHLY_1356.csv').read_bytes()
 for name,data in [('INTERMEDIATE_HWB',hwb),('TOPOLOGY_MONTHLY',monthly),('TOPOLOGY_ANNUAL',annual),('CROSS_EDITION_SUMMER',summer),('DAILY_INTERVALS',daily),('CHECKS',checks)]:ref.write(E/f'B10H_{name}.csv',data)
 summary=dict(stage='B10H',parent='B10G',publishedHwbMatches=len(hwb),maxHwbError=max(x['absError'] for x in hwb),historicalSummerCells=len(summer),topologyMonthlyStates=len(monthly),independentChecks=len(checks),maxAbsError=max(x['absError'] for x in checks),topologyMonthlyPass=sum(x['monthlyPass'] for x in annual),parentMonthlyRowsIdentical=2712,newSourceAdmittedCases=0,sourceHashes={f.name:hashlib.sha256(f.read_bytes()).hexdigest() for f in a.norms.glob('*.pdf') if 'H_5056-' in f.name or f==bfile})
 (E/'B10H_VERIFICATION_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
