#!/usr/bin/env python3
"""Reproducible, bounded ordinary Calculate route audit. No dynamic reachability claim."""
import collections, json, pathlib, re, hashlib, sys
R=pathlib.Path(__file__).resolve().parents[2]
G=R/'src/IVANCALC.Eaw.Grasshopper'; C=G/'Components/Calculation/CanonicalComponents.cs'; A=G/'Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs'
c=C.read_text(encoding='utf-8-sig'); a=A.read_text(encoding='utf-8-sig')
def require(ok,message):
 if not ok: raise RuntimeError(message)
require(c.count('BuildingEnergyCalculationCoordinator.ResolveOrdinaryRoute(model, requested)')==1,'Route selection must be singular')
require(c.count('BuildingEnergyCalculationCoordinator.ExecuteOrdinary(')==1,'Ordinary execution handoff must be singular')
require(c.count('BuildingEnergyCalculationCoordinator.NotRunOrdinary(')==1,'Disabled handoff must be singular')
require(c.count('BuildingEnergyCalculationCoordinator.HasNonAustrianHourlyUse(resolved)')==1,'Availability uses shared predicate')
require('HourlyAtMonthlyBridgeRuntime.MaterializeMonthlyClimate(' not in c,'Host still materializes climate')
require('SourceModelFingerprint = model.ValueFingerprint' not in c,'Host still rewrites result identity')
require(c.index('if (!EawDataAccess.Boolean(da, 1, true))')<c.index('BuildingEnergyCalculationCoordinator.ExecuteOrdinary('),'Run guard must precede execution')
require(c.count('AhuSourceRegistry.Present(model.Systems?.PhysicalProfileSources)')==1,'Active multi-AHU host gate roster changed')
require('requested!="ISO52016" || available.Count!=1 || available[0]!="ISO52016"' in c,'Pre-fallback shared AHU guard lost')
segment=a[a.index('internal static EnergyAssessmentExecution ExecuteOrdinary('):a.index('internal static void RejectNativeAirNetworkOutsideHourly(')]
for phrase in ['HourlyAtMonthlyBridgeRuntime.MaterializeMonthlyClimate(', 'UnsupportedMonthlyExecution(', 'ExecuteNativeMonthly(', 'ExecuteSiaCanonicalMonthly(', 'ExecuteLegacyIso13790(', 'SourceModelFingerprint = model.ValueFingerprint']:
 require(segment.count(phrase)==1,'Ordinary dispatch invariant: '+phrase)
require('ExecuteHourlyAggregatedMonthly' not in segment and 'PhysicalHourlyCalculationCoordinator' not in segment and 'ReferenceComparisonRuntime' not in segment,'Ordinary dispatch includes non-ordinary route')
# Census of lexical references, including declarations, tests and scripts. Deliberately not a dynamic call graph.
names=['ExecuteOrdinary','ResolveOrdinaryRoute','NotRunOrdinary','ExecuteNativeMonthly','ExecuteNativeMonthlyAsync','ExecuteSiaCanonicalMonthly','ExecuteLegacyIso13790','ExecuteLegacyIso13790Async','ExecuteHourlyAggregatedMonthly','ExecuteHourlyAggregatedMonthlyAsync','ExecuteComplete','ExecuteCompleteAsync','RejectNativeAirNetworkOutsideHourly','ExecuteNativeAirNetworkThermalPreview','AssertCalculatePayload','ApplyToModel','PrepareNativeRequest']
pat=re.compile(r'\b('+'|'.join(names)+r')\s*\('); refs=collections.defaultdict(list)
for folder in ('src','tests','tools','validation','scripts'):
 for p in sorted((R/folder).rglob('*')):
  if p.suffix not in ('.cs','.py','.ps1','.sh','.bat') or any(x in ('bin','obj','__pycache__') for x in p.relative_to(R).parts) or p==pathlib.Path(__file__).resolve(): continue
  for i,line in enumerate(p.read_text(encoding='utf-8-sig',errors='replace').splitlines(),1):
   for m in pat.finditer(line): refs[m[1]].append({'path':p.relative_to(R).as_posix(),'line':i})
# This method is retained because tests exercise it, not because it is an ordinary route.
agg=refs['ExecuteHourlyAggregatedMonthly']; require(any(x['path'].startswith('tests/') for x in agg),'Historical aggregation regression lost')
require(not any(x['path'].startswith('src/') and x['path']!=A.relative_to(R).as_posix() for x in agg),'Aggregation unexpectedly used by another production source')
lock=json.loads((R/'build/native/source-lock.json').read_text());require(lock['format']=='EPB-NATIVE-INPUTS-2','Native lock version mismatch')
result={'status':'PASS_DEFINED_D2_STATIC_SCOPE','ordinary_routes':['AustrianMonthly','AustrianMonthlyFromEpw','SiaMonthly','Iso13790','Iso52016'],'ordinary_route_decisions':1,'redundant_host_ahu_guard_removed':1,'calculation_operators_removed':0,'inventory_kind':'lexical references including declarations; not whole-program reachability','references':dict(sorted(refs.items())),'retained':['native AT monthly','SIA canonical monthly','ISO13790','ISO52016','non-AT hourly aggregation for regression','research and reference comparison','owner validation and downstream H5050 settlement']}
if '--write' in sys.argv:
 (R/'audit/clean_d2/route-inventory.json').write_text(json.dumps(result,indent=2)+'\n')
else:
 frozen=json.loads((R/'audit/clean_d2/route-inventory.json').read_text());require(frozen==result,'Route inventory differs from frozen audit; inspect and update explicitly')
print(json.dumps({k:v for k,v in result.items() if k!='references'} | {'lexical_reference_sites':sum(len(v) for v in refs.values()),'native_lock_records':len(lock['files'])},indent=2))
