using IVANCALC.Eaw.Normative.At2025.H5056_1;

var count = 0;
void Check(bool condition, string description)
{
    count++;
    if (!condition) throw new InvalidOperationException($"Repair8 FAIL #{count}: {description}");
}
void CheckFactor(H5056HeatPumpSourceSinkFamily family, H5056HeatPumpConstructionPeriod period, double f)
    => Check(Math.Abs(H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family, period) - f) < 1e-10,
        $"H5056-1 Table 41 {family}/{period}: f0={f}");

// Explicit source-dependent ACTUAL factors: OIB reference f0=0.36 is not a universal actual input.
CheckFactor(H5056HeatPumpSourceSinkFamily.OutdoorAirToWater, H5056HeatPumpConstructionPeriod.From2025, .42);
CheckFactor(H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater, H5056HeatPumpConstructionPeriod.From2025, .46);
CheckFactor(H5056HeatPumpSourceSinkFamily.GroundBrineToWater, H5056HeatPumpConstructionPeriod.From2025, .51);
CheckFactor(H5056HeatPumpSourceSinkFamily.WastewaterWaterOrBrineToWater, H5056HeatPumpConstructionPeriod.From2025, .51);
CheckFactor(H5056HeatPumpSourceSinkFamily.GroundDirectExchangeToWater, H5056HeatPumpConstructionPeriod.From2025, .47);
CheckFactor(H5056HeatPumpSourceSinkFamily.IndoorOrExhaustAirToDhw, H5056HeatPumpConstructionPeriod.From2025, .33);
foreach (var family in Enum.GetValues<H5056HeatPumpSourceSinkFamily>())
{
    foreach (var period in Enum.GetValues<H5056HeatPumpConstructionPeriod>())
    {
        var factor = H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family, period);
        Check(factor > 0.0 && factor < 1.0, $"physical Table41 factor {family}/{period}");
    }
}
var registry = H5056HeatPumpTechnologyRegistry.All;
Check(registry.Count == Enum.GetValues<H5056HeatPumpSourceSinkFamily>().Length,
    "each registered heat-pump family has one technology contract");
foreach (var item in registry)
{
    Check(item.Table41Available, $"Table41 row available {item.Family}");
    Check(item.State != H5056HeatPumpTechnologyState.ImplementedSourceRoute ||
            (item.Table43CapacityImplemented && item.Table45SourceTemperatureImplemented),
        $"do not advertise incomplete production route {item.Family}");
}
// Additional negative, performance and UI persistence tests are defined in the release gate;
// do not reinterpret this small focused test as all H5056-2 examples passing.
Console.WriteLine($"H5056 Repair8 focused Table41/technology contract PASS: {count} assertions");
