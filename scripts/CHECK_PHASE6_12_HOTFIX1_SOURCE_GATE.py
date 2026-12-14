from pathlib import Path

root = Path(__file__).resolve().parents[1]
engine = (root / "src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs").read_text(encoding="utf-8")
checks = {
    "canonical settings local": "BuildingCreatorSettings settings = request.Settings ?? new BuildingCreatorSettings();" in engine,
    "settings persisted": "request.Settings = settings;" in engine,
    "snapshot uses non-null local": "request.GroundElevationModel, m, settings.OrientationBandCount);" in engine,
    "obsolete nullable snapshot dereference absent": "request.GroundElevationModel, m, request.Settings.OrientationBandCount);" not in engine,
    "no null-forgiving patch": "request.Settings!.OrientationBandCount" not in engine,
}
failed = [name for name, ok in checks.items() if not ok]
for name, ok in checks.items():
    print(("PASS" if ok else "FAIL") + ": " + name)
if failed:
    raise SystemExit(1)
print(f"PHASE 6.12 HOTFIX1 SOURCE GATE: {len(checks)}/{len(checks)} PASS")
