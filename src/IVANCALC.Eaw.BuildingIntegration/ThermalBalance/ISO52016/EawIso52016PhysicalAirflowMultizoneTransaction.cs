using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// R4: pre-authored EN 16798-7 actual pressure/mass-flow source for EVERY zone
/// and prepared hour. Solved causally from accepted previous-hour temperatures,
/// not from design ventilation requirement. Same mechanism as legacy per-zone
/// Calculate, but a complete set of receipts reaches one monolithic matrix
/// BEFORE any zone state is accepted.
/// </summary>
public sealed class EawIso52016PhysicalAirflowMultizoneTransaction : IIso52016MultizoneHourSource
{
    private readonly EawIso52016HourlyMaterialization _materialization;
    private readonly IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Method1Expanded.Input>> _source;
    private readonly IReadOnlyDictionary<string,Iso52016HourlySolverInput> _inputs;
    private readonly Dictionary<string,List<En16798Part7Iso52016Coupling.HourBoundary>> _executed=new(StringComparer.Ordinal);
    private IReadOnlyDictionary<string,En16798Part7Iso52016Coupling.HourBoundary>? _pending;
    private int _next;
    public IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>> AcceptedAirflow =>
        _executed.ToDictionary(x=>x.Key,x=>(IReadOnlyList<En16798Part7Iso52016Coupling.HourBoundary>)x.Value.AsReadOnly(),StringComparer.Ordinal);

    public EawIso52016PhysicalAirflowMultizoneTransaction(
        EawIso52016HourlyMaterialization materialization,
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Method1Expanded.Input>> source)
    {
        _materialization=materialization??throw new ArgumentNullException(nameof(materialization));
        _source=source??throw new ArgumentNullException(nameof(source));
        if(!materialization.IsReady)throw new InvalidOperationException("WP05-R4-HOLD: unready frozen model");
        _inputs=materialization.InputsByZoneId;
        var first=_inputs.Values.First();
        En16798Part7Iso52016Coupling.ValidateYear(source,_inputs.Keys.ToArray(),first.Boundary.Count,
            _inputs.ToDictionary(x=>x.Key,x=>x.Value.Boundary.OutdoorAirTemperatureCelsius,StringComparer.Ordinal));
    }

    public Iso52016MultizoneHourPreview Preview(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        if(hour!=_next || _pending is not null)
            throw new InvalidOperationException("WP05-R4-HOLD: non-causal/double EN16798-7 preview");
        var receipts=new Dictionary<string,En16798Part7Iso52016Coupling.HourBoundary>(StringComparer.Ordinal);
        var zones=new Dictionary<string,Iso52016MultizoneZoneSource>(StringComparer.Ordinal);
        foreach(var (zone,input) in _inputs)
        {
            var b=input.Boundary;
            var path=_source[zone][hour];
            var system=_materialization.ResolvedModel.SystemOwnership.ByZoneId[zone];
            var mechanicalMass=path.PrescribedPaths.Where(x=>
                x.Category==En16798Part7Method1Expanded.PathCategory.MechanicalSupply)
                .Sum(x=>x.SignedMassKgH);
            if(mechanicalMass>1e-9 && !system.MechanicalVentilationInstalled)
                throw new InvalidOperationException("WP05-R4-HOLD: unowned mechanical inflow "+zone);
            var exterior=b.OutdoorAirTemperatureCelsius[hour];
            var density=En16798Part7Method1Expanded.AirDensity(exterior+273.15,
                path.ReferenceOutdoorTemperatureK,path.ReferenceDensityKgM3);
            var mechanicalFlow=mechanicalMass/density/3600;
            var supply=EawHourlyVentilationRuntimeController.ResolveSupplyTemperature(system,exterior,
                previousAirCelsius[zone],b.HeatingSetpointCelsius[hour],
                b.CoolingSetpointCelsius[hour],mechanicalFlow).SupplyAirTemperatureCelsius;
            // Source frames use the prepared ISO index; the EN7 operator uses
            // calendar-year hours. Preserve sequence by the accepted list index,
            // matching the existing ordinary hourly and Stage J mappings.
            var yearHour=(hour-input.InitializationHours+input.AnnualHours)%input.AnnualHours;
            var actual=En16798Part7Iso52016Coupling.SolveHour(path with {Hour=yearHour},previousAirCelsius[zone],exterior,supply);
            receipts.Add(zone,actual);
            zones.Add(zone,new Iso52016MultizoneZoneSource(actual.EquivalentHWattsPerKelvin,
                actual.EquivalentSupplyTemperatureC,0,0,"MODEL:EN16798-7:SOURCE_EXACT_PRESSURE:"+zone));
        }
        _pending=receipts;
        return new(hour,zones);
    }

    public void CommitAcceptedHour(int hour,
        IReadOnlyDictionary<string,double> previousAirCelsius,
        Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        if(hour!=_next || _pending is null)
            throw new InvalidOperationException("WP05-R4-HOLD: physical EN16798-7 commit without preview");
        foreach(var (z,r) in _pending)
        {
            if(!_executed.TryGetValue(z,out var list))_executed[z]=list=new();
            list.Add(r);
        }
        _next++;_pending=null;
    }
}
