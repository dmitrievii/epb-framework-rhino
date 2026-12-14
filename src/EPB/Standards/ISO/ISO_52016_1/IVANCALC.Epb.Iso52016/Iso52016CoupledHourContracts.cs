using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Epb.Iso52016;

/// <summary>
/// WP-05 R5: explicitly opt-in, research-qualified multizone Picard iteration.
/// Each candidate is a READ-ONLY preview of one and the same physical hour.
/// The implementer MUST NOT advance any AHU, occupancy, lighting, shading or
/// heat-source state during candidate evaluation. Only CommitAcceptedHour
/// may change the persistent state. This contract by itself does not establish
/// a cross-provider atomic rollback or normative approval for a controller.
/// </summary>
public interface IIso52016IterativeMultizoneHourSource : IIso52016MultizoneHourSource
{
    Iso52016CoupledHourSettings CoupledSettings { get; }
    Iso52016MultizoneHourPreview PreviewCandidate(
        int hour,
        IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,
        IReadOnlyDictionary<string,double> provisionalAirCelsius,
        IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius,
        int iteration);
}

// Optional pure feedback from the provisional HVAC delivery; no commits here.
public interface IIso52016LoadAwareHourSource : IIso52016IterativeMultizoneHourSource
{
    Iso52016MultizoneHourPreview PreviewLoadCandidate(int hour,
        IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,
        IReadOnlyDictionary<string,double> provisionalAirCelsius,
        IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius,
        IReadOnlyDictionary<string,double> provisionalDeliveredHvacWatts,int iteration);
}

public sealed record Iso52016CoupledHourSettings(
    int MaximumIterations = 40,
    double TemperatureToleranceKelvin = 1e-4,
    double SensibleSourceToleranceWatts = 0.05,
    double VentilationToleranceWattsPerKelvin = 1e-5,
    double Relaxation = 0.7)
{
    public void Validate()
    {
        if (MaximumIterations is < 2 or > 200 ||
            !double.IsFinite(TemperatureToleranceKelvin) || TemperatureToleranceKelvin<=0 ||
            !double.IsFinite(SensibleSourceToleranceWatts) || SensibleSourceToleranceWatts<=0 ||
            !double.IsFinite(VentilationToleranceWattsPerKelvin) || VentilationToleranceWattsPerKelvin<=0 ||
            !double.IsFinite(Relaxation) || Relaxation<=0 || Relaxation>1)
            throw new InvalidOperationException("WP05-R5-HOLD: invalid coupled-hour convergence settings");
    }
}

/// <summary>
/// Numeric comparison of all source terms that influence the thermal matrix;
/// provenance and source identity are immutable across iterations.
/// </summary>
internal static class Iso52016CoupledHourComparator
{
    internal static (double HeatW,double VentilationH) Difference(
        Iso52016MultizoneHourPreview current,Iso52016MultizoneHourPreview next)
    {
        double heat=0,vent=0;
        foreach(var (id,a) in current.ByZone)
        {
            var b=next.ByZone[id];
            if(!string.Equals(a.Provenance,b.Provenance,StringComparison.Ordinal))
                throw new InvalidOperationException("WP05-R5-HOLD: source owner changed inside one hour: "+id);
            if (!string.Equals(a.PlantCapacitySourceId,b.PlantCapacitySourceId,StringComparison.Ordinal))
                throw new InvalidOperationException("WP05-R5-HOLD: plant capacity owner changed inside one hour: "+id);
            if (a.ActualAvailableHeatingWatts.HasValue != b.ActualAvailableHeatingWatts.HasValue ||
                a.ActualAvailableCoolingWatts.HasValue != b.ActualAvailableCoolingWatts.HasValue)
                throw new InvalidOperationException("WP05-R5-HOLD: plant availability vanished during current hour: "+id);
            if(a.ActualAvailableHeatingWatts is { } ah && b.ActualAvailableHeatingWatts is { } bh)
                heat=Math.Max(heat,Math.Abs(ah-bh));
            if(a.ActualAvailableCoolingWatts is { } ac && b.ActualAvailableCoolingWatts is { } bc)
                heat=Math.Max(heat,Math.Abs(ac-bc));
            heat=Math.Max(heat,Math.Abs(a.AdditionalConvectiveHeatWatts-b.AdditionalConvectiveHeatWatts));
            heat=Math.Max(heat,Math.Abs(a.AdditionalRadiantHeatWatts-b.AdditionalRadiantHeatWatts));
            // A change in supply temperature alters the enthalpy flux even at constant H.
            heat=Math.Max(heat,Math.Abs(a.VentilationHWattsPerKelvin*a.EquivalentSupplyAirTemperatureCelsius-
                                        b.VentilationHWattsPerKelvin*b.EquivalentSupplyAirTemperatureCelsius));
            vent=Math.Max(vent,Math.Abs(a.VentilationHWattsPerKelvin-b.VentilationHWattsPerKelvin));
        }
        return (heat,vent);
    }
}

/// <summary>Opt-in R7H6A physical delivery seam. Each preview starts from the same accepted
/// predecessor. Actual delivery replaces thermostat demand, never adds to it. Gains are signed.
/// This first increment excludes other mutable hourly providers.</summary>
public interface IIso52016PhysicalPlantFeedback
{
    Iso52016CoupledHourSettings Settings { get; }
    Iso52016PlantTrial Evaluate(int hour, IReadOnlyDictionary<string,double> requestedWatts,
        IReadOnlyDictionary<string,double> airCelsius, IReadOnlyDictionary<string,double> radiantCelsius);
    void Accept(int hour, Iso52016PlantTrial trial);
}
public sealed record Iso52016PlantTrial(IReadOnlyDictionary<string,double> DeliveredWatts,
    IReadOnlyDictionary<string,double> ConvectiveGainWatts,IReadOnlyDictionary<string,double> RadiantGainWatts) { public Iso52016MultizoneHourPreview? Ventilation {get;init;} public bool MoistureConverged {get;init;}=true; }

/// <summary>Run-local causal operative thermostat. Resolve once per hour; observe only accepted states.</summary>
public interface IIso52016OperativeControl
{
    IReadOnlyDictionary<string,Iso52016OperativeBand> Resolve(int hour,IReadOnlyDictionary<string,Iso52016OperativeBand> authored);
    void Accept(int hour,Iso52016UnifiedMultizoneMatrix.HourResult accepted);
}
public sealed record Iso52016OperativeBand(double HeatingCelsius,double CoolingCelsius);
