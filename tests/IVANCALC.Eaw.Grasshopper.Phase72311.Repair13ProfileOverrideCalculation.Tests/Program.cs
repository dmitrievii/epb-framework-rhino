using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using System.Reflection;

var failed = new List<string>();
var checks = 0;
void Check(bool ok, string name, string detail = "")
{
    checks++;
    if (ok) Console.WriteLine($"PASS {name}");
    else failed.Add($"FAIL {name}: {detail}");
}

var model = new BuildingModelSnapshot
{
    ModelId = "REPAIR13-PROFILE-OVERRIDE-CALCULATION",
    IsValid = true,
    Zones = new[]
    {
        new ZoneRecord
        {
            ZoneId = "Z01", BuildingId = "B1", StoreyId = "S00", LevelIndex = 0, ComponentIndex = 0,
            ExternalKey = "Hotel surrogate zone", SourceGroup = "TEST", FloorAreaM2 = 100, VolumeM3 = 300
        }
    }
};

var flags = BindingFlags.Instance | BindingFlags.NonPublic;
var manager = new ZoneManagerComponent();
GH_TestDataAccess Solve()
{
    var da = new GH_TestDataAccess().WithInput(0, model);
    manager.TestSolve(da);
    return da;
}

Solve();
typeof(ZoneManagerComponent).GetMethod("ActivateSet", flags)!.Invoke(manager, new object[] { "Default" });
typeof(ZoneManagerComponent).GetMethod("SetProfile", flags)!.Invoke(manager, new object[] { "HOTEL" });
var baseline = (EawZoneAssignmentPlan)Solve().Data[0]!;
var baselineUse = baseline.IndoorConditionsByZoneId["Z01"];
Check(Math.Abs((baselineUse.Profile?.HygienicAirChangePerHour ?? -1) - 0.65) < 1e-9, "baseline HOTEL nHyg is 0.65");
Check(Math.Abs((baseline.Systems?.Ventilation.Single().CoreVentilation?.HygienicAirChangeRatePerHour ?? -1) - 0.65) < 1e-9,
    "baseline Stage-D ventilation materializes HOTEL nHyg=0.65");

var trySet = typeof(ZoneManagerComponent).GetMethod("TrySetFunctionalProfileOverride", flags)!;
bool Set(string key, double value)
{
    var args = new object?[] { key, value, null };
    var ok = (bool)trySet.Invoke(manager, args)!;
    Check(ok, $"override {key} accepted", args[2]?.ToString() ?? "");
    return ok;
}

Set("HeatingSetpoint", 19.0);
Set("CoolingSetpoint", 25.0);
Set("HygienicAch", 0.38);
Set("RltAch", 0.55);
Set("NightAch", 0.75);
Set("InternalGainsH", 3.2);
Set("InternalGainsC", 3.6);
Set("DhwDemand", 18.0);

var overridden = (EawZoneAssignmentPlan)Solve().Data[0]!;
var use = overridden.IndoorConditionsByZoneId["Z01"];
var p = use.Profile!;
var ov = use.ProfileOverrides!;
Check(p.Id.Value == "HOTEL", "Assignment Plan keeps HOTEL as the sole source profile identity");
Check(Math.Abs(p.HygienicAirChangePerHour - 0.65) < 1e-9, "Assignment Plan source HOTEL remains immutable");
Check(Math.Abs((ov.HeatingSetpointCelsius ?? -1) - 19.0) < 1e-9, "Assignment Plan stores thetaH override separately");
Check(Math.Abs((ov.CoolingSetpointCelsius ?? -1) - 25.0) < 1e-9, "Assignment Plan stores thetaC override separately");
Check(Math.Abs((ov.HygienicAirChangePerHour ?? -1) - 0.38) < 1e-9, "Assignment Plan stores nHyg override separately");
Check(Math.Abs((ov.RltAirChangePerHour ?? -1) - 0.55) < 1e-9, "Assignment Plan stores nRLT override separately");
Check(Math.Abs((ov.NightAirChangePerHour ?? -1) - 0.75) < 1e-9, "Assignment Plan stores nNight override separately");
Check(Math.Abs((ov.InternalGainsHeatingWattsPerSquareMetre ?? -1) - 3.2) < 1e-9, "Assignment Plan stores qiH override separately");
Check(Math.Abs((ov.InternalGainsCoolingWattsPerSquareMetre ?? -1) - 3.6) < 1e-9, "Assignment Plan stores qiC override separately");
Check(Math.Abs((ov.DailyDhwHeatDemandWhPerSquareMetre ?? -1) - 18.0) < 1e-9, "Assignment Plan stores DHW override separately");

// This is the Stage-D seam that Repair12 missed: system presets must consume the effective profile,
// not re-resolve HOTEL from the source library by id.
var vent = overridden.Systems?.Ventilation.SingleOrDefault()?.CoreVentilation;
Check(vent is not null, "Stage-D ventilation remains materialized");
Check(Math.Abs((vent?.HygienicAirChangeRatePerHour ?? -1) - 0.38) < 1e-9,
    "Stage-D ventilation consumes overridden nHyg=0.38", $"actual={vent?.HygienicAirChangeRatePerHour}");

// Canonical calculation seam: EawUseZone stores source identity + overrides only.
// The resolved calculation profile is created transiently on demand and keeps the HOTEL identity.
var service = new At2025UsageProfileService(new At2025ClimateDataRepository());
var projectZone = new EawUseZone(
    new ZoneId("Z01"), "Z01", new UsageProfileId("HOTEL"), 100, 300,
    ConstructionMassClass.Medium, null, true, true)
{
    ProfileOverrides = ov
};
var resolved = projectZone.ResolveUsageProfile(service);
Check(resolved.Id.Value == "HOTEL", "canonical resolver preserves HOTEL identity");
Check(Math.Abs(resolved.HygienicAirChangePerHour - 0.38) < 1e-9, "canonical resolver applies nHyg override");
Check(Math.Abs(resolved.InternalGainsHeatingWattsPerSquareMetre - 3.2) < 1e-9, "canonical resolver applies qiH override");
Check(Math.Abs(resolved.DailyDhwHeatDemandWhPerSquareMetre - 18.0) < 1e-9, "canonical resolver applies DHW override");

var sourceOnlyZone = projectZone with { ProfileOverrides = null };
var sourceResolved = sourceOnlyZone.ResolveUsageProfile(service);
Check(Math.Abs(sourceResolved.HygienicAirChangePerHour - 0.65) < 1e-9,
    "canonical resolver returns source HOTEL when no overrides are present");

if (failed.Count > 0)
{
    foreach (var f in failed) Console.Error.WriteLine(f);
    Environment.Exit(1);
}
Console.WriteLine($"PHASE 7.23.11 REPAIR13 PROFILE OVERRIDE CALCULATION TESTS PASS: {checks}/{checks}");
