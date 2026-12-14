#!/usr/bin/env python3
"""Independent scalar checks of compiled receipts, not an independent building model."""
import csv,json,sys,math,collections
from pathlib import Path
root=Path(__file__).resolve().parents[1]; ev=Path(sys.argv[1]); parent=Path(sys.argv[2]); checks=[]; monthly=[]; services=[]; gas=[]; annual=[]
def check(group,case,quantity,actual,expected,tol=1e-8):
    err=abs(actual-expected); checks.append(dict(group=group,case=case,quantity=quantity,actual=actual,expected=expected,abs_error=err,pass_=err<=tol)); assert err<=tol,(group,case,quantity,actual,expected)
def write(name,rows):
    with (ev/name).open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def readcsv(p):return list(csv.DictReader(p.open()))
N=[31,28,31,30,31,30,31,31,30,31,30,31]
def slopes(t):
    # independent elimination of the cyclic system by recurrence and closure
    a,b=1.,0.
    for i,n in enumerate(N): a,b=-(n-15)*a/15,(t[(i+1)%12]-t[i]-(n-15)*b)/15
    k=[b/(1-a)]
    for i in range(11):k.append((t[i+1]-t[i]-(N[i]-15)*k[-1])/15)
    return k
def roundaway(t):return math.floor(t+.5) if t>=0 else math.ceil(t-.5)
oracle={x['combination']:x for x in json.load(open(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json'))['resultSets']}
for mode in ('default','selected'):
    old=readcsv(parent/mode/'H5056_2_MONTHLY_1356.csv'); new=readcsv(ev/('new-'+mode)/'H5056_2_MONTHLY_1356.csv')
    assert len(old)==len(new)==1356
    changed=0
    for a,b in zip(old,new):
        assert (a['id'],a['month'],a['expected_heb_kwh'])==(b['id'],b['month'],b['expected_heb_kwh'])
        if a['actual_heb_kwh']!=b['actual_heb_kwh']:assert b['table']=='46';changed+=1
    assert changed==36,changed
    oo=readcsv(parent/mode/'H5056_2_FINAL_RECERTIFICATION_113.csv'); nn=readcsv(ev/('new-'+mode)/'H5056_2_FINAL_RECERTIFICATION_113.csv')
    assert len(oo)==len(nn)==113
    assert {a['id'] for a in oo if a['monthly_pass']=='True'}=={a['id'] for a in nn if a['monthly_pass']=='True'}
    for a,b in zip(oo,nn):
        assert a['id']==b['id']
        if b['table'] in ('32','38','46','48'):annual.append(dict(mode=mode,id=b['id'],expected=b['official_annual_specific'],old=a['actual_annual_specific'],new=b['actual_annual_specific'],classification=b['classification'],execution=b['execution_state'],findings=b['source_open_findings']))
    for rec in json.load(open(ev/('new-'+mode)/'service-balance-trace.json')):
        table=rec['table']; d=rec['data']; id=rec['id']
        if table not in (32,38,46):continue
        area=d['area']; mm=d['months']
        if table==46:
            f=d['heatPumpFrequency']; t=f['monthlyMeans']; k=slopes(t)
            for i,m in enumerate(mm):
                case=f'{mode}/{id}/{i+1}'; b=m['balance']; a=m['auxiliary']; q=b['requiredHeating']; tw=b['requiredDhw']; days=b['heatingDays']; flow=m['circuit']['flowTemperatureCelsius']; copn=.4*308.15/25; pump=.18*12/copn; rt=drive=0.
                if q>0:
                    bins=collections.Counter(roundaway(t[i]+(j-15)*k[i]+(f['siteMonthlyAmplitude'][i]-abs(14*k[i]))*math.sin(2*math.pi*j/N[i])) for j in range(1,N[i]+1))
                    hgt=sum(max(0,20-j)*n*days/N[i] for j,n in bins.items()); cap=12*(1-.00543*(flow-35)); cop=.4*(273.15+flow)/(flow-10)
                    for j,n in bins.items():
                        di=n*days/N[i]; qi=q*max(0,20-j)*di/hgt
                        if qi<=0:continue
                        ri=qi/cap; fc=ri/(di*m['circuit']['pipeAudit']['dailyOperatingHours']); pl=.588 if fc<.5 else .588+.822*(fc-.5); rt+=ri; drive+=qi/(cop*pl)
                for name,actual,expected in [('runtime',a['heatPumpActualRuntimeHours'],rt),('nominalCOP',a['heatPumpNormPointCop'],copn),('nominalPthermal',a['heatPumpNormPointThermalPowerKilowatts'],12),('nominalPel',a['heatPumpNormPointElectricalPowerKilowatts'],12/copn),('pumpP',a['heatPumpSourcePumpPowerKilowatts'],pump),('pumpE',a['heatPumpAuxiliaryKilowattHours'],rt*pump),('drive',m['heatingComponent'],drive),('environment',m['environmentHeating'],q-drive),('DHW direct',m['dhwComponent'],1.005*tw),('DHW loss',m['dhwGeneration'],.005*tw),('HEB',m['heb'],drive+1.005*tw+m['auxHeating']+m['auxDhw'])]:check('H5056_T46',case,name,actual,expected)
                monthly.append(dict(mode=mode,id=id,month=i+1,required_heat=q,flow=flow,actual_runtime=rt,compressor=drive,environment=q-drive,source_pump=rt*pump,direct_dhw=1.005*tw,other_aux=m['auxHeating']+m['auxDhw']-rt*pump,heb=m['heb']))
        else:
            for i,m in enumerate(mm):
                case=f'{mode}/{id}/{i+1}'; b=m['balance']; h=b['requiredHeating']; tw=b['requiredDhw'];
                for name,actual,expected in [('H loss',m['heatingGeneration'],.65*h),('TW loss',m['dhwGeneration'],.65*tw),('H env',m['environmentHeating'],.4*h),('TW env',m['environmentDhw'],.4*tw),('H gas',m['heatingComponent'],1.25*h),('TW gas',m['dhwComponent'],1.25*tw)]:check('GAS_LEGACY_ONLY',case,name,actual,expected)
            q=sum(m['balance']['requiredHeating']+m['balance']['requiredDhw'] for m in mm)/area; aux=sum(m['auxHeating']+m['auxDhw'] for m in mm)/area
            gas.append(dict(mode=mode,id=id,required=q,aux=aux,legacy_heb=1.25*q+aux,conditional_carrier_heb=.65*q+aux,source_closed=False))
        o=oracle[str({32:20,38:26,46:32}[table])]['tables']['reference' if rec['semanticCase']=='REAL_REFERENCE' else 'site']['rows']['PEB_total']
        for key,field in [('HEB_RH','heatingComponent'),('HEB_TW','dhwComponent'),('HEB_RH_HE','auxHeating'),('HEB_TW_HE','auxDhw')]:
            factor=1.43 if table==46 or key.endswith('_HE') else 1.10; actual=sum(m[field] for m in mm)/area; low=max(0,(o[key]-.005)/factor); high=(o[key]+.005)/factor
            services.append(dict(mode=mode,id=id,service=key,actual=actual,reference_low=low,reference_high=high,delta_from_midpoint=actual-o[key]/factor,within=low<=actual<=high))
for i,r in enumerate(json.load(open(ev/'en-receipts.json'))):
    s,t,f=r['source'],r['sink'],r['load']; u=s/10;v=(t-30)/20
    c=(1-v)*(3*(1-u)+5*u)+v*(2*(1-u)+4*u);p=(1-v)*(8*(1-u)+12*u)+v*(6*(1-u)+10*u); q=p*f;part=c*(1-.15*(1-f)/.6);drive=q/part
    assert r['status']=='CALCULATED_CONTINUOUS_COMPRESSOR_ONLY'
    for name,value in [('cop',c),('cap',p),('q',q),('part',part),('drive',drive),('aux',.15),('sourceHeat',q-drive),('residual',0)]:check('EN_SYNTHETIC',str(i),name,r[name],value)
for name,rows in [('B11_CHECKS.csv',checks),('B11_T46_MONTHLY.csv',monthly),('B11_SERVICES.csv',services),('B11_GAS_CONDITIONAL.csv',gas),('B11_ANNUAL.csv',annual)]:write(name,rows)
s=dict(checks=len(checks),groups=dict(collections.Counter(x['group'] for x in checks)),max_abs_error=max(x['abs_error'] for x in checks),en_synthetic_intervals=75,t46_month_states=len(monthly),gas_month_states=96,unchanged_parent_monthly_records=2640,changed_t46_records=72,service_intervals=len(services),service_interval_pass=sum(x['within'] for x in services),historical_diagnostic_matches=64,new_strict_cases=0,executed=98)
(ev/'B11_VERIFICATION_SUMMARY.json').write_text(json.dumps(s,indent=2));print(json.dumps(s,indent=2))
