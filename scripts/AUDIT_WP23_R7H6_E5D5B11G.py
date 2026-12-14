#!/usr/bin/env python3
"""Independent conditional T48 calendar, energy, storage and carrier audit.
Uses published H5050 service indicators; thermal-state inputs are compiled receipts.
No oracle fitting; the two Table33 temperatures and exact-class ownership remain hypotheses.
"""
import csv,json,math,sys,collections as C
from pathlib import Path
import numpy as np
from scipy.optimize import linprog
out,parent=map(Path,sys.argv[1:]); checks=[]; monthly=[]; annual=[]; services=[]; cellsout=[]
def write(name,rows):
 with (out/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def ck(tag,k,x,y,tol=1e-8):
 e=abs(x-y);checks.append(dict(case=tag,quantity=k,actual=x,expected=y,error=e));assert math.isfinite(e) and e<=tol,(tag,k,x,y)
def at(x,i):return list(x.values())[i]
def rnd(x):return math.floor(x+.5) if x>=0 else math.ceil(x-.5)
N=[31,28,31,30,31,30,31,31,30,31,30,31];AD=[7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8];AM=[3.2,6.3,6.7,6.1,6.4,5.8,6.1,6,6.6,5.4,4.8,3.8]
refs={'RK':{'DHW':[9.04,2.17,6.87,.35],'Heating':[13.04,1.95,11.09,.27],'DHW_aux':[.19,.06,.13,.01],'Heating_aux':[2.30,.69,1.61,.12]},'SK':{'DHW':[10.89,2.29,8.60,.36],'Heating':[23.28,2.99,20.29,.38],'DHW_aux':[.19,.06,.13,.01],'Heating_aux':[3.02,.91,2.11,.16]}}
# H5050-2:2025 and 2026 Tables112/113; OIB RL6 section 7 factors.
F=np.array([[1.43,1.13],[.43,.10],[1,1.03],[.074,.009]])
def bounds(cl,service):
 r=np.array(refs[cl][service]);A=np.vstack([F,-F]);b=np.r_[r+.005,-r+.005];bs=[(0,None),(0,0) if service.endswith('aux') else (0,None)]
 result=[]
 for c in ([1,0],[0,1],[1,1]):
  lo=linprog(c,A_ub=A,b_ub=b,bounds=bs,method='highs');hi=linprog(-np.array(c),A_ub=A,b_ub=b,bounds=bs,method='highs');assert lo.success and hi.success,(cl,service,lo.message,hi.message);result.extend([lo.fun*192,-hi.fun*192])
 return result
for mode in ('hp-buffer','boiler-buffer'):
 traces=json.loads((out/mode/'service-balance-trace.json').read_text());rr=list(csv.DictReader((out/mode/'H5056_2_MONTHLY_1356.csv').open()));assert len(traces)==2 and len(rr)==24
 for trace,cl in zip(traces,('RK','SK')):
  p=trace['data'];z=p['zone'];L=z['ledger'];D=z['heatingDistribution']['months'];S=z['finalBalance']['serviceBalanceMonths'];C1=z['bivalentJointCells'];a=z['auxiliaryEnergy']['months'];T=p['outdoor'];area=p['area'];assert area==192 and not p['statutoryAdmission'] and not z['completeHeatingEnergyDemandCalculated'] and not z['validationCaseNumericallyAccepted']
  A=np.zeros((12,12));rhs=np.zeros(12)
  for i,n in enumerate(N):A[i,i]=n-15;A[i,(i+1)%12]=15;rhs[i]=T[(i+1)%12]-T[i]
  slope=np.linalg.solve(A,rhs);M=[]
  ck(mode+cl,'HP DHW storage volume',z['dhwLosses']['storageVolumePerSystemLitres'],384);ck(mode+cl,'heating buffer volume',z['heatingStorage']['volumeLitres'],200)
  qb=.4+.2*384**.4;bh=.5+.25*200**.4;ck(mode+cl,'Table12 conditional standby',z['dhwLosses']['storageDailyStandbyLossPerSystemKilowattHours'],qb);ck(mode+cl,'Table29 standby',z['heatingStorage']['dailyTestLossKilowattHoursPerDay'],bh)
  for i,n in enumerate(N):
   tag=f'{mode}/{cl}/{i+1}';s=S[i];d=D[i];hd=s['heatingDays'];h=s['requiredHeating'];w=s['requiredDhw'];sink=d['flowTemperatureCelsius'];sink=40 if sink is None else sink;mean=d['meanHeatingCircuitTemperatureCelsius'];temp=60 if mode=='boiler-buffer' else 14+.4*mean
   lv=lambda k:at(L[k],i)
   sh=(bh/(24*45)+.66/1000)*max(0,temp-20)*24*hd;sw=(qb/(24*45)+.66/1000)*25*24*n;ck(tag,'Eq71 H storage',lv('heatingStorageLosses'),sh);ck(tag,'Eq35 DHW storage',lv('dhwStorageLosses'),sw)
   rec=lv('heatingEmissionLosses')+d['conditionedDistributionLossKilowattHours']+sh;ck(tag,'recoverable H',at(z['finalBalance']['recoverableHeatingLossesKilowattHours'],i),rec)
   loss=max(0,s['signedHeatTransfer']*s['heatingFraction']);gain=s['baseGains']*s['heatingFraction']+rec+s['finalDhwRecovery'];eta=s['utilization'];ck(tag,'Eq127',h,max(0,loss+lv('heatingEmissionLosses')+lv('heatingDistributionLosses')+sh-eta*gain));ck(tag,'Eq143',w,max(0,s['usefulDhw']+lv('dhwEmissionLosses')+lv('dhwDistributionLosses')+sw-.5*(s['dhwDistributionAuxiliaryBeforeGeneration']+s['dhwExchangerAuxiliaryBeforeGeneration'])))
   days=[T[i]+(j-15)*slope[i]+(AM[i]-abs(14*slope[i]))*math.sin(2*math.pi*j/n) for j in range(1,n+1)];cal=C.Counter((rnd(t),rnd(t-AD[i]*math.cos(2*math.pi*k/24))) for t in days for k in range(1,25));rows=C.Counter();cols=C.Counter()
   for (j,k),v in cal.items():rows[j]+=v;cols[k]+=v
   hgt={j:max(0,20-j)*v*hd/(24*n) for j,v in rows.items()};tot=sum(hgt.values());hpShare=sum(v for j,v in hgt.items() if j>=-2)/tot if tot else 0;eq=hgt.get(-2,0)/tot if tot else 0
   def cap(s,t):return 8*(1-.00318*(s-35)+.0233*(t-7))
   hocc={j:(h*hgt[j]/tot/cap(sink,j)/v if tot and j>=-2 and hgt[j] else 0) for j,v in rows.items()};wh={k:w*v/(24*n)/cap(45,k) for k,v in cols.items()};ch=C.Counter()
   for (j,k),v in cal.items():ch[k]+=v*hocc[j]
   cs={(c['dailyClass'],c['hourlyClass']):c for c in C1 if c['month']==i+1};assert set(cs)==set(cal)
   QH=QW=EH=EW=RH=RW=0;peak=0
   for (j,k),v in cal.items():
    x=cs[j,k];heq=v*hocc[j];weq=(v-heq)*wh[k]/(cols[k]-ch[k]);f=heq+weq;mg=max(.5,f/v) if f else 1;fm=1+.2*(1-mg);rh=heq/mg;rw=weq/mg;fc=(rh+rw)/v;pl=.838 if fc<.5 else .177+.02*25-.02*fc*(25-41.1);qh=heq*cap(sink,j) if heq else 0;qw=weq*cap(45,k) if weq else 0;eh=qh/(.30*(273.15+sink)/(sink-j)*pl*fm) if qh else 0;ew=qw/(.30*(273.15+45)/(45-k)*pl*fm) if qw else 0
    assert fc<=1+1e-10
    for key,value in dict(calendarHours=v,heatingCapacity=cap(sink,j) if heq else 0,dhwCapacity=cap(45,k) if weq else 0,heatingFullLoadHours=heq,dhwFullLoadHours=weq,modulationDegree=mg,modulationFactor=fm,heatingRuntime=rh,dhwRuntime=rw,loadFactor=fc,partLoad=pl,heatingHeat=qh,dhwHeat=qw,heatingElectricity=eh,dhwElectricity=ew).items():ck(tag,key,x[key],value)
    QH+=qh;QW+=qw;EH+=eh;EW+=ew;RH+=rh;RW+=rw;peak=max(peak,fc);cellsout.append(dict(mode=mode,climate=cl,**x))
   ck(tag,'H HP share',QH,h*hpShare);ck(tag,'DHW HP heat',QW,w);ck(tag,'H electricity',lv('generationFinalEnergyElectricityHeating'),EH);ck(tag,'DHW electricity',lv('generationFinalEnergyElectricityDhw'),EW);ck(tag,'H environment',lv('heatPumpEnvironmentalYieldHeating'),QH-EH);ck(tag,'DHW environment',lv('heatPumpEnvironmentalYieldDhw'),QW-EW)
   backup=h*(1-hpShare);M.append(dict(mode=mode,climate=cl,month=i+1,days=n,heating_days=hd,required_H=h,required_DHW=w,HP_heat_H=QH,wood_useful_H=backup,HP_heat_DHW=QW,HP_electric_H=EH,HP_electric_DHW=EW,HP_environment_H=QH-EH,HP_environment_DHW=QW-EW,heating_buffer_loss=sh,DHW_storage_loss=sw,buffer_temperature=temp,HP_runtime_H=RH,HP_runtime_DHW=RW,peak_duty=peak,exact_class_fraction=eq,additional_wood_heat_if_exact_class_wood=h*eq))
  annualBackup=sum(x['wood_useful_H'] for x in M);annualDays=sum(x['heating_days'] for x in M)
  for i,m in enumerate(M):
   tag=f'{mode}/{cl}/{i+1}';lv=lambda k:at(L[k],i);b=m['wood_useful_H'];w=m['required_DHW'];rt=b/8;frac=w/(b+w) if b+w else 0;mean=D[i]['meanHeatingCircuitTemperatureCelsius'];temp=max(40,mean+(45-mean)*frac);standby=8*.04*(temp-20)/50*(N[i]*24-rt);op=(1.08/.73-1)*b;cycle=.6*.5*.7*min(.5,150/(1.25*153.6)**.9)*m['heating_days']/annualDays*annualBackup;gen=standby+op+cycle;fh=gen*(1-frac);fw=gen*frac
   ck(tag,'legacy wood loss H',lv('heatingGenerationLosses'),fh);ck(tag,'legacy wood loss DHW',lv('dhwGenerationLosses'),fw);ck(tag,'wood H',lv('generationFinalEnergySolidBiogenicHeating'),b+fh);ck(tag,'wood DHW',lv('generationFinalEnergySolidBiogenicDhw'),fw)
   auxh=lv('auxiliaryEnergyHeating');auxw=lv('auxiliaryEnergyDhw');ck(tag,'no brine/groundwater pump',a[i]['heatPumpAuxiliaryKilowattHours'],0);ck(tag,'H auxiliary sum',auxh,a[i]['heatingTotalAuxiliaryKilowattHours']);ck(tag,'DHW auxiliary sum',auxw,a[i]['dhwTotalAuxiliaryKilowattHours']);ck(tag,'H auxiliary components',auxh,sum(a[i][k] for k in ('heatingEmissionAuxiliaryKilowattHours','heatingHydronicDistributionAuxiliaryKilowattHours','heatingAirDistributionAuxiliaryKilowattHours','heatingStorageAuxiliaryKilowattHours','heatingBoilerAuxiliaryKilowattHours','heatingOilPreheatingAuxiliaryKilowattHours','heatingBiomassFeedAuxiliaryKilowattHours')))
   heb=m['HP_electric_H']+m['HP_electric_DHW']+b+fh+fw+auxh+auxw;r=next(r for r in rr if r['id']==trace['id'] and int(r['month'])==i+1);ck(tag,'HEB compiled',heb,float(r['actual_heb_kwh']));flows=sum(f['energy'][i] for f in p['flows'] if f['use'] in ('SpaceHeating','DomesticHotWater','HeatingAuxiliary','Ventilation'));ck(tag,'H5050 HEB ledger',flows,heb)
   for use,carrier,value in [('SpaceHeating','Electricity',m['HP_electric_H']),('SpaceHeating','SolidBiogenic',b+fh),('DomesticHotWater','Electricity',m['HP_electric_DHW']),('DomesticHotWater','SolidBiogenic',fw)]:ck(tag,use+'/'+carrier,sum(f['energy'][i] for f in p['flows'] if f['use']==use and f['carrier']==carrier),value)
   m.update(wood_H=b+fh,wood_DHW=fw,wood_standby_loss=standby,wood_operating_loss=op,wood_cycling_loss=cycle,aux_H=auxh,aux_DHW=auxw,hydronic_aux=a[i]['heatingHydronicDistributionAuxiliaryKilowattHours'],heating_storage_aux=a[i]['heatingStorageAuxiliaryKilowattHours'],HEB=heb,oracle=float(r['expected_heb_kwh']),residual=heb-float(r['expected_heb_kwh']));monthly.append(m)
  sums={k:sum(m[k] for m in M) for k in M[0] if k not in ('mode','climate','month','peak_duty','buffer_temperature','exact_class_fraction')};sums.update(mode=mode,climate=cl,peak_duty=max(m['peak_duty'] for m in M),max_monthly_abs_error=max(abs(m['residual']) for m in M),monthly_matches=sum(abs(m['residual'])<=.005 for m in M),HEB_specific=sums['HEB']/192);annual.append(sums)
  for service,e,wood in [('Heating',sums['HP_electric_H'],sums['wood_H']),('DHW',sums['HP_electric_DHW'],sums['wood_DHW']),('Heating_aux',sums['aux_H'],0),('DHW_aux',sums['aux_DHW'],0)]:
   elo,ehi,wlo,whi,tlo,thi=bounds(cl,service);services.append(dict(mode=mode,climate=cl,service=service,electricity=e,wood=wood,electricity_min=elo,electricity_max=ehi,wood_min=wlo,wood_max=whi,total=e+wood,total_min=tlo,total_max=thi,electricity_pass=elo-1e-8<=e<=ehi+1e-8,wood_pass=wlo-1e-8<=wood<=whi+1e-8))
for mode in ('default','selected'):
 assert (out/mode/'H5056_2_MONTHLY_1356.csv').read_bytes()==(parent/mode/'H5056_2_MONTHLY_1356.csv').read_bytes()
 rows=list(csv.DictReader((out/mode/'H5056_2_FINAL_RECERTIFICATION_113.csv').open()));assert sum(r['monthly_pass']=='True' for r in rows)==(64 if mode=='selected' else 0);assert all(r['execution_state']=='NOT_EXECUTED' for r in rows if r['table']=='48')
assert (out/'cross-class/B11D_T46_REFERENCE_MONTHLY_12.csv').read_bytes()==(parent/'cross-class/B11D_T46_REFERENCE_MONTHLY_12.csv').read_bytes()
write('B11G_MONTHLY.csv',monthly);write('B11G_ANNUAL.csv',annual);write('B11G_SERVICES.csv',services);write('B11G_CELLS.csv',cellsout);write('B11G_CHECKS.csv',checks)
summary=dict(checks=len(checks),max_error=max(r['error'] for r in checks),annual=annual,cell_count=len(cellsout),monthly_states=len(monthly),unchanged_census_rows=2712,unchanged_T46_reference_rows=12,strict_admission='HOLD',service_carrier_pairs_pass=sum(r['electricity_pass'] and r['wood_pass'] for r in services),service_carrier_pairs_total=len(services));(out/'B11G_SUMMARY.json').write_text(json.dumps(summary,indent=2));print(json.dumps(summary,indent=2))
