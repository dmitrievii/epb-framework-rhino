#!/usr/bin/env python3
from __future__ import annotations

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
checks: list[tuple[bool, str]] = []

def check(condition: bool, label: str) -> None:
    checks.append((bool(condition), label))
    print(("PASS" if condition else "FAIL") + " | " + label)

def text(rel: str) -> str:
    return (ROOT / rel).read_text(encoding="utf-8", errors="replace")

print("IVANCALC EAW v0.6.0-alpha.7 release audit")

expected_version = "0.6.0-alpha.7"
expected_gha = "IVANCALC.Eaw-0.6.0-alpha.7-rhino8-net8.gha"

check("<VersionPrefix>0.6.0</VersionPrefix>" in text("Directory.Build.props"), "Directory.Build.props version prefix")
check("<VersionSuffix>alpha.7</VersionSuffix>" in text("Directory.Build.props"), "Directory.Build.props version suffix")
csproj = text("src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj")
check(f"<Version>{expected_version}</Version>" in csproj, "Grasshopper project version")
check(expected_gha in csproj, "Grasshopper distribution name")

for rel in [
    "README.md", "RELEASE_NOTES.md", "STATUS.md", "STATUS_GHA.md",
    "GRASSHOPPER_QUICK_START.md", "ARCHITECTURE_STAGE4_H5050_ALPHA7.md",
    "dist/README.txt", "build.bat", "scripts/BUILD_GHA.bat",
    "scripts/INSTALL_GHA.bat", "scripts/STAGE_GHA_PAYLOAD.ps1",
    "scripts/RUN_STAGE4_H5050_ALPHA7_VALIDATION.bat",
]:
    check("alpha.7" in text(rel) or expected_gha in text(rel), f"release identity in {rel}")

solution = text("IVANCALC.Eaw.sln")
check("IVANCALC.Eaw.H5050.Validation.Tests" in solution, "H 5050 validation project in solution")
check((ROOT / "tests/IVANCALC.Eaw.H5050.Validation.Tests/Program.cs").is_file(), "H 5050 compiled validation runner")

h5050_manifest = json.loads(text("validation/H5050_2_2025/h5050-2-validation-manifest.json"))
check(h5050_manifest["summary"]["validationVariantsRegistered"] == 44, "H 5050-2 validation register = 44")
check(h5050_manifest["summary"]["numericTargetsTranscribed"] == 0, "H 5050-2 numeric targets honestly open")
check(h5050_manifest["summary"]["numericallyAccepted"] == 0, "H 5050-2 numerical acceptance honestly open")
check(h5050_manifest["productionSafety"]["validationTargetLookupUsed"] is False, "H 5050 validation target lookup disabled")
check(h5050_manifest["productionSafety"]["publicH5050ComponentAdded"] is False, "no public H 5050 component")

h5056_manifest = json.loads(text("validation/H5056_2_2025/full/h5056-1-alpha7-source-input-closure.json"))
check(h5056_manifest["registeredFullSystemPresets"] == 22, "H 5056 full-system preset register = 22")
check(h5056_manifest["sourceClosedFullSystemPresets"] == 0, "H 5056 source-closed presets honestly open")
check(h5056_manifest["h5056_2FullHebNumericallyAcceptedCases"] == 0, "H 5056-2 full HEB acceptance honestly open")
check(h5056_manifest["productionSafety"]["inferredDefaultsPromoteSourceClosure"] is False, "inferred H 5056 defaults cannot promote closure")

status = text("STATUS.md")
check("H5056 IsFullNormativeCoverage = false" in status, "H 5056 full-coverage flag false")
check("H5050 IsSourceSurfaceClosed   = false" in status, "H 5050 source-closure flag false")
check("H5050_2NumericallyAccepted    = false" in status, "H 5050 numerical-acceptance flag false")

base = ROOT.parent / "IVANCALC_Eaw_v0_6_0_alpha_6_h5056_numerical_closure" / "src/IVANCALC.Eaw.Grasshopper/Components"
work = ROOT / "src/IVANCALC.Eaw.Grasshopper/Components"
base_names = sorted(p.name for p in base.glob("*.cs")) if base.is_dir() else []
work_names = sorted(p.name for p in work.glob("*.cs"))
check(len(work_names) == 16, "public component source file count = 16")
check(base_names == work_names if base_names else True, "public component filename set unchanged from alpha.6")
check(not (work / "EawH5050Component.cs").exists(), "no EawH5050Component source")

forbidden_suffixes = {".dll", ".gha", ".pdb", ".user"}
forbidden_dirs = {"bin", "obj", ".vs"}
violations: list[str] = []
for p in ROOT.rglob("*"):
    rel_parts = p.relative_to(ROOT).parts
    if any(part in forbidden_dirs for part in rel_parts):
        violations.append(str(p.relative_to(ROOT)))
    elif p.is_file() and p.suffix.lower() in forbidden_suffixes:
        violations.append(str(p.relative_to(ROOT)))
check(not violations, "source package contains no bin/obj/dll/gha/pdb/user artifacts")
if violations:
    for item in violations[:20]:
        print("  artifact: " + item)

production_cs = "\n".join(
    p.read_text(encoding="utf-8", errors="replace")
    for p in (ROOT / "src").rglob("*.cs")
)
check("numericTargetsTranscribed" not in production_cs, "validation manifest fields absent from production source")
check("H5050_2NumericallyAccepted = true" not in production_cs, "no hard-coded H 5050 acceptance true")
check("IsFullNormativeCoverage = true" not in production_cs, "no hard-coded H 5056 full coverage true")

failed = [label for ok, label in checks if not ok]
print(f"checks={len(checks)} failed={len(failed)}")
if failed:
    print("FAILED CHECKS:")
    for label in failed:
        print(" - " + label)
    sys.exit(1)
print("RESULT: 0")
