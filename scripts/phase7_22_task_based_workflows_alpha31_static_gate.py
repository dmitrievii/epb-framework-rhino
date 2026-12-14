from pathlib import Path
import json, re, sys
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(name, cond): checks.append((name,bool(cond)))
comp=(R/'src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs').read_text()
proj=(R/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text()
snap=json.loads((R/'specification/phase7_22/task_based_workflows_alpha31_monolithic_component_snapshot.json').read_text())
for token in ['AT2025_ENERGIEAUSWEIS','HOURLY_BUILDING_SIMULATION','MIXED_USE_ZONE_ASSIGNMENT','SYSTEMS_RENEWABLES','SOLAR_SHADING','EXTERNAL_RAYTRACING','ADAPTIVE_ENVELOPE','ENVELOPE_QA']:
    ck('workflow '+token, token in comp)
ck('old Standard rejected','normalized is "STANDARD" or "ADVANCED" or "HOURLYFULL"' in comp)
ck('data-driven node spec','record EawWorkflowNodeSpec' in comp)
ck('data-driven link spec','record EawWorkflowLinkSpec' in comp)
ck('structural validation','public static EawWorkflowValidationResult Validate' in comp and 'has no directed path to a workflow terminal' in comp)
ck('named port links','Param(target.Params.Input, link.Input' in comp and 'Param(source.Params.Output, link.Output' in comp)
ck('hidden component rejection','component.Exposure == GH_Exposure.hidden' in comp)
mver=re.search(r'<Version>0\.7\.22-alpha\.(\d+)</Version>',proj)
ck('release version alpha31-or-later',bool(mver and int(mver.group(1))>=31))
ck('task workflows retained in cumulative release identity','phase7.22' in proj and 'AT2025' in proj and 'SIA2024' in proj)
ck('snapshot release',snap.get('release')=='0.7.22-alpha.31-phase7.22-task-based-workflow-authoring+AT2025+SIA2024')
ck('snapshot component count',snap.get('concreteComponentCount')==129 and len(snap.get('concreteComponentTypes',[]))==129)
ck('snapshot release type count',snap.get('assemblyTypeCount')==2648)
failed=[n for n,c in checks if not c]
for n,c in checks: print(('PASS | ' if c else 'FAIL | ')+n)
print(f'task-based workflows alpha31 static gate: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
