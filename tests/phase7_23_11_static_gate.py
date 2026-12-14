from pathlib import Path
import json, sys
ROOT=Path(__file__).resolve().parents[1]

def read(rel): return (ROOT/rel).read_text(encoding='utf-8')
comp=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
contracts=read('src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs')
phys=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Equipment/PhysicalSystemCustomizationRuntime.cs')
assign=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs')
phase42=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs')
phase43=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs')
phase44=read('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs')
stagec=read('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/At2025AuthoringRuntime.cs')
stageh=read('src/IVANCALC.Eaw.Grasshopper/Runtime/National/HourlyAtMonthlyBridgeRuntime.cs')
solar=read('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/SolarGains/B8110SolarFactorCatalog.cs')
program=read('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
snap_path=ROOT/'specification/phase7_23/phase7_23_11_zone_manager_ventilation_solar_shared_energy_monolithic_component_snapshot.json'

checks=[]
def check(name, cond): checks.append((name, bool(cond)))

# Zone Manager contract / UX
zone_out=comp[comp.index('protected override void RegisterOutputParams(GH_OutputParamManager p)'):comp.index('protected override void SolveInstance(IGH_DataAccess da)')]
check('Assignment Plan is canonical output 0', zone_out.find('"Assignment Plan"') < zone_out.find('"Zones"') and 'da.SetData(0,_plan);' in comp)
check('adaptive panel height from canvas viewport', all(x in comp for x in ['UpdateAdaptivePanelHeight(canvas)','canvas.ClientRectangle','canvas.Viewport.UnprojectPoint','112f + 22f * contentRows','VisibleZoneRowCount']) and ('MinPanelHeight' in comp))
check('semantic physical labels', all(x in phys for x in ['District heating','Radiator / individual heater','Hydronic distribution','FriendlyTechnology','ExtractKnownToken']))

# Ventilation authoring / persistence / numerical projection
check('typed ventilation physical contract', all(x in contracts for x in ['EawVentilationPhysicalCustomization','VentilationPhysical','MechanicalCoverageFraction','FanDefinitionMode','SummerBypassAvailable','GroundHeatExchangerEfficiencyHeating']))
check('Ventilation service tab and native sections', all(x in comp for x in ['_serviceVentilation','"Ventilation"','ShowVentilationSectionMenu','"Airflow"','"Heat Recovery"','"Fans"','"Air Treatment"','"Advanced"']))
check('Functional-owned ventilation references are read-only', 'Requirements: Functional-owned (read-only)' in comp)
check('Ventilation customization persists in System Set', all(x in comp for x in ['StageGSystemSet{i}VentAirflowMode','StageGSystemSet{i}VentMechanicalCoverage','StageGSystemSet{i}VentFanDefinitionMode','StageGSystemSet{i}VentSummerBypass','StageGSystemSet{i}VentAirTreatmentMode']))
check('Ventilation reaches numerical runtime', all(x in assign for x in ['VentilationCustomizationForSource','MechanicalVentilatedVolumeFraction','SummerBypassAvailable','GroundHeatExchangerEfficiencyHeating','GroundHeatExchangerEfficiencyCooling']))
check('Ventilation incompatibilities fail closed', 'EAW-STAGEG-VENT-001' in assign and ('NATURAL' in assign or 'Natural' in assign))

# Signed solar geometry / PV fingerprint
contract_values=read('src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs')
check('signed active-face normal retained', all(x in contract_values for x in ['ActiveNormalX','ActiveNormalY','ActiveNormalZ']) and 'Math.Acos(Math.Clamp(nz, -1.0, 1.0))' in phase42 and 'ActiveNormal = new[] { nx, ny, nz }' in phase42 and 'Math.Abs(nz)' not in phase42)
check('downward PV face fails closed', 'PV active face points downward' in phase44 and 'surface.ActiveNormalZ is < -1e-9' in phase44)
check('PV fingerprints include active normal', all(x in phase44 for x in ['surface.ActiveNormalX','surface.ActiveNormalY','surface.ActiveNormalZ']) and all(x in stageh for x in ['ActiveNormalX','ActiveNormalY','ActiveNormalZ']))

# Opaque solar geometry preparation
check('Table 16 prepared interpolation exists with provenance warning', all(x in solar for x in ['ResolveOpaqueOrientationTiltFactorPrepared','piecewise-linear','PREPARED/INTERPOLATED','cyclically']))
check('prepared opaque orientation used in all production bridges', 'ResolveOpaqueOrientationTiltFactorPrepared' in stagec and 'ResolveOpaqueOrientationTiltFactorPrepared' in stageh and 'ResolveOpaqueOrientationTiltFactorPrepared' in read('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Envelope/ConstructionComponentRuntime.cs'))

# Mixed-use / shared energy semantics
phase42_component=read('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Envelope/ConstructionComponentRuntime.cs')
check('placeholder renewables are not treated as installed', 'systems.Photovoltaic.Where(x => !x.IsPlaceholder && x.Data is { IndependentTechnicalGeneration: false })' in phase43 and 'systems.Battery.Where(x => !x.IsPlaceholder && x.Data is not null)' in phase43 and 'EAW-STAGEC-AT-MIXED-REN-001' not in stagec and 'EAW-GH-MIXED-REN-001' not in phase42_component)
check('service-specific mixed-use diagnostics', all(x in phase43 for x in ['EAW-STAGED-MIXED-PV-LEGAL-001','EAW-STAGED-MIXED-BAT-100','EAW-STAGED-MIXED-ST-001','EAW-STAGED-MIXED-CHP-001']))
check('building-level shared electrical bus applied after aggregation', all(x in phase44 for x in ['ApplySharedMixedUseElectricityBus(host, scenarios, diagnostics)','H5050OnSiteElectricitySemantics.AllocateMonth','GridElectricityImport','PVSelfConsumed','PVTechnicalExport','PHASE7.23.11_SHARED_BUILDING_ELECTRICAL_BUS']))
check('battery dispatch remains source-open, no invented benefit', all(x in phase44 for x in ['EAW-GH-MIXED-ELBUS-201','BatteryChargeTechnical','BatteryDischargeTechnical','BatteryLossTechnical','new double[12]']))
check('shared bus preserves regulatory EEB/PEB partition semantics', 'normative EEB/PEB and compliance remain partition-specific and are not silently reallocated' in phase44)

# Cold-load census
check('7.23.11 cold-load census preferred', snap_path.exists() and 'phase7_23_11_zone_manager_ventilation_solar_shared_energy_monolithic_component_snapshot.json' in program)
if snap_path.exists():
    snap=json.loads(snap_path.read_text())
    check('7.23.11 census shape', snap.get('sourceTypeCount')==1901 and snap.get('assemblyTypeCount')==2998 and snap.get('concreteComponentCount')==133)

for name,ok in checks:
    print(('PASS' if ok else 'FAIL'), name)
failed=[name for name,ok in checks if not ok]
if failed:
    print(f'PHASE 7.23.11 STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
    sys.exit(1)
print(f'PHASE 7.23.11 STATIC GATE: {len(checks)}/{len(checks)} PASS')
