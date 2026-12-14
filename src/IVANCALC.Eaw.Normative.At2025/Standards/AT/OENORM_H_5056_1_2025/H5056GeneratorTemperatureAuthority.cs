namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Projection of already resolved equipment properties to the heat-pump operator.
/// No new temperature curve, part-load rule, physical object or energy posting is introduced.
/// The established monthly circuit temperature remains authoritative on the default route.</summary>
public static class H5056GeneratorTemperatureAuthority
{
    public static H5056SystemDefaultSet ResolveHeatPumpDefaults(
        H5056SystemDefaultSet defaults, H5056HeatingDistributionInput? circuit,
        H5056DhwLossDiagnostics? dhw, bool sharedDhwGenerator, bool explicitDhwTemperature)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        var result = defaults;
        if (circuit is not null)
            result = result with { HeatingFlowTemperatureCelsius = circuit.DesignFlowTemperatureCelsius,
                HeatingReturnTemperatureCelsius = circuit.DesignReturnTemperatureCelsius };
        // A no-storage case is not evidence of an actual storage temperature. Neither
        // a separate electric DHW tank nor an undeclared service connection defines this HP sink.
        if (sharedDhwGenerator && !explicitDhwTemperature && dhw is { StorageVolumePerSystemLitres: > 0 })
            result = result with { DhwMeanTemperatureCelsius = dhw.StorageMeanTemperatureCelsius };
        return result;
    }
}
