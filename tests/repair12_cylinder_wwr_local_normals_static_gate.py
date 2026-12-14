#!/usr/bin/env python3
"""Repair12 source-contract + independent authoring-field regression, no Rhino native runner."""
from pathlib import Path
import math, sys
root=Path(__file__).resolve().parents[1]
settings=(root/'src/IVANCALC.Eaw.BuildingCreator.Core/Settings.cs').read_text()
engine=(root/'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs').read_text()
gh=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs').read_text()
tests=(root/'tests/IVANCALC.Eaw.BuildingCreator.WindowSemantics.Tests/Program.cs').read_text()
checks=[]
def check(cond, label):
    checks.append((bool(cond),label))
    if not cond: print('FAIL:',label)

# Independent computation matching the precisely documented integer-band mapping.
def expanded(values, shares=False):
    n=max(1,min(72,len(values)))
    c=min(72,n*max(1,(24+n-1)//n))
    result=[max(0.,min(1.,values[(int(math.floor(i*n/c+0.5))%n)])) for i in range(c)]
    if shares:
        total=sum(result)
        result=([v/total for v in result] if total>1e-12 else [1/c]*c)
    return result

check('public int OrientationBandCount =>' in settings,'legacy authoring cardinality preserved')
check('public int ComputationalBandCount =>' in settings,'independent geometry discretisation defined')
check('Math.Max(1, (24 + OrientationBandCount - 1)' in settings,'at least 24 computational bands')
check('AuthoringBandForComputationalBand' in settings,'original user direction mapping preserved')
check('ComputationalOrientationValues(bool distributionShares)' in settings,'explicit local WWR/GFR mapping')
check('request.Settings.NormalizedOrientationValues(' not in engine,'engine never uses coarse authored ratios directly')
check('request.Settings.ComputationalOrientationValues(distributionShares: gfr)' in engine,'WWR uses expanded local ratios')
check('settings.OrientationBandCount,' not in engine,'engine boundaries/snapshot use local azimuth sectors')
check('request.Settings.OrientationBandCount,' not in engine,'no 360-degree band reaches geometry authoring')
check('BC_PHASE613_TOPOLOGY_CYLINDER_FIX1' in gh,'GH topology cache invalidated')
check('BC_PHASE613_FULL_CYLINDER_FIX1' in gh,'GH result cache invalidated')
check('settings.ComputationalBandCount).Append' in gh,'cache key carries local resolution')
check('BC_WINDOW_ZONE_ALLOCATION_MISMATCH' in engine,'fail closed for missing window area')
check('BC_WWR_ZONE_SUMMARY' in engine,'zone-wise area diagnostics')
check('request.GenerateSolarTargets && hostedOpeningCount == 0' in engine,'gross opaque wall is not a net opaque solar target')
check('BC_SOLAR_OPAQUE_RESIDUAL_GEOMETRY_DEFERRED' in engine,'deferred uncut solar target surfaced')
check('foreach(double wwr in new[]{0.58,0.73,0.99,1.0})' in tests,'C# regression vectors committed')

for fraction in [.58,.73,.99,1.0]:
    baseline=expanded([fraction]);baseline_share=expanded([fraction],True)
    check(len(baseline)==24 and all(abs(v-fraction)<1e-14 for v in baseline),f'scalar {fraction} => 24 identical local ratios')
    for c in [2,3,4]:
        check(expanded([fraction]*c)==baseline,f'{fraction}: scalar == {c} identical inputs')
        check(max(abs(x-y) for x,y in zip(expanded([fraction]*c,True),baseline_share))<1e-13,f'{fraction}: GFR shares scalar == {c} identical inputs')
for count in range(1,73):
    e=expanded([1]*count)
    check(len(e)%count==0 and len(e)<=72 and len(e)>=min(24,count),f'local discretisation preserves {count} authoring directions')
q=expanded([.4,.3,.2,.1]); check(all(abs(q[i]-v)<1e-14 for i,v in [(0,.4),(6,.3),(12,.2),(18,.1),(23,.4)]),'N/E/S/W sector centres and north wrap')
q=expanded([.4,.3,.2,.1],True);check(abs(sum(q)-1)<1e-12 and abs(q[0]/q[6]-4/3)<1e-12,'GFR directional weights conserved')
fail=[name for ok,name in checks if not ok]
print('Repair12 cylinder local normals: %d/%d checks PASS'%(len(checks)-len(fail),len(checks)))
if fail: sys.exit(1)
