using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Epb.Iso52016;

/// <summary>
/// WP-05 R4 bounded transactional source seam. Preview is causal and may depend
/// ONLY on accepted PREVIOUS-hour states; it must not mutate committed states.
/// An accepted hour is committed once, after the unified matrix has passed the
/// first-law gate. ISO 7730 same-hour iteration and adaptive controller replay
/// are NOT qualified through this narrow interface.
/// </summary>
public interface IIso52016MultizoneHourSource
{
    Iso52016MultizoneHourPreview Preview(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius);
    void CommitAcceptedHour(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted);
}

/// <summary>Explicit causal ventilation-only owner, held fixed during plant Picard trials.</summary>
public interface IIso52016CausalVentilationWithPlant : IIso52016MultizoneHourSource { }

/// <summary>Opt-in same-hour local surface feedback. A revised preview is used on
/// the next trial only; a null result certifies that the applied surface flux converged.</summary>
public interface IIso52016LocalSurfaceFeedback
{
    bool HasPredictiveSurfacePhysics {get;}
    void ValidateSurfaceGeometry(IReadOnlyDictionary<string,IReadOnlyDictionary<string,double>> geometry);
    Iso52016MultizoneHourPreview? RefineSurfaceTrial(int hour,Iso52016UnifiedMultizoneMatrix.HourResult candidate);
}

/// <summary>One explicit physical source for each zone. No optional silently
/// defaulted energy/airflow fields. Extra sensible source terms are non-HVAC
/// equipment heat. The source does not post final energy to a national ledger.</summary>
public sealed record Iso52016MultizoneZoneSource(
    double VentilationHWattsPerKelvin,
    double EquivalentSupplyAirTemperatureCelsius,
    double AdditionalConvectiveHeatWatts,
    double AdditionalRadiantHeatWatts,
    string Provenance)
{
    /// <summary>Optional source-exact per-hour installed-plant availability. Absence
    /// retains the historical thermal-need calculation with the zone's model
    /// nameplate cap; it MUST NOT be used to certify actual plant dispatch.</summary>
    public double? ActualAvailableHeatingWatts { get;init; }
    public double? ActualAvailableCoolingWatts { get;init; }
    public string? PlantCapacitySourceId { get;init; }
    /// <summary>Native source-exact simplified solar-control gTot at this
    /// candidate iteration, by transparent element ID. The same source owns
    /// activated tau-v for the independent desk-lux controller.</summary>
    public IReadOnlyDictionary<string,double>? SolarTransmittanceByElementId {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string,double>? LocalSurfaceHeatWatts {get;init;}

    public void Validate()
    {
        if (ActualAvailableHeatingWatts.HasValue != ActualAvailableCoolingWatts.HasValue ||
            (ActualAvailableHeatingWatts is { } heating && (!double.IsFinite(heating) || heating<0)) ||
            (ActualAvailableCoolingWatts is { } cooling && (!double.IsFinite(cooling) || cooling<0)) ||
            (ActualAvailableHeatingWatts.HasValue &&
                (string.IsNullOrWhiteSpace(PlantCapacitySourceId) ||
                 !(PlantCapacitySourceId.StartsWith("MODEL:",StringComparison.Ordinal) ||
                   PlantCapacitySourceId.StartsWith("MEASURED:",StringComparison.Ordinal) ||
                   PlantCapacitySourceId.StartsWith("PRODUCT:",StringComparison.Ordinal)))) ||
            (!ActualAvailableHeatingWatts.HasValue && PlantCapacitySourceId is not null))
            throw new InvalidOperationException("WP05-R5-HOLD: missing/invalid real plant capacity owner");
        if(LocalSurfaceHeatWatts is { } local && local.Any(p=>string.IsNullOrWhiteSpace(p.Key)||!double.IsFinite(p.Value)))
            throw new InvalidOperationException("STAGEJ6-LATENT-HOLD: invalid local surface heat source");
        if(SolarTransmittanceByElementId is { } optics &&
           optics.Any(x=>string.IsNullOrWhiteSpace(x.Key)||!double.IsFinite(x.Value)||x.Value<0||x.Value>1))
            throw new InvalidOperationException("WP05-R6-HOLD: invalid active optical gTot");
        if(!(Provenance.StartsWith("MODEL:",StringComparison.Ordinal)||
             Provenance.StartsWith("MEASURED:",StringComparison.Ordinal)||
             Provenance.StartsWith("PRODUCT:",StringComparison.Ordinal)))
            throw new InvalidOperationException("WP05-R4-HOLD: missing physical hour-source provenance");
        if(VentilationHWattsPerKelvin<0 ||
           !double.IsFinite(VentilationHWattsPerKelvin) ||
           !double.IsFinite(EquivalentSupplyAirTemperatureCelsius) ||
           !double.IsFinite(AdditionalConvectiveHeatWatts) ||
           !double.IsFinite(AdditionalRadiantHeatWatts))
            throw new InvalidOperationException("WP05-R4-HOLD: invalid physical hour-source receipt");
    }
}

public sealed record Iso52016MultizoneHourPreview(
    int Hour,
    IReadOnlyDictionary<string,Iso52016MultizoneZoneSource> ByZone)
{
    public void Validate(int expectedHour,IReadOnlyCollection<string> zoneIds)
    {
        if(Hour!=expectedHour || ByZone is null || ByZone.Count!=zoneIds.Count ||
           zoneIds.Any(z=>!ByZone.ContainsKey(z)))
            throw new InvalidOperationException("WP05-R4-HOLD: incomplete or wrong-hour multizone source coverage");
        foreach(var receipt in ByZone.Values)
        {
            if(receipt is null)throw new InvalidOperationException("WP05-R4-HOLD: null physical source receipt");
            receipt.Validate();
        }
    }
}
