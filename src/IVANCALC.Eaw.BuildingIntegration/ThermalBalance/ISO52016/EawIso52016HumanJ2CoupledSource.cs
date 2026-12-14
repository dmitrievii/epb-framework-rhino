using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// WP-05 R6: real ISO 7730 physiology and native Stage J2 humidity are
/// evaluated inside ONE global multizone thermal Picard hour. The physical
/// Stage J network is prepared once and committed once. Frozen SIA people dry
/// gains MUST have been removed from the matrix input before this source is
/// constructed; this source REPLACES them, never adds another human gain.
/// The ISO 7730 body water-emission model remains an EAW research model (not
/// an ISO 7730 normative person moisture requirement).
/// </summary>
public sealed class EawIso52016HumanJ2CoupledSource : IIso52016IterativeMultizoneHourSource
{
    public sealed record PersonHour(double Persons,EawHumanHeatMoistureFlux HeatAndWater,
        double EndHumidityRatio,double NonHumanMoistureKgH,string HumanSource);

    private readonly EawIso52016MultizoneTransaction _stageJSource;
    private readonly VentilationHourlyCouplingAdapter _stageJ;
    private readonly EawIso7730CouplingSettings _humanSettings;
    private readonly IReadOnlyDictionary<string,EpbSiaHumanPhysiology> _profiles;
    private readonly IReadOnlyDictionary<string,IReadOnlyList<double>> _persons;
    private readonly IReadOnlyDictionary<string,Iso52016HourlySolverInput> _inputs;
    private IReadOnlyDictionary<string,Iso52016MultizoneZoneSource>? _base;
    private IReadOnlyDictionary<string,PersonHour>? _lastPeople;
    private IReadOnlyDictionary<string,double>? _previous;
    private int _nextHour;
    public Iso52016CoupledHourSettings CoupledSettings {get;}
    public List<IReadOnlyDictionary<string,PersonHour>> AcceptedPeopleByHour {get;}=new();

    public EawIso52016HumanJ2CoupledSource(
        EawIso52016MultizoneTransaction stageJSource,
        VentilationHourlyCouplingAdapter stageJ,
        EawIso52016HourlyMaterialization materialization,
        EawIso7730CouplingSettings humanSettings,
        Iso52016CoupledHourSettings? convergence=null)
    {
        _stageJSource=stageJSource??throw new ArgumentNullException(nameof(stageJSource));
        _stageJ=stageJ??throw new ArgumentNullException(nameof(stageJ));
        _humanSettings=humanSettings??throw new ArgumentNullException(nameof(humanSettings));
        ArgumentNullException.ThrowIfNull(materialization);
        _inputs=materialization.InputsByZoneId;
        if(_stageJ.ClosedLoop is null)
            throw new InvalidOperationException("WP05-R6-HOLD: real Stage J2 humidity network required");
        if(_inputs.Count<2)
            throw new InvalidOperationException("WP05-R6-HOLD: a genuine multizone model is required");
        var n=_inputs.Values.First().Boundary.Count;
        _humanSettings.Validate(_inputs.Keys.ToArray(),n);
        CoupledSettings=convergence??new();CoupledSettings.Validate();
        var profiles=new Dictionary<string,EpbSiaHumanPhysiology>(StringComparer.Ordinal);
        var persons=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);
        foreach(var (id,input) in _inputs)
        {
            var zone=materialization.ResolvedModel.BuildingModel.Zones.Single(z=>z.ZoneId==id);
            var op=materialization.ResolvedModel.OperatingContextByZoneId[id].OperatingProfile;
            if(op.HumanPhysiology is null || op.OccupancyAreaM2PerPerson is not >0 ||
               op.OccupantsDryGainWm2 is null ||
               materialization.OperatingStatesByZoneId[id].Count!=n)
                throw new InvalidOperationException("WP05-R6-HOLD: unsourced SIA person replacement for "+id);
            profiles.Add(id,op.HumanPhysiology);
            var a=materialization.OperatingStatesByZoneId[id]
                .Select(x=>zone.FloorAreaM2/op.OccupancyAreaM2PerPerson!.Value*x.OccupancyFactor).ToArray();
            if(a.Any(x=>!double.IsFinite(x)||x<0))
                throw new InvalidOperationException("WP05-R6-HOLD: invalid zone occupancy");
            persons.Add(id,a);
        }
        _profiles=profiles;_persons=persons;
    }

    public Iso52016MultizoneHourPreview Preview(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        if(hour!=_nextHour || _base is not null)
            throw new InvalidOperationException("WP05-R6-HOLD: noncausal/doubled Stage J2 hour");
        _previous=new Dictionary<string,double>(previousAirCelsius,StringComparer.Ordinal);
        var physical=_stageJSource.Preview(hour,previousAirCelsius);
        physical.Validate(hour,_inputs.Keys.ToArray());
        _base=new Dictionary<string,Iso52016MultizoneZoneSource>(physical.ByZone,StringComparer.Ordinal);
        return Evaluate(hour,previousAirCelsius,previousAirCelsius,previousAirCelsius);
    }
    public Iso52016MultizoneHourPreview PreviewCandidate(int hour,
        IReadOnlyDictionary<string,double> previousAcceptedAirCelsius,
        IReadOnlyDictionary<string,double> provisionalAirCelsius,
        IReadOnlyDictionary<string,double> provisionalMeanRadiantCelsius,int iteration)
    {
        if(hour!=_nextHour || iteration<1 || _base is null || _previous is null ||
           !_previous.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(previousAcceptedAirCelsius.Keys) ||
           _previous.Any(k=>Math.Abs(k.Value-previousAcceptedAirCelsius[k.Key])>1e-12))
            throw new InvalidOperationException("WP05-R6-HOLD: accepted previous-hour state was changed during trial");
        return Evaluate(hour,previousAcceptedAirCelsius,provisionalAirCelsius,provisionalMeanRadiantCelsius);
    }
    private Iso52016MultizoneHourPreview Evaluate(int hour,
        IReadOnlyDictionary<string,double> previous,
        IReadOnlyDictionary<string,double> air,IReadOnlyDictionary<string,double> mrt)
    {
        if(_base is null || _base.Keys.Any(id=>!air.ContainsKey(id)||!mrt.ContainsKey(id)))
            throw new InvalidOperationException("WP05-R6-HOLD: full-zone trial state required");
        Iso52016RuntimeObservation.Emit(hour,0,"human.evaluate.same_hour","human_j2",
            quantity:"zoneCount",value:air.Count,evidence:"PROVISIONAL_AIR_MRT_HUMIDITY");
        var actualAirflow=_stageJSource.PendingHourBoundaries(hour);
        var output=new Dictionary<string,Iso52016MultizoneZoneSource>(StringComparer.Ordinal);
        var people=new Dictionary<string,PersonHour>(StringComparer.Ordinal);
        foreach(var (id,original) in _base)
        {
            var input=_inputs[id];
            var duration=input.Boundary.DurationSeconds[hour]/3600d;
            var pressure=_stageJ.AtmosphericPressurePa(hour,id);
            var ratio=_stageJ.ClosedLoop!.PreviousHumidityRatio[id];
            var nonHuman=_humanSettings.NonHumanMoistureKgHByZone[id][hour];
            EawHumanHeatMoistureFlux human=default!;
            double end=ratio;
            var converged=false;
            for(var k=0;k<_humanSettings.MaximumIterations;k++)
            {
                human=EawIso7730HumanSourceModel.Calculate(air[id],mrt[id],ratio,
                    pressure,_persons[id][hour],_profiles[id],_humanSettings.HumanBodyAreaM2,
                    useContinuousVelocityForNonlinearSolver:true);
                end=_stageJ.PreviewZoneHumidityRatio(hour,id,actualAirflow[id],
                    nonHuman+human.WaterVaporKgH,duration);
                if(Math.Abs(end-ratio)<=_humanSettings.HumidityRatioToleranceKgKg)
                {converged=true;break;}
                ratio+=_humanSettings.Relaxation*(end-ratio);
            }
            if(!converged)
                throw new InvalidOperationException("WP05-R6-HOLD: same-hour J2/person humidity fixed point did not converge: "+id);
            if(!double.IsFinite(human.ConvectiveGainW)||!double.IsFinite(human.RadiantGainW))
                throw new InvalidOperationException("WP05-R6-HOLD: invalid person sensible heat");
            output.Add(id,original with {
                AdditionalConvectiveHeatWatts=original.AdditionalConvectiveHeatWatts+human.ConvectiveGainW,
                AdditionalRadiantHeatWatts=original.AdditionalRadiantHeatWatts+human.RadiantGainW,
                Provenance=original.Provenance+";MODEL:ISO7730:REPLACES_SIA_PEOPLE:"+id
            });
            people.Add(id,new PersonHour(_persons[id][hour],human,end,nonHuman,_profiles[id].IndependentSource));
        }
        _lastPeople=people;
        return new(hour,output);
    }

    public void CommitAcceptedHour(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        if(hour!=_nextHour||_base is null||_lastPeople is null||_previous is null ||
            _previous.Any(x=>!previousAirCelsius.TryGetValue(x.Key,out var t)||Math.Abs(t-x.Value)>1e-12) ||
            !_lastPeople.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(accepted.AirTemperatureCelsius.Keys))
            throw new InvalidOperationException("WP05-R6-HOLD: physical acceptance requires complete converged human/J2 state");
        var final=Evaluate(hour,previousAirCelsius,accepted.AirTemperatureCelsius,
            accepted.MeanRadiantTemperatureCelsius);
        // Re-evaluating the physiological flux at the accepted temperature must
        // agree with the source which actually entered the final thermal solve.
        var last=_lastPeople!;
        foreach(var (id,source) in final.ByZone)
        {
            if(!double.IsFinite(source.AdditionalConvectiveHeatWatts)||
               !double.IsFinite(last[id].EndHumidityRatio))
                throw new InvalidOperationException("WP05-R6-HOLD: invalid final multi-physics receipt");
        }
        var replacement=last.ToDictionary(x=>x.Key,
            x=>x.Value.NonHumanMoistureKgH+x.Value.HeatAndWater.WaterVaporKgH,StringComparer.Ordinal);
        // No other Stage J/AHU owner is allowed to execute this hour; physical
        // source dispatch and Stage-J2 moisture/CO2 commit share the same call.
        _stageJSource.CommitAcceptedHourWithMoisture(hour,previousAirCelsius,accepted,replacement);
        Iso52016RuntimeObservation.Emit(hour,0,"human.commit.confirmed","human_j2",
            quantity:"zones",value:replacement.Count);
        AcceptedPeopleByHour.Add(new Dictionary<string,PersonHour>(last,StringComparer.Ordinal));
        _nextHour++;_base=null;_previous=null;_lastPeople=null;
    }
}
