#!/usr/bin/env python3
"""B12N validation-only independent H5058 component replay; never imported by production.
Part 2 base tables serve as explicit test stimuli; final tables are comparison-only.
No target-derived coefficients are passed to forward calculation. Python stdlib only.
"""
import argparse, csv, hashlib, json, math, zipfile
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
MONTH_DAYS=(31,28,31,30,31,30,31,31,30,31,30,31)
TOL=.00501

def digest(p): return hashlib.sha256(Path(p).read_bytes()).hexdigest()
def read_json(p): return json.loads(Path(p).read_text(encoding='utf-8-sig'))
def total(a): return math.fsum(a)
def validate_monthly(a):
    if len(a)!=12 or any(not math.isfinite(x) or x<0 for x in a): raise ValueError('invalid monthly state')
    return list(a)
def cooling_fraction(inverse,a,legacy=False):
    """H5058 §5.5.3 Eq5–7. Legacy threshold is included as a negative control.
    Only finite nonnegative historical inputs used here; signed-loss policy not qualified.
    """
    if len(inverse)!=12 or len(a)!=12 or any(not math.isfinite(x) or x<0 for x in inverse) or any(not math.isfinite(x) or x<=0 for x in a): raise ValueError('invalid Eq5 input')
    out=[]
    for i,(x,ac) in enumerate(zip(inverse,a)):
        limit=(ac+1)/ac if legacy else ac/(ac+1)
        lo,hi=sorted(((inverse[(i-1)%12]+x)/2,(inverse[(i+1)%12]+x)/2))
        if hi<=limit: f=1.
        elif lo>=limit: f=0.
        elif x>limit: f=.5*(limit-lo)/(x-lo)
        else: f=.5+.5*(limit-x)/(hi-x)
        if not 0<=f<=1: raise ValueError('inconsistent monthly interpolation')
        out.append(f)
    return out

def source_loads(v,q,coil,omit_dx=False):
    """Eq1–3,9–18 with printed positive-Qc calendar as explicit hypothesis.
    V2 RLT-only; conflicting static row in Part2 Table1 not materialized.
    RLT Table3 tolerance, insulated indoor ducts, no storage; static Table4.
    """
    q,coil=validate_monthly(q),validate_monthly(coil)
    if v not in (1,2,3) or (omit_dx and v!=1): raise ValueError('unsupported topology')
    room=[x if v in (2,3) and y>0 else 0. for x,y in zip(coil,q)]
    static=[max(0.,1.25*y-x) if v in (1,3) and y>0 else 0. for x,y in zip(room,q)]
    rlt=[(1+.10+.06+.05)*x for x in room]
    sf=1. if omit_dx else 1+.13+.10
    sg=[sf*x for x in static]
    uncovered=[max(0.,1.25*y-x-s) for y,x,s in zip(q,room,static)]
    return sg,rlt,uncovered

def machine(v,s,r,usage):
    eer,plv={1:(2.8,1.29),2:(4.6,.95),3:(3.,1.74)}[v]
    u=[x+y for x,y in zip(s,r)]; annual=total(u)
    fr=0. if v==1 else .93 if v==2 else (.63*total(s)+.71*total(r))/annual if annual else 0.
    power=200*(1+1/eer)*{1:0.,2:.033,3:.045}[v]*fr
    return eer,plv,fr,power,[x/(eer*plv) for x in u],u

def pump_design(name,branch,all_cooling,eer,area):
    cap=200*total(branch)/total(all_cooling)*(1+1/eer) if total(all_cooling)>0 else 0.
    pressure=120*(15+.08*area if name=='static' else 20+.01*area)*1.3+85000
    flow=cap/(6*4.19*1000); hyd=pressure*flow/1000
    fe=(1.25+math.sqrt(.2/hyd))*1.2 if hyd>0 else 0.
    return cap,pressure,flow,hyd,fe

def pump_energy(load,capacity,hyd,fe,hours):
    if min(load,capacity,hyd,fe,hours)<0: raise ValueError('negative pump state')
    if load==0: return 0.,0.,0. # inherited digital zero-load convention, not a source admission
    if capacity<=0 or hyd<=0 or fe<=0 or hours<=0: raise ValueError('positive load without operating capacity/time')
    beta=load/(capacity*hours)
    effort=fe*(.85+.15/beta)
    energy=hyd*hours*beta*effort
    return energy,beta,hyd*fe*(.85*load/capacity+.15*hours)

def save(out,name,rows):
    if not rows: raise ValueError(name+' empty')
    with (out/name).open('w',newline='',encoding='utf-8') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)

def main():
    ap=argparse.ArgumentParser();ap.add_argument('parent_evidence',type=Path);ap.add_argument('out',type=Path);ap.add_argument('--root',type=Path,default=ROOT);args=ap.parse_args()
    root=args.root;out=args.out;out.mkdir(parents=True,exist_ok=True)
    h58=root/'validation/AT2025_IMMUTABLE_ORACLE/H5058_2_2025/oracle.json';h50=root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json'; hist=root/'validation/H5058_2_2025/h5058-2-alpha32-production-results.json'
    data=read_json(h58); cert=read_json(h50); historical=read_json(hist)
    with zipfile.ZipFile(args.parent_evidence) as z:
        assert z.testzip() is None
        b12m=json.loads(z.read('B12M_COMPILED.json')); baseline=json.loads(z.read('B12M_SUMMARY.json'))
    fixture=next(x for x in b12m if x['id']=='41' and x['mode']=='baseline' and x['climate']=='Reference')
    usage=fixture['usage']; daily=fixture['hours']; bgf=fixture['area']; bf=.8*bgf
    assert len(usage)==len(daily)==12 and bgf>0 and all(0<u<=d for u,d in zip(usage,MONTH_DAYS))
    checks=0;max_delta=0.
    def eq(a,b):
        nonlocal checks,max_delta
        d=abs(a-b);max_delta=max(max_delta,d);checks+=1
        if d>max(1e-9,1e-12*max(abs(a),abs(b))): raise AssertionError((a,b,d))
    # Synthetic identity tests, invalid and boundary inputs.
    for x in (0.,.1,10.,100.):
        for t in (1.,100.,744.):
            e,b,linear=pump_energy(x,200,1,2,t);eq(e,linear)
    for bad in (([0.]*11,[2.]*12),([-1.]+[0.]*11,[2.]*12),([0.]*12,[0.]*12)):
        try: cooling_fraction(*bad)
        except ValueError: checks+=1
        else: raise AssertionError('malformed Eq5 accepted')
    for a in (1.,2.,3.):
        eq(total(cooling_fraction([.1]*12,[a]*12)),12.)
        eq(total(cooling_fraction([2.5]*12,[a]*12)),0.)
    # Forward stage: only the Part2 base surfaces, equipment inputs and frozen profile.
    forwards=[]
    for v in (1,2,3):
        for cl in ('reference','site'):
            base=next(t for t in data['resultTables'] if t['variant']==v and t['climate']==cl and t['surface']=='base')
            months=list(base['monthly']);q=[base['monthly'][m]['Qc'] for m in months];coil=[base['monthly'][m]['QC_RLT'] for m in months];fan=[base['monthly'][m]['QLF_c'] for m in months]
            for policy in (('printed_table4','dx_omit_losses') if v==1 else ('printed_table3_4',)):
                s,r,uncovered=source_loads(v,q,coil,policy=='dx_omit_losses')
                eer,plv,fr,reject_power,comp,u=machine(v,s,r,usage)
                hours=[d*n if q_i>0 else 0. for d,n,q_i in zip(daily,usage,q)]
                active_hours=[h if a>0 else 0. for h,a in zip(hours,u)]
                reject=[reject_power*total(hours)*a/total(u) if total(u)>0 else 0. for a in u]
                room=[.04*a*d*n/1000 if v==1 else 0. for a,d,n in zip(s,daily,usage)]
                eq(total(reject),reject_power*total(hours));eq(total(comp)*eer*plv,total(u))
                for i in range(12):eq(comp[i]*eer*plv,u[i]);eq(u[i],s[i]+r[i])
                for basis,area in (('BF_reference',bf),('BGF_inherited',bgf)):
                    if v==1 and basis=='BGF_inherited':continue
                    pumps={'static':[0.]*12,'rlt':[0.]*12};receipts=[]
                    for branch,load in (('static',s),('rlt',r)):
                        if v==1 or total(load)==0:continue
                        cap,pressure,flow,hyd,fe=pump_design(branch,load,u,eer,area)
                        eq(flow*6*4.19*1000,cap);eq(hyd,pressure*flow/1000)
                        for i,(l,h) in enumerate(zip(load,hours)):
                            if l>0:
                                e,b,linear=pump_energy(l,cap,hyd,fe,h);eq(e,linear)
                                tmin=l/cap; emin=hyd*fe*tmin; emax=e
                            else:e=b=tmin=emin=emax=0.
                            pumps[branch][i]=e
                            receipts.append(dict(month=months[i],branch=branch,area_basis=basis,area_m2=area,load_kwh=l,design_capacity_kw=cap,pressure_pa=pressure,flow_m3_s=flow,hydraulic_kw=hyd,efficiency_factor=fe,operating_hours=h,beta=b,energy_kwh=e,min_capacity_hours=tmin,min_energy_at_beta1_kwh=emin,max_usage_energy_kwh=emax))
                    final=[sum(x) for x in zip(comp,reject,pumps['static'],pumps['rlt'],room,fan)]
                    forwards.append(dict(v=v,cl=cl,policy=policy,basis=basis,months=months,q=q,coil=coil,s=s,r=r,u=u,uncovered=uncovered,eer=eer,plv=plv,fr=fr,power=reject_power,comp=comp,reject=reject,room=room,fan=fan,pumps=pumps,final=final,hours=hours,active_hours=active_hours,receipts=receipts))
    # Compare only after forward evaluation.
    monthly=[];annual=[];pump_rows=[];ratio_rows=[];bridge=[];timing=[];integrated=[];dx_rounding=[]
    for a in forwards:
        v,cl=a['v'],a['cl']; f=next(t for t in data['resultTables'] if t['variant']==v and t['climate']==cl and t['surface']=='final')
        ident=dict(variant=v,climate=cl,policy=a['policy'],area_basis=a['basis'])
        comps={'QC_KKM_electric':a['comp'],'QC_rejection':a['reject'],'Qkon_pump':a['pumps']['static'],'Qmech_pump':a['pumps']['rlt'],'QU_Vent':a['room'],'QLF_c':a['fan'],'QKEB':a['final']}
        for key,vals in comps.items():
            targets=[f['monthly'][m][key] for m in a['months']]
            for i,(m,calc,target) in enumerate(zip(a['months'],vals,targets)):
                monthly.append(dict(**ident,month=m,component=key,calculated_kwh=calc,published_kwh=target,delta_kwh=calc-target,within_display_rounding=abs(calc-target)<=TOL,upstream='PUBLISHED_BASE_TEST_STIMULUS'))
            annual.append(dict(**ident,component=key,calculated_kwh=total(vals),published_annual_kwh=f['sum'][key],delta_kwh=total(vals)-f['sum'][key],monthly_match_count=sum(abs(x-y)<=TOL for x,y in zip(vals,targets)),max_monthly_abs_kwh=max(abs(x-y) for x,y in zip(vals,targets))))
        for rec in a['receipts']:
            col='Qkon_pump' if rec['branch']=='static' else 'Qmech_pump';target=f['monthly'][rec['month']][col];l=rec['load_kwh'];cap=rec['design_capacity_kw'];k=rec['hydraulic_kw']*rec['efficiency_factor']; req=(target/k-.85*l/cap)/.15 if l>0 else None
            lo,hi=rec['min_energy_at_beta1_kwh'],rec['max_usage_energy_kwh']
            state='NO_LOAD' if l==0 else 'EMPTY_CAPACITY_TIME_ENVELOPE' if rec['min_capacity_hours']>rec['operating_hours'] else 'OUTSIDE_CONDITIONAL_ENVELOPE' if target<lo-.02 or target>hi+.02 else 'INSIDE_CONDITIONAL_ENVELOPE'
            pump_rows.append(dict(variant=v,climate=cl,policy=a['policy'],**rec,published_kwh=target,required_hours_inverse_only=req,feasibility=state))
        if a['basis']!='BF_reference':continue
        if v==1:
            # Exact joint monthly display-rounding interval on the independently
            # published upstream Qc, not a reconstruction used for forward output.
            k=1.25*(1. if a['policy']=='dx_omit_losses' else 1.23)
            for i,m in enumerate(a['months']):
                q=a['q'][i];lo=max(0.,q-.005);hi=q+.005
                cf=k/(a['eer']*a['plv']);fan=k*.04*daily[i]*usage[i]/1000
                for col,coefficient in (('QC_KKM_electric',cf),('QU_Vent',fan),('QKEB',cf+fan)):
                    p=f['monthly'][m][col];lo=max(lo,(p-.005)/coefficient);hi=min(hi,(p+.005)/coefficient)
                dx_rounding.append(dict(**ident,month=m,published_qc_kwh=q,joint_qc_lower_kwh=lo,joint_qc_upper_kwh=hi,compatible=lo<=hi+1e-10))
        timing.append(dict(**ident,building_positive_hours=total(a['hours']),generator_positive_hours=total(a['active_hours']),rejection_power_kw=a['power'],calculated_building_calendar_kwh=total(a['reject']),calculated_generator_calendar_kwh=a['power']*total(a['active_hours']),published_annual_kwh=f['sum']['QC_rejection'],required_hours_inverse_only=f['sum']['QC_rejection']/a['power'] if a['power'] else None,unallocated_corrected_cooling_kwh=total(a['uncovered'])))
        for i,m in enumerate(a['months']):
            target=f['monthly'][m]['QC_KKM_electric']; u=a['u'][i]
            if u>0 and target>TOL:
                # Conservative upstream rounding envelope: ±0.02 kWh of generator heat;
                # enough for Eq1 and Eq14–18 on two base-table inputs, not model uncertainty.
                ratio_rows.append(dict(**ident,month=m,generator_heat_kwh=u,published_compressor_kwh=target,source_eer_times_plv=a['eer']*a['plv'],required_product_low=max(0,u-.02)/(target+.005),required_product_high=(u+.02)/(target-.005)))
        rs=next(x for x in cert['resultSets'] if x['combination']==str(v+39)); table=rs['tables'][cl]; factors={'PEB_total':1.43,'PEB_nonrenewable':.43,'PEB_renewable':1.,'CO2eq':.074}
        lower=max(max(0,(table['rows'][k]['KEB']-.005)*bgf/factor) for k,factor in factors.items());upper=min((table['rows'][k]['KEB']+.005)*bgf/factor for k,factor in factors.items())
        bridge.append(dict(**ident,h5050_combination=v+39,h5050_table=table['tableNumber'],bgf_m2=bgf,published_h5058_keb_kwh=f['sum']['QKEB'],h5050_keb_lower_kwh=lower,h5050_keb_upper_kwh=upper,printed_h5058_inside=lower<=f['sum']['QKEB']<=upper,calculated_keb_kwh=total(a['final']),calculated_inside=lower<=total(a['final'])<=upper))
        if v==1:continue
        actual=next(x for x in b12m if x['id']==str(v+39) and x['climate'].lower()==cl and x['mode']=='baseline')
        integrated.append(dict(**ident,b12m_building_cooling_kwh=total(actual['cooling']),published_building_cooling_kwh=total(a['q']),b12m_rlt_coil_kwh=total(actual['coilC']),published_rlt_coil_kwh=total(a['coil']),b12m_fan_c_kwh=total(actual['fanC']),published_fan_c_kwh=total(a['fan']),b12m_error=actual['exception']))
    # Archived alpha32 gain-state snapshots: separate replay; not mixed with Part2 base stimuli.
    period=[]
    for v in historical['results']:
        if v['Variant'] not in (1,2,3):continue
        for c in v['Climates']:
            z=c['B8110'];dhw=c['H5056']['RecoverableDhwLosses'];g=[x+y for x,y in zip(z['HeatGainsCooling'],dhw)];l=z['HeatTransferCooling'];n=z['NumericalParameterCooling']
            if min(g)<=0 or min(l)<0:continue
            inv=[x/y for x,y in zip(l,g)];printed=cooling_fraction(inv,n);legacy=cooling_fraction(inv,n,True)
            for i,(a,b) in enumerate(zip(printed,legacy)):
                assert 0<=a<=b+1e-12<=1+1e-12;checks+=1
                period.append(dict(variant=v['Variant'],climate=c['Climate'],month=i+1,inverse_gamma=inv[i],a_C=n[i],printed_inverse_threshold=n[i]/(n[i]+1),legacy_threshold=(n[i]+1)/n[i],printed_fraction=a,legacy_fraction=b,printed_operating_hours=a*usage[i]*daily[i],legacy_operating_hours=b*usage[i]*daily[i],source='ARCHIVED_ALPHA32_COMPILED_GAIN_STATE_NOT_FRESH_B12M'))
    common=[]
    for key in sorted({(x['variant'],x['climate'],x['policy']) for x in ratio_rows}):
        rs=[x for x in ratio_rows if (x['variant'],x['climate'],x['policy'])==key]
        lo=max(x['required_product_low'] for x in rs);hi=min(x['required_product_high'] for x in rs);fixed=rs[0]['source_eer_times_plv']
        common.append(dict(variant=key[0],climate=key[1],policy=key[2],active_months=len(rs),necessary_product_lower=lo,necessary_product_upper=hi,intersection_nonempty=lo<=hi,source_product=fixed,source_product_compatible=lo<=fixed<=hi))
    for name,rows in [('B12N_DX_ROUNDING.csv',dx_rounding),('B12N_COMPRESSOR_COMMON_PRODUCT.csv',common),('B12N_MONTHLY.csv',monthly),('B12N_ANNUAL.csv',annual),('B12N_PUMP_FEASIBILITY.csv',pump_rows),('B12N_COMPRESSOR_INTERVALS.csv',ratio_rows),('B12N_H5050_BRIDGE.csv',bridge),('B12N_RUNTIME.csv',timing),('B12N_INTEGRATED_INPUTS.csv',integrated),('B12N_PERIOD.csv',period)]:save(out,name,rows)
    summary={'stage':'B12N','state':'INDEPENDENT_VALIDATION_ONLY_HOLD','fresh_dotnet_compilation':False,'production_changes':False,'fresh_regression':False,'parent_evidence_sha256':digest(args.parent_evidence),'oracle_sha256':{h58.name+':H5058':digest(h58),h50.name+':H5050':digest(h50)},'historical_snapshot_sha256':digest(hist),'forward_configurations':len(forwards),'distinct_part2_vectors':6,'monthly_comparisons':len(monthly),'arithmetic_and_guard_checks':checks,'max_arithmetic_delta':max_delta,'pump_receipts':len(pump_rows),'period_receipts':len(period),'dx_joint_rounding_compatible_months':sum(x['compatible'] for x in dx_rounding if x['policy']=='dx_omit_losses'),'pump_bf_active_receipts':sum(x['load_kwh']>0 and x['area_basis']=='BF_reference' for x in pump_rows),'pump_bf_inside_envelope':sum(x['feasibility']=='INSIDE_CONDITIONAL_ENVELOPE' and x['area_basis']=='BF_reference' for x in pump_rows),'pump_bf_empty_envelope':sum(x['feasibility']=='EMPTY_CAPACITY_TIME_ENVELOPE' and x['area_basis']=='BF_reference' for x in pump_rows),'h5056_82_matches':'inherited B12M status; not rerun','strict_h5058_admission':0,'strict_h5050_admission':0,'full_h5050_new_matches':0,'parent_summary':baseline}
    (out/'B12N_SUMMARY.json').write_text(json.dumps(summary,indent=2,ensure_ascii=False)+'\n')
    print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
