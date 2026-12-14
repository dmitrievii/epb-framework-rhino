#!/usr/bin/env python3
"""Strict monthly and annual reference audit of compiled B7I candidates; never feed oracle into model."""
import argparse, csv, json, hashlib, math
from pathlib import Path
import AUDIT_WP23_R7H6_E5D5B7H as h
TOL=.005
MODES=('literal','real','reference')
FAN_TABLES={11,34,40}

def main():
    p=argparse.ArgumentParser();p.add_argument('evidence',type=Path);p.add_argument('sources',type=Path);p.add_argument('parent',type=Path);a=p.parse_args();E=a.evidence
    refs={y:h.read_tables(a.sources/n) for y,n in [(2025,'OENORM_H_5050-2_2025_10_15_de.pdf'),(2026,'OENORM_H_5050-2_2026_11_01_de.pdf')]};assert refs[2025]==refs[2026]
    for f in h.FILES:assert (E/'default'/f).read_bytes()==(a.parent/'default'/f).read_bytes(),f
    old={x['id']:x for x in h.csvrows(a.parent/'extension-full/H5056_2_FINAL_RECERTIFICATION_113.csv')}
    monthly=[];annual=[];fan=[];split=[];aggregate=[];checks=[];reg=[]
    def check(mode,case,m,name,x,y):
        err=abs(x-y);assert math.isfinite(err) and err<=1e-7,(mode,case,m,name,x,y)
        checks.append(dict(mode=mode,case=case,month=m,check=name,calculated=x,expected=y,error=err))
    for mode in MODES:
        folder=E/mode;cases={x['id']:x for x in h.csvrows(folder/'H5056_2_FINAL_RECERTIFICATION_113.csv')};assert len(cases)==113 and sum(bool(x['actual_annual_specific']) for x in cases.values())==98
        selected={k for k,x in cases.items() if int(x['table']) in h.TABLES and x['semantic_case'] in ('REAL_REFERENCE','REAL_SITE')}
        assert len(selected)==16
        for k in cases.keys()-selected:assert old[k]==cases[k],(mode,k)
        reg.append(dict(mode=mode,unselectedUnchanged=len(cases)-len(selected)))
        trace={r['id']:r['data'] for r in h.load(folder/'service-balance-trace.json')}
        joint={r['id']:r['data'] for r in h.load(folder/'b5-boundary-trace.json') if 'h5050JointReference' in r['data']};assert set(joint)==selected
        raw=h.csvrows(folder/'H5056_2_MONTHLY_1356.csv');assert len(raw)==1356
        for k in sorted(selected):
            c=cases[k];table=int(c['table']);site=c['semantic_case']=='REAL_SITE';j=joint[k]['h5050JointReference'];extra=joint[k]['inheritedDiagnostic'];fr=extra['b7IFan'];comps=j['components'];area=j['grossArea'];assert not j['statutoryAdmission'];assert [x['name'] for x in comps]==list(h.NAMES)
            if table in FAN_TABLES:assert fr and not fr['sourceAdmission']
            else:assert fr is None
            rrows=sorted([r for r in raw if r['id']==k],key=lambda x:int(x['month']));assert len(rrows)==12
            errors=[]
            for i,(r,t) in enumerate(zip(rrows,trace[k]['months'])):
                x=t['auxiliary'];b=t['balance'];values=[co['energy'][i] for co in comps];act=float(r['actual_heb_kwh']);ref=float(r['expected_heb_kwh']);err=act-ref;errors.append(err)
                pd=x['dhwChargingPowerKilowatts'];ph=(t['transmissionConductance']+trace[k]['months'][0]['ventilationConductance'])*(20-t['circuit']['normalOutdoorTemperatureCelsius'])/1000 if table in (43,44) else 0
                rating=max(pd,ph);runtime=(b['requiredHeating']+b['requiredDhw'])/rating;hydro=x['heatingPumpPowerKilowatts']*runtime
                if fr:
                    # Independent raw geometry and profile inputs (B8110-6-2 Tables 1/2 or 6/7; B8110-5 usage profiles).
                    bf=.8*(192 if table==11 else 91.39*10.74*3);volume=bf*2.6;ach=.28 if table==11 else .38;sfp=750 if table==11 else 1250;d=fr['days'][i];active=fr['heatingDays'][i];hday=active if mode=='literal' else d if fr['rawDemand'][i]>1e-12 else 0
                    qfan=volume*ach*sfp*2/3600000*24*hday
                    check(mode,k,i+1,'flow',fr['flow'],volume*ach);check(mode,k,i+1,'SFP_supply',fr['supplySFP'],sfp);check(mode,k,i+1,'SFP_extract',fr['extractSFP'],sfp);check(mode,k,i+1,'hours',fr['dailyHours'],24);check(mode,k,i+1,'period',active,hday);check(mode,k,i+1,'fan',fr['fan'][i],qfan)
                    fan.append(dict(mode=mode,case=k,month=i+1,flow=volume*ach,heatingDays=hday,actualSystemHeatingDays=b['heatingDays'],referenceHeatingDemand=fr['rawDemand'][i],supplySFP=sfp,extractSFP=sfp,independentFanKWh=qfan,compiledFanKWh=fr['fan'][i],sourceAdmission=False))
                else:qfan=0
                for name,lhs,rhs in [('runtime',x['combinedGeneratorRuntimeHours'],runtime),('hydronic',extra['hydronic'][i],hydro),('fan',extra['fan'][i],qfan),('heatingAuxOwner',values[3],hydro+qfan),('heatingAuxLedger',values[3],t['auxHeating']),('dhwAuxLedger',values[1],t['auxDhw']),('HEB',sum(values),act),('DhwHeat',values[0],1.02*b['requiredDhw']),('HeatingHeat',values[2],1.02*b['requiredHeating']),('absentDhwExchanger',x['dhwHeatExchangerAuxiliaryKilowattHours'],0),('absentRecovery',x['dhwHeatExchangerRecoveryCreditKilowattHours'],0)]:check(mode,k,i+1,name,lhs,rhs)
                monthly.append(dict(mode=mode,case=k,table=table,climate='SK' if site else 'RK',month=i+1,publishedHEB=ref,compiledHEB=act,residual=err,passMonth=abs(err)<=TOL,hydronicKWh=hydro,fanKWh=qfan,ratingKW=rating,**dict(zip(h.NAMES,values))))
            av=float(c['actual_annual_specific']);ref=float(c['official_annual_specific']);ok=abs(av-ref)<=TOL and max(map(abs,errors))<=TOL
            annual.append(dict(mode=mode,case=k,table=table,climate='SK' if site else 'RK',specificHEB=av,publishedSpecificHEB=ref,delta=av-ref,passedMonths=sum(abs(x)<=TOL for x in errors),maximumMonthlyResidual=max(map(abs,errors)),completeNumericalPass=ok,sourceAdmission=False))
            for edition,tables in refs.items():
                tn=h.TABLES[table][int(site)];page,rows=tables[tn]
                for mi,(metric,cs,row) in enumerate(zip(h.METRICS,h.CS_METRICS,rows)):
                    for co,target in zip(comps,row[:4]):
                        calc=co[cs];factor=co['factors'][h.FACTOR_KEYS[mi]]/(1000 if mi==3 else 1);check(mode,k,0,'conversion_'+co['name']+'_'+metric,calc,co['annualKWh']*factor/area)
                        split.append(dict(mode=mode,case=k,edition=edition,h5050Table=tn,metric=metric,component=co['name'],calculated=calc,published=target,delta=calc-target,passRounded=abs(calc-target)<=TOL))
                    calc=sum(co[cs] for co in comps);aggregate.append(dict(mode=mode,case=k,edition=edition,h5050Table=tn,metric=metric,calculated=calc,published=row[4],delta=calc-row[4],passRounded=abs(calc-row[4])<=TOL))
    for name,r in [('monthly_comparison',monthly),('annual_comparison',annual),('fan_transfer',fan),('h5050_split_comparison',split),('h5050_aggregate_comparison',aggregate),('ownership_checks',checks),('scope_regression',reg)]:h.write(E/(name+'.csv'),r)
    selected=[r for r in annual if r['mode']=='reference'];assert all(r['completeNumericalPass'] for r in selected)
    es=[r for r in split if r['mode']=='reference' and r['edition']==2025];ea=[r for r in aggregate if r['mode']=='reference' and r['edition']==2025];assert len(es)==256 and all(r['passRounded'] for r in es);assert len(ea)==64 and all(r['passRounded'] for r in ea)
    summary=dict(productionAdmission=False,strictDefaultAcceptance=0,compiledModes=4,censusExecutedPerMode=98,fullVectors=16,strictMonthlyPass=192,annualPass=16,maxMonthlyResidual=max(r['maximumMonthlyResidual'] for r in selected),maxAnnualResidual=max(abs(r['delta']) for r in selected),serviceIndicators=len(es),aggregateIndicators=len(ea),literalComplete=sum(r['completeNumericalPass'] for r in annual if r['mode']=='literal'),realComplete=sum(r['completeNumericalPass'] for r in annual if r['mode']=='real'),independentChecks=len(checks),maximumCheckError=max(r['error'] for r in checks),defaultReceiptsIdentical=len(h.FILES),unselectedUnchanged=97)
    (E/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
