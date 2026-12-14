#!/usr/bin/env python3
"""Independent arithmetic replay; no oracle values enter candidate calculations."""
import calendar,csv,json,math,sys
from pathlib import Path
runs,baseline,out=map(Path,sys.argv[1:4]);out.mkdir(parents=True,exist_ok=True)
months=[calendar.month_name[m].lower() for m in range(1,13)]
modes=['printed','recovery-feedback','x-base-days','x-base-days-feedback','x-fan-actual','x-fan-reference','x-fan-reference-feedback']
reference={25:[93105.66,72182.15,57265.01,29963.57,7602.62,0,0,0,5253.06,33111.81,61276.30,84550.86],30:[12874.32,8675.73,4464.16,326.81,0,0,0,0,0,750.64,6484.30,11275.50],36:[8783.72,5413.16,1891.07,26.41,0,0,0,0,0,99.09,3698.26,7545.56]}
counts={}; ledger=[]; annual=[]; controls={}; summer=[]; feedback=[]
def check(name,c,ctx=''):
    if not c:raise AssertionError((name,ctx))
    counts[name]=counts.get(name,0)+1
def eq(name,a,b,tol=1e-7):check(name,math.isclose(a,b,abs_tol=tol,rel_tol=1e-12),(a,b))
def v(o,k,i):return o[k][months[i]]
def eta(g,a):return a/(a+1) if abs(g-1)<1e-12 else (1-g**a)/(1-g**(a+1))
def qh(loss,gain,a):
    if loss<=0:return 0
    if gain<=0:return loss
    if gain/loss>2:return 0
    return max(0,loss-eta(gain/loss,a)*gain)
def dump(name,rows):
    with (out/name).open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def load(mode):return {x['id']:x for x in json.loads((runs/mode/'service-balance-trace.json').read_text()) if x['table'] in reference}
base=load('printed'); replays={m:load(m) for m in modes}
for mode in ['printed','recovery-feedback']:
    for name in ['H5056_2_MONTHLY_1356.csv','H5056_2_FINAL_RECERTIFICATION_113.csv']:
        a=(runs/mode/name).read_bytes(); b=(baseline/mode/name).read_bytes(); check('B12W baseline CSV byte identity',a==b,(mode,name))
for mode,data in replays.items():
    targets={(r['id'],int(r['month'])):float(r['expected_heb_kwh']) for r in csv.DictReader((runs/mode/'H5056_2_MONTHLY_1356.csv').open())}
    for ident,x in data.items():
        t=x['table']; d=x['data']; z=d['zone']; p=z['heatingPeriod']['months']; l=z['ledger']; agg=z['annexDAggregation']; n=agg['unitCount']; bf=agg['wholeBuildingReferenceFloorAreaSquareMetres']; area=d['area']; fan=d.get('b12XFan'); local=[]
        check('diagnostic admission held',not d['statutoryAdmission'] and not z['completeHeatingEnergyDemandCalculated'] and not z['validationCaseNumericallyAccepted']);eq('Annex D units',n,36);eq('reference area',bf,.8*area)
        raw=[(m['baseHeatGainsHeatingKilowattHours']+m['recoverableDhwLossesKilowattHours'])/m['heatTransferHeatingKilowattHours'] for m in p]
        resolved=[a if a>=0 else next(raw[(i+j)%12] for j in range(1,13) if raw[(i+j)%12]>0) for i,a in enumerate(raw)]
        if fan:
            r=fan['reference']; expected_days=[]
            eq('fan source volume',fan['volume'],6124.738464);eq('fan profile ACH',fan['ach'],.38);eq('fan Table 2 supply SFP',fan['supplySfp'],1250);eq('fan Table 2 extract SFP',fan['extractSfp'],1250);check('explicit conditional fan hours',fan['dailyHours']==24 and fan['profileHours'] is None and not fan['sourceAdmission']);check('single ventilation owner',sum(f['use']=='Ventilation' and f['carrier']=='Electricity' for f in d['flows'])==1)
            for i,(L,G,A) in enumerate(zip(r['heatTransferKWh'],r['gainsKWh'],r['numericalParameterHeating'])):
                Q=qh(L,G,A);eq('independent reference ventilation heating demand',Q,r['heatingDemandKWh'][i]);day=calendar.monthrange(2025,i+1)[1] if Q>1e-12 else 0;eq('reference calendar days',day,r['calendarHeatingDays'][i]);expected_days.append(day)
                if 'REAL_REFERENCE' in ident:
                    eq('original B8110 Table 11 Fall 2',round(Q,2),reference[30][i],1e-8);controls['refvent:'+str(i+1)]=dict(control='B8110-6-2 Table 11 Fall 2',month=i+1,source=reference[30][i],calculated=Q)
        for i,m in enumerate(p):
            s=z['finalBalance']['serviceBalanceMonths'][i]; a=z['auxiliaryEnergy']['months'][i]; dist=z['heatingDistribution']['months'][i]; pa=dist['pipeAudit']; gen=z['heatingGeneration']['months'][i]; day=calendar.monthrange(2025,i+1)[1]; L=m['heatTransferHeatingKilowattHours']; G=m['baseHeatGainsHeatingKilowattHours']; R=m['recoverableDhwLossesKilowattHours']; A=m['numericalParameterHeating']; q0=qh(L,G,A); q1=qh(L,G+R,A)
            eq('Eq60 numerical parameter',A,1+m['timeConstantHeatingHours']/15);eq('Eq61 raw gamma',raw[i],m['rawGammaH']);eq('negative gamma replacement',resolved[i],m['resolvedGammaH']);lim=(A+1)/A;eq('Eq60 gamma limit',lim,m['gammaLimit']);g=resolved[i];begin=(resolved[(i-1)%12]+g)/2;end=(g+resolved[(i+1)%12])/2;g1=min(begin,end);g2=max(begin,end);eq('gamma beginning',begin,m['gammaAtMonthBeginning']);eq('gamma end',end,m['gammaAtMonthEnd']); f=1 if g2<lim else 0 if g1>lim else .5*(lim-g1)/(g-g1) if g>lim else .5+.5*(lim-g)/(g2-g);eq('Eq62–63 fH',f,m['heatingFraction']);eq('fraction posting',f,s['heatingFraction']);
            hd=day if (q0 if mode.startswith('x-base-days') else q1)>1e-12 else 0;eq('Eq59 selected calendar',hd,m['heatingDays']);eq('calendar posting',hd,s['heatingDays']);eq('Eq18–27 or Eq48–57 demand receipt',q0 if mode.startswith('x-base-days') else q1,m['usefulHeatingDemandForMonthStateKilowattHours']);eq('adjusted thermal demand',q1,v(z,'usefulSpaceHeatingDemandKilowattHours',i));
            if mode=='printed' and 'REAL_REFERENCE' in ident:
                eq('original B8110 Tables 9–11 Fall 1',round(q0,2),reference[t][i],1e-8);controls[ident+':'+str(i+1)]=dict(control='B8110-6-2 Table '+str({25:9,30:10,36:11}[t])+' Fall 1',month=i+1,source=reference[t][i],calculated=q0)
            em=(.88+.25+0)*bf*24*hd/1000;eq('Eq64–65 emitter thermal losses',em,v(l,'heatingEmissionLosses',i));eq('Eq66 heating pipe losses',(pa['conditionedPipePowerWatts']+pa['unconditionedPipePowerWatts'])*hd*pa['dailyOperatingHours']/1000,dist['totalDistributionLossKilowattHours']);eq('Eq241 radiator no fan-coil',0,a['heatingEmissionAuxiliaryKilowattHours']);eq('Eq243 per-unit thermal rating runtime',s['requiredHeating']/n/a['heatingRuntimePowerTotalKilowatts'],a['heatingRuntimeHours']);eq('Eq243 pump electricity',a['heatingRuntimeHours']*a['heatingPumpPowerKilowatts'],a['heatingHydronicDistributionAuxiliaryKilowattHours']);
            heb=v(z,'heatingEnergyDemandKilowattHours',i); ff=v(l,'ventilationFanAuxiliaryElectricity',i);eq('carrier ledger conservation',heb,sum(flow['energy'][i] for flow in d['flows']));eq('thermal and auxiliary conservation',heb,s['requiredHeating']+s['requiredDhw']+gen['boilerOrHeatExchangerLossKilowattHours']+a['totalSection13AuxiliaryKilowattHours']+ff)
            if fan:
                fd=hd if mode=='x-fan-actual' else expected_days[i];eq('selected fan calendar',fd,fan['days'][i]);fan_kwh=fan['volume']*fan['ach']*(fan['supplySfp']+fan['extractSfp'])/3600000*fan['dailyHours']*fan['usage'][i]*fd/day;eq('Eq3/36/37/44–46/244 independent fan',fan_kwh,ff);eq('fan receipt',fan_kwh,fan['fan'][i]);eq('fan non-duplication',fan_kwh,heb-fan['before'][i]);eq('one electricity flow',fan_kwh,sum(flow['energy'][i] for flow in d['flows'] if flow['use']=='Ventilation'))
                b=replays['recovery-feedback' if mode.endswith('feedback') else 'printed'][ident]['data']['zone'];eq('fan-only unchanged thermal result',fan['before'][i],v(b,'heatingEnergyDemandKilowattHours',i));eq('fan-only unchanged RH',s['requiredHeating'],b['finalBalance']['serviceBalanceMonths'][i]['requiredHeating']);eq('fan-only unchanged DHW',s['requiredDhw'],b['finalBalance']['serviceBalanceMonths'][i]['requiredDhw']);eq('fan-only unchanged Section13 auxiliaries',a['totalSection13AuxiliaryKilowattHours'],b['auxiliaryEnergy']['months'][i]['totalSection13AuxiliaryKilowattHours'])
            else: eq('no fan posting',0,ff)
            target=targets[(ident,i+1)]; row=dict(mode=mode,id=ident,table=t,month=i+1,base_qh=q0,adjusted_qh=q1,base_days=day if q0>1e-12 else 0,actual_adjusted_days=day if q1>1e-12 else 0,selected_days=hd,fraction=f,contradiction=(hd>0)!=(f>1e-12),emitter_loss=em,heating_distribution=dist['totalDistributionLossKilowattHours'],required_rh=s['requiredHeating'],required_dhw=s['requiredDhw'],hydronic_aux=a['heatingHydronicDistributionAuxiliaryKilowattHours'],fan=ff,heb=heb,target=target,delta=heb-target);ledger.append(row);local.append(row)
            if mode=='printed' and t in (30,36) and i in (5,6,7):
                # Freeze thermal state; maximum combined equivalent pump duration under declared Eq108 rating.
                eq('summer space heating off',s['requiredHeating'],0);eq('summer fH zero',f,0);eq('summer hydronic auxiliary zero',a['heatingHydronicDistributionAuxiliaryKilowattHours'],0)
                rating=a['dhwChargingPowerKilowatts']; runtime=s['requiredDhw']/rating;eq('Eq108 combined HX runtime',runtime,gen['runtimeHours']);extra=a['heatingPumpPowerKilowatts']*runtime;deficit=target-heb;check('combined runtime cannot close summer',extra<deficit,(ident,i));summer.append(dict(id=ident,month=i+1,calendar_days=day,deficit=deficit,deficit_per_day=deficit/day,combined_equivalent_hours=runtime,pump_power_kw=a['heatingPumpPowerKilowatts'],candidate_extra_kwh=extra,unexplained_after_candidate=deficit-extra))
        it=d.get('b12WFeedback') or []
        if mode.endswith('feedback'):
            check('feedback receipts',len(it)>0);check('feedback converged',it[-1]['maxGainDelta']<=1e-6)
            for j,k in enumerate(it):
                eq('feedback max delta',max(abs(a-b) for a,b in zip(k['inputRecovery'],k['outputRecovery'])),k['maxGainDelta']);
                if j: check('feedback replacement',it[j-1]['outputRecovery']==k['inputRecovery'])
                feedback.append(dict(mode=mode,id=ident,iteration=j,max_gain_delta=k['maxGainDelta']))
        annual.append(dict(mode=mode,id=ident,area=area,heb=sum(r['heb'] for r in local),target=sum(r['target'] for r in local),specific=sum(r['heb'] for r in local)/area,delta=sum(r['delta'] for r in local),rmse=math.sqrt(sum(r['delta']**2 for r in local)/12),days=sum(r['selected_days'] for r in local),base_days=sum(r['base_days'] for r in local),fraction_days=sum(r['fraction']*calendar.monthrange(2025,r['month'])[1] for r in local),contradictory_months=sum(r['contradiction'] for r in local),emitter_loss=sum(r['emitter_loss'] for r in local),hydronic_aux=sum(r['hydronic_aux'] for r in local),fan=sum(r['fan'] for r in local)))
# Paired controls: identical calculated summer HEB and different published targets.
for climate in ['REAL_REFERENCE','REAL_SITE']:
    for month in [6,7,8]:
        a,b=[next(r for r in ledger if r['mode']=='printed' and r['table']==t and climate in r['id'] and r['month']==month) for t in (30,36)];eq('paired summer calculated HEB',a['heb'],b['heb']);check('paired summer target difference < 16 kWh',0<b['target']-a['target']<16)
for name,rows in [('monthly-ledger.csv',ledger),('annual-comparison.csv',annual),('published-building-demand.csv',list(controls.values())),('summer-bound.csv',summer),('feedback-convergence.csv',feedback)]:dump(name,rows)
summary=dict(assertions=sum(counts.values()),checks=counts,monthly_states=len(ledger),annual_vectors=len(annual),original_unique_cells=len(controls),feedback_cases=sum(1 for a in annual if a['mode'].endswith('feedback')),feedback_iterations=len(feedback),baseline_csvs=4,baseline_records=sum(sum(1 for _ in csv.DictReader((runs/m/n).open())) for m in ('printed','recovery-feedback') for n in ('H5056_2_MONTHLY_1356.csv','H5056_2_FINAL_RECERTIFICATION_113.csv')))
(out/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
