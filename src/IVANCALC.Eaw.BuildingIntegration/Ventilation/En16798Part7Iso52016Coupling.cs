using System.Collections.ObjectModel;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Explicit physical-source handoff EN 16798-7 Method 1 -> ISO 52016-1.
/// Airflow is independently solved per hour; no use-profile REQUIRED airflow is used
/// as the ACTUAL airflow. This is a sensible-only coupling, not M5-6/H5057 fan
/// or latent-energy posting. Mass inflows remain distinct until the boundary
/// is projected to the ISO 52016 single equivalent ventilation boundary.
/// </summary>
public static class En16798Part7Iso52016Coupling
{
    public const double SpecificHeatDryAirJPerKgK = 1005d;
    private static readonly StringComparer IdComparer = StringComparer.Ordinal;

    public sealed record HourBoundary(
        En16798Part7Method1Expanded.Result Airflow,
        double MechanicalSupplyTemperatureC,
        double OutdoorTemperatureC,
        double SpecificHeatJPerKgK,
        double MechanicalHWattsPerKelvin,
        double UncontrolledHWattsPerKelvin,
        double EquivalentHWattsPerKelvin,
        double EquivalentSupplyTemperatureC,
        string Provenance)
    {
        public double SensibleWatts(double zoneTemperatureC) =>
            MechanicalHWattsPerKelvin*(MechanicalSupplyTemperatureC-zoneTemperatureC)+
            UncontrolledHWattsPerKelvin*(OutdoorTemperatureC-zoneTemperatureC);
    }

    public static void ValidateYear(
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Method1Expanded.Input>> inputs,
        IReadOnlyCollection<string> zoneIds, int hours,
        IReadOnlyDictionary<string,IReadOnlyList<double>> weatherOutdoorTemperaturesC)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(zoneIds);
        ArgumentNullException.ThrowIfNull(weatherOutdoorTemperaturesC);
        if (hours <= 0) throw new ArgumentOutOfRangeException(nameof(hours));
        if (inputs.Count != zoneIds.Count || zoneIds.Any(id => !inputs.ContainsKey(id)) ||
            zoneIds.Distinct(IdComparer).Count()!=zoneIds.Count)
            throw new InvalidOperationException("HOLD: physical EN 16798-7 plan must cover every ISO 52016 zone exactly once.");
        var scenarios=new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in zoneIds)
        {
            if (!weatherOutdoorTemperaturesC.TryGetValue(id,out var outdoor) || outdoor.Count!=hours)
                throw new InvalidOperationException("HOLD: missing full hourly weather-axis temperatures for " + id);
            var series=inputs[id];
            if (series is null || series.Count!=hours)
                throw new InvalidOperationException("HOLD: full ISO initialisation and annual time axis required for "+id);
            for(int i=0;i<hours;i++)
            {
                var frame=series[i] ?? throw new InvalidOperationException("HOLD: null airflow source hour");
                if (frame.ZoneId!=id || frame.Hour!=i || string.IsNullOrWhiteSpace(frame.Scenario))
                    throw new InvalidOperationException("HOLD: zone/hour/scenario provenance mismatch at " + id+":"+i);
                if (frame.PressurePaths is null || frame.Windows is null || frame.PrescribedPaths is null)
                    throw new InvalidOperationException("HOLD: incomplete physical paths at " + id+":"+i);
                if (!double.IsFinite(frame.OutdoorTemperatureK) ||
                    Math.Abs(frame.OutdoorTemperatureK-(outdoor[i]+273.15d))>1e-6)
                    throw new InvalidOperationException("HOLD: airflow and ISO 52016 climate temperatures differ at " + id+":"+i);
                scenarios.Add(frame.Scenario);
            }
        }
        if(scenarios.Count!=1)
            throw new InvalidOperationException("HOLD: SITE and REFERENCE airflow sources must never mix in a single execution.");
    }

    /// <summary>
    /// Solves physical pressure/mass balance using previous-hour zone air temperature
    /// from the *actual* ISO 52016 execution. This is a declared one-hour lag,
    /// not a same-hour coupled pressure/thermal fixed point.
    /// </summary>
    public static HourBoundary SolveHour(
        En16798Part7Method1Expanded.Input source,
        double previousZoneAirTemperatureC,
        double outdoorTemperatureC,
        double mechanicalSupplyTemperatureC,
        double specificHeatJPerKgK = SpecificHeatDryAirJPerKgK)
    {
        ArgumentNullException.ThrowIfNull(source);
        foreach(var x in new[]{previousZoneAirTemperatureC,outdoorTemperatureC,mechanicalSupplyTemperatureC,specificHeatJPerKgK})
            if(!double.IsFinite(x)) throw new ArgumentOutOfRangeException(nameof(previousZoneAirTemperatureC));
        if(specificHeatJPerKgK<=0)throw new ArgumentOutOfRangeException(nameof(specificHeatJPerKgK));
        if(Math.Abs(source.OutdoorTemperatureK-(outdoorTemperatureC+273.15d))>1e-6)
            throw new InvalidOperationException("HOLD: airflow climate does not agree with ISO 52016 outdoor temperature.");
        var currentZoneK=previousZoneAirTemperatureC+273.15d;
        if(currentZoneK<=0 || outdoorTemperatureC+273.15d<=0)
            throw new ArgumentOutOfRangeException(nameof(previousZoneAirTemperatureC));
        var calculated=source with {
            ZoneTemperatureK=currentZoneK,
            ZoneDensityKgM3=En16798Part7Method1Expanded.AirDensity(currentZoneK,
                source.ReferenceOutdoorTemperatureK,source.ReferenceDensityKgM3),
            OutdoorDensityKgM3=En16798Part7Method1Expanded.AirDensity(outdoorTemperatureC+273.15d,
                source.ReferenceOutdoorTemperatureK,source.ReferenceDensityKgM3)
        };
        var airflow=En16798Part7Method1Expanded.Solve(calculated);
        return Project(airflow,previousZoneAirTemperatureC,outdoorTemperatureC,mechanicalSupplyTemperatureC,specificHeatJPerKgK);
    }

    /// <summary>Reproject a fixed hourly pressure network. The caller must own
    /// the same source frame, climate and previous accepted zone temperature.</summary>
    public static HourBoundary ReprojectFixedAirflow(HourBoundary solved,double previousZoneAirTemperatureC,double mechanicalSupplyTemperatureC)
    {
        ArgumentNullException.ThrowIfNull(solved);
        return Project(solved.Airflow,previousZoneAirTemperatureC,solved.OutdoorTemperatureC,mechanicalSupplyTemperatureC,solved.SpecificHeatJPerKgK);
    }
    private static HourBoundary Project(En16798Part7Method1Expanded.Result airflow,double previousZoneAirTemperatureC,double outdoorTemperatureC,double mechanicalSupplyTemperatureC,double specificHeatJPerKgK)
    {
        if(!double.IsFinite(previousZoneAirTemperatureC)||!double.IsFinite(mechanicalSupplyTemperatureC)||!double.IsFinite(outdoorTemperatureC)||!double.IsFinite(specificHeatJPerKgK)||specificHeatJPerKgK<=0||previousZoneAirTemperatureC+273.15d<=0||outdoorTemperatureC+273.15d<=0)
            throw new ArgumentOutOfRangeException(nameof(previousZoneAirTemperatureC));
        var boundary=En16798Part7Method1Expanded.SeparateSensibleBoundary(
            airflow,outdoorTemperatureC,previousZoneAirTemperatureC,
            mechanicalSupplyTemperatureC,specificHeatJPerKgK);
        var hm=boundary.MechanicalIncomingMassKgH*specificHeatJPerKgK/3600d;
        var hu=boundary.UncontrolledIncomingMassKgH*specificHeatJPerKgK/3600d;
        var h=hm+hu;
        var supply=h>0d?(hm*mechanicalSupplyTemperatureC+hu*outdoorTemperatureC)/h:outdoorTemperatureC;
        if(!double.IsFinite(supply)||!double.IsFinite(h))
            throw new InvalidOperationException("HOLD: non-finite sensible ventilation projection.");
        var receipt=new HourBoundary(airflow,mechanicalSupplyTemperatureC,outdoorTemperatureC,
            specificHeatJPerKgK,hm,hu,h,supply,
            "EN16798-7:METHOD1:ACTUAL_MASS_INFLOW:ISO52016_EQUIVALENT_SENSIBLE_BOUNDARY:PREVIOUS_ZONE_T_LAG");
        var actual=receipt.SensibleWatts(previousZoneAirTemperatureC);
        if(Math.Abs(actual-(boundary.MechanicalSensibleWatts+boundary.UncontrolledSensibleWatts))>
           1e-8*Math.Max(1d,Math.Abs(actual)))
            throw new InvalidOperationException("HOLD: loss of physical sensible-energy conservation.");
        return receipt;
    }
}
