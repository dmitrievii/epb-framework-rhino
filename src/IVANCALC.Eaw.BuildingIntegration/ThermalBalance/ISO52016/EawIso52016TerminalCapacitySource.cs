using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// WP-05 R5: source-exact deliverable terminal capacity overlay on the SAME
/// accepted physical ventilation receipt. No new air handler, generator,
/// thermal source or H5050 posting is created. An external plant dispatch
/// commitment is NOT implied by this terminal capacity ceiling.
/// </summary>
public sealed class EawIso52016TerminalCapacitySource : IIso52016MultizoneHourSource
{
    private readonly IIso52016MultizoneHourSource _actual;
    private readonly IReadOnlyDictionary<string,EawHourlyEmitterCapacitySchedule> _caps;
    private int _next;

    public EawIso52016TerminalCapacitySource(IIso52016MultizoneHourSource actual,
        IReadOnlyDictionary<string,EawHourlyEmitterCapacitySchedule> caps,
        IReadOnlyDictionary<string,Iso52016HourlySolverInput> inputs)
    {
        _actual=actual??throw new ArgumentNullException(nameof(actual));
        _caps=caps??throw new ArgumentNullException(nameof(caps));
        ArgumentNullException.ThrowIfNull(inputs);
        if(_caps.Count!=inputs.Count||inputs.Keys.Any(z=>!_caps.ContainsKey(z)))
            throw new InvalidOperationException("WP05-R5-HOLD: physical terminal capacity must cover every zone");
        foreach(var (id,input) in inputs)
        {
            var cap=_caps[id];var n=input.Boundary.Count;
            if(cap is null||cap.ZoneId!=id||
               string.IsNullOrWhiteSpace(cap.Source)||
               !(cap.Source.StartsWith("MODEL:",StringComparison.Ordinal)||
                 cap.Source.StartsWith("PRODUCT:",StringComparison.Ordinal)||
                 cap.Source.StartsWith("MEASURED:",StringComparison.Ordinal))||
               cap.AvailableHeatingWatts is null||cap.AvailableCoolingWatts is null||
               cap.AvailableHeatingWatts.Count!=n||cap.AvailableCoolingWatts.Count!=n||
               cap.AvailableHeatingWatts.Any(x=>!double.IsFinite(x)||x<0)||
               cap.AvailableCoolingWatts.Any(x=>!double.IsFinite(x)||x<0))
                throw new InvalidOperationException("WP05-R5-HOLD: invalid/out-of-calendar deliverable terminal capacity: "+id);
        }
    }

    public Iso52016MultizoneHourPreview Preview(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        if(hour!=_next)throw new InvalidOperationException("WP05-R5-HOLD: terminal capacity has noncausal hour");
        var actual=_actual.Preview(hour,previousAirCelsius);
        if(actual.Hour!=hour||actual.ByZone.Count!=_caps.Count||_caps.Keys.Any(id=>!actual.ByZone.ContainsKey(id)))
            throw new InvalidOperationException("WP05-R5-HOLD: missing physical ventilation owner alongside terminal capacity");
        var result=new Dictionary<string,Iso52016MultizoneZoneSource>(StringComparer.Ordinal);
        foreach(var (id,source) in actual.ByZone)
        {
            if(source.ActualAvailableHeatingWatts.HasValue || source.PlantCapacitySourceId is not null)
                throw new InvalidOperationException("WP05-R5-HOLD: competing physical plant capacity owners for "+id);
            result.Add(id,source with {
                ActualAvailableHeatingWatts=_caps[id].AvailableHeatingWatts[hour],
                ActualAvailableCoolingWatts=_caps[id].AvailableCoolingWatts[hour],
                PlantCapacitySourceId=_caps[id].Source
            });
        }
        return new(hour,result);
    }

    public void CommitAcceptedHour(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        if(hour!=_next)throw new InvalidOperationException("WP05-R5-HOLD: duplicate terminal capacity commit");
        _actual.CommitAcceptedHour(hour,previousAirCelsius,accepted);
        _next++;
    }
}
