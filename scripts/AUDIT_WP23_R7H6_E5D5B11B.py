#!/usr/bin/env python3
"""Independent source-row climate reconstruction, fixed-input heating-service and runtime boundaries. No oracle value used as calculation input."""
import collections,csv,json,math,sys
from pathlib import Path
import numpy as np
root=Path(__file__).resolve().parents[1]; ev=Path(sys.argv[1]); parent=Path(sys.argv[2]); checks=[];clim=[];classes=[];monthly=[];annual=[]
N=[31,28,31,30,31,30,31,31,30,31,30,31]
# Directly transcribed A.1, B.4 (h<=750 m), C.1/C.2 ZA columns, independent of JSON repository.
RK=[.47,2.73,6.81,11.62,16.2,19.33,21.12,20.56,17.03,11.64,6.16,2.19]
A=[-.379,2.260,6.940,12.160,16.462,20.071,21.774,21.181,17.296,11.500,5.870,1.699]
B=[-.423,-.458,-.521,-.613,-.602,-.610,-.597,-.607,-.495,-.413,-.486,-.566]
SK=[a+b*7.5 for a,b in zip(A,B)]
AD=[7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8]
AM=[3.2,6.3,6.7,6.1,6.4,5.8,6.1,6.0,6.6,5.4,4.8,3.8]
def read(p):return list(csv.DictReader(p.open()))
def write(name,rows):
 with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def ck(group,case,quantity,actual,expected,tol=1e-8):
 err=abs(actual-expected);checks.append(dict(group=group,case=case,quantity=quantity,actual=actual,expected=expected,abs_error=err,pass_=err<=tol));assert err<=tol,(group,case,quantity,actual,expected)
def binint(t):return math.floor(t+.5) if t>=0 else math.ceil(t-.5)
for mode in ('default','selected'):
 old=read(parent/mode/'H5056_2_MONTHLY_1356.csv'); new=read(ev/mode/'H5056_2_MONTHLY_1356.csv');assert old==new and len(new)==1356
 a=read(ev/mode/'H5056_2_FINAL_RECERTIFICATION_113.csv');assert len(a)==113 and sum(bool(x['actual_annual_specific']) for x in a)==98 and sum(x['monthly_pass']=='True' for x in a)==(64 if mode=='selected' else 0)
o=next(x for x in json.load(open(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json'))['resultSets'] if str(x['combination'])=='32')
# H5050-2:2026 Tables 109/110: independent transcription, compare every published cell to 2025 oracle.
cols=['HEB_TW','HEB_TW_HE','HEB_RH','HEB_RH_HE','HEB','HHSB','BelEB','KEB','EEB']
rowkeys=['PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq']
printed2026={
 'reference':[[20.28,0,5.06,2.49,27.83,19.86,0,0,47.69],[6.10,0,1.52,.75,8.37,5.97,0,0,14.34],[14.18,0,3.54,1.74,19.46,13.89,0,0,33.35],[1.05,0,.26,.13,1.44,1.03,0,0,2.47]],
 'site':[[20.28,0,8.31,3.39,31.98,19.86,0,0,51.84],[6.10,0,2.50,1.02,9.62,5.97,0,0,15.59],[14.18,0,5.81,2.37,22.36,13.89,0,0,36.25],[1.05,0,.43,.18,1.65,1.03,0,0,2.68]]}
ref2026=[]
for climate,table in printed2026.items():
 for rk,rr in zip(rowkeys,table):
  for key,val in zip(cols,rr):
   old=o['tables'][climate]['rows'][rk][key];ck('EDITION_2026',climate,rk+'/'+key,val,old,0);ref2026.append(dict(climate=climate,table=109 if climate=='reference' else 110,row=rk,quantity=key,printed_2026=val,oracle_2025=old,unchanged=True))
write('B11B_2026_REFERENCE_COMPARISON.csv',ref2026)
for mode in ('baseline','local-dhw'):
 target=read(ev/mode/'B11A_T46_TARGETED_MONTHLY_24.csv');assert target==read(parent/mode/'B11A_T46_TARGETED_MONTHLY_24.csv')
 ref_month={(x['id'],int(x['month'])):float(x['expected_heb_kwh']) for x in target}
 oldint=read(parent/'B11A_INTERVALS.csv');trace=json.load(open(ev/mode/'service-balance-trace.json'))
 for rec in trace:
  id=rec['id'];d=rec['data'];f=d['heatPumpFrequency'];receipt=f['climateReceipt'];isrk=rec['semanticCase']=='REAL_REFERENCE';t=RK if isrk else SK;area=d['area'];bf=.8*area;inside=20.;hydrop=(45+.110*bf)/1000.;sourcep=.18*12/(.4*308.15/25);tag=f'{mode}/{id}';assert receipt['climateRegionCode']=='ZA';ck('SOURCE',tag,'elevation',receipt['elevationMetres'],750)
  matrix=np.zeros((12,12));rhs=np.array([t[(i+1)%12]-t[i] for i in range(12)])
  for i,n in enumerate(N):matrix[i,i]=n-15;matrix[i,(i+1)%12]=15
  slopes=np.linalg.solve(matrix,rhs);tot=collections.defaultdict(float)
  for i,n in enumerate(N):
   case=tag+'/'+str(i+1);m=d['months'][i];b=m['balance'];a=m['auxiliary'];c=m['circuit'];cr=receipt['months'][i];days=b['heatingDays'];assert days in (0,n);q=b['requiredHeating'];tw=m['dhwComponent'];flow=c['flowTemperatureCelsius'];
   for name,act,exp in [('monthly mean',f['monthlyMeans'][i],t[i]),('daily amplitude',f['siteDailyAmplitude'][i],AD[i]),('monthly amplitude',f['siteMonthlyAmplitude'][i],AM[i]),('slope',cr['linearSlopeKelvinPerDay'],slopes[i]),('first day base',cr['firstDayLinearBaseTemperatureCelsius'],t[i]-14*slopes[i]),('modified amplitude',cr['modifiedMonthlyAmplitudeKelvin'],AM[i]-abs(14*slopes[i]))]:ck('CLIMATE',case,name,act,exp)
   mean=[t[i]+(j-15)*slopes[i]+(AM[i]-abs(14*slopes[i]))*math.sin(2*math.pi*j/n) for j in range(1,n+1)]
   hour=[v-AD[i]*math.cos(2*math.pi*h/24) for v in mean for h in range(1,25)]
   for j,v in enumerate(mean):ck('DAILY',case,f'day{j+1}',cr['daily'][j],v)
   for j,v in enumerate(hour):ck('HOURLY',case,f'hour{j+1}',cr['hourly'][j],v)
   for j,v in enumerate(mean):ck('DAILY_MEAN',case,f'day{j+1}',sum(hour[j*24:j*24+24])/24,v)
   bins=collections.Counter(binint(v) for v in mean);hourbins=collections.Counter(binint(v) for v in hour);assert sum(bins.values())==n and sum(hourbins.values())==24*n
   daily_hgt=sum(max(0,inside-v) for v in mean) if days else 0; signed_hgt=sum(inside-v for v in mean) if days else 0
   class_hgt=sum(max(0,inside-k)*v for k,v in bins.items()) if days else 0;class_signed=sum((inside-k)*v for k,v in bins.items()) if days else 0
   hourly_hgt=sum(max(0,inside-k)*v/24 for k,v in hourbins.items()) if days else 0
   clim.append(dict(mode=mode,id=id,month=i+1,source_mean=t[i],generated_mean=sum(mean)/n,mean_drift=sum(mean)/n-t[i],heating_days=days,daily_hgt=daily_hgt,signed_daily_hgt=signed_hgt,rounded_hgt=class_hgt,signed_rounded_hgt=class_signed,hourly_hgt=hourly_hgt,warm_heating_days=sum(v>inside for v in mean) if days else 0,warm_heating_hours=sum(v>inside for v in hour) if days else 0))
   for k in sorted(bins.keys()|hourbins.keys()):classes.append(dict(mode=mode,id=id,month=i+1,class_c=k,calendar_daily_count=bins[k],heating_daily_count=bins[k] if days else 0,hourly_count=hourbins[k],heating_class_hgt=max(0,inside-k)*bins[k] if days else 0))
   drive=rt=di=ri=dh=rh=de=re=0.;fcmax=0.;actualbins={int(z['class_c']):z for z in oldint if z['mode']==mode and z['id']==id and int(z['month'])==i+1}
   if q>0:
    assert days==n and class_hgt>0
    lim=c['heatingLimitTemperatureCelsius'];nat=c['normalOutdoorTemperatureCelsius'];daily=c['pipeAudit']['dailyOperatingHours']
    def hp(heat,sink,available):
     cap=12*(1-.00543*(sink-35));rt=heat/cap;fc=rt/available;assert 0<=fc<.5;cop=.4*(273.15+sink)/(sink-10)*.588;return heat/cop,rt,fc
    def ts(k):return 20+20*max(0,(lim-k)/(lim-nat))**(1/1.3)
    for k,count in bins.items():
     w=max(0,inside-k)*count/class_hgt;heat=q*w
     if heat<=0:continue
     z=actualbins[k];ck('WEIGHT',case,str(k)+' heat',float(z['heat_kwh']),heat);ck('WEIGHT',case,str(k)+' days',float(z['heating_days']),count)
     e,r,fc=hp(heat,flow,count*daily);drive+=e;rt+=r;fcmax=max(fcmax,fc)
     e,r,fc=hp(heat,ts(k),count*daily);di+=e;ri+=r;fcmax=max(fcmax,fc)
    # Counterfactual hourly HGT and exact daily HGT with the same temperature curve. Neither replaces the printed daily Eq133/134.
    for k,count in hourbins.items():
     heat=q*max(0,inside-k)*count/24/hourly_hgt
     if heat>0:e,r,fc=hp(heat,ts(k),count);dh+=e;rh+=r;fcmax=max(fcmax,fc)
    for v in mean:
     heat=q*max(0,inside-v)/daily_hgt
     if heat>0:e,r,fc=hp(heat,ts(v),daily);de+=e;re+=r;fcmax=max(fcmax,fc)
   for name,act,exp in [('drive',m['heatingComponent'],drive),('actual compressor runtime',a['heatPumpActualRuntimeHours'],rt),('source pump',a['heatPumpAuxiliaryKilowattHours'],rt*sourcep),('distribution power',a['heatingPumpPowerKilowatts'],hydrop),('distribution runtime',a['groundwaterHydronicPumpRuntimeHours'],q/a['heatingRuntimePowerTotalKilowatts']),('distribution energy',a['heatingHydronicDistributionAuxiliaryKilowattHours'],hydrop*a['groundwaterHydronicPumpRuntimeHours']),('Eq22 recovered heat diagnostic',a['heatingPumpRecoveredHeatKilowattHours'],.5*a['heatingHydronicDistributionAuxiliaryKilowattHours'])]:ck('RUNTIME',case,name,act,exp)
   assert a['groundwaterHydronicPumpRuntimeSourceClosed'] is False and 'EQ76' in a['groundwaterHydronicPumpRuntimeBasis']
   ref=ref_month[(id,i+1)];source=rt*sourcep;hydro=a['heatingHydronicDistributionAuxiliaryKilowattHours'];avail=days*24;residual=ref-tw-drive;residual_i=ref-tw-di
   row=dict(mode=mode,id=id,month=i+1,heating_days=days,heating_fraction=b['heatingFraction'],required_heat=q,dhw=tw,drive_monthly_sink=drive,drive_interval_sink=di,drive_hourly_counterfactual=dh,drive_exact_daily_counterfactual=de,compressor_runtime=rt,interval_runtime=ri,hydronic_eq76_hours=a['groundwaterHydronicPumpRuntimeHours'],available_hours=avail,source_aux=source,hydronic_eq76=hydro,hydronic_compressor=hydrop*rt,hydronic_calendar=hydrop*avail,reference_heb=ref,actual_heb=m['heb'],conditional_aux_from_heb=residual,conditional_aux_interval_sink=residual_i,conditional_hydronic_hours=(residual-source)/hydrop,conditional_hydronic_interval_hours=(residual_i-ri*sourcep)/hydrop,fcmax=fcmax,summer_match=(q==0 and abs(ref-tw)<=.005))
   monthly.append(row)
   for key in ('required_heat','dhw','drive_monthly_sink','drive_interval_sink','drive_hourly_counterfactual','drive_exact_daily_counterfactual','compressor_runtime','interval_runtime','hydronic_eq76_hours','available_hours','source_aux','hydronic_eq76','hydronic_compressor','hydronic_calendar','reference_heb','actual_heb','conditional_aux_from_heb','conditional_aux_interval_sink','conditional_hydronic_hours','conditional_hydronic_interval_hours'):tot[key]+=row[key]
  ref=o['tables']['reference' if isrk else 'site']['rows']
  def interval(key):
   bounds=[(max(0,(ref[row][key]-.005)/factor)*area,(ref[row][key]+.005)/factor*area) for row,factor in zip(rowkeys,[1.43,.43,1.,.074])]
   lo=max(x[0] for x in bounds);hi=min(x[1] for x in bounds);assert lo<=hi;return lo,hi
  hlo,hhi=interval('HEB_RH');alo,ahi=interval('HEB_RH_HE');wlo,whi=interval('HEB_TW')
  annual.append(dict(mode=mode,id=id,**tot,drive_ref_low=hlo,drive_ref_high=hhi,dhw_ref_low=wlo,dhw_ref_high=whi,aux_ref_low=alo,aux_ref_high=ahi,hydronic_required_hours_low=(alo-tot['source_aux'])/hydrop,hydronic_required_hours_high=(ahi-tot['source_aux'])/hydrop,calendar_fraction_low=(alo-tot['source_aux'])/(hydrop*tot['available_hours']),calendar_fraction_high=(ahi-tot['source_aux'])/(hydrop*tot['available_hours']),heating_service_interval_gap=hlo-tot['drive_interval_sink'],aux_if_monthly_heb_minus_known_services=tot['conditional_aux_from_heb'],source_closed=False))
for name,rows in [('B11B_CHECKS.csv',checks),('B11B_CLIMATE_MONTHS.csv',clim),('B11B_CLIMATE_CLASSES.csv',classes),('B11B_MONTHLY.csv',monthly),('B11B_ANNUAL.csv',annual)]:write(name,rows)
s=dict(checks=len(checks),groups=dict(collections.Counter(x['group'] for x in checks)),max_abs_error=max(x['abs_error'] for x in checks),climate_months=len(clim),hourly_values=sum(x['group']=='HOURLY' for x in checks),daily_values=sum(x['group']=='DAILY' for x in checks),monthly_states=len(monthly),summer_matches=sum(x['summer_match'] for x in monthly),h5050_2026_unchanged_cells=len(ref2026),unchanged_parent_monthly_records=2712,executed=98,historical_matches=64,new_strict_cases=0,statutory_admission='HOLD')
(ev/'B11B_VERIFICATION_SUMMARY.json').write_text(json.dumps(s,indent=2));print(json.dumps(s,indent=2))
