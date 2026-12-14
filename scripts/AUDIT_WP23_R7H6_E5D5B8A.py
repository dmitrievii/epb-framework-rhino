#!/usr/bin/env python3
"""B8A: independent conditional boiler equations and H5050 service intervals.
Published references are comparison-only. No inverse value is a model input.
"""
import argparse, csv, hashlib, json, math, re, subprocess
from pathlib import Path
TOL=.005
TABLES={5:1,6:4,9:13,10:16,21:22,26:37,27:40,29:46,31:52,33:58,35:64,37:70,39:76,41:82}
METRICS=('PEB','PEB_nonrenewable','PEB_renewable','CO2eq')
FIELDS=('peb','pebNonrenewable','pebRenewable','cO2eq')
FACTOR_KEYS=('primaryTotal','primaryNonRenewable','primaryRenewable','carbonDioxideEquivalentGramsPerKilowattHour')
NAMES=('DHW_heat','DHW_electricity','heating_heat','heating_electricity')
MODES=('audit','fraction','full')
# H5056-1 Table 65 p98, Table 67 p99; H5056-2 Tables 1/2/12/15/19 (equipment).
# (unit count, rated kW, A..F, Ho/Hu, fuel cycling factor, has tank, conditioned, burner fan factor, screw factor)
EFH_P=(1,12,(77.4,4.6,74.6,5.4,3.2,.8),1.08,.5,True,False,.003,.04)
EFH_G=(1,24,(89,1,84,1,1.8,0),1.11,.25,False,True,.005,0)
MFH_P=(1,220,(100,1,98,1,1.2,.2),1.08,.5,True,False,.0015,.02)
MFH_G=(36,24,(89,1,84,1,1.8,0),1.11,.25,False,True,0,0)
MFH_C=(1,220,(100,1,106.7,1,1.2,.5),1.11,.25,True,False,.0025,0)
EQUIPMENT={**dict.fromkeys((5,9),EFH_P),**dict.fromkeys((6,10),EFH_G),**dict.fromkeys((21,27,33,39),MFH_P),**dict.fromkeys((29,35),MFH_G),**dict.fromkeys((26,31,37,41),MFH_C)}
FACTORS={'SolidBiogenic':(1.13,.10,1.03,.009),'GaseousFossil':(1.10,1.10,0,.201),'Electricity':(1.43,.43,1,.074)}

def read_tables(pdf):
    s=subprocess.check_output(['pdftotext','-layout',str(pdf),'-'],text=True);out={}
    for t,n0 in TABLES.items():
        for n in (n0,n0+1):
            pat=rf'Tabelle {n}\s+—\s+Ergebnisse';ms=list(re.finditer(pat,s));assert len(ms)==1,(n,len(ms));m=ms[0]
            end=re.search(r'Tabelle \d+\s+—\s+Ergebnisse|In Analogie|Spezifische Werte',s[m.end():]);assert end
            b=s[m.end():m.end()+end.start()];ns=[re.findall(r'(?<!\d)\d+,\d{2}(?!\d)',l) for l in b.splitlines()]
            rows=[[float(x.replace(',','.')) for x in v] for v in ns if len(v)==9];assert len(rows)==4,(n,rows)
            out[n]=(s[:m.start()].count('\f')+1,rows)
    return out

def load(p):return json.loads(p.read_text())
def csvrows(p):return list(csv.DictReader(p.open()))
def write(p,rows):
    assert rows,p
    with p.open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)

def loss(p,h,f,e100,e30,qbb,ho):
    # Eq.115/116 p58. Nonnegative loss and load cap as printed.
    bracket=((f-.3)/.7*(ho/e100-.3*ho/e30-.7)+.3*ho/e30-.3 if f>.3 else f*(ho/e30-1-qbb/.3)+qbb)
    return max(0,p*h*bracket)

def bounds(rows,col,fs,area):
    lo=0.;hi=math.inf
    for r,f in zip(rows,fs):
        if f==0:
            assert abs(r[col])<=TOL,(r,col)
        else:
            lo=max(lo,(r[col]-TOL)*area/f);hi=min(hi,(r[col]+TOL)*area/f)
    assert lo<=hi+1e-8,(col,lo,hi,rows)
    return lo,hi

def main():
    a=argparse.ArgumentParser();a.add_argument('evidence',type=Path);a.add_argument('sources',type=Path);a.add_argument('parent',type=Path);args=a.parse_args();E=args.evidence
    refs={};manifest=[]
    for y,name in [(2025,'OENORM_H_5050-2_2025_10_15_de.pdf'),(2026,'OENORM_H_5050-2_2026_11_01_de.pdf')]:
        p=args.sources/name;refs[y]=read_tables(p);manifest.append(dict(file=name,sha256=hashlib.sha256(p.read_bytes()).hexdigest(),role='service-separated reference indicators'))
    assert {k:v[1] for k,v in refs[2025].items()}=={k:v[1] for k,v in refs[2026].items()}
    for name in ['OENORM_H_5056-1_2025_10_15_de.pdf','OENORM_H_5056-2_2025_10_15_de.pdf','OENORM_B_8110-5_2025_10_15_de.pdf','OENORM_B_8110-6-2_2025_10_15_de.pdf','OENORM_H_5057-1_2025_10_15_de.pdf','OENORM_H_5050-1_2025_10_15_de.pdf']:
        p=args.sources/name;manifest.append(dict(file=name,sha256=hashlib.sha256(p.read_bytes()).hexdigest(),role='fixture and equation provenance'))
    monthly=[];annual=[];split=[];intervals=[];checks=[];aux=[];auxannual=[];annex=[];reg=[];thermal=[];aggregates=[]
    old={x['id']:x for x in csvrows(args.parent/'H5056_2_FINAL_RECERTIFICATION_113.csv')};oldm={ (x['id'],x['month']):x for x in csvrows(args.parent/'H5056_2_MONTHLY_1356.csv')}
    oldj={x['id']:x['data']['h5050JointReference'] for x in load(args.parent/'b5-boundary-trace.json') if 'h5050JointReference' in x['data']}
    for mode in MODES:
        folder=E/mode;cases={x['id']:x for x in csvrows(folder/'H5056_2_FINAL_RECERTIFICATION_113.csv')};assert len(cases)==113 and sum(bool(x['actual_annual_specific']) for x in cases.values())==98
        selected={k for k,x in cases.items() if int(x['table']) in TABLES and x['semantic_case'] in ('REAL_REFERENCE','REAL_SITE')};assert len(selected)==28
        joint={x['id']:x['data']['b8ABoiler'] for x in load(folder/'b5-boundary-trace.json') if 'b8ABoiler' in x['data']};assert set(joint)==selected
        newj={x['id']:x['data']['h5050JointReference'] for x in load(folder/'b5-boundary-trace.json') if 'h5050JointReference' in x['data']};assert newj==oldj and len(newj)==16
        trace={r['id']:r['data'] for r in load(folder/'service-balance-trace.json')};raw=csvrows(folder/'H5056_2_MONTHLY_1356.csv')
        for k in set(cases)-selected:assert cases[k]==old[k],(mode,k)
        for r in raw:
            if mode=='audit' or r['id'] not in selected:assert r==oldm[r['id'],r['month']],(mode,r['id'],r['month'])
        reg.append(dict(mode=mode,unselectedVectorsUnchanged=len(cases)-len(selected),districtJointReceiptsUnchanged=len(newj),auditAllMonthlyUnchanged=mode=='audit'))
        for k in sorted(selected):
            c=cases[k];table=int(c['table']);site=c['semantic_case']=='REAL_SITE';climate='SK' if site else 'RK';j=joint[k];t=trace[k];cs=j['components'];area=j['grossArea'];assert not j['statutoryAdmission'];assert [v['name'] for v in cs]==list(NAMES)
            units,p,coeff,ho,fuel,store,conditioned,fanFactor,screwFactor=EQUIPMENT[table];bf=.8*area/units;daily=21 if table<12 else 28;assert units==j['generatorUnits'];assert abs(bf*units-t['preBalance']['referenceFloorAreaSquareMetres'])<1e-7
            if units>1:
                ad=t['annexD'];assert ad['unitCount']==36 and ad['equipmentMultiplicity']==36;assert abs(ad['meanUnitGrossFloorAreaSquareMetres']*36-area)<1e-7
            else:assert t['annexD'] is None
            H=sum(m['balance']['requiredHeating'] for m in t['months']);hd=sum(m['balance']['heatingDays'] for m in t['months']);dhwP=.1*(bf/1000*daily/.036)**.7 if store else daily*bf*6/1000
            A,B,C,D,F0,F1=coeff;lg=math.log10(max(10,min(400,p)));eta100=(A+B*lg)/100;eta30=(C+D*lg)/100;test=(F0-F1*lg)/100;hfeh=min(.5,150/(1.25*bf)**.9)
            refs25=refs[2025][TABLES[table]+int(site)][1];rrows=sorted([r for r in raw if r['id']==k],key=lambda r:int(r['month']));assert len(rrows)==12
            totals={n:[0.]*4 for n in ['original','storage_combined_rating','shared_generator','shared_hydronic','all_shared']};errors={n:[] for n in totals}
            original_err=[]
            def check(i,n,x,y):
                delta=abs(x-y);assert math.isfinite(delta) and delta<=1e-7*max(1,abs(x),abs(y)),(mode,k,i,n,x,y);checks.append(dict(mode=mode,case=k,month=i,quantity=n,independent=x,compiled=y,absoluteError=delta))
            for i,(r,m) in enumerate(zip(rrows,t['months'])):
                g=m['generation'];b=m['balance'];x=m['auxiliary'];vals=[v['energy'][i] for v in cs];qH=b['requiredHeating'];qW=b['requiredDhw'];q=qH+qW;d=m['period']['calendarDays'];outdoor=m['period']['monthlyMeanOutdoorTemperatureCelsius'];hours=24*d;share=qW/q if q>0 else 0
                room=20 if conditioned else (20+outdoor)/2
                # The storage-free temperature is an inherited Eq48 analogy, not closed Eq114 input.
                twTemp=(55 if table<12 else 60) if store else 23+37*(1-math.exp(-bf/1550));theta=max(40,m['circuit']['meanHeatingCircuitTemperatureCelsius']+(twTemp-m['circuit']['meanHeatingCircuitTemperatureCelsius'])*share)
                qbb=max(0,test*(theta-room)/50);runtime=q/(units*p);loadf=min(1,runtime/hours);standby=max(0,hours-runtime)
                volume=max(175,1.75*bf) if store else 0;bridge=volume*7*60/(dhwP*860);low=min(.8,5/(1.25*bf)**.35);twfeh=0 if bridge>20 else low*(20-bridge)/15 if bridge>=5 else low
                cycH=fuel*.5*hfeh*(b['heatingDays']/hd if hd else 0)*H;cycW=fuel*.5*twfeh*qW;cyc=.6*(cycH+cycW);principal=units*loss(p,hours,loadf,eta100,eta30,qbb,ho);gen=principal+cyc
                for name,lhs,rhs in [('Qkom',q,g['requiredCombinedKilowattHours']),('share_DHW',share,g['dhwShare']),('rated_power',p,g['nominalPowerPerSystemKilowatts']),('P_DHW',dhwP,g['dhwNominalPowerPerSystemKilowatts']),('volume',volume,g['dhwCyclingStorageVolumePerSystemLitres']),('bridge',bridge,g['dhwStorageBridgeMinutes']),('cycling_factor',twfeh,g['dhwCyclingFactor']),('eta100',eta100,g['eta100']),('eta30',eta30,g['eta30']),('availableHours',hours,g['availableHours']),('runtime_per_unit',runtime,g['runtimeHours']),('standby_per_unit',standby,g['standbyHours']),('load',loadf,g['loadFactor']),('theta_DHW',twTemp,g['dhwTemperatureBasisCelsius']),('theta_room',room,g['generatorRoomTemperatureCelsius']),('theta_boiler',theta,g['combinedBoilerMeanTemperatureCelsius']),('qbb',qbb,g['standbyLossFraction']),('principal',principal,g['boilerOrHeatExchangerLossKilowattHours']),('cycH',cycH,g['heatingCyclingLossKilowattHours']),('cycDHW',cycW,g['dhwCyclingLossKilowattHours']),('cycCombined',cyc,g['combinedCyclingLossKilowattHours']),('generationLossH',gen*(1-share),g['heatingGenerationLossKilowattHours']),('generationLossDHW',gen*share,g['dhwGenerationLossKilowattHours']),('heatingFuel',qH+gen*(1-share),vals[2]),('dhwFuel',qW+gen*share,vals[0]),('HEB',sum(vals),float(r['actual_heb_kwh'])),('auxH',vals[3],m['auxHeating']),('auxDHW',vals[1],m['auxDhw'])]:check(i+1,name,lhs,rhs)
                if units>1:
                    ad=t['annexD'];month=list(ad['meanUnitDhwDemand'])[i];check(i+1,'AnnexD usefulDHW',ad['meanUnitDhwDemand'][month]*units,ad['wholeBuildingDhwDemand'][month]);check(i+1,'AnnexD HEB scaling',ad['meanUnitHeatingEnergyDemand'][month]*units,ad['aggregatedHeatingEnergyDemand'][month]);annex.append(dict(mode=mode,case=k,month=i+1,units=units,bgfPerUnit=area/units,bfPerUnit=bf,powerPerUnitKW=p,combinedRequiredKWh=q,perUnitRuntimeHours=runtime,principalLossKWh=principal,combinedCyclingKWh=cyc,heatingRequiredKWh=qH,dhwRequiredKWh=qW,heatingFuelKWh=vals[2],dhwFuelKWh=vals[0]))
                ref=float(r['expected_heb_kwh']);act=float(r['actual_heb_kwh']);err=act-ref;original_err.append(err)
                monthly.append(dict(mode=mode,case=k,table=table,climate=climate,month=i+1,publishedHEB=ref,compiledHEB=act,residual=err,passMonth=abs(err)<=TOL,heatingRequiredKWh=qH,dhwRequiredKWh=qW,principalKWh=principal,cyclingKWh=cyc,**dict(zip(NAMES,vals))))
                # Forward FIXED-INPUT alternatives, non-posting. Storage charging uses Pkom instead of the default PTW; no loss equation changed.
                # Eq.228 power substitution is an interpretation, not the literal PTW,KN default.
                twstore=x['dhwStorageAuxiliaryKilowattHours'];newStore=(.001*(44+.076*bf))*2.5*b['usefulDhw']/p if store else 0
                dhwgen=x['dhwBoilerAuxiliaryKilowattHours']+x['dhwBiomassFeedAuxiliaryKilowattHours']+x['dhwOilPreheatingAuxiliaryKilowattHours'];oldGen=x['heatingBoilerAuxiliaryKilowattHours']+x['heatingBiomassFeedAuxiliaryKilowattHours']+x['heatingOilPreheatingAuxiliaryKilowattHours'];newGen=1.5*(fanFactor+screwFactor)*q
                oldHydro=x['heatingHydronicDistributionAuxiliaryKilowattHours'];newHydro=x['heatingPumpPowerKilowatts']*runtime # aggregate pump power, per-unit synchronized equivalent runtime
                opts={'original':vals,'storage_combined_rating':[vals[0],vals[1]-twstore+newStore,vals[2],vals[3]],'shared_generator':[vals[0],vals[1]-dhwgen,vals[2],vals[3]-oldGen+newGen],'shared_hydronic':[vals[0],vals[1],vals[2],vals[3]-oldHydro+newHydro],'all_shared':[vals[0],vals[1]-twstore+newStore-dhwgen,vals[2],vals[3]-oldGen+newGen-oldHydro+newHydro]}
                for name,v in opts.items():
                    for z in range(4):totals[name][z]+=v[z]
                    e=sum(v)-ref;errors[name].append(e)
                    aux.append(dict(mode=mode,case=k,month=i+1,alternative=name,sourceAdmission=False,fullyRecoupled=False,storagePumpOriginalKWh=twstore,storagePumpCombinedRatingKWh=newStore,generatorDhwOriginalKWh=dhwgen,heatingGeneratorOriginalKWh=oldGen,combinedGeneratorAuxKWh=newGen,hydronicOriginalKWh=oldHydro,hydronicCombinedKWh=newHydro,**dict(zip(NAMES,v)),HEB=sum(v),referenceHEB=ref,residual=e,passMonth=abs(e)<=TOL))
            for edition,tbs in refs.items():
                n=TABLES[table]+int(site);page,rows=tbs[n]
                for ci,co in enumerate(cs):
                    fs=FACTORS[co['carrier']];lo,hi=bounds(rows,ci,fs,area);energy=co['annualKWh'];check(0,'annual_'+co['name'],sum(co['energy']),energy)
                    intervals.append(dict(mode=mode,case=k,table=table,climate=climate,edition=edition,h5050Table=n,page=page,component=co['name'],carrier=co['carrier'],calculatedKWh=energy,lowerKWh=lo,upperKWh=hi,intervalPass=lo<=energy<=hi,requiredChangeLowerKWh=lo-energy,requiredChangeUpperKWh=hi-energy))
                    if ci in (0,2) and edition==2025:
                        required=sum(m['balance']['requiredDhw' if ci==0 else 'requiredHeating'] for m in t['months']);thermal.append(dict(mode=mode,case=k,table=table,climate=climate,component=co['name'],requiredBeforeGenerationKWh=required,referenceFuelLowerKWh=lo,referenceFuelUpperKWh=hi,minimumRequiredInputReductionKWh=max(0,required-hi),nonnegativeGenerationLossFeasible=required<=hi,referenceCompatibleGenerationLossLowerKWh=lo-required,referenceCompatibleGenerationLossUpperKWh=hi-required))
                    for mi,(metric,field,f,row) in enumerate(zip(METRICS,FIELDS,fs,rows)):
                        v=energy*f/area;check(0,'conversion_'+co['name']+'_'+metric,v,co[field]);target=row[ci];split.append(dict(mode=mode,case=k,edition=edition,h5050Table=n,page=page,component=co['name'],metric=metric,calculated=v,published=target,delta=v-target,passRounded=abs(v-target)<=TOL))
                for mi,(metric,field,row) in enumerate(zip(METRICS,FIELDS,rows)):
                    v=sum(co[field] for co in cs);target=row[4];aggregates.append(dict(mode=mode,case=k,edition=edition,metric=metric,calculated=v,published=target,delta=v-target,passRounded=abs(v-target)<=TOL))
            for name,v in totals.items():
                passes=[]
                for ci,(energy,co) in enumerate(zip(v,cs)):
                    lo,hi=bounds(refs25,ci,FACTORS[co['carrier']],area);passes.append(lo<=energy<=hi)
                auxannual.append(dict(mode=mode,case=k,table=table,climate=climate,alternative=name,**dict(zip(NAMES,v)),dhwFuelIntervalPass=passes[0],dhwAuxIntervalPass=passes[1],heatingFuelIntervalPass=passes[2],heatingAuxIntervalPass=passes[3],passedMonths=sum(abs(e)<=TOL for e in errors[name]),maximumMonthlyResidual=max(map(abs,errors[name])),sourceAdmission=False,fullyRecoupled=False))
            av=float(c['actual_annual_specific']);ref=float(c['official_annual_specific']);annual.append(dict(mode=mode,case=k,table=table,climate=climate,calculatedSpecificHEB=av,publishedSpecificHEB=ref,residual=av-ref,passedMonths=sum(abs(e)<=TOL for e in original_err),maximumMonthlyResidual=max(map(abs,original_err)),completeNumericalPass=abs(av-ref)<=TOL and max(map(abs,original_err))<=TOL,sourceAdmission=False))
    for name,rows in [('monthly_comparison',monthly),('annual_comparison',annual),('h5050_split_comparison',split),('h5050_aggregate_comparison',aggregates),('h5050_component_intervals',intervals),('independent_generation_checks',checks),('auxiliary_discriminators',aux),('auxiliary_annual',auxannual),('annex_d_receipts',annex),('thermal_lower_bounds',thermal),('scope_regression',reg),('source_manifest',manifest)]:write(E/(name+'.csv'),rows)
    summ=dict(statutoryAdmission=False,compiledModes=3,boilerVectorsPerMode=28,boilerMonthlyComparisons=len(monthly),completeBoilerVectorsByMode={m:sum(r['completeNumericalPass'] for r in annual if r['mode']==m) for m in MODES},independentChecks=len(checks),maximumCheckError=max(r['absoluteError'] for r in checks),preservedDistrictVectors=16,unselectedVectors=85,fullH5050ComponentIntervalsPassed=sum(r['intervalPass'] for r in intervals if r['mode']=='full' and r['edition']==2025),fullH5050DistinctIndicatorPass=sum(r['passRounded'] for r in split if r['mode']=='full' and r['edition']==2025),fullH5050AggregatePass=sum(r['passRounded'] for r in aggregates if r['mode']=='full' and r['edition']==2025),fullThermalImpossible=[r for r in thermal if r['mode']=='full' and not r['nonnegativeGenerationLossFeasible']],fixedInputDiscriminatorMonthlyCount=len(aux),fixedInputDiscriminatorSummary={n:{'dhwAuxIntervalsPassed':sum(r['dhwAuxIntervalPass'] for r in auxannual if r['mode']=='full' and r['alternative']==n),'heatingAuxIntervalsPassed':sum(r['heatingAuxIntervalPass'] for r in auxannual if r['mode']=='full' and r['alternative']==n),'monthlyPass':sum(r['passedMonths'] for r in auxannual if r['mode']=='full' and r['alternative']==n)} for n in totals})
    (E/'summary.json').write_text(json.dumps(summ,indent=2)+'\n');print(json.dumps(summ,indent=2))
if __name__=='__main__':main()
