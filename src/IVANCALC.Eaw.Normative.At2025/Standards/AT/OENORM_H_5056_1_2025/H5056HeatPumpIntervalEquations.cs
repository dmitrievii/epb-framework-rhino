namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>H5056-1:2025-10 Tables 43–45 and Eqs. 128, 135–136. Standalone equation
/// execution does not admit a complete equipment topology. Invalid physical domains fail visibly.</summary>
public static class H5056HeatPumpIntervalEquations
{
    public static double Table43CapacityKilowatts(H5056HeatPumpSourceSinkFamily family,
        double nominalPowerKilowatts, double sinkCelsius, double sourceCelsius)
    {
        Positive(nominalPowerKilowatts, nameof(nominalPowerKilowatts));
        Temperature(sinkCelsius, nameof(sinkCelsius));
        Temperature(sourceCelsius, nameof(sourceCelsius));
        var factor = family switch
        {
            H5056HeatPumpSourceSinkFamily.OutdoorAirToWater => 1 - 0.00318 * (sinkCelsius - 35) + 0.0233 * (sourceCelsius - 7),
            H5056HeatPumpSourceSinkFamily.GroundBrineToWater => 1 - 0.00543 * (sinkCelsius - 35) + 0.0275 * sourceCelsius,
            H5056HeatPumpSourceSinkFamily.GroundwaterOrSurfaceWaterToWater or H5056HeatPumpSourceSinkFamily.WastewaterWaterOrBrineToWater => 1 - 0.00543 * (sinkCelsius - 35),
            H5056HeatPumpSourceSinkFamily.GroundDirectExchangeToWater => 1 - 0.00543 * (sinkCelsius - 35) + 0.0275 * (sourceCelsius - 4),
            _ => throw new InvalidOperationException("EAW-H5056-HP-T43: no admitted capacity row for this source/sink family.")
        };
        var capacity = factor * nominalPowerKilowatts;
        if (!double.IsFinite(capacity) || capacity <= 0)
            throw new InvalidOperationException("EAW-H5056-HP-T43: calculated thermal capacity is not positive; no artificial capacity floor is permitted.");
        return capacity;
    }

    /// <summary>Table 44; large-area emission is explicit, never inferred from flow temperature.</summary>
    public static double Table44PartLoadFactor(bool largeAreaEmission, double loadFactor,
        double storageVolumeLitres, double nominalPowerKilowatts)
    {
        if (!double.IsFinite(loadFactor) || loadFactor < 0 || loadFactor > 1)
            throw new ArgumentOutOfRangeException(nameof(loadFactor));
        if (!double.IsFinite(storageVolumeLitres) || storageVolumeLitres < 0)
            throw new ArgumentOutOfRangeException(nameof(storageVolumeLitres));
        Positive(nominalPowerKilowatts, nameof(nominalPowerKilowatts));
        if (largeAreaEmission) return loadFactor < 0.5 ? 0.974 : 0.974 + 0.05 * (loadFactor - 0.5);
        var specific = storageVolumeLitres / nominalPowerKilowatts;
        if (specific == 0) return loadFactor < 0.5 ? 0.588 : 0.588 + 0.822 * (loadFactor - 0.5);
        if (specific < 30) return loadFactor < 0.5 ? 0.588 + 0.01 * specific
            : 0.177 + 0.02 * specific - 0.02 * loadFactor * (specific - 41.1);
        return loadFactor < 0.5 ? 0.888 : 0.888 + 0.222 * (loadFactor - 0.5);
    }

    public enum SourceTemperatureKind { OutdoorAir, BoreholeBrine, Groundwater, Greywater, MixedWastewater, ExtractAirNoRecovery, ExtractAirWithRecovery }

    /// <summary>Unambiguous Table 45 rows. Flat collector/DX clipping wording and compact DHW topology remain source-open.</summary>
    public static double Table45SourceTemperatureCelsius(SourceTemperatureKind kind,
        double intervalMidpointCelsius, double? recoveryEfficiency = null)
    {
        Temperature(intervalMidpointCelsius, nameof(intervalMidpointCelsius));
        if (kind != SourceTemperatureKind.ExtractAirWithRecovery && recoveryEfficiency.HasValue)
            throw new ArgumentException("Recovery efficiency applies only to the extract-air-with-recovery row.", nameof(recoveryEfficiency));
        return kind switch
        {
            SourceTemperatureKind.OutdoorAir => intervalMidpointCelsius,
            SourceTemperatureKind.BoreholeBrine => 2,
            SourceTemperatureKind.Groundwater => 10,
            SourceTemperatureKind.Greywater => 30,
            SourceTemperatureKind.MixedWastewater => 10,
            SourceTemperatureKind.ExtractAirNoRecovery => 20,
            SourceTemperatureKind.ExtractAirWithRecovery when recoveryEfficiency is >= 0 and <= 1 => 20 - recoveryEfficiency.Value * (20 - intervalMidpointCelsius),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), "A supported source row and explicit valid recovery efficiency are required.")
        };
    }

    /// <summary>Raw equation COP; sub-unity COP is not converted into artificial environmental energy.
    /// The heat-pump ledger supports only nonnegative environmental yield, so infeasible states fail closed.</summary>
    public static H5056HeatPumpIntervalEnergy CalculateEnergy(double deliveredHeatKilowattHours,
        double thermodynamicQualityFactor, double sinkCelsius, double sourceCelsius,
        double partLoadFactor, double modulationFactor)
    {
        if (!double.IsFinite(deliveredHeatKilowattHours) || deliveredHeatKilowattHours < 0)
            throw new ArgumentOutOfRangeException(nameof(deliveredHeatKilowattHours));
        Temperature(sinkCelsius, nameof(sinkCelsius));
        Temperature(sourceCelsius, nameof(sourceCelsius));
        Positive(partLoadFactor, nameof(partLoadFactor));
        Positive(modulationFactor, nameof(modulationFactor));
        var full = H5056NormativeEquationKernel.HeatPumpCoefficientOfPerformance(thermodynamicQualityFactor, sinkCelsius, sourceCelsius);
        var cop = full * partLoadFactor * modulationFactor;
        if (!double.IsFinite(cop) || cop < 1)
            throw new InvalidOperationException("EAW-H5056-HP-COP: Eq.128 COP below unity or nonfinite; no artificial COP floor or environmental heat posting.");
        var drive = deliveredHeatKilowattHours / cop;
        return new(full, cop, deliveredHeatKilowattHours, drive, deliveredHeatKilowattHours - drive);
    }

    internal static void ValidateHeatingClasses(IReadOnlyDictionary<int, double> counts, double indoor, double bivalence)
    {
        ArgumentNullException.ThrowIfNull(counts);
        Temperature(indoor, nameof(indoor));
        Temperature(bivalence, nameof(bivalence));
        if (bivalence >= indoor) throw new ArgumentOutOfRangeException(nameof(bivalence), "Bivalence must lie below the heating setpoint.");
        foreach (var (temperature, days) in counts)
        {
            Temperature(temperature, nameof(counts));
            if (!double.IsFinite(days) || days < 0) throw new ArgumentOutOfRangeException(nameof(counts), "Heating days must be finite and nonnegative.");
        }
    }

    private static void Positive(double x, string name) { if (!double.IsFinite(x) || x <= 0) throw new ArgumentOutOfRangeException(name); }
    private static void Temperature(double x, string name) { if (!double.IsFinite(x) || x <= -273.15) throw new ArgumentOutOfRangeException(name); }
}

public sealed record H5056HeatPumpIntervalEnergy(double FullLoadCop, double PartLoadCop,
    double DeliveredHeatKilowattHours, double DriveEnergyKilowattHours, double EnvironmentalHeatKilowattHours);
