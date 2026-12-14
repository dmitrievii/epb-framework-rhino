#!/usr/bin/env python3
"""Independent carrier reconciliation and summer feasibility audit.
Published values constrain diagnosis only. They are never supplied to compiled runs.
Inputs are original PDFs and fresh compiled receipts; not a new independent building solver.
"""
import calendar, csv, hashlib, json, math, re, subprocess, sys
from pathlib import Path
runs,baseline,sources,out=map(Path,sys.argv[1:5]);out.mkdir(parents=True,exist_ok=True)
M=[calendar.month_name[i].lower() for i in range(1,13)]
T={25:(34,35),30:(49,50),36:(67,68)}
COMP=('dhw_heat','dhw_aux','rh_heat','rh_aux_including_fan')
MET=('PEB','PEB_nonrenewable','PEB_renewable','CO2eq_kg')
F=((1.19,1.43,1.19,1.43),(.80,.43,.80,.43),(.39,1.,.39,1.),(.118,.074,.118,.074))
MODES=('printed','local-store','central-store','central-exchanger','central-circ-retain','central-hx-retain','shared-runtime','gross-runtime','x-fan-reference','x-fan-reference-feedback','y-runtime-retain','y-runtime-local-store','y-runtime-gross-retain')
SHARED={'shared-runtime','gross-runtime','y-runtime-retain','y-runtime-local-store','y-runtime-gross-retain'}
GROSS={'gross-runtime','y-runtime-gross-retain'}
counts={}; monthly=[]; annual=[]; carrier=[]; source=[]; summer=[]; bounds=[]; regression=[]
def check(k,b,context=None):
    if not b: raise AssertionError((k,context))
    counts[k]=counts.get(k,0)+1
def eq(k,a,b,tol=1e-7): check(k,math.isclose(a,b,abs_tol=tol,rel_tol=1e-12),(a,b))
def v(o,k,i): return o[k][M[i]]
def dump(name,rows):
    with (out/name).open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def pdf_tables(p):
    pages=subprocess.check_output(['pdftotext','-layout',str(p),'-'],text=True).split('\f');res={}
    for t in (34,35,49,50,67,68):
        pattern=rf'Tabelle {t}\s+—\s+Ergebnisse';matches=[(i,p) for i,p in enumerate(pages,1) if re.search(pattern,p)];check('unique original source table',len(matches)==1,t)
        page,txt=matches[0];block=re.split(pattern,txt,maxsplit=1)[1];block=re.split(r'(?:Tabelle \d+\s+—\s+Ergebnisse|Spezifische Werte|In Analogie)',block,maxsplit=1)[0]
        nums=[re.findall(r'\d+,\d{2}',l) for l in block.splitlines()];rows=[[float(x.replace(',','.')) for x in r] for r in nums if len(r)==9];check('original four metric rows',len(rows)==4,(t,rows));res[t]=(page,rows)
    return res
refs={year:pdf_tables(sources/fn) for year,fn in [(2025,'OENORM_H_5050-2_2025_10_15_de.pdf'),(2026,'OENORM_H_5050-2_2026_11_01_de.pdf')]}
for t in refs[2025]:
    for j in range(4):
        for k in range(9):
            eq('2025/2026 original source-cell equality',refs[2025][t][1][j][k],refs[2026][t][1][j][k],1e-12)
            for year in refs: source.append(dict(edition=year,table=t,page=refs[year][t][0],metric=MET[j],column=(*COMP,'HEB','HHSB','BelEB','KEB','EEB')[k],value=refs[year][t][1][j][k]))
def limits(t,area):
    rows=refs[2026][t][1];result=[]
    for j in range(4):
        lo=max(0,max((rows[k][j]-.005)*area/F[k][j] for k in range(4)))
        hi=min((rows[k][j]+.005)*area/F[k][j] for k in range(4))
        check('nonempty four-factor interval',lo<=hi,(t,j,lo,hi));result.append((lo,hi))
    return result
for mode in ('printed','x-fan-reference','x-fan-reference-feedback'):
    for name in ('H5056_2_MONTHLY_1356.csv','H5056_2_FINAL_RECERTIFICATION_113.csv'):
        a=(runs/mode/name);b=(baseline/mode/name);check('B12X baseline CSV byte identity',a.read_bytes()==b.read_bytes(),(mode,name));regression.append(dict(mode=mode,file=name,rows=len(list(csv.DictReader(a.open()))),byte_identical=True))
for mode in MODES:
    traces={x['id']:x for x in json.loads((runs/mode/'service-balance-trace.json').read_text()) if x['table'] in T};expected=2 if mode.startswith('x-fan') else 4 if mode in SHARED else 6
    check('fresh expected configuration count',len(traces)==expected,(mode,len(traces)))
    targets={(x['id'],int(x['month'])):float(x['expected_heb_kwh']) for x in csv.DictReader((runs/mode/'H5056_2_MONTHLY_1356.csv').open())}
    for ident,x in traces.items():
        d=x['data'];z=d['zone'];t=x['table'];area=d['area'];l=z['dhwLosses'];a=z['auxiliaryEnergy'];g=z['heatingGeneration'];n=l['systemUnitCount'];bf=l['referenceFloorAreaPerSystemSquareMetres'];whole=bf*n;site='REAL_SITE' in ident;ht=T[t][int(site)];interval=limits(ht,area);local=[]
        check('validation-only held',not d['statutoryAdmission'] and not z['completeHeatingEnergyDemandCalculated'] and not z['validationCaseNumericallyAccepted']);eq('36 local units',n,36);eq('reference area',whole,.8*area);p=.1*(28*bf/1000/.036)**.7;P=p*n
        eq('Eq43 Pkom=PTW',l['twoPipe']['combinedHeatExchangerPowerPerSystemKilowatts'] if t!=25 else g['combinedHeatExchangerPowerResolution']['combinedTransferPowerPerSystemKilowatts'],p)
        for i in range(12):
            day=calendar.monthrange(2025,i+1)[1];H=day*24;s=z['finalBalance']['serviceBalanceMonths'][i];gm=g['months'][i];am=a['months'][i];q=s['usefulDhw'];eq('B8110 useful DHW',q,area*.028*day);q0=s['requiredHeating'];tw=s['requiredDhw'];tt=2.5*q/P
            centralc=mode=='central-circ-retain'; centralhx=mode in ('central-exchanger','central-hx-retain','shared-runtime','gross-runtime'); localstore=mode not in ('central-exchanger','shared-runtime','gross-runtime','central-store'); localhx=mode not in ('local-store','y-runtime-local-store','central-store','central-exchanger','central-hx-retain','shared-runtime','gross-runtime')
            wc=(.001*(27+.011*whole) if centralc else n*.001*(27+.011*bf))*H if t!=25 else 0.
            ws=(n*.001*(44+.076*bf) if localstore else .001*(44+.076*whole) if mode=='central-store' else 0)*tt
            wt=(n*.005*(44+.076*bf) if localhx else .005*(44+.076*whole) if centralhx else 0)*tt
            for key,val in [('dhwDistributionAuxiliary',wc),('dhwStorageAuxiliary',ws),('dhwHeatExchangerAuxiliary',wt),('dhwGenerationAuxiliary',0)]:eq('Eq226–230 '+key,v(a,key,i),val)
            em=v(l,'emissionLosses',i);st=v(l,'storageLosses',i);branch=v(l,'branchTemperatureChangeLosses',i);dist=v(l,'distributionLosses',i);credit=.5*(wc+wt)
            eq('Eq28 emission',em,.083*whole*day*24/1000)
            # Eq35, Table 12–17: test temperature 45 K; 175 L, 60 C, conditioned room 20 C.
            storage=n*((.4+.2*175**.4)*40/45+.66*40*24/1000)*day;eq('Eq35 storage loss',st,storage)
            eq('Eq38 half WV/WT credit',tw,max(0,q+em+dist+st-credit));eq('Eq38 distribution credit',v(a,'dhwDistributionRecoveryCredit',i),wc*.5);eq('Eq38 exchanger credit',v(a,'dhwHeatExchangerRecoveryCredit',i),wt*.5)
            eq('Eq108 combined exchanger equivalent hours',gm['runtimeHours'],(q0+tw)/P);eq('Eq121 secondary loss',gm['secondaryHeatExchangerLossKilowattHours'],.02*(q0+tw));standby=n*.7*p*45*max(day,s['heatingDays'])/1000;eq('Eq122 standby loss',gm['tertiaryHeatExchangerLossKilowattHours'],standby)
            eq('combined generator loss allocation',gm['heatingGenerationLossKilowattHours']+gm['dhwGenerationLossKilowattHours'],.02*(q0+tw)+standby)
            rh=q0+gm['heatingGenerationLossKilowattHours'];dhw=tw+gm['dhwGenerationLossKilowattHours'];fan=v(z['ledger'],'ventilationFanAuxiliaryElectricity',i);auxh=v(z['ledger'],'auxiliaryEnergyHeating',i)-fan;auxtw=wc+ws+wt;eq('RH auxiliary ledger includes fan exactly once',auxh,am['heatingTotalAuxiliaryKilowattHours']);eq('DHW aux total',v(z['ledger'],'auxiliaryEnergyDhw',i),auxtw)
            eq('RH heat flow',rh,sum(f['energy'][i] for f in d['flows'] if f['use']=='SpaceHeating' and f['carrier']=='DistrictHeatNonRenewable'));eq('DHW heat flow',dhw,sum(f['energy'][i] for f in d['flows'] if f['use']=='DomesticHotWater' and f['carrier']=='DistrictHeatNonRenewable'));eq('electricity flow',auxtw+auxh+fan,sum(f['energy'][i] for f in d['flows'] if f['carrier']=='Electricity'))
            pump=am['heatingPumpPowerKilowatts'];eq('Table56 small-area 55/45 pump',pump,n*.001*(45+.11*bf));hp=am['heatingHydronicDistributionAuxiliaryKilowattHours'];eq('Eq243 chosen runtime',hp,pump*((q0+tw)/P if mode in SHARED else q0/n/am['heatingRuntimePowerTotalKilowatts']));eq('auxiliary heating owner',auxh,hp)
            if mode in SHARED: eq('Eq108 combined runtime owner',am['combinedGeneratorRuntimeHours'],gm['runtimeHours'])
            heb=dhw+rh+auxtw+auxh+fan;eq('Eq14 HEB',heb,v(z,'heatingEnergyDemandKilowattHours',i));target=targets[ident,i+1]
            # Upper bound under fixed geometry, temperature, qh and storage: remove *all*
            # WV/WT recovery from BOTH Eq.3 and Eq.38, re-solve exact shared-pipe fixed point.
            # This violates the normal Eq.38 and is only an exclusion test, never a candidate.
            r=None;maxheat=None
            if t!=25:
                tp=l['twoPipe'];full=v(tp,'fullTimeConditionedSharedLosses',i)+v(tp,'fullTimeUnconditionedSharedLosses',i);qh=v(z,'usefulSpaceHeatingDemandKilowattHours',i);den=P*H-full;check('positive fixed point denominator',den>0);gross0=q+em+st+branch
                r=(qh+gross0-(0 if mode in GROSS else credit))/den;check('runtime no clipping needed',0<=r<=1);eq('Eq3 runtime ratio',r,tp['runtimeFractions'][i]);eq('shared weighted pipes',dist,branch+r*full)
                rmax=(qh+gross0)/den;check('no-credit bound no clipping',0<=rmax<=1);maxheat=1.02*(gross0+rmax*full)+standby
                check('no-credit all-standby thermal upper bound',maxheat+1e-7>=dhw)
            row=dict(mode=mode,id=ident,table=t,h5050_table=ht,month=i+1,days=day,dhw_heat=dhw,dhw_aux=auxtw,rh_heat=rh,rh_aux_including_fan=auxh+fan,fan=fan,circulation=wc,storage_aux=ws,exchanger_aux=wt,credit=credit,useful_dhw=q,emission=em,storage_loss=st,distribution_loss=dist,required_dhw=tw,required_rh=q0,eq108_hours=gm['runtimeHours'],heating_pump=hp,shared_fraction=r,no_credit_dhw_heat_upper=maxheat,heb=heb,target=target,delta=heb-target);monthly.append(row);local.append(row)
            if mode=='printed' and t!=25 and i in (5,6,7):
                eq('summer RH zero',rh,0);eq('summer fan zero',fan,0);eq('summer RH auxiliary zero',auxh,0)
                # Conditional day-proportional allocation of annual DHW auxiliary target. Valid
                # for Eq226–230 fixed equipment/timebase; not a published monthly carrier oracle.
                lo,hi=interval[1];month_aux_lo=lo*day/365;month_aux_hi=hi*day/365
                summer.append(dict(id=ident,month=i+1,days=day,baseline_heb=heb,target_heb=target,baseline_dhw_heat=dhw,baseline_dhw_aux=auxtw,conditional_target_dhw_aux_lo=month_aux_lo,conditional_target_dhw_aux_hi=month_aux_hi,conditional_target_dhw_heat_lo=target-.005-month_aux_hi,conditional_target_dhw_heat_hi=target+.005-month_aux_lo,no_credit_dhw_heat_upper=maxheat,conditional_heat_gap_lower=target-.005-month_aux_hi-maxheat))
        total=sum(r['heb'] for r in local);pub=sum(r['target'] for r in local);tot=[sum(r[k] for r in local) for k in COMP];eq('annual carrier sum',sum(tot),total)
        # H5056 monthly printed cells and H5050 annual service constraints are compatible.
        lo_sum=sum(lo for lo,hi in interval);hi_sum=sum(hi for lo,hi in interval);check('H5056 sum overlaps H5050 carrier intervals',lo_sum<=pub+.06 and hi_sum>=pub-.06,(ident,lo_sum,hi_sum,pub))
        for k,energy,(lo,hi) in zip(COMP,tot,interval):
            carrier.append(dict(mode=mode,id=ident,h5050_table=ht,component=k,actual=energy,reference_low=lo,reference_high=hi,delta_to_midpoint=energy-(lo+hi)/2,interval_pass=lo<=energy<=hi))
        annual.append(dict(mode=mode,id=ident,area=area,heb=total,target=pub,specific=total/area,delta=total-pub,rmse=math.sqrt(sum(r['delta']**2 for r in local)/12),months_matched=sum(abs(r['delta'])<=.011 for r in local),carrier_intervals_matched=sum(lo<=e<=hi for e,(lo,hi) in zip(tot,interval)),summer_heb=sum(r['heb'] for r in local[5:8]),summer_target=sum(r['target'] for r in local[5:8]),**dict(zip(COMP,tot))))
        if mode=='printed':
            aux_min=sum(r['circulation']+r['storage_aux'] for r in local);check('local circulation plus storage already exceeds annual DHW aux ceiling',aux_min>interval[1][1]);upper=sum(r['no_credit_dhw_heat_upper'] for r in local) if t!=25 else None
            bounds.append(dict(id=ident,local_circulation=sum(r['circulation'] for r in local),local_storage=sum(r['storage_aux'] for r in local),local_exchanger=sum(r['exchanger_aux'] for r in local),local_circ_plus_storage=aux_min,dhw_aux_lower=interval[1][0],dhw_aux_upper=interval[1][1],minimum_aux_excess=aux_min-interval[1][1],no_credit_thermal_upper=upper,dhw_heat_lower=interval[0][0],minimum_remaining_heat_gap=interval[0][0]-upper if upper is not None else None))
# Paired controls: fixed DHW equipment yields identical aux; original cross-standard intervals are disjoint.
for climate in ('REAL_REFERENCE','REAL_SITE'):
    one=[r for r in carrier if r['mode']=='printed' and r['component']=='dhw_aux' and climate in r['id'] and r['id'].startswith('T30')][0];two=[r for r in carrier if r['mode']=='printed' and r['component']=='dhw_aux' and climate in r['id'] and r['id'].startswith('T36')][0];eq('same calculated DHW auxiliary for same equipment',one['actual'],two['actual']);check('published T30/T36 annual DHW auxiliary intervals disjoint',one['reference_high']<two['reference_low'])
for name,rows in [('monthly-ledger.csv',monthly),('annual-comparison.csv',annual),('carrier-intervals.csv',carrier),('original-source-cells.csv',source),('summer-conditional-carrier.csv',summer),('annual-feasibility-bounds.csv',bounds),('regression.csv',regression)]:dump(name,rows)
manifest={fn:hashlib.sha256((sources/fn).read_bytes()).hexdigest() for fn in ('OENORM_H_5050-2_2025_10_15_de.pdf','OENORM_H_5050-2_2026_11_01_de.pdf','OENORM_H_5056-1_2025_10_15_de.pdf','OENORM_H_5056-2_2025_10_15_de.pdf','OENORM_H_5050-1_2025_10_15_de.pdf')};manifest['public_factor_source']='https://www.oib.or.at/wp-content/uploads/oib-rl_6_september_2025.pdf §7, p.15, rows 5/7';(out/'source-provenance.json').write_text(json.dumps(manifest,indent=2)+'\n')
s=dict(assertions=sum(counts.values()),checks=counts,monthly_states=len(monthly),annual_vectors=len(annual),original_source_cells=len(source),unique_source_cells=len(source)//2,carrier_intervals=len(carrier),intervals_matched=sum(r['interval_pass'] for r in carrier),summer_states=len(summer),baseline_csvs=len(regression),baseline_records=sum(r['rows'] for r in regression),new_admission=0,strict_admission='HOLD');(out/'summary.json').write_text(json.dumps(s,indent=2)+'\n');print(json.dumps(s,indent=2))
