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
        check(d.name,id,'Python bisection vs compiled Eq10',lt-i['transmissionConductanceWattsPerKelvin'],1e-5)
        check(d.name,id,'bisection annual HWB',q(lt)-target)
        l=a['initialLt']; count=0
        for count in range(1,501):
            val=q(l)
            if abs(val-target)<=1e-10 or abs(val-target)/target<=1e-11:break
            l*=1+(target/val-1)*l/(l+a['lv'])
        check(d.name,id,'Python Eq10 vs compiled Eq10',l-i['transmissionConductanceWattsPerKelvin'],1e-6)
        check(d.name,id,'iteration count',count-i['iterations'],0)
        check(d.name,id,'compiled annual HWB',q(i['transmissionConductanceWattsPerKelvin'])-target,1e-8)
        check(d.name,id,'convergence and non-admission',float(not i['converged'] or a['statutoryAdmission']),0)
        for k,(x,y) in enumerate(zip(monthly(a,i['transmissionConductanceWattsPerKelvin']),a['monthlyUsefulHeating']),1):check(d.name,id,f'month {k} independently evaluated useful heating',x-y)
        if d.name!='b9a-planned':check(d.name,id,'Eq103 combined rating',b['heatingPowerKw']+b['dhwPowerKw']-b['combinedPowerKw'])
        if d.name=='b9a-category':groups[group]=dict(target=target,published=published,lt=i['transmissionConductanceWattsPerKelvin'],iterations=count,heating_kw=b['heatingPowerKw'],dhw_kw=b['dhwPowerKw'],combined_kw=b['combinedPowerKw'],solver_residual=q(l)-target)
    assert n==22,(d,n)
annual='H5056_2_FINAL_RECERTIFICATION_113.csv'; monthlyfile='H5056_2_MONTHLY_1356.csv'
for mode in ['off','combined-category']:
    for f,keys,fields in [(annual,['id'],['actual_annual_specific','execution_state']), (monthlyfile,['id','month'],['actual_heb_kwh','execution_state'])]:
        def load(d):return {tuple(r[k] for k in keys):tuple(r[x] for x in fields) for r in csv.DictReader(open(d/f))}
        p,c=load(parent/mode),load(root/mode);assert p.keys()==c.keys()
        for k in p:check(mode,':'.join(k),f'parent {f} receipt identity',float(p[k]!=c[k]),0)
with open(root/'allowable_hwb_checks.csv','w') as f:w=csv.DictWriter(f,fieldnames=checks[0]);w.writeheader();w.writerows(checks)
rows=list(csv.DictReader(open(root/'monthly_comparison.csv')))
for r in rows:
    if r['mode']=='b9a-category' and r['month']=='7':summers.append({k:r[k] for k in ('table','expected_heb_kwh','actual_heb_kwh','delta_kwh')})
with open(root/'summer_residuals.csv','w') as f:w=csv.DictWriter(f,fieldnames=summers[0]);w.writeheader();w.writerows(summers)
s.update(stage='B9A',benchmark_groups=groups,independent_scalar_and_parent_checks=len(checks),independent_scalar_and_parent_pass=sum(x['pass_'] for x in checks),max_abs_scalar_check_excluding_published_rounding=max(abs(x['delta']) for x in checks if x['check']!='published HWB rounding interval'),summer_residuals=summers,notes='Fixed upstream thermal inputs: independent scalar HWB reconstruction and parent comparison; not independent full-building or equipment calculation. Validation-only fixture assumptions; no new source-exact acceptance.');assert all(x['pass_'] for x in checks),[x for x in checks if not x['pass_']][:10];assert s['checks']==s['checks_pass'];assert all(not x['unselected_annual_differences'] and not x['unselected_monthly_differences'] and x['census_numeric_pass']==44 for x in s['mode_results'].values())
(root/'summary.json').write_text(json.dumps(s,indent=2)); print(json.dumps(s,indent=2))
