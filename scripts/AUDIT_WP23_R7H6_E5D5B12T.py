#!/usr/bin/env python3
"""Independent source-equation replay of reference DHW receipts. Candidates are
counterfactual accounting sensitivities, never solver parameters or admission."""
import argparse, csv, json, calendar, math, collections, hashlib
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('runs',type=Path);p.add_argument('baseline',type=Path);p.add_argument('out',type=Path);a=p.parse_args();a.out.mkdir(parents=True,exist_ok=True)
checks=collections.Counter(); rows=[]; annual=[]; regress=[]; gas=[]
def check(k,b):
    if not b: raise AssertionError(k)
    checks[k]+=1
def near(k,x,y,tol=1e-7):check(k,math.isfinite(x) and math.isfinite(y) and abs(x-y)<=tol)
def v(obj,key,i):return list(obj[key].values())[i]
def load(mode):return json.loads((a.runs/mode/'maximum-reference-trace.json').read_text())
def csvread(path):return list(csv.DictReader(path.open()))
def save(name,rs):
    with (a.out/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rs[0]));w.writeheader();w.writerows(rs)
for mode in ('mixed','hp-default-rating'):
    for name in ('H5056_2_FINAL_RECERTIFICATION_113.csv','H5056_2_MONTHLY_1356.csv'):
        x=a.runs/mode/name;y=a.baseline/mode/name
        xr=csvread(x);yr=csvread(y);check('replay row count',len(xr)==len(yr))
        for r,s in zip(xr,yr):check('fresh baseline numeric row',r==s)
        regress.append(dict(mode=mode,file=name,rows=len(xr),byte_identical=x.read_bytes()==y.read_bytes()))
    monthly={(x['id'],int(x['month'])):x for x in csvread(a.runs/mode/'H5056_2_MONTHLY_1356.csv')}
    for x in load(mode):
        id=x['id'];t=x['data']; ref=t['heatPump'] if mode=='mixed' else t['parent']['reference'];z=ref['heating']['zones'][0];l=z['dhwLosses'];aux=z['auxiliaryEnergy']['months'];sb=z['finalBalance']['serviceBalanceMonths'];bf=l['totalReferenceFloorAreaSquareMetres'];bgf=l['grossFloorAreaPerSystemSquareMetres'];rating=ref['combinedPowerKw'];sink=ref['definition']['overrides']['dhwMeanTemperatureCelsius'];circ=ref['definition']['dhwTopology']['lossInput']['hasCirculation'];c=t['conventional']['heating']['zones'][0] if mode=='mixed' else z
        check('diagnostic non-admission',ref['statutoryAdmission'] is False);check('single shared DHW topology',l['systemUnitCount']==1);near('BF 0.8 BGF',bf,.8*bgf);near('T13 volume',l['storageVolumePerSystemLitres'],max(250,2.5*bf));near('T12 conditional indirect storage row',l['storageDailyStandbyLossPerSystemKilowattHours'],.4+.2*max(250,2.5*bf)**.4);near('T14 connection losses',l['storageConnectionLossPerSystemWattsPerKelvin'],.66);near('T16 storage temperature',sink,60 if circ else 45);near('T16 materialized temperature',l['storageMeanTemperatureCelsius'],sink)
        for k,ex in [('distributionLengthPerSystemMetres',7+.013*bf),('riserLengthPerSystemMetres',.05*bf),('circulationDistributionLengthPerSystemMetres',(6+.013*bf) if circ else 0),('circulationRiserLengthPerSystemMetres',.05*bf if circ else 0),('branchLengthPerSystemMetres',.2*bf),('distributionPipeHeatEmissionWattsPerMetreKelvin',.24),('riserPipeHeatEmissionWattsPerMetreKelvin',.24),('circulationPipeHeatEmissionWattsPerMetreKelvin',.24),('distributionEquivalentLengthFactor',1.50),('riserEquivalentLengthFactor',1.25),('branchTemperatureChangeLossWattsPerMetre',1)]:near('T4-T11 '+k,l[k],ex)
        group=[]
        for i in range(12):
            m=i+1;d=calendar.monthrange(2025,m)[1];h=24*d;am=aux[i];s=sb[i];outdoor=z['heatingPeriod']['months'][i]['monthlyMeanOutdoorTemperatureCelsius'];indoor=20.;uncond=.5*(outdoor+indoor);use=s['usefulDhw'];daily=use*1000/(bgf*d);p43=.1*(bf/1000*daily/.036)**.7;pc=.001*(27+.011*bf);ps=.001*(44+.076*bf);p243=.001*(80+.195*bf)
            # The residential receipts are full calendar occupancy, 24 h/day.
            qem=.083*bf*h/1000; qbr=.2*bf*h/1000;pipe=sink if circ else 23+37*(1-math.exp(-bf/1550));
            qco=(pipe-indoor)*(.05*bf+(.05*bf if circ else 0))*.24*1.25*h/1000
            qun=(pipe-uncond)*(7+.013*bf+(6+.013*bf if circ else 0))*.24*1.5*h/1000
            qdist=qco+qun+qbr; qstore=((.4+.2*max(250,2.5*bf)**.4)/(24*45)+.66/1000)*(sink-uncond)*h
            qcirc=pc*h if circ else 0; tcharge=2.5*use/p43;qcharge=ps*tcharge; qreq=use+qem+qdist+qstore-.5*qcirc
            for k,ex in [('emissionLosses',qem),('conditionedDistributionLosses',qco),('unconditionedDistributionLosses',qun),('branchTemperatureChangeLosses',qbr),('distributionLosses',qdist),('storageLosses',qstore),('recoverableLosses',qem+qco+qbr),('meanPipeTemperatureCelsius',pipe)]:near('Eq28-36 '+k,v(l,k,i),ex)
            near('Eq43 dedicated service rating',p43,am['dhwChargingPowerKilowatts']);near('Eq226 circulation',qcirc,am['dhwDistributionAuxiliaryKilowattHours']);near('Eq227/228 charge',qcharge,am['dhwStorageAuxiliaryKilowattHours']);near('Eq143 HP inlet',qreq,s['requiredDhw']);near('Eq224 total',qcirc+qcharge,am['dhwTotalAuxiliaryKilowattHours']);near('Eq243 surface pump power',p243,am['heatingPumpPowerKilowatts']);near('Eq79 analog heat-equivalent runtime',s['requiredHeating']/rating,am['heatingRuntimeHours']);near('Eq243 existing pump',p243*am['heatingRuntimeHours'],am['heatingHydronicDistributionAuxiliaryKilowattHours']);check('Eq228 runtime within calendar',0<=tcharge<=h)
            cells=[k for k in z['referenceHeatPumpCrossClassCells'] if k['month']==m]; hpH=sum(k['heatingHours'] for k in cells);hpW=sum(k['dhwHours'] for k in cells);near('cross-class calendar',sum(k['calendarHours'] for k in cells),h);near('cross-class delivered DHW',sum(k['dhw'] for k in cells),qreq)
            drive=0; base_drive=0; weights=collections.defaultdict(lambda:[0.,0.])
            for k in cells:
                fc=(k['heatingHours']+k['dhwHours'])/k['calendarHours'];pl=.974 if fc<.5 else .974+.05*(fc-.5);near('T44 large-area PL',k['partLoad'],pl);near('T43 DHW capacity',k['dhw'],k['dhwHours']*rating*(1-.00318*(sink-35)+.0233*(k['hourlyClass']-7))); cop=.36*(sink+273.15)/(sink-k['hourlyClass'])*pl; ed=k['dhw']/cop;near('Eq128/141 drive',ed,k['dhwDrive']);drive+=ed;base_drive+=k['dhw']*(sink-k['hourlyClass'])/(.36*(sink+273.15));weights[k['hourlyClass']][0]+=k['calendarHours'];weights[k['hourlyClass']][1]+=k['dhw']
            for hh,qq in weights.values():near('Eq142/144 hourly marginal weighting',qq,qreq*hh/h)
            max_drive=base_drive/.974;min_drive=base_drive/.999;check('T44 drive bound',min_drive-1e-8<=drive<=max_drive+1e-8)
            max_charge_delta=ps*h-qcharge;check('continuous pump upper bound',max_charge_delta>=-1e-8)
            near('DHW electricity final',drive,v(z['finalBalance'],'dhwComponentKilowattHours',i));near('DHW heat balance',drive+v(z['ledger'],'heatPumpEnvironmentalYieldDhw',i),qreq)
            selectedRH=v(c['finalBalance'],'heatingComponentKilowattHours',i)+v(c['ledger'],'auxiliaryEnergyHeating',i);actual=selectedRH+drive+qcirc+qcharge;target=float(monthly[id,m]['expected_heb_kwh']);near('selected HEB',actual,float(monthly[id,m]['actual_heb_kwh']))
            # Standalone sensitivities: all thermal/dispatch states held fixed; never fitted or admitted.
            # Alternative nameplate is not the Eq43 default; gross heat contradicts Eq228 Qtw.
            comb=ps*2.5*use/rating; gross=ps*2.5*qreq/p43
            pump_delta=p243*(hpH-am['heatingRuntimeHours']); pump_comb_delta=p243*(hpH+hpW-am['heatingRuntimeHours']);
            # Fixed dispatch marginal energy for one extra copy of storage thermal loss, not a fully coupled calculation.
            frozen_storage=qstore*drive/qreq
            r=dict(mode=mode,id=id,month=m,bgf=bgf,bf=bf,sink=sink,calendar_hours=h,heating_days=z['heatingPeriod']['months'][i]['heatingDays'],outdoor=outdoor,useful_dhw=use,emission=qem,conditioned_pipe=qco,unconditioned_pipe=qun,branch=qbr,distribution=qdist,storage=qstore,circulation_aux=qcirc,storage_aux=qcharge,required_dhw=qreq,dhw_drive=drive,dhw_cop=qreq/drive,dhw_rating=p43,combined_rating=rating,circulation_hours=h if circ else 0,charging_hours=tcharge,compressor_dhw_hours=hpW,compressor_heating_hours=hpH,heating_eq79_analog_hours=am['heatingRuntimeHours'],selected_rh=selectedRH,actual=actual,target=target,deficit=target-actual,combined_rating_charging_delta=comb-qcharge,gross_heat_charging_delta=gross-qcharge,frozen_double_storage_drive_delta=frozen_storage,heating_compressor_pump_delta=pump_delta,combined_compressor_pump_delta=pump_comb_delta,selected_rh_aux=v(c['ledger'],'auxiliaryEnergyHeating',i),min_drive_table44=min_drive,max_drive_table44=max_drive,max_drive_delta=max_drive-drive,max_charge_delta=max_charge_delta,deficit_after_both_upper_bounds=target-actual-(max_drive-drive)-max_charge_delta)
            rows.append(r);group.append(r)
        sums={k:sum(r[k] for r in group) for k in ['useful_dhw','emission','distribution','storage','circulation_aux','storage_aux','required_dhw','dhw_drive','charging_hours','compressor_dhw_hours','compressor_heating_hours','heating_eq79_analog_hours','selected_rh','actual','target','deficit','combined_rating_charging_delta','gross_heat_charging_delta','frozen_double_storage_drive_delta','heating_compressor_pump_delta','combined_compressor_pump_delta','selected_rh_aux','min_drive_table44','max_drive_table44','max_drive_delta','max_charge_delta','deficit_after_both_upper_bounds']}
        annual.append(dict(mode=mode,id=id,bgf=bgf,bf=bf,sink=sink,**sums))
for mode in ('gas-loss','gas-direct'):
    for r in csvread(a.runs/mode/'H5056_2_FINAL_RECERTIFICATION_113.csv'):
        gas.append(dict(mode=mode,id=r['id'],actual=r['actual_annual_specific'],target=r['official_annual_specific'],delta=r['annual_delta'],monthly_pass=r['monthly_pass']))
# Paired MFH residual vector equality with independent rounding.
x=[r for r in rows if r['id']=='T23-F2-MAX_REFERENCE'];y=[r for r in rows if r['id']=='T24-F2-MAX_REFERENCE'];pair=max(abs(r['deficit']-s['deficit']) for r,s in zip(x,y));check('paired MFH residual',pair<=.01001)
for name,rs in [('reference-dhw-months.csv',rows),('reference-dhw-annual.csv',annual),('fresh-regression.csv',regress),('gas-reference-recheck.csv',gas)]:save(name,rs)
summary=dict(assertions=sum(checks.values()),checks=dict(checks),fresh_months=len(rows),regression_rows=sum(x['rows'] for x in regress),max_mfh_pair_delta=pair,strict_admission='HOLD',new_cases_admitted=0,production_changes=0,gas_routes=len(gas));(a.out/'summary.json').write_text(json.dumps(summary,indent=2));print(json.dumps(summary,indent=2))
