#!/usr/bin/env python3
from __future__ import annotations
import csv
import hashlib
import json
import math
import re
import sys
import xml.etree.ElementTree as ET
from datetime import datetime, timezone
from pathlib import Path

root = Path(__file__).resolve().parents[1]
art = root / "artifacts" / "phase5.2-h5056-base-chain-storage-distribution"
art.mkdir(parents=True, exist_ok=True)
release = "0.6.0-alpha.80-phase5.2-h5056-base-chain-storage-distribution"
errors: list[str] = []
checks: list[dict] = []

def check(name: str, condition: bool, detail: str) -> None:
    checks.append({"name": name, "passed": bool(condition), "detail": detail})
    if not condition:
        errors.append(f"{name}: {detail}")

def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()

def near(a: float, b: float, tol: float = 1e-12) -> bool:
    return abs(a - b) <= tol

# -----------------------------------------------------------------------------
# Release / solution / project structure
# -----------------------------------------------------------------------------
props = ET.parse(root / "Directory.Build.props").getroot()
suffix = next((x.text for x in props.iter() if x.tag.endswith("VersionSuffix")), None)
check("release_suffix", suffix == release.split("0.6.0-", 1)[1], f"VersionSuffix={suffix!r}")

runtime = (root / "src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs").read_text(encoding="utf-8")
check("runtime_release", f'public const string Release = "{release}"' in runtime, "Grasshopper runtime release marker")

sln = root / "history/solutions/Phase52.All.sln"
sln_text = sln.read_text(encoding="utf-8-sig")
project_count = len(re.findall(r'^Project\(', sln_text, flags=re.M))
check("solution_project_count", project_count == 83, f"history/solutions/Phase52.All.sln projects={project_count}")
check("phase52_test_in_solution", "IVANCALC.Eaw.H5056.Phase52.Tests" in sln_text, "dedicated discriminator project registered")

phase52_csproj = root / "tests/IVANCALC.Eaw.H5056.Phase52.Tests/IVANCALC.Eaw.H5056.Phase52.Tests.csproj"
try:
    ET.parse(phase52_csproj)
    phase52_xml_ok = True
except Exception as exc:
    phase52_xml_ok = False
    errors.append(f"phase52_csproj_xml: {exc}")
checks.append({"name": "phase52_csproj_xml", "passed": phase52_xml_ok, "detail": str(phase52_csproj.relative_to(root))})

# -----------------------------------------------------------------------------
# Canonical GH contract integrity
# -----------------------------------------------------------------------------
spec = root / "specification/phase4"
critical_json = [
    "grasshopper_component_contract_v1.json",
    "grasshopper_typed_goo_contract_v1.json",
    "grasshopper_enum_contract_v1.json",
    "grasshopper_catalog_id_contract_v1.json",
    "grasshopper_serialization_contract_v1.json",
    "grasshopper_clean_runtime_policy_v1.json",
]
for name in critical_json:
    p = spec / name
    try:
        d = json.loads(p.read_text(encoding="utf-8-sig"))
        ok = d.get("release") == release
        check(f"json_{name}", ok, f"release={d.get('release')!r}")
    except Exception as exc:
        check(f"json_{name}", False, f"parse failed: {exc}")

comp = json.loads((spec / "grasshopper_component_contract_v1.json").read_text(encoding="utf-8-sig"))
by_id = {x["contractId"]: x for x in comp["components"]}
dist_names = [x["name"] for x in by_id["eaw.system.advanced.heating-distribution"]["inputs"]]
stor_names = [x["name"] for x in by_id["eaw.system.advanced.heating-storage"]["inputs"]]
check("gh_distribution_physical_slots", dist_names == ["Distribution Type ID", "Location ID", "Pipe Lengths", "Insulation ID", "Fittings Insulated"], repr(dist_names))
check("gh_storage_physical_slots", stor_names == ["Storage Type ID", "Volume", "Location ID", "Connections Insulated"], repr(stor_names))

# Existing registry checker must remain green at source level.
try:
    import subprocess
    proc = subprocess.run([sys.executable, str(root / "scripts/CHECK_PHASE5_1_CONTRACT_REGISTRY.py")], cwd=root, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=60)
    check("canonical_contract_registry", proc.returncode == 0, proc.stdout.strip().splitlines()[-1] if proc.stdout.strip() else f"exit={proc.returncode}")
except Exception as exc:
    check("canonical_contract_registry", False, f"checker failed: {exc}")

# -----------------------------------------------------------------------------
# Forbidden stale production/test/spec contracts
# -----------------------------------------------------------------------------
scan_roots = [root / "src", root / "tests", root / "specification/phase4"]
forbidden = ["DeclaredLossFraction", "DeclaredLossKilowattHoursPerYear", "KnownEquipmentUnitCount", "EquipmentUnitCount"]
hits: dict[str, list[str]] = {x: [] for x in forbidden}
for base in scan_roots:
    for p in base.rglob("*"):
        if not p.is_file() or p.suffix.lower() not in {".cs", ".json", ".csv", ".md"}:
            continue
        try:
            text = p.read_text(encoding="utf-8-sig")
        except UnicodeDecodeError:
            continue
        for token in forbidden:
            if token in text:
                hits[token].append(str(p.relative_to(root)))
for token, paths in hits.items():
    check(f"forbidden_{token}", not paths, "none" if not paths else "; ".join(paths[:10]))

# -----------------------------------------------------------------------------
# Source-marker checks: Annex D, Tables 10/27, Tables 29-34, Eq. 71/72
# -----------------------------------------------------------------------------
annex = (root / "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AnnexD.cs").read_text(encoding="utf-8")
for marker in [
    "ActualOrVirtualDwellingUnitCount",
    "building.NumberOfDwellingUnits",
    "context.ActualDwellingUnits",
    "context.VirtualUnitReferenceAreaSquareMetres",
    "EAW-H5056-ANNEXD-002",
    "EquipmentMultiplicity",
]:
    check(f"annexd_marker_{marker}", marker in annex, marker)

pipe = (root / "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056PipeInsulationCatalog.cs").read_text(encoding="utf-8")
for marker in ["DoubleDiameter", "OneAndHalfDiameterPre2025", "EqualDiameterPre2025", "0.17", "0.20", "0.24", "0.45"]:
    check(f"pipe_marker_{marker}", marker in pipe, marker)

storage_path = root / "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingStorageCatalog.cs"
storage = storage_path.read_text(encoding="utf-8")
for marker in [
    "0.5 + 0.31 * Math.Pow(volumeLitres, 0.5)",
    "0.5 + 0.28 * Math.Pow(volumeLitres, 0.4)",
    "0.5 + 0.25 * Math.Pow(volumeLitres, 0.4)",
    "200.0 + 35.0 * nominalPowerKilowatts",
    "25.0 * nominalPowerKilowatts",
    "insulated ? 0.66 : 1.32",
    "insulated ? 0.06 : 0.38",
    "2.0 * (insulated ? 0.14 : 0.80)",
    "ReferenceTestTemperatureDifferenceKelvin = 45.0",
    "EAW-H5056-WS-033",
]:
    check(f"storage_marker_{hashlib.md5(marker.encode()).hexdigest()[:8]}", marker in storage, marker)

kernel = (root / "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeEquationKernel.cs").read_text(encoding="utf-8")
check("kernel_eq71_present", "Eq71MonthlyHeatingStorageLoss" in kernel, "complete Eq. 71 kernel")
check("kernel_eq72_present", "Eq72HeatingStorageTemperatureDifference" in kernel, "Eq. 72 kernel")

full = (root / "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs").read_text(encoding="utf-8")
check("fullsystem_storage_catalog", "H5056HeatingStorageCatalog.TryResolve" in full, "typed storage catalog reaches production")
check("fullsystem_distribution_authoring", "HeatingDistributionAuthoring" in full, "physical distribution authoring reaches production")
check("fullsystem_storage_authoring", "HeatingStorageAuthoring" in full, "physical storage authoring reaches production")
check("no_bgf_storage_proxy", "GrossFloorAreaSquareMetres / 100" not in full and "BGF / 100" not in full, "no Phase-5.1 heating-storage BGF proxy")

# -----------------------------------------------------------------------------
# Independent numerical discriminators (do not call production helpers)
# -----------------------------------------------------------------------------
virtual_400 = 400.0 / 125.0
virtual_250 = 250.0 / 125.0
virtual_3125 = 312.5 / 125.0
check("annexd_virtual_400", near(virtual_400, 3.2), f"n={virtual_400:.17g}")
check("annexd_virtual_250", near(virtual_250, 2.0), f"n={virtual_250:.17g}")
check("annexd_virtual_3125", near(virtual_3125, 2.5), f"n={virtual_3125:.17g}")

volume = 25.0 * 8.0
qb = 0.5 + 0.25 * math.pow(volume, 0.4)
q_at = 0.66
eq71 = (qb / (24.0 * 45.0) + q_at / 1000.0) * (35.0 - 20.0) * 31.0 * 24.0
eq71_without_connections = (qb / (24.0 * 45.0)) * 15.0 * 31.0 * 24.0
check("table30_8kw_other", near(volume, 200.0), f"V={volume:.17g} L")
check("table29_200l_from1994", near(qb, 2.581383018504683), f"qb={qb:.17g} kWh/d")
check("eq71_complete", near(eq71, 34.039891191215055), f"QH,WS={eq71:.17g} kWh")
check("eq71_connection_discriminator", (eq71 - eq71_without_connections) > 7.0, f"delta={eq71-eq71_without_connections:.17g} kWh")
check("table30_manual_8kw", near(200.0 + 35.0 * 8.0, 480.0), "V=480 L")

# Tables 25/26 independent default-route discriminator for A=400 m2, n=1.
bf_unit = 400.0
distribution_len = 7.5 + 0.048 * bf_unit
riser_len = 0.10 * bf_unit
branch_len = 0.70 * bf_unit
check("table26_lengths", near(distribution_len, 26.7) and near(riser_len, 40.0) and near(branch_len, 280.0), f"{distribution_len}/{riser_len}/{branch_len} m")

# -----------------------------------------------------------------------------
# Dedicated test source must contain target discriminators and must not consume
# H5056-2 expected result tables as an oracle.
# -----------------------------------------------------------------------------
test_source = (root / "tests/IVANCALC.Eaw.H5056.Phase52.Tests/Program.cs").read_text(encoding="utf-8")
for marker in ["3.2", "2.581383018504683", "34.039891191215055", "CombinedDhwHeatingHigherTemperatureUnresolved", "EqualDiameterPre2025"]:
    check(f"phase52_test_marker_{marker}", marker in test_source, marker)
check("phase52_test_no_part2_target_lookup", "ExpectedHeb" not in test_source and "H5056_2" not in test_source, "dedicated tests derive expected values independently")

# -----------------------------------------------------------------------------
# Changed/new C# delimiter sanity check (lexical stripping of comments/strings).
# -----------------------------------------------------------------------------
csharp_files = [
    "src/IVANCALC.Eaw.Grasshopper/Goo/EawContractValues.cs",
    "src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs",
    "src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeEquationKernel.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056DhwLossCatalog.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056ExecutionProfiles.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCalculator.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AnnexD.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDistributionCatalog.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingStorageCatalog.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056PipeInsulationCatalog.cs",
    "tests/IVANCALC.Eaw.H5056.Validation.Tests/Program.cs",
    "tests/IVANCALC.Eaw.H5056.Phase52.Tests/Program.cs",
]

def strip_csharp(text: str) -> str:
    # A lightweight scanner sufficient for delimiter sanity; it is not a compiler.
    out=[]; i=0; n=len(text); state='code'
    while i<n:
        c=text[i]; d=text[i+1] if i+1<n else ''
        if state=='code':
            if c=='/' and d=='/': state='line'; i+=2; out.append('  '); continue
            if c=='/' and d=='*': state='block'; i+=2; out.append('  '); continue
            if c=='@' and d=='"': state='verbatim'; i+=2; out.append('  '); continue
            if c=='"': state='string'; i+=1; out.append(' '); continue
            if c=="'": state='char'; i+=1; out.append(' '); continue
            out.append(c); i+=1; continue
        if state=='line':
            if c=='\n': state='code'; out.append('\n')
            else: out.append(' ')
            i+=1; continue
        if state=='block':
            if c=='*' and d=='/': state='code'; out.append('  '); i+=2
            else: out.append('\n' if c=='\n' else ' '); i+=1
            continue
        if state=='string':
            if c=='\\': out.append('  '); i+=2
            elif c=='"': state='code'; out.append(' '); i+=1
            else: out.append('\n' if c=='\n' else ' '); i+=1
            continue
        if state=='verbatim':
            if c=='"' and d=='"': out.append('  '); i+=2
            elif c=='"': state='code'; out.append(' '); i+=1
            else: out.append('\n' if c=='\n' else ' '); i+=1
            continue
        if state=='char':
            if c=='\\': out.append('  '); i+=2
            elif c=="'": state='code'; out.append(' '); i+=1
            else: out.append(' '); i+=1
            continue
    return ''.join(out)

def balanced(text: str) -> tuple[bool,str]:
    clean=strip_csharp(text); stack=[]; pairs={')':'(',']':'[','}':'{'}
    for pos,c in enumerate(clean):
        if c in '([{': stack.append((c,pos))
        elif c in ')]}':
            if not stack or stack[-1][0] != pairs[c]: return False, f"mismatch {c} at {pos}"
            stack.pop()
    return (not stack, "balanced" if not stack else f"unclosed {stack[-1]}")

for rel in csharp_files:
    p=root/rel
    ok,detail=balanced(p.read_text(encoding="utf-8-sig"))
    check(f"csharp_delimiters_{rel.replace('/','_')}", ok, detail)

# -----------------------------------------------------------------------------
# Package hygiene
# -----------------------------------------------------------------------------
bin_obj = [str(p.relative_to(root)) for p in root.rglob("*") if p.is_dir() and p.name.lower() in {"bin","obj"}]
check("no_bin_obj", not bin_obj, "none" if not bin_obj else "; ".join(bin_obj[:20]))
licensed_patterns = ("OENORM_", "ÖNORM_", "OIB_RICHTLINIE", "OIB-RICHTLINIE", "EN_ISO_")
licensed_pdfs=[]
for p in root.rglob("*.pdf"):
    up=p.name.upper()
    if any(x.upper() in up for x in licensed_patterns): licensed_pdfs.append(str(p.relative_to(root)))
check("no_licensed_normative_pdfs", not licensed_pdfs, "none" if not licensed_pdfs else "; ".join(licensed_pdfs))

# -----------------------------------------------------------------------------
# Fingerprints of repaired source surface
# -----------------------------------------------------------------------------
fingerprint_files = [root/x for x in csharp_files] + [
    root/"Directory.Build.props", root/"history/solutions/Phase52.All.sln",
    spec/"grasshopper_component_contract_v1.json",
    spec/"grasshopper_parameter_registry_v1.csv",
    root/"specification/phase5/PHASE5_2_BASE_CHAIN_STORAGE_DISTRIBUTION.md",
]
fingerprints = {str(p.relative_to(root)): sha256(p) for p in fingerprint_files if p.exists()}

result = {
    "schemaVersion": "1.0",
    "release": release,
    "phase": "5.2",
    "status": "PASS" if not errors else "FAIL",
    "gate": "PHASE5_2_SOURCE_STATIC_RECONSTRUCTION_GATE",
    "generatedUtc": datetime.now(timezone.utc).isoformat(),
    "freshDotnetCompilationExecuted": False,
    "claimBoundary": "Static/source reconstruction gate only. This result is not a compiled .NET, Rhino or H5056-2 numerical certification.",
    "solutionProjects": project_count,
    "independentDiscriminators": {
        "virtualAnnexDN_BGF400": virtual_400,
        "table30VolumeL_8kWOther": volume,
        "table29QbKWhPerDay_200LFrom1994": qb,
        "eq71KWh": eq71,
        "eq71ConnectionContributionKWh": eq71-eq71_without_connections,
        "table26LengthsM_A400": {"distribution": distribution_len, "riser": riser_len, "branch": branch_len},
    },
    "checksPassed": sum(1 for c in checks if c["passed"]),
    "checksFailed": sum(1 for c in checks if not c["passed"]),
    "checks": checks,
    "sourceFingerprintsSha256": fingerprints,
}
(art / "PHASE5_2_SOURCE_AUDIT.json").write_text(json.dumps(result, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
log_lines=[f"{('PASS' if c['passed'] else 'FAIL')} | {c['name']} | {c['detail']}" for c in checks]
log_lines.append(f"SUMMARY | passed={result['checksPassed']} failed={result['checksFailed']} projects={project_count}")
(art / "logs/phase5.2-source-static-gate.log").write_text("\n".join(log_lines)+"\n", encoding="utf-8")
if errors:
    print("PHASE 5.2 SOURCE/STATIC GATE FAIL")
    for x in errors: print("FAIL |", x)
    sys.exit(1)
print(f"PHASE 5.2 SOURCE/STATIC GATE PASS | checks={result['checksPassed']} projects={project_count} eq71={eq71:.15f} kWh n400={virtual_400:.15g}")
