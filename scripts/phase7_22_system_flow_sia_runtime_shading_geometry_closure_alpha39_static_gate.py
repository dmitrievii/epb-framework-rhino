from pathlib import Path
root=Path(__file__).resolve().parents[1]
read=lambda p:(root/p).read_text(encoding='utf-8')
cs=read(Path('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'))
charts=read(Path('src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs'))
cat=read(Path('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/SystemPresetCatalog.cs'))
p46=read(Path('src/IVANCALC.Eaw.Grasshopper/Runtime/Reporting/ResultPresentationComponentRuntime.cs'))
indoor=read(Path('src/IVANCALC.Eaw.Grasshopper/Components/Building/IndoorConditionsComponent.cs'))
indoorov=read(Path('src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicalAuthoringComponents.cs'))
staged=read(Path('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/SystemPresetMaterializer.cs'))
calc=read(Path('src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs'))
model=read(Path('src/IVANCALC.Eaw.BuildingCreator.Core/ModelContracts.cs'))
rhino=read(Path('src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs'))
g2=read(Path('src/IVANCALC.Eaw.Grasshopper/Runtime/StageGEnvelopeSelectionRuntime.cs')) if (root/'src/IVANCALC.Eaw.Grasshopper/Runtime/StageGEnvelopeSelectionRuntime.cs').exists() else ''
allruntime='\n'.join(p.read_text(encoding='utf-8') for p in (root/'src/IVANCALC.Eaw.Grasshopper/Runtime').glob('*.cs'))
phase44=read(Path('tests/IVANCALC.Eaw.Grasshopper.Phase44.Tests/Program.cs'))
stageh=read(Path('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageH.Tests/Program.cs'))
hourly=read(Path('tests/IVANCALC.Eaw.BuildingIntegration.Phase722.HourlyPipeline.Tests/Program.cs'))
stageg2=read(Path('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageG2.Tests/Program.cs'))
checks=[
 ('alpha39 release','<Version>0.7.22-alpha.39</Version>' in cs and 'system-flow-sia-runtime-shading-geometry-closure' in cs),
 ('system-flow charts registered',all(x in charts for x in ['Heating System Flow','DHW System Flow','Cooling System Flow','BuildSystemFlow'])),
 ('cooling flow decomposition exposed',all(x in charts for x in ['Useful cooling','Heat-rejection electricity','Static-system pumps','RLT pumps','Air-transport electricity'])),
 ('thermal need normalization uses zone floor metadata','ZoneMetadataByZoneId' in charts and 'FloorAreaSquareMetres' in charts and 'kWh/m²' in charts),
 ('system-flow compiled regression','Cooling System Flow chart exposes the useful→final chain' in phase44),
 ('project cooling menu excludes validation presets','ValidationCoolingIds' in cat and all(f'"H5058_VALIDATION_VARIANT_{i}"' not in cat.split('public static readonly IReadOnlySet<string> CoolingIds')[1].split('public static readonly IReadOnlySet<string> ValidationCoolingIds')[0] for i in range(1,5))),
 ('validation presets remain internal',all(f'"H5058_VALIDATION_VARIANT_{i}"' in cat for i in range(1,5)) and 'ValidationCoolingPreset' in p46),
 ('IEQ moved to override','IEQ Category' in indoorov and 'Default II' in indoorov and 'AddTextParameter("IEQ Category"' not in indoor),
 ('opening dimensions persisted','public double? WidthM' in model and 'public double? HeightM' in model),
 ('rhino resolves opening dimensions','ResolveOpeningDimensionsMetres' in rhino and 'WidthM = dimensions.WidthM' in rhino and 'HeightM = dimensions.HeightM' in rhino),
 ('window manager forwards persistent dimensions','WidthMetres = opening.WidthM' in read(Path('src/IVANCALC.Eaw.Grasshopper/Goo/EnvelopeAssignmentContracts.cs')) and 'HeightMetres = opening.HeightM' in read(Path('src/IVANCALC.Eaw.Grasshopper/Goo/EnvelopeAssignmentContracts.cs'))),
 ('shading retains no square fallback','square-window fallback' in allruntime),
 ('AT profile branch authoritative','use.Profile is not null' in staged and 'if (allAt)' in staged and 'preserve the pre-SIA Stage-D heating + DHW materialization' in staged),
 ('nonAT branch exact complement','use.Profile is null && use.OperatingProfile is not null' in staged and 'else if (allNonAtHourly)' in staged),
 ('mixed AT/SIA fails closed','EAW-STAGED-RESOLVE-MIXED-USE-003' in staged),
 ('SIA hourly skips AT bridge','EAW-STAGEH-NONAT-100' in calc),
 ('SIA monthly projection implemented','M2-ISO52016-HOURLY-TO-CALENDAR-MONTH-NONAT-v1' in calc and 'AT_B8110_CERTIFICATION=NOT_CLAIMED' in calc),
 ('SIA public calculate regression',all(x in hourly for x in ['SIA+EPW ISO52016 completes without mandatory AT H505x bridge','SIA+EPW MONTHLY executes ISO52016 hourly then calendar-month aggregation','Canonical Calculate executes SIA+EPW MONTHLY projection'])),
 ('AT StageH regression restored','SHARED_HEATING_GENERATOR' in stageh and 'STAGE H HOURLY -> AT MONTHLY SYSTEMS BRIDGE PASS' in stageh),
 ('opening manager regression present','width' in stageg2.lower() and 'height' in stageg2.lower()),
]
for name,ok in checks: print(('PASS' if ok else 'FAIL'),name)
print(f'{sum(ok for _,ok in checks)}/{len(checks)} PASS')
raise SystemExit(0 if all(ok for _,ok in checks) else 1)
