#!/usr/bin/env python3
"""Independent receipt arithmetic, frozen controls, and selected reference comparison.
No target energy is used to reconstruct an operator; target comparison occurs after calculation.
"""
import csv, hashlib, json, math, pathlib, sys
root,ev,parent=map(pathlib.Path,sys.argv[1:4])
checks=0; errors=[]
def check(name,ok):
    global checks
    checks+=1
    if not ok: errors.append(name)
def near(name,a,b,tol=1e-7):check(name,math.isfinite(a) and math.isfinite(b) and abs(a-b)<=tol*max(1,abs(a),abs(b)))
def arr(a):return list(a.values()) if isinstance(a,dict) else a
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
expected={"e5d5a3.json":"8fb34007ef38f6ae9abaa65ee75edc4e308fa58fe3008b91367e0f265187ff75","e5d5a4.json":"e6c9f20a58acc2e7bc76f808083d8720167c8c307172874da6d4ecf3d806d3fc","e5d5a5.json":"c4ae9d15cf199e7728afd9dc372388f6e06e123a1ce00cee26c229fb68c7e5d5"}
for f,h in expected.items():check('frozen '+f,sha(parent/f)==h)
old=json.loads((parent/'e5d5a5.json').read_text()); a5cells=0
for r in old:
    for k,v in r['selected'].items():
        for a,b in zip(v,r['target'][k]):check('frozen A5 cell',abs(a-b)<=.0050001);a5cells+=1
check('A5 count',a5cells==672)
rows=json.loads((ev/'e5d5b2.json').read_text());check('54 modes',len(rows)==54);selected=[];cells=[];allcells=[]
for r in rows:
    v=r['variant'];c=r['climate'];period=r['period'];d=r['d'];g=r['g'];p=r['p'];aux=r['aux'];f=r['f'];label=f'{v} {c} {r["site"]} {period} {r["omit"]} {r["pumpMode"]}'
    check('nonposting ledger '+label,not d['SourceInputsClosed'] and not g['SourceInputsClosed'] and not f['SourceInputsClosed'])
    for m in range(12):
        def D(n):return arr(d[n])[m]
        def F(n):return arr(f[n])[m]
        near('DHW ownership',D('ModifiedCoolingGains'),max(0,D('RawCoolingGains'))+D('RecoverableDhwGains'))
        near('generator branches',D('TotalGeneratorUsefulCooling'),D('RltGeneratorUsefulCooling')+D('StaticGeneratorUsefulCooling'))
        near('generator RLT losses',D('RltGeneratorUsefulCooling'),sum(D(n) for n in ['RltTotalUsefulCooling','RltWaterEmissionLoss','RltWaterDistributionLoss','RltStorageLoss']))
        near('generator static losses',D('StaticGeneratorUsefulCooling'),sum(D(n) for n in ['StaticUsefulCooling','StaticEmissionLoss','StaticDistributionLoss','StaticStorageLoss']))
        near('final ledger',F('MonthlyCoolingEnergyDemand'),sum(F(n) for n in ['MonthlyCompressionMachineElectricity','MonthlyAbsorptionMachineHeat','MonthlyHeatRejectionElectricity','MonthlyRltPumpElectricity','MonthlyStaticPumpElectricity','MonthlyRoomFanElectricity','MonthlyAirTransportCoolingElectricity','MonthlyDistrictCoolingEnergy']))
        if period=='PositiveDemandCalendar':near('positive demand period',D('CoolingPeriodFraction'),1 if D('RawCoolingDemand')>0 else 0)
        near('cooling days',D('CoolingDays'),D('CoolingPeriodFraction')*[31,28,31,30,31,30,31,31,30,31,30,31][m])
        for machine in g['Machines']:
            coefficient=machine['AbsorptionThermalRatio'] or machine['EnergyEfficiencyRatio']; allocated=arr(machine['MonthlyAllocatedGeneratorUsefulCooling'])[m]
            near('machine allocation',allocated,D('TotalGeneratorUsefulCooling')*machine['NominalCapacityAllocationFraction'])
            near('machine input',arr(machine['MonthlyFinalEnergy'])[m],allocated/(coefficient*machine['PartLoadFactor']))
        for name in ['StaticCircuit','RltCircuit']:
            q=p[name];B=arr(q['MonthlyLoadFactor'])[m];H=arr(q['MonthlyOperatingHours'])[m];P=q['HydraulicPowerKilowatts'];U=arr(q['MonthlyGeneratorUsefulCooling'])[m]
            if q['Enabled']:
                bf=q['ConditionedFloorAreaSquareMetres'];dp=(120*(15+.08*bf) if name=='StaticCircuit' else 120*(20+.01*bf))*1.3+1000*sum(q[n] for n in ['GeneratorHeatExchangerPressureDropKilopascal','ControlValvePressureDropKilopascal','ConsumerHeatExchangerPressureDropKilopascal'])
                near('pressure',q['DesignPressurePascal'],dp)
                near('volume',q['DesignVolumeFlowCubicMetresPerSecond'],q['DesignCoolingCapacityKilowatts']/(4190*q['TemperatureSpreadKelvin']))
                near('hydraulic power',P,dp*q['DesignVolumeFlowCubicMetresPerSecond']/1000)
                if P>0:near('efficiency',q['PumpEfficiencyFactor'],(1.25+math.sqrt(.2/P))*q['PumpAdaptationFactor']*q['BuildingFactor'])
            if U>0 and H>0 and P>0:
                near('beta',B,U/(q['DesignCoolingCapacityKilowatts']*H))
                hydraulic=P*H*B*q['HydraulicBalancingFactor'];eff=q['PumpEfficiencyFactor']*(q['ControlCoefficient1']+q['ControlCoefficient2']/B)
                near('hydraulic',arr(q['MonthlyHydraulicEnergy'])[m],hydraulic);near('effort',arr(q['MonthlyDistributionEffortFactor'])[m],eff);near('pump',arr(q['MonthlyPumpElectricity'])[m],hydraulic*eff)
            else:near('zero pump',arr(q['MonthlyPumpElectricity'])[m],0)
        if r['siteReceipts']:
            rr=r['siteReceipts'][m];gh=rr['HeatingDegreeHours'];gc=0 if gh>8000 else -5.250e-9*gh**3+1.214e-4*gh**2-.9496*gh+2529
            near('site polynomial',rr['SignedPolynomialCoolingDegreeHours'],gc)
            hb=[17046,12338,10093,7682,3589,1489,197,1035,3885,7102,11627,15447][m];cb=[0,0,0,75,200,1620,1954,2223,321,19,0,0][m]
            hc=r['characteristicHeating'][m];cc=r['characteristicCooling'][m]
            near('site heating',r['siteHeating'][m],hc*gh/hb if hc else 0)
            near('site cooling',r['siteCooling'][m],cc*gc/cb if cc else 0)
            near('site transfer once',D('RltCoolingAtSite'),r['siteCooling'][m] if r['site'] else cc)
    for machine in aux['HeatRejectionMachines']:
        coefficient=machine['AbsorptionThermalRatio'] or machine['EnergyEfficiencyRatio'];cap=machine['NominalCoolingCapacityKilowatts']*(1+1/coefficient)
        near('rejection nominal',machine['NominalHeatRejectionCapacityKilowatts'],cap)
        near('rejection annual',machine['AnnualHeatRejectionElectricityKilowattHours'],cap*aux['SpecificHeatRejectionElectricityRatio']*machine['HeatRejectionPartLoadFactor']*aux['AnnualCoolingOperatingHours'])
    expected_selected=period=='PositiveDemandCalendar' and r['site']==(v in [2,3]) and r['omit']==(v==1) and r['pumpMode']==('reference-hypothesis' if v in [2,4] else 'BF' if v==3 else 'inherited')
    check('selection identity',r['selected']==expected_selected)
    if r['selected']:selected.append(r)
    for k,a in r['values'].items():
        for m,(actual,reference) in enumerate(zip(a,r['target'][k]),1):
            e=abs(actual-reference); record=dict(variant=v,climate=c,site=r['site'],period=period,omit_dx=r['omit'],pump_mode=r['pumpMode'],selected=r['selected'],quantity=k,month=m,actual=actual,reference=reference,absolute_residual=e,within_rounding=e<=.0050001);allcells.append(record)
            if r['selected']:check('selected reference '+label,e<=.0050001);cells.append(record)
check('8 selected branches',len(selected)==8);check('672 cells',len(cells)==672)
for mode in ['default','mode1']:
    for name in ['h5057-2-alpha32-production-results.json','h5058-2-alpha32-production-results.json']:
        check('inherited replay '+mode+name,sha(ev/mode/name)==sha(parent/mode/name))
    check('strict gate '+mode,(ev/mode/'exit').read_text().strip()=='1')
for name,data in [('monthly_comparison.csv',cells),('all_hypotheses.csv',allcells)]:
    with (ev/name).open('w',newline='') as o:
        writer=csv.DictWriter(o,fieldnames=list(data[0]));writer.writeheader();writer.writerows(data)
summary=dict(checks=checks,errors=errors,frozen_h5057_cells=a5cells,selected_h5058_cells=len(cells),selected_pass=sum(x['within_rounding'] for x in cells),max_selected_residual=max(x['absolute_residual'] for x in cells),hypothesis_runs=len(rows),all_cells=len(allcells),source_admission='HOLD',physical_solver_changed=False)
(ev/'independent_audit.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2));sys.exit(1 if errors else 0)
