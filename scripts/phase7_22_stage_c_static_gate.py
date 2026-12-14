#!/usr/bin/env python3
from __future__ import annotations
from pathlib import Path
import json, re, sys

ROOT=Path(__file__).resolve().parents[1]
checks=[]
def check(name, cond, detail=''):
    checks.append((name,bool(cond),detail))
    print(('PASS' if cond else 'FAIL'), '|', name, (('| '+detail) if detail else ''))

def text(rel): return (ROOT/rel).read_text(encoding='utf-8')

epb=text('src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs')
canon=text('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs')
resolved_comp=text('src/IVANCALC.Eaw.Grasshopper/Components/Building/ResolvedEpbModelComponent.cs')
tb_comp=text('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EpbThermalBalanceComponent.cs')
model_contract=text('src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs')
resolved=text('src/IVANCALC.Eaw.BuildingIntegration/Building/ResolvedEpbModel.cs')
assign=text('src/IVANCALC.Eaw.BuildingIntegration/Envelope/ConstructionAssignment.cs')
hourly=text('src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/Iso52016HourlyMaterializer.cs')
ground=text('src/IVANCALC.Eaw.BuildingIntegration/Envelope/GroundAudit.cs')
stageb=text('src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicalComponents.cs')
runtime=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs')
phase44=text('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs')
reader=text('src/IVANCALC.Eaw.Grasshopper/Components/Results/ThermalBalanceResultsComponent.cs')
workflow=text('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs')
csproj=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
contract=json.loads(text('specification/phase4/grasshopper_component_contract_v1.json'))
calc=next(x for x in contract['components'] if x['contractId']=='eaw.calculate.complete')

check('Stage-C baseline retained in alpha.3-or-later cumulative package', bool(re.search(r'<Version>0\.7\.22-alpha\.(?:[3-9]|[1-9][0-9]+)</Version>', csproj)))
check('EPB Model primary production component', '"EPB Model", "EPB Model"' in epb and '"EAW", "06 Calculate"' in epb and 'GH_Exposure.primary' in epb)
check('EPB Model has Building Model input', 'AddGenericParameter("Building Model"' in epb)
check('EPB Model has Construction Context input', 'AddGenericParameter("Construction Context"' in epb)
check('EPB Model has Climate input', 'AddGenericParameter("Climate"' in epb)
check('EPB Model has Indoor Conditions input', 'AddGenericParameter("Indoor Conditions"' in epb)
check('EPB Model has Systems input', 'AddGenericParameter("Systems"' in epb)
registration=epb[epb.index('protected override void RegisterInputParams'):epb.index('protected override void RegisterOutputParams')]
check('EPB Model exposes no Ground Audit', 'Ground Audit' not in registration)
check('EPB Model exposes no public qV,zy / Interzone Airflow', 'qV' not in registration and 'Interzone Airflow' not in registration)
check('EPB Model derives hourly ground internally', 'ground: null' in epb and 'Ground Audit and qV,zy are deliberately not public Stage-C inputs' in epb)
check('EPB Model leaves interzone qV unsupplied', 'interzoneAirflows: null' in epb)
check('Accepted status declares route and readiness', 'Accepted · AT_NORMATIVE' in epb and 'Accepted · HOURLY_EPW' in epb and 'FailClosed/Pending' in epb)

# Legacy visible duplicates leave the production palette.
project_slice=canon[canon.index('public sealed class EawProjectModelComponent'):canon.index('public sealed class EawGeometryZoneComponent')]
check('legacy Model hidden', 'GH_Exposure.hidden' in project_slice)
check('legacy Resolved EPB Model hidden', 'GH_Exposure.hidden' in resolved_comp)
check('legacy Thermal Balance hidden', 'GH_Exposure.hidden' in tb_comp)
check('canonical calculation visible name is Calculate', calc['name']=='Calculate' and calc['nickname']=='Calculate')
check('Calculate keeps frozen GUID', calc['componentGuid'].lower()=='fa3c305d-a701-5479-bcc3-73e5e9c327ce')
check('EawModel carries Stage-C resolved payload', 'EawResolvedEpbModel? ResolvedEpbModel' in model_contract and 'IsEpbModelRegistered' in model_contract)
check('Calculate dispatches Stage-C payload', 'model.ResolvedEpbModel is not null' in canon and 'StageCCalculateRuntime.ExecuteAsync' in canon and 'StageCCalculateRuntime.Execute(model' in canon)
check('Validate Model dispatches Stage-C validation', 'return StageCCalculateRuntime.Validate(model)' in phase44)
check('Stage-C result retains typed ThermalBalance', 'ThermalBalance = thermal' in runtime)
check('Stage-C result retains typed ThermalSummary', 'EpbThermalBalanceSummaryReader.Read(thermal)' in runtime)
check('Stage-C result is explicit M2-only closure', 'M2CalculatedOnly' in runtime and 'DownstreamSystems' in runtime)

# Ground resolution is internal and mixed-use-safe.
check('mixed-use Ground Audit overload exists', 'IReadOnlyDictionary<string,EawUseContextDefinition> useByZoneId' in ground)
check('ground multi-use ambiguity fails closed', 'ERROR:GROUND_REGION_MULTI_USE_CRITERIA_AMBIGUOUS' in ground)
check('Resolved EPB Model auto-materializes ground', 'GroundAuditMaterializer.Calculate(construction, climate, useByZoneId)' in resolved)
check('ground readiness participates in IsResolved', '&& GroundReady' in resolved)

# Interim volumetric capacity requested by the user: sum(kappa*A)/V and J->Wh /3600.
check('zone capacity typed result exists', 'EawZoneThermalCapacityResolution' in resolved)
check('zone capacity uses net opaque boundary area', 'boundary.NetOpaqueAreaM2' in resolved)
check('zone capacity sums kappa times area', 'kappa.Value * boundary.NetOpaqueAreaM2' in resolved)
check('zone capacity divides by zone volume', 'totalJPerK / zone.VolumeM3' in resolved)
check('zone capacity converts J to Wh exactly', 'jPerM3K / 3600d' in resolved)
check('zone capacity explicitly marked interim non-normative owner', 'EAW_STAGE_C_INTERIM_SUM_KAPPA_AREA_DIV_VOLUME' in resolved and 'not\n/// attributed to ISO 52016/13786' in resolved)

# Thermal bridges: numerical ownership must never be duplicated across multiple zones.
check('thermal-bridge zone allocation contract exists', 'EawThermalBridgeZoneAllocation' in assign)
check('linear bridge carries zone allocations', 'ResolvedZoneAllocations' in assign)
check('allocation validates exact global conductance preservation', 'THERMAL_BRIDGE_ZONE_ALLOCATION_SUM_MISMATCH' in assign and 'globalConductanceWattsPerKelvin' in assign)
check('ambiguous multi-zone bridge requires allocation', 'THERMAL_BRIDGE_ZONE_ALLOCATION_REQUIRED' in assign)
check('hourly materializer consumes explicit allocations', 'ResolvedZoneAllocations.Where' in hourly)
check('old full-value-per-each-zone pattern removed', 'if(x.ResolvedZoneIds.Contains(zoneId,StringComparer.Ordinal))h+=x.Performance.ConductanceWattsPerKelvin' not in hourly)
check('TB Override exposes Zone IDs', 'AddTextParameter("Zone IDs"' in stageb)
check('TB Override exposes per-zone W/K conductance', 'AddNumberParameter("Zone Conductance"' in stageb)
check('TB Override can retain unique AUTO psi with explicit allocation', 'AUTO_VALUE_WITH_EXPLICIT_ZONE_ALLOCATION' in stageb)
check('signed source-backed psi not clamped nonnegative', 'ψ must be finite when supplied' in stageb and 'ψ >= 0' not in stageb)

# Results chain and workflow consolidation.
check('Thermal Reader accepts Calculate EawResult', 'EawResult eaw when eaw.Data?.ThermalBalance is not null' in reader)
hourly_method=workflow[workflow.index('private static EawWorkflowDefinition Hourly()'):workflow.index('private static EawWorkflowDefinition MixedUse()')]
check('Hourly task creates EPB Model', '"phase722.epb-model"' in hourly_method)
check('Hourly task creates canonical Calculate', '"eaw.calculate.complete"' in hourly_method)
check('Hourly task no longer creates Ground Audit', '"phase721.ground-audit"' not in hourly_method)
check('Hourly task no longer creates Resolved Model', '"phase722.resolved-model"' not in hourly_method)
check('Hourly task no longer creates legacy Thermal Balance', '"utility.thermal-balance"' not in hourly_method)
check('Hourly task wires EPB Model to Calculate', 'L("model","EPB Model","calculate","Model")' in hourly_method)
check('Hourly task readers consume Calculate result', 'L("calculate","Result","reader","Thermal Balance")' in hourly_method and 'L("calculate","Result","charts","Result")' in hourly_method)
check('workflow factory knows EPB Model', workflow.count('"phase722.epb-model" => new StageCEpbModelComponent()')==1)

# Basic source hygiene for the modified set.
for rel in [
    'src/IVANCALC.Eaw.BuildingIntegration/Envelope/ConstructionAssignment.cs',
    'src/IVANCALC.Eaw.BuildingIntegration/Building/ResolvedEpbModel.cs',
    'src/IVANCALC.Eaw.BuildingIntegration/Envelope/GroundAudit.cs',
    'src/IVANCALC.Eaw.BuildingIntegration/ThermalBalance/ISO52016/Iso52016HourlyMaterializer.cs',
    'src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs',
    'src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicalComponents.cs',
    'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs',
]:
    src=text(rel)
    check(f'no merge markers: {rel}', all(m not in src for m in ('<<<<<<<','=======','>>>>>>>')))

# ProjectReference integrity is useful when compiler is unavailable.
import xml.etree.ElementTree as ET
broken=[]
for proj in (ROOT/'src').rglob('*.csproj'):
    try: tree=ET.parse(proj)
    except Exception: continue
    for pr in tree.findall('.//ProjectReference'):
        inc=pr.attrib.get('Include','')
        if not inc: continue
        target=(proj.parent/Path(inc.replace('\\','/'))).resolve()
        if not target.exists(): broken.append((str(proj.relative_to(ROOT)),inc))
check('all src ProjectReference paths exist', not broken, f'broken={len(broken)}')
if broken:
    for row in broken[:10]: print('  ',row)

failed=[x for x in checks if not x[1]]
print(f"PHASE 7.22 STAGE C STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS")
if failed:
    sys.exit(1)
