using F=IVANCALC.Eaw.Grasshopper.Runtime.FanCoil;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Pure same-hour adapter for the existing physical FC/chiller operator. The first
/// thermal trial discovers demand, the second freezes coincident peak reservations, and the
/// final settlement uses ONLY the sensible load actually accepted by ISO. No state or purchase
/// is committed by this adapter; the owning global plant transaction must do that once.</summary>
public sealed class FanCoilAcceptedDelivery
{
    public sealed record Boundary(double AirC,double HumidityRatio,double PressurePa,double AvailableCoolingWatts);
    private readonly int _hour;
    private readonly FanCoilAuthoring.Group _group;
    private readonly CoolingCoil.Receipt? _ahu;
    private readonly IReadOnlyList<CoolingCoil.Receipt>? _ahus;
    private readonly F.AhuGroupBudget? _ahuGroupBudget;
    private readonly Dictionary<string,Boundary> _boundary;
    private readonly Dictionary<string,double> _discovery;
    private IReadOnlyDictionary<string,double>? _reservations;
    private IReadOnlyDictionary<string,double>? _caps;
    private IReadOnlyDictionary<string,double>? _requests;
    private const double EnergyTolerance=1e-8;
    private static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException("HF7-HF2B-HF2-HOLD: "+why);}
    public FanCoilAcceptedDelivery(int hour,FanCoilAuthoring.Group group,
        IReadOnlyDictionary<string,Boundary> boundaries,CoolingCoil.Receipt? ahu)
        :this(hour,group,boundaries,ahu,null){}
    public static FanCoilAcceptedDelivery ForGroup(int hour,FanCoilAuthoring.Group group,IReadOnlyDictionary<string,Boundary> boundaries,IReadOnlyList<CoolingCoil.Receipt> ahus)
        =>new(hour,group,boundaries,null,ahus);
    private FanCoilAcceptedDelivery(int hour,FanCoilAuthoring.Group group,IReadOnlyDictionary<string,Boundary> boundaries,CoolingCoil.Receipt? ahu,IReadOnlyList<CoolingCoil.Receipt>? ahus)
    {
        Require(hour>=0&&group.Terminals.Count>0&&double.IsFinite(group.NominalKw)&&group.NominalKw>0&&double.IsFinite(group.Eer)&&group.Eer>0&&!string.IsNullOrWhiteSpace(group.BuildingId),"invalid source or calendar");
        Require(group.Terminals.Select(t=>t.ZoneId).Distinct(StringComparer.Ordinal).Count()==group.Terminals.Count&&boundaries.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(group.Terminals.Select(t=>t.ZoneId)),"exact terminal boundary roster required");
        _hour=hour;_group=group with{Terminals=Array.AsReadOnly(group.Terminals.OrderBy(t=>t.ZoneId,StringComparer.Ordinal).ToArray())};_ahu=ahu;_ahus=ahus?.ToArray();_ahuGroupBudget=_ahus is null?null:F.ResolveAhuGroupBudget(group.GeneratorId,group.NominalKw,_ahus);_boundary=new(boundaries,StringComparer.Ordinal);
        Require(_boundary.Values.All(b=>double.IsFinite(b.AvailableCoolingWatts)&&b.AvailableCoolingWatts>=0),"invalid zone capacity");
        // Reuse the existing dispatcher to validate identity, AHU ownership and the common budget.
        _=Dispatch(_group.Terminals.Select(t=>(t,Request(t,0))).ToArray());
        // The discovery solve is not an executable load. Use a gross upper bound; evaluate wet/dry contact only for an actual cooling request.
        _discovery=_group.Terminals.ToDictionary(t=>t.ZoneId,t=>Math.Min(_boundary[t.ZoneId].AvailableCoolingWatts,1000*Math.Min(t.RatedCoolingKw,RemainingKw)),StringComparer.Ordinal);
    }
    private double RemainingKw=>_ahuGroupBudget?.RemainingKw??_ahu?.RemainingGeneratorKw??_group.NominalKw;
    private F.SharedReceipt Dispatch(IReadOnlyList<(F.Definition Terminal,F.Demand Request)> requests)=>_ahus is null?F.Dispatch(_hour,_group.GeneratorId,_group.NominalKw,_group.Eer,_ahu,requests):F.DispatchGroup(_hour,_group.GeneratorId,_group.NominalKw,_group.Eer,_ahus,requests);
    private F.Demand Request(F.Definition t,double kwh)
    {var b=_boundary[t.ZoneId];return new(b.AirC,b.HumidityRatio,b.PressurePa,kwh,0);}
    public IReadOnlyDictionary<string,double> DiscoveryCapsWatts=>new System.Collections.ObjectModel.ReadOnlyDictionary<string,double>(_discovery);
    public IReadOnlyDictionary<string,double> CoolingCapsWatts=>_caps??DiscoveryCapsWatts;
    public bool IsAllocated=>_caps is not null;
    public void Allocate(IReadOnlyDictionary<string,double> provisionalHvacWatts)
    {
        Require(!IsAllocated,"cannot reallocate accepted-hour reservation");
        var req=_group.Terminals.ToDictionary(t=>t.ZoneId,t=>Cooling(provisionalHvacWatts,t.ZoneId,_discovery[t.ZoneId]),StringComparer.Ordinal);
        var planned=Dispatch(_group.Terminals.Select(t=>(t,Request(t,req[t.ZoneId]))).ToArray());
        _requests=new System.Collections.ObjectModel.ReadOnlyDictionary<string,double>(req);
        _reservations=new System.Collections.ObjectModel.ReadOnlyDictionary<string,double>(planned.Terminals.ToDictionary(r=>r.ZoneId,r=>r.ReservedKw,StringComparer.Ordinal));
        _caps=new System.Collections.ObjectModel.ReadOnlyDictionary<string,double>(planned.Terminals.ToDictionary(r=>r.ZoneId,r=>r.NetSensibleKwh*1000,StringComparer.Ordinal));
    }
    private static double Cooling(IReadOnlyDictionary<string,double> hvac,string zone,double cap)
    {
        Require(hvac.TryGetValue(zone,out var w)&&double.IsFinite(w),"missing or nonfinite ISO load: "+zone);
        var kwh=Math.Max(0,-w)/1000;
        Require(kwh<=cap/1000+EnergyTolerance,"ISO cooling exceeds physical source cap: "+zone);
        return Math.Min(kwh,cap/1000);
    }
    public F.SharedReceipt Settle(IReadOnlyDictionary<string,double> acceptedHvacWatts)
    {
        Require(IsAllocated&&_reservations is not null&&_requests is not null,"discovery is not committable");
        var rows=_group.Terminals.Select(t=>{
            var accepted=Cooling(acceptedHvacWatts,t.ZoneId,_caps![t.ZoneId]);
            var r=F.Plan(_hour,t,Request(t,accepted),_reservations![t.ZoneId]);
            Require(Math.Abs(r.NetSensibleKwh-accepted)<=EnergyTolerance,"matrix/terminal accepted delivery mismatch: "+t.ZoneId);
            return r with{UnmetSensibleKwh=Math.Max(0,_requests![t.ZoneId]-r.NetSensibleKwh)};
        }).ToArray();
        var aq=_ahuGroupBudget?.EnergyKwh??_ahu?.GeneratorKwh??0;var ap=_group.NominalKw-RemainingKw;
        var total=aq+rows.Sum(r=>r.GeneratorKwh);var peak=ap+rows.Sum(r=>r.GeneratorPeakKw);
        Require(double.IsFinite(total)&&total<=_group.NominalKw+EnergyTolerance&&peak<=_group.NominalKw+EnergyTolerance,"accepted coincident capacity exceeded");
        var el=total/_group.Eer;Require(double.IsFinite(el)&&double.IsFinite(total+el),"nonfinite common energy settlement");
        return new(_group.GeneratorId,_group.NominalKw,aq,ap,Array.AsReadOnly(rows),total,el,total+el);
    }
}
