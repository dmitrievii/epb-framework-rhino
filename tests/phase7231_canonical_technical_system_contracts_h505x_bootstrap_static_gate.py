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

contracts = ROOT / "src/IVANCALC.Eaw.Core/TechnicalSystems/TechnicalSystemContracts.cs"
validator = ROOT / "src/IVANCALC.Eaw.Core/TechnicalSystems/TechnicalSystemValidator.cs"
bootstrap = ROOT / "src/IVANCALC.Eaw.Normative.At2025/H505xTechnicalSystemBootstrap.cs"
report = ROOT / "specification/phase7_23/PHASE7_23_1_CANONICAL_TECHNICAL_SYSTEM_CONTRACTS_H505X_BOOTSTRAP.md"
inventory = ROOT / "specification/phase7_23/PHASE7_23_1_H505X_CONSTRUCT_INVENTORY.csv"
relations = ROOT / "specification/phase7_23/PHASE7_23_1_CANONICAL_RELATION_MATRIX.csv"
manifest = ROOT / "specification/phase7_23/PHASE7_23_1_H505X_PRESERVATION_MANIFEST.csv"

for path, name in [(contracts,"canonical contracts present"),(validator,"validator present"),(bootstrap,"H505x bootstrap present"),(report,"architecture report present"),(inventory,"construct inventory present"),(relations,"relation matrix present"),(manifest,"preservation manifest present")]:
    check(path.is_file(), name, str(path.relative_to(ROOT)) if path.exists() else "missing")

ct = contracts.read_text(encoding="utf-8")
for symbol in [
    "EawTechnicalSystemModel", "EawEmissionSystem", "EawZoneEmissionAssignment",
    "EawDistributionCircuit", "EawPlant", "EawGeneratorUnit", "EawStorageUnit",
    "EawEnergyPort", "EawSystemConnection", "EawDispatchPolicy"
]:
    check(symbol in ct, f"contract {symbol}")

check("IsHeated(ZoneId zoneId)" in ct and "ZoneEmissionAssignments.Any" in ct, "conditioning derived from emission assignment")
check("GeneratorUnits.Any" not in ct.split("public bool IsHeated",1)[1].split("}",1)[0], "IsHeated independent from generator presence")

bt = bootstrap.read_text(encoding="utf-8")
for forbidden in ["H5056HeatingDhwResult", "H5057RltResult", "H5058CoolingResult", "H5058ZoneResult", "H5056MonthlySystemLedger"]:
    check(forbidden not in bt, f"bootstrap does not read calculated result {forbidden}")
check("EawDispatchMode.BivalentAlternative" in bt, "bivalent dispatch retained")
check("EawEmissionSupplyMode.DirectLocal" in bt, "direct-local topology retained")
check("EawTransferMedium.Refrigerant" in bt, "refrigerant topology retained")
check("H505X-BOOT-201" in bt and "not guessed" in bt, "H5057 missing zone ownership is fail-visible")
check("H505X-BOOT-301" in bt and "transfer-unit seam" in bt, "RLT coil transfer seam explicit")

# Existing H5056/H5057/H5058 source and the native build script must remain byte-identical to the
# frozen Repair6 baseline captured before Phase 7.23.1 implementation.
with manifest.open(newline="", encoding="utf-8") as f:
    rows = list(csv.DictReader(f))
for row in rows:
    p = ROOT / row["path"]
    actual = hashlib.sha256(p.read_bytes()).hexdigest() if p.is_file() else "MISSING"
    check(actual == row["sha256"], f"preserved {row['path']}", actual[:12])

build = ROOT / "scripts/BUILD_GHA.bat"
check(hashlib.sha256(build.read_bytes()).hexdigest() == "597ac2e36e65b46ff55ee30ae8e0b7bb05fdf872291dd66306f29d5a9663c3bb", "BUILD_GHA remains known working contract")

failed = [x for x in checks if not x[0]]
print(f"SUMMARY {len(checks)-len(failed)}/{len(checks)} PASS")
sys.exit(1 if failed else 0)
