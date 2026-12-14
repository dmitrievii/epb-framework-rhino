#!/usr/bin/env python3
"""Independent arithmetic reconstruction, not closure of Eq.114 no-storage analogy.
Inputs are exported upstream demand, temperatures, heating days, and service receipts.
No published HEB targets used as calculation inputs.
"""
import json, math, pathlib, sys, statistics
p=pathlib.Path(sys.argv[1]); traces=json.loads((p/'gas-equation-trace.json').read_text()); r=json.loads((p/'H5056_2_FINAL_RECERTIFICATION_113.json').read_text()); cases={x['id']:x for x in r['cases']}
assert len(traces)==8
count=0; maxdiff=0.; records=[]; branches={'low':0,'high':0}
def near(a,b,label):
 global count,maxdiff
 if not math.isclose(a,b,rel_tol=1e-10,abs_tol=1e-7):raise AssertionError((label,a,b))
 count+=1;maxdiff=max(maxdiff,abs(a-b))
for trace in traces:
 data=trace['data']; ms=data['months']; a=data['area']; annex=data['annexD']; n=annex['unitCount'] if annex else 1; bf=.8*a/n
 if annex:
  assert n==36 and data['fixtureBuildingDwellingCount']==10; near(annex['meanUnitGrossFloorAreaSquareMetres'],a/36,'Annex D mean BGF')
  near(annex['meanUnitReferenceFloorAreaSquareMetres'],bf,'Annex D mean BF')
 assert len(ms)==12
 annual_h=sum(m['generation']['requiredHeatingKilowattHours'] for m in ms); days=sum(m['heatingDays'] for m in ms)
 standby_component=0.; cycling=0.; prin=0.
 for m in ms:
  g=m['generation']; qh=g['requiredHeatingKilowattHours']; qt=g['requiredDhwKilowattHours']; qc=qh+qt; power=24.; hours=g['availableHours']; t=m['month']; ratio=qt/qc if qc else 0
  eta100=(89+math.log10(power))/100; eta30=(84+math.log10(power))/100
  theta_dhw=23+37*(1-math.exp(-bf/1550)); theta=max(40,g['meanHeatingCircuitTemperatureCelsius']+(theta_dhw-g['meanHeatingCircuitTemperatureCelsius'])*ratio); room=g['generatorRoomTemperatureCelsius']; qbb=max(0,.018*(theta-room)/50)
  runtime=qc/(power*n); load=min(1,runtime/hours) if hours else 0.; standby=max(0,hours-runtime)
  def principal(qbb):
   if load>=.3: b=(load-.3)/.7*(1.11/eta100-.3*1.11/eta30-.7)+.3*1.11/eta30-.3
   else:b=load*(1.11/eta30-1-qbb/.3)+qbb
   return max(0,b*power*hours*n)
  main=principal(qbb); standby_component+=main-principal(0); prin+=main; branches['low' if load<.3 else 'high']+=1
  factor_tw=min(.8,5/(1.25*bf)**.35); factor_h=min(.5,150/(1.25*bf)**.9)
  cyc_tw=.25*.5*factor_tw*qt; cyc_h=.25*.5*factor_h*annual_h*m['heatingDays']/days if days else 0.; cyc=.6*(cyc_h+cyc_tw); cycling+=cyc
  for k,v in [('eta100',eta100),('eta30',eta30),('requiredCombinedKilowattHours',qc),('dhwShare',ratio),('heatingShare',qh/qc if qc else 0),('dhwTemperatureBasisCelsius',theta_dhw),('combinedBoilerMeanTemperatureCelsius',theta),('standbyLossFraction',qbb),('runtimeHours',runtime),('standbyHours',standby),('loadFactor',load),('boilerOrHeatExchangerLossKilowattHours',main),('dhwCyclingFactor',factor_tw),('dhwCyclingLossKilowattHours',cyc_tw),('heatingCyclingLossKilowattHours',cyc_h),('combinedCyclingLossKilowattHours',cyc),('heatingGenerationLossKilowattHours',(main+cyc)*(qh/qc if qc else 0)),('dhwGenerationLossKilowattHours',(main+cyc)*ratio),('combinedGenerationLossBeforeAllocationKilowattHours',main+cyc),('dhwCyclingStorageVolumePerSystemLitres',0),('dhwStorageBridgeMinutes',0)]:near(g[k],v,trace['id']+f' month {t} '+k)
  assert not g['eq114PrintedStorageTemperatureIsDefined']
  near(m['heb'],m['heatingComponent']+m['dhwComponent']+m['auxHeating']+m['auxDhw'],trace['id']+' HEB identity')
 target=cases[trace['id']]['officialAnnualSpecificKWhM2a']; actual=sum(m['heb'] for m in ms)/a
 records.append({'id':trace['id'],'actualHEB':actual,'targetHEB':target,'signedResidual':actual-target,'principalLossSpecific':prin/a,'standbyContributionSpecificFixedInputs':standby_component/a,'combinedCyclingSpecific':cycling/a,'residualExcludingStandbyAndCyclingAtFixedInputs':actual-target-(standby_component+cycling)/a,'serviceUnits':n})
print(json.dumps({'status':'PASS_ARITHMETIC_ONLY_SOURCE_HOLD','vectors':len(traces),'months':96,'assertions':count,'maxAbsoluteComparisonDelta':maxdiff,'loadBranches':branches,'records':records,'claimBoundary':'Independent reconstruction conditional on Eq.48 analogy, zero-storage cycling limit and upstream service/temperature receipts; removal of standby/cycling is diagnostic sensitivity only, not a recalculation or proposed normative correction.'},indent=2))
