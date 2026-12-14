from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]
wf=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs').read_text(encoding='utf-8')
ch=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs').read_text(encoding='utf-8')
ca=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs').read_text(encoding='utf-8')
cs=(root/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
at=wf.split('private static EawWorkflowDefinition Hourly()')[0]
hourly=wf.split('private static EawWorkflowDefinition Hourly()')[1].split('private static EawWorkflowDefinition MixedUse()')[0]
systems=wf.split('private static EawWorkflowDefinition SystemsRenewables()')[1].split('private static EawWorkflowDefinition SolarShading()')[0]
thermal=ch.split('private static EawChartSnapshot BuildThermalNeed')[1].split('private static EawChartSnapshot BuildThermalTemperatures')[0]
checks=[
('alpha36-or-later cumulative identity',(lambda m: bool(m) and int(m.group(1))>=36)(re.search(r'<Version>0\.7\.22-alpha\.(\d+)</Version>',cs))),
('AT workflow no Scenario Selector','eaw.result.scenario-selector' not in at),
('AT workflow no Summary','eaw.result.summary' not in at),
('AT workflow no Compliance','eaw.result.compliance' not in at),
('Hourly workflow no Soil','phase721.soil' not in hourly),
('Hourly workflow no Ground Override','phase721.ground-override' not in hourly),
('Systems workflow no Scenario Selector','eaw.result.scenario-selector' not in systems),
('Systems workflow no Carrier Ledger','eaw.result.carrier-ledger' not in systems),
('Thermal Need first/default','var rows = new List<string> { "Thermal Need" };' in ch and 'DiagramSpecs(new[] { "Thermal Need" }, "Thermal Need")' in ch and 'EawDataAccess.Text(da, 1, "Thermal Need")' in ch),
('Thermal Need stacked visual grammar','false, true, "kWh"' in thermal),
('Thermal Need unconverted note','before COP/efficiency/carrier conversion' in thermal),
('Orientation Rose zero-radius guard','if(radius <= 0.001f) continue;' in ch),
('Calculate inner-cause diagnostics','EAW-STAGEC-CALC-CAUSE-' in ca and 'EAW-STAGEC-CALC-ROOT' in ca),
('Calculate IVANCALC stack frame','EAW-STAGEC-CALC-FRAME' in ca),
]
for name,ok in checks: print(('PASS' if ok else 'FAIL'),name)
print(f'{sum(ok for _,ok in checks)}/{len(checks)} PASS')
raise SystemExit(0 if all(ok for _,ok in checks) else 1)
