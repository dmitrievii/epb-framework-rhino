from pathlib import Path

root = Path(__file__).resolve().parents[1]
component = (root / "src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs").read_text(encoding="utf-8")
provider = (root / "src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Context/IndoorConditionsProviders.cs").read_text(encoding="utf-8")
runtime = (root / "src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs").read_text(encoding="utf-8")
core = (root / "src/IVANCALC.Eaw.Core/Model/Zones.cs").read_text(encoding="utf-8")

checks = {
    "project override contract exists": "record UsageProfileOverrides(" in core,
    "source profile remains immutable": "Profile=source.Profile" in provider and "ProfileOverrides=overrides" in provider,
    "setpoint override flags propagate hourly": "CoolingSetpointIsOverride=source.CoolingSetpointIsOverride || overrides.CoolingSetpointCelsius.HasValue" in provider,
    "override provenance retained": "ZONE_MANAGER_PROJECT_PROFILE_OVERRIDE" in provider,
    "functional state owns overrides": "ProfileOverrides { get; set; } = new();" in component,
    "Hotel ACH can be overridden": '"HygienicAch"=>o with {HygienicAirChangePerHour=value}' in component,
    "RLT ACH can be overridden": '"RltAch"=>o with {RltAirChangePerHour=value}' in component,
    "profile UI exposes parameters": "PROFILE PARAMETERS · click to edit" in component,
    "UI shows source default": "Profile default:" in component and "←" in component,
    "per-parameter reset exists": "ResetFunctionalProfileOverride" in component,
    "reset-all exists": "Reset all profile overrides" in component,
    "profile switch clears overrides": "a.ProfileId=profile;a.ProfileOverrides=new();" in component,
    "provider switch clears overrides": "a.ScenarioId=a.ProviderId==\"SIA2024\"?\"Standard\":string.Empty;a.ProfileOverrides=new();" in component,
    "override persistence write": "OvHygienicAch" in component and "OvRltAch" in component,
    "panel minimum enlarged": "private const float MinPanelHeight = 560f;" in component,
    "use signature includes profile overrides": "ProfileOverrides = x.ProfileOverrides?.Signature" in runtime,
    "plan fingerprint includes resolved use": "Use = useMap.OrderBy" in runtime,
}

failed = [name for name, ok in checks.items() if not ok]
for name, ok in checks.items():
    print(("PASS" if ok else "FAIL"), name)
if failed:
    raise SystemExit(f"Repair12 static gate failed: {len(failed)}/{len(checks)}: {failed}")
print(f"PHASE 7.23.11 REPAIR12 FUNCTIONAL PROFILE OVERRIDES STATIC GATE PASS: {len(checks)}/{len(checks)}")
