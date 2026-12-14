#!/usr/bin/env python3
"""Independent Python replay of compiled thermal states, generator sink/cell arithmetic and auxiliary receipts.
Upstream building heat-transfer and gain inputs are compiled inputs; not an independent building simulation.
The immutable oracle is used only after forward quantities have been reconstructed.
"""
import collections as C, csv, json, math, sys
from pathlib import Path
import numpy as np
root,ev=map(Path,sys.argv[1:]); checks=C.Counter(); maxerr=0.
N=[31,28,31,30,31,30,31,31,30,31,30,31]; AD=[7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8]; AM=[3.2,6.3,6.7,6.1,6.4,5.8,6.1,6,6.6,5.4,4.8,3.8]
M='january february march april may june july august september october november december'.split()
def ck(k,a,b,tol=1e-8):
 global maxerr
 e=abs(a-b);assert math.isfinite(e) and e<=tol,(k,a,b,e);checks[k]+=1;maxerr=max(maxerr,e)
def write(name,rows):
 with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def rnd(x):return math.floor(x+.5) if x>=0 else math.ceil(x-.5)
def monthly(d,k,i):return d[k][M[i]]
def cap(p,s,t):return p*(1-.00318*(s-35)+.0233*(t-7))
def drive(q,s,t,f,pl,mod):return q*(s-t)/(f*(273.15+s)*pl*mod) if q else 0.
def get(name):
 p=ev/name;ref=name.startswith('ref-');fn='maximum-reference-trace.json' if ref else 'service-balance-trace.json';x=json.load(open(p/fn));assert (len(x)==1 if ref else len(x)==2)
 for tr in x:
  a=tr['data']; assert a['statutoryAdmission'] is False
  if ref:
   a=a['parent']['b11D'];z=a['heating']['zones'][0];T=[m['monthlyOutdoorTemperatureCelsius'] for m in z['heatingDistribution']['months']];P=a['combinedPowerKw'];assert a['statutoryAdmission'] is False;area=a['scenario']['grossFloorAreaSquareMetres'];F=.36
  else:z=a['zone'];T=a['outdoor'];P=8;F=.30;area=a['area']
  yield tr['id'],z,T,P,F,area,ref
annual=[];hgt=[];aux=[];therm=[];baseline={};classcounts={}
for policy in ['legacy','monthly','interval']:
 for prefix in ['hp','boiler','ref-12','ref-8']:
  name=prefix+'-'+policy
  for id,z,T,P,F,area,ref in get(name):
   assert not z['validationCaseNumericallyAccepted']
   S=z['finalBalance']['serviceBalanceMonths'];D=z['heatingDistribution']['months'];AUX=z['auxiliaryEnergy']['months'];L=z['ledger'];CS=z['referenceHeatPumpCrossClassCells'] if ref else z['bivalentJointCells']; st=z['heatingStorage']; fb=z['finalBalance']; ds=z['dhwLosses'];
   # Replicate Annex C / B8110 semi-synthetic calendar from monthly inputs.
   A=np.zeros((12,12));rhs=np.zeros(12)
   for i,n in enumerate(N):A[i,i]=n-15;A[i,(i+1)%12]=15;rhs[i]=T[(i+1)%12]-T[i]
   slope=np.linalg.solve(A,rhs)
   if policy=='legacy':baseline[prefix,id]=(S,D,L)
   else:
    sb,db,lb=baseline[prefix,id];assert S==sb and D==db,(name,id,'thermal-state drift')
   EH=EW=RH=RW=0.;peak=0;hgtmax=0.
   for i,n in enumerate(N):
    s,d,a=S[i],D[i],AUX[i];hd=s['heatingDays'];fh=s['heatingFraction']; qloss=max(0,s['signedHeatTransfer']*fh); qbase=max(0,s['baseGains']*fh)
    emit=monthly(L,'heatingEmissionLosses',i);dist=monthly(L,'heatingDistributionLosses',i);store=monthly(L,'heatingStorageLosses',i)
    recH=emit+d['conditionedDistributionLossKilowattHours']+(monthly(st,'conditionedMonthlyLosses',i) if st else 0)
    ck('Eq20',recH,monthly(fb,'recoverableHeatingLossesKilowattHours',i));gain=qbase+recH+s['finalDhwRecovery']+monthly(fb,'recoverableSolarPipeLossesKilowattHours',i)+monthly(fb,'recoverableAirHeatingLossesKilowattHours',i)
    gamma=gain/qloss if qloss else math.inf if gain else 0.; aa=max(1e-12,s['numericalParameter']);eta=0 if math.isinf(gamma) else aa/(aa+1) if abs(gamma-1)<=1e-12 else (1-gamma**aa)/(1-gamma**(aa+1));ck('Eq17_19',eta,s['utilization'])
    H=max(0,qloss+emit+dist+store+monthly(fb,'airHeatingLossesKilowattHours',i)-monthly(L,'solarThermalYieldHeating',i)-s['directAirHeatingSupply']-eta*gain);ck('Eq127',H,s['requiredHeating'])
    W=max(0,s['usefulDhw']+monthly(L,'dhwEmissionLosses',i)+monthly(L,'dhwDistributionLosses',i)+monthly(L,'dhwStorageLosses',i)-monthly(L,'solarThermalYieldDhw',i)-.5*(s['dhwDistributionAuxiliaryBeforeGeneration']+s['dhwExchangerAuxiliaryBeforeGeneration']));ck('Eq143',W,s['requiredDhw'])
    ck('Table16_DHW',ds['storageMeanTemperatureCelsius'],45) if isinstance(ds['storageMeanTemperatureCelsius'],(float,int)) else None
    days=[T[i]+(j-15)*slope[i]+(AM[i]-abs(14*slope[i]))*math.sin(2*math.pi*j/n) for j in range(1,n+1)];cal=C.Counter((rnd(t),rnd(t-AD[i]*math.cos(2*math.pi*k/24))) for t in days for k in range(1,25));cells=[c for c in CS if c['month']==i+1];registered={(c['dailyClass'],c['hourlyClass']):c['calendarHours'] for c in cells};assert cal==registered,(name,id,i);checks['calendar_cells']+=len(cal)
    raw=sum(20-t for t in days)*hd/n;rounded=sum(20-rnd(t) for t in days)*hd/n;clipped=sum(max(0,20-rnd(t)) for t in days)*hd/n
    pshare=sum(max(0,20-rnd(t)) for t in days if rnd(t)>=-2)*hd/n; overlap=sum(max(0,20-rnd(t)) for t in days if rnd(t)==-2)*hd/n;gap=clipped-raw;hgtmax=max(hgtmax,abs(gap))
    if policy=='legacy':hgt.append(dict(case=name,id=id,month=i+1,heatingDays=hd,heatingFraction=fh,requiredHeating=H,rawSignedHGT=raw,roundedSignedHGT=rounded,roundedClippedHGT=clipped,roundedMinusRaw=rounded-raw,clippedMinusRaw=gap,exactClassHGT=overlap,exactClassHeat=H*overlap/clipped if clipped else 0))
    sink=lambda j: (d['flowTemperatureCelsius'] if d['flowTemperatureCelsius'] is not None else 40) if policy=='legacy' else 20+20*(d['heatingCircuitLoad'] if policy=='monthly' else max(0,(d['heatingLimitTemperatureCelsius']-j)/(d['heatingLimitTemperatureCelsius']-d['normalOutdoorTemperatureCelsius'])))
    mh=mw=eh=ew=rh=rw=0.; temp=[]
    for c in cells:
     j,k=c['dailyClass'],c['hourlyClass'];ph=cap(P,sink(j),j);pw=cap(P,45,k)
     if ref:
      qh=c['heat'];qw=c['dhw'];th=c['heatingHours'];tw=c['dhwHours'];mod=1.;mg=1.;fc=(th+tw)/c['calendarHours'];pl=.974 if fc<=.5 else .974+.05*(fc-.5);ch=c['heatingDrive'];cw=c['dhwDrive']
     else:
      qh=c['heatingHeat'];qw=c['dhwHeat'];th=c['heatingRuntime'];tw=c['dhwRuntime'];mg=max(.5,(c['heatingFullLoadHours']+c['dhwFullLoadHours'])/c['calendarHours']) if th+tw>0 else 1.;mod=1+.2*(1-mg);fc=(th+tw)/c['calendarHours'];pl=.838 if fc<=.5 else .177+.02*25-.02*fc*(25-41.1);ch=c['heatingElectricity'];cw=c['dhwElectricity'];ck('Table43_heating_capacity',c['heatingCapacity'],ph if qh else 0);ck('Table43_DHW_capacity',c['dhwCapacity'],pw if qw else 0);ck('modulation',c['modulationDegree'],mg);ck('modulation_factor',c['modulationFactor'],mod)
     ck('Table44',pl,c['partLoad']);ck('heating_heat',th*mg*ph,qh);ck('dhw_heat',tw*mg*pw,qw);ck('heating_electricity',drive(qh,sink(j),j,F,pl,mod),ch);ck('dhw_electricity',drive(qw,45,k,F,pl,mod),cw);assert fc<=1+1e-9;checks['runtime_bound']+=1
     mh+=qh;mw+=qw;eh+=ch;ew+=cw;rh+=th;rw+=tw;peak=max(peak,fc)
     if qh:temp.append((qh,sink(j)))
    ck('heat_partition',mh,H if ref else H*pshare/clipped if clipped else 0);ck('dhw_partition',mw,W);ck('ledger_H_electric',eh,monthly(L,'generationFinalEnergyElectricityHeating',i));ck('ledger_W_electric',ew,monthly(L,'generationFinalEnergyElectricityDhw',i));EH+=eh;EW+=ew;RH+=rh;RW+=rw
    # Eq23 guard is active for reference and both new sink candidates. Legacy T48 stays reproducible.
    rec=.5*(a['dhwDistributionAuxiliaryKilowattHours']+a['dhwStorageAuxiliaryKilowattHours']);ck('Eq23_receipt',a['dhwPumpRecoveredHeatKilowattHours'],rec if hd>0 or (policy=='legacy' and not ref) else 0)
    Ppump=a['heatingPumpPowerKilowatts'];Pstore=.001*(44+.076*ds['totalReferenceFloorAreaSquareMetres']);legacyP=a['heatingRuntimePowerTotalKilowatts'];
    ck('Eq243_inherited',a['heatingHydronicDistributionAuxiliaryKilowattHours'],Ppump*H/legacyP if legacyP else 0)
    if not ref:
     ck('Eq245_inherited',a['heatingStorageAuxiliaryKilowattHours'],Pstore*H/legacyP if legacyP else 0)
     ck('Eq228_declared_rating_candidate',a['dhwStorageAuxiliaryKilowattHours'],Pstore*2.5*s['usefulDhw']/8)
    aux.append(dict(case=name,id=id,month=i+1,heatingDays=hd,heatingFraction=fh,legacyRating=legacyP,nominalRating=P,legacyHydronic=a['heatingHydronicDistributionAuxiliaryKilowattHours'],legacyHeatingCharge=a['heatingStorageAuxiliaryKilowattHours'],legacyDhwCharge=a['dhwStorageAuxiliaryKilowattHours'],eq23Receipt=a['dhwPumpRecoveredHeatKilowattHours'],hpHeatingRuntime=rh,hpDhwRuntime=rw,boilerHeatingRuntime=(H-mh)/8 if not ref else 0,eq243_actualHpHeating=Ppump*rh,eq243_declaredHeating= Ppump*H/P,eq243_declaredCombined=Ppump*(H+W)/P,eq243_heatingPeriod=Ppump*hd*24,eq246_declaredSeparate=Pstore*H/P if not ref else 0,eq246_declaredCombined=Pstore*(H+W)/P if not ref else 0))
    therm.append(dict(case=name,id=id,month=i+1,heatingDays=hd,heatingFraction=fh,transfer=qloss,baseGains=qbase,recoverableHeating=recH,recoverableDhw=s['finalDhwRecovery'],utilization=eta,requiredHeating=H,requiredDhw=W,heatingCircuitFlow=d['flowTemperatureCelsius'],heatWeightedGeneratorSink=sum(q*t for q,t in temp)/sum(q for q,t in temp) if temp else '',hpHeatingHeat=mh,hpHeatingElectricity=eh,hpDhwElectricity=ew))
   aw=lambda k:sum(L[k].values());woodH=aw('generationFinalEnergySolidBiogenicHeating');woodW=aw('generationFinalEnergySolidBiogenicDhw');AH=aw('auxiliaryEnergyHeating');AW=aw('auxiliaryEnergyDhw');heb=EH+EW+woodH+woodW+AH+AW;ck('HEB',heb,z['annualHeatingEnergyDemandKilowattHours']);
   row=dict(case=name,id=id,area=area,heatingElectricity=EH,dhwElectricity=EW,woodHeating=woodH,woodDhw=woodW,heatingAux=AH,dhwAux=AW,heatingRuntime=RH,dhwRuntime=RW,peakOccupancy=peak,HEB=heb/area,referenceHEB=13.45 if ref else 19.39 if 'REAL_REFERENCE' in id else 30.51,rawRoundedHgtMaxGap=hgtmax)
   # Read actual immutable-oracle comparison, after forward replay.
   p=ev/name/('B11I_T48_REFERENCE_1.csv' if ref else 'H5056_2_FINAL_RECERTIFICATION_113.csv');oracle=next(x for x in csv.DictReader(open(p)) if x['id']==id);ck('annual_runner',row['HEB'],float(oracle['actual_annual_specific']));row['maxMonthlyError']=float(oracle['monthly_max_delta_kwh']);row['monthlyPass']=oracle['monthly_pass'];assert oracle['production_execution_allowed']=='false';annual.append(row)
write('B11J_ANNUAL.csv',annual);write('B11J_THERMAL_STATES.csv',therm);write('B11J_HGT_AUDIT.csv',hgt);write('B11J_AUXILIARY.csv',aux)
summary=dict(checks=dict(checks),totalChecks=sum(checks.values()),maxAbsoluteDeviation=maxerr,annualCases=len(annual),monthlyStates=len(therm),allSourceOpen=True,monthlyCompleteMatches=sum(x['monthlyPass']=='True' for x in annual));(ev/'B11J_SUMMARY.json').write_text(json.dumps(summary,indent=2));print(json.dumps(summary,indent=2))
