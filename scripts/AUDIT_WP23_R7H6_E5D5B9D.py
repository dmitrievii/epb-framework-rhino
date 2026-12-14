#!/usr/bin/env python3
"""Independent scalar checks and post-execution inverse discrimination; no oracle inputs to C#.
Requires freshly executed B9D receipts and the extracted B9C selected full census.
Upstream building losses, DHW thermal loss breakdown, and pipe geometry are fixed receipts.
"""
import csv,json,math,sys,pathlib
root=pathlib.Path(sys.argv[1]); parent=pathlib.Path(sys.argv[2]); repo=pathlib.Path(__file__).resolve().parent.parent
mn='january february march april may june july august september october november december'.split(); days=[31,28,31,30,31,30,31,31,30,31,30,31]
selected='b9a-stop-01-ledger'; best='b9a-stop-01-nwg-b9d-light-net-equal'; tol=.005
profiles={p['id']:p for p in json.load(open(repo/'normative-data/AT-OIB6-2025/usage_profiles_b8110_5_2025.json'))['profiles']}; office=profiles['OFFICE']
checks=[]; modes=[]; winter=[]; summer=[]; summer_summary=[]; benchmarks=[]; literal=[]
def check(mode,id,month,name,actual,expected,tolerance=1e-7):
 d=actual-expected; checks.append(dict(mode=mode,id=id,month=month,check=name,calculated=actual,expected=expected,delta=d,tolerance=tolerance,passed=math.isfinite(d) and abs(d)<=tolerance))
def rows(d,n):return list(csv.DictReader(open(d/n)))
def write(name,r):
 with open(root/name,'w') as f:w=csv.DictWriter(f,fieldnames=r[0]);w.writeheader();w.writerows(r)
def eta(g,a):
 if g==0:return 1.
 if abs(g-1)<1e-12:return a/(a+1)
 return math.expm1(a*math.log(g))/math.expm1((a+1)*math.log(g))
def useful(q,g,a):
 if q<=0:return 0.
 if g<=0:return q
 if g/q>2:return 0.
 return max(0.,q-eta(g/q,a)*g)
def monthly_hwb(a,lt):return sum(useful(t*lt/a['initialLt']+v,g,1+a['capacityWhPerK']/(lt+a['lv'])/15) for t,v,g in zip(a['transmissionLossAtInitialLt'],a['ventilationLoss'],a['baseGainsWithoutDhw']))/a['bgf']
def interval(y,base,dyn,p):return p*dyn/(y+tol-base),p*dyn/(y-tol-base)
def calc(b,i,base=None,lt=None,p=None):
 # Eq.(1)-(6), (19)-(21), (38), (66), (74), (121), (226)-(228), (243), Table 56.
 z=b['heating']['zones'][0]; s=z['finalBalance']['serviceBalanceMonths'][i]; ds=z['heatingDistribution']['months'][i]; pa=ds['pipeAudit']; a=b['allowableBenchmark']; mon=mn[i]
 bf=b['preBalance']['zones'][0]['referenceFloorAreaSquareMetres']; lt=b['allowableLt'] if lt is None else lt; p=b['combinedPowerKw'] if p is None else p; base=s['baseGains'] if base is None else base
 lv=b['referenceLv']; tau=a['capacityWhPerK']/(lt+lv); numerical=1+tau/15; qloss=s['signedHeatTransfer']+a['transmissionLossAtInitialLt'][i]*(lt-b['allowableLt'])/a['initialLt'];
 ti=20.; te=ds['monthlyOutdoorTemperatureCelsius']; nat=ds['normalOutdoorTemperatureCelsius']; dhw_rec=s['finalDhwRecovery']; hd=ds['heatingDays']; frac=s['heatingFraction'];
 limit=ti-(15+tau)*(max(0.,base)+dhw_rec)/((30+tau)*(lt+lv)*.001*24*days[i]); load=max(0.,(limit-te)/(limit-nat)); mean=ti+27.5*load**(1/1.3)
 conditioned=pa['conditionedConductanceWattsPerKelvin']*max(0.,mean-ti)*hd*14/1000; unconditioned=pa['unconditionedConductanceWattsPerKelvin']*max(0.,mean-(ti+te)/2)*hd*14/1000
 emit=z['ledger']['heatingEmissionLosses'][mon]; qloss_f=max(0.,qloss*frac); rec=emit+conditioned+dhw_rec; gain=max(0.,base*frac)+rec; util=eta(gain/qloss_f,numerical) if qloss_f>0 else 0.
 qh=max(0.,qloss_f+emit+conditioned+unconditioned-util*gain)
 # The stored reference DHW loss components are upstream inputs to this audit.
 tw_circ=(27+.011*bf)*24*days[i]/1000; qtw=s['usefulDhw']+sum(z['ledger'][k][mon] for k in ('dhwEmissionLosses','dhwDistributionLosses','dhwStorageLosses'))-.5*tw_circ
 store=(44+.076*bf)/1000*2.5*s['usefulDhw']/p; pump_power=(45+.110*bf)/1000; hydronic=pump_power*(qh+qtw)/p; loss=.02*(qh+qtw); heb=qh+qtw+loss+tw_circ+store+hydronic
 return dict(HEB=heb,required_h=qh,required_tw=qtw,limit=limit,mean=mean,conditioned=conditioned,distribution=conditioned+unconditioned,utilization=util,circulation=tw_circ,charging=store,hydronic=hydronic,secondary_loss=loss,combined_rating=p,qloss=qloss)
def bisect_gain(b,i,y,lt,p):
 lo=0.; hi=max(1.,b['demand']['zones'][0]['heatGainsHeating'][mn[i]]*2)
 if calc(b,i,lo,lt,p)['HEB']<y or calc(b,i,hi,lt,p)['HEB']>y:return None
 for _ in range(90):
  mid=(lo+hi)/2
  if calc(b,i,mid,lt,p)['HEB']>y:lo=mid
  else:hi=mid
 return (lo+hi)/2
annual='H5056_2_FINAL_RECERTIFICATION_113.csv'; monthly='H5056_2_MONTHLY_1356.csv'; targeted='H5056_2_NWG_TARGETED_MONTHLY_24.csv'
pa={r['id']:r for r in rows(parent,annual)}; pm={(r['id'],r['month']):r for r in rows(parent,monthly)}
fa=rows(root/'full_baseline',annual); fm=rows(root/'full_baseline',monthly);assert len(fa)==113 and len(fm)==1356
for r in fa:check('full_baseline',r['id'],0,'parent annual HEB identity',float(r['actual_annual_specific']!=pa[r['id']]['actual_annual_specific']),0,0)
for r in fm:check('full_baseline',r['id'],r['month'],'parent monthly HEB identity',float(r['actual_heb_kwh']!=pm[r['id'],r['month']]['actual_heb_kwh']),0,0)
pass_count=sum(bool(r['annual_delta']) and abs(float(r['annual_delta']))<=.0050001 and bool(r['monthly_max_delta_kwh']) and float(r['monthly_max_delta_kwh'])<=.0050001 for r in fa); assert pass_count==64
for d in sorted((root/'targeted').iterdir()):
 if not d.is_dir() or not (d/targeted).exists():continue
 rr=rows(d,targeted); assert len(rr)==24 and all(r['actual_heb_kwh'] for r in rr); errors=[float(r['actual_heb_kwh'])-float(r['expected_heb_kwh']) for r in rr]; mode=d.name
 modes.append(dict(mode=mode,cells=len(rr),monthly_pass=sum(abs(x)<=.0050001 for x in errors),mae=sum(map(abs,errors))/24,rmse=math.sqrt(sum(x*x for x in errors)/24),max_abs=max(map(abs,errors)),summer_mae=sum(abs(e) for r,e in zip(rr,errors) if int(r['month']) in range(5,10))/10))
 for t in json.load(open(d/'maximum-reference-trace.json')):
  b=t['data']['b9']; id=t['id']; z=b['heating']['zones'][0]; area=b['allowableBenchmark']['bgf']; bf=b['preBalance']['zones'][0]['referenceFloorAreaSquareMetres']; p=b['combinedPowerKw']; a=b['allowableBenchmark']; nat=z['heatingDistribution']['months'][0]['normalOutdoorTemperatureCelsius'];
  ph=(b['designVentilationWK']+b['designTransmissionWK'])*(20-nat)/1000; ptw=.1*((area if mode.endswith('gross-dhw') else bf)*office['dailyDhwHeatDemandWhPerSquareMetre']/36)**.7
  check(mode,id,0,'Eq76 heating kW',ph,b['heatingPowerKw']);check(mode,id,0,'Eq43 DHW kW',ptw,b['dhwPowerKw']);check(mode,id,0,'Eq103 combined kW',ph+ptw,p);check(mode,id,0,'Eq9 reference LV',.34*.38*area*2.6*.8,b['referenceLv']);check(mode,id,0,'Eq10 achieved HWB',monthly_hwb(a,b['allowableLt']),a['iteration']['achievedAnnualHeatingDemand']);check(mode,id,0,'nonposting guard',float(b['statutoryAdmission']),0,0)
  for i,mon in enumerate(mn):
   s=z['finalBalance']['serviceBalanceMonths'][i]; ds=z['heatingDistribution']['months'][i]; aux=z['auxiliaryEnergy']['months'][i]; gen=z['heatingGeneration']['months'][i]; y=b['scenario']['heatingEnergyDemand'][mon]; q=calc(b,i)
   pairs=[('HEB',q['HEB'],y),('Eq6 limit',q['limit'],ds['heatingLimitTemperatureCelsius']),('Eq2-5 mean circuit',q['mean'],ds['meanHeatingCircuitTemperatureCelsius']),('Eq66 distribution',q['distribution'],ds['totalDistributionLossKilowattHours']),('Eq66 conditioned distribution',q['conditioned'],ds['conditionedDistributionLossKilowattHours']),('Eq74 required heating',q['required_h'],s['requiredHeating']),('Eq38 required DHW',q['required_tw'],s['requiredDhw']),('Eq121 secondary loss',q['secondary_loss'],gen['secondaryHeatExchangerLossKilowattHours']),('Eq226 circulation',q['circulation'],aux['dhwDistributionAuxiliaryKilowattHours']),('Eq227/228 charging',q['charging'],aux['dhwStorageAuxiliaryKilowattHours']),('Eq243 hydronic',q['hydronic'],aux['heatingHydronicDistributionAuxiliaryKilowattHours'])]
   for name,v,expected in pairs:check(mode,id,i+1,name,v,expected)
   check(mode,id,i+1,'H5050 EEB ledger',b['scenario']['finalEnergyDemand'][mon],sum(f['energyKilowattHours'][mon] for f in b['carrierLedger']['flows'] if not f['isExport']))
  if mode==selected:
   bounds=[]; scales=[]; st=[]; hy=[]
   for i in range(4,9):
    m=i+1; mon=mn[i]; expected=float(next(r['expected_heb_kwh'] for r in rr if r['id']==id and int(r['month'])==m)); q=calc(b,i); assert q['required_h']==0
    fixed=q['HEB']-q['charging']-q['hydronic']; dynamic=q['charging']+q['hydronic']; lo,hi=interval(expected,fixed,dynamic,p); slo,shi=(expected-tol-fixed)/dynamic,(expected+tol-fixed)/dynamic
    sl,sh=interval(expected,fixed+q['hydronic'],q['charging'],p); hl,hh=interval(expected,fixed+q['charging'],q['hydronic'],p);bounds.append((lo,hi));scales.append((slo,shi));st.append((sl,sh));hy.append((hl,hh));
    summer.append(dict(id=id,month=m,published=expected,replay=q['HEB'],residual=q['HEB']-expected,fixed_heat_and_circulation=fixed,charging=q['charging'],hydronic=q['hydronic'],rating_kw=p,common_rating_min=lo,common_rating_max=hi,numerator_scale_min=slo,numerator_scale_max=shi,charging_only_min_kw=sl,charging_only_max_kw=sh,hydronic_only_min_kw=hl,hydronic_only_max_kw=hh))
    for name,p_test in [('Eq43 DHW-only transfer rating',b['dhwPowerKw']),('Eq76 heating-only rating',b['heatingPowerKw']),('ceil combined kW',math.ceil(p)),('nearest half-kW combined',round(p*2)/2)]:
     yy=calc(b,i,p=p_test)['HEB'];literal.append(dict(id=id,month=m,alternative=name,rating_kw=p_test,published=expected,predicted=yy,residual=yy-expected,passed=abs(yy-expected)<=tol))
   intersection=lambda xs:(max(v[0] for v in xs),min(v[1] for v in xs)); lo,hi=intersection(bounds); slo,shi=intersection(scales); stlo,sthi=intersection(st); hylo,hyhi=intersection(hy)
   summer_summary.append(dict(id=id,baseline_rating=p,rating_min=lo,rating_max=hi,rating_shift_min=lo-p,rating_shift_max=hi-p,scale_min=slo,scale_max=shi,storage_only_shift_min=stlo-p,storage_only_shift_max=sthi-p,hydronic_only_shift_min=hylo-p,hydronic_only_shift_max=hyhi-p))
   # If ALL denominator difference came from LT, the independent Eq10 HWB would no longer match the source benchmark.
   for tag,pp in [('lower',lo),('upper',hi)]:
    ltp=b['allowableLt']+(pp-p)*1000/(20-nat); benchmarks.append(dict(id=id,bound=tag,conditional_rating_kw=pp,conditional_lt_wk=ltp,target_hwb=a['targetHwb'],implied_hwb=monthly_hwb(a,ltp),delta=monthly_hwb(a,ltp)-a['targetHwb']))
  if mode==best:
   # Conditional winter inversion with pipe temperature and losses recomputed, heating days frozen.
   for i in [0,1,2,3,9,10,11]:
    m=i+1; published=float(next(r['expected_heb_kwh'] for r in rr if r['id']==id and int(r['month'])==m)); base=z['finalBalance']['serviceBalanceMonths'][i]['baseGains'];
    for tag,pp,lt in [('baseline',p,b['allowableLt']),('conditional_rating_only',p+.67,b['allowableLt']),('conditional_lt_only',p+.67,b['allowableLt']+.67*1000/(20-nat))]:
     glo=bisect_gain(b,i,published+tol,lt,pp); ghi=bisect_gain(b,i,published-tol,lt,pp)
     if glo is None or ghi is None:continue
     winter.append(dict(id=id,month=m,hypothesis=tag,baseline_base_gain=base,compatible_gain_min=glo,compatible_gain_max=ghi,adjustment_min=glo-base,adjustment_max=ghi-base,conditional_rating_kw=pp,conditional_lt_wk=lt))
assert len(modes)==13, len(modes)
write('independent_checks.csv',checks);write('mode_comparison.csv',modes);write('summer_intervals.csv',summer);write('summer_summary.csv',summer_summary);write('summer_literal_controls.csv',literal);write('summer_lt_counterfactual.csv',benchmarks);write('winter_gain_intervals.csv',winter)
# Check the cross-variant common shift intersections, rather than conflating independent fit with source identification.
common=lambda a,b:(max(r[a] for r in summer_summary),min(r[b] for r in summer_summary))
intersections={n:common(n+'_min',n+'_max') for n in ('rating_shift','scale','storage_only_shift','hydronic_only_shift')}
win=[]
for tag in ('baseline','conditional_rating_only','conditional_lt_only'):
 for m in (1,2,3,4,10,11,12):
  vals=[r for r in winter if r['month']==m and r['hypothesis']==tag]
  if len(vals)!=2:continue
  lo=max(r['adjustment_min'] for r in vals);hi=min(r['adjustment_max'] for r in vals);win.append(dict(hypothesis=tag,month=m,overlap=lo<=hi,intersection_min=lo,intersection_max=hi,gap=max(0,lo-hi)))
write('winter_common_gain_discriminator.csv',win)
summary=dict(stage='B9D',selected=selected,new_nwg_vectors=0,cumulative_numeric=pass_count,strict_source_exact=0,statutory_admission='HOLD',full_census_monthly=1356,targeted_modes=len(modes),targeted_cells=sum(m['cells'] for m in modes),checks=len(checks),checks_pass=sum(r['passed'] for r in checks),max_scalar_delta=max(abs(r['delta']) for r in checks),modes=modes,summer_intersections=intersections,summer_rating_intervals=summer_summary,winter_common_gain_overlap={tag:sum(r['overlap'] for r in win if r['hypothesis']==tag) for tag in ('baseline','conditional_rating_only','conditional_lt_only')},winter_min_gap_by_hypothesis={tag:min(r['gap'] for r in win if r['hypothesis']==tag) for tag in ('baseline','conditional_rating_only','conditional_lt_only')},notes='Independent scalar reconstruction freezes upstream thermal losses, pipe geometry and heating days; inverse quantities are conditional postprocessing only. The 0.67 kW counterfactual is NOT passed to C#.')
json.dump(summary,open(root/'summary.json','w'),indent=2); print(json.dumps({k:v for k,v in summary.items() if k not in ('modes','summer_rating_intervals')},indent=2)); assert all(r['passed'] for r in checks), [r for r in checks if not r['passed']][:10]
# Additional independent oracle comparison and shared-LT counterfactual sweep.
cert={str(x['combination']):{v['quantity']:v['value'] for v in x['tables']['certificate']['metrics']} for x in json.load(open(repo/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json'))['resultSets'] if 'certificate' in x['tables']}
eeb=[]
for m in modes:
 for t in json.load(open(root/'targeted'/m['mode']/'maximum-reference-trace.json')):
  b=t['data']['b9']; id=t['id']; c=30 if id.startswith('T43-') else 31; y=cert[str(c)]['EEBRK,zul']; ac=sum(b['scenario']['finalEnergyDemand'].values())/b['allowableBenchmark']['bgf']
  eeb.append(dict(mode=m['mode'],id=id,published=y,calculated=ac,residual=ac-y,passed=abs(ac-y)<=tol))
write('published_eeb_comparison.csv',eeb)
# Sample the entire common conditional summer rating shift, not just its midpoint.
# This is a grid discriminator with frozen heating days, not a proof over all physical models.
traces={t['id']:t['data']['b9'] for t in json.load(open(root/'targeted'/best/'maximum-reference-trace.json'))}; rr=rows(root/'targeted'/best,targeted)
lo,hi=intersections['rating_shift']; grid=[]
for k in range(101):
 shift=lo+(hi-lo)*k/100
 for i in [0,1,2,3,9,10,11]:
  intervals=[]
  for id,b in traces.items():
   z=b['heating']['zones'][0]; nat=z['heatingDistribution']['months'][i]['normalOutdoorTemperatureCelsius']; lt=b['allowableLt']+shift*1000/(20-nat); p=b['combinedPowerKw']+shift; base=z['finalBalance']['serviceBalanceMonths'][i]['baseGains']; y=float(next(r['expected_heb_kwh'] for r in rr if r['id']==id and int(r['month'])==i+1)); intervals.append((bisect_gain(b,i,y+tol,lt,p)-base,bisect_gain(b,i,y-tol,lt,p)-base))
  l=max(x[0] for x in intervals); h=min(x[1] for x in intervals);grid.append(dict(shift_kw=shift,month=i+1,overlap=l<=h,gap=max(0,l-h)))
write('coupled_rating_gain_grid.csv',grid)
summary['published_eeb_pass_by_mode']={m['mode']:sum(x['passed'] for x in eeb if x['mode']==m['mode']) for m in modes}
summary['coupled_grid']={'samples':101,'month_pairs':len(grid),'all_seven_months_overlap':sum(all(r['overlap'] for r in grid if r['shift_kw']==s) for s in sorted({r['shift_kw'] for r in grid})),'minimum_gap_by_month':{m:min(r['gap'] for r in grid if r['month']==m) for m in (1,2,3,4,10,11,12)}}
json.dump(summary,open(root/'summary.json','w'),indent=2)
print(json.dumps({'published_eeb_pass_by_mode':summary['published_eeb_pass_by_mode'],'coupled_grid':summary['coupled_grid']},indent=2))
