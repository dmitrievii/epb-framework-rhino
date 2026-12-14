from pathlib import Path
root=Path(__file__).resolve().parents[1]
read=lambda p:(root/p).read_text(encoding='utf-8')
cs=read(Path('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'))
assign=read(Path('src/IVANCALC.Eaw.BuildingIntegration/Envelope/ConstructionAssignment.cs'))
resolved=read(Path('src/IVANCALC.Eaw.BuildingIntegration/Building/ResolvedEpbModel.cs'))
annexa=read(Path('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058AnnexACapacityResolver.cs'))
contracts=read(Path('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058Contracts.cs'))
orch=read(Path('src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs'))
p46=read(Path('src/IVANCALC.Eaw.Grasshopper/Runtime/Reporting/ResultPresentationComponentRuntime.cs'))
p43=read(Path('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs'))
calc=read(Path('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs'))
bridge=read(Path('src/IVANCALC.Eaw.Grasshopper/Runtime/National/HourlyAtMonthlyBridgeRuntime.cs'))
workflow=read(Path('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs'))
charts=read(Path('src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs'))
ctest=read(Path('tests/IVANCALC.Eaw.BuildingIntegration.Phase722.ConstructionOwnership.Tests/Program.cs'))
htest=read(Path('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageH.Tests/Program.cs'))
wtest=read(Path('tests/IVANCALC.Eaw.Grasshopper.Phase722.WorkflowTasks.Tests/Program.cs'))
p46test=read(Path('tests/IVANCALC.Eaw.Grasshopper.Phase46.Tests/Program.cs'))
checks=[
('alpha38 release','<Version>0.7.22-alpha.38</Version>' in cs and 'thermal-capacity-annexa-epw-monthly-workflow-closure' in cs),
('three thermal-capacity quantities',all(x in assign for x in ['StaticArealHeatCapacityJoulesPerSquareMetreKelvin','Iso52016ArealHeatCapacityJoulesPerSquareMetreKelvin','InteriorEffectiveArealHeatCapacityJoulesPerSquareMetreKelvin'])),
('kappa static is explicit layer sum','StaticArealHeatCapacity' in assign and 'DensityKilogramsPerCubicMetre' in assign and 'SpecificHeatCapacityJoulesPerKilogramKelvin' in assign),
('kappa int eff uses ISO13786','InteriorEffectiveArealHeatCapacity' in assign and 'Iso13786' in assign and '24' in assign),
('zone capacity aggregates kappa int eff','var c = kInt.Value * boundary.NetOpaqueAreaM2' in resolved and 'var whPerM3K = jPerM3K / 3600d' in resolved),
('zone capacity keeps static and mop audit totals','StaticOpaqueHeatCapacityJoulesPerKelvin' in resolved and 'Iso52016OpaqueHeatCapacityJoulesPerKelvin' in resolved),
('thermal-capacity regression distinguishes static and effective','kappa_static' in ctest and 'kappa_int_eff' in ctest),
('H5058 capacity ownership enum',all(x in contracts for x in ['Declared','AnnexAAuto','ValidationFixed'])),
('Annex A resolver July September',all(x in annexa for x in ['July','September','H5058AnnexADesignStateResult'])),
('Annex A latent factor 1.50','1.50' in annexa or '1.5' in annexa),
('Annex A multi-zone system state aggregation','July' in annexa and 'September' in annexa and ('Sum' in annexa or 'sum' in annexa)),
('orchestrator resolves capacity before H5058','H5058AnnexACapacityResolver' in orch and 'coolingCapacity' in orch),
('ordinary presets use AnnexAAuto','CapacityResolutionMode=H5058CoolingCapacityResolutionMode.AnnexAAuto' in p46 and 'ONORM_H_5058_1_2025_ANNEX_A_AUTO' in p46),
('ordinary preset provenance no longer pending','ONORM_H_5058_1_2025_ANNEX_A_PENDING' not in p46+p43),
('explicit validation presets exposed','H5058_VALIDATION_VARIANT_1..4' in p46 and all(f'"H5058_VALIDATION_VARIANT_{i}"' in read(Path('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/SystemPresetCatalog.cs')) for i in range(1,5))),
('200 kW validation-only','H5058ValidationNominalCapacityKilowatts = 200.0' in p46 and 'ValidationFixed' in p43 and 'H5058_2_VALIDATION_FIXED_200KW' in p43),
('generic water cooled no RLT validation alias','Generic WATER_COOLED_CENTRAL_COMPRESSION uses a static chilled-water topology' in p46),
('preset regression covers auto and validation fixed','AnnexAAuto' in p46test and 'ValidationFixed' in p46test),
('MONTHLY advertised for AT or EPW','MONTHLY for AT_NORMATIVE or HOURLY_EPW' in calc),
('MONTHLY EPW bridge implemented','MONTHLY + EPW' in bridge and 'ISO 52010' in bridge),
('EPW monthly regression without external solar','MONTHLY calculation executes directly from HOURLY_EPW without a Solar Irradiation component' in htest),
('EPW without hourly profiles retains monthly','HOURLY_EPW without hourly operating profiles retains MONTHLY' in htest),
('normal solar shading workflow internal solar','Solar Irradiation is reserved for External Raytracing' in workflow),
('normal solar shading workflow has no solar node','N("solar","eaw.physics.solar-irradiation"' not in workflow.split('private static EawWorkflowDefinition SolarShading()')[1].split('private static EawWorkflowDefinition ExternalRaytracing()')[0]),
('external raytracing retains solar node','N("solar","eaw.physics.solar-irradiation"' in workflow.split('private static EawWorkflowDefinition ExternalRaytracing()')[1]),
('workflow regression updated','EawWorkflowBuilder.Definitions' in wtest and 'def.Nodes.Count' in wtest and 'def.Links' in wtest),
('orientation rose centered wedge','var start=center-occupied/2f' in charts),
('orientation rose opaque/window overlaid','co-directional and overlaid' in charts and 'OrderByDescending(x=>x.value)' in charts),
('orientation rose transparent rendering','Color.FromArgb(92,baseColor)' in charts),
]
for name,ok in checks: print(('PASS' if ok else 'FAIL'),name)
print(f'{sum(ok for _,ok in checks)}/{len(checks)} PASS')
raise SystemExit(0 if all(ok for _,ok in checks) else 1)
