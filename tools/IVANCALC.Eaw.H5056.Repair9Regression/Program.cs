using IVANCALC.Eaw.Normative.At2025.H5056_1;

var count = 0;
void Check(bool ok, string message)
{
    count++;
    if (!ok) throw new InvalidOperationException($"H5056 Repair9 #{count} failed: {message}");
}
void MustThrow(Action action, string code)
{
    try { action(); }
    catch (InvalidOperationException ex) when (ex.Message.Contains(code, StringComparison.Ordinal))
    {
        Check(true, "caught expected " + code);
        return;
    }
    Check(false, "must throw " + code);
}
// Section 9.3: one compressor at two service temperatures; independent
// runtime denominators are NOT allowed to double-count the monthly hours.
var p = H5056HeatPumpRuntimePolicy.SourceExactNonModulating;
var joint = H5056HeatPumpRuntimeCalculator.ResolveJoint(
    heatingKilowattHours: 4, heatingPowerKilowatts: 2, heatingHours: 4,
    dhwKilowattHours: 3, dhwPowerKilowatts: 3, intervalHours: 6, policy: p);
Check(Math.Abs(joint.Heating!.RuntimeHours - 2) < 1e-9, "heating runtime");
Check(Math.Abs(joint.Dhw!.RuntimeHours - 1) < 1e-9, "DHW runtime");
Check(Math.Abs(joint.TotalRuntimeHours - 3) < 1e-9, "one shared compressor, sum runtime");
Check(Math.Abs(joint.CommonLoadFactor - 0.5) < 1e-9, "shared interval denominator");
var zero = H5056HeatPumpRuntimeCalculator.ResolveJoint(0, 2, 0, 0, 3, 6, p);
Check(zero.TotalRuntimeHours == 0 && zero.CommonLoadFactor == 0, "zero services");
MustThrow(() => H5056HeatPumpRuntimeCalculator.ResolveJoint(8, 2, 5, 12, 3, 6, p),
    H5056HeatPumpRuntimeCalculator.SharedCapacityError);
MustThrow(() => H5056HeatPumpRuntimeCalculator.ResolveJoint(-1, 2, 5, 1, 3, 6, p),
    H5056HeatPumpRuntimeCalculator.SharedCapacityError);
// H5056 Table41 period is selected by actual YEAR, not the H5056-2 fixture or OIB 0.36.
Check(H5056HeatPumpTable41.PeriodFromConstructionYear(2025) == H5056HeatPumpConstructionPeriod.From2025, "2025 period");
Check(H5056HeatPumpTable41.PeriodFromConstructionYear(2010) == H5056HeatPumpConstructionPeriod.From2005To2016, "2010 period");
Check(Math.Abs(H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(
    H5056HeatPumpSourceSinkFamily.OutdoorAirToWater,H5056HeatPumpConstructionPeriod.From2025) - .42) < 1e-9,
    "actual new air/water f0");
Check(Math.Abs(H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(
    H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater,H5056HeatPumpConstructionPeriod.From2025) - .46) < 1e-9,
    "actual new groundwater f0");
// Same DHW pipe/storage overrides passed unchanged to pre-balance and final balance.
var preset = H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
var baseline = H5056DhwLossCatalog.Resolve(preset);
var custom = baseline with
{
    DistributionLengthMetres = 22.0,
    RiserLengthMetres = 9.0,
    BranchLengthMetres = 6.0,
    StorageVolumeLitres = 320.0,
    HasCirculation = true,
    CirculationDistributionLengthMetres = 22.0,
    CirculationRiserLengthMetres = 9.0,
};
var topology = new H5056DhwPhysicalTopology(custom,
    H5056DhwGeneratorConnection.SharedHeatingGenerator, "generator-project-id", "test physical equipment").Validate();
Check(topology.LossInput.HasCirculation, "explicit DHW circulation retained");
Check(topology.LossInput.StorageVolumeLitres == 320, "physical DHW volume retained");
var climate = Enumerable.Repeat(5d, 12).ToArray();
var operatingDays = Enumerable.Repeat(26d, 12).ToArray();
var original = H5056DhwLossCalculator.Calculate(preset, baseline, 200, 160,
    operatingDays, 12, climate, 20);
var modified = H5056DhwLossCalculator.Calculate(preset, custom, 200, 160,
    operatingDays, 12, climate, 20);
Check(Math.Abs(modified.DistributionLengthPerSystemMetres - 22) < 1e-9,
    "calculation consumes actual distribution length");
Check(Math.Abs(modified.RiserLengthPerSystemMetres - 9) < 1e-9,
    "calculation consumes actual riser length");
Check(Math.Abs(modified.StorageVolumePerSystemLitres - 320) < 1e-9,
    "calculation consumes actual DHW volume");
Check(modified.DistributionLosses.AnnualSum != original.DistributionLosses.AnnualSum,
    "circulation and lengths affect DHW distribution losses");
Check(modified.StorageLosses.AnnualSum != original.StorageLosses.AnnualSum,
    "storage volume affects DHW storage losses");
MustThrow(() => new H5056DhwPhysicalTopology(custom with { HasCirculation = false },
    H5056DhwGeneratorConnection.SharedHeatingGenerator, "id", "test").Validate(),
    "EAW-H5056-DHW-CIRC-001");
MustThrow(() => new H5056DhwPhysicalTopology(custom with { StorageVolumeLitres = -1 },
    H5056DhwGeneratorConnection.SharedHeatingGenerator, "id", "test").Validate(),
    "EAW-H5056-DHW-DIM-001");
Console.WriteLine($"H5056 Repair9 DHW topology and joint HP interval PASS ({count} assertions)");
