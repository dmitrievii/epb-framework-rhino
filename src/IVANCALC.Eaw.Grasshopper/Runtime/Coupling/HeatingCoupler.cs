using IVANCALC.Epb.Core;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using Emitter = IVANCALC.Eaw.Grasshopper.Runtime.En15316AnnexC4EmitterRuntime;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Research coupling with explicit lossless common headers and branch mixing.
/// Quasi-steady hourly average; no pipe losses, storage or hydraulic network inferred.</summary>
public static class HeatingCoupler
{
    public sealed record Terminal(string Id, Emitter.Inputs Input);
    public sealed record Circuit(string Id,double BranchSupplyCelsius,bool HeaderMixerPresent,IReadOnlyList<Terminal> Terminals,int Priority=0) { public PhysicalDistributionRuntime.Boundary? Distribution {get;init;} }
    public sealed record TerminalHour(string Id,double RequestedKwh,double EmitterLimitedKwh,double DeliveredKwh,double UnmetKwh,double InletCelsius,double ReturnCelsius,double OnHours,double HeaderVolumeM3,double HeaderHeatKwh);
    public sealed record CircuitHour(string Id,double HeaderCelsius,double BranchCelsius,double? HeaderReturnCelsius,IReadOnlyList<TerminalHour> Terminals) { public PhysicalDistributionRuntime.Receipt? Distribution {get;init;} }
    public sealed record Hour(BuildingHour Generation,IReadOnlyList<CircuitHour> Circuits);
    public static Hour Step(EquipmentAdmission.Snapshot snapshot,double durationHours,double outdoorCelsius,IReadOnlyList<Circuit> circuits)
        => StepDirectional(snapshot,durationHours,outdoorCelsius,circuits,GeneratorService.Heating);
    /// <summary>Lowest heating branch setpoint meeting the requested emitter duty, within
    /// caller-authored bounds. Infeasible loads retain unmet energy at the maximum safe setpoint.</summary>
    public sealed record DemandControl(Circuit Circuit,double MinimumSupplyCelsius,double MaximumSupplyCelsius);
    public static Hour StepDemandOptimised(EquipmentAdmission.Snapshot snapshot,double durationHours,double outdoorCelsius,IReadOnlyList<DemandControl> circuits)
    {
        return Step(snapshot,durationHours,outdoorCelsius,ResolveDemandOptimised(circuits));
    }
    internal static IReadOnlyList<Circuit> ResolveDemandOptimised(IReadOnlyList<DemandControl> circuits)
    {
        using var phase=CoupledHourlyPerformance.Measure("heating_supply_control");
        Circuit Resolve(DemandControl control)
        {
            var c=control.Circuit;
            if(c.Terminals.Count==0||!double.IsFinite(control.MinimumSupplyCelsius)||!double.IsFinite(control.MaximumSupplyCelsius))throw new InvalidOperationException("R7H4B: invalid heating control envelope");
            var upper=c.Terminals.Where(t=>!t.Input.MixingValvePresent).Select(t=>t.Input.MaximumEmitterFlowTemperatureC).Append(control.MaximumSupplyCelsius).Min();
            if(upper<control.MinimumSupplyCelsius)throw new InvalidOperationException("R7H4B: no safe heating control envelope");
            var selected=control.MinimumSupplyCelsius;
            foreach(var t in c.Terminals)
            {
                var p=t.Input;
                var result=Emitter.Execute(p with {SourceFlowTemperatureC=upper});
                if(p.RequiredRoomHeatKwh>0&&p.AvailableOnHours>0)
                    selected=Math.Max(selected,result.MinimumRequiredEmitterFlowTemperatureC??upper);
            }
            return c with {BranchSupplyCelsius=Math.Min(selected,upper)};
        }
        if(circuits.Count<8||Environment.ProcessorCount==1)return circuits.Select(Resolve).ToList().AsReadOnly();
        var resolved=new Circuit[circuits.Count];
        var workers=E4D2CpuScheduler.Recommend(circuits.Count,circuits.Sum(c=>c.Circuit.Terminals.Count(t=>t.Input.RequiredRoomHeatKwh>0&&t.Input.AvailableOnHours>0)),8,operatorPhase:"heating_control_parallel_batch");
        E4D2CpuScheduler.For(circuits.Count,workers,CancellationToken.None,i=>resolved[i]=Resolve(circuits[i]),CoupledHourlyPerformance.Measure,"heating_control_parallel_batch");
        return Array.AsReadOnly(resolved);
    }
    internal static Hour StepDirectional(EquipmentAdmission.Snapshot snapshot,double durationHours,double outdoorCelsius,IReadOnlyList<Circuit> circuits,GeneratorService service)
        => Prepare(snapshot,durationHours,outdoorCelsius,circuits,service).Run(snapshot,durationHours,outdoorCelsius);
    internal sealed record Prepared(CircuitDemand[] Demands,Func<BuildingHour,Hour> Finish, Func<BuildingHour,IReadOnlyDictionary<string,double>?,Hour> FinishWithStorage)
    {
        internal IReadOnlyDictionary<string,Storage.Physical.StorageResearchHour.TerminalFlow> SingleActiveTerminalFlows {get;init;}=new Dictionary<string,Storage.Physical.StorageResearchHour.TerminalFlow>();
        internal Hour Run(EquipmentAdmission.Snapshot snapshot,double duration,double outdoor)=>Finish(EquipmentAdmission.DispatchDraft(snapshot,duration,outdoor,Demands));
    }
    internal static Prepared Prepare(EquipmentAdmission.Snapshot snapshot,double durationHours,double outdoorCelsius,IReadOnlyList<Circuit> circuits,GeneratorService service)
        =>Prepare(snapshot,durationHours,outdoorCelsius,circuits,service,null);
    internal static Prepared Prepare(EquipmentAdmission.Snapshot snapshot,double durationHours,double outdoorCelsius,IReadOnlyList<Circuit> circuits,GeneratorService service,
        IReadOnlyDictionary<Terminal,Emitter.Result>? operatingPoints)
    {
        using var phase=CoupledHourlyPerformance.Measure("plant_terminal_hydraulic_preparation");
        var sign=service==GeneratorService.Cooling?-1d:1d;
        ArgumentNullException.ThrowIfNull(snapshot);ArgumentNullException.ThrowIfNull(circuits);
        void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("R7H4: "+message);}
        Require(double.IsFinite(durationHours)&&durationHours>0&&double.IsFinite(outdoorCelsius),"Invalid hour");
        Require(circuits.Select(c=>c.Id).Distinct(StringComparer.Ordinal).Count()==circuits.Count,"Duplicate circuit");
        Require(circuits.SelectMany(c=>c.Terminals).Select(t=>t.Id).Distinct(StringComparer.Ordinal).Count()==circuits.Sum(c=>c.Terminals.Count),"Duplicate terminal");
        var ordered=circuits.OrderBy(c=>c.Id,StringComparer.Ordinal).ToArray();
        foreach(var c in ordered){Require(!string.IsNullOrWhiteSpace(c.Id)&&double.IsFinite(c.BranchSupplyCelsius)&&c.Terminals.Count>0,"Invalid circuit");foreach(var t in c.Terminals)Require(!string.IsNullOrWhiteSpace(t.Id)&&Math.Abs(t.Input.StepHours-durationHours)<1e-9,"Invalid terminal or timestep");}
        var header=ordered.ToDictionary(c=>c.Id,c=>c.BranchSupplyCelsius,StringComparer.Ordinal);
        var potential=new Dictionary<string,Emitter.Result>(StringComparer.Ordinal);
        Emitter.Result Evaluate(Circuit c,Terminal t)=>operatingPoints is not null &&
            BitConverter.DoubleToInt64Bits(t.Input.SourceFlowTemperatureC)==BitConverter.DoubleToInt64Bits(c.BranchSupplyCelsius) &&
            operatingPoints.TryGetValue(t,out var known)?known:
            Emitter.Execute(t.Input with {SourceFlowTemperatureC=c.BranchSupplyCelsius});
        // Cooling already caches operating points, and inactive terminals are cheap.
        int count=ordered.Sum(c=>c.Terminals.Count);
        if(operatingPoints is null&&count>=8&&Environment.ProcessorCount>1)
        {
            var jobs=ordered.SelectMany(c=>c.Terminals.Select(t=>(c,t))).ToArray();
            var values=new Emitter.Result[jobs.Length];
            int workers=E4D2CpuScheduler.Recommend(count,jobs.Count(j=>j.t.Input.RequiredRoomHeatKwh>0&&j.t.Input.AvailableOnHours>0),8,operatorPhase:"emitter_parallel_batch");
            if(E4D2CpuScheduler.TryFor(count,workers,CancellationToken.None,i=>values[i]=Evaluate(jobs[i].c,jobs[i].t),CoupledHourlyPerformance.Measure,"emitter_parallel_batch"))
                for(int i=0;i<jobs.Length;i++)potential.Add(jobs[i].t.Id,values[i]);
            else foreach(var c in ordered)foreach(var t in c.Terminals)potential.Add(t.Id,Evaluate(c,t));
        }
        else foreach(var c in ordered)foreach(var t in c.Terminals)potential.Add(t.Id,Evaluate(c,t));
        var distribution=new Dictionary<string,PhysicalDistributionRuntime.Receipt>(StringComparer.Ordinal);
        var allDevices=ordered.Where(c=>c.Distribution is not null).SelectMany(c=>new[]{c.Distribution!.Supply.Id,c.Distribution.Return.Id,c.Distribution.Circulator.Id}).ToArray();
        Require(allDevices.Distinct(StringComparer.Ordinal).Count()==allDevices.Length&&!allDevices.Any(id=>snapshot.Equipment.Any(e=>e.Id==id)||snapshot.AcceptedCircuitReferences.Any(e=>e.Id==id)),"Duplicate or conflicting distribution equipment");
        foreach(var c in ordered.Where(c=>c.Distribution is not null))
        {
            var b=c.Distribution!;PhysicalDistributionRuntime.Validate(b);
            Require(c.Terminals.Count==1&&!c.HeaderMixerPresent&&!c.Terminals[0].Input.MixingValvePresent,"Distribution requires one un-mixed terminal: "+c.Id);
            Require(!(snapshot.Storage?.Units.Any(u=>u.DischargeCircuitIds.Contains(c.Id))??false),"Storage-fed distribution not qualified: "+c.Id);
            var suppliers=snapshot.Plants.SelectMany(g=>g.Plant.Generators).Where(g=>g.Enabled&&g.Services.HasFlag(service)&&g.CircuitIds(service).Contains(c.Id)).ToArray();
            Require(suppliers.Length==1&&suppliers.All(g=>g.CircuitIds(service).Count()==1&&g.CircuitIds(service==GeneratorService.Heating?GeneratorService.Cooling:GeneratorService.Heating).Count()==0&&g.DhwStorageId is null&&!(snapshot.Storage?.Units.Any(u=>u.ChargingGeneratorIds.Contains(g.Id))??false)),"Distribution requires a dedicated generator: "+c.Id);
            var t=c.Terminals[0];var p=potential[t.Id];if(p.DeliveredRoomHeatKwh<=0)continue;
            var perf=service==GeneratorService.Cooling?suppliers[0].CoolingPerformance:suppliers[0].HeatingPerformance;
            Require(perf is not null&&(perf.PartLoadFactors is not {Count:>0}&&(perf.MinimumModulationFraction??0)<=0&&perf.AuxiliaryKw is null&&perf.Boundary!=GeneratorEnergyBoundary.WholeUnitIncludingAuxiliaries),"Cycling distribution requires unambiguous generator energy boundary without modulation or separate generator auxiliaries");
            var r=PhysicalDistributionRuntime.Evaluate(c.Id,b,sign<0,sign*p.EmitterFlowTemperatureC,sign*p.EmitterReturnTemperatureC,p.UpstreamOnFlowM3PerHour,t.Input.WaterVolumetricHeatCapacityKwhPerM3K,p.ActualOnHours);
            Require(Math.Abs(r.TerminalKwh-p.DeliveredRoomHeatKwh)<1e-8,"Distribution terminal enthalpy mismatch");distribution.Add(c.Id,r);header[c.Id]=sign*r.GeneratorSupplyCelsius;
        }
        var active=ordered.Where(c=>c.Terminals.Any(t=>potential[t.Id].DeliveredRoomHeatKwh>0)).Select(c=>c.Id).ToHashSet(StringComparer.Ordinal);
        // Shared connected components: conservative common header across enabled suppliers.
        var links=snapshot.Plants.SelectMany(p=>p.Plant.Generators).Where(g=>g.Enabled&&g.Services.HasFlag(service)).Select(g=>g.CircuitIds(service).Where(active.Contains).ToArray()).ToArray();
        for(int pass=0;pass<ordered.Length;pass++)foreach(var ids in links){if(ids.Length==0)continue;var h=ids.Max(id=>header[id]);foreach(var id in ids)header[id]=h;}
        foreach(var c in ordered)Require(distribution.ContainsKey(c.Id)||c.HeaderMixerPresent||header[c.Id]<=c.BranchSupplyCelsius+1e-9,"Different branch and header temperatures require declared mixing: "+c.Id);
        var demands=ordered.Select(c=>new CircuitDemand(c.Id,service,(distribution.TryGetValue(c.Id,out var r)?r.GeneratorKwh:c.Terminals.Sum(t=>potential[t.Id].DeliveredRoomHeatKwh))/durationHours,sign*header[c.Id],c.Priority)).ToArray();
        var singleFlows=ordered.Where(c=>c.Terminals.Count(t=>potential[t.Id].DeliveredRoomHeatKwh>0)==1).ToDictionary(c=>c.Id,c=>{
            var terminal=c.Terminals.Single(t=>potential[t.Id].DeliveredRoomHeatKwh>0);var p=potential[terminal.Id];
            return new Storage.Physical.StorageResearchHour.TerminalFlow(sign*p.EmitterReturnTemperatureC,p.DeliveredRoomHeatKwh/p.ActualOnHours,terminal.Input.WaterVolumetricHeatCapacityKwhPerM3K);
        },StringComparer.Ordinal);
        return new(demands,g=>Finish(g,null),Finish){SingleActiveTerminalFlows=singleFlows};
        Hour Finish(BuildingHour generation,IReadOnlyDictionary<string,double>? storage)
        {
        using var finishPhase=CoupledHourlyPerformance.Measure("plant_terminal_receipt_finalization");
        var results=new List<CircuitHour>();
        foreach(var c in ordered)
        {
            var demand=demands.Single(x=>x.Id==c.Id).DemandKw*durationHours;
            var allocated=storage is not null&&storage.TryGetValue(c.Id,out var stored)?stored:generation.Circuits.Single(x=>x.Id==c.Id).Generators.Sum(g=>g.DeliveredKwh);
            var scale=demand>0?Math.Clamp(allocated/demand,0,1):0;
            var dist=distribution.GetValueOrDefault(c.Id)?.Scale(scale);
            if(dist is {OnHours:>0})Require(generation.Circuits.Single(x=>x.Id==c.Id).Generators.All(g=>g.CapacityFraction*durationHours<=dist.OnHours+1e-9),"Instantaneous generator capacity exceeded: "+c.Id);
            var ts=new List<TerminalHour>();double weightedReturn=0,volume=0;
            foreach(var t in c.Terminals)
            {
                var p=potential[t.Id];var q=p.DeliveredRoomHeatKwh*scale;var on=p.ActualOnHours*scale;
                var v=dist is not null?dist.FlowM3h*dist.OnHours:q>0?q/(t.Input.WaterVolumetricHeatCapacityKwhPerM3K*(header[c.Id]-p.EmitterReturnTemperatureC)):0;
                var heat=dist is not null?dist.GeneratorKwh:q>0?v*t.Input.WaterVolumetricHeatCapacityKwhPerM3K*(header[c.Id]-p.EmitterReturnTemperatureC):0;
                Require(double.IsFinite(v)&&v>=0&&Math.Abs(heat-(dist?.GeneratorKwh??q))<=1e-8*Math.Max(1,heat),"Header enthalpy closure");
                volume+=v*t.Input.WaterVolumetricHeatCapacityKwhPerM3K;weightedReturn+=v*t.Input.WaterVolumetricHeatCapacityKwhPerM3K*p.EmitterReturnTemperatureC;
                ts.Add(new(t.Id,t.Input.RequiredRoomHeatKwh,p.DeliveredRoomHeatKwh,q,Math.Max(0,t.Input.RequiredRoomHeatKwh-q),sign*p.EmitterFlowTemperatureC,sign*p.EmitterReturnTemperatureC,on,v,heat));
            }
            Require(Math.Abs((dist?.GeneratorKwh??ts.Sum(t=>t.DeliveredKwh))-allocated)<=1e-8*Math.Max(1,allocated),"Generator/terminal closure");
            results.Add(new(c.Id,sign*header[c.Id],sign*c.BranchSupplyCelsius,dist is {OnHours:>0}?dist.GeneratorReturnCelsius:volume>0?sign*weightedReturn/volume:null,ts.AsReadOnly()){Distribution=dist});
        }
        return new(generation,results.AsReadOnly());
        }
    }
}
