#!/usr/bin/env python3
"""Independent reconstruction from actual monthly C# receipts, not from Part 2 targets."""
import collections,json,math,pathlib,sys
out=pathlib.Path(sys.argv[1]); cases=json.loads((out/'service-balance-trace.json').read_text()); counts=collections.Counter(); failures=[]; skipped=collections.Counter(); contradictions=[]; mismatches=[]; maxerr=collections.defaultdict(float)
def near(k,x,y):
 counts[k]+=1; err=abs(x-y); maxerr[k]=max(maxerr[k],err)
 if not (math.isfinite(x) and math.isfinite(y) and math.isclose(x,y,rel_tol=1e-10,abs_tol=1e-7)): failures.append({'case':cid,'month':i+1,'equation':k,'actual':x,'expected':y,'delta':x-y})
for case in cases:
 cid=case['id']; ms=case['data']['months']; assert len(ms)==12
 gamma=[m['period']['rawGammaH'] for m in ms]
 resolved=[v if v>=0 else next(gamma[(i+j)%12] for j in range(1,13) if gamma[(i+j)%12]>0) for i,v in enumerate(gamma)]
 for i,m in enumerate(ms):
  b,p,c=m['balance'],m['period'],m['circuit']; a=b['numericalParameter']; f=b['heatingFraction']; u=b['utilization']; ql=b['signedHeatTransfer']; qg=b['baseGains']; dhw=b['finalDhwRecovery']; rec=m['recoverableHeating']+dhw+m['recoverableSolar']+m['recoverableAir']
  near('Eq59 operating days',b['heatingDays'],p['calendarDays'] if p['usefulHeatingProxyPositive'] else 0)
  near('Eq61 raw gamma',p['rawGammaH'],(p['baseHeatGainsHeatingKilowattHours']+p['recoverableDhwLossesKilowattHours'])/p['heatTransferHeatingKilowattHours'])
  near('Eq61 cyclic negative replacement',p['resolvedGammaH'],resolved[i])
  # Independent H5050-1 §7.4.1 Eq48-57 real-state decision (B8110 provides a).
  raw=p['rawGammaH']; gain0=p['baseHeatGainsHeatingKilowattHours']+p['recoverableDhwLossesKilowattHours']; loss0=p['heatTransferHeatingKilowattHours']
  if raw>2 or (raw<=0 and gain0>0): h5050=0
  else:
   eta0=a/(a+1) if abs(raw-1)<=1e-12 else (1-raw**a)/(1-raw**(a+1)) if raw>0 else 1
   h5050=max(0,loss0-eta0*gain0)
  near('H5050 Eq55-57 heated-month state',int(p['usefulHeatingProxyPositive']),int(h5050>1e-12))
  lim=(a+1)/a; lo,hi=sorted([(resolved[i]+resolved[(i-1)%12])/2,(resolved[i]+resolved[(i+1)%12])/2]); g=resolved[i]
  frac=1 if hi<lim else 0 if lo>lim else .5*(lim-lo)/(g-lo) if g>lim else .5+.5*(lim-g)/(hi-g)
  near('Eq60-63 heating fraction',f,frac)
  if (f>1e-12)!=bool(b['heatingDays']): contradictions.append({'case':cid,'month':i+1,'days':b['heatingDays'],'fraction':f})
  if c and c['pipeAudit']:
   t=c['pipeAudit']; dc=max(0,c['meanHeatingCircuitTemperatureCelsius']-t['conditionedRoomTemperatureCelsius']); du=max(0,c['meanHeatingCircuitTemperatureCelsius']-t['unconditionedRoomTemperatureCelsius']); pc=dc*t['conditionedConductanceWattsPerKelvin']; pu=du*t['unconditionedConductanceWattsPerKelvin']; hours=b['heatingDays']*t['dailyOperatingHours'];
   near('Eq1 unconditioned temperature',t['unconditionedRoomTemperatureCelsius'],(t['conditionedRoomTemperatureCelsius']+c['monthlyOutdoorTemperatureCelsius'])/2)
   near('Eq2 mean circuit temperature',c['meanHeatingCircuitTemperatureCelsius'],(c['flowTemperatureCelsius']+c['returnTemperatureCelsius'])/2)
   near('Eq69 conditioned delta',c['conditionedTemperatureDifferenceKelvin'],dc); near('Eq70 unconditioned delta',c['unconditionedTemperatureDifferenceKelvin'],du)
   near('Eq67 conditioned power',t['conditionedPipePowerWatts'],pc); near('Eq68 unconditioned power',t['unconditionedPipePowerWatts'],pu)
   near('Eq66 total loss',m['heatingDistribution'],(pc+pu)*hours/1000); near('Eq66 conditioned loss',c['conditionedDistributionLossKilowattHours'],pc*hours/1000)
   near('Annex D distribution ledger',c['totalDistributionLossKilowattHours'],m['heatingDistribution'])
   # Independently transcribed gas fixture geometry from H5056-2 Tables 2 / 15,
   # Part 1 Tables 25-28. Residential BF=0.8 BGF; no target energy used.
   preset=case['data']['preset']; annex=case['data']['annexD']; n=annex['unitCount'] if annex else 1
   if preset in ('EfhGasCombination70_55','MfhGasCombinationPost1994'):
    bgf=case['data']['area']/n; bf=.8*bgf; ld=7.5+.048*bf; lr=.1*bf; lb=.7*bf
    if preset=='EfhGasCombination70_55':
     kc=n*(lr*.45*1.13+lb*.842*1.04); ku=n*ld*.45*1.25; flow,ret=70,55
    else:
     diamd=20 if bgf<250 else 50 if bgf<1000 else 70; diamr=20 if bgf<250 else 30 if bgf<1000 else 40
     kc=n*lb*.30*1.13; ku=n*(ld*(.0249*diamd+.344)*1.20+lr*(.0249*diamr+.344)*1.10); flow,ret=60,35
    near('Gas Tables 25-28 conditioned conductance',t['conditionedConductanceWattsPerKelvin'],kc); near('Gas Tables 25-28 unconditioned conductance',t['unconditionedConductanceWattsPerKelvin'],ku)
    limit=c['heatingLimitTemperatureCelsius']; load=max(0,(limit-c['monthlyOutdoorTemperatureCelsius'])/(limit-c['normalOutdoorTemperatureCelsius'])); theta=t['conditionedRoomTemperatureCelsius']
    tau=p['timeConstantHeatingHours']; conductance=m['transmissionConductance']+m['ventilationConductance']
    near('Gas Eq6 heating limit',limit,theta-(15+tau)*(max(0,b['baseGains'])+b['preBalanceDhwRecovery'])/((30+tau)*conductance*.001*24*p['calendarDays']))
    near('Gas Eq64-65 emission loss',m['heatingEmission'],1.13*bf*n*b['heatingDays']*t['dailyOperatingHours']/1000)
    near('Gas Eq5 heating circuit load',c['heatingCircuitLoad'],load); near('Gas Eq3 flow',c['flowTemperatureCelsius'],theta+load**(1/1.3)*(flow-theta)); near('Gas Eq4 return',c['returnTemperatureCelsius'],theta+load**(1/1.3)*(ret-theta))
  else: skipped['no resolved hydronic pipe receipt']+=1
  if c: near('Eq20 recovery',m['recoverableHeating'],m['heatingEmission']+c['conditionedDistributionLossKilowattHours']+m['conditionedHeatingStorage'])
  if m['conditionedDhwDistribution'] is not None:
   near('Eq29 DHW distribution partition',m['dhwDistribution'],m['conditionedDhwDistribution']+m['unconditionedDhwDistribution']+m['dhwBranch']);near('Eq21 DHW recovery',dhw,m['dhwEmission']+m['conditionedDhwDistribution']+m['dhwBranch']+m['conditionedDhwStorage'])
  if abs(b['preBalanceDhwRecovery']-dhw)>1e-7: mismatches.append({'case':cid,'month':i+1,'pre':b['preBalanceDhwRecovery'],'final':dhw,'delta':dhw-b['preBalanceDhwRecovery']})
  l=max(0,ql*f); gain=max(0,qg*f)+rec; ratio=gain/l if l else (math.inf if gain else 0)
  eta=0 if math.isinf(ratio) else a/(a+1) if abs(ratio-1)<=1e-12 else (1-ratio**a)/(1-ratio**(a+1))
  near('Eq17-19 utilization',u,eta)
  if b['boundaryMode']=='ReconciledProductionPhysicalBalance':
   inlet=max(0,l+m['heatingEmission']+m['heatingDistribution']+m['heatingStorage']+m['airLoss']-m['solarHeating']-b['directAirHeatingSupply']-u*(max(0,qg*f)+rec))
   near('Eq74 heating generator inlet',b['requiredHeating'],inlet)
   final=max(0,ql*f+m['heatingEmission']+m['heatingDistribution']+m['heatingStorage']+m['heatingGeneration']+m['airLoss']-m['solarHeating']-m['environmentHeating']-u*(qg*f+rec))
   near('Eq15 heating final',m['heatingComponent'],final)
  else: skipped['alternate demand boundary']+=1
  near('Eq38 DHW generator inlet',b['requiredDhw'],max(0,b['usefulDhw']+m['dhwEmission']+m['dhwDistribution']+m['dhwStorage']-m['solarDhw']-.5*(b['dhwDistributionAuxiliaryBeforeGeneration']+b['dhwExchangerAuxiliaryBeforeGeneration'])))
  near('Eq16 DHW final',m['dhwComponent'],max(0,b['usefulDhw']+m['dhwEmission']+m['dhwDistribution']+m['dhwStorage']+m['dhwGeneration']-m['solarDhw']-m['environmentDhw']-.5*(m['dhwDistributionAux']+m['dhwExchangerAux'])))
  near('Eq14 HEB closure',m['heb'],m['heatingComponent']+m['dhwComponent']+m['auxHeating']+m['auxDhw'])
  if m['generatorInlet'] is not None:near('Generator inlet handoff',m['generatorInlet'],b['requiredHeating']+b['annexBAdditionalGenerationHeat'])
  if m['generation']:
   near('Heating generator receipt',m['generation']['requiredHeatingKilowattHours'],m['generatorInlet']);near('DHW generator receipt',m['generation']['requiredDhwKilowattHours'],b['requiredDhw'])
report={'status':'PASS_ARITHMETIC_ONLY' if not failures else 'FAIL_RECEIPT_RECONCILIATION','cases':len(cases),'months':sum(len(c['data']['months']) for c in cases),'checks':sum(counts.values()),'failed':len(failures),'checksByEquation':dict(counts),'maxAbsoluteDifferenceByEquation':dict(maxerr),'skipped':dict(skipped),'failures':failures,'operatingPeriodDisagreements':contradictions,'prePostDhwRecoveryDifferences':mismatches,'claimBoundary':'Arithmetic of exported inputs only. No equivalence of the unresolved source assumptions or independent Part 2 numerical acceptance is implied.'}
print(json.dumps(report,indent=2));sys.exit(0 if not failures else 2)
