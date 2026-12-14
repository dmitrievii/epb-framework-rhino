from pathlib import Path
import json,sys
R=Path(__file__).resolve().parents[1]
checks=[]
def t(p): return (R/p).read_text(encoding='utf-8')
def ck(name,cond):
    checks.append((name,bool(cond))); print(('PASS ' if cond else 'FAIL ')+name)
cs=t('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
ctx=t('src/IVANCALC.Eaw.Grasshopper/Components/Building/ClimateAndBuildingContextComponents.cs')
stb=t('src/IVANCALC.Eaw.Grasshopper/Components/Building/BuildingPhysicalComponents.cs')
stg=t('src/IVANCALC.Eaw.Grasshopper/Components/Envelope/EnvelopeAssignmentComponents.cs')
zg=t('src/IVANCALC.Eaw.Grasshopper/Components/Building/ZoneGeneratorComponent.cs')
res=t('src/IVANCALC.Eaw.BuildingIntegration/Building/ResolvedEpbModel.cs')
preset=t('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/OpaquePresetLibrary.cs')
wf=t('src/IVANCALC.Eaw.Grasshopper/Runtime/StageFWorkflowTasks.cs') if (R/'src/IVANCALC.Eaw.Grasshopper/Runtime/StageFWorkflowTasks.cs').exists() else ''
snap=json.loads(t('specification/phase7_22/authoring_preview_calculation_repair_alpha33_monolithic_component_snapshot.json'))
ck('alpha33 version','<Version>0.7.22-alpha.33</Version>' in cs and '<FileVersion>0.7.22.33</FileVersion>' in cs)
ck('alpha33 identity','0.7.22-alpha.33-phase7.22-authoring-preview-calculation-repair+AT2025+SIA2024' in cs)
ck('alpha33 census release',snap.get('release')=='0.7.22-alpha.33-phase7.22-authoring-preview-calculation-repair+AT2025+SIA2024')
ck('Jakomini default','"AT Place", "Jakomini"' in ctx)
ck('eight opaque roles','Floor over Unconditioned' in stb and 'Ground Wall' in stb and 'Interzone Floor' in stb and 'Floor over Outdoor' in stb)
ck('opaque token','EW_U018_C175_I' in preset)
ck('floor unconditioned resolver','InteriorUnmodelledSpace when b.Role is BoundaryRole.Floor or BoundaryRole.Ceiling => EawConstructionRole.FloorOverUnconditionedSpace' in res)
ck('QA preview input','"QA Preview"' in stb and 'ScheduleBooleanToggle' in stb)
ck('U colour legend','U-value [W/m²K]' in stb or 'U-value' in stb)
ck('window dual highlight','new[]{-1d,1d}' in stg and 'sign*offset' in stg)
ck('solar external blind','EXTERNAL_BLIND_CUSTOM' in stb)
ck('shading defaults','"Depth",0.05,5,1.0' in stb and '"Vertical Offset",0,3,0.5' in stb)
ck('zone run default','CreateToggle(doc, "Run", true, "Run")' in zg)
ck('status file',(R/'PHASE7_22_AUTHORING_PREVIEW_CALCULATION_REPAIR_ALPHA33_STATUS.md').exists())
print(f"SUMMARY {sum(x for _,x in checks)}/{len(checks)} PASS")
sys.exit(0 if all(x for _,x in checks) else 1)
