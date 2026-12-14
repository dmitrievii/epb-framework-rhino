#!/usr/bin/env python3
"""Independent Eq.(60)-(63) + H5050 monthly balance replay; target HEB never enters equations.
Usage: audit <fresh evidence directory> <B10 evidence directory>.
The base-gain-only branch tests the H5050 §7.2 month-state provenance; it is NOT posted.
"""
import csv, json, math, sys, collections
from pathlib import Path
out,parent=map(Path,sys.argv[1:3]); annual='H5056_2_FINAL_RECERTIFICATION_113.csv'; month='H5056_2_MONTHLY_1356.csv'
MODES=('default','selected','printed')
def read(p,keys):
    with p.open(newline='') as f: return {tuple(r[k] for k in keys):r for r in csv.DictReader(f)}
def matched(r):return bool(r['monthly_max_delta_kwh']) and abs(float(r['annual_delta']))<=.005 and float(r['monthly_max_delta_kwh'])<=.005
ar={m:read(out/m/annual,['id']) for m in MODES}; mr={m:read(out/m/month,['id','month']) for m in MODES}
for mode in MODES:
    assert len(ar[mode])==113 and len(mr[mode])==1356 and (out/(mode+'.exit')).read_text().strip()=='2'
    assert ar[mode].keys()==ar['default'].keys() and mr[mode].keys()==mr['default'].keys()
    assert all(r['expected_heb_kwh']==mr['default'][k]['expected_heb_kwh'] for k,r in mr[mode].items())
    assert all(r['classification']!='SOURCE_EXACT_PASS' for r in ar[mode].values())
for mode in ('default','selected'):
    old=read(parent/('final_'+mode)/month,['id','month']); assert old.keys()==mr[mode].keys()
    assert all(r['actual_heb_kwh']==old[k]['actual_heb_kwh'] for k,r in mr[mode].items()),mode
assert sum(matched(r) for r in ar['selected'].values())==64 and sum(matched(r) for r in ar['default'].values())==0
stats=collections.defaultdict(collections.Counter); rows=[]; checks=0; max_diffs=collections.defaultdict(float)
def near(label,x,y,tol=2e-8):
    global checks
    d=abs(x-y);max_diffs[label]=max(max_diffs[label],d);assert d<=tol*max(1,abs(x),abs(y)),(label,x,y,d);checks+=1

def eta(g,a):
    if g==1:return a/(a+1)
    if g==0:return 1.
    return math.expm1(a*math.log(g))/math.expm1((a+1)*math.log(g))
def monthly_need(loss,gain,a):
    # H5050-1 Eqs.20–27 / 50–57, observed nonzero loss denominators.
    g=gain/loss
    if (g<=0 and gain>0) or g>2:return 0.
    if g<=0:return loss-gain
    return loss-eta(g,a)*gain

def period_replay(months):
    raw=[(p['baseHeatGainsHeatingKilowattHours']+p['recoverableDhwLossesKilowattHours'])/p['heatTransferHeatingKilowattHours'] for p in months]
    # Independent use of immutable original ratios; cyclic first strictly positive successor.
    resolved=[v if v>=0 else next(raw[(i+j)%12] for j in range(1,13) if raw[(i+j)%12]>0) for i,v in enumerate(raw)]
    for i,p in enumerate(months):
        a=1+p['timeConstantHeatingHours']/15
        g=resolved[i]; lo,hi=sorted(((resolved[i-1]+g)/2,(g+resolved[(i+1)%12])/2)); lim=1+1/a
        if hi<lim:f,branch=1.,'FULL_MONTH_EQ60_CONDITION_C'
        elif lo>lim:f,branch=0.,'OUTSIDE_HEATING_PERIOD_EQ60_CONDITION_D'
        elif g>lim:f,branch=(lim-lo)/(2*(g-lo)),'EQ62'
        else:f,branch=(1+(lim-g)/(hi-g))/2,'EQ63'
        yield a,raw[i],g,lo,hi,lim,f,branch

def process(mode,case_id,months):
    assert len(months)==12
    st=stats[mode]; st['vectors_with_period_receipts']+=1
    for p,(a,raw,g,lo,hi,lim,f,branch) in zip(months,period_replay(months)):
        i=p['monthNumber'];d=p['calendarDays']; q=p['usefulHeatingDemandForMonthStateKilowattHours']; loss=p['heatTransferHeatingKilowattHours']; base=p['baseHeatGainsHeatingKilowattHours']; tw=p['recoverableDhwLossesKilowattHours']; given=p['heatingFraction']; days=p['heatingDays'];
        for k,x,y in [('a',a,p['numericalParameterHeating']),('raw_gamma',raw,p['rawGammaH']),('resolved_gamma',g,p['resolvedGammaH']),('low_gamma',lo,p['gamma1']),('high_gamma',hi,p['gamma2']),('gamma_limit',lim,p['gammaLimit'])]:near(k,x,y)
        near('heating_days_from_supplied_state',days,d if q>1e-12 else 0)
        full_override='hypothesis' in p['heatingFractionBranch'].lower() or 'diagnostic' in p['heatingFractionBranch'].lower()
        if full_override:
            assert mode=='selected';near('historical_override',given,1 if days>0 else 0)
        else:
            near('printed_fraction',f,given);assert branch==p['heatingFractionBranch']
        without=monthly_need(loss,base,a); with_dhw=monthly_need(loss,base+tw,a)
        # H5050 kernel has inherited nonnegative clipping; distinguish negative signed outcomes.
        expected_q=max(0.,with_dhw)
        q_error=q-expected_q
        st['monthly_receipts']+=1;st['negative_gamma']+=raw<0;st['partial_printed_fraction']+=0<f<1
        st['full_override_changed_fraction']+=full_override and abs(given-f)>1e-12
        st['positive_day_zero_printed_fraction']+=days>0 and f<=1e-12
        st['zero_day_positive_printed_fraction']+=days==0 and f>1e-12
        st['signed_negative_loss_positive_printed_fraction']+=loss<0 and f>1e-12
        st['different_no_dhw_month_state']+=(without>1e-12)!=(q>1e-12)
        st['different_with_dhw_month_state']+=(with_dhw>1e-12)!=(q>1e-12)
        st['provided_need_matches_replayed_with_dhw']+=abs(q_error)<=2e-8*max(1,abs(q),abs(expected_q))
        st['source_branch_'+branch]+=1
        rows.append(dict(mode=mode,id=case_id,month=i,calendar_days=d,q_loss=loss,q_gain_base=base,q_dhw_recovery=tw,a=a,gamma_raw=raw,gamma_resolved=g,gamma_low=lo,gamma_high=hi,gamma_limit=lim,printed_branch=branch,printed_fH=f,executed_fH=given,executed_dHeiz=days,source_month_need=q,hwb_no_dhw=without,hwb_with_dhw=with_dhw,source_need_minus_with_dhw=q_error,full_override=full_override,monthly_heb_delta=mr[mode][case_id,str(i)]['delta_kwh']))

CONVENTIONAL={5,6,7,9,10,11,21,22,26,27,28,29,31,33,34,35,37,39,40,41,43,44}
MONTH_NAMES=('january','february','march','april','may','june','july','august','september','october','november','december')
def energy_balance(mode,b,heating_component,emission,distribution,storage,generation,recoverable_heating,recoverable_solar,air_loss,recoverable_air,solar,environment):
    # Separate direct printed Eq.15 and the inherited nonnegative Eq.19/74 input edge policy.
    # The latter is reported as an implementation replay, not admitted as a printed equation.
    f=b['heatingFraction'];signed_loss=b['signedHeatTransfer']*f;signed_gain=b['baseGains']*f
    recovery=recoverable_heating+b['finalDhwRecovery']+recoverable_solar+recoverable_air
    qloss=max(0.,signed_loss);qgain=max(0.,signed_gain);system=emission+distribution+storage
    a=b['numericalParameter'];qg=qgain+recovery
    if qloss>0: expected_eta=eta(qg/qloss,a)
    else: expected_eta=0. if qg>0 else 1.
    near('eq19_utilization_with_inherited_edge_policy',expected_eta,b['utilization'])
    q15=max(0.,signed_loss+system+generation+air_loss-solar-environment-b['utilization']*(signed_gain+recovery))
    near('eq15_signed_balance',q15,heating_component)
    q74=max(0.,qloss+system+air_loss-solar-b['directAirHeatingSupply']-b['utilization']*qg)
    near('eq74_with_inherited_edge_policy',q74,b['requiredHeating'])
    stats[mode]['conventional_energy_balance_months']+=1
    stats[mode]['conventional_edge_clipped_loss_or_gain']+=signed_loss<0 or signed_gain<0
    stats[mode]['conventional_zero_eq19_denominator']+=qloss==0

for mode in MODES:
    for r in json.loads((out/mode/'service-balance-trace.json').read_text()):
        ms=r['data']['months'];process(mode,r['id'],[m['period'] for m in ms]);
        for m in ms:
            near('period_to_balance_fraction',m['period']['heatingFraction'],m['balance']['heatingFraction'])
            near('period_to_balance_days',m['period']['heatingDays'],m['balance']['heatingDays'])
            near('pre_final_dhw_recovery',m['balance']['preBalanceDhwRecovery'],m['balance']['finalDhwRecovery'])
            if r['table'] in CONVENTIONAL:
                energy_balance(mode,m['balance'],m['heatingComponent'],m['heatingEmission'],m['heatingDistribution'],m['heatingStorage'],m['heatingGeneration'],m['recoverableHeating'],m['recoverableSolar'],m['airLoss'],m['recoverableAir'],m['solarHeating'],m['environmentHeating'])
    for r in json.loads((out/mode/'maximum-reference-trace.json').read_text()):
        if 'b9' in r['data']:
            z=r['data']['b9']['heating']['zones'][0];process(mode,r['id'],z['heatingPeriod']['months'])
            for m,p in zip(z['finalBalance']['serviceBalanceMonths'],z['heatingPeriod']['months']):
                near('period_to_balance_fraction',p['heatingFraction'],m['heatingFraction']);near('period_to_balance_days',p['heatingDays'],m['heatingDays'])
                near('pre_final_dhw_recovery',m['preBalanceDhwRecovery'],m['finalDhwRecovery'])
                k=MONTH_NAMES[m['month']-1];l=z['ledger'];fb=z['finalBalance']
                energy_balance(mode,m,fb['heatingComponentKilowattHours'][k],l['heatingEmissionLosses'][k],l['heatingDistributionLosses'][k],l['heatingStorageLosses'][k],l['heatingGenerationLosses'][k],fb['recoverableHeatingLossesKilowattHours'][k],fb['recoverableSolarPipeLossesKilowattHours'][k],l['airHeatingLosses'][k],l['airHeatingRecoverableLosses'][k],l['solarThermalYieldHeating'][k],l['heatPumpEnvironmentalYieldHeating'][k])
    st=stats[mode];st['strict_reference_matches']=sum(matched(r) for r in ar[mode].values());st['executed']=sum(bool(r['actual_annual_specific']) for r in ar[mode].values());st['monthly_rounding_passes']=sum(bool(r['actual_heb_kwh']) and abs(float(r['delta_kwh']))<=.005 for r in mr[mode].values());st['allowable_gate_receipts']=sum(2 for line in (out/(mode+'.log')).read_text().splitlines() if line.startswith('B10_GATE_PASS '))
assert stats['printed']['full_override_changed_fraction']==0
assert stats['printed']['strict_reference_matches']==3
# Numerical effects and precise per-vector disposition. Preserve all B10 normative dependencies.
case_rows=[]
for k,a in ar['selected'].items():
    p=ar['printed'][k];d=ar['default'][k];
    changed=sum(mr['selected'][k[0],str(i)]['actual_heb_kwh']!=mr['printed'][k[0],str(i)]['actual_heb_kwh'] for i in range(1,13))
    case_rows.append(dict(id=k[0],table=a['table'],family=a['family'],semantic_case=a['semantic_case'],expected_annual=a['official_annual_specific'],default_annual=d['actual_annual_specific'],historical_annual=a['actual_annual_specific'],printed_fraction_annual=p['actual_annual_specific'],historical_match=matched(a),printed_fraction_match=matched(p),changed_months=changed,printed_monthly_max_delta=p['monthly_max_delta_kwh'],source_open_findings=a['source_open_findings'],runtime_open_findings=a['runtime_open_findings'],strict_source_admission='HOLD'))
for filename,records in [('B10A_PERIOD_MONTHLY_AUDIT.csv',rows),('B10A_CASE_COMPARISON_113.csv',case_rows)]:
    with (out/filename).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=records[0].keys());w.writeheader();w.writerows(records)
summary={'stage':'B10A','statutory_admission':'HOLD','census_total':113,'monthly_oracle_cells_per_mode':1356,'parent_default_monthly_cells_unchanged':1356,'parent_selected_monthly_cells_unchanged':1356,'strict_source_exact':0,'independent_arithmetic_checks':checks,'maximum_absolute_differences_by_check':dict(max_diffs),'modes':{k:dict(v) for k,v in stats.items()},'printed_matching_ids':[r['id'] for r in case_rows if r['printed_fraction_match']],'changed_vectors_selected_vs_printed':sum(r['changed_months']>0 for r in case_rows),'changed_monthly_cells_selected_vs_printed':sum(r['changed_months'] for r in case_rows),'limitations':'Independent replay of fixed upstream period receipts, not geometry/climate reconstruction. Default maximum-reference period traces are not exposed by existing harness; 65 real traces, 22 guarded max traces in selected/printed. Other diagnostic equipment assumptions retained for paired ablation. No source-exact case promotion.'}
(out/'B10A_VERIFICATION_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
