#!/usr/bin/env python3
"""Independent B8110-5 Annex C and H5056 DHW/two-pipe audit. No fitted inputs.
Requires numpy; original source constants transcribed from A.1, B.4, C.1/C.2.
Reference-site alternative is conditional, nonposting and not selected by target proximity.
"""
import argparse,calendar,collections,csv,json,math
from pathlib import Path
import numpy as np
p=argparse.ArgumentParser();p.add_argument('runs',type=Path);p.add_argument('baseline',type=Path);p.add_argument('out',type=Path);a=p.parse_args();a.out.mkdir(parents=True,exist_ok=True)
checks=collections.Counter();freq=[];hp=[];district=[];reg=[];hist=[]
def check(k,b):
    if not b: raise AssertionError(k)
    checks[k]+=1
def near(k,x,y,tol=1e-6):check(k,math.isfinite(x) and math.isfinite(y) and abs(x-y)<=tol)
def v(obj,key,i):return list(obj[key].values())[i]
def load(mode,name):return json.loads((a.runs/mode/name).read_text())
def csvread(p):return list(csv.DictReader(p.open()))
def save(name,rs):
    with (a.out/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rs[0]));w.writeheader();w.writerows(rs)
def index(mode):return {(r['id'],int(r['month'])):r for r in csvread(a.runs/mode/'H5056_2_MONTHLY_1356.csv')}
def refzone(x,mode):return (x['data']['heatPump'] if mode.startswith('mixed') else x['data']['parent']['reference'])['heating']['zones'][0]
D=np.array([calendar.monthrange(2025,m)[1] for m in range(1,13)])
RK=np.array([.47,2.73,6.81,11.62,16.20,19.33,21.12,20.56,17.03,11.64,6.16,2.19])
ZA_A=np.array([-.379,2.260,6.940,12.160,16.462,20.071,21.774,21.181,17.296,11.500,5.870,1.699]);ZA_B=np.array([-.423,-.458,-.521,-.613,-.602,-.610,-.597,-.607,-.495,-.413,-.486,-.566]);SK=ZA_A+7.5*ZA_B
AD=np.array([7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8]);AM=np.array([3.2,6.3,6.7,6.1,6.4,5.8,6.1,6.0,6.6,5.4,4.8,3.8])
res=Path(__file__).resolve().parents[1]/'src/IVANCALC.Eaw.Normative.At2025/Resources'
r=json.loads((res/'reference-climate.json').read_text());za=next(r for r in json.loads((res/'semi-synthetic-climate-amplitudes.json').read_text())['regions'] if r['code']=='ZA');zab=next(r for r in json.loads((res/'temperature-regression-coefficients.json').read_text())['regions'] if r['code']=='ZA')['elevationBands'][0]
for arr,other in [(RK,r['monthlyTemperatureCelsius']),(AD,za['dailyAmplitudeKelvin']),(AM,za['monthlyAmplitudeKelvin']),(ZA_A,zab['a']),(ZA_B,zab['b'])]:
    for x,y in zip(arr,other):near('original climate source cell',x,y,1e-12)
def bins(means):
    # Day 15 anchor; month end is intersection; cyclic slope system from prose.
    A=np.diag(D-15.).astype(float)
    for i in range(12):A[i,(i+1)%12]=15.
    k=np.linalg.solve(A,np.roll(means,-1)-means);out=[]
    for i in range(12):
        n=int(D[i]); c=collections.Counter();temps=[]
        for d in range(1,n+1):
            daily=means[i]+(d-15)*k[i]+(AM[i]-abs(14*k[i]))*math.sin(2*math.pi*d/n)
            rnd=lambda x: int(math.copysign(math.floor(abs(x)+.5),x))
            for h in range(1,25):
                t=daily-AD[i]*math.cos(2*math.pi*h/24);temps.append(t);c[(rnd(daily),rnd(t))]+=1
        check('full monthly calendar',sum(c.values())==n*24)
        near('Annex C month end continuity',means[i]+(n-15)*k[i],means[(i+1)%12]-15*k[(i+1)%12],1e-10)
        out.append((c,float(np.mean(temps)),sum(t[1]*count for t,count in c.items())/(n*24),float(k[i])))
    return out
clim={'off':bins(RK),'1':bins(SK)}
for flag,means in [('off',RK),('1',SK)]:
    for i,(c,mean,binned,slope) in enumerate(clim[flag]):
        freq.append(dict(frequency='RK+ZA amplitudes' if flag=='off' else 'SK ZA 750m',month=i+1,input_mean=means[i],hour_mean=mean,mean_bias=mean-means[i],binned_mean=binned,slope=slope,hours=sum(c.values()),joint_cells=len(c)))
        for (dc,hc),n in sorted(c.items()):hist.append(dict(frequency=flag,month=i+1,daily_class=dc,hourly_class=hc,hours=n))
for base,old in [('mixed','mixed'),('hp','hp-default-rating')]:
    for name in ['H5056_2_FINAL_RECERTIFICATION_113.csv','H5056_2_MONTHLY_1356.csv']:
        x=a.runs/(base+'-off')/name;y=a.baseline/old/name;check('unchanged reference baseline CSV',x.read_bytes()==y.read_bytes());reg.append(dict(mode=base,file=name,rows=len(csvread(x)),byte_identical=True))
    by={flag:{x['id']:x for x in load(base+'-'+flag,'maximum-reference-trace.json')} for flag in ['off','1']};ix={f:index(base+'-'+f) for f in by}
    for id in by['off']:
        z0=refzone(by['off'][id],base);z1=refzone(by['1'][id],base)
        for key in ['usefulSpaceHeatingDemandKilowattHours','usefulDhwHeatDemandKilowattHours','dhwLosses','heatingPeriod','auxiliaryEnergy']:
            # HP runtime receipt can change, but normative distribution/storage auxiliary fields cannot.
            if key=='auxiliaryEnergy':continue
            check('unchanged building and DHW input '+key,z0[key]==z1[key])
        for i in range(12):
            m=i+1;loss=z0['dhwLosses'];s0=z0['finalBalance']['serviceBalanceMonths'][i];s1=z1['finalBalance']['serviceBalanceMonths'][i]
            bf=loss['totalReferenceFloorAreaSquareMetres'];bgf=loss['grossFloorAreaPerSystemSquareMetres'];h=int(D[i])*24;circ=loss['circulationDistributionLengthPerSystemMetres']>0;sink=loss['storageMeanTemperatureCelsius'];pipe=sink if circ else 23+37*(1-math.exp(-bf/1550));
            near('B8110 T9 useful DHW reference',s0['usefulDhw'],bgf*(28 if circ else 21)*D[i]/1000)
            near('reference BF',bf,.8*bgf);near('reference emission',v(loss,'emissionLosses',i),.083*bf*h/1000)
            co=(pipe-20)*.05*bf*(2 if circ else 1)*.24*1.25*h/1000;un=(pipe-(20+RK[i])/2)*(7+.013*bf+((6+.013*bf) if circ else 0))*.24*1.5*h/1000;br=.2*bf*h/1000
            near('reference Eq32',v(loss,'conditionedDistributionLosses',i),co);near('reference Eq33',v(loss,'unconditionedDistributionLosses',i),un);near('reference Eq34',v(loss,'branchTemperatureChangeLosses',i),br);near('reference Eq29',v(loss,'distributionLosses',i),co+un+br)
            store=((.4+.2*max(250,2.5*bf)**.4)/(24*45)+.66/1000)*(sink-(20+RK[i])/2)*h;near('reference conditional Eq35',v(loss,'storageLosses',i),store)
            near('reference Eq143 inlet',s0['requiredDhw'],s0['usefulDhw']+.083*bf*h/1000+co+un+br+store-.5*(s0['dhwDistributionAuxiliaryBeforeGeneration']+s0['dhwExchangerAuxiliaryBeforeGeneration']))
            for k in ['requiredDhw','requiredHeating','usefulDhw','baseGains','finalDhwRecovery']:near('fixed service heat '+k,s0[k],s1[k]);
            for k in ['auxiliaryEnergyHeating','auxiliaryEnergyDhw']:near('fixed normative auxiliary '+k,v(z0['ledger'],k,i),v(z1['ledger'],k,i))
            for flag,z in [('off',z0),('1',z1)]:
                c,mean,binned,slope=clim[flag][i];cells=[k for k in z['referenceHeatPumpCrossClassCells'] if k['month']==m];actual=collections.Counter({(k['dailyClass'],k['hourlyClass']):k['calendarHours'] for k in cells});check('independent source-frequency histogram',actual==c)
                sink=loss['storageMeanTemperatureCelsius'];q=s0['requiredDhw'];ed=0;weights=collections.defaultdict(lambda:[0.,0.])
                for k in cells:
                    weights[k['hourlyClass']][0]+=k['dhw'];weights[k['hourlyClass']][1]+=k['calendarHours'];
                    e=k['dhw']*(sink-k['hourlyClass'])/(.36*(sink+273.15)*k['partLoad']);near('Eq128/141 DHW electric',e,k['dhwDrive']);ed+=e
                for qq,hh in weights.values():near('Eq142/144 hourly marginal DHW allocation',qq,q*hh/(D[i]*24))
                near('annual ledger monthly DHW electric',ed,v(z['finalBalance'],'dhwComponentKilowattHours',i));
                r=ix[flag][id,m];hp.append(dict(mode=base,frequency=flag,id=id,month=m,required_dhw=q,required_rh=s0['requiredHeating'],distribution_loss=v(loss,'distributionLosses',i),storage_loss=v(loss,'storageLosses',i),mean_source=binned,dhw_drive=ed,rh_drive=v(z['finalBalance'],'heatingComponentKilowattHours',i),dhw_aux=v(z['ledger'],'auxiliaryEnergyDhw',i),rh_aux=v(z['ledger'],'auxiliaryEnergyHeating',i),heb=float(r['actual_heb_kwh']),target=float(r['expected_heb_kwh']),residual=float(r['actual_heb_kwh'])-float(r['expected_heb_kwh'])))
for mode in ['printed','shared-runtime','gross-runtime','fan-runtime','central-all']:
    ix=index(mode)
    for x in load(mode,'service-balance-trace.json'):
        if x['table'] not in (25,30,36):continue
        id=x['id'];z=x['data']['zone'];l=z['dhwLosses'];n=l['systemUnitCount'];bf=l['referenceFloorAreaPerSystemSquareMetres'];t=l['twoPipe'];circ=t is not None
        near('Annex D per-unit area',bf*n,l['totalReferenceFloorAreaSquareMetres']);
        for k,q in [('distributionLengthPerSystemMetres',7+.013*bf),('riserLengthPerSystemMetres',.05*bf),('circulationDistributionLengthPerSystemMetres',(6+.013*bf) if circ else 0),('circulationRiserLengthPerSystemMetres',.05*bf if circ else 0),('branchLengthPerSystemMetres',.2*bf)]:near('T7 geometry '+k,l[k],q)
        for i in range(12):
            m=i+1;h=int(D[i])*24;outdoor=z['heatingPeriod']['months'][i]['monthlyMeanOutdoorTemperatureCelsius'];near('B8110 climate mean',outdoor,(SK if 'SITE' in id else RK)[i]);s=z['finalBalance']['serviceBalanceMonths'][i];near('B8110 T9 district useful DHW',s['usefulDhw'],l['grossFloorAreaPerSystemSquareMetres']*n*28*D[i]/1000);near('district Eq28 emission',v(l,'emissionLosses',i),.083*bf*n*h/1000);near('district Eq35 storage',v(l,'storageLosses',i),(l['storageDailyStandbyLossPerSystemKilowattHours']/(24*45)+l['storageConnectionLossPerSystemWattsPerKelvin']/1000)*(60-20)*h*n);qbr=.2*bf*n*h/1000;near('Eq34 branch thermal loss',qbr,v(l,'branchTemperatureChangeLosses',i));
            co=v(l,'conditionedDistributionLosses',i);un=v(l,'unconditionedDistributionLosses',i);theta=v(l,'meanPipeTemperatureCelsius',i);qdis=l['distributionPipeHeatEmissionWattsPerMetreKelvin'];qris=l['riserPipeHeatEmissionWattsPerMetreKelvin'];qc=l['circulationPipeHeatEmissionWattsPerMetreKelvin'];fdis=l['distributionEquivalentLengthFactor'];fris=l['riserEquivalentLengthFactor'];
            fullco=(theta-20)*(l['riserLengthPerSystemMetres']*qris+l['circulationRiserLengthPerSystemMetres']*qc)*fris*n*h/1000
            fullun=(theta-(20+outdoor)/2)*(l['distributionLengthPerSystemMetres']*qdis+l['circulationDistributionLengthPerSystemMetres']*qc)*fdis*n*h/1000
            frac=t['runtimeFractions'][i] if circ else 1.;near('Eq32 conditioned pipe',co,fullco*frac);near('Eq33 unconditioned pipe',un,fullun*frac);near('Eq29 total loss',co+un+qbr,v(l,'distributionLosses',i));
            qh=v(z,'usefulSpaceHeatingDemandKilowattHours',i);tw=s['requiredDhw'];runtime_delta=None
            if circ:
                P=t['combinedHeatExchangerPowerPerSystemKilowatts']*n;near('T36 full conditioned',v(t,'fullTimeConditionedSharedLosses',i),fullco);near('T36 full unconditioned',v(t,'fullTimeUnconditionedSharedLosses',i),fullun);near('T36 Eq1/2 max temperature',theta,max(60,z['heatingDistribution']['months'][i]['meanHeatingCircuitTemperatureCelsius'] or 0));
                runtime_delta=P*h*frac-qh-tw
                # Gross mode uses the pre-credit Q* numerator. Check the actual posted boundary, no fitted runtime.
                qgross=s['usefulDhw']+v(l,'emissionLosses',i)+v(l,'distributionLosses',i)+v(l,'storageLosses',i)
                near('T36 Eq3 '+mode, P*h*frac,qh+(qgross if mode=='gross-runtime' else tw),1e-5)
            r=ix[id,m];district.append(dict(mode=mode,id=id,month=m,units=n,reference_area_per_unit=bf,theta=theta,shared_fraction=frac,full_co=fullco,full_un=fullun,conditioned_loss=co,unconditioned_loss=un,branch_loss=qbr,storage_loss=v(l,'storageLosses',i),required_dhw=tw,rh_useful=qh,eq3_net_numerator_delta=runtime_delta,dhw_aux=v(z['ledger'],'auxiliaryEnergyDhw',i),rh_aux=v(z['ledger'],'auxiliaryEnergyHeating',i),heb=float(r['actual_heb_kwh']),target=float(r['expected_heb_kwh']),residual=float(r['actual_heb_kwh'])-float(r['expected_heb_kwh'])))
annual=[]
for group,rs in [('HP',hp),('district',district)]:
    keys=sorted(set((r['mode'],r.get('frequency',''),r['id']) for r in rs))
    for m,f,id in keys:
        rr=[r for r in rs if (r['mode'],r.get('frequency',''),r['id'])==(m,f,id)];check('annual vector complete',len(rr)==12);annual.append(dict(group=group,mode=m,frequency=f,id=id,heb=sum(r['heb'] for r in rr),target=sum(r['target'] for r in rr),residual=sum(r['residual'] for r in rr),max_monthly_abs=max(abs(r['residual']) for r in rr),monthly_rmse=math.sqrt(sum(r['residual']**2 for r in rr)/12),months_matched=sum(abs(r['residual'])<=.011 for r in rr),dhw_aux=sum(r['dhw_aux'] for r in rr),rh_aux=sum(r['rh_aux'] for r in rr),dhw_drive=sum(r['dhw_drive'] for r in rr) if group=='HP' else None))
for name,rows in [('climate-frequency.csv',freq),('climate-histogram.csv',hist),('hp-months.csv',hp),('tertiary-months.csv',district),('annual-comparison.csv',annual),('regression.csv',reg)]:save(name,rows)
s=dict(assertions=sum(checks.values()),checks=dict(checks),hp_months=len(hp),tertiary_months=len(district),regression_rows=sum(r['rows'] for r in reg),strict_admission='HOLD',new_cases_admitted=0);(a.out/'summary.json').write_text(json.dumps(s,indent=2));print(json.dumps(s,indent=2))
