#!/usr/bin/env python3
"""Guarded boiler auxiliary differential + independent mean-unit thermal boundary.
All reference values are comparison-only; local pipe omissions and screw factor are
explicit non-posting negative controls, never inputs to the compiled route.
"""
import argparse,csv,json,math,hashlib
from pathlib import Path
import AUDIT_WP23_R7H6_E5D5B8A as a
import AUDIT_WP23_R7H6_E5D5B7E as e
import AUDIT_WP23_R7H6_E5D5B7B as b

def trace(p,name):return {x['id']:x['data'] for x in a.load(p/name)}
def main():
    p=argparse.ArgumentParser();p.add_argument('evidence',type=Path);p.add_argument('sources',type=Path);p.add_argument('parent',type=Path);args=p.parse_args();E,P=args.evidence,args.parent
    old=trace(P/'full','service-balance-trace.json');new=trace(E/'b8b','service-balance-trace.json');j=trace(E/'b8b','b5-boundary-trace.json');oj=trace(P/'full','b5-boundary-trace.json')
    selected={k for k,x in j.items() if 'b8ABoiler' in x};assert len(selected)==28
    assert {k:x['h5050JointReference'] for k,x in j.items() if 'h5050JointReference' in x}=={k:x['h5050JointReference'] for k,x in oj.items() if 'h5050JointReference' in x}
    for name in ('H5056_2_FINAL_RECERTIFICATION_113.csv','H5056_2_MONTHLY_1356.csv'):
        o=a.csvrows(P/'full'/name);n=a.csvrows(E/'b8b'/name);assert len(o)==len(n)
        assert [x for x in o if x['id'] not in selected]==[x for x in n if x['id'] not in selected],name
    for mode in ('default','full'):
        for f in (P/mode).iterdir():
            if not f.is_file():continue
            g=E/mode/f.name
            if f.suffix=='.json' and f.name.startswith('H5056_2_FINAL'):
                x,y=map(a.load,(f,g));x.pop('generatedUtc');y.pop('generatedUtc');assert x==y
            else:assert f.read_bytes()==g.read_bytes(),(mode,f.name)
    refs={y:a.read_tables(args.sources/fn) for y,fn in [(2025,'OENORM_H_5050-2_2025_10_15_de.pdf'),(2026,'OENORM_H_5050-2_2026_11_01_de.pdf')]};assert {k:v[1] for k,v in refs[2025].items()}=={k:v[1] for k,v in refs[2026].items()}
    raw={(x['id'],int(x['month'])):x for x in a.csvrows(E/'b8b'/'H5056_2_MONTHLY_1356.csv')};case={x['id']:x for x in a.csvrows(E/'b8b'/'H5056_2_FINAL_RECERTIFICATION_113.csv')};assert len(case)==113 and sum(bool(x['actual_annual_specific']) for x in case.values())==98
    rows=[];annual=[];checks=[];intervals=[];splits=[];aggs=[];screw=[];annex=[];annexannual=[]
    def ck(k,i,n,x,y):
        d=abs(x-y);assert math.isfinite(d) and d<=1e-7*max(1,abs(x),abs(y)),(k,i,n,x,y);checks.append(dict(case=k,month=i,quantity=n,independent=x,compiled=y,absoluteError=d))
    for k in sorted(selected):
        t=int(case[k]['table']);site=case[k]['semantic_case']=='REAL_SITE';climate='SK' if site else 'RK';o=old[k];n=new[k];v=j[k]['b8ABoiler'];cs=v['components'];area=v['grossArea'];units,power,coeff,ho,fuel,store,conditioned,fanFactor,screwFactor=a.EQUIPMENT[t];bf=.8*area/units
        assert not n['auxiliarySourceClosed'] and not v['statutoryAdmission'];assert units==v['generatorUnits']
        before=oj[k]['b8ABoiler']['components'];res=[];bio=0
        for i,(m,om) in enumerate(zip(n['months'],o['months'])):
            x=m['auxiliary'];ox=om['auxiliary'];b0=m['balance'];qh=b0['requiredHeating'];qw=b0['requiredDhw'];q=qh+qw;runtime=q/(units*power)
            storage=.001*(44+.076*bf)*2.5*b0['usefulDhw']/power if store else 0
            # Eq.38 excludes storage charging auxiliary and the Eq.240/225 recovery diagnostics are not Eq.38 inputs.
            dhw=b0['usefulDhw']+m['dhwEmission']+m['dhwDistribution']+m['dhwStorage']-.5*(x['dhwDistributionAuxiliaryKilowattHours']+x['dhwHeatExchangerAuxiliaryKilowattHours'])
            hydro=x['heatingPumpPowerKilowatts']*runtime;burn=1.5*fanFactor*q;feed=1.5*screwFactor*q;fan=m['auxHeating']-x['heatingTotalAuxiliaryKilowattHours'];oldFan=om['auxHeating']-ox['heatingTotalAuxiliaryKilowattHours'];newW=storage+x['dhwDistributionAuxiliaryKilowattHours'];newH=hydro+burn+feed+fan;bio+=feed
            heatingFuel=qh+m['generation']['heatingGenerationLossKilowattHours'];dhwFuel=qw+m['generation']['dhwGenerationLossKilowattHours']
            qloss=max(0,b0['signedHeatTransfer']*b0['heatingFraction']);gains=max(0,b0['baseGains']*b0['heatingFraction'])+m['recoverableHeating']+b0['finalDhwRecovery'];util=b.eta(gains/qloss,b0['numericalParameter']) if qloss else 0
            calculatedH=max(0,qloss+m['heatingEmission']+m['heatingDistribution']+m['heatingStorage']-util*gains)
            for name,lhs,rhs in [('requiredDhw_Eq38',dhw,qw),('requiredH_Eq74',calculatedH,qh),('combinedRuntime',runtime,x['combinedGeneratorRuntimeHours']),('storagePump',storage,x['dhwStorageAuxiliaryKilowattHours']),('hydronicPump',hydro,x['heatingHydronicDistributionAuxiliaryKilowattHours']),('burner',burn,x['heatingBoilerAuxiliaryKilowattHours']),('screw',feed,x['heatingBiomassFeedAuxiliaryKilowattHours']),('separateDhwGenerator',0,x['dhwBoilerAuxiliaryKilowattHours']+x['dhwBiomassFeedAuxiliaryKilowattHours']+x['dhwOilPreheatingAuxiliaryKilowattHours']),('dhwAux',newW,cs[1]['energy'][i]),('heatingAux',newH,cs[3]['energy'][i]),('heatingFuel',heatingFuel,cs[2]['energy'][i]),('dhwFuel',dhwFuel,cs[0]['energy'][i]),('conservation',heatingFuel+dhwFuel+newW+newH,m['heb']),('DHWRecoveryDiagnostic',.5*newW,x['dhwPumpRecoveredHeatKilowattHours']),('heatingRecoveryDiagnostic',.5*hydro,x['heatingPumpRecoveredHeatKilowattHours']),('unchangedHeatingRequirement',qh,om['balance']['requiredHeating']),('unchangedDhwRequirement',qw,om['balance']['requiredDhw']),('unchangedHeatingFuel',cs[2]['energy'][i],before[2]['energy'][i]),('unchangedDhwFuel',cs[0]['energy'][i],before[0]['energy'][i]),('unchangedFan',fan,oldFan),('ledgerDHW',v['auxOwnership'][i]['dhw'],0),('ledgerHeating',v['auxOwnership'][i]['heating'],0)]:ck(k,i+1,name,lhs,rhs)
            ref=float(raw[k,i+1]['expected_heb_kwh']);actual=m['heb'];res.append(actual-ref);rows.append(dict(case=k,table=t,climate=climate,month=i+1,referenceHEB=ref,parentHEB=om['heb'],compiledHEB=actual,residual=actual-ref,monthlyPass=abs(actual-ref)<=a.TOL,requiredH=qh,requiredDHW=qw,storagePump=storage,sharedHydro=hydro,burner=burn,screw=feed,fan=fan,heatingFuel=heatingFuel,dhwFuel=dhwFuel,heatingAux=newH,dhwAux=newW,sourceAdmission=False))
        passby=[]
        for edition,rr in refs.items():
            table=a.TABLES[t]+int(site);page,target=rr[table]
            for z,c in enumerate(cs):
                fs=a.FACTORS[c['carrier']];lo,hi=a.bounds(target,z,fs,area);energy=c['annualKWh'];ok=lo<=energy<=hi
                intervals.append(dict(case=k,table=t,climate=climate,edition=edition,h5050Table=table,page=page,component=c['name'],energy=energy,lower=lo,upper=hi,intervalPass=ok))
                if edition==2025:passby.append(ok)
                for metric,field,f,row in zip(a.METRICS,a.FIELDS,fs,target):
                    value=energy*f/area;ck(k,0,metric+'_'+c['name'],value,c[field]);splits.append(dict(case=k,edition=edition,component=c['name'],metric=metric,calculated=value,reference=row[z],passRounded=abs(value-row[z])<=a.TOL))
                if edition==2025 and z==3 and screwFactor:
                    candidate=energy-bio/3; screw.append(dict(case=k,table=t,climate=climate,literalFactor=1.5,negativeControlFactor=1,compiled=energy,negativeControl=candidate,lower=lo,upper=hi,compiledPass=ok,negativeControlPass=lo<=candidate<=hi,sourceConflict=True))
            for metric,field,row in zip(a.METRICS,a.FIELDS,target):
                value=sum(c[field] for c in cs);aggs.append(dict(case=k,edition=edition,metric=metric,calculated=value,reference=row[4],passRounded=abs(value-row[4])<=a.TOL))
        specific=float(case[k]['actual_annual_specific']);refspec=float(case[k]['official_annual_specific']);annual.append(dict(case=k,table=t,climate=climate,calculatedSpecific=specific,publishedSpecific=refspec,passedMonths=sum(abs(x)<=a.TOL for x in res),maximumResidual=max(map(abs,res)),complete=abs(specific-refspec)<=a.TOL and max(map(abs,res))<=a.TOL,dhwHeatPass=passby[0],dhwAuxPass=passby[1],heatingHeatPass=passby[2],heatingAuxPass=passby[3]))
        if t not in (29,35):continue
        # Independent Table 15 mean dwelling. B8110 geometry/solar/climate from B7E independent source reconstruction;
        # B8110-6-2 Table 8 variant 2.2: eta=.50, n50=.60, duct f=.8 (fixture defaults), Eq.20/23.
        bgf,bfTotal,lt,lv,tau,_,temp,nat,gains=e.geometry(28,site);nUnits=36;bf=bfTotal/nUnits;bgfu=bgf/nUnits
        if t==35:
            lv=.34*bfTotal*2.6*((.38-.07*.6)*(1-.5*.8)+.07*.6);tau=20*(91.39*10.74*9.35)/(lt+lv)
        aa=1+tau/15;theta=23+37*(1-math.exp(-bf/1550));u=.0249*20+.344
        LhD=7.5+.048*bf;LhR=.10*bf;LhB=.70*bf;LwD=7+.013*bf;LwR=.05*bf;LwB=.20*bf
        gH=(LhD*1.2+LhR*1.1)*u;gB=LhB*.30*1.13;gW=(LwD*1.2+LwR*1.1)*u
        for mode,keepH,keepW in [('declared',True,True),('local_heating',False,True),('local_dhw',True,False),('local_both',False,False)]:
            hs=[];ws=[]
            for i,(te,d,g,m) in enumerate(zip(temp,b.DAYS,gains,n['months'])):
                hours=24*d;ambient=(20+te)/2;Q=(lt+lv)*(20-te)*hours/1000/nUnits;G=g/nUnits;we=.083*bf*hours/1000;wb=LwB*2.42*hours/1000;wu=gW*max(0,theta-ambient)*hours/1000*keepW;wr=we+wb;qw=28*bgfu*d/1000+we+wb+wu
                active=e.building_heating(Q,G+wr,aa)>1e-12;hd=d if active else 0;f=float(active);tl=20-(15+tau)*(G+wr)/((30+tau)*(lt+lv)/nUnits*.001*hours);load=max(0,(tl-te)/(tl-nat));mean=20+27.5*load**(1/1.3);he=1.13*bf*24*hd/1000;hc=gB*max(0,mean-20)*24*hd/1000;hu=gH*max(0,mean-ambient)*24*hd/1000*keepH;hr=he+hc;ql=max(0,Q*f);gg=G*f+wr+hr;eta=b.eta(gg/ql,aa) if ql else 0;qh=max(0,ql+he+hc+hu-eta*gg);hs.append(qh*nUnits);ws.append(qw*nUnits)
                if mode=='declared':
                    for name,v0,v1 in [('BGF',bgf,area),('LT',lt,m['transmissionConductance']),('LV',lv,m['ventilationConductance']),('a',aa,m['balance']['numericalParameter']),('days',hd,m['balance']['heatingDays']),('DHW emission',we*nUnits,m['dhwEmission']),('DHW branch',wb*nUnits,m['dhwBranch']),('DHW unconditioned',wu*nUnits,m['unconditionedDhwDistribution']),('DHW recovery',wr*nUnits,m['balance']['finalDhwRecovery']),('DHW required',qw*nUnits,m['balance']['requiredDhw']),('H emission',he*nUnits,m['heatingEmission']),('H distribution conditioned',hc*nUnits,m['circuit']['conditionedDistributionLossKilowattHours']),('H distribution', (hc+hu)*nUnits,m['heatingDistribution']),('H recoverable',hr*nUnits,m['recoverableHeating']),('H required',qh*nUnits,m['balance']['requiredHeating'])]:ck(k,i+1,'AnnexD_'+name,v0,v1)
                    if hd:ck(k,i+1,'AnnexD_circuitMean',mean,m['circuit']['meanHeatingCircuitTemperatureCelsius'])
                annex.append(dict(case=k,mode=mode,month=i+1,unitCount=nUnits,bgfUnit=bgfu,bfUnit=bf,heatingDays=hd,meanHeatingTemp=mean,meanDhwTemp=theta,heatingUnconditioned=hu*nUnits,heatingConditioned=hc*nUnits,dhwUnconditioned=wu*nUnits,dhwBranch=wb*nUnits,heatingRecovery=hr*nUnits,dhwRecovery=wr*nUnits,requiredH=qh*nUnits,requiredDhw=qw*nUnits,sourceAdmission=False,declaredTopology=mode=='declared'))
            target=refs[2025][a.TABLES[t]+int(site)][1];loH,hiH=a.bounds(target,2,a.FACTORS[cs[2]['carrier']],area);loW,hiW=a.bounds(target,0,a.FACTORS[cs[0]['carrier']],area)
            annexannual.append(dict(case=k,mode=mode,requiredHeating=sum(hs),referenceHeatingFuelUpper=hiH,heatingMinimumReduction=max(0,sum(hs)-hiH),requiredDHW=sum(ws),referenceDhwFuelUpper=hiW,dhwMinimumReduction=max(0,sum(ws)-hiW),sourceAdmission=False,declaredTopology=mode=='declared'))
    for name,data in [('monthly_comparison',rows),('annual_comparison',annual),('independent_checks',checks),('h5050_component_intervals',intervals),('h5050_split_comparison',splits),('h5050_aggregate_comparison',aggs),('pellet_screw_negative_control',screw),('annex_d_independent_monthly',annex),('annex_d_lower_bounds',annexannual)]:a.write(E/(name+'.csv'),data)
    sm=dict(compiledBoilerVectors=len(annual),monthlyComparisons=len(rows),monthlyPass=sum(x['monthlyPass'] for x in rows),completeBoilerVectors=sum(x['complete'] for x in annual),independentChecks=len(checks),maxArithmeticDelta=max(x['absoluteError'] for x in checks),dhwAuxIntervalsPassed=sum(x['dhwAuxPass'] for x in annual),heatingAuxIntervalsPassed=sum(x['heatingAuxPass'] for x in annual),dhwFuelIntervalsPassed=sum(x['dhwHeatPass'] for x in annual),heatingFuelIntervalsPassed=sum(x['heatingHeatPass'] for x in annual),h5050DistinctIndicatorPass=sum(x['passRounded'] for x in splits if x['edition']==2025),h5050AggregatePass=sum(x['passRounded'] for x in aggs if x['edition']==2025),screwNegativeControlIntervals=sum(x['negativeControlPass'] for x in screw),screwCases=len(screw),annexDDeclaredMonths=sum(x['declaredTopology'] for x in annex),annexDMonthlyAlternatives=len(annex),districtVectorsPreserved=16,unselectedVectors=85,statutoryAdmission=False)
    (E/'summary.json').write_text(json.dumps(sm,indent=2)+'\n');print(json.dumps(sm,indent=2))
if __name__=='__main__':main()
