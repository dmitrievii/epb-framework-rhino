#!/usr/bin/env python3
"""Independent scalar checks and non-posting runtime feasibility bounds. Oracle values are comparison-only."""
import collections,csv,json,math,sys,hashlib
from pathlib import Path
E=Path(sys.argv[1]); P=Path(sys.argv[2]); root=Path(__file__).resolve().parents[1]
checks=0; maxerr=0.
def require(v,msg):
 global checks
 checks+=1
 if not v: raise AssertionError(msg)
def close(a,b,msg):
 global maxerr
 maxerr=max(maxerr,abs(a-b));require(math.isclose(a,b,abs_tol=1e-8,rel_tol=1e-12),(msg,a,b))
def rows(p):
 with p.open(newline='') as f:return list(csv.DictReader(f))
def write(name,data):
 with (E/name).open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(data[0]));w.writeheader();w.writerows(data)
N=[31,28,31,30,31,30,31,31,30,31,30,31]; months='january february march april may june july august september october november december'.split()
def slopes(t):
 a,b=1.,0.
 for i,n in enumerate(N): a,b=-(n-15)*a/15,(t[(i+1)%12]-t[i]-(n-15)*b)/15
 k=[b/(1-a)]
 for i in range(11):k.append((t[i+1]-t[i]-(N[i]-15)*k[-1])/15)
 return k
def roundaway(t):return math.floor(t+.5) if t>=0 else math.ceil(t-.5)
def sink(mode,c,j):
 if mode=='off':return c['flowTemperatureCelsius']
 load=c['heatingCircuitLoad'] if mode=='monthly' else max(0,(c['heatingLimitTemperatureCelsius']-j)/(c['heatingLimitTemperatureCelsius']-c['normalOutdoorTemperatureCelsius']))
 return 20+20*load
A='H5056_2_FINAL_RECERTIFICATION_113.csv';M='H5056_2_MONTHLY_1356.csv';AA='B11A_T46_TARGETED_2.csv';MM='B11A_T46_TARGETED_MONTHLY_24.csv'
oracle=next(x for x in json.load(open(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json'))['resultSets'] if str(x['combination'])=='32')
ind=['PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq']; factors=[1.43,.43,1.,.074]
def bound(climate,key,area):
 r=oracle['tables'][climate]['rows'];lo=max([0]+[(r[k][key]-.005)/f*area for k,f in zip(ind,factors)]);hi=min((r[k][key]+.005)/f*area for k,f in zip(ind,factors));require(lo<=hi,(climate,key));return lo,hi
annual=[];monthly=[];services=[];aux=[];refbounds=[];refcells=0;actualcells=0;reg=[];schedule=[]
for topo in ('baseline','local-dhw'):
 for mode in ('off','monthly','interval','full-interval'):
  tag=f'{topo}-{mode}'; d=E/tag; rr={r['id']:r for r in rows(d/AA)}; mm={(r['id'],int(r['month'])):r for r in rows(d/MM)}; trace=json.load(open(d/'service-balance-trace.json'));require(len(trace)==2,tag)
  for tr in trace:
   id=tr['id'];x=tr['data'];area=x['area'];bf=.8*area;f=x['heatPumpFrequency'];t=f['monthlyMeans'];k=slopes(t);V=max(150,1.5*bf);qb=.29+.019*V**.8;qat=.54;Tpipe=23+37*(1-math.exp(-bf/1550));pd=(Tpipe-20)*.17*((7+.013*bf)*1.5+.05*bf*1.25) if topo=='baseline' else 0;powSource=.18*12/(.4*308.15/25);powHydro=(45+.110*bf)/1000;s=collections.defaultdict(float);mp=0;maxFC=0
   for i,m in enumerate(x['months']):
    n=N[i];hours=24*n;b=m['balance'];c=m['circuit'];a=m['auxiliary'];q=b['requiredHeating'];tw=b['requiredDhw'];day=b['heatingDays'];name=(tag,id,i+1);emit=.083*bf*hours/1000;branch=.2*bf*hours/1000;dist=pd*hours/1000;store=(qb/(24*45)+qat/1000)*45*hours;req=b['usefulDhw']+emit+branch+dist+store
    for act,exp in [(m['dhwEmission'],emit),(m['dhwBranch'],branch),(m['conditionedDhwDistribution'],dist),(m['dhwStorage'],store),(tw,req),(m['dhwComponent'],1.005*req),(m['auxDhw'],0)]:close(act,exp,name)
    qcalc=max(0,b['signedHeatTransfer']*b['heatingFraction']+m['heatingEmission']+m['heatingDistribution']+m['heatingStorage']-b['utilization']*(b['baseGains']*b['heatingFraction']+m['recoverableHeating']+b['finalDhwRecovery']));close(q,qcalc,name)
    if mode=='full-interval':close(b['heatingFraction'],1. if day>0 else 0.,name)
    runtime=drive=0.
    if q>0:
     bins=collections.Counter(roundaway(t[i]+(j-15)*k[i]+(f['siteMonthlyAmplitude'][i]-abs(14*k[i]))*math.sin(2*math.pi*j/n)) for j in range(1,n+1)); hgt=sum(max(0,20-j)*count*day/n for j,count in bins.items()); allocated=0
     for j,count in bins.items():
      qi=q*max(0,20-j)*count*day/n/hgt
      if qi<=0:continue
      sk=sink(mode,c,j);cap=12*(1-.00543*(sk-35));rt=qi/cap;fc=rt/(count*day/n*c['pipeAudit']['dailyOperatingHours']);require(0<=fc<=1 and sk>10,name);pl=.588 if fc<.5 else .588+.822*(fc-.5);cop=.4*(273.15+sk)/(sk-10)*pl;require(cop>=1,name);drive+=qi/cop;runtime+=rt;allocated+=qi;maxFC=max(maxFC,fc);actualcells+=1
     close(allocated,q,name)
    for act,exp in [(a['heatPumpActualRuntimeHours'],runtime),(m['heatingComponent'],drive),(m['environmentHeating'],q-drive),(a['heatPumpSourcePumpPowerKilowatts'],powSource),(a['heatPumpAuxiliaryKilowattHours'],runtime*powSource),(a['heatingPumpPowerKilowatts'],powHydro),(a['heatingHydronicDistributionAuxiliaryKilowattHours'],powHydro*a['heatingRuntimeHours']),(m['auxHeating'],runtime*powSource+powHydro*a['heatingRuntimeHours']),(m['heb'],drive+1.005*req+m['auxHeating'])]:close(act,exp,name)
    v=mm[id,i+1];expected=float(v['expected_heb_kwh']);close(float(v['actual_heb_kwh']),m['heb'],name);ok=abs(m['heb']-expected)<=.005;require(ok==(v['numeric_pass']=='True'),name);mp+=ok
    for key,value in [('heating',drive),('dhw',m['dhwComponent']),('auxH',m['auxHeating']),('auxD',m['auxDhw']),('source',runtime*powSource),('runtime',runtime),('hydro',powHydro*a['heatingRuntimeHours']),('hydroFull',powHydro*day*24),('days',day),('heb',m['heb'])]:s[key]+=value
    monthly.append(dict(mode=tag,id=id,month=i+1,required_heat=q,dhw_heat=tw,heating=drive,dhw=m['dhwComponent'],aux_heating=m['auxHeating'],aux_dhw=m['auxDhw'],runtime_h=runtime,heb=m['heb'],official=expected,delta=m['heb']-expected,monthly_pass=ok))
   climate='reference' if tr['semanticCase']=='REAL_REFERENCE' else 'site';r=rr[id];close(s['heb']/area,float(r['actual_annual_specific']),tag);ref=float(r['official_annual_specific']);
   for key,label in [('heating','HEB_RH'),('dhw','HEB_TW'),('auxH','HEB_RH_HE'),('auxD','HEB_TW_HE')]:
    lo,hi=bound(climate,label,area);services.append(dict(mode=tag,id=id,service=label,kwh=s[key],ref_lo=lo,ref_hi=hi,within=lo<=s[key]<=hi))
   lo,hi=bound(climate,'HEB_RH_HE',area);fraclo=(lo-s['hydroFull'])/s['source'];frachi=(hi-s['hydroFull'])/s['source'];aux.append(dict(mode=tag,id=id,source_full=s['source'],hydro_existing=s['hydro'],hydro_full_calendar=s['hydroFull'],runtime_hp=s['runtime'],heating_days=s['days'],ref_aux_lo=lo,ref_aux_hi=hi,source_fraction_needed_if_full_calendar_lo=fraclo,source_fraction_needed_if_full_calendar_hi=frachi,source_fraction_feasible_individually=fraclo<=1 and frachi>=0))
   annual.append(dict(mode=tag,id=id,**s,annual_heb=s['heb']/area,official=ref,max_fc=maxFC,monthly_matches=mp,annual_pass=abs(s['heb']/area-ref)<=.005,source_admitted=False))
# Paired source-fraction intervals at full-day hydronic runtime; not fitted input.
for tag in sorted(set(a['mode'] for a in aux)):
 x=[a for a in aux if a['mode']==tag];lo=max(a['source_fraction_needed_if_full_calendar_lo'] for a in x);hi=min(a['source_fraction_needed_if_full_calendar_hi'] for a in x)
 rk,sk=sorted(x,key=lambda a:a['heating_days']);ratio=sk['hydro_full_calendar']/rk['hydro_full_calendar'];sk_upper=ratio*rk['ref_aux_hi']+max(0,sk['source_full']-ratio*rk['source_full'])
 # Eliminate a common hydronic calendar duty d from E=H*d+S*f, where 0<=f<=1.
 # This is an upper bound even without enforcing the separate constraints on d.
 require(sk_upper<sk['ref_aux_lo'],(tag,'common duty/source infeasibility'))
 schedule.append(dict(mode=tag,common_external_share_low=lo,common_external_share_high=hi,common_share_possible=max(lo,0)<=min(hi,1),common_duty_and_source_sk_upper=sk_upper,sk_ref_lo=sk['ref_aux_lo'],unavoidable_gap=sk['ref_aux_lo']-sk_upper,common_duty_and_source_possible=False))
# Independently audit reference cross-class cells from compiled thermal margins.
refannual=[];refmonthly=[];eebref=next(m['value'] for m in oracle['tables']['certificate']['metrics'] if m['quantity']=='EEBRK,zul')
for mode in ('off','monthly','interval'):
 tag=f'ref-{mode}';d=E/tag;rr={r['id']:r for r in rows(d/A)};mm={(r['id'],int(r['month'])):r for r in rows(d/M)};traces=json.load(open(d/'maximum-reference-trace.json'));require(len(traces)==6,tag)
 for tr in traces:
  id=tr['id'];r=tr['data']['parent']['reference'];z=r['heating']['zones'][0];l=z['ledger'];c=z['heatingDistribution']['months'];b=z['finalBalance']['serviceBalanceMonths'];a=z['auxiliaryEnergy']['months'];cells=z['referenceHeatPumpCrossClassCells'];rating=r['combinedPowerKw'];area=r['allowableBenchmark']['bgf'];require(not r['statutoryAdmission'] and not r['scenario']['isComplete'],id);close(r['definition']['overrides']['heatPumpThermodynamicQualityFactor'],.36,id);close(rating,r['heatingPowerKw']+r['dhwPowerKw'],id);s=collections.defaultdict(float);mp=0;count=0
  for i,mon in enumerate(months):
   qH=qW=eH=eW=rtH=rtW=0;hs=0
   for v in (x for x in cells if x['month']==i+1):
    fc=(v['heatingHours']+v['dhwHours'])/v['calendarHours'];pl=.974 if fc<.5 else .974+.05*(fc-.5);close(fc,v['occupancy'],id);close(pl,v['partLoad'],id);require(0<=fc<=1+1e-12,id)
    for Q,H,D,T in [('heat','heatingHours','heatingDrive',v['dailyClass']),('dhw','dhwHours','dhwDrive',v['hourlyClass'])]:
     sk=(sink(mode,c[i],T) if v[H]>0 else 40) if Q=='heat' else 45;cap=rating*(1-.00318*(sk-35)+.0233*(T-7));q=v[H]*cap;close(q,v[Q],id);drive=q/(.36*(273.15+sk)/(sk-T)*pl) if q>0 else 0;close(drive,v[D],id)
     if Q=='heat':qH+=q;eH+=drive;rtH+=v[H]
     else:qW+=q;eW+=drive;rtW+=v[H]
    hs+=v['calendarHours'];refcells+=1
   close(hs,N[i]*24,id);close(qH,b[i]['requiredHeating'],id);close(qW,b[i]['requiredDhw'],id);close(eH,l['generationFinalEnergyElectricityHeating'][mon],id);close(eW,l['generationFinalEnergyElectricityDhw'][mon],id)
   ah=l['auxiliaryEnergyHeating'][mon];aw=l['auxiliaryEnergyDhw'][mon];p=a[i]['heatingPumpPowerKilowatts'];close(ah,p*a[i]['heatingRuntimeHours'],id);close(aw,a[i]['dhwStorageAuxiliaryKilowattHours'],id);close(a[i]['heatPumpAuxiliaryKilowattHours'],0,id)
   heb=eH+eW+ah+aw;v=mm[id,i+1];expected=float(v['expected_heb_kwh']);close(heb,float(v['actual_heb_kwh']),id);ok=abs(heb-expected)<=.005;require(ok==(v['numeric_pass']=='True'),id);mp+=ok
   maxH=p*b[i]['heatingDays']*24;minH=p*rtH;lo=eH+eW+aw+minH;hi=eH+eW+aw+maxH;within=lo-.005<=expected<=hi+.005;count+=within
   refbounds.append(dict(mode=tag,id=id,month=i+1,compressor_h=eH,compressor_dhw=eW,dhw_aux=aw,hydro_current=ah,hydro_min=minH,hydro_max=maxH,heb_lo=lo,heb_hi=hi,official=expected,within=within,uncovered_min=max(0,expected-.005-hi)))
   refmonthly.append(dict(mode=tag,id=id,month=i+1,heating=eH,dhw=eW,auxH=ah,auxD=aw,heb=heb,official=expected,delta=heb-expected,monthly_pass=ok))
   for key,val in [('heating',eH),('dhw',eW),('auxH',ah),('auxD',aw),('heb',heb),('hydroFull',maxH),('hydroMin',minH)]:s[key]+=val
  close(s['heb']/area,float(rr[id]['actual_annual_specific']),id);eeb=r['scenario']['finalEnergyKilowattHoursPerSquareMetreYear'];close(eeb,sum(r['scenario']['finalEnergyDemand'].values())/area,id)
  refannual.append(dict(mode=tag,id=id,**s,rating=rating,annual_heb=s['heb']/area,official=float(rr[id]['official_annual_specific']),monthly_matches=mp,annual_pass=abs(s['heb']/area-float(rr[id]['official_annual_specific']))<=.005,eeb=eeb,official_eeb=eebref,months_in_hydronic_envelope=count,source_admitted=False))
for mode in ('default','consolidated','conventional','h5050'):
 for name in ([A,M] if mode!='h5050' else ['h5050-phase3.33-case-census.csv','h5050-phase3.33-branch-comparison.csv','h5050-phase3.33-blocker-matrix.csv']):
  x=(E/mode/name).read_bytes();y=(P/mode/name).read_bytes();require(x==y,(mode,name));reg.append(dict(mode=mode,file=name,records=len(rows(E/mode/name)),sha256=hashlib.sha256(x).hexdigest(),identical=True))
coverage=rows(P/'B12I_COVERAGE.csv');require(len(coverage)==113,'coverage');require(sum(x['union_match']=='True' for x in coverage)==82,'matches');require(sum(x['union_executable']=='True' for x in coverage)==109,'coverage exec');require(not any(x['annual_pass'] and x['monthly_matches']==12 for x in annual+refannual),'new match');
for name,data in [('B12J_ACTUAL_ANNUAL.csv',annual),('B12J_ACTUAL_MONTHLY.csv',monthly),('B12J_SERVICES.csv',services),('B12J_AUXILIARY.csv',aux),('B12J_COMMON_SOURCE_SHARE.csv',schedule),('B12J_REFERENCE_ANNUAL.csv',refannual),('B12J_REFERENCE_MONTHLY.csv',refmonthly),('B12J_REFERENCE_RUNTIME_BOUNDS.csv',refbounds),('B12J_REGRESSION.csv',reg),('B12J_COVERAGE.csv',coverage)]:write(name,data)
summary=dict(checks=checks,max_arithmetic_delta=maxerr,actual_annual=len(annual),reference_annual=len(refannual),actual_months=len(monthly),reference_months=len(refmonthly),actual_active_cells=actualcells,reference_cells=refcells,actual_service_interval_matches=sum(x['within'] for x in services),actual_service_interval_total=len(services),common_full_calendar_source_share_possible=sum(x['common_share_possible'] for x in schedule),common_duty_and_source_possible=sum(x['common_duty_and_source_possible'] for x in schedule),reference_runtime_envelope_matches=sum(x['within'] for x in refbounds),reference_runtime_envelope_total=len(refbounds),new_complete_matches=0,union_executable=109,union_matches=82,strict_admission=0,regression_records=sum(x['records'] for x in reg),status='HOLD')
(E/'B12J_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
