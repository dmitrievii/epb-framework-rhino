using Grasshopper.Kernel;
using IVANCALC.BuildingCreator.Core;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Components;
using IVANCALC.Eaw.Grasshopper.Goo;
using System.Reflection;
using System.Collections;
using GH_IO.Serialization;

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

var methods=typeof(ZoneManagerComponent);
var parameterRows=((IEnumerable)methods.GetMethod("ActiveFunctionalProfileParameters",flags)!
    .Invoke(manager,null)!).Cast<object>().ToDictionary(row=>(string)row.GetType().GetProperty("Key")!.GetValue(row)!);
string[] expectedFields=["HeatingSetpoint","CoolingSetpoint","DailyUsageHours","DailyHeatingHours",
    "AnnualHeatingDays","DailyCoolingHours","HumidityClass","MoistureExcess","HumidityRequirement",
    "HygienicAch","RltAch","DailyRltHours","AnnualRltDays","NightAch","DailyNightVentHours","AnnualCoolingDays",
    "InternalGainsH","InternalGainsC","PersonGainFraction","EquipmentGainFraction","MaintainedIlluminance",
    "AnnualLightingDay","AnnualLightingNight","DhwDemand"];
foreach(var key in expectedFields)
{
    Check(parameterRows.ContainsKey(key),$"AT dataset field {key} has a workspace row");
    var provenance=(string)methods.GetMethod("ActiveProfileParameterSource",flags)!.Invoke(manager,[key])!;
    Check(provenance.Contains("B 8110-5:2025-10")&&provenance.Contains("/HOTEL"),$"{key} resolves provenance");
}
var schedules=((IEnumerable)methods.GetMethod("ActiveFunctionalProfileSchedules",flags)!
    .Invoke(manager,null)!).Cast<object>().ToDictionary(row=>(string)row.GetType().GetProperty("Key")!.GetValue(row)!);
Check(schedules.ContainsKey("MonthlyUsageDays")&&schedules.ContainsKey("MonthlyUsageHours"),
    "Workspace exposes both the source calendar and its derived monthly hours");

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
var archive=new GH_Chunk();
methods.GetMethod("WriteUsageProfiles",flags)!.Invoke(manager,[archive]);
var reopened=new ZoneManagerComponent();
methods.GetMethod("ReadUsageProfiles",flags)!.Invoke(reopened,[archive]);
var reopenedInput=new GH_TestDataAccess().WithInput(0,model);
reopened.TestSolve(reopenedInput);
var restored=(EawZoneAssignmentPlan)reopenedInput.Data[0]!;
Check(restored.ValueFingerprint==setpoint.ValueFingerprint&&
      Resolved(restored.IndoorConditionsByZoneId["Z01"]).CoolingSetpointCelsius==25,
    "Reopened input retains the effective override and calculation identity");

// Changing source profile clears project overrides, preventing accidental carry-over.
typeof(ZoneManagerComponent).GetMethod("SetProfile", flags)!.Invoke(manager, new object[] { "OFFICE" });
var office = (EawZoneAssignmentPlan)Solve().Data[0]!;
Check(office.IndoorConditionsByZoneId["Z01"].Profile?.Id.Value == "OFFICE", "profile change succeeds");
Check(office.IndoorConditionsByZoneId["Z01"].CoolingSetpointCelsius != 25.0,
    "profile change clears stale project overrides");

foreach(var id in new[]{"WG_1_2","WG_10_PLUS","OFFICE"})
{
    methods.GetMethod("SetProfile",flags)!.Invoke(manager,[id]);
    var assigned=(EawZoneAssignmentPlan)Solve().Data[0]!;
    Check(assigned.IndoorConditionsByZoneId["Z01"].Profile?.Id.Value==id,
        $"Historical corpus profile {id} reaches the calculation-ready assignment");
}
methods.GetMethod("CloneActiveAsProjectProfile",flags)!.Invoke(manager,["Office schedule"]);
var days=Enumerable.Repeat(18d,12).ToArray();
var scheduleArgs=new object?[]{"MonthlyUsageDays",days,null};
Check((bool)methods.GetMethod("TrySetFunctionalProfileSchedule",flags)!.Invoke(manager,scheduleArgs)!,
    "Cloned profile accepts a declared monthly calendar",scheduleArgs[2]?.ToString()??"");
var scheduleArchive=new GH_Chunk();
methods.GetMethod("WriteUsageProfiles",flags)!.Invoke(manager,[scheduleArchive]);
var restoredClone=new ZoneManagerComponent();
methods.GetMethod("ReadUsageProfiles",flags)!.Invoke(restoredClone,[scheduleArchive]);
var restoredCloneInput=new GH_TestDataAccess().WithInput(0,model);
restoredClone.TestSolve(restoredCloneInput);
var cloneUse=((EawZoneAssignmentPlan)restoredCloneInput.Data[0]!).IndoorConditionsByZoneId["Z01"];
Check(cloneUse.Profile?.Id.Value=="OFFICE"&&Resolved(cloneUse).MonthlyUsageDays.ToArray().SequenceEqual(days),
    "Cloned profile restores declared calendar and source identity");

object? Edit(string name,params object?[] values)=>methods.GetMethod(name,flags)!.Invoke(manager,values);
EawZoneAssignmentPlan Plan()=>(EawZoneAssignmentPlan)Solve().Data[0]!;
var inherited=Plan();
Edit("EditZoneFunctionalProperty","Z01","InternalGainsH",4.5d);
var individual=Plan();
Check(Resolved(individual.IndoorConditionsByZoneId["Z01"]).InternalGainsHeatingWattsPerSquareMetre==4.5&&
      Resolved(individual.IndoorConditionsByZoneId["Z01"]).MonthlyUsageDays.ToArray().SequenceEqual(days)&&
      individual.ValueFingerprint!=inherited.ValueFingerprint,
      "Individual gain override retains independently inherited calendar and invalidates fingerprint");
Edit("EditZoneUsageCalendar",(object)new[]{"Z01"},Enumerable.Repeat(16d,12).ToArray());
var changedCalendar=Plan();
Check(Resolved(changedCalendar.IndoorConditionsByZoneId["Z01"]).MonthlyUsageDays.ToArray().All(d=>d==16),
    "Individual calendar takes precedence over Functional Set calendar");
Edit("AddSet","Second use");
Edit("SetProfile","HOTEL");
Edit("AssignZoneToSet","Z01","Second use");
var reassigned=Plan();
var useAfterMove=Resolved(reassigned.IndoorConditionsByZoneId["Z01"]);
Check(useAfterMove.Id.Value=="HOTEL"&&useAfterMove.InternalGainsHeatingWattsPerSquareMetre==4.5&&
      useAfterMove.MonthlyUsageDays.ToArray().All(d=>d==16),
    "Independent overrides survive a change of Functional Set and normative profile");
var individualArchive=new GH_Chunk();
Edit("WriteUsageProfiles",individualArchive);
var restoredIndividual=new ZoneManagerComponent();
methods.GetMethod("ReadUsageProfiles",flags)!.Invoke(restoredIndividual,[individualArchive]);
var individualInput=new GH_TestDataAccess().WithInput(0,model);
restoredIndividual.TestSolve(individualInput);
Check(((EawZoneAssignmentPlan)individualInput.Data[0]!).ValueFingerprint==reassigned.ValueFingerprint,
    "Zone profile archive restores assignment, sparse overrides and fingerprint");
Edit("EditZoneUsageCalendar",(object)new[]{"Z01"},null);
Edit("EditZoneFunctionalProperty","Z01","InternalGainsH",null);
var reset=Plan().IndoorConditionsByZoneId["Z01"];
Check(reset.ProfileOverrides is not {HasAny:true}&&Resolved(reset).MonthlyUsageDays.ToArray().SequenceEqual(reset.Profile!.MonthlyUsageDays.ToArray()),
    "Individual reset returns each value to the current inherited profile");

if (failed.Count > 0)
{
    foreach (var f in failed) Console.Error.WriteLine(f);
    Environment.Exit(1);
}
Console.WriteLine($"PHASE 7.23.11 REPAIR12 FUNCTIONAL PROFILE OVERRIDE RUNTIME TESTS PASS: {checks}/{checks}");
