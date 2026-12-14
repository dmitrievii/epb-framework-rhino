from __future__ import annotations
from pathlib import Path
import csv
import hashlib
import sys

ROOT = Path(__file__).resolve().parents[1]
checks=[]
def check(ok: bool, name: str, detail: str=""):
    checks.append((ok,name,detail)); print(("PASS" if ok else "FAIL"), name, detail)

contracts=ROOT/'src/IVANCALC.Eaw.Core/TechnicalSystems/TechnicalSystemAuthoringContracts.cs'
plan=ROOT/'src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs'
runtime=ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/CanonicalSystemAuthoringRuntime.cs'
preset=ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/StageGCanonicalPresetAuthoringBootstrap.cs'
stageg=ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs'
hboot=ROOT/'src/IVANCALC.Eaw.Normative.At2025/H505xTechnicalSystemBootstrap.cs'
test=ROOT/'tests/IVANCALC.Eaw.Phase7233.SystemAuthoring.Tests/Program.cs'
report=ROOT/'specification/phase7_23/PHASE7_23_3_CANONICAL_SYSTEM_AUTHORING_PRODUCTION_RESOLUTION_SEAM.md'
matrix=ROOT/'specification/phase7_23/PHASE7_23_3_AUTHORING_RESOLUTION_MATRIX.csv'
diag=ROOT/'specification/phase7_23/PHASE7_23_3_DIAGNOSTIC_REGISTER.csv'
parent=ROOT/'PACKAGE_INVENTORY_PHASE7_23_2_CANONICAL_TECHNICAL_SYSTEM_TOPOLOGY_RESOLVER_OWNERSHIP.csv'
for p,label in [(contracts,'authoring contracts present'),(plan,'Assignment Plan contract present'),(runtime,'production projection runtime present'),(preset,'authoring-only preset bootstrap present'),(stageg,'Stage-G runtime present'),(hboot,'H505x bootstrap present'),(test,'7.23.3 executable harness present'),(report,'7.23.3 architecture report present'),(matrix,'authoring resolution matrix present'),(diag,'diagnostic register present'),(parent,'7.23.2 parent inventory retained')]:
    check(p.is_file(),label,str(p.relative_to(ROOT)) if p.exists() else 'missing')

ct=contracts.read_text(encoding='utf-8')
for symbol in ['EawTechnicalSystemAuthoringState','EawZoneTechnicalServiceOwnership','EawTechnicalSystemProductionResolution','NumericalProviderAuthoritative','AreConditioningBranchesResolved']:
    check(symbol in ct,f'contract {symbol}')

pt=plan.read_text(encoding='utf-8')
check('CanonicalTechnicalSystems' in pt,'Assignment Plan exposes canonical production seam')
check('public EawBuildingSystems? Systems' in pt,'legacy/current numerical Systems contract retained')

rt=runtime.read_text(encoding='utf-8')
check('H505xTechnicalSystemBootstrap.Materialize' in rt,'H505x projection remains first source-backed bootstrap')
check('StageGCanonicalPresetAuthoringBootstrap.Augment' in rt,'explicit authoring completion follows provider bootstrap')
check('EawTechnicalSystemTopologyResolver.Resolve(canonicalModel)' in rt,'7.23.2 resolver consumes completed canonical model')
check('NumericalProviderAuthoritative: true' in rt,'numerical-provider authority is explicit')
check('AT2025-H505X-CURRENT-PRODUCTION' in rt,'current numerical provider identity frozen')

ps=preset.read_text(encoding='utf-8')
check('existing.ZoneEmissionAssignments.Any' in ps,'authoring bootstrap adds only provider-missing zone/service branches')
check('selection.Mode != EawSubsystemAuthoringMode.PresetReference' in ps,'authoring bootstrap does not guess custom topology')
check('DIRECT_ELECTRIC' in ps and 'DirectLocal' in ps,'direct-electric authoring route is collapsed/direct-local')
check('RLT_PLUS_FANCOIL_COMPRESSION' in ps and 'future TransferUnit' in ps,'RLT coil transfer remains explicit future seam')
check('H5058BuildingUseKind' not in ps,'authoring-only cooling does not fabricate H5058 building-use applicability')

sg=stageg.read_text(encoding='utf-8')
pos_invalid=sg.find('var invalid = defaultSystems.IsPlaceholder || diagnostics.Any(IsError);')
pos_canon=sg.find('StageGCanonicalSystemAuthoringRuntime.Resolve(model, systems)')
check(pos_invalid >= 0 and pos_canon > pos_invalid,'canonical projection does not redefine established Stage-G Ready calculation gate')
check('Systems = systems' in sg and 'CanonicalTechnicalSystems = canonicalTechnicalSystems' in sg,'Assignment Plan carries numerical and canonical seams side-by-side')
check('EAW-STAGEG-CANON-090' in sg and 'retained unchanged' in sg,'canonical migration failure retains current provider fail-visibly')

hb=hboot.read_text(encoding='utf-8')
check('effectiveGeneratorKind = definition.GeneratorClassification?.GeneratorKind ?? metadata.GeneratorKind' in hb,'generic H5056 generator classification overrides service-fixture generator metadata')
check('effectiveEnergyCarrier = definition.GeneratorClassification?.Fuel ?? metadata.EnergyCarrier' in hb,'generic H5056 carrier classification overrides service-fixture carrier metadata')
check('isDirectElectric = effectiveGeneratorKind == H5056GeneratorKind.DirectElectric' in hb,'direct-electric topology follows physical generator identity')

# No Calculate/Stage-C consumer may read the new seam yet.
refs=[]
for p in (ROOT/'src').rglob('*.cs'):
    if p in {plan,stageg,runtime,preset}: continue
    # Descendant 7.23.5 UI preview is an allowed observational consumer; Calculate/Stage-C remains forbidden.
    if p.name == 'ZoneManagerAndAssignmentComponents.cs': continue
    text=p.read_text(encoding='utf-8',errors='ignore')
    if '.CanonicalTechnicalSystems' in text or 'CanonicalTechnicalSystems.' in text:
        refs.append(str(p.relative_to(ROOT)))
check(not refs,'no downstream Calculate/Stage-C consumer rewired to canonical seam',', '.join(refs))

# Parent delta is intentionally narrow: exactly three existing sources may change in 7.23.3.
with parent.open(newline='',encoding='utf-8') as f:
    rows=list(csv.DictReader(f))
parent_hash={r['path']:r['sha256'] for r in rows}
allowed_changed={
 'src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs',
 'src/IVANCALC.Eaw.Normative.At2025/H505xTechnicalSystemBootstrap.cs',
 'tests/phase7232_canonical_technical_system_topology_resolver_ownership_static_gate.py',
 # Descendant phases 7.23.4-7.23.6 intentionally extend these Stage-G/UI contracts.
 'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs',
 # Descendant 7.23.4-7.23.7 extend the retained typed payload and canonical-first Calculate handoff.
 'src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/National/HourlyAtMonthlyBridgeRuntime.cs',
}
# Descendant Stage-G contract/runtime changes are expected after 7.23.3 and already listed above.

changed=[]; missing=[]
for rel,expected in parent_hash.items():
    p=ROOT/rel
    if not p.is_file(): missing.append(rel); continue
    actual=hashlib.sha256(p.read_bytes()).hexdigest()
    if actual!=expected: changed.append(rel)
check(not missing,'no 7.23.2 parent files removed',str(len(missing)))
check(set(changed)==allowed_changed,'7.23.2 parent delta limited to intentional 7.23.3 seam/bootstrap/gate sources','; '.join(changed))

# Numerical H5056/H5057/H5058 standard implementations remain byte-identical to the phase-7.23.1 manifest.
manifest=ROOT/'specification/phase7_23/PHASE7_23_1_H505X_PRESERVATION_MANIFEST.csv'
with manifest.open(newline='',encoding='utf-8') as f:
    mrows=list(csv.DictReader(f))
solver_bad=[]
for r in mrows:
    rel=r['path']
    if rel=='scripts/BUILD_GHA.bat': continue
    p=ROOT/rel
    if not p.is_file() or hashlib.sha256(p.read_bytes()).hexdigest()!=r['sha256']:
        solver_bad.append(rel)
check(not solver_bad,'H5056/H5057/H5058 numerical standard sources byte-preserved',str(len(solver_bad)))

build=ROOT/'scripts/BUILD_GHA.bat'
build_sha=hashlib.sha256(build.read_bytes()).hexdigest()
check(build_sha=='597ac2e36e65b46ff55ee30ae8e0b7bb05fdf872291dd66306f29d5a9663c3bb','BUILD_GHA remains known-good frozen pipeline',build_sha[:12])

failed=[x for x in checks if not x[0]]
print(f'SUMMARY {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
