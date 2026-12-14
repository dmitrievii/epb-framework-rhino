#!/usr/bin/env python3
"""Independent check of E3B scope totals and admitted national scenario arithmetic.
Uses exported accepted postings and exported scenario vectors, not solver state.
This qualifies the reporting boundary, not the independent normative source data.
"""
import argparse, collections, csv, io, json, math, pathlib, zipfile
from AUDIT_R7H6_E3_REPORTING import audit as audit_e3
MONTHS='january february march april may june july august september october november december'.split()
LEGAL_PV={'PhotovoltaicSolargebotGeneration','PhotovoltaicCompensationGeneration','PhotovoltaicOptimizationGeneration'}
def eq(a,b,label):
    if a is None or b is None or not math.isfinite(a) or not math.isfinite(b) or abs(a-b)>1e-7+1e-9*max(abs(a),abs(b)):raise ValueError(f'{label}: {a} != {b}')
def check(path):
    base=audit_e3(path)
    with zipfile.ZipFile(path) as z:
        r=json.loads(z.read('reporting/at_national_contract.json'))
    assert r['schema']=='ivancalc.r7h6.at-national.v1' and r['acceptedEvidenceFingerprint']==base['accepted_evidence_fingerprint'] and r['compliance']=='Not evaluated' and 'HOLD' in r['status']
    physical={m['period']:m for m in base['monthly_physical']}
    assert set(physical)=={m['month'] for m in r['months']}
    for m in r['months']:
        b=physical[m['month']];v=m['values'];q=b.get('purchasedKwh',0);steam=b.get('humidificationElectricityKwh',0)
        eq(m['hours'],b['hours'],'month hours');eq(v['physicalPurchasedKwh'],q,'physical carriers');eq(v['humidificationExcludedKwh'],steam,'humidification scope');eq(v['eebScopeSubtotalKwh'],q-steam,'EEB scope');eq(v['grossPrimaryKwh'],q*1.43,'gross primary');eq(v['grossNonRenewableKwh'],q*.43,'gross nonrenewable');eq(v['grossRenewableKwh'],q,'gross renewable');eq(v['grossCo2Kg'],q*.074,'gross CO2')
    totals=r['physicalTotals']
    for k,v in totals.items():eq(v,sum(m['values'][k] for m in r['months']),'annual '+k)
    if r['physicalSpecific'] is not None:
        assert r['fullReportingYear'] and r['conditionedArea']['conditionedBgfM2']>0
        area=r['conditionedArea']['conditionedBgfM2']
        for a,b in [('eebScopeSubtotalKwhM2','eebScopeSubtotalKwh'),('grossPrimaryKwhM2','grossPrimaryKwh'),('grossNonRenewableKwhM2','grossNonRenewableKwh'),('grossRenewableKwhM2','grossRenewableKwh'),('grossCo2KgM2','grossCo2Kg')]:eq(r['physicalSpecific'][a],totals[b]/area,a)
    else:assert not r['fullReportingYear'] or r['conditionedArea'] is None
    scenarios=[]
    for s in r['normativeScenarios']:
        if s['result'] is None:assert s['status']=='HOLD';continue
        result=s['result'];ledger=result['ledger'];flows=ledger['flows'];factors={f['carrier']:f['monthlyFactors'] for f in s['factorProfiles']};area=result['grossFloorAreaSquareMetres']
        assert s['status']=='NORMATIVE_SCENARIO_REFERENCE' and s['inputFingerprint']
        monthly=[]
        for m,key in enumerate(MONTHS):
            eeb=collections.defaultdict(float);gross=collections.defaultdict(float);pv=chp=tech_pv=0.
            for f in flows:
                q=f['energyKilowattHours'][key];c=f['carrier'];u=f['use']
                assert q>=0
                if not f['isExport']:
                    gross[c]+=q
                    if u!='Humidification':eeb[c]+=q
                elif u in LEGAL_PV:pv+=q
                elif u=='OnSiteGeneration':chp+=q
                elif u=='PhotovoltaicTechnicalGeneration':tech_pv+=q
                else:raise ValueError('unknown generation flow')
            before=sum(eeb.values());cap=before*(ledger['photovoltaicMaximumCoverageFraction'] or 0);credit=min(pv,cap)
            eeb_after={c:q*(1-credit/before) if before else q for c,q in eeb.items()};all_after={c:q-eeb.get(c,0)+eeb_after.get(c,0) for c,q in gross.items()}
            eeb_after['Electricity']=max(0,eeb_after.get('Electricity',0)-chp);all_after['Electricity']=max(0,all_after.get('Electricity',0)-chp)
            primary=non=ren=co2=0.
            for c,q in all_after.items():
                if q<=0:continue
                f=factors[c][m];primary+=q*f['primaryTotal'];non+=q*f['primaryNonRenewable'];ren+=q*f['primaryRenewable'];co2+=q*f['carbonDioxideEquivalentGramsPerKilowattHour']/1000
            final=sum(eeb_after.values());legal_export=.8*max(0,pv-credit);technical_export=max(0,pv+chp+tech_pv-gross['Electricity']);grid=max(0,gross['Electricity']-pv-chp-tech_pv)
            for name,expected in [('finalEnergyDemand',final),('primaryEnergyDemand',primary),('primaryEnergyNonRenewable',non),('primaryEnergyRenewable',ren),('carbonDioxideEquivalentKilograms',co2),('photovoltaicExport',legal_export),('technicalOnSiteElectricityExport',technical_export),('technicalGridElectricityImport',grid)]:eq(result[name][key],expected,name+' '+key)
            if pv and chp:assert result['chpTechnicalExport'] is None and result['photovoltaicTechnicalExport'] is None
            monthly.append(dict(month=key,eeb=final,primary=primary,co2=co2,pv_credit=credit,legal_export=legal_export,technical_export=technical_export,technical_grid=grid))
        eq(result['finalEnergyKilowattHoursPerSquareMetreYear'],sum(m['eeb'] for m in monthly)/area,'specific EEB');eq(result['primaryEnergyKilowattHoursPerSquareMetreYear'],sum(m['primary'] for m in monthly)/area,'specific PEB');eq(result['carbonDioxideEquivalentKilogramsPerSquareMetreYear'],sum(m['co2'] for m in monthly)/area,'specific CO2')
        scenarios.append(dict(kind=s['kind'],monthly=monthly))
    return dict(file=path.name,status='PASS',accepted_evidence_fingerprint=base['accepted_evidence_fingerprint'],reporting_hours=base['reporting_hours'],physical_totals=totals,specific=r['physicalSpecific'],scenarios=scenarios)
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('archives',nargs='+',type=pathlib.Path);a=p.parse_args()
    for f in a.archives:print(json.dumps(check(f),allow_nan=False),flush=True)
