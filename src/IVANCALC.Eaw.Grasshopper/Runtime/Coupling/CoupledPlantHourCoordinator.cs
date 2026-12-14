using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Narrow structural extraction from Calculate's Stage-J path. Selects the one
/// physically authoritative plant source and checks its accepted calendar.
/// Owns no energy and performs no additional generator dispatch.
/// </summary>
internal sealed class CoupledPlantHourCoordinator
{
    private readonly EawBuildingSystems? _systems;
    private readonly EawIso52016HourlyMaterialization _materialization;
    private readonly VentilationHourlyCouplingAdapter? _stageJ;
    private CrossServiceDeviceHourAdmission? _crossService;
    private bool _allowIndependentHeating;
    private bool _projectGroupMonths;
    internal void EnableGroupCalendarProjection()
    {
        if(Plant is not null||Hydronic is not null||!AhuSourceRegistry.Present(_systems?.PhysicalProfileSources))
            throw new InvalidOperationException("HF3: group projection must be enabled before execution");
        _projectGroupMonths=true;
    }
    internal AcceptedDeviceEnergyTransaction.CalendarProjection CrossServiceCalendarProjection()=>
        (_crossService??throw new InvalidOperationException("HF3: missing accepted cross-service transaction")).AcceptedCalendarProjection();
    public IReadOnlyList<string> CrossServiceHolds=>_crossService?.Holds ?? new[]{"NO_ACTIVE_SOURCE_QUALIFIED_DEVICE_ROSTER"};
    public long CrossServiceAcceptedDeviceHours=>_crossService?.AcceptedReceipts??0;
    public string CrossServiceAuditStamp=>_crossService?.AuditStamp??string.Empty;
    public SameHourPlantSource? Plant {get;private set;}
    public FixedSpeedSingleBranchHydronicHourSource? Hydronic {get;private set;}

    private CoupledPlantHourCoordinator(EawBuildingSystems? systems,
        EawIso52016HourlyMaterialization materialization,
        VentilationHourlyCouplingAdapter? stageJ)
    { _systems=systems; _materialization=materialization; _stageJ=stageJ; }

    // Existing 4C2 source links alone were also used by legacy post-solve
    // research. Explicit global physical wall ownership or native Stage J
    // selects same-hour execution; preserve older projection-only contracts.
    public static bool RequiresSameHourPlant(EawModel model) => AhuSourceRegistry.Present(model.Systems?.PhysicalProfileSources) || model.Systems?.PassiveAhuCoupling==true || model.CanonicalHeating || PhysicalPlantMaterializer.NeedsAutomaticBinding(model) ||
        (model.Systems?.HourlySourceCouplingLinks.Count>0 &&
        (model.Systems.NativeAirNetworks.Count>0 || model.NativeSharedWallLayersByPairId.Count>0));

    public static CoupledPlantHourCoordinator Create(EawBuildingSystems? systems,
        EawIso52016HourlyMaterialization materialization,
        VentilationHourlyCouplingAdapter? stageJ=null)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        if(systems?.HourlySourceCouplingLinks.Count>0 &&
           systems.AhuHeatingCircuitBindings.Count>0)
            throw new InvalidOperationException("WP21-R2B-HOLD: the AHU J5 generator and room-heating plant cannot be separately dispatched without unique heat-source ownership");
        ValidateCrossServiceIdentities(systems);
        return new(systems,materialization,stageJ);
    }

    internal static CoupledPlantHourCoordinator CreateCanonicalHeatingAware(EawBuildingSystems? systems,
        EawIso52016HourlyMaterialization materialization,bool allowIndependent, VentilationHourlyCouplingAdapter? stageJ=null)
    {
        var c=Create(systems,materialization,stageJ);
        c._allowIndependentHeating=allowIndependent;
        return c;
    }

    /// <summary>Reject cross-service identities before ISO's first accepted hour.
    /// Matching Stage5E and physical IDs within the SAME service are legitimate
    /// aliases, but a fan or luminaire cannot also be a pump or generator.</summary>
    private static void ValidateCrossServiceIdentities(EawBuildingSystems? systems)
    {
        if(systems?.HourlySourceCouplingLinks.Count is not >0)return;
        var claims=new Dictionary<string,string>(StringComparer.Ordinal);
        void Claim(string id,string service)
        {
            if(string.IsNullOrWhiteSpace(id))
                throw new InvalidOperationException("WP23-R3-HOLD: blank physical device identity");
            if(claims.TryGetValue(id,out var other) && other!=service)
                throw new InvalidOperationException("WP23-R3-HOLD: cross-service device ID collision: "+id);
            claims[id]=service;
        }
        foreach(var link in systems.HourlySourceCouplingLinks)
        {
            if(link.HeatingSystemIndex<0||link.HeatingSystemIndex>=systems.Heating.Count)
                throw new InvalidOperationException("WP23-R3-HOLD: source link has invalid heating index");
            var generation=systems.Heating[link.HeatingSystemIndex].Data?.ResolvedGenerationPlant;
            if(generation is null)continue; // exact source validator will fail closed
            foreach(var generator in generation.Generators)Claim(generator.Id,"GENERATION");
            if(link.SharedHydraulicNetwork is { } pump)Claim(pump.PumpDeviceId,"DISTRIBUTION");
        }
        foreach(var d in systems.Dhw)
        {
            if(d.Data?.ResolvedHourlyDirectDhw?.Circulation is {} c)Claim(c.PumpId,"DHW_CIRCULATION");
            if(d.Data?.ResolvedHourlyDirectDhw?.IndependentGenerator is {} g)Claim(g.Id,"DHW_GENERATION");
        }
        foreach(var lamp in systems.FrozenLuminaires)Claim(lamp.DeviceId,"LIGHTING");
        foreach(var fan in systems.PhysicalDeviceNodes.Where(x=>x.Owner=="VENTILATION"))
            Claim(fan.DeviceId,"VENTILATION");
    }

    public Func<IIso52016MultizoneHourSource,IIso52016MultizoneHourSource>? Decorator =>
        _systems?.HourlySourceCouplingLinks.Count>0 ? Decorate : null;

    private IIso52016MultizoneHourSource Decorate(IIso52016MultizoneHourSource physical)
    {
        var group=AhuSourceRegistry.Present(_systems?.PhysicalProfileSources);
        if(group&&(!_allowIndependentHeating||_systems is null||_stageJ is null||physical is not EawIso52016MultizoneTransaction||_systems.HourlyC4HydronicBoundaries.Count>0))throw new InvalidOperationException("HF2C-HOLD: group requires canonical Stage J physical owner");
        if(group)_=AhuSourceRegistry.ValidateResolved(_systems!,_materialization.InputsByZoneId.Keys.ToArray());
        if((group||_systems?.PassiveAhuCoupling==true) && physical is EawIso52016MultizoneTransaction causal)
            physical=new PassiveAhu.CausalPreview(causal);
        var inner=physical as IIso52016IterativeMultizoneHourSource ??
            throw new InvalidOperationException("WP21-R2C-HOLD: same-hour hydronics requires iterative native ISO source");
        _crossService=new CrossServiceDeviceHourAdmission(_systems!,_materialization,
            _stageJ,inner as EawIso52016GlobalNativeControls);
        if(_systems!.HourlyC4HydronicBoundaries.Count>0)
            return Hydronic=new FixedSpeedSingleBranchHydronicHourSource(inner,_systems,_materialization,
                _crossService);
        Plant=new SameHourPlantSource(inner,_systems,_materialization,
            _crossService,_allowIndependentHeating,group);
        if(_projectGroupMonths)
        {
            var first=_materialization.InputsByZoneId.Values.First();
            var months=first.Boundary.MonthIndexOneBased??throw new InvalidOperationException("HF3: missing source-owned month calendar");
            if(_materialization.InputsByZoneId.Values.Any(x=>x.InitializationHours!=first.InitializationHours||x.AnnualHours!=first.AnnualHours||
                x.Boundary.MonthIndexOneBased is null||!x.Boundary.MonthIndexOneBased.SequenceEqual(months)))
                throw new InvalidOperationException("HF3: inconsistent zone month calendar");
            Plant.Ownership.EnableCalendarProjection(first.InitializationHours,months);
            _crossService.EnableCalendarProjection(first.InitializationHours,months);
        }
        return Plant;
    }

    public void VerifyAcceptedCalendar(int initializationHours,int annualHours)
    {
        var count=initializationHours+annualHours;
        if(Plant is not null)
        {
            if(Plant.AcceptedHours.Count!=count*_systems!.HourlySourceCouplingLinks.Count)
                throw new InvalidOperationException("WP21-R2B-HOLD: physical generator did not commit each prepared ISO hour exactly once");
            Plant.Ownership.RequireComplete();
            _crossService?.RequireComplete();
        }
        if(Hydronic is not null)
        {
            if(Hydronic.AcceptedHours.Count!=count*_systems!.HourlySourceCouplingLinks.Count)
                throw new InvalidOperationException("WP21-R2C-HOLD: missing physical hydronic accepted hour");
            Hydronic.Ownership.RequireComplete();
            _crossService?.RequireComplete();
        }
    }
}
