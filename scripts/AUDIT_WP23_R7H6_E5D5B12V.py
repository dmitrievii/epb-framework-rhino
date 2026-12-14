#!/usr/bin/env python3
"""Independent mean-anchor and tertiary ownership replay. No fitting or production admission."""
import argparse,calendar,collections,csv,json,math,hashlib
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
RK=np.array([.47,2.73,6.81,11.62,16.20,19.33,21.12,20.56,17.03,11.64,6.16,2.19]);SK=np.array([-.379,2.260,6.940,12.160,16.462,20.071,21.774,21.181,17.296,11.500,5.870,1.699])+7.5*np.array([-.423,-.458,-.521,-.613,-.602,-.610,-.597,-.607,-.495,-.413,-.486,-.566]);AD=np.array([7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8]);AM=np.array([3.2,6.3,6.7,6.1,6.4,5.8,6.1,6.0,6.6,5.4,4.8,3.8])
def bins(means,center):
    anchor=(D+1)/2 if center else np.full(12,15.)
    A=np.diag(D-anchor).astype(float)
    for i in range(12):A[i,(i+1)%12]=anchor[(i+1)%12]
    k=np.linalg.solve(A,np.roll(means,-1)-means);out=[]
    rnd=lambda x: int(math.copysign(math.floor(abs(x)+.5),x))
    for i in range(12):
        n=int(D[i]); c=collections.Counter();temps=[]
        amp=AM[i]-abs((1-anchor[i])*k[i])
        for d in range(1,n+1):
            daily=means[i]+(d-anchor[i])*k[i]+amp*math.sin(2*math.pi*d/n)
            for h in range(1,25):
                t=daily-AD[i]*math.cos(2*math.pi*h/24);temps.append(t);c[(rnd(daily),rnd(t))]+=1
        check('full monthly calendar',sum(c.values())==n*24)
        near('cyclic line boundary',means[i]+(n-anchor[i])*k[i],means[(i+1)%12]-anchor[(i+1)%12]*k[(i+1)%12],1e-10)
        mean=float(np.mean(temps));binned=sum(t[1]*count for t,count in c.items())/(n*24)
        if center:near('discrete raw monthly mean',mean,means[i],1e-12)
        out.append((c,mean,binned,float(k[i]),amp,float(anchor[i])))
    return out
clim={(f,c):bins(means,c=='1') for f,means in [('off',RK),('1',SK)] for c in ['off','1']}
for (f,c),months in clim.items():
    for i,(h,mean,binned,slope,amp,anchor) in enumerate(months):
        inputmean=(RK if f=='off' else SK)[i];freq.append(dict(frequency=f,mean_centered=c,month=i+1,input_mean=inputmean,raw_mean=mean,raw_bias=mean-inputmean,binned_mean=binned,anchor=anchor,slope=slope,modified_amplitude=amp,hours=sum(h.values())))
        for (dc,hc),n in sorted(h.items()):hist.append(dict(frequency=f,mean_centered=c,month=i+1,daily_class=dc,hourly_class=hc,hours=n))
def regression(new,old):
    for name in ['H5056_2_FINAL_RECERTIFICATION_113.csv','H5056_2_MONTHLY_1356.csv']:
        x=a.runs/new/name;y=a.baseline/old/name;check('unchanged baseline CSV',x.read_bytes()==y.read_bytes());reg.append(dict(mode=new,file=name,rows=len(csvread(x)),byte_identical=True))
for base in ['mixed','hp']:
    for f in ['off','1']:
        regression(base+'-'+f+'-off',base+'-'+f)
        basepath=base+'-'+f+'-off';by0={x['id']:refzone(x,base) for x in load(basepath,'maximum-reference-trace.json')}
        for c in ['off','1']:
            mode=base+'-'+f+'-'+c;ix=index(mode)
            for x in load(mode,'maximum-reference-trace.json'):
                id=x['id'];z=refzone(x,base);z0=by0[id];loss=z['dhwLosses'];bf=loss['totalReferenceFloorAreaSquareMetres'];sink=loss['storageMeanTemperatureCelsius'];
                # OIB RL6 §8.1/8.3 explicitly pre-2025 equal-diameter, insulated fittings; H5056 Tables 10–16.
                for key,val in [('distributionPipeHeatEmissionWattsPerMetreKelvin',.24),('riserPipeHeatEmissionWattsPerMetreKelvin',.24),('distributionEquivalentLengthFactor',1.5),('riserEquivalentLengthFactor',1.25),('storageVolumePerSystemLitres',max(250,2.5*bf)),('storageDailyStandbyLossPerSystemKilowattHours',.4+.2*max(250,2.5*bf)**.4),('storageConnectionLossPerSystemWattsPerKelvin',.66),('storageMeanTemperatureCelsius',45 if bf<200 else 60)]:near('reference OIB/Table10-16 '+key,loss[key],val)
                for key in ['usefulSpaceHeatingDemandKilowattHours','usefulDhwHeatDemandKilowattHours','dhwLosses','heatingPeriod']:check('fixed thermal state '+key,z[key]==z0[key])
                for i in range(12):
                    m=i+1;s=z['finalBalance']['serviceBalanceMonths'][i];s0=z0['finalBalance']['serviceBalanceMonths'][i]
                    for key in ['requiredDhw','requiredHeating','baseGains','finalDhwRecovery']:near('fixed generator inlet '+key,s[key],s0[key])
                    for key in ['auxiliaryEnergyHeating','auxiliaryEnergyDhw']:near('fixed service auxiliary '+key,v(z['ledger'],key,i),v(z0['ledger'],key,i))
                    h,mean,binned,*_=clim[f,c][i];cells=[k for k in z['referenceHeatPumpCrossClassCells'] if k['month']==m];actual=collections.Counter({(k['dailyClass'],k['hourlyClass']):k['calendarHours'] for k in cells});check('independent compiled histogram',actual==h)
                    ed=eh=0.;weights=collections.defaultdict(lambda:[0.,0.])
                    for k in cells:
                        weights[k['hourlyClass']][0]+=k['dhw'];weights[k['hourlyClass']][1]+=k['calendarHours'];e=k['dhw']*(sink-k['hourlyClass'])/(.36*(sink+273.15)*k['partLoad']);near('independent DHW electric cell',e,k['dhwDrive']);ed+=e;eh+=k['heatingDrive'];check('capacity occupancy',-1e-10<=k['occupancy']<=1+1e-10)
                    for qq,hh in weights.values():near('Eq144 hourly marginal',qq,s['requiredDhw']*hh/(D[i]*24))
                    near('DHW electric total',ed,v(z['finalBalance'],'dhwComponentKilowattHours',i));near('RH electric total',eh,v(z['finalBalance'],'heatingComponentKilowattHours',i))
                    r=ix[id,m];hp.append(dict(mode=base,frequency=f,mean_centered=c,id=id,month=m,required_dhw=s['requiredDhw'],required_rh=s['requiredHeating'],dhw_drive=ed,rh_drive=eh,heb=float(r['actual_heb_kwh']),target=float(r['expected_heb_kwh']),residual=float(r['delta_kwh'])))
# Distinguish centralization from removing a component. Earlier modes are preserved exactly.
for mode in ['printed','central-all','shared-runtime','gross-runtime']:regression(mode,mode)
for mode in ['printed','local-store','central-store','central-exchanger','central-all','shared-runtime','gross-runtime','central-circ-retain','central-hx-retain','central-both-retain']:
    ix=index(mode)
    for x in load(mode,'service-balance-trace.json'):
        if x['table'] not in (25,30,36):continue
        id=x['id'];z=x['data']['zone'];l=z['dhwLosses'];n=l['systemUnitCount'];bf=l['referenceFloorAreaPerSystemSquareMetres'];area=n*bf;g=z['heatingGeneration'];aux=z['auxiliaryEnergy'];pwr=.1*(bf/1000*28/.036)**.7;circ=l['circulationDistributionLengthPerSystemMetres']>0
        for key in ['dhwTransferPowerPerSystemKilowatts','combinedTransferPowerPerSystemKilowatts']:near('Eq43 and §8.5.7 rating',g['combinedHeatExchangerPowerResolution'][key],pwr)
        for i in range(12):
            m=i+1;h=int(D[i])*24;s=z['finalBalance']['serviceBalanceMonths'][i];gm=g['months'][i];q=s['usefulDhw'];t=2.5*q/(n*pwr);near('combined thermal inlet',gm['requiredCombinedKilowattHours'],s['requiredHeating']+s['requiredDhw']);qgen=gm['requiredCombinedKilowattHours'];days=max(D[i],z['heatingPeriod']['months'][i]['heatingDays']);
            near('Eq121 secondary loss',gm['secondaryHeatExchangerLossKilowattHours'],.02*qgen);near('Eq122 standby once per local exchanger',gm['tertiaryHeatExchangerLossKilowattHours'],n*.7*pwr*45*days/1000);near('combined allocation conservation',gm['heatingGenerationLossKilowattHours']+gm['dhwGenerationLossKilowattHours'],gm['secondaryHeatExchangerLossKilowattHours']+gm['tertiaryHeatExchangerLossKilowattHours'])
            wc=(.001*(27+.011*area)*h if mode in ['central-all','central-circ-retain','central-both-retain'] else n*.001*(27+.011*bf)*h) if circ else 0.
            ws=n*.001*(44+.076*bf)*t if mode in ['printed','local-store','central-circ-retain','central-hx-retain','central-both-retain'] else .001*(44+.076*area)*t if mode=='central-store' else 0.
            wt=n*.005*(44+.076*bf)*t if mode in ['printed','central-circ-retain'] else 0. if mode in ['local-store','central-store'] else .005*(44+.076*area)*t
            near('Eq226 circulation owner',v(aux,'dhwDistributionAuxiliary',i),wc);near('Eq227 storage owner',v(aux,'dhwStorageAuxiliary',i),ws);near('Eq229 exchanger owner',v(aux,'dhwHeatExchangerAuxiliary',i),wt);near('DHW generation auxiliary zero',v(aux,'dhwGenerationAuxiliary',i),0);near('RH generation auxiliary zero',v(aux,'heatingGenerationAuxiliary',i),0);near('DHW auxiliary ledger',v(z['ledger'],'auxiliaryEnergyDhw',i),wc+ws+wt)
            rt=gm['runtimeHours'];near('Eq108 equivalent runtime',rt,qgen/(n*pwr));r=ix[id,m];district.append(dict(mode=mode,id=id,month=m,power_per_unit_kw=pwr,total_power_kw=n*pwr,required_heat=qgen,eq108_hours=rt,calendar_hours=h,eq108_ratio=rt/h,physical_minimum_mean_power_per_unit_kw=qgen/(n*h),eq121_loss=gm['secondaryHeatExchangerLossKilowattHours'],eq122_loss=gm['tertiaryHeatExchangerLossKilowattHours'],circulation=wc,storage=ws,exchanger=wt,heb=float(r['actual_heb_kwh']),target=float(r['expected_heb_kwh']),residual=float(r['delta_kwh'])))
annual=[]
for group,rs in [('HP',hp),('district',district)]:
    keys=sorted(set((r['mode'],r.get('frequency',''),r.get('mean_centered',''),r['id']) for r in rs))
    for m,f,c,id in keys:
        rr=[r for r in rs if (r['mode'],r.get('frequency',''),r.get('mean_centered',''),r['id'])==(m,f,c,id)];check('annual vector complete',len(rr)==12);annual.append(dict(group=group,mode=m,frequency=f,mean_centered=c,id=id,heb=sum(r['heb'] for r in rr),target=sum(r['target'] for r in rr),residual=sum(r['residual'] for r in rr),max_monthly_abs=max(abs(r['residual']) for r in rr),monthly_rmse=math.sqrt(sum(r['residual']**2 for r in rr)/12),months_matched=sum(abs(r['residual'])<=.011 for r in rr),dhw_drive=sum(r['dhw_drive'] for r in rr) if group=='HP' else None,rh_drive=sum(r['rh_drive'] for r in rr) if group=='HP' else None,circulation=sum(r['circulation'] for r in rr) if group=='district' else None,storage=sum(r['storage'] for r in rr) if group=='district' else None,exchanger=sum(r['exchanger'] for r in rr) if group=='district' else None,max_eq108_ratio=max(r['eq108_ratio'] for r in rr) if group=='district' else None))
for name,rows in [('climate-frequency.csv',freq),('climate-histogram.csv',hist),('hp-months.csv',hp),('tertiary-months.csv',district),('annual-comparison.csv',annual),('regression.csv',reg)]:save(name,rows)
s=dict(assertions=sum(checks.values()),checks=dict(checks),hp_months=len(hp),tertiary_months=len(district),regression_rows=sum(r['rows'] for r in reg),strict_admission='HOLD',new_cases_admitted=0);(a.out/'summary.json').write_text(json.dumps(s,indent=2));print(json.dumps(s,indent=2))
