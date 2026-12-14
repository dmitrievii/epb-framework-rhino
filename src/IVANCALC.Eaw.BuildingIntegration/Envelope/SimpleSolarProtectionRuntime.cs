using IVANCALC.Epb.Core.Provenance;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Source-backed defaults for the ordinary Solar Protection component's direct hourly control.
/// Values are the ISO 52016-3:2023/Amd.1:2025 reference illuminance thresholds converted with
/// K_v = 115 lm/W. The simplified controller intentionally exposes only two robust user-facing
/// modes; explicit Stage-E / ISO 52016-3 control remains the advanced owner and supersedes them.
/// </summary>
public static class EawSimpleSolarProtectionReferenceControl
{
    public const double LuminousEfficacyLumensPerWatt = 115d;
    public const double Radiation10KluxWattsPerSquareMetre = 10000d / LuminousEfficacyLumensPerWatt;
    public const double Radiation15KluxWattsPerSquareMetre = 15000d / LuminousEfficacyLumensPerWatt;
    public const double Radiation30KluxWattsPerSquareMetre = 30000d / LuminousEfficacyLumensPerWatt;
    public const double HighTemperatureBoundaryCelsius = 22d;
    public const double VeryHighTemperatureBoundaryCelsius = 24d;

    public const string Off = "OFF";
    public const string Irradiance = "ISO_REFERENCE_IRRADIANCE";
    public const string IrradianceTemperature = "ISO_REFERENCE_IRRADIANCE_TEMPERATURE";

    public static string Normalize(string? value)
    {
        var token=(value??string.Empty).Trim().ToUpperInvariant().Replace(' ','_').Replace('+','_');
        return token switch
        {
            "" or "OFF" or "NONE" => Off,
            "IRRADIANCE" or "ISO_REFERENCE_IRRADIANCE" => Irradiance,
            "IRRADIANCE_TEMPERATURE" or "ISO_REFERENCE_IRRADIANCE_TEMPERATURE" => IrradianceTemperature,
            _ => throw new ArgumentException($"Unknown simplified hourly Solar Protection control '{value}'.")
        };
    }

    public static bool ResolveClosed(string mode,bool previousClosed,double irradianceWattsPerSquareMetre,double operativeTemperatureCelsius)
    {
        var normalized=Normalize(mode);
        if(!double.IsFinite(irradianceWattsPerSquareMetre)||irradianceWattsPerSquareMetre<0d)irradianceWattsPerSquareMetre=0d;
        return normalized switch
        {
            Irradiance => RadiationHysteresis(previousClosed,irradianceWattsPerSquareMetre,Radiation10KluxWattsPerSquareMetre,Radiation15KluxWattsPerSquareMetre),
            IrradianceTemperature => ResolveTemperatureBanded(previousClosed,irradianceWattsPerSquareMetre,operativeTemperatureCelsius),
            _ => false,
        };
    }

    private static bool ResolveTemperatureBanded(bool previousClosed,double irradiance,double operativeTemperature)
    {
        if(operativeTemperature < HighTemperatureBoundaryCelsius)return false;
        if(operativeTemperature < VeryHighTemperatureBoundaryCelsius)
            return RadiationHysteresis(previousClosed,irradiance,Radiation15KluxWattsPerSquareMetre,Radiation30KluxWattsPerSquareMetre);
        return RadiationHysteresis(previousClosed,irradiance,Radiation10KluxWattsPerSquareMetre,Radiation15KluxWattsPerSquareMetre);
    }

    private static bool RadiationHysteresis(bool previousClosed,double irradiance,double low,double high)
        => previousClosed ? irradiance > low : irradiance >= high;

    public static EpbSourceReference Source(string mode) => new(
        "ISO 52016-3:2023/Amd.1:2025",
        "2025",
        Clause:"Annex C reference control scenarios",
        Table:"C.1",
        EvidenceStatus:EpbSourceEvidenceStatus.Derived,
        Note:$"EAW simplified direct hourly control {Normalize(mode)}; illuminance thresholds converted to incident-plane solar irradiance using K_v=115 lm/W. Explicit ISO 52016-3 Stage-E control supersedes this simplified owner.");
}

/// <summary>Persistent one-element state carried by the EAW hourly coordinator between one-hour ISO 52016-1 solves.</summary>
internal sealed class EawSimpleSolarProtectionRuntimeState
{
    public EawSimpleSolarProtectionRuntimeState(string openingId, Iso52016ElementInput element, EawWindowEnvelopeOverride windowOverride)
    {
        OpeningId=openingId;
        ElementId=element.ElementId;
        Mode=EawSimpleSolarProtectionReferenceControl.Normalize(windowOverride.SolarProtectionHourlyControl);
        OpenThermalTransmittanceWattsPerSquareMetreKelvin=element.ThermalTransmittanceWattsPerSquareMetreKelvin
            ?? throw new InvalidOperationException($"Simplified Solar Protection element '{element.ElementId}' has no base U-value.");
        OpenSolarEnergyTransmittance=element.TotalSolarEnergyTransmittance;
        OpenDaylightTransmittance=element.DaylightTransmittance ?? 1d;
        ActiveSolarEnergyTransmittance=windowOverride.ActivatedSolarEnergyTransmittance
            ?? throw new InvalidOperationException($"Simplified Solar Protection opening '{openingId}' requires an active-state gTot.");
        ActiveDaylightTransmittance=windowOverride.ActivatedDaylightTransmittance;
        if(ActiveDaylightTransmittance is { } tau && (!double.IsFinite(tau)||tau<0||tau>1))
            throw new InvalidOperationException($"Simplified Solar Protection opening '{openingId}' has invalid active tau-v={tau:R}.");
        if(ActiveSolarEnergyTransmittance<0d||ActiveSolarEnergyTransmittance>1d||!double.IsFinite(ActiveSolarEnergyTransmittance))
            throw new InvalidOperationException($"Simplified Solar Protection opening '{openingId}' has invalid active gTot={ActiveSolarEnergyTransmittance:R}.");
    }

    public string OpeningId { get; }
    public string ElementId { get; }
    public string Mode { get; }
    public double OpenThermalTransmittanceWattsPerSquareMetreKelvin { get; }
    public double OpenSolarEnergyTransmittance { get; }
    public double OpenDaylightTransmittance { get; }
    public double ActiveSolarEnergyTransmittance { get; }
    public double? ActiveDaylightTransmittance { get; }
    public bool PreviousClosed { get; private set; }
    public bool ProposedClosed { get; private set; }
    public int ControlledHours { get; private set; }
    public int ActiveHours { get; private set; }
    public double LastIrradianceWattsPerSquareMetre { get; private set; }
    public double LastOperativeTemperatureCelsius { get; private set; }

    public bool Resolve(double irradianceWattsPerSquareMetre, double operativeTemperatureCelsius)
    {
        if(!double.IsFinite(irradianceWattsPerSquareMetre)||irradianceWattsPerSquareMetre<0d)
            irradianceWattsPerSquareMetre=0d;
        LastIrradianceWattsPerSquareMetre=irradianceWattsPerSquareMetre;
        LastOperativeTemperatureCelsius=operativeTemperatureCelsius;

        ProposedClosed=EawSimpleSolarProtectionReferenceControl.ResolveClosed(Mode,PreviousClosed,irradianceWattsPerSquareMetre,operativeTemperatureCelsius);
        return ProposedClosed;
    }

    public void Commit()
    {
        PreviousClosed=ProposedClosed;
        ControlledHours++;
        if(PreviousClosed)ActiveHours++;
    }

    public Iso52016HourlyTransparentState ActiveState() => new(
        $"EAW_SIMPLE_SOLAR_ACTIVE:{OpeningId}",
        OpenThermalTransmittanceWattsPerSquareMetreKelvin,
        ActiveSolarEnergyTransmittance,
        ActiveDaylightTransmittance ?? OpenDaylightTransmittance,
        EawSimpleSolarProtectionReferenceControl.Source(Mode));


}

/// <summary>One-hour ISO 52016-1 transparent-state adapter around one or more persistent simplified EAW Solar Protection states.</summary>
internal sealed class EawSimpleSolarProtectionHourController : IIso52016HourlyTransparentStateController
{
    private readonly IReadOnlyList<(EawSimpleSolarProtectionRuntimeState State,double Irradiance)> _rows;
    private readonly bool _previewOnly;
    private bool _accepted;

    public EawSimpleSolarProtectionHourController(
        IReadOnlyList<(EawSimpleSolarProtectionRuntimeState State,double Irradiance)> rows,
        bool previewOnly=false)
    {
        _rows=rows;
        _previewOnly=previewOnly;
    }

    /// <summary>Only preview-only controllers are safe inside a repeated ISO 52016 solve.</summary>
    public bool IsPreviewOnly => _previewOnly;

    /// <summary>Source-qualified activated tau-v is mandatory when this controller
    /// participates in an internal daylight-response loop. gTot is not tau-v.</summary>
    public bool HasActivatedVisibleTransmittanceForAllOpenings =>
        _rows.All(row=>row.State.ActiveDaylightTransmittance.HasValue);

    /// <summary>Commit the last accepted one-hour proposal exactly once, after the
    /// thermal and Stage J humidity owners confirm the hour. Never call in a trial solve.</summary>
    public void CommitAcceptedHour()
    {
        if(!_previewOnly || _accepted)
            throw new InvalidOperationException("WP013-R4: invalid/double solar-control transaction commit");
        foreach(var row in _rows) row.State.Commit();
        _accepted=true;
    }

    public void BeginSimulation(Iso52016HourlySolverInput input) { }

    public IReadOnlyDictionary<string,Iso52016HourlyTransparentState> ResolveStates(Iso52016HourlyControlObservation observation)
    {
        var result=new Dictionary<string,Iso52016HourlyTransparentState>(StringComparer.Ordinal);
        foreach(var row in _rows)
            if(row.State.Resolve(row.Irradiance,observation.OperativeTemperatureCelsius))
                result[row.State.ElementId]=row.State.ActiveState();
        return result;
    }

    public void CommitStep(Iso52016HourlyControlObservation finalObservation,double signedLoadWatts)
    {
        if(!_previewOnly)
            foreach(var row in _rows) row.State.Commit();
    }
}
