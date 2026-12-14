#!/usr/bin/env python3
"""Independent fixed-building-boundary B8D reconstruction. Reference HEB is comparison-only.
Pipe section decomposition uses inherited physical conductance receipts; not independent geometry.
All candidates remain source-open. No fitting of continuous coefficients.
"""
import sys,json,csv,math,itertools,hashlib,argparse
from pathlib import Path
import AUDIT_WP23_R7H6_E5D5B8C as c
import AUDIT_WP23_R7H6_E5D5B8A as a
import AUDIT_WP23_R7H6_E5D5B7B as b
import AUDIT_WP23_R7H6_E5D5B7E as e
trace={}
# discrete topology choices: retain or omit each distribution/riser section, preserve original branch; no fitted factors.
def calc(k,hm,hr,wm,wr,temp,cycle,standby,period='full'):
 v=trace[k];t=int(k.split('-')[0][1:]);ef=t<12;u=1 if ef else 36;bf=.8*v['area']/u;P=24;ho=1.11
 pms=[]
 for m in v['months']:
  z=m['balance'];c=m['circuit'];d=m['period']['calendarDays'];te=m['period']['monthlyMeanOutdoorTemperatureCelsius'];hrs=24*d;ambient=(20+te)/2;Q=z['signedHeatTransfer'];G=z['baseGains'];tau=m['period']['timeConstantHeatingHours'];aa=z['numericalParameter'];lt=m['transmissionConductance'];lv=m['ventilationConductance'];theta=23+37*(1-math.exp(-bf/1550));
  # split original pipe losses by section (EFH riser conditioned; MFH both unconditioned)
  wmain=m['unconditionedDhwDistribution'] if ef else m['unconditionedDhwDistribution']*(7+.013*bf)*1.2/((7+.013*bf)*1.2+.05*bf*1.1)
  wriser=m['conditionedDhwDistribution'] if ef else m['unconditionedDhwDistribution']-wmain
  recover=m['dhwEmission']+m['dhwBranch']+(wr*wriser if ef else 0)
  qw=z['usefulDhw']+m['dhwEmission']+m['dhwBranch']+wm*wmain+wr*wriser
  active=e.building_heating(Q,G+recover,aa)>1e-12;hd=d if active else 0;f=float(active)
  if period=='inherited': hd=z['heatingDays'];f=z['heatingFraction']
  tl=20-(15+tau)*(G+recover)/((30+tau)*(lt+lv)*.001*hrs);load=max(0,(tl-te)/(tl-c['normalOutdoorTemperatureCelsius']));mean=20+(42.5 if ef else 27.5)*load**(1/1.3)
  # derive source section conductance per system; EFH uncond distribution & cond riser; MFH both uncond
  if ef:
   hc0=c['pipeAudit']['conditionedConductanceWattsPerKelvin'];hu0=c['pipeAudit']['unconditionedConductanceWattsPerKelvin']; gb=.7*bf*(.0249*20+.344)*1.04; gr=hc0-gb; gd=hu0
  else:
   gb=.7*bf*.30*1.13*u;hu0=c['pipeAudit']['unconditionedConductanceWattsPerKelvin'];gd=hu0*(7.5+.048*bf)*1.2/((7.5+.048*bf)*1.2+.1*bf*1.1);gr=hu0-gd
  hc=(gb+(hr*gr if ef else 0))*max(0,mean-20)*24*hd/1000;hu=(hm*gd+(hr*gr if not ef else 0))*max(0,mean-ambient)*24*hd/1000
  he=m['heatingEmission'] if z['heatingDays']==hd else 1.13*bf*u*24*hd/1000
  ql=max(0,Q*f);gg=G*f+recover+he+hc;eta=b.eta(gg/ql,aa) if ql else 0;qh=max(0,ql+he+hc+hu-eta*gg);pms.append((qh,qw,hd,hrs,mean,theta,m))
 H=sum(x[0] for x in pms);days=sum(x[2] for x in pms);out=[]
 for qh,qw,hd,hrs,mean,theta,m in pms:
  q=qh+qw;sh=qw/q if q else 0
  tw={'pipe':theta,'55':55,'60':60,'40':40,'25':25,'50':50,'70':70,'mean':mean}[temp]
  T=max(40,mean+(tw-mean)*sh)
  if standby=='constant40':T=40
  if standby=='service-max':T=max(40,mean,tw)
  if standby=='heating-only':T=max(40,mean) if qh>0 else tw
  g=m['generation'];load=min(1,q/u/P/hrs);qbb=.018*(T-20)/50
  principal=u*a.loss(P,hrs,load,(89+math.log10(24))/100,(84+math.log10(24))/100,qbb,ho)
  fh=min(.5,150/(1.25*bf)**.9);fw=min(.8,5/(1.25*bf)**.35)
  if cycle=='shared':fw=fh
  if cycle=='zero':fw=fh=0
  if cycle=='dhw-only':fh=0
  cyc=.6*.25*.5*(fh*H*hd/days if days else 0)+.6*.25*.5*fw*qw
  hf=qh+(principal+cyc)*(1-sh);wf=qw+(principal+cyc)*sh
  aux=m['auxiliary'];runtime=q/(u*P);ha=aux['heatingPumpPowerKilowatts']*runtime+(u*.12*1.5*runtime if ef else 0)+(m['auxHeating']-aux['heatingTotalAuxiliaryKilowattHours']);out.append((hf+wf+ha,hf,wf,ha,qh,qw,T))
 return out

def main():
 p=argparse.ArgumentParser();p.add_argument('evidence',type=Path);p.add_argument('sources',type=Path);p.add_argument('parent',type=Path);p.add_argument('--parent-root',default='/tmp/b8c/');p.add_argument('--current-root',default=str(Path(__file__).resolve().parents[1])+'/');args=p.parse_args();E=args.evidence
 old,om,ot,oj=c.data(args.parent/'b8c-extended');new,nm,nt,nj=c.data(E/'b8d')
 selected={k for k in nt if int(new[k]['table']) in (6,10,29,35) and new[k]['semantic_case'] in ('REAL_REFERENCE','REAL_SITE')};assert len(selected)==8
 trace.update({k:ot[k] for k in selected});reg=[]
 for mode in ('default','b8c-extended'):
  for f in sorted((args.parent/mode).iterdir()):
   x=f.read_text();y=(E/mode/f.name).read_text().replace(args.current_root,args.parent_root)
   if f.suffix=='.json' and 'FINAL_RECERTIFICATION' in f.name:
    x,y=json.loads(x),json.loads(y);x.pop('generatedUtc');y.pop('generatedUtc')
   assert x==y,(mode,f.name);reg.append(dict(mode=mode,file=f.name,match=True))
 def normrow(v):return {k:x.replace(args.current_root,args.parent_root) for k,x in v.items()}
 assert all(normrow(new[k])==old[k] for k in old if k not in selected)
 assert all(nm[k]==v for k,v in om.items() if k[0] not in selected)
 assert all(nt[k]==v for k,v in ot.items() if k not in selected)
 # Only the outer diagnostic mode string is allowed to change in unselected B8A receipts.
 def normal_boundary(v):
  v=json.loads(json.dumps(v));
  if 'b8ABoiler' in v:v['b8ABoiler'].pop('mode',None)
  return v
 assert all(normal_boundary(nj[k])==normal_boundary(v) for k,v in oj.items() if k not in selected)
 checks=[];months=[];annual=[];intervals=[];indicators=[];rank=[]
 def ck(k,i,n,x,y):
  d=abs(x-y);assert math.isfinite(d) and d<=1e-8*max(1,abs(x),abs(y)),(k,i,n,x,y);checks.append(dict(case=k,month=i,quantity=n,independent=x,compiled=y,absError=d))
 for k in sorted(selected):
  t=int(new[k]['table']);ef=t<12;oldout=calc(k,1,1,1,1,'pipe','literal','weighted','inherited');out=calc(k,0,0,0,0,'55' if ef else '60','shared','weighted');cs=nj[k]['b8ABoiler']['components']
  for i,(o,orig,m,oldm) in enumerate(zip(out,oldout,nt[k]['months'],ot[k]['months']),1):
   z=m['balance'];g=m['generation'];p=m['preBalance'] if 'preBalance' in m else None;target=float(nm[k,i]['expected_heb_kwh']);actual=float(nm[k,i]['actual_heb_kwh'])
   for name,x,y in [('parentHEB',orig[0],oldm['heb']),('HEB',o[0],actual),('heatingFuel',o[1],cs[2]['energy'][i-1]),('dhwFuel',o[2],cs[0]['energy'][i-1]),('heatingAux',o[3],cs[3]['energy'][i-1]),('requiredH',o[4],z['requiredHeating']),('requiredW',o[5],z['requiredDhw']),('combinedTemp',o[6],g['combinedBoilerMeanTemperatureCelsius']),('DHWaux',0,cs[1]['energy'][i-1]),('prePostRecovery',z['preBalanceDhwRecovery'],z['finalDhwRecovery']),('DHWUnconditioned',0,m['unconditionedDhwDistribution']),('DHWConditionedMains',0,m['conditionedDhwDistribution']),('unconditionedHeatingConductance',0,m['circuit']['pipeAudit']['unconditionedConductanceWattsPerKelvin']),('storageVolume',0,g['dhwCyclingStorageVolumePerSystemLitres']),('bridge',0,g['dhwStorageBridgeMinutes']),('cycle',.5,g['dhwCyclingFactor']),('serviceTemperature',55 if ef else 60,g['dhwTemperatureBasisCelsius']),('conservation',0,nj[k]['b8ABoiler']['conservation'][i-1])]:ck(k,i,name,x,y)
   assert abs(actual-target)<=.005 and not g['eq114PrintedStorageTemperatureIsDefined']
   months.append(dict(case=k,table=t,month=i,referenceHEB=target,compiledHEB=actual,independentHEB=o[0],parentHEB=orig[0],residual=actual-target,requiredHeating=o[4],requiredDHW=o[5],heatingFuel=o[1],dhwFuel=o[2],heatingAux=o[3],combinedTemperature=o[6],sourceAdmission=False))
  assert c.strict(new[k]);annual.append(dict(case=k,table=t,compiledSpecific=new[k]['actual_annual_specific'],publishedSpecific=new[k]['official_annual_specific'],heatingFuel=sum(o[1] for o in out),dhwFuel=sum(o[2] for o in out),heatingAux=sum(o[3] for o in out),dhwAux=0))
 # Discrete hypothesis competition, no continuous fitting; the same cases are used to select and score.
 for ef in (True,False):
  keys=[k for k in selected if (int(new[k]['table'])<12)==ef];local=[]
  for h in itertools.product([0,1],[0,1],[0,1],[0,1],['pipe','25','40','50','55','60','70','mean'],['literal','shared','zero','dhw-only'],['weighted','constant40','service-max','heating-only']):
   errs=[o[0]-float(nm[k,i]['expected_heb_kwh']) for k in keys for i,o in enumerate(calc(k,*h),1)];local.append((math.sqrt(sum(x*x for x in errs)),max(map(abs,errs)),h))
  for pos,(rss,mx,h) in enumerate(sorted(local),1):rank.append(dict(family='EFH' if ef else 'MFH',rank=pos,rss=rss,maxAbs=mx,heatingMain=h[0],heatingRiser=h[1],dhwMain=h[2],dhwRiser=h[3],temperature=h[4],cycling=h[5],standby=h[6]))
  assert sorted(local)[0][2]==(0,0,0,0,'55' if ef else '60','shared','weighted')
 refs={y:a.read_tables(args.sources/n) for y,n in [(2025,'OENORM_H_5050-2_2025_10_15_de.pdf'),(2026,'OENORM_H_5050-2_2026_11_01_de.pdf')]};assert {k:v[1] for k,v in refs[2025].items()}=={k:v[1] for k,v in refs[2026].items()}
 allboilers={k:v['b8ABoiler'] for k,v in nj.items() if 'b8ABoiler' in v};assert len(allboilers)==28
 agg=0;split=0
 for k,v in sorted(allboilers.items()):
  t=int(new[k]['table']);area=v['grossArea'];cs=v['components'];assert c.strict(new[k]);assert not v['statutoryAdmission'];
  for edition,ref in refs.items():
   tab=a.TABLES[t]+int(new[k]['semantic_case']=='REAL_SITE');page,target=ref[tab]
   for j,comp in enumerate(cs):
    fs=a.FACTORS[comp['carrier']];energy=comp['annualKWh'];lo,hi=a.bounds(target,j,fs,area);ok=lo<=energy<=hi;assert ok,(k,edition,comp['name'],energy,lo,hi)
    intervals.append(dict(case=k,edition=edition,table=tab,page=page,component=comp['name'],energy=energy,lower=lo,upper=hi,passInterval=ok))
    for metric,field,f,row in zip(a.METRICS,a.FIELDS,fs,target):
     val=energy*f/area;ck(k,0,metric+'_'+comp['name'],val,comp[field]);ok=abs(val-row[j])<=.005;assert ok
     indicators.append(dict(case=k,edition=edition,component=comp['name'],metric=metric,computed=val,published=row[j],passRounded=ok));split+=int(edition==2025 and ok)
   for i,row in enumerate(target):
    val=sum(comp['annualKWh']*a.FACTORS[comp['carrier']][i] for comp in cs)/area;ok=abs(val-row[4])<=.005;agg+=int(edition==2025 and ok)
    indicators.append(dict(case=k,edition=edition,component='aggregate',metric=a.METRICS[i],computed=val,published=row[4],passRounded=ok))
 assert sum(map(c.strict,new.values()))==44 and sum(map(c.strict,old.values()))==36
 for n,rows in [('independent_checks',checks),('monthly_comparison',months),('annual_comparison',annual),('h5050_component_intervals',intervals),('h5050_indicators',indicators),('discrete_hypothesis_ranking',rank),('parent_receipt_regression',reg)]:a.write(E/(n+'.csv'),rows)
 result=dict(release='WP23_R7H6E5D5B8D',statutoryAdmission=False,sourceExactPassCount=0,strictCompleteAll113=44,strictCompleteBoilers=28,newMonthlyPass=96,maximumMonthlyResidual=max(abs(x['residual']) for x in months),independentChecks=len(checks),maximumAbsArithmeticDifference=max(x['absError'] for x in checks),componentIntervalsPerEdition=len(intervals)//2,serviceIndicatorsPerEdition=split,aggregateIndicatorsPerEdition=agg,unselectedVectors=105,parentReceiptComparisons=len(reg),hypotheses=len(rank),sourceHashes={f.name:hashlib.sha256(f.read_bytes()).hexdigest() for f in sorted(args.sources.glob('*.pdf'))})
 (E/'summary.json').write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result,indent=2))
if __name__=='__main__':main()
