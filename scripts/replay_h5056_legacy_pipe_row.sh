#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DOTNET="${DOTNET:-$(command -v dotnet || true)}"
[[ -n "$DOTNET" ]] || { echo "dotnet SDK is required" >&2; exit 2; }
OUT="${1:-$ROOT/validation/H5056_2_2025/reconciliation/legacy-pre2025-pipe-row-replay.csv}"
DHW="$ROOT/src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056DhwLossCatalog.cs"
HEAT="$ROOT/src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDistributionCatalog.cs"
TMP="$(mktemp -d)"
cp "$DHW" "$TMP/dhw.cs"
cp "$HEAT" "$TMP/heat.cs"
restore(){
  cp "$TMP/dhw.cs" "$DHW"
  cp "$TMP/heat.cs" "$HEAT"
  rm -rf "$TMP"
}
trap restore EXIT
python3 - "$DHW" "$HEAT" <<'PY'
from pathlib import Path
import sys
for name in sys.argv[1:]:
    p=Path(name); s=p.read_text()
    old='H5056PipeInsulationRatio.ThreeThirds => 0.20,'
    if s.count(old) != 1:
        raise SystemExit(f'Expected exactly one modern 3/3 row in {p}, found {s.count(old)}')
    p.write_text(s.replace(old,'H5056PipeInsulationRatio.ThreeThirds => 0.24,'))
PY
P="$ROOT/tools/IVANCALC.Eaw.H5056.ResidualScratch/IVANCALC.Eaw.H5056.ResidualScratch.csproj"
"$DOTNET" clean "$P" -c Release --nologo >/dev/null
"$DOTNET" build "$P" -c Release --nologo --ignore-failed-sources -m:1 >/dev/null
mkdir -p "$(dirname "$OUT")"
"$DOTNET" run --project "$P" -c Release --no-build -- "$ROOT" > "$OUT"
# The trap restores production source. Validate replay header before exit.
head -1 "$OUT" | grep -q '^Case,Month,Target,Actual,Delta,'
