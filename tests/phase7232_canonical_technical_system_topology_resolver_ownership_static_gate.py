from __future__ import annotations
from pathlib import Path
import csv
import hashlib
import sys

ROOT = Path(__file__).resolve().parents[1]
checks = []

def check(ok: bool, name: str, detail: str = "") -> None:
    checks.append((ok, name, detail))
    print(("PASS" if ok else "FAIL"), name, detail)

resolver = ROOT / "src/IVANCALC.Eaw.Core/TechnicalSystems/TechnicalSystemTopologyResolver.cs"
tests = ROOT / "tests/IVANCALC.Eaw.Phase7232.TopologyResolver.Tests/Program.cs"
report = ROOT / "specification/phase7_23/PHASE7_23_2_CANONICAL_TECHNICAL_SYSTEM_TOPOLOGY_RESOLVER_OWNERSHIP.md"
matrix = ROOT / "specification/phase7_23/PHASE7_23_2_OWNERSHIP_RESOLUTION_MATRIX.csv"
diag = ROOT / "specification/phase7_23/PHASE7_23_2_DIAGNOSTIC_REGISTER.csv"
parent_inventory = ROOT / "PACKAGE_INVENTORY_PHASE7_23_1_CANONICAL_TECHNICAL_SYSTEM_CONTRACTS_H505X_BOOTSTRAP.csv"

for p, label in [
    (resolver, "resolver source present"), (tests, "resolver executable harness present"),
    (report, "resolver architecture report present"), (matrix, "ownership matrix present"),
    (diag, "diagnostic register present"), (parent_inventory, "Phase 7.23.1 parent inventory retained")]:
    check(p.is_file(), label, str(p.relative_to(ROOT)) if p.exists() else "missing")

rt = resolver.read_text(encoding="utf-8")
for symbol in [
    "EawTechnicalSystemTopologyResolver", "EawTechnicalSystemTopologyResolution",
    "EawResolvedTechnicalServicePath", "EawResolvedNodeOwnership", "EawResolvedPlantScope",
    "EawResolvedPathState", "EawOwnershipState", "EawTopologyResolutionFinding"
]:
    check(symbol in rt, f"resolver contract {symbol}")

check("ZoneEmissionAssignments" in rt, "zone ownership begins from explicit emission assignments")
check("BuildMembership(model.Plants)" in rt, "Plant membership is ownership source")
check("AmbiguousMultiplePlants" in rt and "EAW-TSR-010" in rt, "multiple Plant ownership fails closed")
check("EAW-TSR-014" in rt and "not a member of that Plant" in rt, "dispatch containment enforced")
check("EAW-TSR-015" in rt and "transfer/interface node" in rt, "cross-Plant physical edge fails closed")
check("GeneratorIds.Count == 0" in rt and "EAW-TSR-050" in rt, "missing generation remains fail-visible")
check("EAW-TSR-060" in rt and "unconsumed physical inventory" in rt, "orphan physical inventory retained")
check("TechnologyId" not in rt, "resolver does not merge/resolve ownership by technology identity")
check("SourceNote" not in rt, "resolver does not merge/resolve ownership by source-note similarity")
check("H5056" not in rt and "H5057" not in rt and "H5058" not in rt, "Core resolver is H505x/provider neutral")
check("EawDispatchMode" not in rt, "resolver does not convert dispatch mode into physical topology")
check("new EawSystemConnection" not in rt, "resolver never fabricates physical connections")

# In the 7.23.2 package the resolver has no production consumer. Descendant Phase 7.23.3 is allowed
# to consume it only through the explicit Stage-G observational authoring seam.
production_refs = []
for p in (ROOT / "src").rglob("*.cs"):
    if p == resolver:
        continue
    text = p.read_text(encoding="utf-8", errors="ignore")
    if "EawTechnicalSystemTopologyResolver" in text:
        production_refs.append(str(p.relative_to(ROOT)))
phase7233 = ROOT / "src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/CanonicalSystemAuthoringRuntime.cs"
if phase7233.is_file():
    check(production_refs == ["src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/CanonicalSystemAuthoringRuntime.cs"],
          "7.23.3 production consumption limited to explicit Stage-G authoring seam", ", ".join(production_refs))
else:
    check(not production_refs, "no production consumer rewired to resolver", ", ".join(production_refs))

# Verify critical Phase 7.23.1/production files against the authoritative parent inventory.
with parent_inventory.open(newline="", encoding="utf-8") as f:
    rows = {row["path"]: row["sha256"] for row in csv.DictReader(f)}
critical = [
    "src/IVANCALC.Eaw.Core/TechnicalSystems/TechnicalSystemContracts.cs",
    "src/IVANCALC.Eaw.Core/TechnicalSystems/TechnicalSystemValidator.cs",
    "src/IVANCALC.Eaw.Normative.At2025/H505xTechnicalSystemBootstrap.cs",
    "src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs",
    "scripts/BUILD_GHA.bat",
]
for rel in critical:
    p = ROOT / rel
    expected = rows.get(rel)
    actual = hashlib.sha256(p.read_bytes()).hexdigest() if p.is_file() else "MISSING"
    if phase7233.is_file() and rel == "src/IVANCALC.Eaw.Normative.At2025/H505xTechnicalSystemBootstrap.cs":
        text = p.read_text(encoding="utf-8", errors="ignore") if p.is_file() else ""
        check("effectiveGeneratorKind = definition.GeneratorClassification?.GeneratorKind ?? metadata.GeneratorKind" in text,
              "7.23.3 bootstrap delta limited to explicit generator-classification precedence repair", actual[:12])
    else:
        check(expected is not None and actual == expected, f"parent-preserved {rel}", actual[:12])

# Retained 7.23.1 gate still exists and remains the byte-level H505x preservation authority.
check((ROOT / "tests/phase7231_canonical_technical_system_contracts_h505x_bootstrap_static_gate.py").is_file(), "Phase 7.23.1 preservation gate retained")

failed = [x for x in checks if not x[0]]
print(f"SUMMARY {len(checks)-len(failed)}/{len(checks)} PASS")
sys.exit(1 if failed else 0)
