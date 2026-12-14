#!/usr/bin/env python3
"""Audit actual compiled shared-pump replay and H5050 service/carrier conversions.
No target feeds the C# calculation; strict reference rounding tolerance is 0.005.
"""
import argparse,csv,hashlib,json,math,re,subprocess
from pathlib import Path
import AUDIT_WP23_R7H6_E5D5B7G as independent

TOL=.005
TABLES={7:(7,8),11:(19,20),22:(25,26),28:(43,44),34:(61,62),40:(79,80),43:(85,86),44:(88,89)}
CORE={7,22,28}
PASS_TABLES=CORE|{44}
NAMES=independent.COMPONENTS
METRICS=('PEB','PEB_nonrenewable','PEB_renewable','CO2eq')
CS_METRICS=('peb','pebNonrenewable','pebRenewable','cO2eq')
FACTOR_KEYS=('primaryTotal','primaryNonRenewable','primaryRenewable','carbonDioxideEquivalentGramsPerKilowattHour')
FILES=('H5056_2_MONTHLY_1356.csv','H5056_2_FINAL_RECERTIFICATION_113.csv','service-balance-trace.json','maximum-reference-trace.json','gas-equation-trace.json','b5-boundary-trace.json')

def read_tables(pdf):
    pages=subprocess.check_output(['pdftotext','-layout',str(pdf),'-'],text=True).split('\f');out={}
    for n in sorted({v for pair in TABLES.values() for v in pair}):
        ptn=rf'Tabelle {n}\s+—\s+Ergebnisse'
        matches=[(i,p) for i,p in enumerate(pages,1) if re.search(ptn,p)];assert len(matches)==1,(n,len(matches))
        i,p=matches[0];block=re.split(ptn,p,maxsplit=1)[1];block=re.split(r'(?:Tabelle \d+\s+—\s+Ergebnisse|Spezifische Werte|In Analogie)',block,maxsplit=1)[0]
        nums=[re.findall(r'\d+,\d{2}',l) for l in block.splitlines()]
        rows=[[float(x.replace(',','.')) for x in v] for v in nums if len(v)==(10 if n>=85 else 9)]
        assert len(rows)==4,(n,rows);out[n]=(i,rows)
    return out

def load(p):return json.loads(p.read_text())
def csvrows(p):return list(csv.DictReader(p.open()))
def write(p,rows):
    assert rows,p
    with p.open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)

def main():
    a=argparse.ArgumentParser();a.add_argument('out',type=Path);a.add_argument('sources',type=Path);a.add_argument('b7e',type=Path);args=a.parse_args();E=args.out
    refs={};source_manifest=[]
    for year,name in [(2025,'OENORM_H_5050-2_2025_10_15_de.pdf'),(2026,'OENORM_H_5050-2_2026_11_01_de.pdf')]:
        p=args.sources/name;refs[year]=read_tables(p);source_manifest.append(dict(file=name,sha256=hashlib.sha256(p.read_bytes()).hexdigest(),role='H5050 service and aggregate heating indicators'))
    assert refs[2025]==refs[2026]
    for name in ['OENORM_H_5056-1_2025_10_15_de.pdf','OENORM_H_5056-2_2025_10_15_de.pdf','OENORM_B_8110-6-2_2025_10_15_de.pdf','OENORM_B_8110-5_2025_10_15_de.pdf','OENORM_B_8110-6-1_2025_10_15_de.pdf','OENORM_H_5050-1_2025_10_15_de.pdf']:
        p=args.sources/name;source_manifest.append(dict(file=name,sha256=hashlib.sha256(p.read_bytes()).hexdigest(),role='source of inherited fixture and equation inputs'))
    assert all((E/'default'/f).read_bytes()==(args.b7e/'default'/f).read_bytes() for f in FILES)
    base_json=load(args.b7e/'default/H5056_2_FINAL_RECERTIFICATION_113.json');new_json=load(E/'default/H5056_2_FINAL_RECERTIFICATION_113.json');base_json.pop('generatedUtc');new_json.pop('generatedUtc');assert base_json==new_json
    monthly=[];annual=[];parity=[];identities=[];split=[];aggregate=[];intervals=[];unselected=[]
    for folder,tables,full,baseline in [('core-full',CORE,True,'exact-full'),('core-fraction',CORE,False,'exact-fraction'),('extension-full',set(TABLES),True,'exact-full')]:
        root=E/folder;old={x['id']:x for x in csvrows(args.b7e/baseline/'H5056_2_FINAL_RECERTIFICATION_113.csv')};new={x['id']:x for x in csvrows(root/'H5056_2_FINAL_RECERTIFICATION_113.csv')}
        assert len(new)==113 and len(old)==113 and sum(bool(x['actual_annual_specific']) for x in new.values())==98
        selected={k for k,x in new.items() if int(x['table']) in tables and x['semantic_case'] in ('REAL_REFERENCE','REAL_SITE')}
        assert len(selected)==2*len(tables)
        for k in new.keys()-selected:assert old[k]==new[k],(folder,k)
        unselected.append(dict(mode=folder,unchanged=len(new)-len(selected),selected=len(selected)))
        traces={x['id']:x['data'] for x in load(root/'service-balance-trace.json')};joint={x['id']:x['data']['h5050JointReference'] for x in load(root/'b5-boundary-trace.json') if isinstance(x['data'],dict) and 'h5050JointReference' in x['data']};assert set(joint)==selected
        raw=csvrows(root/'H5056_2_MONTHLY_1356.csv');assert len(raw)==1356
        for k in sorted(selected):
            c=new[k];table=int(c['table']);site=c['semantic_case']=='REAL_SITE';h50=TABLES[table][int(site)];j=joint[k];t=traces[k];comps=j['components'];area=j['grossArea'];assert not j['statutoryAdmission'] and not t['auxiliarySourceClosed'];assert [x['name'] for x in comps]==list(NAMES)
            bymonth=sorted([x for x in raw if x['id']==k],key=lambda x:int(x['month']));assert len(bymonth)==12
            # Independently recompute the entire B7G candidate from raw building inputs for the six qualified vectors.
            expected_independent=independent.forward(table,site,'combined_ownership_full' if full else 'combined_ownership_fractional') if table in CORE else None
            errs=[]
            for i,(r,m) in enumerate(zip(bymonth,t['months'])):
                x=m['auxiliary'];b=m['balance'];actual=float(r['actual_heb_kwh']);target=float(r['expected_heb_kwh']);err=actual-target;errs.append(err)
                vals=[co['energy'][i] for co in comps];runtime=(b['requiredHeating']+b['requiredDhw'])/x['dhwChargingPowerKilowatts']
                checks={'noSeparateExchangerPump':(x['dhwHeatExchangerAuxiliaryKilowattHours'],0),'noAbsentPumpRecovery':(x['dhwHeatExchangerRecoveryCreditKilowattHours'],0),'noAbsentPumpPreBalanceCredit':(b['dhwExchangerAuxiliaryBeforeGeneration'],0),'runtime':(x['combinedGeneratorRuntimeHours'],runtime),'hydronicPumpEnergy':(x['heatingHydronicDistributionAuxiliaryKilowattHours'],x['heatingPumpPowerKilowatts']*runtime),'DHWUsefulAndLosses':(b['requiredDhw'],b['usefulDhw']+m['dhwEmission']+m['dhwDistribution']+m['dhwStorage']-.5*m['dhwDistributionAux']),'secondaryHeatingHeat':(vals[2],1.02*b['requiredHeating']),'secondaryDHWHeat':(vals[0],1.02*b['requiredDhw']),'H5050Conservation':(sum(vals),actual),'DhwAuxOwnership':(vals[1],m['auxDhw']),'HeatingAuxOwnership':(vals[3],m['auxHeating']),'FixtureNAT':(m['circuit']['normalOutdoorTemperatureCelsius'],-13.40 if site else -13.)}
                for name,(lhs,rhs) in checks.items():
                    error=abs(lhs-rhs);assert math.isfinite(error) and error<=1e-7,(folder,k,i,name,lhs,rhs);identities.append(dict(mode=folder,case=k,month=i+1,check=name,calculated=lhs,expected=rhs,absoluteError=error,passed=True))
                if expected_independent:
                    ind=expected_independent[i]
                    for n,v in zip(NAMES,vals):
                        error=v-ind[n];assert abs(error)<=1e-7,(k,n,error);parity.append(dict(mode=folder,case=k,month=i+1,component=n,compiled=v,independent=ind[n],delta=error,passed=True))
                    assert abs(actual-ind['HEB'])<=1e-7
                monthly.append(dict(mode=folder,case=k,table=table,climate='SK' if site else 'RK',month=i+1,days=m['period']['calendarDays'],heatingDays=b['heatingDays'],heatingFraction=b['heatingFraction'],publishedHEB=target,compiledHEB=actual,residual=err,passMonth=abs(err)<=TOL,**dict(zip(NAMES,vals)),sharedRuntimeHours=runtime,sharedPumpKW=x['heatingPumpPowerKilowatts'],separateExchangerAuxKWh=0,sourceAdmission=False))
            ar=float(c['actual_annual_specific']);ref=float(c['official_annual_specific']);pass_annual=abs(ar-ref)<=TOL;pass_months=sum(abs(v)<=TOL for v in errs)
            annual.append(dict(mode=folder,case=k,table=table,climate='SK' if site else 'RK',bgf=area,**{co['name']:co['annualKWh'] for co in comps},specificHEB=ar,publishedSpecificHEB=ref,annualDelta=ar-ref,annualPass=pass_annual,passedMonths=pass_months,maximumMonthlyResidual=max(map(abs,errs)),completeNumericalPass=pass_annual and pass_months==12,sourceAdmission=False))
            for edition,tbs in refs.items():
                page,values=tbs[h50]
                for mi,(metric,cs,row) in enumerate(zip(METRICS,CS_METRICS,values)):
                    for co,target in zip(comps,row[:4]):
                        calc=co[cs];delta=calc-target;factor=co['factors'][FACTOR_KEYS[mi]]/(1000 if mi==3 else 1);assert abs(calc-co['annualKWh']*factor/area)<1e-9
                        split.append(dict(mode=folder,case=k,edition=edition,h5050Table=h50,page=page,component=co['name'],carrier=co['carrier'],metric=metric,annualKWh=co['annualKWh'],calculated=calc,published=target,delta=delta,passRounded=abs(delta)<=TOL))
                    calc=sum(co[cs] for co in comps);target=row[4];aggregate.append(dict(mode=folder,case=k,edition=edition,h5050Table=h50,metric=metric,calculated=calc,published=target,delta=calc-target,passRounded=abs(calc-target)<=TOL))
                for n,co in enumerate(comps):
                    factors=[co['factors'][fk]/(1000 if i==3 else 1) for i,fk in enumerate(FACTOR_KEYS)];lo=max(0,max((v[n]-TOL)*area/f for v,f in zip(values,factors)));hi=min((v[n]+TOL)*area/f for v,f in zip(values,factors));assert lo<=hi,(k,co['name']);energy=co['annualKWh']
                    intervals.append(dict(mode=folder,case=k,edition=edition,h5050Table=h50,component=co['name'],lowerKWh=lo,upperKWh=hi,calculatedKWh=energy,intervalPass=lo<=energy<=hi,requiredChangeLowerKWh=lo-energy,requiredChangeUpperKWh=hi-energy))
    for n,r in [('monthly_comparison',monthly),('annual_comparison',annual),('independent_compiled_parity',parity),('ownership_checks',identities),('h5050_split_comparison',split),('h5050_aggregate_comparison',aggregate),('h5050_component_intervals',intervals),('scope_regression',unselected),('source_manifest',source_manifest)]:write(E/(n+'.csv'),r)
    selected=[x for x in annual if x['mode']=='extension-full'];qualified={x['case'] for x in selected if x['completeNumericalPass']};assert qualified=={x['case'] for x in selected if x['table'] in PASS_TABLES}
    es=[x for x in split if x['mode']=='extension-full' and x['edition']==2025];ea=[x for x in aggregate if x['mode']=='extension-full' and x['edition']==2025];ei=[x for x in intervals if x['mode']=='extension-full' and x['edition']==2025]
    assert all(x['passRounded'] for x in es if x['case'] in qualified or x['component']!='heating_electricity');assert all(x['passRounded']==(x['case'] in qualified) for x in ea)
    assert all(x['passRounded']==(x['case'] in qualified) for x in es if x['component']=='heating_electricity')
    summary=dict(compiledCandidateExecuted=True,sourceAdmission=False,productionPolicyChanged=False,referenceCensus=113,executedPerMode=98,strictProductionAcceptance=0,compiledModes=4,coreNumericalVectors=sum(x['completeNumericalPass'] for x in annual if x['mode']=='core-full'),fractionalNumericalVectors=sum(x['completeNumericalPass'] for x in annual if x['mode']=='core-fraction'),extensionNumericalVectors=len(qualified),extensionAttemptedVectors=len(selected),extensionMonthlyPass=sum(x['passedMonths'] for x in selected),extensionMonthlyCells=192,maximumQualifiedMonthlyResidual=max(x['maximumMonthlyResidual'] for x in selected if x['case'] in qualified),independentComponentComparisons=len(parity),maxIndependentDifference=max(abs(x['delta']) for x in parity),ownershipChecks=len(identities),maxOwnershipError=max(x['absoluteError'] for x in identities),h5050ExtensionDistinctSplitPass=sum(x['passRounded'] for x in es),h5050ExtensionDistinctSplitCells=len(es),h5050ExtensionDistinctAggregatePass=sum(x['passRounded'] for x in ea),h5050ExtensionDistinctAggregateCells=len(ea),h5050ExtensionDistinctComponentIntervalsPass=sum(x['intervalPass'] for x in ei),h5050ExtensionDistinctComponentIntervals=len(ei),h5050QualifiedDistinctSplitPass=sum(x['passRounded'] for x in es if x['case'] in qualified),h5050QualifiedDistinctAggregatePass=sum(x['passRounded'] for x in ea if x['case'] in qualified),targetedMonthlyReceipts=len(monthly),h5050EditionsRepeatSameValues=True,defaultCanonicalByteIdentical=len(FILES),defaultJsonEqualExceptTimestamp=True,unselected=unselected)
    # Non-posting fixed-input office discriminator; not a compiled candidate.
    office=[];office_annual=[];office_indicators=[]
    for k in sorted(joint):
        c=new[k];table=int(c['table'])
        if table not in (43,44):continue
        t=traces[k];j=joint[k];comps=j['components'];area=j['grossArea'];site=c['semantic_case']=='REAL_SITE';h50=TABLES[table][int(site)]
        m0=t['months'][0];lt=m0['transmissionConductance'];lv=m0['ventilationConductance'];nat=m0['circuit']['normalOutdoorTemperatureCelsius'];ph=(lt+lv)*(20-nat)/1000;pd=m0['auxiliary']['dhwChargingPowerKilowatts'];rating=max(ph,pd)
        energies=[0.]*4;errors=[]
        targets={int(r['month']):float(r['expected_heb_kwh']) for r in raw if r['id']==k}
        for i,m in enumerate(t['months']):
            b=m['balance'];x=m['auxiliary'];runtime=(b['requiredHeating']+b['requiredDhw'])/rating;aux=x['heatingPumpPowerKilowatts']*runtime;vals=[co['energy'][i] for co in comps];vals[3]=aux;heb=sum(vals);error=heb-targets[i+1];errors.append(error);energies=[a+v for a,v in zip(energies,vals)]
            office.append(dict(case=k,table=table,month=i+1,effectiveLT=lt,effectiveJanuaryLV=lv,nat=nat,heatingRatingProxyKW=ph,dhwRatingKW=pd,maximumRatingKW=rating,requiredHeatingKWh=b['requiredHeating'],requiredDhwKWh=b['requiredDhw'],pumpKW=x['heatingPumpPowerKilowatts'],runtimeHours=runtime,heatingAuxKWh=aux,HEB=heb,publishedHEB=targets[i+1],residual=error,passMonth=abs(error)<=TOL,compiledCandidate=False,sourceAdmission=False))
        specific=sum(energies)/area;ref=float(c['official_annual_specific']);ok=abs(specific-ref)<=TOL and max(map(abs,errors))<=TOL
        office_annual.append(dict(case=k,table=table,climate='SK' if site else 'RK',heatingRatingProxyKW=ph,dhwRatingKW=pd,maximumRatingKW=rating,**dict(zip(NAMES,energies)),specificHEB=specific,publishedSpecificHEB=ref,maximumMonthlyResidual=max(map(abs,errors)),completeNumericalPass=ok,compiledCandidate=False,sourceAdmission=False))
        for edition,tbs in refs.items():
            page,values=tbs[h50]
            for mi,(metric,row) in enumerate(zip(METRICS,values)):
                calcs=[energy*co['factors'][FACTOR_KEYS[mi]]/(1000 if mi==3 else 1)/area for co,energy in zip(comps,energies)]
                for name,calc,target in zip((*NAMES,'aggregate'),(*calcs,sum(calcs)),row[:5]):
                    office_indicators.append(dict(case=k,edition=edition,h5050Table=h50,metric=metric,component=name,calculated=calc,published=target,delta=calc-target,passRounded=abs(calc-target)<=TOL))
    write(E/'office_rating_discriminator.csv',office);write(E/'office_rating_annual.csv',office_annual);write(E/'office_rating_indicators.csv',office_indicators)
    summary.update(officeFixedInputVectorsPassed=sum(x['completeNumericalPass'] for x in office_annual),officeFixedInputVectors=len(office_annual),officeFixedInputMonthlyPass=sum(x['passMonth'] for x in office),officeFixedInputMonthlyCells=len(office),officeFixedInputDistinctIndicatorsPass=sum(x['passRounded'] for x in office_indicators if x['edition']==2025),officeFixedInputDistinctIndicators=sum(x['edition']==2025 for x in office_indicators),officeFixedInputSourceAdmission=False)
    (E/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
if __name__=='__main__':main()
