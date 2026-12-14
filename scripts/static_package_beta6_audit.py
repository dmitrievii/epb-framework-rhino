#!/usr/bin/env python3
from __future__ import annotations
import csv, json, re, sys, hashlib
from pathlib import Path
root=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else Path(__file__).resolve().parents[1]
errors=[]
def fail(cond,msg):
    if not cond: errors.append(msg)
def csvrows(rel):
    with (root/rel).open(encoding='utf-8-sig',newline='') as f:return list(csv.DictReader(f))
formulas=csvrows('specification/equation_transcription.csv')
validation=csvrows('specification/validation_case_register.csv')
diagnostics=csvrows('specification/diagnostic_code_register.csv')
projects=[p for p in root.rglob('*.csproj') if not any(x in {'bin','obj'} for x in p.parts)]
cs=[p for p in root.rglob('*.cs') if not any(x in {'bin','obj'} for x in p.parts)]
fail(len(formulas)==116,f'formula transcriptions expected 116, found {len(formulas)}')
fail(len(validation)==8,f'validation cases expected 8, found {len(validation)}')
fail(len(diagnostics)>=303,f'diagnostic codes expected >=303, found {len(diagnostics)}')
fail(len(projects)==37,f'projects expected 37, found {len(projects)}')
fail(len(cs)>=150,f'C# files expected >=150, found {len(cs)}')
required=[
 'build.bat','install.bat','GRASSHOPPER_QUICK_START.md','STATUS_GHA.md',
 'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj',
 'src/IVANCALC.Eaw.Grasshopper/Components/EawZoneComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/EawLocationComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/EawVentilationComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/EawOpaqueElementComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/EawOpaqueTableComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/EawWindowComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/EawWindowTableComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/EawThermalBridgeComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/EawProjectComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/EawCalculateComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/EawAuditStageComponents.cs',
 'src/IVANCALC.Eaw.Grasshopper/Support/GhData.cs',
 'src/IVANCALC.Eaw.Grasshopper/Support/B8110PipelineRunner.cs',
 'src/IVANCALC.Eaw.Grasshopper/Support/EawReportFormatter.cs',
 'specification/grasshopper_transparent_audit_workbench.md',
 'validation/B8110_6_2_2025/manifest.json',
 'validation/B8110_6_2_2025/execution/execution-manifest.json',
]
for rel in required: fail((root/rel).exists(),f'missing required file {rel}')
props=(root/'Directory.Build.props').read_text(encoding='utf-8')
csproj=(root/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
fail('<VersionSuffix>beta.6</VersionSuffix>' in props,'Directory.Build.props not beta.6')
fail('<Version>0.4.0-beta.6</Version>' in csproj,'GHA csproj version not beta.6')
fail('IVANCALC.Eaw-0.4.0-beta.6-rhino8-net8.gha' in csproj,'beta.6 distribution name missing')
# Normative data release remains beta.4 because beta.6 is an adapter/UI release, not a normative-data mutation.
manifest=json.loads((root/'normative-data/AT-OIB6-2025/manifest.json').read_text(encoding='utf-8'))
embedded=json.loads((root/'src/IVANCALC.Eaw.Normative.At2025/Resources/normative-package-manifest.json').read_text(encoding='utf-8'))
fail(manifest.get('release')=='v0.4.0-beta.4',f'normative dataset provenance expected beta.4, got {manifest.get("release")}')
fail(embedded.get('release')=='v0.4.0-beta.4',f'embedded normative dataset provenance expected beta.4, got {embedded.get("release")}')
fail((root/'normative-data/AT-OIB6-2025/location-climate-index.json').read_bytes()==(root/'src/IVANCALC.Eaw.Normative.At2025/Resources/location-climate-index.json').read_bytes(),'location dataset embedded parity')
# Validation corpus invariants.
fixtures=list((root/'validation/B8110_6_2_2025').glob('B8110_6_2_*.json'))
fail(len(fixtures)==8,f'B8110-6-2 fixture count expected 8, found {len(fixtures)}')
policy=list((root/'validation/B8110_6_2_2025/policies').glob('policy-sweep-[0-9][0-9].json'))
fail(len(policy)==54,f'policy candidates expected 54, found {len(policy)}')
exec_manifest=json.loads((root/'validation/B8110_6_2_2025/execution/execution-manifest.json').read_text(encoding='utf-8'))
# schema has scenarios key in beta.3/4; tolerate list name but require 38 by semantic scan if changed.
scenarios=exec_manifest.get('scenarios') or exec_manifest.get('executionScenarios') or []
if not scenarios and isinstance(exec_manifest.get('cases'), list):
    scenarios=[s for case in exec_manifest['cases'] for s in case.get('scenarios', [])]
if scenarios:
    fail(len(scenarios)==38,f'execution scenarios expected 38, found {len(scenarios)}')
else:
    raw=(root/'validation/B8110_6_2_2025/execution/execution-manifest.json').read_text(encoding='utf-8')
    count=len(re.findall(r'"scenarioId"\s*:',raw))
    fail(count==38,f'execution scenario ids expected 38, found {count}')
summary={
 'release':'v0.4.0-beta.6',
 'normativeDatasetProvenance':'v0.4.0-beta.4',
 'formulaTranscriptions':len(formulas),
 'validationCases':len(validation),
 'policyCandidates':len(policy),
 'diagnosticCodes':len(diagnostics),
 'csharpFiles':len(cs),
 'solutionProjects':len(projects),
 'grasshopperAuditStages':12,
 'locationRecords':7847,
 'compiledGhaStatus':'PENDING_EXTERNAL_WINDOWS_BUILD',
}
(root/'artifacts/release-summary-beta6.json').write_text(json.dumps(summary,indent=2)+'\n',encoding='utf-8')
if errors:
    print('BETA.6 STATIC PACKAGE AUDIT FAIL')
    for x in errors: print('- '+x)
    raise SystemExit(1)
print('BETA.6 STATIC PACKAGE AUDIT PASS')
for k,v in summary.items():print(f'{k}: {v}')
