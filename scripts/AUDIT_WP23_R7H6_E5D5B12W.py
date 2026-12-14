#!/usr/bin/env python3
"""Independent arithmetic replay of isolated B12W compiled receipts; not a new normative oracle."""
import csv, json, math, sys, calendar, hashlib
from pathlib import Path
runs, baseline, out = map(Path, sys.argv[1:4]); out.mkdir(parents=True,exist_ok=True)
months=[calendar.month_name[i].lower() for i in range(1,13)]
reference={25:[93105.66,72182.15,57265.01,29963.57,7602.62,0,0,0,5253.06,33111.81,61276.30,84550.86],30:[12874.32,8675.73,4464.16,326.81,0,0,0,0,0,750.64,6484.30,11275.50],36:[8783.72,5413.16,1891.07,26.41,0,0,0,0,0,99.09,3698.26,7545.56]}
modes=['printed','shared-geometry','annex-c-temp','shared-geometry-annex-c','recovery-feedback','shared-geometry-feedback','base-qh-runtime','base-qh-feedback','separate-shared-mains','separate-shared-feedback']
counts={}; ledger=[]; annual=[]; feedback=[]; controls=[]
def check(name,condition,context=''):
    if not condition: raise AssertionError((name,context))
    counts[name]=counts.get(name,0)+1
def eq(name,a,b,tol=1e-7): check(name,math.isclose(a,b,abs_tol=tol,rel_tol=1e-12),(a,b))
def v(o,k,i): return o[k][months[i]]
def eta(g,a): return a/(a+1) if abs(g-1)<1e-12 else (1-g**a)/(1-g**(a+1))
def qh(loss,gain,a):
    if loss<=0:return 0
    if gain<=0:return loss
    if gain/loss>2:return 0
    return max(0,loss-eta(gain/loss,a)*gain)
def dump(name,rows):
    with (out/name).open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def load(mode):return json.loads((runs/mode/'service-balance-trace.json').read_text())
base={x['id']:x['data']['zone'] for x in load('printed') if x['table'] in reference}
for name in ['H5056_2_MONTHLY_1356.csv','H5056_2_FINAL_RECERTIFICATION_113.csv']:
    a=(runs/'printed'/name).read_bytes(); b=(baseline/name).read_bytes(); check('baseline CSV byte identity',a==b,name)
for mode in modes:
    targets={(r['id'],int(r['month'])):float(r['expected_heb_kwh']) for r in csv.DictReader((runs/mode/'H5056_2_MONTHLY_1356.csv').open())}
    for x in load(mode):
        t=x['table']; ident=x['id']; data=x['data']; z=data['zone'];
        if t not in reference:continue
        check('validation only',data['statutoryAdmission'] is False,ident)
        d=z['dhwLosses']; n=d['systemUnitCount']; bf=d['totalReferenceFloorAreaSquareMetres']; unit=bf/n; area=data['area']; twop=t!=25; shared='shared-geometry' in mode or 'separate-shared' in mode; annexc='annex-c' in mode; usebase=mode.startswith('base-qh'); b=base[ident]; ld=(7*(1 if shared else n)+.013*bf)/n; lr=.05*unit; lc=(6*(1 if shared else n)+.013*bf)/n if twop else 0; lcr=lr if twop else 0
        for k,a in [('distributionLengthPerSystemMetres',ld),('riserLengthPerSystemMetres',lr),('circulationDistributionLengthPerSystemMetres',lc),('circulationRiserLengthPerSystemMetres',lcr),('branchLengthPerSystemMetres',.2*unit),('storageVolumePerSystemLitres',175),('systemUnitCount',36),('distributionPipeHeatEmissionWattsPerMetreKelvin',.2),('riserPipeHeatEmissionWattsPerMetreKelvin',.2),('distributionEquivalentLengthFactor',1.5),('riserEquivalentLengthFactor',1.25)]:eq('geometry and equipment',d[k],a)
        local=[]
        for i,s in enumerate(z['finalBalance']['serviceBalanceMonths']):
            days=calendar.monthrange(2025,i+1)[1];h=days*24; p=z['heatingDistribution']['months'][i]; pa=p['pipeAudit']; g=z['heatingGeneration']['months'][i]; a=z['auxiliaryEnergy']['months'][i]; l=z['ledger'];
            L=s['signedHeatTransfer']; G=s['baseGains']; A=s['numericalParameter']; f=s['heatingFraction']; Q0=qh(L,G,A); Q=v(z,'usefulSpaceHeatingDemandKilowattHours',i); qt=s['usefulDhw'];
            eq('base gain invariant',G,b['finalBalance']['serviceBalanceMonths'][i]['baseGains']); eq('heat transfer invariant',L,b['finalBalance']['serviceBalanceMonths'][i]['signedHeatTransfer']); eq('useful DHW',qt,area*.028*days)
            if mode=='printed' and 'REAL_REFERENCE' in ident:
                eq('original B8110-6-2 RK useful heating',round(Q0,2),reference[t][i],1e-8);controls.append(dict(id=ident,month=i+1,source=reference[t][i],uncredited_qh=Q0,adjusted_qh=Q))
            theta=( (Q*p['returnTemperatureCelsius']+qt*60)/(Q+qt) if annexc else max(60,p['meanHeatingCircuitTemperatureCelsius'])) if twop else 23+37*(1-math.exp(-unit/1550))
            eq('service temperature',theta,v(d,'meanPipeTemperatureCelsius',i)); ru=(20+p['monthlyOutdoorTemperatureCelsius'])/2; eq('unconditioned temperature',ru,pa['unconditionedRoomTemperatureCelsius'])
            fullc=n*(lr+lcr)*.2*1.25*max(0,theta-20)*h/1000; fullu=n*(ld+lc)*.2*1.5*max(0,theta-ru)*h/1000; branch=.2*bf*h/1000; store=n*((.4+.2*175**.4)*40/45+.66*40*24/1000)*days; em=v(d,'emissionLosses',i); credit=.5*(s['dhwDistributionAuxiliaryBeforeGeneration']+s['dhwExchangerAuxiliaryBeforeGeneration']); eq('branch loss',branch,v(d,'branchTemperatureChangeLosses',i));eq('local storage loss',store,v(d,'storageLosses',i));eq('local emission unchanged',em,v(b['dhwLosses'],'emissionLosses',i))
            r=1.; raw=1.
            if twop:
                tp=d['twoPipe']; power=n*.1*((unit*28/1000)/.036)**.7;eq('exchanger nominal rating',power,n*tp['combinedHeatExchangerPowerPerSystemKilowatts']);eq('full time conditioned loss',fullc,v(tp,'fullTimeConditionedSharedLosses',i));eq('full time unconditioned loss',fullu,v(tp,'fullTimeUnconditionedSharedLosses',i));raw=((Q0 if usebase else Q)+max(0,qt+em+branch+store-credit))/(power*h-fullc-fullu);r=min(1,max(0,raw));eq('Eq3 runtime',r,tp['runtimeFractions'][i]);check('Eq3 no clipping',0<=raw<=1,raw)
            cond=fullc*r; uncond=fullu*r; dist=cond+uncond+branch; rec=em+cond+branch+store
            for name,val,key in [('conditioned pipe loss',cond,'conditionedDistributionLosses'),('unconditioned pipe loss',uncond,'unconditionedDistributionLosses'),('DHW distribution total',dist,'distributionLosses'),('recoverable DHW heat',rec,'recoverableLosses')]:eq(name,val,v(d,key,i))
            eq('final recovery posting',rec,s['finalDhwRecovery']);reqtw=max(0,qt+em+dist+store-credit);eq('Eq38 required DHW',reqtw,s['requiredDhw']);
            hd=p['totalDistributionLossKilowattHours'];hc=p['conditionedDistributionLossKilowattHours'];eq('heating distribution energy',hd,(pa['conditionedPipePowerWatts']+pa['unconditionedPipePowerWatts'])*p['heatingDays']*pa['dailyOperatingHours']/1000);eq('heating conditioned energy',hc,pa['conditionedPipePowerWatts']*p['heatingDays']*pa['dailyOperatingHours']/1000)
            he=v(l,'heatingEmissionLosses',i); hs=v(l,'heatingStorageLosses',i); recH=he+hc; eq('recoverable heating',recH,v(z['finalBalance'],'recoverableHeatingLossesKilowattHours',i));loss=max(0,L*f);gain=max(0,G*f)+recH+rec; e=eta(gain/loss,A) if loss else (0 if gain else 1);eq('Eq17-19 utilization',e,s['utilization']);reqh=max(0,loss+he+hd+hs-e*gain);eq('Eq74 required heating',reqh,s['requiredHeating']);eq('Eq121 secondary loss',.02*(reqh+reqtw),g['secondaryHeatExchangerLossKilowattHours']);eq('generator allocation',g['heatingGenerationLossKilowattHours']+g['dhwGenerationLossKilowattHours'],g['boilerOrHeatExchangerLossKilowattHours']);heb=reqh+reqtw+g['boilerOrHeatExchangerLossKilowattHours']+a['totalSection13AuxiliaryKilowattHours'];eq('Eq14 HEB',heb,v(z,'heatingEnergyDemandKilowattHours',i));target=targets[(ident,i+1)];
            row=dict(mode=mode,id=ident,table=t,month=i+1,base_qh=Q0,adjusted_qh=Q,pre_recovery=s['preBalanceDhwRecovery'],final_recovery=rec,heating_days=p['heatingDays'],shared_temp=theta,runtime_fraction=r,raw_runtime=raw,dhw_distribution=dist,dhw_storage=store,rh_distribution=hd,required_rh=reqh,required_dhw=reqtw,generator_loss=g['boilerOrHeatExchangerLossKilowattHours'],auxiliary=a['totalSection13AuxiliaryKilowattHours'],heb=heb,target=target,delta=heb-target);ledger.append(row);local.append(row)
        it=data.get('b12WFeedback') or []
        if 'feedback' in mode:
            check('feedback receipt present',bool(it),ident)
            for j,k in enumerate(it):
                delta=max(abs(a-b) for a,b in zip(k['inputRecovery'],k['outputRecovery']));eq('feedback convergence receipt',delta,k['maxGainDelta']);
                if j: 
                    for a,b1 in zip(it[j-1]['outputRecovery'],k['inputRecovery']):eq('feedback replacement continuity',a,b1)
                feedback.append(dict(mode=mode,id=ident,iteration=j,max_gain_delta=delta,input_sum=sum(k['inputRecovery']),output_sum=sum(k['outputRecovery'])))
            check('feedback converged',it[-1]['maxGainDelta']<=1e-6,ident)
            for i,row in enumerate(local):eq('final feedback input',row['pre_recovery'],it[-1]['inputRecovery'][i]);eq('final feedback output',row['final_recovery'],it[-1]['outputRecovery'][i]);eq('final feedback HEB',row['heb'],it[-1]['heb'][i])
        else:
            for i,row in enumerate(local):eq('frozen building demand',row['adjusted_qh'],v(b,'usefulSpaceHeatingDemandKilowattHours',i))
        annual.append(dict(mode=mode,id=ident,area=area,heb=sum(r['heb'] for r in local),target=sum(r['target'] for r in local),specific=sum(r['heb'] for r in local)/area,delta=sum(r['delta'] for r in local),rmse=math.sqrt(sum(r['delta']**2 for r in local)/12),pre_recovery=sum(r['pre_recovery'] for r in local),final_recovery=sum(r['final_recovery'] for r in local),rh_distribution=sum(r['rh_distribution'] for r in local),dhw_distribution=sum(r['dhw_distribution'] for r in local),base_qh=sum(r['base_qh'] for r in local),adjusted_qh=sum(r['adjusted_qh'] for r in local),iterations=len(it)))
for name,rows in [('monthly-ledger.csv',ledger),('annual-comparison.csv',annual),('feedback-convergence.csv',feedback),('published-building-demand.csv',controls)]:dump(name,rows)
summary=dict(assertions=sum(counts.values()),checks=counts,monthly_states=len(ledger),annual_vectors=len(annual),feedback_iterations=len(feedback),feedback_cases=sum(a['iterations']>0 for a in annual),original_building_cells=len(controls),baseline_csvs=2,baseline_records=sum(sum(1 for _ in csv.DictReader((runs/'printed'/n).open())) for n in ['H5056_2_MONTHLY_1356.csv','H5056_2_FINAL_RECERTIFICATION_113.csv']))
(out/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
