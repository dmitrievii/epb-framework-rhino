#!/usr/bin/env python3
"""B7D historical profile verification and cross-scenario diagnostic audit.
No reference value is used as a model input. Area-swapping is a fixed-input
negative control, never a production execution route. No reference admission.
"""
import argparse,csv,hashlib,json,math,subprocess,re
from pathlib import Path
import AUDIT_WP23_R7H6_E5D5B7C as c
MODES=('default','b7d-runtime','b7d-pre2025-runtime','b7d-pre2025-full-runtime','b7d-cross-pre2025-full-runtime')
PRESETS={'EfhDistrictHeating70_55','MfhDistrictHeating','NwgDistrictHeating60_35'}
TOL=.0050001

def write(path,rows):
    with path.open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()

def main():
    p=argparse.ArgumentParser();p.add_argument('evidence',type=Path);p.add_argument('sources',type=Path);p.add_argument('baseline_monthly',type=Path);a=p.parse_args();ev=a.evidence
    # Verify the uploaded January 2019 profile directly, not the previously assumed 18.
    pdf=a.sources/'OENORM_B_8110-5_2019_01_15_de.pdf'
    page=subprocess.check_output(['pdftotext','-f','11','-l','11','-layout',str(pdf),'-'],text=True)
    normalized=' '.join(page.split()); assert re.search(r'Nutzungseinheiten\s+–\s+2,6875\s+–\s+0,41\s+0,59\s+21',normalized)
    assert '2019 03 15' in normalized
    hist=[]
    for ed,d,target in [(2019,30,487.42),(2019,31,503.66),(2024,30,487.42),(2024,31,503.66),(2025,30,504.96),(2025,31,521.79)]:
        for rate in (21,18):
            v=c.summer(d,rate); e=v['exchanger']; hyp=v['heb']+.49*(.64-1)*e
            status=('verified_2019_January_profile_not_contemporaneous_November' if ed==2019 else '2024_profile_not_available_21_transfer_sensitivity' if ed==2024 else 'verified_2025_profile') if rate==21 else 'unverified_18_negative_control'
            hist.append(dict(edition=ed,days=d,rate=rate,profileStatus=status,**v,target=target,residual=v['heb']-target,swappedAreaHeb=hyp,swappedAreaResidual=hyp-target,sourceAdmission=False))
    write(ev/'historical_profile_replay.csv',hist)
    assert (ev/'default/H5056_2_MONTHLY_1356.csv').read_bytes()==a.baseline_monthly.read_bytes()
    results=[]; totals=[]; checks=0; maxerr=0.; ref_count={}; base={}; mode_traces={}
    def equal(x,y,label):
        nonlocal checks,maxerr
        delta=abs(x-y);maxerr=max(maxerr,delta)
        if not math.isfinite(delta) or delta>1e-7: raise AssertionError((label,x,y,delta))
        checks+=1
    for mode in MODES:
        path=ev/mode
        assert (ev/(mode+'.exit')).read_text().strip()=='2'
        oracle=list(csv.DictReader((path/'H5056_2_MONTHLY_1356.csv').open()));assert len(oracle)==1356
        ref_count[mode]=sum(bool(r['actual_heb_kwh']) for r in oracle)//12
        t={(r['id'],int(r['month'])):float(r['expected_heb_kwh']) for r in oracle}
        d=json.loads((path/'service-balance-trace.json').read_text()); by={r['id']:r for r in d};mode_traces[mode]=by
        for x in d:
            data=x['data'];preset=data['preset'];case=x['id'];
            if preset not in PRESETS:continue
            bf=data['preBalance']['referenceFloorAreaSquareMetres'];bgf=data['area'];ratio=(bf/bgf)**2
            for i,m in enumerate(data['months']):
                b=m['balance'];aux=m['auxiliary'];g=m['generation'];h=b['requiredHeating'];tw=b['requiredDhw'];rating=aux['heatingRuntimePowerTotalKilowatts'];ex=m['dhwExchangerAux'];circ=m['dhwDistributionAux'];heb=m['heb'];target=t[case,i+1]
                assert g['branch']=='CombinedDistrictSecondary' and m['dhwStorage']==0 and tw>0 and ex>=0
                equal(heb,m['heatingComponent']+m['dhwComponent']+m['auxHeating']+m['auxDhw'],'Eq14')
                equal(m['heatingGeneration'],.02*h,'Eq121 H');equal(m['dhwGeneration'],.02*tw,'Eq121 TW')
                equal(aux['heatingRuntimeHours'],h/rating,'heating runtime');equal(aux['heatingHydronicDistributionAuxiliaryKilowattHours'],aux['heatingPumpPowerKilowatts']*h/rating,'Eq243')
                equal(ex,aux['dhwHeatExchangerAuxiliaryKilowattHours'],'DHW auxiliary ownership');equal(circ,aux['dhwDistributionAuxiliaryKilowattHours'],'DHW circulation ownership')
                equal(tw,b['usefulDhw']+m['dhwEmission']+m['dhwDistribution']+m['dhwStorage']-.5*(circ+ex),'Eq38')
                if mode!='default':
                    assert data['auxiliarySourceClosed'] is False
                    equal(rating,aux['dhwChargingPowerKilowatts'],'shared exchanger rating');equal(rating,g['dhwNominalPowerPerSystemKilowatts'],'Eq44 nominal')
                    equal(aux['combinedGeneratorRuntimeHours'],(h+tw)/rating,'Eq108 combined runtime')
                    equal(aux['heatingRuntimeHours'],aux['combinedGeneratorRuntimeHours']*h/(h+tw),'allocated runtime')
                if mode=='default':base[case,i+1]=m
                if mode=='b7d-runtime':
                    orig=base[case,i+1]
                    for key in ('heatingComponent','dhwComponent','auxDhw','dhwExchangerAux','heatingDistribution','dhwDistribution'):
                        equal(m[key],orig[key],f'isolated runtime: {key}')
                    equal(heb-orig['heb'],m['auxHeating']-orig['auxHeating'],'isolated HEB delta')
                # Negative control: recompute service requirement and secondary losses,
                # preserving all other thermal terms. Source-defined areas remain unchanged in C#.
                ex_hyp=ex*ratio;tw_hyp=tw+.5*(ex-ex_hyp);heb_hyp=heb+(tw_hyp-tw)*1.02+ex_hyp-ex
                equal(heb_hyp-heb,.49*(ex_hyp-ex),'fixed-input negative control identity')
                results.append(dict(mode=mode,case=case,preset=preset,month=i+1,BF=bf,BGF=bgf,areaRatioSquared=ratio,heatingDays=b['heatingDays'],dhwOnly=(b['heatingDays']==0 and abs(h)<1e-8),rating=rating,dhwChargingPower=aux['dhwChargingPowerKilowatts'],heatingRuntime=aux['heatingRuntimeHours'],combinedRuntime=aux['combinedGeneratorRuntimeHours'],heatingPumpAux=aux['heatingHydronicDistributionAuxiliaryKilowattHours'],exchangerAux=ex,heatingRequirement=h,dhwRequirement=tw,heb=heb,target=target,residual=heb-target,swappedAreaHeb=heb_hyp,swappedAreaResidual=heb_hyp-target,pass_month=abs(heb-target)<=TOL,swappedPass=abs(heb_hyp-target)<=TOL,sourceAdmission=False))
    # Ensure unselected actual vectors unaffected by isolated runtime mode; default case count unchanged.
    for case,x in mode_traces['default'].items():
        if x['data']['preset'] in PRESETS:continue
        for old,new in zip(x['data']['months'],mode_traces['b7d-runtime'][case]['data']['months']):equal(old['heb'],new['heb'],'unselected actual case')
    for mode in MODES:
        for case in sorted({r['case'] for r in results}):
            rr=[r for r in results if r['mode']==mode and r['case']==case]; assert len(rr)==12
            totals.append(dict(mode=mode,case=case,preset=rr[0]['preset'],maxMonthly=max(abs(r['residual']) for r in rr),swappedMaxMonthly=max(abs(r['swappedAreaResidual']) for r in rr),annualResidual=sum(r['residual'] for r in rr)/rr[0]['BGF'],swappedAnnualResidual=sum(r['swappedAreaResidual'] for r in rr)/rr[0]['BGF'],passedMonths=sum(r['pass_month'] for r in rr),swappedPassedMonths=sum(r['swappedPass'] for r in rr),dhwOnlyCells=sum(r['dhwOnly'] for r in rr),swappedDhwOnlyPass=sum(r['dhwOnly'] and r['swappedPass'] for r in rr),sourceAdmission=False))
    assert len(results)==960 and len(totals)==80 and all(n==98 for n in ref_count.values())
    write(ev/'cross_scenario_monthly.csv',results);write(ev/'cross_scenario_annual.csv',totals)
    manifest=[dict(filename=q.name,sha256=sha(q),bytes=q.stat().st_size) for q in sorted(a.sources.glob('*.pdf')) if '5056' in q.name or '8110-5' in q.name];write(ev/'source_manifest.csv',manifest)
    select=[r for r in totals if r['mode']=='b7d-cross-pre2025-full-runtime'];summary=dict(profile2019Jan=21,profile2019JanSha256=sha(pdf),profile2019JanWithdrawn='2019-03-15',historicalReplayRows=len(hist),monthlyRows=len(results),annualRows=len(totals),executedVectorsPerMode=ref_count,independentChecks=checks,maxArithmeticError=maxerr,defaultMonthlyByteIdentical=True,completeLiteralPasses=sum(r['passedMonths']==12 for r in totals),completeNegativeControlPasses=sum(r['swappedPassedMonths']==12 for r in totals),selectedDhwOnlyCells=sum(r['dhwOnlyCells'] for r in select),selectedSwappedDhwOnlyPass=sum(r['swappedDhwOnlyPass'] for r in select),selectedSwappedMonthlyPass=sum(r['swappedPassedMonths'] for r in select),sourceAdmission=False,selected=select)
    (ev/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
