#!/usr/bin/env python3
"""Independent arithmetic audit of diagnostic H5056 receipts. No published target is an operator input."""
import csv,json,math,pathlib,sys,hashlib
root,ev,parent=map(pathlib.Path,sys.argv[1:4]); checks=0; errors=[]
def check(label,ok):
    global checks
    checks+=1
    if not ok: errors.append(label)
def near(label,a,b):check(label,math.isfinite(a) and math.isfinite(b) and abs(a-b)<=1e-8*max(1,abs(a),abs(b)))
def load(p):return json.loads(p.read_text())
def rows(p):return list(csv.DictReader(p.open()))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
modes=['default','calendar','calendar-fw-pre2025','calendar-fw-both-pipes','calendar-fw-full-fraction','calendar-fw-both-pipes-full-fraction']
base=None; comparisons=[]; nwg=[]; audit_totals={}
for mode in modes:
    d=ev/f'replay-{mode}'; report=load(d/'H5056_2_FINAL_RECERTIFICATION_113.json'); cells=rows(d/'H5056_2_MONTHLY_1356.csv'); traces=load(d/'service-balance-trace.json')
    check(mode+' 113 vectors',len(report['cases'])==113); check(mode+' coverage',len(cells)==1356 and len({(x['id'],x['month']) for x in cells})==1356)
    check(mode+' 98 executions',sum(bool(x['actual_heb_kwh']) for x in cells)==98*12)
    check(mode+' no strict pass',report['sourceExactPassCount']==0 and (ev/f'replay-{mode}.exit').read_text().strip()=='2')
    byid={r['id']:r for r in report['cases']}; check(mode+' trace coverage',len(traces)==65)
    if base is None:base={(x['id'],x['month']):x for x in cells}
    for x in cells:
        k=(x['id'],x['month']); expected=float(x['expected_heb_kwh']); old=base[k]; near('oracle invariant',expected,float(old['expected_heb_kwh']));check('execution mask invariant',bool(x['actual_heb_kwh'])==bool(old['actual_heb_kwh']))
        if x['actual_heb_kwh']:
            a=float(x['actual_heb_kwh']); near('reported residual',a-expected,float(x['delta_kwh']));
            comparisons.append(dict(mode=mode,id=x['id'],month=x['month'],expected=expected,actual=a,absolute_residual=abs(a-expected),baseline=float(old['actual_heb_kwh']),within_rounding=abs(a-expected)<=.0050001))
            if x['table'] in ['43','44']:nwg.append(comparisons[-1])
            else:near('non NWG controls unchanged',a,float(old['actual_heb_kwh']))
    for t in traces:
        pre=t['data']['preBalance']; months=t['data']['months']; area=t['data']['area']; check('trace months',len(months)==12)
        for i,m in enumerate(months):
            b=m['balance'];g=m['generation'];h=b['heatingFraction']; gains=b['baseGains']*h+m['recoverableHeating']+b['finalDhwRecovery']+m['recoverableSolar']+m['recoverableAir']; loss=b['signedHeatTransfer']*h
            hl=m['heatingEmission']+m['heatingDistribution']+m['heatingStorage'];twl=m['dhwEmission']+m['dhwDistribution']+m['dhwStorage']
            near('pre vs final DHW recovery',b['preBalanceDhwRecovery'],b['finalDhwRecovery']);near('prebalance receipt',b['preBalanceDhwRecovery'],list(pre['recoverableDhwLossesKilowattHours'].values())[i]);near('Eq14',m['heb'],m['heatingComponent']+m['dhwComponent']+m['auxHeating']+m['auxDhw']);near('Eq15',m['heatingComponent'],max(0,loss+hl+m['heatingGeneration']+m['airLoss']-m['solarHeating']-m['environmentHeating']-b['utilization']*gains));near('Eq16',m['dhwComponent'],max(0,b['usefulDhw']+twl+m['dhwGeneration']-m['solarDhw']-m['environmentDhw']-.5*(m['dhwDistributionAux']+m['dhwExchangerAux'])));near('Eq74',b['requiredHeating'],max(0,max(0,loss)+hl+m['airLoss']-m['solarHeating']-b['directAirHeatingSupply']-b['utilization']*gains));near('Eq38',b['requiredDhw'],max(0,b['usefulDhw']+twl-m['solarDhw']-.5*(b['dhwDistributionAuxiliaryBeforeGeneration']+b['dhwExchangerAuxiliaryBeforeGeneration'])))
            if g and g['branch'].startswith('Combined'):
                near('combined generation loss allocation',g['combinedGenerationLossBeforeAllocationKilowattHours'],g['heatingGenerationLossKilowattHours']+g['dhwGenerationLossKilowattHours']);near('combined inlet',g['requiredCombinedKilowattHours'],g['requiredHeatingKilowattHours']+g['requiredDhwKilowattHours'])
                if g['requiredCombinedKilowattHours']>0:near('combined shares',g['heatingShare']+g['dhwShare'],1)
            if t['data']['preset']=='NwgDistrictHeating60_35':
                near('NWG Eq21 conditioned only',b['finalDhwRecovery'],m['dhwEmission']+m['conditionedDhwDistribution']+m['dhwBranch']+m['conditionedDhwStorage'])
                if 'full-fraction' in mode:near('full positive-month hypothesis',h,1 if b['heatingDays']>0 else 0)
    audit_totals[mode]={'vectors':113,'executed':98,'monthly_cells':1176,'source_admitted':0,'strict_monthly_cells_matching':sum(c['within_rounding'] for c in comparisons if c['mode']==mode)}
# Independently recheck frozen H5057/H5058 computed reference controls and current replay equality.
a5=load(parent/'frozen_parent/e5d5a5.json'); a5count=0
for r in a5:
    for k,vs in r['selected'].items():
        for a,b in zip(vs,r['target'][k]):check('frozen H5057 cell',abs(a-b)<=.0050001);a5count+=1
check('H5057 count',a5count==672)
b2=load(ev/'air/e5d5b2.json');b2count=0
for r in b2:
    if r['selected']:
        for k,vs in r['values'].items():
            for a,b in zip(vs,r['target'][k]):check('frozen H5058 cell',abs(a-b)<=.0050001);b2count+=1
check('H5058 count',b2count==672)
for f in ['e5d5b.json','e5d5b2.json']:
    check('fresh B2 byte identity '+f,sha(ev/'air'/f)==sha(parent/f)==sha(ev/'fresh-b2'/f))
for mode in ['default','mode1']:
    for f in ['h5057-2-alpha32-production-results.json','h5058-2-alpha32-production-results.json']:
        check('default candidate byte identity '+mode+f,sha(ev/'fresh-b2'/mode/f)==sha(parent/mode/f))
air=load(ev/'air/e5d5b3-air.json');check('air cases',len(air)==24);negative=0
for r in air:
    matched=next(x for x in b2 if x['selected'] and x['variant']==r['variant'] and x['climate']==r['climate'])
    for i,m in enumerate(r['receipts']):
        q=m['SiteUsefulHeatingKWh'];c=m['SyntheticCorrectionKWh'];loss=m['TotalLossKWh'];direct=m['DirectPreparedKWh'];indirect=m['IndirectPreparedKWh']
        near('Eq178 site receipt',q,matched['siteHeating'][i]);near('characteristic receipt',m['CharacteristicHeatingKWh'],matched['characteristicHeating'][i]);near('explicit synthetic sensitivity',c,r['correctionFraction']*q);near('Eq179',loss,.05*q+c);near('Eq187',direct,r['share']*(q+loss+c));near('Eq188',indirect,q+loss-c-direct);near('Eq189',m['CombinedPreparedKWh'],1.05*q);check('air nonposting',not m['Admitted']);check('negative indicator',m['NegativeIndirect']==(indirect< -1e-9));negative+=m['NegativeIndirect']
for name,data in [('monthly_comparison.csv',comparisons),('nwg_comparison.csv',nwg)]:
    with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(data[0]));w.writeheader();w.writerows(data)
summary=dict(checks=checks,errors=errors,modes=audit_totals,nwg_real_max_residual={x:max(r['absolute_residual'] for r in nwg if r['mode']==x and '-F2-' not in r['id']) for x in modes},air_month_receipts=288,air_negative_indirect=negative,frozen_H5057_cells=a5count,frozen_H5058_cells=b2count,production_admission='HOLD')
(ev/'independent_audit.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2));sys.exit(bool(errors))
