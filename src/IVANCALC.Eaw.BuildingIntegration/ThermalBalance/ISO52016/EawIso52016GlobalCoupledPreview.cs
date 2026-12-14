using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// A STATELESS independent sensible source, not a second plant or ventilation
/// owner. Implementations must provide heat that is NOT already present in the
/// frozen internal-gain schedule. Dynamic humans, J2 water balances, shading
/// hysteresis and physical luminaire control require separate qualified
/// replacement/commit owners and MUST NOT be misrepresented by this interface.
/// </summary>
public interface IEawIso52016StatelessSensiblePreview
{
    string OwnerId { get; }
    IReadOnlyDictionary<string,EawIso52016SensiblePreview> Preview(int hour,
        IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,
        IReadOnlyDictionary<string,double> provisionalAirCelsius,
        IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius);
}

public sealed record EawIso52016SensiblePreview(double ConvectiveWatts,double RadiantWatts);

/// <summary>
/// R5 research bridge: one actual EN16798-7/Stage-J preview, many pure thermal
/// feedback previews, and ONE existing physical provider commit at acceptance.
/// The source owns no hidden provisional controller states.
/// </summary>
public sealed class EawIso52016GlobalCoupledPreview : IIso52016IterativeMultizoneHourSource
{
    readonly IIso52016MultizoneHourSource _physical;
    readonly IEawIso52016StatelessSensiblePreview _feedback;
    Iso52016MultizoneHourPreview? _base;
    IReadOnlyDictionary<string,double>? _previous;
    int _next;
    public Iso52016CoupledHourSettings CoupledSettings { get; }

    public EawIso52016GlobalCoupledPreview(
        IIso52016MultizoneHourSource physical,
        IEawIso52016StatelessSensiblePreview feedback,
        Iso52016CoupledHourSettings? settings=null)
    {
        _physical=physical??throw new ArgumentNullException(nameof(physical));
        _feedback=feedback??throw new ArgumentNullException(nameof(feedback));
        if(string.IsNullOrWhiteSpace(feedback.OwnerId)||
           !(feedback.OwnerId.StartsWith("MODEL:",StringComparison.Ordinal)||
             feedback.OwnerId.StartsWith("PRODUCT:",StringComparison.Ordinal)||
             feedback.OwnerId.StartsWith("MEASURED:",StringComparison.Ordinal)))
            throw new InvalidOperationException("WP05-R5-HOLD: additional sensible source has no independently owned provenance");
        CoupledSettings=settings??new();CoupledSettings.Validate();
    }
    public Iso52016MultizoneHourPreview Preview(int hour,IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        if(hour!=_next || _base is not null)
            throw new InvalidOperationException("WP05-R5-HOLD: noncausal/duplicate physical-source preview");
        _previous=previousAirCelsius.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
        _base=_physical.Preview(hour,previousAirCelsius);
        _base.Validate(hour,previousAirCelsius.Keys.ToArray());
        return WithFeedback(hour,_previous,previousAirCelsius,previousAirCelsius);
    }
    public Iso52016MultizoneHourPreview PreviewCandidate(int hour,
        IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,
        IReadOnlyDictionary<string,double> provisionalAirCelsius,
        IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius,int iteration)
    {
        if(hour!=_next||iteration<1||_base is null||_previous is null||
           !_previous.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(previousAcceptedAirCelsius.Keys)||
           _previous.Any(x=>Math.Abs(x.Value-previousAcceptedAirCelsius[x.Key])>1e-12))
            throw new InvalidOperationException("WP05-R5-HOLD: coupled trial changed the accepted previous-hour state");
        return WithFeedback(hour,previousAcceptedAirCelsius,provisionalAirCelsius,provisionalMeanRadiantCelsius);
    }
    Iso52016MultizoneHourPreview WithFeedback(int hour,
        IReadOnlyDictionary<string,double> previous,IReadOnlyDictionary<string,double> air,
        IReadOnlyDictionary<string,double> mrt)
    {
        if(_base is null)throw new InvalidOperationException("WP05-R5-HOLD: no physical base preview");
        var preview=_feedback.Preview(hour,previous,air,mrt);
        if(preview is null || preview.Count!=_base.ByZone.Count||
           !_base.ByZone.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(preview.Keys))
            throw new InvalidOperationException("WP05-R5-HOLD: stateless sensible controller does not cover all zones");
        var zones=new Dictionary<string,Iso52016MultizoneZoneSource>(StringComparer.Ordinal);
        foreach(var (id,physical) in _base.ByZone)
        {
            var gain=preview[id];
            if(gain is null||!double.IsFinite(gain.ConvectiveWatts)||!double.IsFinite(gain.RadiantWatts))
                throw new InvalidOperationException("WP05-R5-HOLD: nonfinite controller heat for "+id);
            zones.Add(id,physical with {
                AdditionalConvectiveHeatWatts=physical.AdditionalConvectiveHeatWatts+gain.ConvectiveWatts,
                AdditionalRadiantHeatWatts=physical.AdditionalRadiantHeatWatts+gain.RadiantWatts,
                Provenance=physical.Provenance+";"+_feedback.OwnerId
            });
        }
        return new(hour,zones);
    }
    public void CommitAcceptedHour(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        if(hour!=_next||_base is null||_previous is null)
            throw new InvalidOperationException("WP05-R5-HOLD: coupled hour is not ready for accepted commit");
        _physical.CommitAcceptedHour(hour,previousAirCelsius,accepted);
        _next++;_base=null;_previous=null;
    }
}
