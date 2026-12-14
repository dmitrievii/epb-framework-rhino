from pathlib import Path
root=Path(__file__).resolve().parents[1]
read=lambda p:(root/p).read_text(encoding='utf-8')
cs=read(Path('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'))
calc=read(Path('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/CanonicalComponents.cs'))
charts=read(Path('src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs'))
shade=read(Path('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Envelope/FixedShadingFactorResolver.cs'))
legacy=read(Path('src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/ISO13790/Iso13790LegacyRuntime.cs'))
indoor=read(Path('src/IVANCALC.Eaw.Grasshopper/Components/Building/IndoorConditionsComponent.cs'))
author=read(Path('src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicalAuthoringComponents.cs'))
rvtest=read(Path('tests/IVANCALC.Eaw.Grasshopper.Phase722.ResultsViewer.Tests/Program.cs'))
hourtest=read(Path('tests/IVANCALC.Eaw.BuildingIntegration.Phase722.HourlyPipeline.Tests/Program.cs'))
stagebtest=read(Path('tests/IVANCALC.Eaw.Grasshopper.Phase722.StageB.Tests/Program.cs'))
igtest=read(Path('tests/IVANCALC.Eaw.B8110.InternalGains.Tests/Program.cs'))
checks=[
('alpha37 release','<Version>0.7.22-alpha.37</Version>' in cs and 'calc-shading-iaq-cooling-technical-closure' in cs),
('Calculate model input','AddTextParameter("Calculation Model"' in calc),
('Calculate models advertised',all(x in calc for x in ['"MONTHLY"','"ISO52016"','"ISO13790"','AvailableCalculationModels'])),
('hourly climate gating','hourlyClimate' in calc and 'HourlyEpw' in calc and 'resolved.Climate.Samples.Count>0' in calc),
('hourly profile gating','hourlyProfiles' in calc and 'OperatingProfile' in calc),
('hourly model negative profile regression','Calculate hides hourly models when any zone lacks an hourly operating profile' in hourtest),
('AT monthly-only route','return new[]{"MONTHLY"}' in calc),
('ISO13790 real route','ExecuteLegacyIso13790' in calc and 'ISO 13790 · hourly (legacy)' in calc),
('monthly-safe chart availability','var rows = new List<string> { "Thermal Need" };' in charts and 'thermal.Zones.All(z => z.Hourly is not null)' in charts),
('monthly-safe stale selection fallback','requires hourly result vectors that are not present' in charts and "Switched to monthly-safe" in charts),
('monthly-safe regression','monthly result hides every hourly-only thermal chart' in rvtest and 'Thermal Loads' in rvtest and 'Thermal Need' in rvtest),
('fixed shading opening resolution','window.OpeningId' in shade and 'EawFixedShadingElementKind.Obstacle' in shade),
('side fin left right',all(x in shade for x in ['LEFT+RIGHT','governing','Table 14'])),
('shading regression Table12-14',all(x in stagebtest for x in ['LEFT+RIGHT','Tables 12-14','governing Table-14'])),
('routine IAQ simplified','Indoor Conditions' in indoor and 'Ventilation Method' not in indoor.split('public sealed class IndoorConditionsComponent')[1].split('public sealed class')[0] if 'public sealed class IndoorConditionsComponent' in indoor else False),
('advanced IAQ override',all(x in indoor+author for x in ['METHOD1','METHOD2','METHOD3'])),
('residential cooling project override','Residential Cooling Internal Gains' in author and 'PROJECT OVERRIDE' in author),
('residential cooling regression','Residential cooling internal gains project override' in igtest),
('ISO13790 shared dynamic ventilation','ResolveDynamic' in legacy and 'ResolveSupplyTemperature' in legacy and 'SHARED_WITH_ISO52016' in legacy),
('ISO13790 free cooling regression','night-free-cooling-hours' in hourtest and 'ISO13790' in hourtest),
('PV/Solar native warning intentionally deferred','PV' in root.joinpath('KNOWN_LIMITATIONS.md').read_text(encoding='utf-8',errors='ignore') if root.joinpath('KNOWN_LIMITATIONS.md').exists() else True),
]
for name,ok in checks: print(('PASS' if ok else 'FAIL'),name)
print(f'{sum(ok for _,ok in checks)}/{len(checks)} PASS')
raise SystemExit(0 if all(ok for _,ok in checks) else 1)
