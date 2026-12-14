"""Independent scalar reconstruction of E5D4C1 C# receipts. No production source imports."""
import json, math, sys
from pathlib import Path
p=Path(sys.argv[1]); data=json.loads(p.read_text()); fail=[]; counts={}
def check(kind,actual,expected):
    counts[kind]=counts.get(kind,0)+1
    ok=(actual==expected) if isinstance(expected,(bool,str)) or expected is None else (isinstance(actual,(float,int)) and math.isfinite(actual) and math.isclose(actual,expected,rel_tol=1e-12,abs_tol=1e-10))
    if not ok: fail.append(dict(kind=kind,actual=actual,expected=expected))
for r in data['receipts']:
    k=r['kind']; a=r['actual']
    if k=='capacity':
        p,s,t=r['nominal'],r['sink'],r['source']
        coeff={'OutdoorAirToWater':(1,-.00318,.0233,7),'GroundBrineToWater':(1,-.00543,.0275,0),'GroundwaterOrSurfaceWaterToWater':(1,-.00543,0,0),'WastewaterWaterOrBrineToWater':(1,-.00543,0,0),'GroundDirectExchangeToWater':(1,-.00543,.0275,4)}[r['family']]
        x,y,z,t0=coeff; check(k,a,p*(x+y*(s-35)+z*(t-t0)))
    elif k=='partload':
        v=r['volume']/r['nominal']; f=r['fc']
        if r['large']: lo,hi=.974,.999
        elif v==0: lo,hi=.588,.999
        elif v<30: lo,hi=.588+.01*v,.999
        else: lo,hi=.888,.999
        check(k,a,lo+(hi-lo)*max(0,2*f-1))
    elif k=='source':
        expected={'OutdoorAir':r['temp'],'BoreholeBrine':2,'Groundwater':10,'Greywater':30,'MixedWastewater':10,'ExtractAirNoRecovery':20,'ExtractAirWithRecovery':20-(r['eta'] or 0)*(20-r['temp'])}[r['sourceKind']]
        check(k,a,expected)
    elif k=='energy':
        # Carnot heat-pump COP, adjusted at part load; drive and extracted environmental heat.
        full=r['quality']/(1-(r['source']+273.15)/(r['sink']+273.15)); cop=full*r['pl']*r['modulation']; drive=r['heat']/cop
        for field,x in [('FullLoadCop',full),('PartLoadCop',cop),('DeliveredHeatKilowattHours',r['heat']),('DriveEnergyKilowattHours',drive),('EnvironmentalHeatKilowattHours',r['heat']-drive)]:check(k,a[field],x)
    elif k=='export':
        g=r['chp']+r['pv']; direct=min(g,r['demand']); ex=g-direct; closed=ex==0 or r['demand']==0 or r['chp']==0 or r['pv']==0
        for field,x in [('GrossProducedKilowattHours',g),('DirectUseKilowattHours',direct),('ExportKilowattHours',ex),('ComponentExportAttributionSourceClosed',closed),('ChpExportKilowattHours',(r['chp'] if r['demand']==0 else ex if r['pv']==0 else 0) if closed else None),('PhotovoltaicExportKilowattHours',(r['pv'] if r['demand']==0 else ex if r['chp']==0 else 0) if closed else None)]:check(k,a[field],x)
    elif k=='chp':
        p=r['nominal']; q=r['heat']; time=q/p; avail=r['days']*24; overall=.8+.015*math.log10(p); thermal=overall*(1-.364); electric=q*.364/(1-.364); loss=q*(r['ratio']/overall-1)+p*r['standby']*(avail-time)
        for field,x in [('RequiredCombinedHeatKilowattHours',q),('ElectricalGenerationKilowattHours',electric),('GenerationLossKilowattHours',loss),('FinalFuelEnergyKilowattHours',q+electric+loss),('LoadFactor',time/avail),('CarrierConservationResidualKilowattHours',0)]:check(k,a[field],x)
    else: raise ValueError(k)
report={'checks':sum(counts.values()),'passed':sum(counts.values())-len(fail),'failed':len(fail),'counts':counts,'failures':fail}
print(json.dumps(report,indent=2)); sys.exit(bool(fail))
