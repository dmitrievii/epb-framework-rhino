using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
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
    ModelId = "REPAIR12-FUNCTIONAL-PROFILE-OVERRIDES",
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

ResolvedUsageProfile Resolved(EawUseContextDefinition use)
    => UsageProfileOverrideResolution.Apply(use.Profile!, use.ProfileOverrides);

Solve();
typeof(ZoneManagerComponent).GetMethod("ActivateSet", flags)!.Invoke(manager, new object[] { "Default" });
typeof(ZoneManagerComponent).GetMethod("SetProfile", flags)!.Invoke(manager, new object[] { "HOTEL" });
var hotel = (EawZoneAssignmentPlan)Solve().Data[0]!;
var hotelUse = hotel.IndoorConditionsByZoneId["Z01"];
Check(hotelUse.Profile?.Id.Value == "HOTEL", "Hotel profile selected");
Check(Math.Abs((hotelUse.Profile?.HygienicAirChangePerHour ?? -1) - 0.65) < 1e-9, "Hotel source hygienic ACH is 0.65 1/h");
Check(Math.Abs((hotelUse.Profile?.RltAirChangePerHour ?? -1) - 1.0) < 1e-9, "Hotel source RLT ACH is 1.0 1/h");
var originalFingerprint = hotel.ValueFingerprint;

var trySet = typeof(ZoneManagerComponent).GetMethod("TrySetFunctionalProfileOverride", flags)!;
var invokeArgs = new object?[] { "HygienicAch", 0.38, null };
var accepted = (bool)trySet.Invoke(manager, invokeArgs)!;
Check(accepted, "Hygienic ACH override accepted", invokeArgs[2]?.ToString() ?? "");
var overridden = (EawZoneAssignmentPlan)Solve().Data[0]!;
var overriddenUse = overridden.IndoorConditionsByZoneId["Z01"];
Check(Math.Abs(Resolved(overriddenUse).HygienicAirChangePerHour - 0.38) < 1e-9, "Assignment Plan carries hygienic ACH override separately and resolves to 0.38");
Check(Math.Abs((Resolved(overriddenUse).RltAirChangePerHour ?? -1) - 1.0) < 1e-9, "unmodified Hotel RLT ACH remains source value");
Check(overriddenUse.Diagnostics?.Any(x => x.Contains("ZONE_MANAGER_PROJECT_PROFILE_OVERRIDE", StringComparison.Ordinal)) == true,
    "Indoor Conditions diagnostics retain project-override provenance");
Check(overridden.ValueFingerprint != originalFingerprint, "Assignment Plan fingerprint changes when profile override changes");

invokeArgs = new object?[] { "RltAch", 0.38, null };
accepted = (bool)trySet.Invoke(manager, invokeArgs)!;
Check(accepted, "RLT ACH override accepted", invokeArgs[2]?.ToString() ?? "");
var overriddenBoth = (EawZoneAssignmentPlan)Solve().Data[0]!;
Check(Math.Abs((Resolved(overriddenBoth.IndoorConditionsByZoneId["Z01"]).RltAirChangePerHour ?? -1) - 0.38) < 1e-9,
    "Assignment Plan carries RLT ACH override separately and resolves to 0.38");

// Invalid override must fail closed and leave the previous effective value intact.
invokeArgs = new object?[] { "HygienicAch", -0.1, null };
accepted = (bool)trySet.Invoke(manager, invokeArgs)!;
Check(!accepted, "negative ACH override rejected");
var afterInvalid = (EawZoneAssignmentPlan)Solve().Data[0]!;
Check(Math.Abs(Resolved(afterInvalid.IndoorConditionsByZoneId["Z01"]).HygienicAirChangePerHour - 0.38) < 1e-9,
    "rejected override does not corrupt previous value");

// Reset one parameter, then all parameters.
typeof(ZoneManagerComponent).GetMethod("ResetFunctionalProfileOverride", flags)!.Invoke(manager, new object[] { "HygienicAch" });
var resetOne = (EawZoneAssignmentPlan)Solve().Data[0]!;
Check(Math.Abs(Resolved(resetOne.IndoorConditionsByZoneId["Z01"]).HygienicAirChangePerHour - 0.65) < 1e-9,
    "single reset restores Hotel hygienic ACH source default");
Check(Math.Abs((Resolved(resetOne.IndoorConditionsByZoneId["Z01"]).RltAirChangePerHour ?? -1) - 0.38) < 1e-9,
    "single reset leaves other project overrides intact");

typeof(ZoneManagerComponent).GetMethod("ResetAllFunctionalProfileOverrides", flags)!.Invoke(manager, null);
var resetAll = (EawZoneAssignmentPlan)Solve().Data[0]!;
Check(Math.Abs(Resolved(resetAll.IndoorConditionsByZoneId["Z01"]).HygienicAirChangePerHour - 0.65) < 1e-9,
    "reset all restores hygienic ACH default");
Check(Math.Abs((Resolved(resetAll.IndoorConditionsByZoneId["Z01"]).RltAirChangePerHour ?? -1) - 1.0) < 1e-9,
    "reset all restores RLT ACH default");

// Setpoint override must reach both canonical use criterion and cloned AT profile.
invokeArgs = new object?[] { "CoolingSetpoint", 25.0, null };
accepted = (bool)trySet.Invoke(manager, invokeArgs)!;
Check(accepted, "cooling setpoint override accepted", invokeArgs[2]?.ToString() ?? "");
var setpoint = (EawZoneAssignmentPlan)Solve().Data[0]!;
var setpointUse = setpoint.IndoorConditionsByZoneId["Z01"];
Check(Math.Abs((setpointUse.CoolingSetpointCelsius ?? -1) - 25.0) < 1e-9 && setpointUse.CoolingSetpointIsOverride,
    "canonical cooling criterion is explicitly overridden");
Check(Math.Abs((Resolved(setpointUse).CoolingSetpointCelsius ?? -1) - 25.0) < 1e-9
    && Math.Abs((setpointUse.Profile?.CoolingSetpointCelsius ?? -1) - 26.0) < 1e-9,
    "AT source profile stays immutable while transient resolved profile carries cooling setpoint override");

// Changing source profile clears project overrides, preventing accidental carry-over.
typeof(ZoneManagerComponent).GetMethod("SetProfile", flags)!.Invoke(manager, new object[] { "OFFICE" });
var office = (EawZoneAssignmentPlan)Solve().Data[0]!;
Check(office.IndoorConditionsByZoneId["Z01"].Profile?.Id.Value == "OFFICE", "profile change succeeds");
Check(office.IndoorConditionsByZoneId["Z01"].CoolingSetpointCelsius != 25.0,
    "profile change clears stale project overrides");

if (failed.Count > 0)
{
    foreach (var f in failed) Console.Error.WriteLine(f);
    Environment.Exit(1);
}
Console.WriteLine($"PHASE 7.23.11 REPAIR12 FUNCTIONAL PROFILE OVERRIDE RUNTIME TESTS PASS: {checks}/{checks}");
