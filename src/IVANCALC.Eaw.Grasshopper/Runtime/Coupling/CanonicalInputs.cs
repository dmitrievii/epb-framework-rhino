using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using Heating = IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler;
using Cooling = IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoolingCoupler;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Materialize the authored draft terminal instances and circuits without duplicating
/// their physical ratings. Loads are allocated terminal-level boundaries, not repeated zone loads.
/// Explicit runtime safety and hydraulic inputs remain mandatory.</summary>
public static class CanonicalInputs
{
    public sealed record TerminalBoundary(string InstanceId,double DemandKwh,double RoomCelsius,double AvailableOnHours,
        double WaterCapacityKwhM3K,double? ExponentOverride=null,double? DewPointCelsius=null,double? MarginKelvin=null,double Duty=1);
    public sealed record CircuitBoundary(string CircuitId,GeneratorSupplyMethod Method,double MinimumSupplyCelsius,double MaximumSupplyCelsius,
        bool HeaderMixerPresent,bool ColdHeaderCondensationProtected=false,int Priority=0) { public PhysicalDistributionRuntime.Boundary? Distribution {get;init;} }
    public static JointCoupler.Hour Step(IVANCALC.Eaw.Grasshopper.Goo.EawZoneAssignmentPlan plan,double duration,double outdoor,
        IReadOnlyList<TerminalBoundary> terminals,IReadOnlyList<CircuitBoundary> circuits,IReadOnlyList<CircuitDemand>? dhw=null)
        => Step(plan.EquipmentAdmissionSnapshot??throw new InvalidOperationException("R7H4C-INPUT: recompute Zone Manager; missing current admission snapshot"),duration,outdoor,terminals,circuits,dhw);
    public static JointCoupler.Hour Step(EquipmentAdmission.Snapshot snapshot,double duration,double outdoor,
        IReadOnlyList<TerminalBoundary> terminals,IReadOnlyList<CircuitBoundary> circuits,IReadOnlyList<CircuitDemand>? dhw=null)
    {
        var m=Materialize(snapshot,duration,outdoor,terminals,circuits);
        return JointCoupler.Step(snapshot,duration,outdoor,m.Heating,m.Cooling,dhw);
    }
    public sealed record Materialized(IReadOnlyList<Heating.Circuit> Heating,IReadOnlyList<Cooling.Circuit> Cooling);
    public static Materialized Materialize(EquipmentAdmission.Snapshot snapshot,double duration,double outdoor,
        IReadOnlyList<TerminalBoundary> terminals,IReadOnlyList<CircuitBoundary> circuits,IReadOnlySet<string>? coilCircuits=null)
    {
        using var phase=CoupledHourlyPerformance.Measure("plant_canonical_materialization");
        void Require(bool ok,string msg){if(!ok)throw new InvalidOperationException("R7H4C-INPUT: "+msg);}
        Require(snapshot.CanonicalDraft?.Model is not null&&snapshot.Issues.Length==0&&snapshot.CanonicalDraft.Issues.Length==0,"Unresolved canonical snapshot");
        var deviceIds=circuits.Where(c=>c.Distribution is not null).SelectMany(c=>new[]{c.Distribution!.Supply.Id,c.Distribution.Return.Id,c.Distribution.Circulator.Id}).ToArray();
        Require(deviceIds.Distinct(StringComparer.Ordinal).Count()==deviceIds.Length,"Duplicate distribution equipment across services");
        var graph=snapshot.AuthoredGraph??throw new InvalidOperationException("R7H4C-INPUT: missing authored graph");
        var instances=snapshot.AuthoredProjection?.Instances??throw new InvalidOperationException("R7H4C-INPUT: missing authored projection");
        Require(terminals.Select(t=>t.InstanceId).Distinct(StringComparer.Ordinal).Count()==terminals.Count&&terminals.Count==instances.Length,"Exactly one boundary per authored instance required");
        Require(circuits.Select(c=>c.CircuitId).Distinct(StringComparer.Ordinal).Count()==circuits.Count&&circuits.Count==graph.Circuits.Length,"Exactly one boundary per authored circuit required");
        coilCircuits??=new HashSet<string>();
        Require(coilCircuits.All(id=>graph.Circuits.Any(c=>c.Id==id)&&!instances.Any(t=>t.Definition.CircuitId==id)),"Coil circuit must be authored and exclusive");
        var h=new List<Heating.Circuit>();var c=new List<Cooling.Circuit>();
        foreach(var t in instances)Require(graph.Terminals.Count(d=>d==t.Definition)==1&&graph.Circuits.Count(c=>c.Id==t.Definition.CircuitId&&c.Service==t.Definition.Service)==1&&MultiEmitterAuthoring.Hydronic(t.Definition.Technology)&&terminals.Any(b=>b.InstanceId==t.Id),"Unmapped hydronic terminal: "+t.Id);
        foreach(var authored in graph.Circuits)
        {
            var policy=circuits.SingleOrDefault(b=>b.CircuitId==authored.Id)??throw new InvalidOperationException("R7H4C-INPUT: missing circuit policy");
            if(coilCircuits.Contains(authored.Id)){Require(policy.Distribution is null&&!policy.HeaderMixerPresent,"Coil hydraulic losses/mixing not qualified");continue;}
            var heating=authored.Service=="Heating";
            Require(Enum.IsDefined(policy.Method)&&double.IsFinite(policy.MinimumSupplyCelsius)&&double.IsFinite(policy.MaximumSupplyCelsius)&&policy.MinimumSupplyCelsius<=policy.MaximumSupplyCelsius,"Invalid circuit policy: "+authored.Id);
            var setpoint=policy.Method==GeneratorSupplyMethod.WeatherCompensated?TemperatureCurveAuthoring.Evaluate(authored.SupplyCurve??throw new InvalidOperationException("R7H4C-INPUT: missing authored curve"),heating,outdoor):authored.Supply;
            var hs=new List<Heating.Terminal>();var cs=new List<Cooling.Terminal>();
            foreach(var instance in instances.Where(i=>i.Definition.CircuitId==authored.Id))
            {
                var t=instance.Definition;var b=terminals.Single(x=>x.InstanceId==instance.Id);
                Require(t.RatedWattsPerZone is >0&&t.RefSupply.HasValue&&t.RefReturn.HasValue&&t.RefRoom.HasValue,"Incomplete authored rating: "+instance.Id);
                Require(!t.Exponent.HasValue||!b.ExponentOverride.HasValue||Math.Abs(t.Exponent.Value-b.ExponentOverride.Value)<1e-9,"Conflicting authored exponent");
                var n=t.Exponent??b.ExponentOverride??throw new InvalidOperationException("R7H4C-INPUT: missing emitter exponent");
                var power=t.RatedWattsPerZone!.Value/1000;var delta=Math.Abs(t.RefSupply!.Value-t.RefReturn!.Value);var mean=Math.Abs((t.RefSupply.Value+t.RefReturn.Value)/2-t.RefRoom!.Value);
                Require(new[]{n,b.DemandKwh,b.RoomCelsius,b.AvailableOnHours,b.WaterCapacityKwhM3K,b.Duty}.All(double.IsFinite)&&n>0&&b.DemandKwh>=0&&b.AvailableOnHours>=0&&b.AvailableOnHours<=duration&&b.WaterCapacityKwhM3K>0&&b.Duty>0&&b.Duty<=1,"Invalid terminal boundary");
                if(heating)hs.Add(new(instance.Id,new(b.DemandKwh,duration,b.AvailableOnHours,b.RoomCelsius,setpoint,power,mean,delta,n,b.WaterCapacityKwhM3K,policy.MaximumSupplyCelsius,b.Duty,false)));
                else
                {
                    Require(MultiEmitterAuthoring.RadiantCooling(t)&&t.DewPointProtection&&b.DewPointCelsius.HasValue&&b.MarginKelvin.HasValue,"Only protected dry radiant cooling is materialized: "+instance.Id);
                    cs.Add(new(instance.Id,b.DemandKwh,b.RoomCelsius,b.DewPointCelsius!.Value,b.MarginKelvin!.Value,power,mean,delta,n,b.WaterCapacityKwhM3K,b.AvailableOnHours,b.Duty));
                }
            }
            Require(hs.Count+cs.Count>0,"No authored terminals on circuit: "+authored.Id);
            if(heating)
            {
                var branch=new Heating.Circuit(authored.Id,setpoint,policy.HeaderMixerPresent,hs,policy.Priority){Distribution=policy.Distribution};
                if(policy.Method==GeneratorSupplyMethod.DemandOptimised)branch=Heating.ResolveDemandOptimised([new(branch,policy.MinimumSupplyCelsius,policy.MaximumSupplyCelsius)]).Single();
                else Require(setpoint>=policy.MinimumSupplyCelsius&&setpoint<=policy.MaximumSupplyCelsius,"Heating setpoint outside safety envelope");
                h.Add(branch);
            }
            else c.Add(new(authored.Id,policy.MinimumSupplyCelsius,policy.MaximumSupplyCelsius,policy.Method,setpoint,policy.HeaderMixerPresent,policy.ColdHeaderCondensationProtected,cs,policy.Priority){Distribution=policy.Distribution});
        }
        return new(h.AsReadOnly(),c.AsReadOnly());
    }
}
