using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public enum H5056HeatingStorageAgeClass
{
    Before1978,
    From1978To1994,
    From1994,
}

public enum H5056HeatingStorageSizingRoute
{
    ExplicitVolume,
    ManuallyFedSolidFuelHeating,
    OtherHeatingSystem,
}

public enum H5056HeatingStorageTemperatureRoute
{
    Explicit,
    ManuallyFedHeatingBoiler,
    HeatPumpWithoutDhw,
    HeatingBoiler,
    SolarWithoutDhw,
    CombinedDhwHeatingHigherTemperatureUnresolved,
    SeparateHeatingBufferOnCombinedHeatPumpUnresolved,
}

/// <summary>Physical authoring overrides. Null fields mean: retain the source-registered preset row.</summary>
public sealed record H5056HeatingStorageAuthoringDefinition(
    double? ExplicitVolumeLitres = null,
    H5056PipeLocation? Location = null,
    bool? ConnectionsInsulated = null,
    H5056HeatingStorageAgeClass? AgeClass = null,
    H5056HeatingStorageSizingRoute? SizingRoute = null,
    H5056HeatingStorageTemperatureRoute? TemperatureRoute = null,
    double? ExplicitMeanStorageTemperatureCelsius = null,
    bool? HasElectricImmersionHeater = null,
    bool? ElectricImmersionConnectionsInsulated = null,
    bool? HasSolarRegister = null,
    bool? SolarRegisterConnectionsInsulated = null,
    string SourceId = "")
{
    /// <summary>Instance identity, distinct from SourceId which records authoring provenance.</summary>
    public string PhysicalStorageId { get; init; } = string.Empty;
    public H5056HeatingStorageAuthoringDefinition Validate()
    {
        if (ExplicitVolumeLitres is { } v && (!double.IsFinite(v) || v <= 0.0))
            throw new ArgumentOutOfRangeException(nameof(ExplicitVolumeLitres));
        if (ExplicitMeanStorageTemperatureCelsius is { } t && !double.IsFinite(t))
            throw new ArgumentOutOfRangeException(nameof(ExplicitMeanStorageTemperatureCelsius));
        return this;
    }
}

public sealed record H5056HeatingStorageInput(
    H5056HeatingStorageAgeClass AgeClass,
    H5056HeatingStorageSizingRoute SizingRoute,
    H5056HeatingStorageTemperatureRoute TemperatureRoute,
    H5056PipeLocation Location,
    bool ConnectionsInsulated,
    bool HasElectricImmersionHeater,
    bool ElectricImmersionConnectionsInsulated,
    bool HasSolarRegister,
    bool SolarRegisterConnectionsInsulated,
    double? ExplicitVolumeLitres,
    double? ExplicitMeanStorageTemperatureCelsius,
    bool SourceTranscribed,
    string Source);

public sealed record H5056HeatingStorageDiagnostics(
    double VolumeLitres,
    double DailyTestLossKilowattHoursPerDay,
    double ConnectionLossWattsPerKelvin,
    MonthlyValues<EnergyKWh> TotalMonthlyLosses,
    MonthlyValues<EnergyKWh> ConditionedMonthlyLosses,
    MonthlyValues<EnergyKWh> UnconditionedMonthlyLosses,
    bool SourceClosed,
    string Source);

/// <summary>H 5056-1 Eq. (71)-(72), Tables 29-34.</summary>
public static class H5056HeatingStorageCatalog
{
    public const double ReferenceTestTemperatureDifferenceKelvin = 45.0; // Table 34

    public static double DailyTestLossKilowattHoursPerDay(H5056HeatingStorageAgeClass age, double volumeLitres)
    {
        if (!double.IsFinite(volumeLitres) || volumeLitres <= 0.0) throw new ArgumentOutOfRangeException(nameof(volumeLitres));
        return age switch
        {
            H5056HeatingStorageAgeClass.Before1978 => 0.5 + 0.31 * Math.Pow(volumeLitres, 0.5),
            H5056HeatingStorageAgeClass.From1978To1994 => 0.5 + 0.28 * Math.Pow(volumeLitres, 0.4),
            H5056HeatingStorageAgeClass.From1994 => 0.5 + 0.25 * Math.Pow(volumeLitres, 0.4),
            _ => throw new ArgumentOutOfRangeException(nameof(age), age, null),
        };
    }

    public static double DefaultVolumeLitres(H5056HeatingStorageSizingRoute route, double nominalPowerKilowatts)
    {
        if (!double.IsFinite(nominalPowerKilowatts) || nominalPowerKilowatts <= 0.0) throw new ArgumentOutOfRangeException(nameof(nominalPowerKilowatts));
        return route switch
        {
            H5056HeatingStorageSizingRoute.ManuallyFedSolidFuelHeating => 200.0 + 35.0 * nominalPowerKilowatts,
            H5056HeatingStorageSizingRoute.OtherHeatingSystem => 25.0 * nominalPowerKilowatts,
            H5056HeatingStorageSizingRoute.ExplicitVolume => throw new InvalidOperationException("EAW-H5056-WS-030: explicit storage-volume route requires an explicit volume."),
            _ => throw new ArgumentOutOfRangeException(nameof(route), route, null),
        };
    }

    public static double BaseConnectionLossWattsPerKelvin(bool insulated) => insulated ? 0.66 : 1.32;
    public static double ElectricImmersionConnectionLossWattsPerKelvin(bool insulated) => insulated ? 0.06 : 0.38;
    public static double SolarRegisterConnectionLossWattsPerKelvin(bool insulated) => 2.0 * (insulated ? 0.14 : 0.80);

    public static double ConnectionLossWattsPerKelvin(H5056HeatingStorageInput input) =>
        BaseConnectionLossWattsPerKelvin(input.ConnectionsInsulated)
        + (input.HasElectricImmersionHeater ? ElectricImmersionConnectionLossWattsPerKelvin(input.ElectricImmersionConnectionsInsulated) : 0.0)
        + (input.HasSolarRegister ? SolarRegisterConnectionLossWattsPerKelvin(input.SolarRegisterConnectionsInsulated) : 0.0);

    /// <summary>Bind only after equipment admission. A compressor shared by
    /// two independent vessels does not imply a combined storage tank.</summary>
    public static H5056HeatingStorageInput BindHeatPumpStores(H5056HeatingStorageInput row,
        string bufferId,string cylinderId)
    {
        if(string.IsNullOrWhiteSpace(bufferId)||string.IsNullOrWhiteSpace(cylinderId)||bufferId==cylinderId)
            throw new InvalidOperationException("Two distinct physical storage identities required.");
        if(row.TemperatureRoute==H5056HeatingStorageTemperatureRoute.CombinedDhwHeatingHigherTemperatureUnresolved)
            return row with {TemperatureRoute=H5056HeatingStorageTemperatureRoute.SeparateHeatingBufferOnCombinedHeatPumpUnresolved,
                SourceTranscribed=false,Source="Separate heating buffer and DHW cylinder on one compressor, Table 33 operating temperature unresolved."};
        return row.TemperatureRoute==H5056HeatingStorageTemperatureRoute.Explicit ? row with {SourceTranscribed=false} : row;
    }

    public static double OperatingTemperatureCelsius(H5056HeatingStorageInput input, double meanHeatingCircuitTemperatureCelsius)
    {
        if (!double.IsFinite(meanHeatingCircuitTemperatureCelsius)) throw new ArgumentOutOfRangeException(nameof(meanHeatingCircuitTemperatureCelsius));
        return input.TemperatureRoute switch
        {
            H5056HeatingStorageTemperatureRoute.Explicit when input.ExplicitMeanStorageTemperatureCelsius is { } t => t,
            H5056HeatingStorageTemperatureRoute.Explicit => throw new InvalidOperationException("EAW-H5056-WS-031: explicit storage-temperature route requires an explicit temperature."),
            H5056HeatingStorageTemperatureRoute.ManuallyFedHeatingBoiler => 60.0,
            H5056HeatingStorageTemperatureRoute.HeatPumpWithoutDhw => 14.0 + 0.4 * meanHeatingCircuitTemperatureCelsius,
            H5056HeatingStorageTemperatureRoute.HeatingBoiler => 38.0,
            H5056HeatingStorageTemperatureRoute.SolarWithoutDhw => 55.0,
            H5056HeatingStorageTemperatureRoute.SeparateHeatingBufferOnCombinedHeatPumpUnresolved =>
                throw new InvalidOperationException("EAW-H5056-WS-033: separate heating buffer on a compressor serving DHW. Table 33 gives no explicit row for this duty."),
            H5056HeatingStorageTemperatureRoute.CombinedDhwHeatingHigherTemperatureUnresolved => throw new InvalidOperationException("EAW-H5056-WS-033: Table 33 requires the higher DHW/heating storage temperature for a combined storage, but the source-registered bivalent Table-47 topology does not resolve that monthly state. No numerical guess is permitted."),
            _ => throw new ArgumentOutOfRangeException(nameof(input.TemperatureRoute), input.TemperatureRoute, null),
        };
    }

    public static bool TryResolve(H5056HeatingDhwPreset preset, H5056HeatingStorageAuthoringDefinition? authored, out H5056HeatingStorageInput input)
    {
        H5056HeatingStorageInput? source = preset switch
        {
            H5056HeatingDhwPreset.EfhBivalentAlternativeHeatPumpLogBoiler => new(
                H5056HeatingStorageAgeClass.From1994,
                H5056HeatingStorageSizingRoute.OtherHeatingSystem,
                H5056HeatingStorageTemperatureRoute.CombinedDhwHeatingHigherTemperatureUnresolved,
                H5056PipeLocation.Conditioned,
                true, false, true, false, true,
                null, null, true,
                "H 5056-2 Table 47: load-balancing heating storage, post-1994, insulated connections, conditioned room; H 5056-1 Eq.(71)-(72), Tables 29-34; Table-33 combined-storage temperature remains source-ambiguous"),
            H5056HeatingDhwPreset.EfhSolarThermalWoodChip => new(
                H5056HeatingStorageAgeClass.From1994,
                H5056HeatingStorageSizingRoute.OtherHeatingSystem,
                H5056HeatingStorageTemperatureRoute.SolarWithoutDhw,
                H5056PipeLocation.Unconditioned,
                true, false, true, false, true,
                null, null, false,
                "H 5056-2 Table 49: load-balancing heating storage for biomass heating, post-1994, unconditioned, insulated base connections; no DHW storage. H 5056-1 Eq.(71)-(72), Tables 29-34 and Table 33 SolarWithoutDhw=55 °C. Applicability of the additional Table-32 solar-register connection pair is not printed and remains explicit source gap under AT2025-H5056-SOLAR-HEATING-STORAGE-BASE-CONNECTIONS-NO-UNPRINTED-REGISTER-v1"),
            _ => null,
        };

        return TryApplyAuthoring(source,authored,out input);
    }

    internal static bool TryApplyAuthoring(H5056HeatingStorageInput? source,H5056HeatingStorageAuthoringDefinition? authored,out H5056HeatingStorageInput input)
    {
        if (source is null && authored is {ExplicitVolumeLitres:>0, Location:H5056PipeLocation.Conditioned or H5056PipeLocation.Unconditioned,
            ConnectionsInsulated:not null, AgeClass:not null, SizingRoute:H5056HeatingStorageSizingRoute.ExplicitVolume,
            TemperatureRoute:H5056HeatingStorageTemperatureRoute.Explicit, ExplicitMeanStorageTemperatureCelsius:>0 and <=100,
            HasElectricImmersionHeater:false, HasSolarRegister:false} && !string.IsNullOrWhiteSpace(authored.SourceId) &&
            !string.IsNullOrWhiteSpace(authored.PhysicalStorageId) && Enum.IsDefined(authored.AgeClass.Value))
        {
            authored.Validate();
            source=new H5056HeatingStorageInput(authored.AgeClass.Value,H5056HeatingStorageSizingRoute.ExplicitVolume,
                H5056HeatingStorageTemperatureRoute.Explicit,authored.Location.Value,authored.ConnectionsInsulated.Value,
                false,true,false,true,authored.ExplicitVolumeLitres,authored.ExplicitMeanStorageTemperatureCelsius,false,
                "Eq.71-72 / Tables 29-34; explicit buffer volume/temperature; comparative project input, not source admission");
        }
        if (source is null)
        {
            input = default!;
            return false;
        }

        if (authored is not null)
        {
            authored = authored.Validate();
            source = source with
            {
                AgeClass = authored.AgeClass ?? source.AgeClass,
                SizingRoute = authored.ExplicitVolumeLitres.HasValue ? H5056HeatingStorageSizingRoute.ExplicitVolume : authored.SizingRoute ?? source.SizingRoute,
                TemperatureRoute = authored.ExplicitMeanStorageTemperatureCelsius.HasValue ? H5056HeatingStorageTemperatureRoute.Explicit : authored.TemperatureRoute ?? source.TemperatureRoute,
                Location = authored.Location ?? source.Location,
                ConnectionsInsulated = authored.ConnectionsInsulated ?? source.ConnectionsInsulated,
                HasElectricImmersionHeater = authored.HasElectricImmersionHeater ?? source.HasElectricImmersionHeater,
                ElectricImmersionConnectionsInsulated = authored.ElectricImmersionConnectionsInsulated ?? source.ElectricImmersionConnectionsInsulated,
                HasSolarRegister = authored.HasSolarRegister ?? source.HasSolarRegister,
                SolarRegisterConnectionsInsulated = authored.SolarRegisterConnectionsInsulated ?? source.SolarRegisterConnectionsInsulated,
                ExplicitVolumeLitres = authored.ExplicitVolumeLitres ?? source.ExplicitVolumeLitres,
                ExplicitMeanStorageTemperatureCelsius = authored.ExplicitMeanStorageTemperatureCelsius ?? source.ExplicitMeanStorageTemperatureCelsius,
                Source = source.Source + (string.IsNullOrWhiteSpace(authored.SourceId) ? "; physical authored override" : $"; {authored.SourceId}")
            };
        }
        input = source;
        return true;
    }
}

public static class H5056HeatingStorageCalculator
{
    public static H5056HeatingStorageDiagnostics Calculate(
        H5056HeatingStorageInput input,
        double nominalPowerKilowatts,
        IReadOnlyList<double> meanHeatingCircuitTemperatureCelsius,
        IReadOnlyList<double> heatingDays,
        IReadOnlyList<double> monthlyOutdoorTemperatureCelsius,
        double conditionedHeatingSetpointCelsius)
    {
        if (meanHeatingCircuitTemperatureCelsius.Count != 12 || heatingDays.Count != 12 || monthlyOutdoorTemperatureCelsius.Count != 12)
            throw new ArgumentException("H 5056 heating-storage monthly inputs must contain 12 values.");
        var volume = input.ExplicitVolumeLitres ?? H5056HeatingStorageCatalog.DefaultVolumeLitres(input.SizingRoute, nominalPowerKilowatts);
        var qb = H5056HeatingStorageCatalog.DailyTestLossKilowattHoursPerDay(input.AgeClass, volume);
        var qAt = H5056HeatingStorageCatalog.ConnectionLossWattsPerKelvin(input);
        var total = new double[12];
        var conditioned = new double[12];
        var unconditioned = new double[12];
        for (var i = 0; i < 12; i++)
        {
            var storageT = H5056HeatingStorageCatalog.OperatingTemperatureCelsius(input, meanHeatingCircuitTemperatureCelsius[i]);
            var roomT = input.Location switch
            {
                H5056PipeLocation.Conditioned => conditionedHeatingSetpointCelsius,
                H5056PipeLocation.Unconditioned => H5056NormativeEquationKernel.Eq1UnconditionedRoomTemperature(monthlyOutdoorTemperatureCelsius[i], conditionedHeatingSetpointCelsius),
                _ => throw new InvalidOperationException("EAW-H5056-WS-032: heating-storage location must be conditioned or unconditioned."),
            };
            var loss=H5056PhysicalStorageOperation.Calculate(H5056PhysicalStorageOperation.Service.Heating,
                qb,qAt,storageT,roomT,heatingDays[i],input.Location==H5056PipeLocation.Conditioned);
            total[i]=loss.Total;conditioned[i]=loss.Conditioned;unconditioned[i]=loss.Unconditioned;
        }
        return new(volume, qb, qAt, new MonthlyValues<EnergyKWh>(total), new MonthlyValues<EnergyKWh>(conditioned), new MonthlyValues<EnergyKWh>(unconditioned), input.SourceTranscribed, input.Source);
    }
}
