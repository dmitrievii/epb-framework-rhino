#!/usr/bin/env python3
from pathlib import Path
import re, sys
root=Path(__file__).resolve().parents[1]
checks=[]
def chk(ok,name,detail=''):
    checks.append((ok,name,detail)); print(('PASS' if ok else 'FAIL')+' | '+name+((' | '+detail) if detail else ''))
def text(rel): return (root/rel).read_text(encoding='utf-8')
comp=text('src/IVANCALC.Eaw.Grasshopper/Components/Systems/SystemsComponent.cs')
goo=text('src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs')
legacy=text('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs')
hourly=text('src/IVANCALC.Eaw.Grasshopper/Components/Systems/HourlySystemContextComponent.cs')
adapter=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Identity/HourlySystemOwnershipAdapter.cs')
epb=text('src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs')
catalog=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/SystemPresetCatalog.cs')
chk('"Systems", "Systems"' in comp,'one new canonical Systems component')
for name in ['Heating','Cooling','Ventilation','DHW','Solar Thermal','Photovoltaic']:
    chk(f'AddGenericParameter("{name}"' in comp,f'Systems input: {name}')
chk('Carrier' not in '\n'.join(x for x in comp.splitlines() if 'AddGenericParameter' in x),'Systems has no Carrier input')
chk('REQUIREMENT_FALLBACK' not in comp,'Systems has no EN16798 requirement fallback selector')
chk('EawSubsystemAuthoringMode' in goo and 'NotInstalled' in goo,'typed Not Installed contract')
chk('EawStageDSystemsSelectionSet' in goo,'Stage-D canonical selection set')
chk('IReadOnlyList<EawDhwSystem> Dhw' in goo,'DHW first-class in EawBuildingSystems')
chk('StageDSelections' in goo,'EawBuildingSystems carries Stage-D selections')
chk('GH_Exposure.hidden; // Stage D compatibility shim; replaced by canonical Systems' in legacy,'legacy System Presets / Building Systems hidden')
chk('GH_Exposure.hidden; // Stage D compatibility shim' in hourly,'legacy System Context hidden')
chk('StageDSystemPresetMaterializer.Resolve(authored, buildingModel, useByZoneId)' in epb and 'EawHourlySystemOwnershipAdapter.Resolve(stageDResolution.Systems, buildingModel, useByZoneId)' in epb,'EPB Model supplies Indoor Conditions through Stage-D preset resolution to system materializer')
chk('RltAirChangePerHour ?? use.Profile.HygienicAirChangePerHour' in adapter,'mechanical preset airflow derives from Indoor Conditions/use')
chk('Systems does not create an EN 16798 requirement fallback' in adapter,'no Systems-owned requirement fallback diagnostic')
chk('B8110PublicVentilationCatalog.ResolveHeatRecovery' in adapter,'source-backed HR default retained at zone/use materialization')
chk('ABSORPTION_ACTIVATED_SLAB' in catalog and 'DISTRICT_HEAT_RENEWABLE' in catalog,'absorption carrier is technology/preset-owned')
chk('CoolingCarrier' in catalog and 'HeatingCarrier' in catalog,'carrier ownership centralized in preset catalog')
for rel in ['src/IVANCALC.Eaw.Grasshopper/Components/Systems/SystemsComponent.cs','src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/SystemPresetCatalog.cs','src/IVANCALC.Eaw.Grasshopper/Runtime/Identity/HourlySystemOwnershipAdapter.cs']:
    t=text(rel); chk('<<<<<<<' not in t and '>>>>>>>' not in t and '=======' not in t,f'no merge markers: {rel}')
passed=sum(1 for x in checks if x[0]); total=len(checks)
print(f'PHASE 7.22 STAGE D D1 STATIC GATE: {passed}/{total} PASS')
sys.exit(0 if passed==total else 1)
