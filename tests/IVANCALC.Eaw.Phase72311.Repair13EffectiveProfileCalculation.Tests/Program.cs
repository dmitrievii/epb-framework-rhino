using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Validation;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Serialization;

var failed = new List<string>();
var checks = 0;
void Check(bool ok, string name, string detail = "")
{
    checks++;
    if (ok) Console.WriteLine($"PASS {name}");
    else failed.Add($"FAIL {name}: {detail}");
}
void Nearly(double actual, double expected, double tol=1e-9) => Check(double.IsFinite(actual) && Math.Abs(actual-expected)<=tol, $"{actual:G17} ~= {expected:G17}", $"delta={actual-expected:G17}");

var service = new At2025UsageProfileService(new At2025ClimateDataRepository());
var hotel = service.Resolve(new UsageProfileId("HOTEL"));
var project = EawJson.DeserializeProject(File.ReadAllText(FindRepositoryFile("examples/minimal-project.contract-example.json")));
var baseZone = project.UseZones.Single() with
{
    UsageProfileId = new UsageProfileId("HOTEL"),
    IsCooled = true,
    ConditionedNetFloorAreaSquareMetres = 64.0,
};
project = project with
{
    RegulatoryContext = project.RegulatoryContext with { BuildingCategory = BuildingCategory.NonResidentialBuilding },
    Building = project.Building with
    {
        ReferenceFloorAreaBasis = ReferenceFloorAreaBasis.ConditionedNetFloorArea,
        ConditionedNetFloorAreaSquareMetres = 64.0,
    },
    UseZones = new[] { baseZone },
};

var overrides = new UsageProfileOverrides(
    HeatingSetpointCelsius: 19.0,
    CoolingSetpointCelsius: 25.0,
    HygienicAirChangePerHour: 0.38,
    RltAirChangePerHour: 0.55,
    NightAirChangePerHour: 0.75,
    InternalGainsHeatingWattsPerSquareMetre: 3.2,
    InternalGainsCoolingWattsPerSquareMetre: 3.6,
    DailyDhwHeatDemandWhPerSquareMetre: 18.0);
var overriddenZone = baseZone with { ProfileOverrides = overrides };
var overriddenProject = project with { UseZones = new[] { overriddenZone } };

var secondZone=baseZone with { Id=new ZoneId("SECOND") };
var fixedCalendarProject=project with { UseZones=new[] { baseZone,secondZone } };
var roster=new[] { baseZone.Id.Value,secondZone.Id.Value };
var calendar=H5057SynchronizedNormativeCav.BuildDeclaredSynchronizedCalendar(
    fixedCalendarProject,service,roster,"Declared synchronized operation",0);
Check(calendar is not null,"Source-only H5057 calendar admits the declared schedule");
var withEngineeringOverride=fixedCalendarProject with { UseZones=new[] { overriddenZone,secondZone } };
var blocked=false;
try
{
    H5057SynchronizedNormativeCav.BuildDeclaredSynchronizedCalendar(
        withEngineeringOverride,service,roster,"Declared synchronized operation",0);
}
catch(InvalidOperationException ex) when(ex.Message.Contains("profile override requires separate calendar authority"))
{
    blocked=true;
}
Check(blocked,"Engineering overrides cannot enter the fixed-authority H5057 calendar");

var transient = overriddenZone.ResolveUsageProfile(service);
Check(transient.Id.Value == "HOTEL", "zone resolver preserves source HOTEL identity");
Check(Math.Abs(transient.HygienicAirChangePerHour - 0.38) < 1e-9, "nHyg override retained");
Check(Math.Abs(transient.RltAirChangePerHour!.Value - 0.55) < 1e-9, "nRLT override retained");
Check(Math.Abs(transient.NightAirChangePerHour!.Value - 0.75) < 1e-9, "nNight override retained");
Check(Math.Abs(transient.HeatingSetpointCelsius - 19.0) < 1e-9, "thetaH override retained");
Check(Math.Abs(transient.CoolingSetpointCelsius!.Value - 25.0) < 1e-9, "thetaC override retained");
Check(Math.Abs(transient.DailyDhwHeatDemandWhPerSquareMetre - 18.0) < 1e-9, "DHW override retained");

InternalHeatGainCalculation Calc(EawProject p)
{
    var prepared = EawProjectPreparationService.Prepare(p, EawProjectValidationOptions.Strict);
    var lighting = new[] { new ZoneAnnualLightingEnergyInput(p.UseZones.Single().Id, 0.0, 1.0, "repair13") };
    return new B8110InternalHeatGainCalculator(service).Calculate(prepared, lighting);
}

var baselineCalc = Calc(project);
var overrideCalc = Calc(overriddenProject);
Check(baselineCalc.Result is not null, "baseline B8110 internal gains calculate");
Check(overrideCalc.Result is not null, "override B8110 internal gains calculate");
if (baselineCalc.Result is not null && overrideCalc.Result is not null)
{
    var baselineH = baselineCalc.Result.Zones.Single().OccupancyEquipmentAndBaseGainsHeating.January;
    var overrideH = overrideCalc.Result.Zones.Single().OccupancyEquipmentAndBaseGainsHeating.January;
    var baselineC = baselineCalc.Result.Zones.Single().OccupancyEquipmentAndBaseGainsCooling.January;
    var overrideC = overrideCalc.Result.Zones.Single().OccupancyEquipmentAndBaseGainsCooling.January;
    Check(Math.Abs(overrideH-baselineH) > 1e-6, "qiH override changes numerical B8110 heating gains", $"base={baselineH}, override={overrideH}");
    Check(Math.Abs(overrideC-baselineC) > 1e-6, "qiC override changes numerical B8110 cooling gains", $"base={baselineC}, override={overrideC}");
    var hours = overrideCalc.Result.MonthDurationHours.January;
    Nearly(overrideH, 3.2 * 64.0 * hours / 1000.0);
    Nearly(overrideC, 3.6 * 64.0 * hours / 1000.0);
}

var fallback = (baseZone with { ProfileOverrides = null }).ResolveUsageProfile(service);
Check(Math.Abs(fallback.HygienicAirChangePerHour - hotel.HygienicAirChangePerHour) < 1e-9, "no override falls back to source HOTEL");

if (failed.Count > 0)
{
    foreach (var f in failed) Console.Error.WriteLine(f);
    Environment.Exit(1);
}
Console.WriteLine($"PHASE 7.23.11 REPAIR13 PROFILE OVERRIDE NUMERICAL TESTS PASS: {checks}/{checks}");

string FindRepositoryFile(string relativePath)
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        var candidate = Path.Combine(directory.FullName, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(candidate)) return candidate;
        directory = directory.Parent;
    }
    throw new FileNotFoundException(relativePath);
}
