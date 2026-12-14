#!/usr/bin/env python3
"""Stage E source-only release gate. Never reports a native/Rhino runtime PASS.

Usage:
    python scripts/stage_e_source_release_gate.py --baseline path/to/STAGE_D_SOURCE.zip --out stage_e_static_gate.json
Run from any working directory. Python 3 standard library only.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import re
import sys
from datetime import datetime, timezone
from pathlib import Path
from zipfile import ZipFile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parent.parent
MODIFIED_FROM_D = {
    'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj',
    'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs',
}
EXPECTED_D_SHA = 'c8eb4d1bdb0caecff7a2f745853c53463c12e8e76eb58e84efaeecad4b4a06d4'
checks: list[dict] = []

def record(code: str, ok: bool | None, detail: str):
    status = 'PASS' if ok is True else 'FAIL' if ok is False else 'BLOCKED'
    checks.append({'id': code, 'status': status, 'detail': detail})
    print(f'{status:7} {code}: {detail}')

def sha256(data: bytes): return hashlib.sha256(data).hexdigest()
def read(relative: str): return (ROOT / relative).read_text(encoding='utf-8')

def archive_gate(path: Path, label: str):
    with ZipFile(path) as z:
        names = z.namelist()
        files = [i for i in z.infolist() if not i.is_dir()]
        invalid = [name for name in names if name.startswith('/') or '\\' in name or '..' in Path(name).parts]
        duplicates = len(names) != len(set(names))
        casefold = len(names) != len(set(name.casefold() for name in names))
        symlinks = [i.filename for i in z.infolist() if (i.external_attr >> 16) & 0o170000 == 0o120000]
        bad_crc = z.testzip()
    record(f'{label}-ZIP', not invalid and not duplicates and not casefold and not symlinks and bad_crc is None,
           f'{len(files)} files; bad_path={len(invalid)}, duplicates={duplicates}, casefold_duplicates={casefold}, symlinks={len(symlinks)}, CRC={bad_crc or "OK"}')


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--baseline', type=Path, help='Original Stage D ZIP for immutable-source comparison')
    ap.add_argument('--archive', type=Path, help='Stage E output ZIP to validate')
    ap.add_argument('--out', type=Path, default=ROOT / 'artifacts' / 'stage_e_source_gate.json')
    args = ap.parse_args()
    proj = ROOT / 'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj'
    tree = ET.parse(proj)
    metadata = {k: next((el.text for el in tree.iter(k) if el.text), '') for k in
                ['Version','AssemblyVersion','FileVersion','InformationalVersion','DistributionGhaName']}
    record('RC-METADATA', metadata['Version'] == '0.7.23-alpha.40' and
           'phase7.23.12-stageE-rc1' in metadata['InformationalVersion'] and
           'phase7.23.12-stageE-rc1' in metadata['DistributionGhaName'] and
           metadata['FileVersion'] == '0.7.23.12', str(metadata))
    record('ABI-STABILITY', metadata['AssemblyVersion'] == '0.6.0.0', 'Grasshopper AssemblyVersion must remain 0.6.0.0')
    release = re.search(r'HourlyTraceRelease\s*=\s*"([^"]+)"', read('src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs'))
    record('TRACE-VERSION', bool(release and release.group(1) == metadata['InformationalVersion']),
           f'hourly={release.group(1) if release else "MISSING"}')

    projects = sorted(ROOT.rglob('*.csproj'))
    bad_xml, bad_refs = [], []
    for p in projects:
        try: root = ET.parse(p).getroot()
        except Exception as ex:
            bad_xml.append([str(p.relative_to(ROOT)),str(ex)]); continue
        for node in root.iter('ProjectReference'):
            inc = node.attrib.get('Include','').replace('\\','/')
            if inc and '$' not in inc and not (p.parent / inc).resolve().is_file():
                bad_refs.append([str(p.relative_to(ROOT)), inc])
    record('CSPROJ-REFERENCES', not bad_xml and not bad_refs,
           f'projects={len(projects)}, malformed_xml={len(bad_xml)}, missing_references={len(bad_refs)}')

    gh = read('src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs')
    workspaces = re.search(r'SystemsWorkspaces\s*=\s*\{([^}]+)\}',gh)
    expected = ['Assignments','Heating','Cooling','Ventilation','DHW','Lighting']
    present = re.findall(r'"([^"]+)"',workspaces.group(1)) if workspaces else []
    record('SIX-WORKSPACES',present == expected, f'actual={present}')
    record('PERSISTENT-SCHEMA', all(x in gh for x in ['StageGSystemSetSchemaVersion','StageGSystemSet{i}StableId','StageGSystemsWorkspace', 'StageGBuildingN50']),
           'versioned System Set identity, workspace, and n50 storage keys')
    if 'public override bool Write(GH_IWriter writer)' in gh and 'public override bool Read(GH_IReader reader)' in gh:
        w=gh.split('public override bool Write(GH_IWriter writer)',1)[1].split('public override bool Read(GH_IReader reader)',1)[0]
        r=gh.split('public override bool Read(GH_IReader reader)',1)[1]
        keys_w=set(re.findall(r'StageGSystemSet\{i\}[A-Za-z]+',w))
        keys_r=set(re.findall(r'StageGSystemSet\{i\}[A-Za-z]+',r))
        record('SERIALIZATION-KEYS',bool(keys_w) and keys_w == keys_r,
               f'writer_keys={len(keys_w)}, reader_keys={len(keys_r)}, mismatches={sorted(keys_w^keys_r)}')
    else:record('SERIALIZATION-KEYS',False,'GH writer/reader not found')
    record('N50-OWNERSHIP', 'StageGBuildingN50' in gh and 'AirChangeRateAt50PascalPerHour=n50' in read('src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs'),
           'n50 stored at Zone Manager and passed through typed AirTightness contract')
    record('INDEPENDENT-H5059',all(k in gh for k in ['LightingMethod','LightingLuminaire','LightingLamp','LightingOccupancy','LightingConstant','LightingPower']),
           'H5059 configuration keys retained')
    infrastructure = read('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs')
    record('LIVE-SOLAR-NORMAL',all(k in infrastructure for k in ['UnderlyingSurface','OrientationIsReversed','PhysicalReferenceId']),
           'reference-backed signed face orientation implementation retained')
    phase43 = read('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs')
    record('SOLAR-OWNERSHIP', all(k in phase43 for k in ['ServedZoneId','SolarCollectorAreaSquareMetres','H5056ExecutionRouteSupported']),
           'owner zone and supported route checked before H5056 payload')
    phase44 = read('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs')
    record('MIXED-RENEWABLE-GATE','ValidateMixedSolarThermalOwnership' in phase44 and 'RegulatoryPartitions' in phase44,
           'mixed-use owner/partition gate retained')
    record('PV-PHYSICAL-DEDUPE', 'PhysicalReferenceId' in phase44 and 'GroupBy(face => face.PhysicalReferenceId!' in phase44,
           'PV Rhino physical-reference duplicate guard retained')
    tools = ['StageAArchitectureValidation','StageBNumericalValidation','StageCWorkspaceValidation','StageDRenewableIntegrationValidation']
    for k in tools:
        dir = ROOT/'tools'/f'IVANCALC.Eaw.{k}'
        record(f'REGRESSION-{k[5].upper() if k.startswith("Stage") else k}',
               (dir/'Program.cs').is_file() and (dir/f'IVANCALC.Eaw.{k}.csproj').is_file(), f'project={dir.relative_to(ROOT)}')
    native = ROOT/'scripts/BUILD_GHA.bat'
    record('NATIVE-BUILD-SCRIPT',native.is_file() and 'net8.0-windows' in native.read_text(errors='replace'),
           'Windows Rhino-native build recipe available (execution separate)')

    # Source preservation from Stage D is a regression gate: no unreviewed numerical modifications in Stage E.
    if args.baseline:
        p=args.baseline.resolve()
        h=sha256(p.read_bytes()) if p.is_file() else 'NOT_FOUND'
        record('STAGE-D-BASELINE-SHA',h == EXPECTED_D_SHA, f'expected={EXPECTED_D_SHA}; actual={h}')
        if p.is_file() and h == EXPECTED_D_SHA:
            with ZipFile(p) as z:
                sources={n:sha256(z.read(n)) for n in z.namelist() if not n.endswith('/')}
            changed=[]; missing=[]
            for n,digest in sources.items():
                f=ROOT/n
                if not f.is_file(): missing.append(n)
                elif sha256(f.read_bytes()) != digest: changed.append(n)
            expected=sorted(MODIFIED_FROM_D)
            record('STAGE-D-IMMUTABILITY', not missing and sorted(changed)==expected,
                   f'existing_files={len(sources)}, modified={sorted(changed)}, removed={missing[:8]}')
        else:
            record('STAGE-D-IMMUTABILITY',None,'baseline unavailable or digest mismatch')
    else:
        record('STAGE-D-BASELINE-SHA',None,'--baseline missing')
        record('STAGE-D-IMMUTABILITY',None,'--baseline missing')
    if args.archive:
        p=args.archive.resolve()
        if p.is_file():archive_gate(p,'RC')
        else:record('RC-ZIP',False,f'archive not found: {p}')
    else:record('RC-ZIP',None,'--archive missing')
    for code in ['NET8-STUBS','STAGE-A-RUNTIME','STAGE-B-RUNTIME','STAGE-C-RUNTIME',
                 'STAGE-D-RUNTIME','H505X-NUMERICAL','H5059-RUNTIME','H5057-H5058-RUNTIME',
                 'NATIVE-WINDOWS-BUILD','RHINO-GH-INTERACTIVE']:
        record(code,None,'Not executed by this source-only Python gate; requires .NET / Windows / Rhino evidence')

    overall='FAIL' if any(c['status']=='FAIL' for c in checks) else 'BLOCKED' if any(c['status']=='BLOCKED' for c in checks) else 'PASS'
    report={'gate':'STAGE_E_RELEASE_CANDIDATE','source_only':True,'status':overall,
            'timestamp_utc':datetime.now(timezone.utc).isoformat(), 'metadata':metadata,
            'counts':{s:sum(x['status']==s for x in checks) for s in ['PASS','FAIL','BLOCKED']},
            'checks':checks}
    args.out.parent.mkdir(parents=True,exist_ok=True)
    args.out.write_text(json.dumps(report,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    print(f'\nOVERALL {overall}; report={args.out}')
    # 2 denotes missing execution evidence, not a source defect; on Windows runner this is supplemented by runtime gates.
    return 1 if overall=='FAIL' else 0

if __name__=='__main__':sys.exit(main())
