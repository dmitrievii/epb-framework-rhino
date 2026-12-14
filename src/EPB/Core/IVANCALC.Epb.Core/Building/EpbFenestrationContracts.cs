using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Epb.Core.Building;

/// <summary>Product classes covered by the generic window/door thermal-transmittance contract.</summary>
public enum EpbFenestrationProductKind
{
    Window,
    PedestrianDoor,
}

/// <summary>Country-neutral component quantity used to assemble a window or pedestrian door thermal property.</summary>
public sealed record EpbFenestrationComponentValue(
    string Id,
    string Quantity,
    double Value,
    string Unit,
    EpbSourceReference Source);

/// <summary>
/// Country-neutral steady-state thermal performance of a window or pedestrian door.
/// Solar/daylight properties deliberately remain outside this contract: ISO 10077 owns thermal transmission,
/// while g/Tv and combined solar-protection properties have separate standard owners.
/// </summary>
public sealed record EpbFenestrationThermalPerformance(
    string StandardId,
    EpbFenestrationProductKind ProductKind,
    double ThermalTransmittanceWattsPerSquareMetreKelvin,
    double? ClosedShutterThermalTransmittanceWattsPerSquareMetreKelvin,
    double? AdditionalClosedShutterResistanceSquareMetreKelvinPerWatt,
    double? GlazingThermalTransmittanceWattsPerSquareMetreKelvin,
    double? FrameThermalTransmittanceWattsPerSquareMetreKelvin,
    double? GlassFrameLinearThermalTransmittanceWattsPerMetreKelvin,
    double? GlazingBarLinearThermalTransmittanceWattsPerMetreKelvin,
    EpbThermalTransmittanceSourceKind SourceKind,
    EpbSourceReference Source,
    IReadOnlyList<EpbFenestrationComponentValue> Components,
    IReadOnlyList<string> Diagnostics)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(StandardId)) throw new ArgumentException("Standard id is required.", nameof(StandardId));
        if (!(ThermalTransmittanceWattsPerSquareMetreKelvin > 0.0) || !double.IsFinite(ThermalTransmittanceWattsPerSquareMetreKelvin))
            throw new ArgumentOutOfRangeException(nameof(ThermalTransmittanceWattsPerSquareMetreKelvin));
        if (ClosedShutterThermalTransmittanceWattsPerSquareMetreKelvin is { } uws && (!(uws > 0.0) || !double.IsFinite(uws)))
            throw new ArgumentOutOfRangeException(nameof(ClosedShutterThermalTransmittanceWattsPerSquareMetreKelvin));
        if (AdditionalClosedShutterResistanceSquareMetreKelvinPerWatt is { } deltaR && (deltaR < 0.0 || !double.IsFinite(deltaR)))
            throw new ArgumentOutOfRangeException(nameof(AdditionalClosedShutterResistanceSquareMetreKelvinPerWatt));
    }
}

/// <summary>Physical position of a solar-protection state relative to the glazing, independent of control/schedule semantics.</summary>
public enum EpbSolarProtectionPosition
{
    External,
    Internal,
    BetweenGlazing,
}

/// <summary>Calculation owner selected for a glazing + solar-protection state.</summary>
public enum EpbSolarDaylightMethodKind
{
    DeclaredProductValue,
    Iso52022Part1Simplified,
    Iso52022Part3Detailed,
}

/// <summary>Explicit downstream-use boundary carried with solar/daylight results.</summary>
public enum EpbSolarDaylightUseEligibility
{
    /// <summary>Detailed/product result may be consumed as a component property, subject to downstream standard/profile rules.</summary>
    ComponentProperty,
    /// <summary>ISO 52022-1 simplified gTot is restricted to the simplified cooling-load assessment use described by that standard.</summary>
    SimplifiedCoolingLoadApproximationOnly,
}

/// <summary>Integrated optical properties for one wavelength band/direction pair.</summary>
public sealed record EpbBidirectionalOpticalProperties(
    double TransmittanceFront,
    double TransmittanceBack,
    double ReflectanceFront,
    double ReflectanceBack)
{
    public void Validate(string name)
    {
        static void Fraction(double value, string n)
        {
            if (!double.IsFinite(value) || value < 0.0 || value > 1.0) throw new ArgumentOutOfRangeException(n);
        }
        Fraction(TransmittanceFront, $"{name}.TransmittanceFront");
        Fraction(TransmittanceBack, $"{name}.TransmittanceBack");
        Fraction(ReflectanceFront, $"{name}.ReflectanceFront");
        Fraction(ReflectanceBack, $"{name}.ReflectanceBack");
        if (TransmittanceFront + ReflectanceFront > 1.0 + 1e-12) throw new ArgumentException($"{name}: front transmittance + reflectance must not exceed 1.");
        if (TransmittanceBack + ReflectanceBack > 1.0 + 1e-12) throw new ArgumentException($"{name}: back transmittance + reflectance must not exceed 1.");
    }
}

/// <summary>
/// Country-neutral glazing solar/daylight input contract. Thermal window transmittance remains owned by ISO 10077;
/// Ug is present only because ISO 52022-1 consumes it as an input dependency.
/// </summary>
public sealed record EpbGlazingOpticalProperties(
    string Id,
    double TotalSolarEnergyTransmittance,
    EpbBidirectionalOpticalProperties Solar,
    EpbBidirectionalOpticalProperties Visible,
    double? GlazingThermalTransmittanceWattsPerSquareMetreKelvin,
    EpbSourceReference Source,
    IReadOnlyList<string>? Diagnostics = null)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Glazing optical id is required.", nameof(Id));
        if (!double.IsFinite(TotalSolarEnergyTransmittance) || TotalSolarEnergyTransmittance < 0 || TotalSolarEnergyTransmittance > 1) throw new ArgumentOutOfRangeException(nameof(TotalSolarEnergyTransmittance));
        Solar.Validate(nameof(Solar)); Visible.Validate(nameof(Visible));
        if (GlazingThermalTransmittanceWattsPerSquareMetreKelvin is { } ug && (!(ug > 0) || !double.IsFinite(ug))) throw new ArgumentOutOfRangeException(nameof(GlazingThermalTransmittanceWattsPerSquareMetreKelvin));
    }
}

/// <summary>Physical optical/IR state of a protection device. Control logic selecting this state is intentionally separate.</summary>
public sealed record EpbSolarProtectionOpticalState(
    string Id,
    EpbSolarProtectionPosition Position,
    EpbBidirectionalOpticalProperties Solar,
    EpbBidirectionalOpticalProperties Visible,
    double ThermalInfraredTransmittance,
    double FrontThermalEmissivity,
    double BackThermalEmissivity,
    EpbSourceReference Source,
    IReadOnlyList<string>? Diagnostics = null)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id)) throw new ArgumentException("Solar-protection state id is required.", nameof(Id));
        Solar.Validate(nameof(Solar)); Visible.Validate(nameof(Visible));
        foreach (var (v,n) in new[]{(ThermalInfraredTransmittance,nameof(ThermalInfraredTransmittance)),(FrontThermalEmissivity,nameof(FrontThermalEmissivity)),(BackThermalEmissivity,nameof(BackThermalEmissivity))})
            if (!double.IsFinite(v) || v < 0 || v > 1) throw new ArgumentOutOfRangeException(n);
        if (ThermalInfraredTransmittance + FrontThermalEmissivity > 1 + 1e-12 || ThermalInfraredTransmittance + BackThermalEmissivity > 1 + 1e-12)
            throw new ArgumentException("Thermal IR transmittance + emissivity must not exceed 1 on either side.");
    }
}

/// <summary>Combined glazing/protection component property returned by the M2-8 owner.</summary>
public sealed record EpbSolarDaylightPerformance(
    string StandardId,
    EpbSolarDaylightMethodKind Method,
    EpbSolarProtectionPosition Position,
    double TotalSolarEnergyTransmittance,
    double DirectSolarTransmittance,
    double TotalVisibleTransmittance,
    double? ThermalRadiationFactor,
    double? ConvectionFactor,
    double? VentilationFactor,
    EpbSolarDaylightUseEligibility UseEligibility,
    EpbSourceReference Source,
    IReadOnlyList<string> Diagnostics)
{
    public double SecondaryInternalHeatTransferFactor => (ThermalRadiationFactor ?? 0.0) + (ConvectionFactor ?? 0.0) + (VentilationFactor ?? 0.0);

    public void Validate()
    {
        foreach (var (v,n) in new[]{(TotalSolarEnergyTransmittance,nameof(TotalSolarEnergyTransmittance)),(DirectSolarTransmittance,nameof(DirectSolarTransmittance)),(TotalVisibleTransmittance,nameof(TotalVisibleTransmittance))})
            if (!double.IsFinite(v) || v < -1e-9 || v > 1 + 1e-9) throw new ArgumentOutOfRangeException(n);
        foreach (var v in new[]{ThermalRadiationFactor,ConvectionFactor,VentilationFactor}) if (v is { } x && !double.IsFinite(x)) throw new ArgumentOutOfRangeException(nameof(v));
    }
}
