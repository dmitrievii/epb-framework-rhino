#!/usr/bin/env python3
"""Independent frozen-input replay. Oracle values are compared only after forward evaluation."""
import argparse, csv, json, math, collections, hashlib
from pathlib import Path
p=argparse.ArgumentParser(description=__doc__);p.add_argument('evidence',type=Path);p.add_argument('parent_evidence',type=Path);p.add_argument('--root',type=Path,default=Path(__file__).resolve().parents[1]);a=p.parse_args();E=a.evidence;P=a.parent_evidence;root=a.root
A='H5056_2_FINAL_RECERTIFICATION_113.csv';M='H5056_2_MONTHLY_1356.csv';T='service-balance-trace.json';checks=collections.Counter();maxerr=0.
def check(x,k):
    if not x: raise AssertionError(k)
    checks[k]+=1
def close(x,y,k):
    global maxerr
    check(math.isclose(x,y,rel_tol=1e-12,abs_tol=1e-8),(k,x,y) if not math.isclose(x,y,rel_tol=1e-12,abs_tol=1e-8) else k)
    maxerr=max(maxerr,abs(x-y))
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def rows(p):
    with p.open(encoding='utf-8-sig',newline='') as f:return list(csv.DictReader(f))
def write(name,r):
    with (E/name).open('w',newline='',encoding='utf-8') as f:w=csv.DictWriter(f,fieldnames=list(r[0]));w.writeheader();w.writerows(r)
def traces(mode,base=E):return {x['id']:x['data'] for x in read(base/mode/T)}
def qheat(loss,gain,a):
    if loss<=0:return 0.
    gamma=gain/loss
    if gamma>2:return 0.
    eta=a/(a+1) if gamma==1 else 1. if gamma<=0 else (1-gamma**a)/(1-gamma**(a+1))
    return max(0.,loss-eta*gain)
reg=[]
for mode in ['default','selected']:
    for file,n in [(A,113),(M,1356)]:
        x=E/mode/file;y=P/mode/file;check(x.read_bytes()==y.read_bytes(),'regression_byte_identity');check(len(rows(x))==n,'record_count');reg.append(dict(mode=mode,file=file,records=n,sha256=hashlib.sha256(x.read_bytes()).hexdigest(),identical=True))
    rr=rows(E/mode/A);check(sum(bool(x['actual_annual_specific']) for x in rr)==98,'executable');check(sum(x['monthly_pass']=='True' for x in rr)==(64 if mode=='selected' else 0),'baseline_pass_count');check(not any(x['classification']=='SOURCE_EXACT_PASS' for x in rr),'no_strict_admission')
write('B12C_REGRESSION.csv',reg)
rs=next(x for x in read(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json')['resultSets'] if x['combination']=='35-without-storage')
factors={'PEB_total':1.43,'PEB_nonrenewable':.43,'PEB_renewable':1.,'CO2eq':.074}
cols={'heatingComponent':'HEB_RH','dhwComponent':'HEB_TW','auxHeating':'HEB_RH_HE','auxDhw':'HEB_TW_HE'}
area=192.;bf=area*.8;lc=576/432;vol=1.5*bf;standby=.29+.019*vol**.8;connection=.48+.06
p_fan=area*.8*2.6*.28*1500/3600000
p_mains=(23+37*(1-math.exp(-bf/1550))-20)*.20*((7+.013*bf)*1.5+(.05*bf)*1.25)
p_branch=.2*bf*2.42
oracle={(r['id'],int(r['month'])):float(r['expected_heb_kwh']) for r in rows(E/'ir-full'/M)}
annual=[];monthly=[];services=[];periods=[];t8=[]
for climate,suffix in [('reference','F1-REAL_REFERENCE'),('site','F3-REAL_SITE')]:
    id='T54-'+suffix;full=traces('ir-full')[id]['months'];prior=traces('fan-24',P)[id]['months'];pre=traces('hwb-fan-branch')[id]['months']
    inputs=[]
    for i,(m,o,z) in enumerate(zip(full,prior,pre),1):
        b=m['balance'];d=m['period']['calendarDays'];h=24*d;use=area*.021*d;emit=.083*bf*h/1000;branch=p_branch*h/1000;main=p_mains*h/1000;store=(standby/(24*45)+connection/1000)*45*h
        for key,v in [('dhwEmission',emit),('dhwBranch',branch),('dhwStorage',store)]:close(m[key],v,key);close(o[key],v,key+'_prior')
        close(b['usefulDhw'],use,'useful_dhw');close(o['conditionedDhwDistribution'],main,'prior_mains');close(m['conditionedDhwDistribution'],0,'branch_only_mains');close(m['dhwDistribution'],branch,'branch_only_distribution')
        recovery=emit+branch+store;close(b['preBalanceDhwRecovery'],recovery,'pre_recovery');close(b['finalDhwRecovery'],recovery,'final_recovery');close(o['balance']['preBalanceDhwRecovery'],recovery+main,'prior_recovery')
        tw=use+recovery;close(b['requiredDhw'],tw,'required_dhw');close(m['dhwGeneration'],.005*tw,'eq54');close(o['dhwComponent'],1.005*(tw+main),'prior_dhw_total');close(m['dhwComponent'],1.005*tw,'dhw_total')
        loss=b['signedHeatTransfer'];gain=b['baseGains'];a=b['numericalParameter'];q=qheat(loss,gain+recovery,a);q0=qheat(loss,gain,a);days=d if q0>1e-12 else 0
        close(q,m['period']['usefulHeatingDemandForMonthStateKilowattHours'],'h5050_month_state');close(q,b['requiredHeating'],'full_month_qh');close(m['auxHeating'],p_fan*24*days,'h5057_fan');close(m['auxDhw'],0,'no_dhw_aux');close(z['auxHeating'],m['auxHeating'],'fan_independent_of_ir');close(z['dhwComponent'],m['dhwComponent'],'dhw_independent_of_ir')
        periods.append(dict(climate=climate,month=i,calendar_days=d,hwb_days=days,recovery_days=m['period']['heatingDays'],prior_fraction=z['period']['heatingFraction'],full_fraction=m['period']['heatingFraction'],q_hwb=q0,q_with_recovery=q))
        inputs.append((i,m,q,tw,days,main,recovery))
    qannual=sum(r[2] for r in inputs);specific=qannual/area;threshold=10*(1+3/lc);check(specific<=threshold,'conditional_table38_first_band');ir=.93
    totals=collections.Counter()
    for i,m,q,tw,days,main,recovery in inputs:
        h=(ir+.005)*q;dhw=1.005*tw;fan=p_fan*24*days;heb=h+dhw+fan
        close(m['heatingGeneration'],(ir-1+.005)*q,'eq96');close(m['heatingComponent'],h,'heating_carrier');close(m['heb'],heb,'eq14_15_16');ref=oracle[id,i];check(abs(heb-ref)<=.00501,'h5056_monthly_reference')
        monthly.append(dict(id=id,month=i,required_heating=q,heating_electricity=h,dhw_electricity=dhw,heating_aux=fan,dhw_aux=0,independent_heb=heb,compiled_heb=m['heb'],reference=ref,delta=heb-ref,prior_mains=main,branch_only_recovery=recovery))
        totals.update({'heatingComponent':h,'dhwComponent':dhw,'auxHeating':fan,'auxDhw':0})
    s=rs['tables'][climate];bounds={}
    for k,col in cols.items():
        lo=max([0]+[(s['rows'][r][col]-.005)*area/f for r,f in factors.items()]);hi=min((s['rows'][r][col]+.005)*area/f for r,f in factors.items());v=totals[k];check(lo<=v<=hi,'h5050_service_interval');bounds[k]=(lo,hi)
        for r,f in factors.items():check(abs(v*f/area-s['rows'][r][col])<=.005000001,'h5050_indicator_reference')
        services.append(dict(climate=climate,component=k,actual_kwh=v,lower_kwh=lo,upper_kwh=hi,interval_pass=True))
    row=next(r for r in rows(E/'ir-full'/A) if r['id']==id);annual_value=sum(totals.values())/area;close(annual_value,float(row['actual_annual_specific']),'compiled_annual');check(abs(annual_value-float(row['official_annual_specific']))<=.00501 and row['monthly_pass']=='True' and row['classification']=='SOURCE_GAP','annual_match_nonadmitted');annual.append(dict(id=id,annual_required_heating=qannual,specific_required=specific,table38_threshold=threshold,factor=ir,annual_heb=annual_value,reference=float(row['official_annual_specific']),max_month_error=max(abs(r['delta']) for r in monthly if r['id']==id),strict=False))
# T8: independent monthly building/generation replay, using compiled DHW thermal inputs (not an independent DHW materialization).
rr=rows(E/'t8-full/B12B_T8_DIAGNOSTIC_1.csv')[0];id=rr['id'];old=traces('t8-diagnostic',P)[id]['months'];new=traces('t8-full')[id]['months'];refs=rows(E/'t8-full/B12B_T8_DIAGNOSTIC_MONTHLY_12.csv')
for i,(m,o,r) in enumerate(zip(new,old,refs),1):
    b=m['balance'];q=qheat(b['signedHeatTransfer'],b['baseGains']+b['preBalanceDhwRecovery'],b['numericalParameter']);gen=.65*1.25*q;tw=b['usefulDhw']+m['dhwEmission']+m['dhwDistribution']+m['dhwStorage'];dhw=1.005*tw;heb=q+gen+dhw
    close(q,b['requiredHeating'],'t8_required_heat');close(gen,m['heatingGeneration'],'t8_eq94');close(dhw,m['dhwComponent'],'t8_eq54');close(dhw,o['dhwComponent'],'t8_dhw_unchanged');close(heb,m['heb'],'t8_heb');check(abs(heb-float(r['expected_heb_kwh']))<=.00501,'t8_monthly_reference');t8.append(dict(month=i,original_fraction=o['period']['heatingFraction'],candidate_fraction=m['period']['heatingFraction'],required_heat=q,room_heater_loss=gen,dhw=dhw,independent_heb=heb,compiled_heb=m['heb'],reference=float(r['expected_heb_kwh']),delta=heb-float(r['expected_heb_kwh'])))
check(rr['classification']=='SOURCE_GAP' and rr['monthly_pass']=='True','t8_nonadmission');check(old[7]['period']['heatingFraction']==0 and new[7]['period']['heatingFraction']==1,'t8_august_scope');close(sum(r['independent_heb'] for r in t8)/area,float(rr['actual_annual_specific']),'t8_annual');check(abs(float(rr['annual_delta']))<=.00501,'t8_annual_reference')
for name,r in [('MONTHLY',monthly),('ANNUAL',annual),('SERVICES',services),('PERIOD',periods),('T8',t8)]:write('B12C_'+name+'.csv',r)
check((E/'Phase54.exit').read_text().strip()=='0','phase54');check(all((E/(m+'.exit')).read_text().strip()=='2' for m in ['default','selected','ir-full','t8-full','hwb-fan-branch']),'expected_hold_exit')
s=dict(checks=dict(checks),total_checks=sum(checks.values()),max_arithmetic_deviation=maxerr,regression_records=sum(r['records'] for r in reg),t54_monthly_matches=24,t54_annual_matches=2,h5050_service_intervals=8,h5050_rounded_indicators=32,t8_monthly_matches=12,t8_annual_matches=1,strict_admission=False)
(E/'B12C_SUMMARY.json').write_text(json.dumps(s,indent=2)+'\n');print(json.dumps(s,indent=2))
