"""Independently reconstruct E5D4B2 targeted fan and cooling receipts, not solver inputs.
Usage: python validation/audit_e5d4b2.py <targeted-receipts.json>"""
import json, math, sys
from pathlib import Path
r=json.loads(Path(sys.argv[1]).read_text()); counts={}; max_abs={}
def near(group,a,b):
    assert math.isfinite(a) and math.isfinite(b)
    assert math.isclose(a,b,rel_tol=1e-12,abs_tol=1e-8),(group,a,b)
    counts[group]=counts.get(group,0)+1
    max_abs[group]=max(max_abs.get(group,0),abs(a-b))
months='January February March April May June July August September October November December'.split()
days=[31,28,31,30,31,30,31,31,30,31,30,31]
for m,x in enumerate(r['fan']):
    V=x['IntegratedVolume']; design=x['DesignFlow']; cubic=V*(.8*V/(24*days[m])+.2*design)**2
    near('VVS cubic moment',x['CubicFlowMoment'],cubic)
    near('Supply energy',x['SupplyEnergy'],1800*(.2*V+.8*cubic/design**2)/3.6e6)
    near('Extract energy',x['ExtractEnergy'],900*(.8*V+.2*cubic/design**2)/3.6e6)
    near('Night runtime',x['NightHours'],20 if m==6 else 0)
for x in r['cooling']:
    for m in x['generation']['Machines']:
        coefficient=m['EnergyEfficiencyRatio'] or m['AbsorptionThermalRatio']; plv=m['PartLoadFactor'];
        for name in months: near('Machine energy',m['MonthlyFinalEnergy'][name],m['MonthlyAllocatedGeneratorUsefulCooling'][name]/(coefficient*plv))
        near('Annual machine energy',m['AnnualFinalEnergyKilowattHours'],sum(m['MonthlyFinalEnergy'].values()))
    for p in [x['pumps']['StaticCircuit'],x['pumps']['RltCircuit']]:
        power=p['DesignPressurePascal']*p['DesignVolumeFlowCubicMetresPerSecond']/1000
        near('Hydraulic power',p['HydraulicPowerKilowatts'],power)
        for name in months:
            beta=p['MonthlyLoadFactor'][name]; h=p['MonthlyOperatingHours'][name]
            hydraulic=power*h*beta*p['HydraulicBalancingFactor']; effort=p['PumpEfficiencyFactor']*(p['ControlCoefficient1']+p['ControlCoefficient2']/beta) if beta>0 else 0
            near('Hydraulic energy',p['MonthlyHydraulicEnergy'][name],hydraulic)
            near('Pump effort',p['MonthlyDistributionEffortFactor'][name],effort)
            near('Pump electricity',p['MonthlyPumpElectricity'][name],hydraulic*effort)
        near('Annual pump electricity',p['AnnualPumpElectricityKilowattHours'],sum(p['MonthlyPumpElectricity'].values()))
print(json.dumps({'checks':sum(counts.values()),'counts':counts,'maximumAbsoluteDifferenceByQuantity':max_abs},indent=2))
