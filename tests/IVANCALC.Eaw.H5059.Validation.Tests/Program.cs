using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5059_1;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Serialization;

var failures = new List<string>();
var project = EawJson.DeserializeProject(File.ReadAllText(Find("validation/B8110_6_2_2025/execution/projects/B8110_6_2_NWG_V1/heating-1.json")));
var zone = project.UseZones.Single();
var profiles = new At2025UsageProfileService(new At2025ClimateDataRepository());
var calculator = new H5059LightingCalculator();

Run("Table 2 luminaire defaults", () =>
{
    Nearly(H5059LightingCatalog.LuminaireEfficiency(H5059LuminaireType.ClosedOpalBatten), .40);
    Nearly(H5059LightingCatalog.LuminaireEfficiency(H5059LuminaireType.Indirect), .50);
    Nearly(H5059LightingCatalog.LuminaireEfficiency(H5059LuminaireType.RasterPrismatic), .60);
    Nearly(H5059LightingCatalog.LuminaireEfficiency(H5059LuminaireType.MirrorLouvreOrDirectFloor), .70);
    Nearly(H5059LightingCatalog.LuminaireEfficiency(H5059LuminaireType.DirectIndirectPendant), .80);
});
Run("Table 3 lamp defaults", () =>
{
    Nearly(H5059LightingCatalog.LampLuminousEfficacy(H5059LampType.StandardIncandescent), 15);
    Nearly(H5059LightingCatalog.LampLuminousEfficacy(H5059LampType.CompactFluorescentEvg), 60);
    Nearly(H5059LightingCatalog.LampLuminousEfficacy(H5059LampType.FluorescentT16Evg), 85);
    Nearly(H5059LightingCatalog.LampLuminousEfficacy(H5059LampType.LedUnspecified), 90);
    Nearly(H5059LightingCatalog.LampLuminousEfficacy(H5059LampType.SodiumHighPressureKvg), 110);
});
Run("Tables 4 to 6 defaults", () =>
{
    Nearly(H5059LightingCatalog.OccupancyFactor(new UsageProfileId("OFFICE"), H5059OccupancyControl.AutoOnDimmed), .95);
    Nearly(H5059LightingCatalog.OccupancyFactor(new UsageProfileId("RETAIL"), H5059OccupancyControl.ManualOnAutoOff), .80);
    Nearly(H5059LightingCatalog.OccupancyFactor(new UsageProfileId("HOSPITAL"), H5059OccupancyControl.ManualOnAutoOff), 1.0);
    Nearly(H5059LightingCatalog.ConstantLightFactor(H5059ConstantLightSystem.LedL80DimmableEnclosedSurfaceClean), .85);
    Nearly(H5059LightingCatalog.DaylightPartialUseFactor, .67);
    Nearly(H5059LightingCatalog.EmergencyLightingStandbyEnergyDensity, 1.0);
    Nearly(H5059LightingCatalog.AutomaticControlStandbyEnergyDensity, 1.5);
});
Run("Table 7 office benchmark", () => Nearly(H5059LightingCatalog.BenchmarkBelEb(new UsageProfileId("OFFICE")), 25.76));

Run("H 5059-2 Variant 1", () => ValidateVariant(new[]
{
    D(.90, H5059LuminaireType.ClosedOpalBatten, H5059LampType.CompactFluorescentEvg, H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable, false),
    D(.10, H5059LuminaireType.DirectIndirectPendant, H5059LampType.StandardIncandescent, H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable, false),
}, 32.109791666666666, 97416.9, new[] {8329.3,7242.9,8329.3,7967.2,8329.3,7967.2,8329.3,8329.3,7967.2,8329.3,7967.2,8329.3}));

Run("H 5059-2 Variant 2", () => ValidateVariant(new[]
{
    D(1.0, H5059LuminaireType.RasterPrismatic, H5059LampType.LedUnspecified, H5059OccupancyControl.AutoOnDimmed, H5059ConstantLightSystem.LedL80DimmableEnclosedSurfaceClean, true),
}, 12.486831018518517, 37883.4, new[] {3239.1,2816.6,3239.1,3098.3,3239.1,3098.3,3239.1,3239.1,3098.3,3239.1,3098.3,3239.1}));

Run("H 5059-2 Variant 3", () => ValidateVariant(new[]
{
    D(.80, H5059LuminaireType.RasterPrismatic, H5059LampType.LedUnspecified, H5059OccupancyControl.AutoOnDimmed, H5059ConstantLightSystem.LedL80DimmableEnclosedSurfaceClean, true),
    D(.10, H5059LuminaireType.ClosedOpalBatten, H5059LampType.FluorescentT16Evg, H5059OccupancyControl.ManualOnOffMotionAutoOff, H5059ConstantLightSystem.FluorescentOpenSuspendedHfDimmableVeryClean, true),
    D(.10, H5059LuminaireType.DirectIndirectPendant, H5059LampType.StandardIncandescent, H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable, true),
}, 17.734327805010892, 53803.6, new[] {4600.3,4000.3,4600.3,4400.3,4600.3,4400.3,4600.3,4600.3,4400.3,4600.3,4400.3,4600.3}));

Run("Benchmark route", () =>
{
    var r = calculator.Calculate(project, new[] { new H5059LightingDefinition(zone.Id, H5059LightingMethod.Benchmark, 1.0, H5059LuminaireType.RasterPrismatic, H5059LampType.LedUnspecified, H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable, false, null, null, "test") }, profiles);
    Assert(r.IsCalculated, "Benchmark failed."); Nearly(r.Zones.Single().BelEbKilowattHoursPerSquareMetreYear, 25.76);
});
Run("Unverified declared BelEB is rejected", () =>
{
    var d = D(1.0, H5059LuminaireType.RasterPrismatic, H5059LampType.LedUnspecified,
        H5059OccupancyControl.ManualOnOff,H5059ConstantLightSystem.NonDimmable,false) with
        { Method=H5059LightingMethod.Declared,DeclaredBelEbKilowattHoursPerSquareMetreYear=19.25 };
    var r=calculator.Calculate(project,new[]{d},profiles);
    Assert(!r.IsCalculated && r.Diagnostics.Any(x=>x.Code=="EAW-H5059-PRIORITY-001"),"Declared cannot be a normative result");
});
Run("Qualified EN15193 method 1 is posted as one BGF-based BelEB", () =>
{
    var bgf=zone.ConditionedGrossFloorAreaSquareMetres;
    var m=new MonthlyValues<EnergyKWh>(Enumerable.Repeat(100.0,12));
    var evidence=new H5059DetailedEn15193Evidence(1200,80,15,bgf,8760,
        "EN15193-METHOD1-HOURLY-PREPARED-FACTORS","MODEL:EN_YEAR","NORM:EN_ANNEX_A",
        "MODEL:QUALIFIED_DAYLIGHT","MODEL:QUALIFIED_CONTROL","NORM:EN_STANDBY","MODEL:UTC_YEAR",m,true,true);
    var d=D(1.0,H5059LuminaireType.RasterPrismatic,H5059LampType.LedUnspecified,
        H5059OccupancyControl.ManualOnOff,H5059ConstantLightSystem.NonDimmable,false) with
        { Method=H5059LightingMethod.DetailedEn15193Method1,SourceId="MODEL:EN_YEAR",DetailedEvidence=evidence };
    var r=calculator.Calculate(project,new[]{d},profiles);
    Assert(r.IsCalculated,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
    var z=r.Zones.Single();
    Nearly(z.BelEbKilowattHoursPerSquareMetreYear,1200/bgf,1e-10);
    Nearly(z.AnnualLightingEnergyKilowattHours,1200,1e-9);
    Nearly(z.MonthlyLightingEnergyKilowattHours.January,100,1e-10);
    Nearly(z.MonthlyLightingEnergyKilowattHours.February,100,1e-10);
    Assert(Math.Abs(z.BelEbKilowattHoursPerSquareMetreYear-15)>0.01,"Must not copy EN LENI into Austrian BelEB");
    Assert(!calculator.Calculate(project,new[]{d with{DetailedEvidence=evidence with{EnLeniKilowattHoursPerSquareMetreYear=14}}},profiles).IsCalculated,"LENI arithmetic mismatch must HOLD");
    Assert(!calculator.Calculate(project,new[]{d with{DetailedEvidence=evidence with{AustrianGrossFloorAreaSquareMetres=bgf*1.1}}},profiles).IsCalculated,"BGF mismatch must HOLD");
    Assert(!calculator.Calculate(project,new[]{d with{DetailedEvidence=evidence with{DaylightSourceId="RESEARCH:SIA_TAUV"}}},profiles).IsCalculated,"Research daylight cannot be normative");
    Assert(!calculator.Calculate(project,new[]{d with{DetailedEvidence=evidence with{CompleteCalendarHours=8784}}},profiles).IsCalculated,"Unqualified leap LENI must HOLD");
    var diagnostics=new List<Diagnostic>();
    var single=H5050EnergyFlowFactory.Build(project,null,r,null,Enumerable.Repeat(1.0,12).ToArray(),diagnostics);
    Assert(single.Flows.Count(x=>x.Use==H5050EnergyUse.Lighting)==1,"One and only one H5050 lighting flow");
    var conflict=new H5050ExternalSystemEnergy(CarrierResolvedFlows:new []{
        new H5050MonthlyEnergyFlow(H5050EnergyUse.Lighting,H5050EnergyCarrier.Electricity,
            m,"MODEL:COMPETING_LIGHTING")});
    try{H5050EnergyFlowFactory.Build(project,null,r,conflict,Enumerable.Repeat(1.0,12).ToArray(),new List<Diagnostic>());
        throw new Exception("Double posting was not rejected");}
    catch(InvalidOperationException ex) when(ex.Message.Contains("EAW-H5050-LIGHT-OWNER-001")){}
});
Run("Declared specific connected power route", () =>
{
    var d = new H5059LightingDefinition(zone.Id, H5059LightingMethod.FastTrack, 1.0, H5059LuminaireType.RasterPrismatic, H5059LampType.LedUnspecified, H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable, false, 7.5, null, "test");
    var r = calculator.Calculate(project, new[] { d }, profiles);
    Assert(r.IsCalculated, "Declared connected-power route failed.");
    Nearly(r.Zones.Single().Segments.Single().SpecificConnectedLightingPowerWattsPerSquareMetre!.Value, 7.5);
});

Run("Benchmark cannot be mixed with partial FastTrack shares", () =>
{
    var defs = new[]
    {
        new H5059LightingDefinition(zone.Id, H5059LightingMethod.Benchmark, 0.5, H5059LuminaireType.RasterPrismatic, H5059LampType.LedUnspecified, H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable, false, null, null, "test"),
        D(0.5, H5059LuminaireType.RasterPrismatic, H5059LampType.LedUnspecified, H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable, false),
    };
    var r = calculator.Calculate(project, defs, profiles);
    Assert(!r.IsCalculated && r.Diagnostics.Any(x => x.Code == "EAW-H5059-CALC-006"), "Mixed benchmark/fast-track route was not rejected.");
});

Run("Area shares must sum to one", () =>
{
    var r = calculator.Calculate(project, new[] { D(.9, H5059LuminaireType.RasterPrismatic, H5059LampType.LedUnspecified, H5059OccupancyControl.ManualOnOff, H5059ConstantLightSystem.NonDimmable, false) }, profiles);
    Assert(!r.IsCalculated && r.Diagnostics.Any(x => x.Code == "EAW-H5059-CALC-002"), "Invalid area share sum was not rejected.");
});

if (failures.Count > 0)
{
    Console.Error.WriteLine($"H 5059 VALIDATION TESTS FAILED: {failures.Count}");
    foreach (var f in failures) Console.Error.WriteLine(f);
    return 1;
}
Console.WriteLine("H 5059 VALIDATION TESTS PASS: priority gates and all three H 5059-2 variants");
return 0;

H5059LightingDefinition D(double share, H5059LuminaireType lum, H5059LampType lamp, H5059OccupancyControl control, H5059ConstantLightSystem constant, bool emergency) =>
    new(zone.Id, H5059LightingMethod.FastTrack, share, lum, lamp, control, constant, emergency, null, null, "H5059-2 fixture");

void ValidateVariant(IReadOnlyList<H5059LightingDefinition> defs, double expectedBelEb, double officialAnnualKWh, double[] officialMonths)
{
    var r = calculator.Calculate(project, defs, profiles);
    Assert(r.IsCalculated, string.Join(" | ", r.Diagnostics.Select(x => x.Code + ":" + x.Message)));
    var z = r.Zones.Single();
    Nearly(z.BelEbKilowattHoursPerSquareMetreYear, expectedBelEb, 1e-10);
    DisplayNearly(z.AnnualLightingEnergyKilowattHours, officialAnnualKWh);
    var actual = z.MonthlyLightingEnergyKilowattHours.ToArray();
    for (var i = 0; i < 12; i++) DisplayNearly(actual[i], officialMonths[i]);
}

void Run(string name, Action action)
{
    try { action(); Console.WriteLine("PASS " + name); }
    catch (Exception ex) { failures.Add("FAIL " + name + ": " + ex.Message); }
}
void Nearly(double actual, double expected, double tolerance = 1e-9)
{
    if (Math.Abs(actual - expected) > tolerance) throw new Exception($"expected {expected:R}, got {actual:R}");
}
void DisplayNearly(double actual, double publishedRounded)
{
    if (Math.Abs(actual - publishedRounded) > 0.051) throw new Exception($"published {publishedRounded:0.0}, got {actual:R}");
}
void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
string Find(string relative)
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null)
    {
        var p = Path.Combine(d.FullName, relative.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(p)) return p;
        d = d.Parent;
    }
    throw new FileNotFoundException(relative);
}
