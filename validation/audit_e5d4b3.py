"""Independent arithmetic/iteration receipt reconstruction; never feeds validation targets into calculation."""
import json, math, sys
from pathlib import Path
j=json.loads(Path(sys.argv[1]).read_text()); counts={}; maxdiff={}
def near(k,a,b):
    assert math.isfinite(a) and math.isfinite(b) and math.isclose(a,b,rel_tol=1e-12,abs_tol=1e-8),(k,a,b)
    counts[k]=counts.get(k,0)+1; maxdiff[k]=max(maxdiff.get(k,0),abs(a-b))
def audit(x,r):
    days=x['CalendarDays']; h=x['DailyRltHours']; u=x['UsageDays']; vv=x['ZoneVolume']; design=x['DesignFlow']; hu=x['HeatingUsageDays']; cu=x['CoolingUsageDays']; period=24*days
    heat=max(0,x['HeatingDemand']-x['HeatingLeEnergy']); cool=max(0,x['CoolingDemand']-x['CoolingLeEnergy'])
    dh=x['ZoneInletHeatingTemperature']-x['RoomHeatingTemperature']; dc=x['RoomCoolingTemperature']-x['ZoneInletCoolingTemperature']
    ah=1000*heat/(u*h*0.34*dh*vv) if u*h else 0; ac=1000*cool/(u*h*0.34*dc*vv) if u*h else 0
    hf=min(design,max(x['HygienicAch'],ah)*vv); cf=min(design,max(x['HygienicAch'],ac)*vv)
    night=min(x['NightFlow'],design)*x['NightHours']; vol=max(hf*h*hu+cf*h*cu,x['HygienicAch']*vv*x['DailyUsageHours']*u)+night
    cubic=vol*(0.8*vol/period+0.2*design)**2
    sf=x['SupplyConstantPressureFraction']; ef=x['ExtractConstantPressureFraction'];
    s=x['SupplySfp']*(sf*vol+(1-sf)*cubic/design**2)/3.6e6; e=x['ExtractSfp']*(ef*vol+(1-ef)*cubic/design**2)/3.6e6
    f=hu/u if u else 0
    pairs={'RequiredHeatingAch':ah,'RequiredCoolingAch':ac,'OperatingHeatingFlow':hf,'OperatingCoolingFlow':cf,
        'HeatingMonthlyAch':hf*h*hu/(period*vv),'CoolingMonthlyAch':cf*h*cu/(period*vv),'NightVolume':night,'IntegratedVolume':vol,
        'MeanFlow':vol/period,'CubicMoment':cubic,'SupplyEnergy':s,'ExtractEnergy':e,'HeatingFanEnergy':(s+e)*f,'CoolingFanEnergy':(s+e)*(1-f),
        'HeatingSupplyFanEnergy':s*f,'CoolingSupplyFanEnergy':s*(1-f),
        'HeatingOutletTemperature':x['ZoneInletHeatingTemperature']-1000*s*f/(0.34*vol),'CoolingOutletTemperature':x['ZoneInletCoolingTemperature']-1000*s*(1-f)/(0.34*vol),
        'HeatingEquivalentCapacityShortfall':max(0,heat-hf*u*h*0.34*dh/1000),'CoolingEquivalentCapacityShortfall':max(0,cool-cf*u*h*0.34*dc/1000),
        'HeatingResidualWithoutPeriod':heat if hu*h==0 else 0,'CoolingResidualWithoutPeriod':cool if cu*h==0 else 0}
    for k,v in pairs.items():near(k,r[k],v)
    expected=((hu*h>0 and max(x['HygienicAch'],ah)*vv>design) or (cu*h>0 and max(x['HygienicAch'],ac)*vv>design) or (x['NightHours']>0 and x['NightFlow']>design) or x['HygienicAch']*vv>design or vol/period>design or vol>design*(max(u*h,x['DailyUsageHours']*u)+x['NightHours'])+1e-7)
    near('CapacityFlag',float(r['CapacityLimited']),float(expected))
    return hf*h*hu/(period*vv),cf*h*cu/(period*vv)+night/(period*vv)
def coil(x,r,y):
    # The independently authored synthetic row is 1000, heating slopes +10, steam 50, cooling 500, cooling slopes -10.
    h=x['DailyRltHours']; t=h-12; d=x['CalendarDays']; fh=1+6.333e-3*t-2.689e-4*t*t+6.940e-6*t**3; fc=1-1.552e-2*t-8.073e-4*t*t-1.302e-5*t**3
    near('SyntheticCoilHeat',y['HeatingEnergy'],max(0,1000+10*(r['HeatingOutletTemperature']-20))*h/12*fh*x['HeatingUsageDays']/d*r['OperatingHeatingFlow']/1000)
    near('SyntheticCoilCool',y['CoolingEnergy'],max(0,500+10*(20-r['CoolingOutletTemperature']))*h/12*fc*x['CoolingUsageDays']/d*r['OperatingCoolingFlow']/1000)
    near('SyntheticSteam',y['SteamEnergy'],50*h/12*x['HeatingUsageDays']/d*r['OperatingHeatingFlow']/1000)
audit(j['SyntheticInput'],j['SyntheticReceipt']);coil(j['SyntheticInput'],j['SyntheticReceipt'],j['Coil'])
for key in ('Coupled','ExplicitCharacteristicCandidate','ShortRun'):
    z=j[key]; pairs=[audit(x,r) for x,r in zip(z['FinalInputs'],z['FinalMonths'])]
    tr=z['Iterations'][-1]
    residual=max(max(abs(a-h),abs(b-c)) for (a,b),h,c in zip(pairs,z['FinalInputHeatingAch'],z['FinalInputCoolingAch']))
    near('FixedPointResidual',tr['MaxAchResidual'],residual);near('AnnualHeat',tr['AnnualHeatingDemand'],sum(x['HeatingDemand'] for x in z['FinalInputs']));near('AnnualCool',tr['AnnualCoolingDemand'],sum(x['CoolingDemand'] for x in z['FinalInputs']));near('AnnualFan',tr['AnnualFanEnergy'],sum(x['SupplyEnergy']+x['ExtractEnergy'] for x in z['FinalMonths']));near('CapacityMonths',tr['CapacityLimitedMonths'],sum(x['CapacityLimited'] for x in z['FinalMonths']))
    assert z['Converged']==(residual<=1e-8) and z['Admission']=='DIAGNOSTIC_ONLY_STATUTORY_HOLD'
    if z['FinalConditioning'] is not None:
        for x,r,y in zip(z['FinalInputs'],z['FinalMonths'],z['FinalConditioning']):coil(x,r,y)
print(json.dumps({'checks':sum(counts.values()),'counts':counts,'maximumAbsoluteDifferenceByQuantity':maxdiff},indent=2))
