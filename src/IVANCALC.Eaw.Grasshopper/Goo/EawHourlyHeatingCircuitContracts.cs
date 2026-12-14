namespace IVANCALC.Eaw.Grasshopper.Goo;

/// <summary>Frozen, project-authoritative thermal boundary for hourly space-heating
/// projection. Values are edited/resolved in Zone Manager, never derived in Calculate.
/// H5056-1 (2025) §5.3 Eq. (3)-(5) are used only as an hourly engineering heating-curve
/// interpretation, NOT as a replacement for H5056 monthly calculation.
/// If loss UA is absent, distribution is explicitly outside the results boundary.
/// If loss UA is present, its declared environment temperature is mandatory.
/// UA must describe ONLY non-recoverable external circuit losses, excluding pipe
/// losses within heated space and already-accounted monthly H5056 losses.</summary>
public sealed record EawResolvedHourlyHeatingCircuit(
    double IndoorDesignTemperatureCelsius,
    double DesignOutdoorTemperatureCelsius,
    double HeatingLimitOutdoorTemperatureCelsius,
    double DesignSupplyTemperatureCelsius,
    double DesignReturnTemperatureCelsius,
    double EmitterExponent,
    double? NonRecoverableDistributionUaWattsPerKelvin,
    double? DistributionLossEnvironmentTemperatureCelsius,
    string Source)
{
    public void Validate()
    {
        foreach(var (key,value) in new[]{
            ("IndoorDesign",IndoorDesignTemperatureCelsius),("DesignOutdoor",DesignOutdoorTemperatureCelsius),
            ("HeatingLimit",HeatingLimitOutdoorTemperatureCelsius),("DesignSupply",DesignSupplyTemperatureCelsius),
            ("DesignReturn",DesignReturnTemperatureCelsius),("EmitterExponent",EmitterExponent)})
            if(!double.IsFinite(value))throw new InvalidOperationException($"REPAIR7-CURVE-001: {key} is not finite.");
        if(HeatingLimitOutdoorTemperatureCelsius<=DesignOutdoorTemperatureCelsius ||
           DesignSupplyTemperatureCelsius<DesignReturnTemperatureCelsius ||
           DesignReturnTemperatureCelsius<IndoorDesignTemperatureCelsius || EmitterExponent<=0 ||
           EmitterExponent>4)
            throw new InvalidOperationException("REPAIR7-CURVE-002: invalid ordered temperatures or emitter exponent.");
        if(NonRecoverableDistributionUaWattsPerKelvin is { } ua && (!double.IsFinite(ua)||ua<0))
            throw new InvalidOperationException("REPAIR7-CURVE-003: distribution UA must be finite and nonnegative.");
        if(NonRecoverableDistributionUaWattsPerKelvin.HasValue != DistributionLossEnvironmentTemperatureCelsius.HasValue ||
           DistributionLossEnvironmentTemperatureCelsius is { } t && !double.IsFinite(t))
            throw new InvalidOperationException("REPAIR7-CURVE-004: UA and environment must be declared together.");
        if(string.IsNullOrWhiteSpace(Source))throw new InvalidOperationException("REPAIR7-CURVE-005: missing static source provenance.");
    }
}
