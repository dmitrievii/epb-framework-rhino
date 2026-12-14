#!/usr/bin/env python3
"""Independent fixed-inlet generation and auxiliary audit, with oracle values comparison-only.
No external dependencies except pdftotext and original licensed PDFs. B8C does not establish source admission.
"""
import argparse, csv, hashlib, json, math
from pathlib import Path
import AUDIT_WP23_R7H6_E5D5B8A as a
ROOT=Path(__file__).resolve().parents[1]
MODES=('b8b','b8c-cycling','b8c','b8c-extended')
CENTRAL={21,26,27,31,33,37,39,41}
STORED=CENTRAL|{5,9}

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def trace(p,f):return {x['id']:x['data'] for x in a.load(p/f)}
def data(p):
    return ({x['id']:x for x in a.csvrows(p/'H5056_2_FINAL_RECERTIFICATION_113.csv')},
            {(x['id'],int(x['month'])):x for x in a.csvrows(p/'H5056_2_MONTHLY_1356.csv')},
            trace(p,'service-balance-trace.json'),trace(p,'b5-boundary-trace.json'))
def strict(c):return bool(c['actual_annual_specific']) and abs(float(c['annual_delta']))<=.00501 and abs(float(c['monthly_max_delta_kwh']))<=.005

def main():
    parser=argparse.ArgumentParser();parser.add_argument('evidence',type=Path);parser.add_argument('sources',type=Path);parser.add_argument('parent',type=Path);args=parser.parse_args();E=args.evidence
    assert E.is_dir()
    corpus=ROOT/'validation/AT2025_IMMUTABLE_ORACLE';p56=corpus/'H5056_2_2025/oracle.json';p50=corpus/'H5050_2_2025/oracle.json'
    assert sha(p56)=='6ea485e4dede71c2837d19d5d24edbe3c5df1f4699901940a2eb2941a043ccee'
    assert sha(p50)=='0cbd0f77a3fe6aa95fb8a1ba1023df72e6e21f6d035d227ab710e458c3c00648'
    hashes={n:sha(args.sources/n) for n in ('OENORM_H_5056-1_2025_10_15_de.pdf','OENORM_H_5056-2_2025_10_15_de.pdf','OENORM_H_5050-2_2025_10_15_de.pdf','OENORM_H_5050-2_2026_11_01_de.pdf')}
    assert hashes['OENORM_H_5056-2_2025_10_15_de.pdf']==a.load(p56)['sourcePdfSha256']
    assert hashes['OENORM_H_5050-2_2025_10_15_de.pdf']==a.load(p50)['sourcePdfSha256']
    refs={y:a.read_tables(args.sources/n) for y,n in [(2025,'OENORM_H_5050-2_2025_10_15_de.pdf'),(2026,'OENORM_H_5050-2_2026_11_01_de.pdf')]}
    assert {k:v[1] for k,v in refs[2025].items()}=={k:v[1] for k,v in refs[2026].items()}
    rr={v['tableNumber']:v for x in a.load(p50)['resultSets'] for k,v in x['tables'].items() if k in ('reference','site')}
    for t,(_,v) in refs[2025].items(): assert v==[[rr[t]['rows'][n][col] for col in rr[t]['columns']] for n in ('PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq')]
    regress=[]
    for mode in ('default','full','b8b'):
        for f in sorted((args.parent/mode).iterdir()):
            g=E/mode/f.name
            if f.name=='H5056_2_FINAL_RECERTIFICATION_113.json':
                x,y=map(a.load,(f,g));x.pop('generatedUtc');y.pop('generatedUtc');assert x==y
            else:assert f.read_bytes()==g.read_bytes(),(mode,f.name)
            regress.append(dict(mode=mode,file=f.name,match=True,normalizedUtc=f.name=='H5056_2_FINAL_RECERTIFICATION_113.json'))
    bc,bm,bt,bj=data(E/'b8b')
    district={k:v['h5050JointReference'] for k,v in bj.items() if 'h5050JointReference' in v};assert len(district)==16
    selected={k for k,v in bj.items() if 'b8ABoiler' in v};assert len(selected)==28
    checks=[];months=[];annual=[];intervals=[];indicators=[];regcases=[];summary={}
    def ck(mode,k,i,n,x,y):
        d=abs(x-y);assert math.isfinite(d) and d<=1e-8*max(1,abs(x),abs(y)),(mode,k,i,n,x,y);checks.append(dict(mode=mode,case=k,month=i,quantity=n,independent=x,compiled=y,absError=d))
    for mode in MODES:
        cases,raw,tr,j=data(E/mode);assert len(cases)==113 and sum(bool(c['actual_annual_specific']) for c in cases.values())==98
        scope=STORED if mode=='b8c-extended' else CENTRAL if mode in ('b8c-cycling','b8c') else set()
        keys={k for k in selected if int(cases[k]['table']) in scope};unselected=set(cases)-keys
        assert all(cases[k]==bc[k] for k in unselected)
        assert all(v==bm[k] for k,v in raw.items() if k[0] in unselected)
        assert {k:v['h5050JointReference'] for k,v in j.items() if 'h5050JointReference' in v}==district
        assert all(tr[k]==bt[k] for k in unselected if k in bt)
        regcases.append(dict(mode=mode,unselectedVectors=len(unselected),preservedDistrictVectors=len(district)))
        count=0;selectedJoint=0;percomp={n:0 for n in a.NAMES};splitpass=0;aggpass=0
        for k in sorted(selected):
            c=cases[k];table=int(c['table']);site=c['semantic_case']=='REAL_SITE';climate='SK' if site else 'RK';v=j[k]['b8ABoiler'];cs=v['components'];area=v['grossArea'];units,p,coeff,ho,fuel,store,conditioned,fanFactor,screwFactor=a.EQUIPMENT[table];bf=.8*area/units
            assert [x['name'] for x in cs]==list(a.NAMES) and not v['statutoryAdmission'] and not tr[k]['auxiliarySourceClosed']
            assert units==v['generatorUnits']
            H=sum(m['balance']['requiredHeating'] for m in bt[k]['months']);days=sum(m['balance']['heatingDays'] for m in bt[k]['months']);qmonth=[];caps=0
            # Independent generation boundary: baseline fixed required energies and resolved calendar. No target used here.
            shared=k in keys;bounded=shared and mode in ('b8c','b8c-extended')
            for i,(m,o) in enumerate(zip(tr[k]['months'],bt[k]['months']),1):
                g=m['generation'];og=o['generation'];x=m['auxiliary'];ox=o['auxiliary'];h=o['balance']['requiredHeating'];w=o['balance']['requiredDhw'];q=h+w;fW=w/q if q else 0;hd=o['balance']['heatingDays'];hrs=24*o['period']['calendarDays'];runtime=q/(units*p);load=min(1,runtime/hrs);lg=math.log10(max(10,min(400,p)));A,B,C,D,F0,F1=coeff;e100=(A+B*lg)/100;e30=(C+D*lg)/100;test=(F0-F1*lg)/100;volume=max(175,1.75*bf) if store else 0;dedicated=.1*(bf/1000*(21 if table<12 else 28)/.036)**.7 if store else (21 if table<12 else 28)*bf*6/1000
                room=20 if conditioned else (20+o['period']['monthlyMeanOutdoorTemperatureCelsius'])/2;tw=(55 if table<12 else 60) if store else 23+37*(1-math.exp(-bf/1550));theta=max(40,o['circuit']['meanHeatingCircuitTemperatureCelsius']+(tw-o['circuit']['meanHeatingCircuitTemperatureCelsius'])*fW);qbb=max(0,test*(theta-room)/50);principal=units*a.loss(p,hrs,load,e100,e30,qbb,ho)
                bridge=volume*420/(860*(p if shared else dedicated));base=150/(1.25*bf)**.9
                if shared:fh=fw=min(.5,base*max(0,min(1,(15-bridge)/10)))
                else:
                    fh=min(.5,base);low=min(.8,5/(1.25*bf)**.35);fw=low*max(0,min(1,(20-bridge)/15))
                cycH=fuel*.5*fh*H*hd/days if days else 0;cycW=fuel*.5*fw*w;cyc=.6*(cycH+cycW);total=principal+cyc;hf=h+total*(1-fW);wf=w+total*fW
                burnerHours=min(1.5*runtime,hrs) if bounded else 1.5*runtime;caps+=int(bounded and 1.5*runtime>hrs);burn=units*fanFactor*p*burnerHours;feed=units*screwFactor*p*runtime*(1 if bounded else 1.5);fan=o['auxHeating']-ox['heatingTotalAuxiliaryKilowattHours'];hydro=ox['heatingPumpPowerKilowatts']*runtime;storage=.001*(44+.076*bf)*2.5*o['balance']['usefulDhw']/p if store else 0;circ=ox['dhwDistributionAuxiliaryKilowattHours'];wa=storage+circ;ha=hydro+burn+feed+fan;heb=wf+wa+hf+ha
                for n,lhs,rhs in [('QH',h,m['balance']['requiredHeating']),('QW',w,m['balance']['requiredDhw']),('combined',q,g['requiredCombinedKilowattHours']),('share',fW,g['dhwShare']),('rating',p,g['nominalPowerPerSystemKilowatts']),('dedicatedRating',dedicated,g['dhwNominalPowerPerSystemKilowatts']),('storageVolume',volume,g['dhwCyclingStorageVolumePerSystemLitres']),('bridge',bridge,g['dhwStorageBridgeMinutes']),('cycleFactorW',fw,g['dhwCyclingFactor']),('hours',hrs,g['availableHours']),('runtime',runtime,g['runtimeHours']),('load',load,g['loadFactor']),('eta100',e100,g['eta100']),('eta30',e30,g['eta30']),('room',room,g['generatorRoomTemperatureCelsius']),('mean',theta,g['combinedBoilerMeanTemperatureCelsius']),('qbb',qbb,g['standbyLossFraction']),('principal',principal,g['boilerOrHeatExchangerLossKilowattHours']),('principalUnchanged',principal,og['boilerOrHeatExchangerLossKilowattHours']),('cycH',cycH,g['heatingCyclingLossKilowattHours']),('cycW',cycW,g['dhwCyclingLossKilowattHours']),('cycCombined',cyc,g['combinedCyclingLossKilowattHours']),('genAllocationH',total*(1-fW),g['heatingGenerationLossKilowattHours']),('genAllocationW',total*fW,g['dhwGenerationLossKilowattHours']),('burner',burn,x['heatingBoilerAuxiliaryKilowattHours']),('screw',feed,x['heatingBiomassFeedAuxiliaryKilowattHours']),('hydro',hydro,x['heatingHydronicDistributionAuxiliaryKilowattHours']),('storageAux',storage,x['dhwStorageAuxiliaryKilowattHours']),('dhwFuel',wf,cs[0]['energy'][i-1]),('dhwAux',wa,cs[1]['energy'][i-1]),('heatFuel',hf,cs[2]['energy'][i-1]),('heatAux',ha,cs[3]['energy'][i-1]),('HEB',heb,float(raw[k,i]['actual_heb_kwh'])),('conservation',v['conservation'][i-1],0),('DHWauxOwnership',v['auxOwnership'][i-1]['dhw'],0),('HauxOwnership',v['auxOwnership'][i-1]['heating'],0)]:ck(mode,k,i,n,lhs,rhs)
                target=float(raw[k,i]['expected_heb_kwh']);actual=float(raw[k,i]['actual_heb_kwh']);res=actual-target;qmonth.append(res)
                months.append(dict(mode=mode,case=k,table=table,climate=climate,month=i,publishedHEB=target,compiledHEB=actual,residual=res,displayPass=abs(res)<=.005,sharedCycling=shared,boundedAux=bounded,bridgeMinutes=bridge,cyclingFactorH=fh,cyclingFactorDHW=fw,principalLoss=principal,combinedCyclingLoss=cyc,requiredH=h,requiredDHW=w,runtimeHours=runtime,burnerHours=burnerHours,availableHours=hrs,burnerAux=burn,screwAux=feed,heatingFuel=hf,dhwFuel=wf,heatingAux=ha,dhwAux=wa,sourceAdmission=False))
            passby=[]
            for edition,ref in refs.items():
                ht=a.TABLES[table]+int(site);page,target=ref[ht]
                for z,comp in enumerate(cs):
                    energy=comp['annualKWh'];fs=a.FACTORS[comp['carrier']];lo,hi=a.bounds(target,z,fs,area);ok=lo<=energy<=hi
                    intervals.append(dict(mode=mode,case=k,table=table,climate=climate,edition=edition,h5050Table=ht,page=page,component=comp['name'],energy=energy,lower=lo,upper=hi,intervalPass=ok))
                    if edition==2025:passby.append(ok);percomp[comp['name']]+=int(ok)
                    for metric,field,f,row in zip(a.METRICS,a.FIELDS,fs,target):
                        val=energy*f/area;ck(mode,k,0,metric+'_'+comp['name'],val,comp[field]);ok2=abs(val-row[z])<=.005
                        indicators.append(dict(mode=mode,case=k,edition=edition,component=comp['name'],indicator=metric,calculated=val,published=row[z],passRounded=ok2))
                        if edition==2025:splitpass+=int(ok2)
                for idx,row in enumerate(target):
                    val=sum(comp['annualKWh']*a.FACTORS[comp['carrier']][idx] for comp in cs)/area
                    if edition==2025:aggpass+=int(abs(val-row[4])<=.005)
            full=strict(c);joint=full and all(passby);count+=int(full);selectedJoint+=int(shared and joint)
            annual.append(dict(mode=mode,case=k,table=table,climate=climate,sharedCycling=shared,boundedAux=bounded,cappedBurnerMonths=caps,monthlyPassCount=sum(abs(x)<=.005 for x in qmonth),maximumMonthlyAbsResidual=max(map(abs,qmonth)),annualSpecificActual=float(c['actual_annual_specific']),annualSpecificReference=float(c['official_annual_specific']),annualSpecificDelta=float(c['annual_delta']),completeNumerical=full,dhwFuelPass=passby[0],dhwAuxPass=passby[1],heatingFuelPass=passby[2],heatingAuxPass=passby[3],jointPass=joint,sourceAdmission=False))
        summary[mode]=dict(scope=len(keys),strictCompleteAll113=sum(map(strict,cases.values())),strictCompleteBoilers=count,jointSelected=selectedJoint,componentIntervals2025=percomp,serviceIndicators2025=splitpass,aggregateIndicators2025=aggpass,sourceExactPassCount=a.load(E/mode/'H5056_2_FINAL_RECERTIFICATION_113.json')['sourceExactPassCount'])
    assert summary['b8b']['strictCompleteAll113']==16 and summary['b8c']['strictCompleteAll113']==32 and summary['b8c-extended']['strictCompleteAll113']==36
    assert summary['b8c']['jointSelected']==16 and summary['b8c-extended']['jointSelected']==20
    assert summary['b8c-extended']['componentIntervals2025']==dict(zip(a.NAMES,(20,28,20,20)))
    for name,rows in [('monthly_comparison',months),('annual_comparison',annual),('independent_checks',checks),('h5050_component_intervals',intervals),('h5050_service_indicators',indicators),('parent_receipt_regression',regress),('case_regression',regcases)]:a.write(E/(name+'.csv'),rows)
    result=dict(release='WP23_R7H6E5D5B8C',statutoryAdmission=False,modes=summary,sourceHashes=hashes,oracleHashes={'H5056':sha(p56),'H5050':sha(p50)},h5050EditionTablePairs=len(refs[2025]),independentChecks=len(checks),maximumAbsArithmeticDifference=max(x['absError'] for x in checks),inheritedReceiptComparisons=len(regress),newMonthlyStrictPass=sum(x['displayPass'] for x in months if x['mode']=='b8c-extended' and x['sharedCycling']),newMonthlyTotal=sum(x['mode']=='b8c-extended' and x['sharedCycling'] for x in months),newMaximumMonthlyResidual=max(abs(x['residual']) for x in months if x['mode']=='b8c-extended' and x['sharedCycling']),cappedBurnerMonths=sum(x['cappedBurnerMonths'] for x in annual if x['mode']=='b8c-extended'))
    assert result['newMonthlyStrictPass']==result['newMonthlyTotal']==240
    (E/'summary.json').write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result,indent=2))
if __name__=='__main__':main()
