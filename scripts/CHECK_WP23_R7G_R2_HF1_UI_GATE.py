#!/usr/bin/env python3
"""WP-23 R7G R2 HF1 source lock and visible calculation-policy static gate.

This does not substitute for native .NET compilation or Rhino UI execution.
The R7G R2 historical gate is preserved for its original frozen source.
"""
from pathlib import Path
import hashlib, json, re
root=Path(__file__).resolve().parents[1]
read=lambda path:(root/path).read_text(encoding='utf-8-sig')
sha=lambda data:hashlib.sha256(data).hexdigest()
lock=json.loads(read('specification/phase7_23/wp23_r7g_r2_hf1_visible_hvac_scope_source_lock.json'))
parent=json.loads(read('specification/phase7_23/wp23_r7g_r2_sia_at_monthly_source_lock.json'))
rows=sorted((p.relative_to(root).as_posix(),p) for p in (root/'src').rglob('*.cs') if not {'bin','obj'}.intersection(p.relative_to(root).parts))
fingerprint=sha(''.join(f'{name}\t{sha(p.read_bytes())}\n' for name,p in rows).encode('ascii'))
assert len(rows)==lock['sourceCsFileCount']==683
assert fingerprint==lock['sourceCsFingerprintSha256'], 'production source fingerprint mismatch'
assert lock['parentSourceCsFingerprintSha256']==parent['sourceCsFingerprintSha256']
assert lock['concreteComponentCount']==parent['concreteComponentCount']==137
assert lock['concreteComponentTypes']==parent['concreteComponentTypes']
for item in lock['changedFiles']:
    assert sha((root/item['path']).read_bytes())==item['candidateSha256'],item['path']
cs=read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
sec=cs.split('private (string Name, string Description, bool Editable)[] SystemsSections(string workspace)',1)[1].split('private sealed record SystemDisplayRow(',1)[0]
assert 'workspace is "Heating" or "Cooling" || draft is {HasDraft:true}' in sec
assert '"Calculation scope",status,true' in sec
assert 'return sections;' in sec
assert 'return _owner._plan?.R7F3Admission is {HasDraft:true} gate' not in sec
assert 'if(section=="Calculation scope")' in cs
assert 'new("R7G:HourlyMode","Hourly HVAC temperature response"' in cs
assert 'if (section!="Calculation scope" && BasicWorkspaceIsNotInstalled(workspace,state))' in cs
assert 'if(key is "R7F3:Admission" or "R7G:HourlyMode")return true;' in cs
assert 'if(sections.Any(section=>section.Name=="Calculation scope"))' in cs
assert 'else _scopeShownWorkspaces.Remove(workspace);' in cs
assert 'else _scopeShownWorkspaces.Clear();' not in cs
assert 'Not installed · select Actual operation in Calculation scope for free-running temperatures' in cs
assert 'Not installed · actual-operation capacity = 0 W for this service' in cs
assert '"Ideal thermal needs (legacy reference)"' in cs
assert '"Actual operation — zone-side installed capacities (HOURLY_EPW)"' in cs
assert 'SelectR7GActualHourly(true)' in cs and 'SelectR7GActualHourly(false)' in cs
# Retain R7G R2 native SIA monthly route without modifying the thermal model.
assert 'Sia2024AtNormativeMonthlyMaterializer.Create' in read('src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs')
assert 'EawR7GActualHvacCapacityBridge.Apply' in read('src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs')
assert 'MaterializeFromAtNormative' in read('src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs')
assert 'wp23_r7g_r2_hf1_visible_hvac_scope_source_lock.json' in read('scripts/BUILD_PERF.ps1')
reg=read('tests/IVANCALC.Eaw.Grasshopper.Phase72311.Repair11ZoneManagerUi.Tests/Program.cs')
for check in ('freeUi.CreateAttributes()', '"SystemsSections"', '"VisibleSystemRows"', '"Heating","NOT_INSTALLED"', '"Cooling","NOT_INSTALLED"', 'R7G R2 HF1 clean inactive heating', 'R7G R2 HF1 enabling policy'):
    assert check in reg, 'missing runtime regression: '+check
print('R7G R2 HF1 UI STATIC GATE PASS: 683 C# source files, 137 preserved GH components; actual Rhino/.NET runtime not executed')
