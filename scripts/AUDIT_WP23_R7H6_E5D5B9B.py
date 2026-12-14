#!/usr/bin/env python3
"""Independent scalar benchmark/root checks from fixed compiled thermal inputs.
Not an independent building or generator simulation. Published HEB is never a solver input.
"""
import csv,json,sys,math,pathlib,subprocess
root=pathlib.Path(sys.argv[1]); parent=pathlib.Path(sys.argv[2]); script=pathlib.Path(__file__).parent
subprocess.run([sys.executable,str(script/'AUDIT_WP23_R7H6_E5D5B9.py'),str(root),str(parent/'off')],check=True,stdout=subprocess.DEVNULL)
s=json.loads((root/'summary.json').read_text()); checks=[]; groups={}; summers=[]
fixtures={5:('EFH V1',43.40),6:('EFH V1',43.40),7:('EFH V1',43.40),9:('EFH V2',26.00),10:('EFH V2',26.00),11:('EFH V2',26.00),21:('MFH V1',30.54),22:('MFH V1',30.54),26:('MFH V1',30.54),43:('NWG V1',34.49),44:('NWG V2',20.39)}
def check(mode,id,kind,delta,tol=1e-7):checks.append(dict(mode=mode,id=id,check=kind,delta=delta,tolerance=tol,pass_=math.isfinite(delta) and abs(delta)<=tol))
def monthly(a,lt):
    p=1+a['capacityWhPerK']/(lt+a['lv'])/15
    out=[]
    for t,v,g in zip(a['transmissionLossAtInitialLt'],a['ventilationLoss'],a['baseGainsWithoutDhw']):
        q=t*lt/a['initialLt']+v
        if q<=0:out.append(0);continue
        if g<=0:out.append(q);continue
        r=g/q
        if r>2:out.append(0);continue
        # Stable expm1 alternative to C# power quotient.
        z=math.log(r); eta=p/(p+1) if abs(z)<=1e-12 else math.expm1(p*z)/math.expm1((p+1)*z)
        out.append(max(0,q-eta*g))
    return out
for d in sorted(root.glob('b9a-*')):
    if not d.is_dir():continue
    traces=json.loads((d/'maximum-reference-trace.json').read_text()); n=0
    for t in traces:
        b=t['data'].get('b9');
        if not b:continue
        n+=1; a=b['allowableBenchmark']; i=a['iteration']; id=t['id']; table=t['table']; group,published=fixtures.get(table,('MFH V2',18.13)); renovation=group.endswith('V1'); h=a['grossVolume']/a['bgf']/3 if group.startswith('NWG') else 1
        lc=a['characteristicLengthMetres']; target=h*(14*(1+2.8/lc) if renovation else 8*(1+3/lc)); q=lambda l:sum(monthly(a,l))/a['bgf']
        check(d.name,id,'explicit fixture design benchmark',a['benchmark']-(0 if renovation else 1),0)
        check(d.name,id,'height factor',a['heightFactor']-h)
        check(d.name,id,'OIB design HWB',target-a['targetHwb'])
        check(d.name,id,'published HWB rounding interval',target-published,.00500001)
        lo,hi=0,a['initialLt']
        while q(hi)<target:hi*=2
        for _ in range(100):
            mid=(lo+hi)/2
            if q(mid)<target:lo=mid
            else:hi=mid
        lt=(lo+hi)/2
        check(d.name,id,'Python bisection vs C# bisection',lt-a['bisectionLt'],1e-6)
        check(d.name,id,'bisection annual HWB',q(lt)-target)
        abs_tol=.001 if d.name=="b9a-stop-001" else .01 if d.name in {"b9a-stop-01","b9a-stop-01-modern","b9a-stop-01-real","b9a-stop-01-ledger","b9a-stop-01-light"} else 1e-10
        rel_tol=.001 if d.name=="b9a-stop-relative" else 1e-11
        l=a['initialLt']; count=0
        for count in range(1,501):
            val=q(l)
            if abs(val-target)<=abs_tol or abs(val-target)/target<=rel_tol:break
            l*=1+(target/val-1)*l/(l+a['lv'])
        check(d.name,id,'Python Eq10 vs compiled Eq10',l-i['transmissionConductanceWattsPerKelvin'],1e-6)
        check(d.name,id,'iteration count',count-i['iterations'],0)
        check(d.name,id,'compiled annual HWB',q(i['transmissionConductanceWattsPerKelvin'])-i['achievedAnnualHeatingDemand'],1e-8)
        check(d.name,id,'convergence and non-admission',float(not i['converged'] or a['statutoryAdmission']),0)
        for k,(x,y) in enumerate(zip(monthly(a,i['transmissionConductanceWattsPerKelvin']),a['monthlyUsefulHeating']),1):check(d.name,id,f'month {k} independently evaluated useful heating',x-y)
        if d.name!='b9a-planned':check(d.name,id,'Eq103 combined rating',b['heatingPowerKw']+b['dhwPowerKw']-b['combinedPowerKw'])
        if d.name=='b9a-stop-01-ledger':groups[group]=dict(target=target,published=published,lt=i['transmissionConductanceWattsPerKelvin'],iterations=count,heating_kw=b['heatingPowerKw'],dhw_kw=b['dhwPowerKw'],combined_kw=b['combinedPowerKw'],solver_residual=q(l)-target)
    assert n==22,(d,n)
annual='H5056_2_FINAL_RECERTIFICATION_113.csv'; monthlyfile='H5056_2_MONTHLY_1356.csv'
for mode in ['off','b9a-category']:
    for f,keys,fields in [(annual,['id'],['actual_annual_specific','execution_state']), (monthlyfile,['id','month'],['actual_heb_kwh','execution_state'])]:
        def load(d):return {tuple(r[k] for k in keys):tuple(r[x] for x in fields) for r in csv.DictReader(open(d/f))}
        p,c=load(parent/mode),load(root/mode);assert p.keys()==c.keys()
        for k in p:check(mode,':'.join(k),f'parent {f} receipt identity',float(p[k]!=c[k]),0)
with open(root/'allowable_hwb_checks.csv','w') as f:w=csv.DictWriter(f,fieldnames=checks[0]);w.writeheader();w.writerows(checks)
rows=list(csv.DictReader(open(root/'monthly_comparison.csv')))
for r in rows:
    if r['mode']=='b9a-category' and r['month']=='7':summers.append({k:r[k] for k in ('table','expected_heb_kwh','actual_heb_kwh','delta_kwh')})
with open(root/'summer_residuals.csv','w') as f:w=csv.DictWriter(f,fieldnames=summers[0]);w.writeheader();w.writerows(summers)
# Independent Table 57 / Eqs.249,253 arithmetic and H5050 Eq.1 profile ledger.
repo=script.parent
profile={x['id']:x for x in json.load(open(repo/'normative-data/AT-OIB6-2025/usage_profiles_b8110_5_2025.json'))['profiles']}
comb={5:1,6:2,7:3,9:5,10:6,11:7,21:9,22:10,26:14,27:15,28:16,29:17,31:19,33:21,34:22,35:23,37:25,39:27,40:28,41:29,43:30,44:31}
oracle={x['combination']:{v['quantity']:v['value'] for v in x['tables']['certificate']['metrics']} for x in json.load(open(repo/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json'))['resultSets'] if 'certificate' in x['tables']}
months='january february march april may june july august september october november december'.split(); days=[31,28,31,30,31,30,31,31,30,31,30,31]
eeb=[]
for mode in ['b9a-stop-01-ledger','b9a-stop-01-light']:
 for t in json.load(open(root/mode/'maximum-reference-trace.json')):
  b=t['data'].get('b9')
  if not b:continue
  id=t['id']; table=t['table']; p=profile[b['preBalance']['zones'][0]['usageProfileId']['value']]; z=b['heating']['zones'][0]; sc=b['scenario']; area=sc['grossFloorAreaSquareMetres']; nwg=table in (43,44); height=b['allowableBenchmark']['heightFactor']; P=b['combinedPowerKw']
  for i,mon in enumerate(months):
   density=p['internalGainsHeatingWattsPerSquareMetre'] if not nwg else (p['internalGainsHeatingWattsPerSquareMetre']+p['internalGainsCoolingWattsPerSquareMetre'])/2*height
   expected=density*p['equipmentGainFraction']*area*days[i]*24/1000
   check(mode,id,'monthly profile electricity '+mon,sc['householdOrOperationalElectricity'][mon]-expected)
   if table in (5,9,21,27,33,39):
    ax=z['auxiliaryEnergy']['months'][i]; avail=24*max(p['monthlyUsageDays'][i],z['heatingPeriod']['months'][i]['heatingDays']); run=ax['combinedGeneratorRuntimeHours'];check(mode,id,'Table57 solid fan '+mon,ax['heatingBoilerAuxiliaryKilowattHours']-.0015*P*min(1.5*run,avail));check(mode,id,'Table57 blower Eq253 '+mon,ax['heatingBiomassFeedAuxiliaryKilowattHours']-.06*P*.004*avail)
   if nwg:check(mode,id,'reference lighting '+mon,sc['lightingEnergyDemand'][mon]-.5*25.76*area*height*p['monthlyUsageDays'][i]/sum(p['monthlyUsageDays']))
  actual=sc['finalEnergyKilowattHoursPerSquareMetreYear']; expected=oracle[str(comb[table])]['EEBRK,zul']; delta=actual-expected
  eeb.append(dict(mode=mode,table=table,actual=actual,expected=expected,delta=delta,pass_=abs(delta)<=.0050001));
  if not nwg:check(mode,id,'published EEB rounding',delta,.0050001)
with open(root/'allowable_hwb_checks.csv','w') as f:w=csv.DictWriter(f,fieldnames=checks[0]);w.writeheader();w.writerows(checks)
with open(root/'published_eeb_comparison.csv','w') as f:w=csv.DictWriter(f,fieldnames=eeb[0]);w.writeheader();w.writerows(eeb)
selected=s['mode_results']['b9a-stop-01-ledger']; assert selected['census_numeric_pass']==64 and selected['target_pass']==20 and selected['monthly_pass']==240
assert all(not x['unselected_annual_differences'] and not x['unselected_monthly_differences'] for x in s['mode_results'].values());assert s['checks']==s['checks_pass']
s.update(stage='B9B',benchmark_groups=groups,independent_scalar_and_parent_checks=len(checks),independent_scalar_and_parent_pass=sum(x['pass_'] for x in checks),published_eeb_pass={m:sum(r['pass_'] for r in eeb if r['mode']==m) for m in ['b9a-stop-01-ledger','b9a-stop-01-light']},selected_mode='b9a-stop-01-ledger',best_nwg_discriminator='b9a-stop-01-light',notes='Fixed upstream inputs and arithmetic only; tolerance and reference equipment age are validation hypotheses. NWG remains unresolved. H5050 allowable EEB aggregate, not independent published service components. No new statutory admission.')
(root/'summary.json').write_text(json.dumps(s,indent=2)); assert all(x['pass_'] for x in checks),[x for x in checks if not x['pass_']][:15]; print(json.dumps(s,indent=2))
