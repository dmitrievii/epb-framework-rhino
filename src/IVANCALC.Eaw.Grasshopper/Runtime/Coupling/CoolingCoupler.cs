using IVANCALC.Epb.Core;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using Emitter = IVANCALC.Eaw.Grasshopper.Runtime.En15316AnnexC4EmitterRuntime;
using Heating = IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Dry sensible cooling only. The same water/emitter equations are solved in
/// reflected temperature coordinates, not a normative wet-coil or latent model.
/// Verified zone dew point is an explicit hourly boundary.</summary>
public static class CoolingCoupler
{
    public sealed record Terminal(string Id,double DemandKwh,double RoomCelsius,double DewPointCelsius,
        double MarginKelvin,double RatedPowerKw,double RatedMeanDeltaK,double RatedWaterDeltaK,
        double Exponent,double WaterCapacityKwhM3K,double AvailableOnHours,double DesiredDuty=1);
    public sealed record Circuit(string Id,double MinimumSupplyCelsius,double MaximumSupplyCelsius,
        GeneratorSupplyMethod Method,double? FixedOrWeatherCelsius,bool HeaderMixerPresent,
        bool ColdHeaderCondensationProtected,IReadOnlyList<Terminal> Terminals,int Priority=0) { public PhysicalDistributionRuntime.Boundary? Distribution {get;init;} }
    public sealed record Control(string Id,double SafeMinimumCelsius,double SelectedCelsius,
        bool DewPointLimited,bool DemandLimited)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool UnsafeTrialCoolingLockedOut {get;init;}
    }
    public sealed record Hour(Heating.Hour Thermal,IReadOnlyList<Control> Controls);

    public static Hour Step(EquipmentAdmission.Snapshot snapshot,double durationHours,double outdoorCelsius,IReadOnlyList<Circuit> circuits)
    {
        var p=Prepare(snapshot,durationHours,outdoorCelsius,circuits);
        return new(p.Thermal.Run(snapshot,durationHours,outdoorCelsius),p.Controls);
    }
    internal static (Heating.Prepared Thermal,IReadOnlyList<Control> Controls) Prepare(EquipmentAdmission.Snapshot snapshot,double durationHours,double outdoorCelsius,IReadOnlyList<Circuit> circuits)
    {
        using var phase=CoupledHourlyPerformance.Measure("cooling_supply_control");
        void Require(bool ok,string msg){if(!ok)throw new InvalidOperationException("R7H4B: "+msg);}
        Require(double.IsFinite(durationHours)&&durationHours>0&&double.IsFinite(outdoorCelsius),"Invalid hour");
        ArgumentNullException.ThrowIfNull(snapshot);ArgumentNullException.ThrowIfNull(circuits);
        var inputs=new List<Heating.Circuit>();var controls=new List<Control>();
        // Private to this preparation. Reference keys identify the actual immutable
        // input object, not an approximately equal temperature or a previous trial.
        var operatingPoints=new Dictionary<Heating.Terminal,Emitter.Result>(ReferenceEqualityComparer.Instance);
        Emitter.Result OperatingPoint(Heating.Terminal t,Dictionary<Heating.Terminal,Emitter.Result> cache)
        {
            if(!cache.TryGetValue(t,out var value))
            {
                value=Emitter.Execute(t.Input);
                cache.Add(t,value);
            }
            return value;
        }
        (Heating.Circuit Input,Control Control) ResolveCircuit(Circuit c,Dictionary<Heating.Terminal,Emitter.Result> cache)
        {
            Require(c.Terminals.Count>0&&double.IsFinite(c.MinimumSupplyCelsius)&&double.IsFinite(c.MaximumSupplyCelsius)&&c.MinimumSupplyCelsius<=c.MaximumSupplyCelsius,"Invalid branch temperature envelope");
            Require(Enum.IsDefined(c.Method),"Invalid control method");
            foreach(var t in c.Terminals)
                Require(new[]{t.DemandKwh,t.RoomCelsius,t.DewPointCelsius,t.MarginKelvin,t.RatedPowerKw,t.RatedMeanDeltaK,t.RatedWaterDeltaK,t.Exponent,t.WaterCapacityKwhM3K,t.AvailableOnHours,t.DesiredDuty}.All(double.IsFinite)
                    &&(t.DewPointCelsius<=t.RoomCelsius||t.AvailableOnHours==0)&&t.MarginKelvin>=0&&t.DemandKwh>=0&&t.RatedPowerKw>0&&t.RatedWaterDeltaK>0&&t.RatedMeanDeltaK>t.RatedWaterDeltaK/2&&t.Exponent>0&&t.WaterCapacityKwhM3K>0&&t.AvailableOnHours>=0&&t.AvailableOnHours<=durationHours&&t.DesiredDuty>0&&t.DesiredDuty<=1,"Invalid dry terminal or humidity boundary: "+t.Id);
            var dew=c.Terminals.Max(t=>t.DewPointCelsius+t.MarginKelvin);
            var floor=Math.Max(c.MinimumSupplyCelsius,dew);
            Require(double.IsFinite(floor),"Invalid dew-point floor");
            bool locked=floor>c.MaximumSupplyCelsius;
            var selected=locked?floor:c.MaximumSupplyCelsius;
            Emitter.Inputs Input(Terminal t,double supply,bool off=false)=>new(t.DemandKwh,durationHours,
                off||supply>=t.RoomCelsius?0:t.AvailableOnHours,-t.RoomCelsius,-supply,t.RatedPowerKw,
                t.RatedMeanDeltaK,t.RatedWaterDeltaK,t.Exponent,t.WaterCapacityKwhM3K,
                Math.Max(-floor,-t.RoomCelsius+1e-6),t.DesiredDuty,false);
            if(!locked&&c.Method==GeneratorSupplyMethod.DemandOptimised)
            {
                foreach(var t in c.Terminals.Where(t=>t.DemandKwh>0&&t.AvailableOnHours>0))
                {
                    if(floor>=t.RoomCelsius)continue;
                    var inverse=Emitter.Execute(Input(t,floor)).MinimumRequiredEmitterFlowTemperatureC;
                    selected=Math.Min(selected,inverse is double v?Math.Max(floor,-v):floor);
                }
            }
            else if(!locked)
            {
                Require(c.FixedOrWeatherCelsius is double set&&double.IsFinite(set),"Missing fixed/weather setpoint");
                selected=Math.Clamp(c.FixedOrWeatherCelsius!.Value,floor,c.MaximumSupplyCelsius);
            }
            var terminals=c.Terminals.Select(t=>new Heating.Terminal(t.Id,Input(t,selected,locked))).ToArray();
            var demandLimited=terminals.Any(t=>OperatingPoint(t,cache).DeliveredRoomHeatKwh+1e-8<t.Input.RequiredRoomHeatKwh);
            return (new(c.Id,-selected,c.HeaderMixerPresent,terminals,c.Priority){Distribution=c.Distribution},
                new Control(c.Id,floor,selected,locked||dew>=c.MinimumSupplyCelsius&&selected<=dew+1e-8,demandLimited){UnsafeTrialCoolingLockedOut=c.Terminals.Any(t=>t.DewPointCelsius>t.RoomCelsius&&t.AvailableOnHours==0)});
        }
        // Circuit setpoints are independent before common-header reconciliation.
        // Each worker owns its operating-point cache; merge in authored order.
        bool parallel=false;
        if(circuits.Count>=8&&Environment.ProcessorCount>1)
        {
            int workers=E4D2CpuScheduler.Recommend(circuits.Count,circuits.Sum(c=>c.Terminals.Count(t=>t.DemandKwh>0&&t.AvailableOnHours>0)),8,operatorPhase:"cooling_control_parallel_batch");
            var results=new (Heating.Circuit Input,Control Control)[circuits.Count];
            var caches=new Dictionary<Heating.Terminal,Emitter.Result>[circuits.Count];
            parallel=E4D2CpuScheduler.TryFor(circuits.Count,workers,CancellationToken.None,i=>{
                var cache=new Dictionary<Heating.Terminal,Emitter.Result>(ReferenceEqualityComparer.Instance);
                results[i]=ResolveCircuit(circuits[i],cache);caches[i]=cache;
            },CoupledHourlyPerformance.Measure,"cooling_control_parallel_batch");
            if(parallel)for(int i=0;i<circuits.Count;i++)
            {
                inputs.Add(results[i].Input);controls.Add(results[i].Control);
                foreach(var pair in caches[i])operatingPoints.Add(pair.Key,pair.Value);
            }
        }
        if(!parallel)foreach(var c in circuits){var result=ResolveCircuit(c,operatingPoints);inputs.Add(result.Input);controls.Add(result.Control);}
        var active=inputs.Where(c=>c.Terminals.Any(t=>OperatingPoint(t,operatingPoints).DeliveredRoomHeatKwh>0)).ToDictionary(c=>c.Id,c=>-c.BranchSupplyCelsius,StringComparer.Ordinal);
        var links=snapshot.Plants.SelectMany(p=>p.Plant.Generators).Where(g=>g.Enabled&&g.Services.HasFlag(GeneratorService.Cooling)).Select(g=>g.CircuitIds(GeneratorService.Cooling).Where(active.ContainsKey).ToArray()).ToArray();
        for(int pass=0;pass<active.Count;pass++)foreach(var ids in links){if(ids.Length==0)continue;var cold=ids.Min(id=>active[id]);foreach(var id in ids)active[id]=cold;}
        foreach(var c in circuits.Where(c=>active.ContainsKey(c.Id)))
            Require(c.ColdHeaderCondensationProtected||active[c.Id]>=c.Terminals.Max(t=>t.DewPointCelsius+t.MarginKelvin)-1e-8,"Cold header requires declared condensation protection: "+c.Id);
        return new(Heating.Prepare(snapshot,durationHours,outdoorCelsius,inputs,GeneratorService.Cooling,operatingPoints),controls.AsReadOnly());
    }
}
