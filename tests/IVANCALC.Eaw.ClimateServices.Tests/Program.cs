using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;

var repository = new At2025ClimateDataRepository();
var climateService = new At2025ClimateService(repository);
var usageService = new At2025UsageProfileService(repository);

AssertClose(SurfaceOrientation.NormalizeAzimuth(-90.0), 270.0, 1e-12, "negative azimuth normalization");
AssertClose(new SurfaceOrientation(new ElementId("N"), 0.0, 90.0).AbsoluteAzimuthFromSouthDegrees, 180.0, 1e-12, "north absolute azimuth");
AssertClose(new SurfaceOrientation(new ElementId("E"), 90.0, 90.0).AbsoluteAzimuthFromSouthDegrees, 90.0, 1e-12, "east absolute azimuth");
AssertClose(new SurfaceOrientation(new ElementId("S"), 180.0, 90.0).AbsoluteAzimuthFromSouthDegrees, 0.0, 1e-12, "south absolute azimuth");
AssertClose(new SurfaceOrientation(new ElementId("W"), 270.0, 90.0).AbsoluteAzimuthFromSouthDegrees, 90.0, 1e-12, "west absolute azimuth");

var exact = At2025SurfaceIrradiationCalculator.InterpolatedSiteFactor(
    repository.TranspositionFactors, 200.0, Month.January, 90.0, 0.0);
AssertClose(exact, 1.33, 1e-12, "exact Annex-E node");
var midAzimuth = At2025SurfaceIrradiationCalculator.InterpolatedSiteFactor(
    repository.TranspositionFactors, 200.0, Month.January, 90.0, 11.25);
AssertClose(midAzimuth, (1.33 + 1.24) / 2.0, 1e-12, "azimuth interpolation");
var midTilt = At2025SurfaceIrradiationCalculator.InterpolatedSiteFactor(
    repository.TranspositionFactors, 200.0, Month.January, 82.5, 0.0);
AssertClose(midTilt, (1.33 + 1.44) / 2.0, 1e-12, "tilt interpolation");
var bilinear = At2025SurfaceIrradiationCalculator.InterpolatedSiteFactor(
    repository.TranspositionFactors, 200.0, Month.January, 82.5, 11.25);
AssertClose(bilinear, (1.33 + 1.24 + 1.44 + 1.35) / 4.0, 1e-12, "bilinear interpolation");

var surfaces = new[]
{
    new SurfaceOrientation(new ElementId("south_vertical"), 180.0, 90.0),
    new SurfaceOrientation(new ElementId("east_37_5"), 90.0, 37.5),
    new SurfaceOrientation(new ElementId("arbitrary"), 203.25, 52.5),
    new SurfaceOrientation(new ElementId("horizontal"), 17.0, 0.0),
};
var site = climateService.Resolve(new ClimateServiceRequest(ClimateBasis.Site, 7201, 531.0, surfaces));
Assert(site.Basis == ClimateBasis.Site, "site basis");
Assert(site.Location.CadastralCommunityNumber == 7201, "site location");
Assert(site.SurfaceIrradiation.Count == 4, "site surface count");
Assert(site.MonthlyDailyTemperatureAmplitudeKelvin is not null, "site daily amplitudes");
Assert(site.NormalSummerOutdoorTemperatureCelsius.HasValue, "site T13");
AssertClose(site.GetSurface(new ElementId("horizontal")).MonthlyIrradiationKWhPerSquareMetre.January,
    site.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre.January, 1e-12, "horizontal identity");
Assert(site.GetSurface(new ElementId("south_vertical")).InterpolationTrace.NominalElevationMetres == 500,
    "elevation-band selection");

var reference = climateService.Resolve(new ClimateServiceRequest(ClimateBasis.Reference, null, null, surfaces));
Assert(reference.Basis == ClimateBasis.Reference, "reference basis");
Assert(reference.NormalSummerOutdoorTemperatureCelsius is null, "reference T13 undefined");
Assert(reference.MonthlyDailyTemperatureAmplitudeKelvin is null, "reference amplitudes undefined");
AssertClose(reference.GetSurface(new ElementId("south_vertical")).MonthlyIrradiationKWhPerSquareMetre.January,
    39.63, 1e-12, "reference exact south vertical");
AssertClose(reference.GetSurface(new ElementId("horizontal")).MonthlyIrradiationKWhPerSquareMetre.January,
    repository.ReferenceClimate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre[0], 1e-12,
    "reference horizontal identity");

AssertThrows<ArgumentException>(() => climateService.Resolve(
    new ClimateServiceRequest(ClimateBasis.Site, null, 531.0)), "missing KGNR");
AssertThrows<ArgumentOutOfRangeException>(() => climateService.Resolve(
    new ClimateServiceRequest(ClimateBasis.Site, 7201, 9999.0)), "elevation outside cadastral range");
AssertThrows<ArgumentException>(() => new ClimateServiceRequest(
    ClimateBasis.Reference,
    null,
    null,
    new[]
    {
        new SurfaceOrientation(new ElementId("duplicate"), 0.0, 90.0),
        new SurfaceOrientation(new ElementId("duplicate"), 180.0, 90.0),
    }), "duplicate surface IDs");

var catalog = usageService.List();
Assert(catalog.Count == 12, "usage catalog count");
Assert(catalog.Count(x => x.Group == UsageProfileGroup.Residential) == 3, "residential profile count");
var office = usageService.Resolve(new UsageProfileId("OFFICE"));
Assert(office.Group == UsageProfileGroup.NonResidential, "office group");
AssertClose(office.AnnualUsageDays, 269.0, 1e-12, "office annual usage days");
AssertClose(office.AnnualUsageHours, 3228.0, 1e-12, "office annual usage hours");
AssertClose(
    office.PersonInternalGainsHeatingWattsPerSquareMetre + office.EquipmentInternalGainsHeatingWattsPerSquareMetre,
    office.InternalGainsHeatingWattsPerSquareMetre,
    1e-12,
    "heating gain split closure");
var officeCoolingGain = office.InternalGainsCoolingWattsPerSquareMetre
    ?? throw new InvalidOperationException("office cooling gain density");
var officePersonCoolingGain = office.PersonInternalGainsCoolingWattsPerSquareMetre
    ?? throw new InvalidOperationException("office person cooling gain density");
var officeEquipmentCoolingGain = office.EquipmentInternalGainsCoolingWattsPerSquareMetre
    ?? throw new InvalidOperationException("office equipment cooling gain density");
AssertClose(
    officePersonCoolingGain + officeEquipmentCoolingGain,
    officeCoolingGain,
    1e-12,
    "cooling gain split closure");
foreach (var entry in catalog)
{
    var profile = usageService.Resolve(entry.Id);
    Assert(profile.MonthlyUsageDays.Count == 12, $"{entry.Id} monthly days");
    Assert(profile.MonthlyUsageHours.Count == 12, $"{entry.Id} monthly hours");
    Assert(profile.MonthlyUsageDays.ToArray().All(x => x is >= 0.0 and <= 31.0), $"{entry.Id} day range");
    AssertClose(profile.PersonGainFraction + profile.EquipmentGainFraction, 1.0, 1e-12, $"{entry.Id} fraction closure");
}

Console.WriteLine("Climate and usage-profile service tests PASS");
return 0;

static void Assert(bool condition, string name)
{
    if (!condition)
        throw new InvalidOperationException($"FAIL: {name}");
}

static void AssertClose(double actual, double expected, double tolerance, string name)
{
    if (Math.Abs(actual - expected) > tolerance)
        throw new InvalidOperationException($"FAIL: {name}: {actual:G17} != {expected:G17}");
}

static void AssertThrows<TException>(Action action, string name)
    where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }
    throw new InvalidOperationException($"FAIL: {name}: expected {typeof(TException).Name}");
}
