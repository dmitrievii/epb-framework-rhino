using IVANCALC.Epb.Core;
using System.Collections.ObjectModel;
using System.Text.Json;

namespace IVANCALC.Eaw.BuildingIntegration;

/// <summary>
/// Physically sourced Stage-J mechanical ventilation owner for the SAME ISO 52016
/// step that receives EN 16798-7 pressure/leakage flows. It substitutes ONLY
/// mechanical paths; all exterior leakage, windows, wind and pressure inputs
/// remain independently sourced from the EN 16798-7 boundary.
/// Initialisation steps replay the end of the declared annual demand year.
/// Fan electricity is a read-only physical device receipt and is NOT posted
/// to H5057/H5050. No AHU thermal/latent or CO2 controller closure is claimed.
/// </summary>
public sealed class VentilationHourlyCouplingAdapter
{
    private static void Hold(bool ok, string message)
    { if(!ok) throw new InvalidOperationException("EN16798-STAGE-J HOLD: " + message); }

    public sealed record Receipt(int PreparedStep, int YearHour,
        IReadOnlyDictionary<string,En16798Part51AirNetwork.Result> ByAhu,
        double FanElectricKwh, double MaxContinuityResidualM3H);

    private readonly IReadOnlyDictionary<string,En16798Part51AirNetwork.FrozenNetwork> _networks;
    private readonly IReadOnlyDictionary<string,IReadOnlyList<En16798Part51AirNetwork.Demand>> _demands;
    private readonly IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Method1Expanded.Input>> _exterior;
    private readonly IReadOnlyDictionary<string,string> _zoneOwners;
    private readonly int _initialisationHours, _annualHours;
    private readonly En16798Part51ClosedLoop? _closedLoop;
    private readonly ZoneLatentSurfaceCoupling? _latent;
    private readonly Dictionary<int,IReadOnlyDictionary<string,En16798Part51ClosedLoop.SupplyState>> _supplyByStep=new();
    private readonly Dictionary<string,En16798Part51AirNetwork.Result> _operatingPointCache = new(StringComparer.Ordinal);
    private readonly Dictionary<int,Receipt> _pending = new();
    private AcceptedReceiptBuffer<Receipt> _completed=new();
    private bool _diskHistory;

    public VentilationHourlyCouplingAdapter(
        IReadOnlyList<En16798Part51AirNetwork.FrozenNetwork> networks,
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part51AirNetwork.Demand>> demands,
        IReadOnlyDictionary<string,IReadOnlyList<En16798Part7Method1Expanded.Input>> exteriorByZone,
        IReadOnlyCollection<string> isoZoneIds, int initialisationHours, int annualHours,
        En16798Part51ClosedLoop? closedLoop=null,
        ZoneLatentSurfaceCoupling? zoneLatent=null)
    {
        ArgumentNullException.ThrowIfNull(networks);
        ArgumentNullException.ThrowIfNull(demands);
        ArgumentNullException.ThrowIfNull(exteriorByZone);
        ArgumentNullException.ThrowIfNull(isoZoneIds);
        Hold(networks.Count>0,"no frozen networks");
        Hold(annualHours is 8760 or 8784 && initialisationHours>=0,"invalid ISO climate axis");
        _initialisationHours=initialisationHours;_annualHours=annualHours;
        _closedLoop=closedLoop;_latent=zoneLatent;
        Hold(_latent is null || _closedLoop is not null,
            "latent phase-change needs the SAME executed AHU/CO2/humidity state");
        _closedLoop?.BindNetworks(networks);
        _networks=networks.ToDictionary(n=>n.AhuId,StringComparer.Ordinal);
        Hold(_networks.Count==networks.Count,"duplicate AHU identity");
        foreach(var n in networks)En16798Part51AirNetwork.Validate(n);
        _demands=demands;_exterior=exteriorByZone;
        Hold(demands.Count==networks.Count && networks.All(n=>demands.ContainsKey(n.AhuId)),
            "one complete sourced demand schedule required per AHU");
        var owner=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var n in networks)
        {
            var list=demands[n.AhuId] ?? throw new InvalidOperationException("EN16798-STAGE-J HOLD: null AHU demand list");
            Hold(list.Count==annualHours,"annual AHU demand series missing: "+n.AhuId);
            var zones=n.Nodes.Where(x=>x.Kind==En16798Part51AirNetwork.NodeKind.Zone).ToArray();
            foreach(var z in zones)
                Hold(owner.TryAdd(z.ZoneId!,n.AhuId),"multiple AHU owners for zone: "+z.ZoneId);
            var expectedZones=zones.Select(z=>z.ZoneId!).ToHashSet(StringComparer.Ordinal);
            var actualZones=new HashSet<string>(StringComparer.Ordinal);
            for(int i=0;i<annualHours;i++)
            {
                var row=list[i];actualZones.Clear();
                if(row.ZoneMinimumSupplyM3H is not null)actualZones.UnionWith(row.ZoneMinimumSupplyM3H.Keys);
                if(!(row.Hour==i&&row.Scenario is "SITE" or "REFERENCE" &&
                    row.ZoneMinimumSupplyM3H is not null&&actualZones.SetEquals(expectedZones)))
                    Hold(false,"invalid AHU demand calendar or zone scope: "+n.AhuId+":"+i);
            }
            Hold(list.All(x=>x.Scenario==list[0].Scenario),"mixed AHU climate scenario");
        }
        _zoneOwners=owner;
        Hold(owner.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(isoZoneIds),
            "native Stage J must own all ISO zones without a second mechanical airflow provider");
        Hold(exteriorByZone.Count==owner.Count && owner.Keys.All(exteriorByZone.ContainsKey),
            "independent EN16798-7 exterior pressure sources required for all ISO zones");
        foreach(var (zone, series) in exteriorByZone)
        {
            Hold(series.Count==annualHours+initialisationHours,
                "ISO prepared exterior pressure series missing: "+zone);
            for(int step=0;step<series.Count;step++)
            {
                var e=series[step];
                if(!(e.ZoneId==zone&&e.Hour==step && e.Scenario==demands[owner[zone]][0].Scenario))
                    Hold(false,"exterior source scenario/hour identity mismatch: "+zone+":"+step);
                if(!(e.PrescribedPaths is not null &&
                    e.PrescribedPaths.All(p=>p.Category is not (En16798Part7Method1Expanded.PathCategory.MechanicalSupply or
                        En16798Part7Method1Expanded.PathCategory.MechanicalExtract) || Math.Abs(p.SignedMassKgH)<1e-9)))
                    Hold(false,"competing externally prescribed mechanical flow: "+zone+":"+step);
            }
        }
    }

    /// <summary>Called once at the start of each ISO thermal hour, with the
    /// PREVIOUS calculated zone temperatures, never a future thermal state.</summary>
    public IReadOnlyDictionary<string,En16798Part7Method1Expanded.Input> ResolveHour(
        int step, IReadOnlyDictionary<string,double> previousAirC, double durationHours)
    {
        Hold(step==_completed.Count && !_pending.ContainsKey(step),
            "hourly network dispatcher must execute in causal sequence");
        Hold(previousAirC.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(_zoneOwners.Keys),
            "missing prior ISO zone temperature");
        Hold(double.IsFinite(durationHours)&&durationHours>0,"ISO hour duration invalid");
        var yearHour=(step-_initialisationHours+_annualHours)%_annualHours;
        var commanded=_closedLoop?.RequiredOutdoorFractions(step);
        _latent?.PrepareHour(step,durationHours);
        var solved=new Dictionary<string,En16798Part51AirNetwork.Result>(StringComparer.Ordinal);
        foreach(var (ahu,network) in _networks)
        {
            var demand=_demands[ahu][yearHour];
            var night=false;
            Hold(demand.VavAvailability is null||demand.PhysicalVav is not null,"VAV availability without physical controller");
            if(_closedLoop is not null&&demand.PhysicalVav is null)(demand,night)=_closedLoop.ResolvePhysicalNight(yearHour,ahu,demand,previousAirC);
            if(commanded is not null)
                demand=demand with {RequiredOutdoorFraction=Math.Max(demand.RequiredOutdoorFraction,commanded[ahu])};
            if(demand.PhysicalVav is not null)
            {
                Hold(_closedLoop is not null,"physical VAV requires accepted J2 humidity state and exclusive control");
                demand=AhuVavControl.Resolve(demand,previousAirC,_closedLoop!.PreviousHumidityRatio);
            }
            if(_closedLoop is not null&&demand.PhysicalVav is not null)(demand,night)=_closedLoop.ResolvePhysicalNight(yearHour,ahu,demand,previousAirC);
            Hold(Math.Abs(demand.DurationHours-durationHours)<1e-10,"fan-electricity duration differs from ISO thermal step");
            // An identical load/control state has exactly the same nonlinear
            // pressure root and fan power. Share that physical root without
            // creating a second solver or retaining the previous hour number.
            var key=ahu+":"+demand.FixedCavCalendar+":"+JsonSerializer.Serialize(demand with { Hour=0 });
            En16798Part51AirNetwork.Result actual;
            if(demand.PhysicalVav is not null)
                actual=AhuVavControl.OperatingPoint(network,demand);
            else if(!_operatingPointCache.TryGetValue(key,out actual!))
            {
                actual=demand.FixedCavCalendar?CavCalendar.ResolveOperatingPoint(network,demand):En16798Part51AirNetwork.Dispatch(network,demand);
                _operatingPointCache.Add(key,actual);
            }
            actual=actual with {Hour=yearHour,PhysicalNightPurge=night};
            Hold(actual.Hour==yearHour&&actual.AhuId==ahu,"network operating-point provenance mismatch");
            solved.Add(ahu,actual);
        }
        if(_closedLoop is not null)
            _supplyByStep.Add(step,_closedLoop.PrepareHour(step,previousAirC,solved,commanded!,durationHours));
        var source=new Dictionary<string,En16798Part7Method1Expanded.Input>(StringComparer.Ordinal);
        foreach(var (zone,ahu) in _zoneOwners)
        {
            var frame=_exterior[zone][step];
            var network=_networks[ahu];var actual=solved[ahu];
            var zoneNode=network.Nodes.Single(n=>n.Kind==En16798Part51AirNetwork.NodeKind.Zone&&n.ZoneId==zone);
            var supply=network.Ducts.Where(d=>d.Kind==En16798Part51AirNetwork.PathKind.TerminalVav&&d.To==zoneNode.Id)
                .Sum(d=>Math.Max(0,actual.Flow(d.Id)));
            var extract=network.Ducts.Where(d=>d.Kind==En16798Part51AirNetwork.PathKind.Return&&d.From==zoneNode.Id)
                .Sum(d=>Math.Max(0,actual.Flow(d.Id)));
            Hold((supply>0&&extract>0)||(supply==0&&extract==0&&((_demands[ahu][yearHour].FixedCavCalendar&&_demands[ahu][yearHour].ZoneMinimumSupplyM3H[zone]==0)||_demands[ahu][yearHour].VavAvailability?.GetValueOrDefault(zone)==false)),"unsupported zero-flow mechanical zone: "+zone);
            // EN16798-7 carries actual mass. The Stage J duct graph currently
            // assumes constant density; map flow using its frozen reference density
            // to the independently sourced exterior model, without adding airflow.
            var mechanical=new []
            {
                new En16798Part7Method1Expanded.MechanicalPath(
                    "STAGEJ:"+ahu+":"+zone+":SUPPLY",
                    En16798Part7Method1Expanded.PathCategory.MechanicalSupply,
                    supply*frame.ReferenceDensityKgM3,"MODEL:STAGEJ:NETWORK:"+ahu),
                new En16798Part7Method1Expanded.MechanicalPath(
                    "STAGEJ:"+ahu+":"+zone+":EXTRACT",
                    En16798Part7Method1Expanded.PathCategory.MechanicalExtract,
                    -extract*frame.ReferenceDensityKgM3,"MODEL:STAGEJ:NETWORK:"+ahu)
            };
            // CO2 transport requires absolute dry-air closure near zero flow. Tighten the
            // existing pressure root, never relax the transport residual or invent airflow.
            if(_demands[ahu][yearHour].FixedCavCalendar||_demands[ahu][yearHour].PhysicalVav is not null)frame=frame with {MassToleranceKgH=Math.Min(frame.MassToleranceKgH,1e-6),PressureTolerancePa=Math.Min(frame.PressureTolerancePa,1e-14)};
            source[zone]=frame with {PrescribedPaths=frame.PrescribedPaths
                .Where(p=>p.Category is not (En16798Part7Method1Expanded.PathCategory.MechanicalSupply or
                    En16798Part7Method1Expanded.PathCategory.MechanicalExtract))
                .Concat(mechanical).ToArray()};
        }
        var entry=new Receipt(step,yearHour,new ReadOnlyDictionary<string,En16798Part51AirNetwork.Result>(solved),
            solved.Values.Sum(x=>x.TotalFanElectricKwh),solved.Values.Max(x=>x.MaximumContinuityResidualM3H));
        _pending.Add(step,entry);
        return source;
    }

    /// <summary>Called only AFTER the same ISO hour has executed EN 16798-7.
    /// No energy posting. A mismatch is fatal, never silently corrected.</summary>
    public void ConfirmHour(int step,IReadOnlyDictionary<string,En16798Part7Iso52016Coupling.HourBoundary> executed,
        IReadOnlyDictionary<string,double>? previousAirC=null, double durationHours=1,
        IReadOnlyDictionary<string,double>? executedAirC=null,
        IReadOnlyDictionary<string,double>? replacementZoneMoistureGenerationKgH=null,
        IReadOnlyDictionary<string,double>? fanCoilCondensateKg=null)
    {
        Hold(fanCoilCondensateKg is null||_closedLoop is not null&&_latent is null&&replacementZoneMoistureGenerationKgH is null,
            "fan coil condensate requires Stage J2; joint surface/people iteration not yet admitted");
        Hold(replacementZoneMoistureGenerationKgH is null || _closedLoop is not null,
            "dynamic people moisture requires the executed Stage J2 humidity owner");
        Hold(_pending.TryGetValue(step,out var receipt),"no matching pressure-network hour");
        Hold(executed.Count==_zoneOwners.Count,"incomplete executed zone airflow");
        foreach(var (zone,ahu) in _zoneOwners)
        {
            Hold(executed.TryGetValue(zone,out var b),"missing executed ISO/EN7 zone");
            var net=_networks[ahu];var actual=receipt!.ByAhu[ahu];
            var node=net.Nodes.Single(x=>x.Kind==En16798Part51AirNetwork.NodeKind.Zone&&x.ZoneId==zone);
            var expectedSupply=net.Ducts.Where(d=>d.Kind==En16798Part51AirNetwork.PathKind.TerminalVav&&d.To==node.Id)
                .Sum(d=>Math.Max(0,actual.Flow(d.Id)));
            var expectedReturn=net.Ducts.Where(d=>d.Kind==En16798Part51AirNetwork.PathKind.Return&&d.From==node.Id)
                .Sum(d=>Math.Max(0,actual.Flow(d.Id)));
            var baseInput=_exterior[zone][step];
            var expectedSupplyKgH=expectedSupply*baseInput.ReferenceDensityKgM3;
            var expectedExtractKgH=expectedReturn*baseInput.ReferenceDensityKgM3;
            var kgSupply=b!.Airflow.Receipts.Where(x=>x.Category==En16798Part7Method1Expanded.PathCategory.MechanicalSupply)
                .Sum(x=>Math.Max(0,x.SignedMassKgH));
            var kgExtract=b.Airflow.Receipts.Where(x=>x.Category==En16798Part7Method1Expanded.PathCategory.MechanicalExtract)
                .Sum(x=>Math.Max(0,-x.SignedMassKgH));
            Hold(Math.Abs(kgSupply-expectedSupplyKgH)<=1e-6*Math.Max(1,expectedSupplyKgH)&&
                Math.Abs(kgExtract-expectedExtractKgH)<=1e-6*Math.Max(1,expectedExtractKgH),
                "executed ISO mechanical mass differs from Stage J fan pressure graph: "+zone);
        }
        if(_closedLoop is not null)
        {
            Hold(previousAirC is not null&&executedAirC is not null,
                "previous/current ISO zone-temperature states required for closed loop");
            var signedVapor=_latent?.Pending(step).ToDictionary(x=>x.Key,x=>x.Value.SignedWaterToVaporKg,StringComparer.Ordinal);
            _closedLoop.ConfirmHour(step,receipt!.ByAhu,executed,previousAirC!,durationHours,executedAirC!,signedVapor,replacementZoneMoistureGenerationKgH,_latent?.Pending(step),fanCoilCondensateKg);
        }
        _latent?.ConfirmHour(step);
        _pending.Remove(step);_completed.Add(receipt!);
        if(_diskHistory)_supplyByStep.Remove(step);
    }

    public double PreviousFanCoilZoneHumidityRatio(string zone)
    {
        Hold(_closedLoop is not null&&_latent is null,"fan coil requires exclusive Stage J2 vapor owner");
        return _closedLoop!.PreviousHumidityRatio[zone];
    }
    public double PreviewFanCoilHumidityRatio(int step,string zone,En16798Part7Iso52016Coupling.HourBoundary executed,double hours,double condensateKg)
    {
        Hold(_closedLoop is not null&&_latent is null,"fan coil requires exclusive Stage J2 vapor owner");
        return _closedLoop!.PreviewFanCoilHumidityRatio(step,zone,executed,hours,condensateKg);
    }

    public double AtmosphericPressurePa(int step,string zone)
    {
        Hold(_closedLoop is not null,"dynamic person humidity needs Stage J2 source pressure");
        return _closedLoop!.SourceAtmosphericPressurePa(step,zone);
    }

    /// <summary>Preview humidity without committing network, CO2, AHU, surface or zone states.</summary>
    public double PreviewZoneHumidityRatio(int step,string zone,
        En16798Part7Iso52016Coupling.HourBoundary executed,
        double totalZoneMoistureKgH,double durationHours)
    {
        Hold(_closedLoop is not null,"ISO 7730 dynamic humidity requires Stage J2");
        var signedSurface=_latent is null?0d:_latent.Pending(step)[zone].SignedWaterToVaporKg;
        return _closedLoop!.PreviewZoneHumidityRatio(step,zone,executed,
            totalZoneMoistureKgH,durationHours,signedSurface);
    }

    /// <summary>Independently verified surface phase change is applied once to
    /// the SAME ISO thermal step, not as fictitious fan/coil electricity.</summary>
    public bool HasZoneLatentSurfacePhysics=>_latent is not null;
    public bool HasPredictiveSurfacePhysics=>_latent?.IsPredictive==true;
    public void ValidatePredictiveSurfaceGeometry(IReadOnlyDictionary<string,IReadOnlyDictionary<string,double>> geometry)=>_latent?.ValidateGeometry(geometry);
    public bool RefinePredictiveSurfaces(int step,IReadOnlyDictionary<string,double> temperatures,IReadOnlyDictionary<string,En16798Part7Iso52016Coupling.HourBoundary> executed,IReadOnlyDictionary<string,double>? airC=null)
        =>_latent!.Refine(step,1,temperatures,z=>_closedLoop!.PredictiveSurfaceHumidityBoundary(step,z,executed[z],1),airC);
    public IReadOnlyDictionary<string,double>? LocalSurfaceHeatWatts(int step,string zone)=>_latent?.Pending(step)[zone].LocalSurfaces?.ToDictionary(r=>r.SurfaceId,r=>r.HeatToSurfaceWatts,StringComparer.Ordinal);
    public double PhysicalSurfaceWaterToVaporKg(int step,string zone)=>_latent is null?0:_latent.Pending(step)[zone].SignedWaterToVaporKg;
    public double PhysicalLatentConvectiveWatts(int step,string zone)=>
        _latent is null?0:_latent.Pending(step)[zone].ConvectiveWatts;
    public double PhysicalLatentRadiantWatts(int step,string zone)=>
        _latent is null?0:_latent.Pending(step)[zone].RadiantWatts;
    public IReadOnlyDictionary<string,En16798Part51ClosedLoop.DryCoilBoundary> DryCoilBoundaries(int step,double hours) => _closedLoop!.DryCoilBoundaries(step,_pending[step].ByAhu,hours);
    public void ApplyMoistTreatment(int step,IReadOnlyDictionary<string,En16798Part51ClosedLoop.SupplyState> states) => _supplyByStep[step]=_closedLoop!.ApplyMoistTreatment(step,states);
    public void ApplyDryCoils(int step,IReadOnlyDictionary<string,En16798Part51ClosedLoop.DryCoilBoundary> baseline,IReadOnlyDictionary<string,double> signedKwh) => _supplyByStep[step]=_closedLoop!.ApplyDryCoils(step,baseline,signedKwh);
    public double? PhysicalSupplyTemperatureC(int step,string zone)
    {
        if(_closedLoop is null)return null;
        if(!_zoneOwners.TryGetValue(zone,out var ahu))throw new InvalidOperationException("EN16798-STAGE-J HOLD: unknown ISO zone");
        if(_diskHistory&&step>=0&&step<_closedLoop.Completed.Count)return _closedLoop.Completed[step].SupplyByAhu[ahu].SupplyC;
        if(!_supplyByStep.TryGetValue(step,out var supply))
            throw new InvalidOperationException("EN16798-STAGE-J HOLD: unresolved AHU supply state for ISO zone");
        return supply[ahu].SupplyC;
    }
    /// <summary>Read-only uncommitted purchased fan electricity from the ONE
    /// already dispatched native pressure network. Key equals J2's accepted
    /// physical fan identity (AHU ID + "|" + fan graph ID). This method never
    /// advances CO2, humidity, fan dispatch or the physical accepted clock.</summary>
    public IReadOnlyCollection<string> FrozenFanPhysicalIds => _networks
        .SelectMany(x=>x.Value.Fans.Select(f=>x.Key+"|"+f.Id))
        .OrderBy(x=>x,StringComparer.Ordinal).ToArray();

    public double PendingRecoveryDefrostElectricityKwh(int step,string ahu)
    {
        Hold(_pending.ContainsKey(step),"defrost purchase requested without pending physical network hour");
        return _supplyByStep[step][ahu].DefrostElectricKwh;
    }
    public double PendingAtomizationPumpElectricityKwh(int step,string ahu)
    {
        Hold(_pending.ContainsKey(step),"atomization purchase requested without pending physical network hour");
        return _supplyByStep[step][ahu].AtomizationPump?.ElectricKwh??0;
    }
    public double PendingSequentialHumidifierElectricityKwh(int step,string ahu)
    {
        var v=_supplyByStep[step][ahu];
        return v.HumidifierAfterHeating&&v.ExecutedSteam==true?v.HumidifierWaterKg*(En16798Part51SharedAhu.SteamEnthalpy-En16798Part51SharedAhu.LiquidEnthalpy(v.HumidifierFeedWaterCelsius!.Value)):0;
    }
    public IReadOnlyDictionary<string,double> PendingFanDeviceElectricityKwh(int step)
    {
        Hold(_pending.TryGetValue(step,out var receipt),
            "fan purchase requested without a pending physical network hour");
        var purchases=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var (ahu,working) in receipt!.ByAhu)
        {
            var graph=_networks[ahu];
            double total=0;
            foreach(var fan in graph.Fans)
            {
                var paths=working.Paths.Where(x=>x.Id==fan.Id).ToArray();
                Hold(working.CalendarOff?paths.Length==0:paths.Length==1,"one physical fan path required for active fan " + ahu+"|"+fan.Id);
                var kwh=working.CalendarOff?0:paths[0].ElectricKwh;
                Hold(double.IsFinite(kwh)&&kwh>=0,"invalid pending fan electricity");
                Hold(purchases.TryAdd(ahu+"|"+fan.Id,kwh),"duplicate fan purchase identity");
                total+=kwh;
            }
            Hold(Math.Abs(total-working.TotalFanElectricKwh)<=1e-8*Math.Max(1,Math.Abs(total)),
                "pending fan device electricity does not close against native network");
        }
        Hold(purchases.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(FrozenFanPhysicalIds),
            "pending fan device roster does not equal frozen network");
        return new ReadOnlyDictionary<string,double>(purchases);
    }

    public En16798Part51ClosedLoop? ClosedLoop=>_closedLoop;
    public void UseAcceptedEvidenceArchive(AcceptedEvidenceArchive archive)
    {
        if(_completed.Count!=0)throw new InvalidOperationException("E4E2B: controller history must be fresh");
        _completed=new(archive);
        _closedLoop?.UseAcceptedEvidenceArchive(archive);
        _diskHistory=true;
    }
    public IReadOnlyList<Receipt> Completed => _completed.AsReadOnly();
    public double AnnualFanElectricKwh => _completed.Where(x=>x.PreparedStep>=_initialisationHours).Sum(x=>x.FanElectricKwh);
    public int CompletedAnnualHours => _completed.Count(x=>x.PreparedStep>=_initialisationHours);
}
