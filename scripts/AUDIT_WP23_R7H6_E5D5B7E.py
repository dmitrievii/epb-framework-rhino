#!/usr/bin/env python3
"""Independent scalar EFH/MFH district heating replay, no oracle input to forward model.
Non-admitted pre-2025 pipe era, full-active-month, Eq108 runtime and 220 kW counterfactual
are explicit. Printed NAT used for site; no runtime source or target-derived coefficient changes.
"""
import argparse,csv,json,math,hashlib,subprocess,re
from pathlib import Path
import AUDIT_WP23_R7H6_E5D5B7B as b
TOL=.0050001
TARGET_BUILDING={22:[93105.66,72182.15,57265.01,29963.57,7602.62,0,0,0,5253.06,33111.81,61276.30,84550.86],28:[12874.32,8675.73,4464.16,326.81,0,0,0,0,0,750.64,6484.30,11275.50]}

def write(path,rows):
    with path.open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)

def geometry(table,site):
    # B8110-6-2 Tables 1-3 and 6-8, B8110-6-1 Eq12, Sec 9.3.1.2.
    if table==7:
        bgf,bf,vol,lt,lv,qi,g,sh,win,cap=b.BGF,b.BF,b.V,b.LT,b.LV,b.QI,.65,.65,(12,9.6,2.4),10*b.V
    else:
        length,width,height=91.39,10.74,9.35
        area=length*width; bgf=3*area;bf=.8*bgf;vol=area*height
        wall=2*(length+width)*height;u,uw,g=(1.39,2.9,.77) if table==22 else (.10,.70,.46)
        base=(wall-362.88)*u+362.88*uw+1.8*area*u
        lt=base+max(.1*base,.2*(.75-base/(wall+2*area))*base)
        lv=.34*bf*2.6*.38;qi=4.0625;sh=.50;win=(8.35,207.56+138.62,8.35);cap=20*vol
    t,s,ew,n,nat=b.climate(site);tau=cap/(lt+lv); a=1+tau/15
    return bgf,bf,lt,lv,tau,a,t,nat,[(qi*bf*24*d/1000+(win[0]*ss+win[1]*ee+win[2]*nn)*.7*g*sh*.9*.98) for d,ss,ee,nn in zip(b.DAYS,s,ew,n)]

def dhw(table,bgf,bf,t,d,pipe_u=.24):
    efh=table==7; rate=21 if efh else 28; hours=24*d; theta=55 if efh else 23+37*(1-math.exp(-bf/1550)); ambient=20 if efh else .5*(20+t)
    q=rate*bgf*d/1000;e=.083*bf*hours/1000
    ldist=7+.013*bf;lr=.05*bf;lc=6+.013*bf if efh else 0;lcr=.05*bf if efh else 0
    pipes=pipe_u*((ldist+lc)*1.7+(lr+lcr)*1.35)*max(0,theta-ambient)*hours/1000
    branch=.20*bf*2.42*hours/1000; rec=e+branch+(pipes if efh else 0)
    circ=.001*(27+.011*bf)*hours if efh else 0;p=rate*bf*6/1000;ex=.005*(44+.076*bf)*2.5*q/p
    tw=q+e+pipes+branch-.5*(circ+ex)
    return dict(useful=q,emission=e,pipes=pipes,branch=branch,recovery=rec,circ=circ,nominal=p,exchanger=ex,required=tw,heb=1.02*tw+circ+ex,temperature=theta,ambient=ambient)

def util(loss,g,a):return b.eta(g/loss,a) if loss>0 else 0

def building_heating(loss,g,a):return max(0,loss-util(loss,g,a)*g) if loss>0 and g/loss<=2 else 0

def calculate(table,site,full,pipe_u=.24):
    bgf,bf,lt,lv,tau,a,t,nat,gains=geometry(table,site);efh=table==7
    losses=[(lt+lv)*(20-v)*24*d/1000 for v,d in zip(t,b.DAYS)]
    ws=[dhw(table,bgf,bf,v,d,pipe_u) for v,d in zip(t,b.DAYS)]
    raw=[(g+w['recovery'])/l for g,w,l in zip(gains,ws,losses)]
    gamma=[x if x>=0 else next(raw[(i+j)%12] for j in range(1,13) if raw[(i+j)%12]>0) for i,x in enumerate(raw)]
    out=[]
    for i,(l,g,v,d,w) in enumerate(zip(losses,gains,t,b.DAYS,ws)):
        active=building_heating(l,g+w['recovery'],a)>1e-12; days=d if active else 0
        lo,hi=sorted(((gamma[(i-1)%12]+gamma[i])/2,(gamma[i]+gamma[(i+1)%12])/2));lim=(a+1)/a
        if hi<lim:f=1.
        elif lo>lim:f=0.
        elif gamma[i]>lim:f=.5*(lim-lo)/(gamma[i]-lo)
        else:f=.5+.5*(lim-gamma[i])/(hi-gamma[i])
        if full:f=float(active)
        tl=20-(15+tau)*(g+w['recovery'])/((30+tau)*(lt+lv)*.001*24*d)
        load=max(0,(tl-v)/(tl-nat)); mean=20+42.5*load**(1/1.3)
        emit=(2.08 if efh else 1.50)*bf*24*days/1000
        hbranch=.7*bf*(.45*1.09 if efh else (.0249*20+.344)*1.04)
        hmain=pipe_u*((7.5+.048*bf)*1.7+.1*bf*1.35)
        cond=(hbranch+(hmain if efh else 0))*max(0,mean-20)*24*days/1000
        uncond=(0 if efh else hmain)*max(0,mean-(20+v)/2)*24*days/1000
        rec=emit+cond; lf=max(0,l*f); gf=g*f+rec+w['recovery']; eta=util(lf,gf,a)
        h=max(0,lf+emit+cond+uncond-eta*gf)
        aux=.001*(44+.076*bf)*h/w['nominal']
        heb=1.02*h+aux+w['heb']
        # Declared boiler-labelled P_RH,KN,kom=220 kW is not P_TW,WT. Isolate heating pump only.
        alt220=heb-aux+.001*(44+.076*bf)*h/220 if not efh else heb
        out.append(dict(month=i+1,days=d,bgf=bgf,bf=bf,lt=lt,lv=lv,tau=tau,a=a,te=v,nat=nat,baseGains=g,signedLoss=l,buildingDemand=building_heating(l,g,a),active=active,heatingDays=days,fraction=f,mean=mean,heatingEmission=emit,heatingDistribution=cond+uncond,recoverableHeating=rec,requiredHeating=h,heatingAux=aux,heb=heb,alt220Heb=alt220,**{'dhw_'+k:val for k,val in w.items()}))
    return out

def main():
    p=argparse.ArgumentParser();p.add_argument('evidence',type=Path);p.add_argument('parent_evidence',type=Path);p.add_argument('sources',type=Path);args=p.parse_args();E=args.evidence;P=args.parent_evidence
    # The January 2019 source is NOT the November 2019 contemporaneous edition.
    page=subprocess.check_output(['pdftotext','-f','11','-l','11','-layout',str(args.sources/'OENORM_B_8110-5_2019_01_15_de.pdf'),'-'],text=True);n=' '.join(page.split());assert re.search(r'Nutzungseinheiten\s+–\s+2,6875\s+–\s+0,41\s+0,59\s+21',n) and '2019 03 15' in n
    assert len(re.findall(r'einheiten\s+–\s+4,0625\s+–\s+0,36\s+0,64\s+28',n))==2
    current=subprocess.check_output(['pdftotext','-layout',str(args.sources/'OENORM_B_8110-5_2025_10_15_de.pdf'),'-'],text=True);cn=' '.join(current.split());assert re.search(r'Nutzungseinheiten\s+–\s+2,687 5\s+–\s+0,41\s+0,59\s+21',cn) and len(re.findall(r'Nutzungseinheiten\s+–\s+4,062 5\s+–\s+0,36\s+0,64\s+28',cn))==2
    assert (E/'default/H5056_2_MONTHLY_1356.csv').read_bytes()==(P/'default/H5056_2_MONTHLY_1356.csv').read_bytes()
    assert all((E/(m+'.exit')).read_text().strip()=='2' for m in ['default','exact-full','exact-fraction'])
    rows=[]; diffs=[]; annual=[]; building=[]; temps=[]; checks=0
    parent={x['id']:x['data'] for x in json.loads((P/'b7d-cross-pre2025-full-runtime/service-balance-trace.json').read_text())}
    for mode in ('exact-full','exact-fraction'):
        D={x['id']:x['data'] for x in json.loads((E/mode/'service-balance-trace.json').read_text())}; targets={(x['id'],int(x['month'])):float(x['expected_heb_kwh']) for x in csv.DictReader((E/mode/'H5056_2_MONTHLY_1356.csv').open())}
        T={x['id']:x['data'] for x in json.loads((E/mode/'b5-boundary-trace.json').read_text())}
        for table in (7,22,28):
            for site in (False,True):
                case=f'T{table}-F{3 if site else 1}-REAL_{"SITE" if site else "REFERENCE"}'; d=D[case]; r=calculate(table,site,mode=='exact-full'); temp=T[case]; final=list(temp['finalPipeTemperature'].values())
                temps.append(dict(mode=mode,case=case,preBalanceReported=temp['preBalanceReportedTemperature'],storageMean=temp['storageMeanTemperature'],finalPipe=final[0],sourceExpected=r[0]['dhw_temperature'],storageInstalled=False))
                for x,m,old,ft in zip(r,d['months'],parent[case]['months'],final):
                    i=x['month'];target=targets[case,i]; comp=m['heb']; residual=x['heb']-target; z=m['balance']; c=m['circuit']; a=m['auxiliary']
                    items={'LT':(x['lt'],m['transmissionConductance']),'LV':(x['lv'],m['ventilationConductance']),'tau':(x['tau'],m['period']['timeConstantHeatingHours']),'signedLoss':(x['signedLoss'],z['signedHeatTransfer']),'baseGains':(x['baseGains'],z['baseGains']),'days':(x['heatingDays'],z['heatingDays']),'fraction':(x['fraction'],z['heatingFraction']),'mean':(x['mean'],c['meanHeatingCircuitTemperatureCelsius']),'heatingEmission':(x['heatingEmission'],m['heatingEmission']),'heatingDistribution':(x['heatingDistribution'],m['heatingDistribution']),'heatingRecovery':(x['recoverableHeating'],m['recoverableHeating']),'requiredHeating':(x['requiredHeating'],z['requiredHeating']),'heatingAux':(x['heatingAux'],m['auxHeating']),'dhwUseful':(x['dhw_useful'],z['usefulDhw']),'dhwEmission':(x['dhw_emission'],m['dhwEmission']),'dhwPipes':(x['dhw_pipes'],m['conditionedDhwDistribution']+m['unconditionedDhwDistribution']),'dhwBranch':(x['dhw_branch'],m['dhwBranch']),'dhwRecovery':(x['dhw_recovery'],z['finalDhwRecovery']),'dhwRequirement':(x['dhw_required'],z['requiredDhw']),'dhwAux':(x['dhw_exchanger'],m['dhwExchangerAux']),'dhwTemp':(x['dhw_temperature'],ft),'HEB':(x['heb'],comp)}
                    for key,(v,w) in items.items():diffs.append(dict(mode=mode,case=case,month=i,quantity=key,independent=v,compiled=w,delta=v-w,parity=abs(v-w)<=1e-7))
                    rows.append(dict(mode=mode,case=case,**x,compiled=comp,reference=target,residual=residual,compiledResidual=comp-target,compiledDeltaFromB7D=comp-old['heb'],pass_month=abs(residual)<=TOL,compiledPass=abs(comp-target)<=TOL,alt220Residual=x['alt220Heb']-target,sourceAdmission=False))
                    assert abs(x['dhw_heb']-(x['dhw_required']*1.02+x['dhw_circ']+x['dhw_exchanger']))<1e-9;checks+=1
                    assert c['normalOutdoorTemperatureCelsius']==(-13.4 if site else -13);checks+=1
                    if mode=='exact-full' and table in TARGET_BUILDING and not site:
                        bt=TARGET_BUILDING[table][i-1];building.append(dict(case=case,month=i,calculated=x['buildingDemand'],published=bt,delta=x['buildingDemand']-bt,pass_month=abs(x['buildingDemand']-bt)<=TOL))
                rr=[z for z in rows if z['mode']==mode and z['case']==case];annual.append(dict(mode=mode,case=case,maxIndependentResidual=max(abs(z['residual']) for z in rr),maxCompiledResidual=max(abs(z['compiledResidual']) for z in rr),maxCompiledDifference=max(abs(z['heb']-z['compiled']) for z in rr),annualCompiledResidual=sum(z['compiledResidual'] for z in rr)/r[0]['bgf'],max220Residual=max(abs(z['alt220Residual']) for z in rr),passedMonths=sum(z['pass_month'] for z in rr),compiledPassedMonths=sum(z['compiledPass'] for z in rr),sourceAdmission=False))
    for name,data in [('monthly_comparison',rows),('annual_comparison',annual),('independent_differential',diffs),('upstream_mfh',building),('temperature_ownership',temps)]:write(E/(name+'.csv'),data)
    # Isolate all DHW-only receipts and independently computed source-boundary components.
    summer=[]
    for r in rows:
        if r['mode']!='exact-full' or r['active']: continue
        summer.append({k:r[k] for k in ('case','month','days','bf','bgf','te','dhw_temperature','dhw_ambient','dhw_useful','dhw_emission','dhw_pipes','dhw_branch','dhw_circ','dhw_exchanger','dhw_required','dhw_heb','reference','residual')}|{'residualPerDay':r['residual']/r['days'],'impliedAuxMultiplier_DIAGNOSTIC_ONLY':1-r['residual']/(.49*r['dhw_exchanger'])})
    write(E/'summer_energy_differential.csv',summer)
    prof=[]
    for edition,filename,status in [(2019,'OENORM_B_8110-5_2019_01_15_de.pdf','Verified January edition, withdrawn 2019-03-15; not established contemporaneous with November H5056-2'),(2025,'OENORM_B_8110-5_2025_10_15_de.pdf','Verified current source')]:
        q=args.sources/filename
        prof.append(dict(edition=edition,source=filename,sha256=hashlib.sha256(q.read_bytes()).hexdigest(),efhDailyDhwWhM2=21,mfhDailyDhwWhM2=28,efhGainsWm2=2.6875,mfhGainsWm2=4.0625,status=status))
    prof.append(dict(edition=2024,source='',sha256='',efhDailyDhwWhM2='',mfhDailyDhwWhM2='',efhGainsWm2='',mfhGainsWm2='',status='Applicable edition not available; no historical source closure'))
    write(E/'historical_profile_lineage.csv',prof)
    assert len(rows)==144 and len(diffs)==3168 and len(building)==24
    assert all(z['pass_month'] for z in building)
    assert all(z['parity'] for z in diffs if z['quantity']=='HEB')
    mismatches=[z for z in diffs if not z['parity']]
    assert len(mismatches)==12 and all(z['quantity']=='baseGains' and z['month'] in (7,8) and z['case'].endswith('REAL_REFERENCE') for z in mismatches)
    gain_receipts=[]
    for z in mismatches:
        r=next(r for r in rows if (r['mode'],r['case'],r['month'])==(z['mode'],z['case'],z['month']))
        signed_transmission=r['lt']*(20-r['te'])*24*r['days']/1000
        assert abs(z['delta']+signed_transmission)<1e-7 and not r['active']
        gain_receipts.append(dict(mode=z['mode'],case=z['case'],month=z['month'],independentMinusCompiled=z['delta'],printedEq62SignedTransmission=signed_transmission,identityDelta=z['delta']+signed_transmission,heatingActive=False))
    write(E/'signed_transmission_gain_receipts.csv',gain_receipts)
    # The unmodified reference routes and non-selected site cases remain exactly the inherited candidate.
    full={x['id']:x['data'] for x in json.loads((E/'exact-full/service-balance-trace.json').read_text())}
    unchanged=0
    for case,old in parent.items():
        if case in ('T7-F3-REAL_SITE','T22-F3-REAL_SITE','T28-F3-REAL_SITE'): continue
        assert [x['heb'] for x in old['months']]==[x['heb'] for x in full[case]['months']];unchanged+=1
    assert (E/'default/service-balance-trace.json').read_bytes()==(P/'default/service-balance-trace.json').read_bytes()
    summary=dict(summerCells=len(summer),unchangedFullVectors=unchanged,comparisons=len(rows),differentials=len(diffs),parity=sum(z['parity'] for z in diffs),fullHEBParity=sum(z['parity'] for z in diffs if z['quantity']=='HEB'),upstreamMFH=len(building),upstreamMFHPass=sum(z['pass_month'] for z in building),identityChecks=checks,completePass=sum(z['passedMonths']==12 for z in annual),compiledCompletePass=sum(z['compiledPassedMonths']==12 for z in annual),sourceAdmission=False,defaultByteIdentical=True,annual=annual)
    (E/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
