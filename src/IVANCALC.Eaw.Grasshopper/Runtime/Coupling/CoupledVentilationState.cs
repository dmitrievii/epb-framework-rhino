using IVANCALC.Epb.Core;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Epb.Iso52016;
using G=IVANCALC.Eaw.BuildingIntegration.En16798Part51SharedAhu;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;
using VFrame=IVANCALC.Eaw.BuildingIntegration.En16798Part7Method1Expanded.Input;
using C=IVANCALC.Eaw.BuildingIntegration.En16798Part7Iso52016Coupling;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Run-local causal Stage J2 source, fixed airflow during the hydronic Picard hour.
/// Active dry coils use shared substep dispatch and hourly equivalent supply state.</summary>
internal sealed class CoupledVentilationState : IIso52016CausalVentilationWithPlant, IIso52016LocalSurfaceFeedback
{
    private readonly VentilationHourlyCouplingAdapter bridge;
    private readonly J2 j2;
    private readonly IReadOnlyList<Iso52016HourlySolverInput> zones;
    private Dictionary<string,C.HourBoundary>? pending;
    private IReadOnlyDictionary<string,J2.DryCoilBoundary>? baseline;
    private IReadOnlyDictionary<string,En16798Part7Method1Expanded.Input>? frames;
    private IReadOnlyDictionary<string,double>? previous;
    private readonly IReadOnlyList<CoupledHourlySolver.CoilControl> coils;
    private readonly IReadOnlyList<MoistAirRuntime.SteamControl> steam;
    private readonly CoupledHourlySolver.CoilControl[] orderedCoils;
    private readonly HashSet<string> physicalCoils;
    private readonly HashSet<string> steamOwners;
    private readonly Dictionary<string,string> coilOwners;
    public bool MoistureConverged {get;private set;}=true;
    public bool HasPredictiveSurfacePhysics=>bridge.HasPredictiveSurfacePhysics;
    public void ValidateSurfaceGeometry(IReadOnlyDictionary<string,IReadOnlyDictionary<string,double>> geometry)=>bridge.ValidatePredictiveSurfaceGeometry(geometry);
    public Iso52016MultizoneHourPreview? RefineSurfaceTrial(int hour,Iso52016UnifiedMultizoneMatrix.HourResult candidate)
    {
        if(bridge.RefinePredictiveSurfaces(hour,candidate.InsideSurfaceTemperatureCelsius,pending!,candidate.AirTemperatureCelsius))return null;
        var byZone=new Dictionary<string,Iso52016MultizoneZoneSource>(StringComparer.Ordinal);
        foreach(var input in zones)
        {
            var z=input.Zone.ZoneId;var actual=pending![z];
            var x=j2.PreviewAuthoredHumidityRatio(hour,z,actual,1,bridge.PhysicalSurfaceWaterToVaporKg(hour,z));
            humidity![z]=x;dew![z]=J2.DewPointCelsius(Math.Max(x,j2.PreviousHumidityRatio[z]),bridge.AtmosphericPressurePa(hour,z));
            byZone.Add(z,new(actual.EquivalentHWattsPerKelvin,actual.EquivalentSupplyTemperatureC,bridge.PhysicalLatentConvectiveWatts(hour,z),bridge.PhysicalLatentRadiantWatts(hour,z),"MODEL:R7H6D1:STAGEJ2:"+z){LocalSurfaceHeatWatts=bridge.LocalSurfaceHeatWatts(hour,z)});
        }
        return new(hour,byZone);
    }
    public bool HasTreatment=>coils.Count>0||steam.Count>0;
    public IReadOnlySet<string> SteamOwners=>steamOwners;
    public IReadOnlyDictionary<string,string> CoilOwners=>coilOwners;
    private Dictionary<string,double>? humidity,dew,acceptedPressure;
    private readonly Dictionary<string,J2.SupplyState> priorWet=new(StringComparer.Ordinal);
    public IReadOnlyList<J2.HourReceipt> Accepted {get;}
    private readonly AcceptedReceiptBuffer<J2.HourReceipt>? localAccepted;
    public AcceptedReceiptBuffer<VentilationWaterSide.Receipt> AcceptedWater {get;}
    private IReadOnlyList<VentilationWaterSide.Receipt> pendingWater=[];
    private MoistAirRuntime.WetParameters ResolveWet(CoupledHourlySolver.CoilControl c,J2.DryCoilBoundary b)
    {var p=c.Wet!;if(p.ZoneControl is not { } control)return p;Require(j2.ServesZone(c.AhuId,control.ZoneId),"Humidity control zone not served by AHU");return p with {TargetHumidityRatio=MoistAirRuntime.HumidityTarget(p.TargetHumidityRatio,j2.PreviousHumidityRatio[control.ZoneId],previous![control.ZoneId],b.PressurePa,control)};}
    private bool UseWet(CoupledHourlySolver.CoilControl c,J2.DryCoilBoundary b)=>c.Wet is { } w&&(!w.AutomaticDryWet||MoistAirRuntime.SelectWet(b,c,w));
    private double ReheatRequest(CoupledHourlySolver.CoilControl c,J2.DryCoilBoundary b,J2.SupplyState state)
    {
        // In automatic operation reheat belongs to actual dehumidification, not
        // ordinary sensible cooling. An explicit legacy reheat retains its contract.
        if(coils.Any(w=>w.AhuId==c.AhuId&&w.Wet is {AutomaticDryWet:true})&&state.SupplyX>=state.MixedX-1e-10)return 0;
        return VentilationWaterSide.ReheatRequest(b,state,c.WaterSide!,c.TargetSupplyCelsius,c.MaximumKw,c.OutletCelsius,c.MinimumApproachK);
    }
    public CoupledVentilationState(VentilationHourlyCouplingAdapter bridge,IReadOnlyList<Iso52016HourlySolverInput> zones,IReadOnlyList<CoupledHourlySolver.CoilControl>? coils=null,IReadOnlyList<MoistAirRuntime.SteamControl>? steam=null,AcceptedEvidenceArchive? archive=null)
    {
        AcceptedWater=new(archive);
        this.bridge=bridge;this.zones=zones;this.coils=coils?.ToArray()??[];this.steam=steam?.ToArray()??[];
        Require(this.steam.Select(x=>x.AhuId).Distinct().Count()==this.steam.Count,"Duplicate steam owner");
        Require(this.steam.All(s=>!s.FeedWaterCelsius.HasValue||!this.coils.Any(c=>c.AhuId==s.AhuId)),"Exact humidification requires isolated AHU treatment");
        Require(!this.steam.Any(s=>this.coils.Any(c=>c.AhuId==s.AhuId&&c.Service==GeneratorService.Cooling)),"Separate simultaneous cooling and humidification not qualified");
        Require(this.coils.All(c=>c.Wet is null||(c.Service==GeneratorService.Cooling&&c.WaterSide is not null&&!this.steam.Any(s=>s.AhuId==c.AhuId)&&this.coils.Where(x=>x.AhuId==c.AhuId&&x.CircuitId!=c.CircuitId).All(x=>x.Reheat&&c.Wet.FullEnthalpy))),"Wet coil requires water side and exclusive AHU treatment");
        Require(this.coils.All(c=>!c.Reheat||(c.Service==GeneratorService.Heating&&c.WaterSide is not null&&this.coils.Any(w=>w.AhuId==c.AhuId&&w.Wet is {FullEnthalpy:true}))),"Reheat requires an exact wet coil and physical water side");
        Require(this.coils.Select(c=>c.CircuitId).Distinct().Count()==this.coils.Count&&this.coils.Select(c=>(c.AhuId,c.Service)).Distinct().Count()==this.coils.Count,"Duplicate coil ownership");
        orderedCoils=this.coils.OrderBy(c=>c.Reheat).ToArray();
        physicalCoils=this.coils.Where(c=>c.WaterSide is not null).Select(c=>c.CircuitId).ToHashSet(StringComparer.Ordinal);
        steamOwners=this.steam.Select(c=>c.AhuId).ToHashSet(StringComparer.Ordinal);
        coilOwners=this.coils.ToDictionary(c=>c.CircuitId,c=>c.AhuId,StringComparer.Ordinal);
        j2=bridge.ClosedLoop??throw new InvalidOperationException("R7H6D1-HOLD: Stage J2 required");
        Require(bridge.Completed.Count==0&&j2.Completed.Count==0,"Fresh controller required");
        if(archive is not null)
        {
            bridge.UseAcceptedEvidenceArchive(archive);
            // J2 already commits exactly one complete receipt per accepted hour.
            // The sealed disk archive owns this history; never serialize a second copy.
            Accepted=j2.Completed;
        }
        else{localAccepted=new();Accepted=localAccepted.AsReadOnly();}
    }
    private static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("R7H6D1-HOLD: "+message);}
    public Iso52016MultizoneHourPreview Preview(int hour,IReadOnlyDictionary<string,double> previousAirCelsius)
    {
        using var phase=CoupledHourlyPerformance.Measure("ahu_preview");
        Require(hour==Accepted.Count&&pending is null,"Duplicate or stale ventilation preview");
        // Stage J resolves pressure on the prepared ISO clock, but Stage J2 and
        // Stage G verify physical EN16798-7 receipts on the source-year clock.
        // Mirror the native hourly materializer's explicit initialization replay mapping.
        var sourceYearHour=(hour-zones[0].InitializationHours+zones[0].AnnualHours)%zones[0].AnnualHours;
        frames=bridge.ResolveHour(hour,previousAirCelsius,1).ToDictionary(p=>p.Key,p=>p.Value with {Hour=sourceYearHour},StringComparer.Ordinal);previous=previousAirCelsius;
        j2.RequirePassiveHour(hour,zones[0].Boundary.OutdoorAirTemperatureCelsius[hour]);
        priorWet.Clear();baseline=bridge.DryCoilBoundaries(hour,1);Require(coils.All(c=>baseline.ContainsKey(c.AhuId))&&steam.All(c=>baseline.ContainsKey(c.AhuId)),"Unknown coil AHU");
        Require(coils.All(c=>!baseline[c.AhuId].Passive.FullMoistAirChain||c.Wet is null||c.Wet.FullEnthalpy),"Exact chain requires exact wet model");
        Require(steam.All(c=>!baseline[c.AhuId].Passive.FullMoistAirChain||c.FeedWaterCelsius.HasValue),"Exact chain requires feed-water enthalpy");
        pending=new(StringComparer.Ordinal);humidity=new(StringComparer.Ordinal);dew=new(StringComparer.Ordinal);MoistureConverged=true;
        var byZone=new Dictionary<string,Iso52016MultizoneZoneSource>(StringComparer.Ordinal);
        // Resolve all controller-owned inputs on the caller thread, then solve
        // the independent EN 16798-7 pressure frames without touching Stage J2.
        (VFrame Frame,double Room,double Outdoor,double Supply,double Cp) Prepare(Iso52016HourlySolverInput input)
        {
            var z=input.Zone.ZoneId;var outdoor=input.Boundary.OutdoorAirTemperatureCelsius[hour];
            Require(Math.Abs(frames[z].OutdoorTemperatureK-outdoor-273.15)<1e-8,"Airflow and thermal weather mismatch");
            var supply=bridge.PhysicalSupplyTemperatureC(hour,z)??throw new InvalidOperationException("R7H6D1-HOLD: missing AHU supply");
            if(HasTreatment)Require(Math.Abs(frames[z].ReferenceDensityKgM3-j2.DryAirReferenceDensityKgM3(z))<1e-10,"AHU and EN7 reference density mismatch");
            return (frames[z],previousAirCelsius[z],outdoor,supply,HasTreatment?j2.DryAirSpecificHeatJPerKgK(z):C.SpecificHeatDryAirJPerKgK);
        }
        C.HourBoundary Solve((VFrame Frame,double Room,double Outdoor,double Supply,double Cp) f)=>C.SolveHour(f.Frame,f.Room,f.Outdoor,f.Supply,f.Cp);
        void Publish(string z,C.HourBoundary actual)
        {
            pending.Add(z,actual);
            var x=j2.PreviewAuthoredHumidityRatio(hour,z,actual,1,bridge.PhysicalSurfaceWaterToVaporKg(hour,z));humidity.Add(z,x);
            dew.Add(z,J2.DewPointCelsius(Math.Max(x,j2.PreviousHumidityRatio[z]),bridge.AtmosphericPressurePa(hour,z)));
            byZone.Add(z,new(actual.EquivalentHWattsPerKelvin,actual.EquivalentSupplyTemperatureC,bridge.PhysicalLatentConvectiveWatts(hour,z),bridge.PhysicalLatentRadiantWatts(hour,z),"MODEL:R7H6D1:STAGEJ2:"+z){LocalSurfaceHeatWatts=bridge.LocalSurfaceHeatWatts(hour,z)});
        }
        if(zones.Count>=8&&Environment.ProcessorCount>1)
        {
            var inputs=zones.Select(Prepare).ToArray();var results=new C.HourBoundary[zones.Count];
            E4D2CpuScheduler.For(zones.Count,E4D2CpuScheduler.Recommend(zones.Count,zones.Count,8,operatorPhase:"ahu_pressure_parallel_batch"),CancellationToken.None,i=>results[i]=Solve(inputs[i]),CoupledHourlyPerformance.Measure,"ahu_pressure_parallel_batch");
            for(int i=0;i<zones.Count;i++)Publish(zones[i].Zone.ZoneId,results[i]);
        }
        else foreach(var input in zones)Publish(input.Zone.ZoneId,Solve(Prepare(input)));
        return new(hour,byZone);
    }
    internal static double DryHeatingRequest(J2.DryCoilBoundary b,double targetSupplyC,double waterSupplyC,double minimumApproachK)
    {
        var fanRise=b.Passive.SupplyC-b.Passive.MixedC;
        var target=Math.Min(targetSupplyC,waterSupplyC-minimumApproachK+fanRise);
        return Math.Max(0,target-b.Passive.SupplyC)*b.SensibleCapacityKwhPerK;
    }
    internal static double DryCoolingRequest(J2.DryCoilBoundary b,double targetSupplyC,double waterSupplyC,double minimumApproachK)
    {
        var fanRise=b.Passive.SupplyC-b.Passive.MixedC;
        var target=Math.Max(targetSupplyC,Math.Max(waterSupplyC+minimumApproachK,b.DewPointC)+fanRise);
        return Math.Max(0,-(target-b.Passive.SupplyC))*b.SensibleCapacityKwhPerK;
    }
    public IReadOnlyList<CircuitDemand> Requests(IReadOnlySet<string>? enabled=null)
    {
        using var phase=CoupledHourlyPerformance.Measure("ahu_treatment_request");
        Require(baseline is not null,"Missing passive supply boundary");
        CircuitDemand Request(CoupledHourlySolver.CoilControl c){var b=baseline![c.AhuId];Require(double.IsFinite(c.TargetSupplyCelsius)&&double.IsFinite(c.OutletCelsius)&&double.IsFinite(c.MaximumKw)&&c.MaximumKw>=0&&double.IsFinite(c.MinimumApproachK)&&c.MinimumApproachK>0&&c.Service is GeneratorService.Heating or GeneratorService.Cooling,"Invalid dry coil control");
            if(c.Reheat){var q=priorWet.TryGetValue(c.AhuId,out var state)?ReheatRequest(c,b,state):0;return new CircuitDemand(c.CircuitId,c.Service,enabled is not null&&!enabled.Contains(c.CircuitId)?0:q,c.OutletCelsius,c.Priority);}
            if(UseWet(c,b)){var w=MoistAirRuntime.WetRequest(b,c,ResolveWet(c,b));return new CircuitDemand(c.CircuitId,c.Service,enabled is not null&&!enabled.Contains(c.CircuitId)?0:w,c.OutletCelsius,c.Priority);}
            var heating=c.Service==GeneratorService.Heating;
            var fanRise=b.Passive.SupplyC-b.Passive.MixedC;
            var target=heating?Math.Min(c.TargetSupplyCelsius,c.OutletCelsius-c.MinimumApproachK+fanRise):Math.Max(c.TargetSupplyCelsius,Math.Max(c.OutletCelsius+c.MinimumApproachK,b.DewPointC)+fanRise);
            var demand=heating?DryHeatingRequest(b,c.TargetSupplyCelsius,c.OutletCelsius,c.MinimumApproachK):Math.Max(0,-(target-b.Passive.SupplyC))*b.SensibleCapacityKwhPerK;
            if(enabled is not null&&!enabled.Contains(c.CircuitId))demand=0;
            Require(heating||demand==0||c.OutletCelsius>=b.DewPointC,"Dry coil water below mixed-air dew point: wet coil model required");
            if(c.WaterSide is { } water)demand=Math.Min(demand,VentilationWaterSide.AvailableKw(water,b.SensibleCapacityKwhPerK,b.Passive.MixedC,c.OutletCelsius,heating,c.MinimumApproachK));
            return new CircuitDemand(c.CircuitId,c.Service,Math.Min(demand,c.MaximumKw),c.OutletCelsius,c.Priority);}
        CircuitDemand[] requests;
        if(coils.Count<8||Environment.ProcessorCount==1)requests=coils.Select(Request).ToArray();
        else
        {
            requests=new CircuitDemand[coils.Count];
            int workers=E4D2CpuScheduler.Recommend(coils.Count,coils.Sum(c=>c.Wet is null?1:8),32,operatorPhase:"ahu_request_parallel_batch");
            E4D2CpuScheduler.For(coils.Count,workers,CancellationToken.None,i=>requests[i]=Request(coils[i]),CoupledHourlyPerformance.Measure,"ahu_request_parallel_batch");
        }
        Require(coils.GroupBy(c=>c.AhuId).All(g=>g.Count(c=>!c.Reheat&&requests.Any(r=>r.Id==c.CircuitId&&r.DemandKw>0))<=1),"Conflicting AHU coil setpoints");return requests;
    }
    public Iso52016MultizoneHourPreview? Apply(int hour,IReadOnlyList<CanonicalHour.StepReceipt> steps)
    {
        using var phase=CoupledHourlyPerformance.Measure("ahu_treatment_apply");
        if(!HasTreatment)return null;
        var signed=new Dictionary<string,double>(StringComparer.Ordinal);
        var water=new List<VentilationWaterSide.Receipt>();
        var wetStates=new Dictionary<string,J2.SupplyState>(StringComparer.Ordinal);
        (J2.SupplyState? State,VentilationWaterSide.Receipt? Water) EvaluateCoil(CoupledHourlySolver.CoilControl c,int i,double hours,double q,int sign)
        {
            var b=baseline![c.AhuId];
            if(UseWet(c,b))
            {
                var result=MoistAirRuntime.WetResolve(hour,i,b,c,ResolveWet(c,b),q);
                return (result.State,result.Water);
            }
            if(c.WaterSide is not { } p)return (null,null);
            var r=VentilationWaterSide.Resolve(hour,i,c.CircuitId,c.AhuId,hours,p,b.SensibleCapacityKwhPerK,b.Passive.MixedC,b.Passive.SupplyC,c.OutletCelsius,sign>0,c.MinimumApproachK,q);
            J2.SupplyState? state=c.Wet is {AutomaticDryWet:true}&&coils.Any(x=>x.AhuId==c.AhuId&&x.Reheat)?
                b.Passive with {SupplyC=r.SupplyAirCelsius,ExecutedPostCoolingC=r.AirLeavingCelsius,ExecutedPostCoolingX=b.Passive.MixedX,CoolingCoilKwh=q}:null;
            return (state,r);
        }
        for(var i=0;i<steps.Count;i++)
        {
            var step=steps[i];var generation=step.Sequential?.Generation??step.Simultaneous!.Generation;
            VentilationWaterSide.ValidateActualPeak(step,physicalCoils);
            int plain=orderedCoils.Length-orderedCoils.Count(c=>c.Reheat);
            (J2.SupplyState? State,VentilationWaterSide.Receipt? Water)[]? evaluated=null;
            if(plain>=8&&Environment.ProcessorCount>1)
            {
                var energy=new double[plain];int work=0;
                for(int j=0;j<plain;j++)
                {
                    var c=orderedCoils[j];energy[j]=generation.Circuits.Single(d=>d.Id==c.CircuitId).Generators.Sum(g=>g.DeliveredKwh);
                    if(energy[j]>0)work+=c.Wet is not null?8:c.WaterSide is not null?1:0;
                }
                int workers=E4D2CpuScheduler.Recommend(plain,work,32,operatorPhase:"ahu_coil_parallel_batch");
                if(workers>1)
                {
                    var values=new (J2.SupplyState? State,VentilationWaterSide.Receipt? Water)[plain];
                    int substep=i;
                    if(E4D2CpuScheduler.TryFor(plain,workers,CancellationToken.None,j=>{
                        var c=orderedCoils[j];values[j]=EvaluateCoil(c,substep,step.Hours,energy[j],c.Service==GeneratorService.Heating?1:-1);
                    },CoupledHourlyPerformance.Measure,"ahu_coil_parallel_batch"))evaluated=values;
                }
            }
            for(int j=0;j<orderedCoils.Length;j++)
            {
                var c=orderedCoils[j];var receipt=generation.Circuits.Single(d=>d.Id==c.CircuitId);var q=receipt.Generators.Sum(g=>g.DeliveredKwh);var sign=c.Service==GeneratorService.Heating?1:-1;
                if(c.Reheat){var b=baseline![c.AhuId];var state=wetStates[c.AhuId];var cap=b.DryMassKg*G.MoistCp(b.AirCapacityKwhPerK/b.DryMassKg,state.SupplyX);var r=VentilationWaterSide.Resolve(hour,i,c.CircuitId,c.AhuId,step.Hours,c.WaterSide!,cap,state.ExecutedPostCoolingC!.Value,state.SupplyC,c.OutletCelsius,true,c.MinimumApproachK,q);water.Add(r);priorWet[c.AhuId]=state;wetStates[c.AhuId]=state with {SupplyC=state.SupplyC+q/cap,HeatingCoilKwh=q};continue;}
                Require(!signed.TryGetValue(c.AhuId,out var existing)||existing*q*sign>=0,"Heating/cooling reversal on one AHU within the hour needs time-resolved air treatment");signed[c.AhuId]=existing+sign*q;
                var result=evaluated is null?EvaluateCoil(c,i,step.Hours,q,sign):evaluated[j];
                if(result.State is not null)wetStates.Add(c.AhuId,result.State);
                if(result.Water is not null)water.Add(result.Water);
            }
        }
        pendingWater=water.AsReadOnly();
        var drySigned=signed.Where(x=>!wetStates.ContainsKey(x.Key)).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
        bridge.ApplyDryCoils(hour,baseline!,drySigned);
        if(wetStates.Count>0||steam.Count>0){
            var states=baseline!.ToDictionary(x=>x.Key,x=>{var b=x.Value;var q=drySigned.GetValueOrDefault(x.Key);return b.Passive with {SupplyC=b.Passive.SupplyC+q/b.SensibleCapacityKwhPerK,HeatingCoilKwh=Math.Max(0,q),CoolingCoilKwh=Math.Max(0,-q),ExecutedPostCoolingC=b.Passive.FullMoistAirChain?b.Passive.MixedC+Math.Min(0,q)/b.SensibleCapacityKwhPerK:null};},StringComparer.Ordinal);
            foreach(var (id,state) in wetStates)states[id]=state;
            J2.SupplyState SteamState(MoistAirRuntime.SteamControl control){var b=baseline![control.AhuId];var c=control;if(control.ZoneControl is { } rh){Require(j2.ServesZone(control.AhuId,rh.ZoneId),"Humidity control zone not served by AHU");c=control with {TargetHumidityRatio=MoistAirRuntime.HumidityTarget(control.TargetHumidityRatio,j2.PreviousHumidityRatio[rh.ZoneId],previous![rh.ZoneId],b.PressurePa,rh)};}return MoistAirRuntime.Steam(b,states[c.AhuId],c);}
            // Steam ownership is unique (validated at construction); read the states
            // concurrently, then mutate the dictionary only after joining workers.
            if(steam.Count>=16&&Environment.ProcessorCount>1)
            {
                var values=new J2.SupplyState[steam.Count];
                E4D2CpuScheduler.For(steam.Count,E4D2CpuScheduler.Recommend(steam.Count,steam.Count,16,operatorPhase:"ahu_steam_parallel_batch"),CancellationToken.None,i=>values[i]=SteamState(steam[i]),CoupledHourlyPerformance.Measure,"ahu_steam_parallel_batch");
                for(int i=0;i<steam.Count;i++)states[steam[i].AhuId]=values[i];
            }
            else foreach(var control in steam)states[control.AhuId]=SteamState(control);
            bridge.ApplyMoistTreatment(hour,states);
        }
        MoistureConverged=coils.Where(c=>c.Reheat).All(c=>{var b=baseline![c.AhuId];var state=priorWet[c.AhuId];var next=ReheatRequest(c,b,state);var step=steps.Single();return Math.Abs(step.Coils.Single(x=>x.Id==c.CircuitId).DemandKw-next)<=1e-8;});
        var byZone=new Dictionary<string,Iso52016MultizoneZoneSource>(StringComparer.Ordinal);
        // Preview owns the hourly pressure solve. The source frame, weather,
        // previous accepted air and mass flows are fixed throughout treatment.
        using(CoupledHourlyPerformance.Measure("ahu_fixed_airflow_projection"))
        foreach(var input in zones)
        {
            var z=input.Zone.ZoneId;
            var actual=C.ReprojectFixedAirflow(pending![z],previous![z],bridge.PhysicalSupplyTemperatureC(hour,z)!.Value);
            pending[z]=actual;
            var x=j2.PreviewAuthoredHumidityRatio(hour,z,actual,1,bridge.PhysicalSurfaceWaterToVaporKg(hour,z));
            var old=humidity![z];MoistureConverged &= Math.Abs(old-x)<=1e-10;humidity[z]=x;
            // Preceding accepted humidity and ambient pressure are fixed for
            // this hour. Identical trial humidity has identical dew point.
            if(BitConverter.DoubleToInt64Bits(old)!=BitConverter.DoubleToInt64Bits(x))
                dew![z]=J2.DewPointCelsius(Math.Max(x,j2.PreviousHumidityRatio[z]),bridge.AtmosphericPressurePa(hour,z));
            byZone.Add(z,new(actual.EquivalentHWattsPerKelvin,actual.EquivalentSupplyTemperatureC,bridge.PhysicalLatentConvectiveWatts(hour,z),bridge.PhysicalLatentRadiantWatts(hour,z),"MODEL:R7H6D1:STAGEJ2:"+z){LocalSurfaceHeatWatts=bridge.LocalSurfaceHeatWatts(hour,z)});
        }
        return new(hour,byZone);
    }
    internal double AcceptedVapourPressure(int hour,string zone)
    {
        Require(hour>=0&&hour==Accepted.Count-1&&acceptedPressure is not null,"Comfort requires latest accepted humidity");
        var x=Accepted[hour].EndHumidityRatio[zone];return acceptedPressure![zone]*x/(.62198+x);
    }
    public double DewPoint(string zone)=>dew?[zone]??throw new InvalidOperationException("R7H6D1-HOLD: no pending humidity state");
    public void CommitAcceptedHour(int hour,IReadOnlyDictionary<string,double> previousAirCelsius,Iso52016UnifiedMultizoneMatrix.HourResult accepted)
    {
        using var phase=CoupledHourlyPerformance.Measure("ahu_commit");
        Require(hour==Accepted.Count&&pending is not null&&humidity is not null,"Missing ventilation candidate");
        var fans=bridge.PendingFanDeviceElectricityKwh(hour);
        var pressure=zones.ToDictionary(z=>z.Zone.ZoneId,z=>bridge.AtmosphericPressurePa(hour,z.Zone.ZoneId),StringComparer.Ordinal);
        bridge.ConfirmHour(hour,pending!,previousAirCelsius,1,accepted.AirTemperatureCelsius);
        var receipt=j2.Completed[^1];
        Require(receipt.PreparedStep==hour&&receipt.EndHumidityRatio.All(x=>Math.Abs(x.Value-humidity![x.Key])<1e-10),"Humidity preview/commit mismatch");
        Require(fans.Count==receipt.FanElectricityByDeviceKwh.Count&&fans.All(f=>Math.Abs(f.Value-receipt.FanElectricityByDeviceKwh[f.Key])<1e-10),"Fan preview/commit mismatch");
        acceptedPressure=pressure;localAccepted?.Add(receipt);AcceptedWater.AddRange(pendingWater);pendingWater=[];pending=null;humidity=null;dew=null;
    }
}

/// <summary>Dry counterflow water/air coil. Fixed declared water flow while active;
/// effective conductance may modulate from zero to rated UA. No pump or latent model.</summary>
public static class VentilationWaterSide
{
    public sealed record Parameters(double UaWPerK,double WaterMassFlowKgPerHour,double WaterSpecificHeatKwhPerKgK=.001163);
    public sealed record Receipt(int Hour,int Substep,string CircuitId,string AhuId,double Hours,double SignedKwh,double AvailableKw,double WaterSupplyCelsius,double? WaterReturnCelsius,double WaterMassKg,double AirLeavingCelsius,double SupplyAirCelsius,double ResidualKwh);
    private static void Require(bool valid,string reason){if(!valid)throw new InvalidOperationException("D1B2-HOLD: "+reason);}
    public static double ReheatRequest(J2.DryCoilBoundary b,J2.SupplyState state,Parameters p,double target,double maximumKw,double waterIn,double approach)
    {
        var cap=b.DryMassKg*G.MoistCp(b.AirCapacityKwhPerK/b.DryMassKg,state.SupplyX);
        return Math.Min(maximumKw,Math.Min(Math.Max(0,target-state.SupplyC)*cap,AvailableKw(p,cap,state.ExecutedPostCoolingC!.Value,waterIn,true,approach)));
    }
    public static double AvailableKw(Parameters p,double airCapacityKwPerK,double airIn,double waterIn,bool heating,double approach)
    {
        Require(new[]{p.UaWPerK,p.WaterMassFlowKgPerHour,p.WaterSpecificHeatKwhPerKgK,airCapacityKwPerK,airIn,waterIn,approach}.All(double.IsFinite)&&p.UaWPerK>=0&&p.WaterMassFlowKgPerHour>=0&&p.WaterSpecificHeatKwhPerKgK>0&&airCapacityKwPerK>=0&&approach>0,"Invalid coil flow, UA or approach");
        double cw=p.WaterMassFlowKgPerHour*p.WaterSpecificHeatKwhPerKgK;
        Require(double.IsFinite(cw),"Nonfinite water capacity rate");
        double cmin=Math.Min(cw,airCapacityKwPerK),cmax=Math.Max(cw,airCapacityKwPerK),gap=(heating?1:-1)*(waterIn-airIn);
        if(cmin==0||p.UaWPerK==0||gap<=approach)return 0;
        double cr=cmin/cmax,ntu=p.UaWPerK/1000/cmin;
        double exp=Math.Exp(-ntu*(1-cr));
        double z=ntu*(1-cr);
        double oneMinusExp=z<1e-5?z*(1-z/2+z*z/6):1-exp;
        double eps=Math.Abs(1-cr)<1e-8?(double.IsPositiveInfinity(ntu)?1:ntu/(1+ntu)):oneMinusExp/(1-cr+cr*oneMinusExp);
        double q=cmin*Math.Min(eps*gap,gap-approach);
        Require(double.IsFinite(q)&&q>=0,"Invalid heat transfer limit");return q;
    }
    public static Receipt Resolve(int hour,int substep,string circuit,string ahu,double hours,Parameters p,double airCapacityKwPerK,double airIn,double passiveSupply,double waterIn,bool heating,double approach,double deliveredKwh)
    {
        double max=AvailableKw(p,airCapacityKwPerK,airIn,waterIn,heating,approach);
        Require(double.IsFinite(hours)&&hours>0&&hours<=1&&double.IsFinite(passiveSupply)&&double.IsFinite(deliveredKwh)&&deliveredKwh>=0&&deliveredKwh<=max*hours+1e-9,"Actual coil transfer exceeds physical bound");
        double signed=(heating?1:-1)*deliveredKwh;
        double mass=deliveredKwh>0?p.WaterMassFlowKgPerHour*hours:0;
        double? ret=mass>0?waterIn-signed/(mass*p.WaterSpecificHeatKwhPerKgK):null;
        double rise=deliveredKwh>0?signed/(airCapacityKwPerK*hours):0;
        double residual=(ret.HasValue?mass*p.WaterSpecificHeatKwhPerKgK*(waterIn-ret.Value):0)-signed;
        Require(double.IsFinite(residual)&&Math.Abs(residual)<=1e-8*Math.Max(1,deliveredKwh),"Water-side enthalpy closure");
        if(ret.HasValue)Require((heating?1:-1)*(ret.Value-airIn)>=approach-1e-8&&(heating?1:-1)*(waterIn-(airIn+rise))>=approach-1e-8,"Coil terminal approach violated");
        return new(hour,substep,circuit,ahu,hours,signed,max,waterIn,ret,mass,airIn+rise,passiveSupply+rise,residual);
    }
    // Conservative coincident-peak admission for physical coils: coil and tank charging
    // use constant dispatched power; direct emitter duty is not allowed to hide peak overload.
    internal static void ValidateActualPeak(CanonicalHour.StepReceipt step,IReadOnlySet<string> physicalCoils)
    {
        var gen=step.Sequential?.Generation??step.Simultaneous!.Generation;
        var branches=step.Sequential is { } seq?seq.HeatingCircuits.Concat(seq.CoolingCircuits):step.Simultaneous!.Heating.Concat(step.Simultaneous.Cooling);
        var active=gen.Circuits.Where(c=>physicalCoils.Contains(c.Id)).SelectMany(c=>c.Generators).Where(g=>g.DeliveredKwh>0).Select(g=>g.GeneratorId).ToHashSet(StringComparer.Ordinal);
        foreach(var id in active)
        {
            double peak=0;
            foreach(var d in gen.Circuits)
            {
                var allocation=d.Generators.SingleOrDefault(g=>g.GeneratorId==id);if(allocation is null||allocation.DeliveredKwh<=0)continue;
                var branch=branches.SingleOrDefault(c=>c.Id==d.Id);
                if(branch is null){peak+=allocation.CapacityFraction;continue;}
                if(branch.Distribution is { } dist)
                {Require(dist.OnHours>0,"Positive pipe delivery without operating time");peak+=allocation.CapacityFraction*step.Hours/dist.OnHours;continue;}
                var terminals=branch.Terminals.Where(t=>t.DeliveredKwh>0).ToArray();var q=terminals.Sum(t=>t.DeliveredKwh);
                Require(q>0&&terminals.All(t=>t.OnHours>0),"Positive circuit delivery without emitter operating time");
                peak+=allocation.CapacityFraction*step.Hours*terminals.Sum(t=>t.DeliveredKwh/t.OnHours)/q;
            }
            Require(double.IsFinite(peak)&&peak<=1+1e-8,"Coincident generator peak exceeds capacity: "+id);
        }
    }
    internal static void ValidateSharedOutlets(EquipmentAdmission.Snapshot snapshot,IReadOnlyList<CircuitDemand> requests,IReadOnlyList<CircuitDemand> coils)
    {
        Require(coils.All(c=>c.Service is GeneratorService.Heating or GeneratorService.Cooling)&&coils.Select(c=>c.Id).Distinct(StringComparer.Ordinal).Count()==coils.Count,"Invalid coil requests");
        foreach(var g in snapshot.Plants.SelectMany(p=>p.Plant.Generators))
        foreach(var cooling in new[]{false,true})
        {
            var active=requests.Where(d=>(d.Service==GeneratorService.Cooling)==cooling&&d.DemandKw>0&&BuildingDispatcher.Connected(g,d)).ToArray();
            if(active.Any(d=>coils.Any(c=>c.Id==d.Id)))Require(active.Select(d=>d.SinkCelsius).Distinct().Count()<=1,"Shared coil/header outlet mismatch; use distinct physical substeps");
        }
    }
}

/// <summary>Source-compatible constant-cp/constant-latent enthalpy model. Wet
/// contact factor is independently declared, not inferred from dry UA.</summary>
public static class MoistAirRuntime
{
    public sealed record WetParameters(double ApparatusDewPointCelsius,double BypassFraction,double TargetHumidityRatio) { public bool FullEnthalpy {get;init;} public bool AutomaticDryWet {get;init;} public ZoneHumidityControl? ZoneControl {get;init;} }
    public sealed record ZoneHumidityControl(string ZoneId,double TargetRelativeHumidity,double Gain=1);
    public static double HumidityTarget(double baseline,double zoneRatio,double zoneC,double pressure,ZoneHumidityControl control)
    {
        Require(double.IsFinite(control.TargetRelativeHumidity)&&control.TargetRelativeHumidity>0&&control.TargetRelativeHumidity<1&&double.IsFinite(control.Gain)&&control.Gain>=0,"Invalid zone humidity control");
        var sat=J2.SaturationHumidityRatio(zoneC,pressure);var pv=pressure*sat/(.62198+sat)*control.TargetRelativeHumidity;var target=.62198*pv/(pressure-pv);
        return Math.Clamp(baseline+control.Gain*(target-zoneRatio),0,.099);
    }
    private static double Heat(J2.DryCoilBoundary b,WetParameters p,double dt,double dx,double f)=>p.FullEnthalpy?G.WetCoolingKwh(b.DryMassKg,b.AirCapacityKwhPerK/b.DryMassKg,b.Passive.MixedC,b.Passive.MixedX,b.Passive.MixedC-f*dt,b.Passive.MixedX-f*dx,p.ApparatusDewPointCelsius):f*(b.AirCapacityKwhPerK*dt+b.DryMassKg*b.EvaporationKwhKg*dx);
    public sealed record SteamControl(string AhuId,double TargetHumidityRatio,double MaximumElectricKw) { public double? FeedWaterCelsius {get;init;} public bool Evaporative {get;init;} public double? MaximumWaterKg {get;init;} public ZoneHumidityControl? ZoneControl {get;init;} public ColdSteamPreheat? VerifiedColdPreheat {get;init;} [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] public bool AfterHeating {get;init;} [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public HighPressureHumidifierPump.Specification? AtomizationPump {get;init;} }
    public sealed record ColdSteamPreheat(double MaximumElectricKw,double TargetInletCelsius,string Evidence);
    public sealed record WetResult(J2.SupplyState State,VentilationWaterSide.Receipt Water,double CondensateKg,double SensibleKwh,double LatentKwh);
    private static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException("D1C-HOLD: "+why);}
    private static (double Dt,double Dx,double Q,double Max) Limit(J2.DryCoilBoundary b,CoupledHourlySolver.CoilControl c,WetParameters p)
    {
        var w=c.WaterSide??throw new InvalidOperationException("D1C-HOLD: wet water side required");
        Require(new[]{p.ApparatusDewPointCelsius,p.BypassFraction,p.TargetHumidityRatio,c.TargetSupplyCelsius,c.OutletCelsius,c.MaximumKw,c.MinimumApproachK,w.WaterMassFlowKgPerHour,w.WaterSpecificHeatKwhPerKgK,b.AirCapacityKwhPerK,b.DryMassKg,b.EvaporationKwhKg,b.PressurePa}.All(double.IsFinite)&&p.BypassFraction>=0&&p.BypassFraction<=1&&p.TargetHumidityRatio>=0&&p.TargetHumidityRatio<.1&&c.MaximumKw>=0&&c.MinimumApproachK>0&&w.WaterMassFlowKgPerHour>=0&&w.WaterSpecificHeatKwhPerKgK>0&&b.AirCapacityKwhPerK>0&&b.DryMassKg>0&&b.EvaporationKwhKg>0&&p.ApparatusDewPointCelsius>=c.OutletCelsius+c.MinimumApproachK&&p.ApparatusDewPointCelsius<=b.Passive.MixedC,"Invalid wet contact boundary");
        var dt=(1-p.BypassFraction)*(b.Passive.MixedC-p.ApparatusDewPointCelsius);
        var dx=(1-p.BypassFraction)*Math.Max(0,b.Passive.MixedX-J2.SaturationHumidityRatio(p.ApparatusDewPointCelsius,b.PressurePa));
        Require(!p.FullEnthalpy||p.ApparatusDewPointCelsius>=0,"Exact liquid condensate requires nonfreezing drain");
        var q=Heat(b,p,dt,dx,1);
        var cw=w.WaterMassFlowKgPerHour*w.WaterSpecificHeatKwhPerKgK;
        var max=Math.Min(c.MaximumKw,Math.Min(q,cw*Math.Max(0,b.Passive.MixedC-c.OutletCelsius-c.MinimumApproachK)));
        Require(double.IsFinite(max)&&max>=0,"Invalid wet capacity");return(dt,dx,q,max);
    }
    public static bool SelectWet(J2.DryCoilBoundary b,CoupledHourlySolver.CoilControl c,WetParameters p)
    {
        Require(p.FullEnthalpy&&c.WaterSide is not null&&double.IsFinite(p.ApparatusDewPointCelsius)&&double.IsFinite(c.OutletCelsius),"Automatic regime requires exact declared wet and dry performance");
        if(c.OutletCelsius>=b.DewPointC)return false;
        Require(p.ApparatusDewPointCelsius<b.DewPointC,"Below-dew-point water with noncondensing ADP requires resolved surface model");
        return true;
    }
    public static double WetRequest(J2.DryCoilBoundary b,CoupledHourlySolver.CoilControl c,WetParameters p)
    {
        var l=Limit(b,c,p);var dt=Math.Max(0,b.Passive.SupplyC-c.TargetSupplyCelsius);var dx=Math.Max(0,b.Passive.MixedX-p.TargetHumidityRatio);
        var f=Math.Max(l.Dt>0?dt/l.Dt:0,l.Dx>0?dx/l.Dx:0);
        return Math.Min(l.Max,Heat(b,p,l.Dt,l.Dx,Math.Min(1,f)));
    }
    public static WetResult WetResolve(int hour,int substep,J2.DryCoilBoundary b,CoupledHourlySolver.CoilControl c,WetParameters p,double q)
    {
        var l=Limit(b,c,p);Require(double.IsFinite(q)&&q>=0&&q<=WetRequest(b,c,p)+1e-9,"Wet delivery exceeds admissible request");
        var f=l.Q>0?q/l.Q:0;
        if(p.FullEnthalpy&&q>0){double lo=0,hi=1;for(int i=0;i<60;i++){var mid=(lo+hi)/2;if(Heat(b,p,l.Dt,l.Dx,mid)<q)lo=mid;else hi=mid;}f=(lo+hi)/2;}
        var t=b.Passive.MixedC-f*l.Dt;var x=b.Passive.MixedX-f*l.Dx;
        Require(x<=J2.SaturationHumidityRatio(t,b.PressurePa)+1e-8,"Contact-line exit supersaturated; explicit droplet model required");
        var sensible=(p.FullEnthalpy?b.DryMassKg*G.MoistCp(b.AirCapacityKwhPerK/b.DryMassKg,b.Passive.MixedX):b.AirCapacityKwhPerK)*f*l.Dt;var condensate=b.DryMassKg*f*l.Dx;var latent=p.FullEnthalpy?condensate*(2501.0/3600+1.86/3600*t-4.186/3600*p.ApparatusDewPointCelsius):condensate*b.EvaporationKwhKg;
        var w=c.WaterSide!;var mass=q>0?w.WaterMassFlowKgPerHour:0;double? ret=mass>0?c.OutletCelsius+q/(mass*w.WaterSpecificHeatKwhPerKgK):null;
        var residual=(ret.HasValue?mass*w.WaterSpecificHeatKwhPerKgK*(ret.Value-c.OutletCelsius):0)-sensible-latent;
        Require(Math.Abs(residual)<1e-8&&Math.Abs(q-sensible-latent)<1e-8,"Wet energy balance");
        var supply=t+(b.Passive.SupplyC-b.Passive.MixedC)*(p.FullEnthalpy?b.SensibleCapacityKwhPerK/(b.DryMassKg*G.MoistCp(b.AirCapacityKwhPerK/b.DryMassKg,x)):1);
        var state=b.Passive with {SupplyC=supply,SupplyX=x,CoolingCoilKwh=q,ExecutedPostCoolingC=t,ExecutedPostCoolingX=x,CondensateDrainCelsius=p.FullEnthalpy?p.ApparatusDewPointCelsius:null};
        return new(state,new(hour,substep,c.CircuitId,c.AhuId,1,-q,l.Max,c.OutletCelsius,ret,mass,t,supply,residual),condensate,sensible,latent);
    }
    // Ideal electric steam: the native constant evaporation enthalpy is purchased
    // once. Feed-water sensible heating and equipment losses are out of scope.
    public static J2.SupplyState Steam(J2.DryCoilBoundary b,J2.SupplyState state,SteamControl c)
    {
        Require(double.IsFinite(c.TargetHumidityRatio)&&c.TargetHumidityRatio>=0&&c.TargetHumidityRatio<.1&&double.IsFinite(c.MaximumElectricKw)&&c.MaximumElectricKw>=0,"Invalid steam control");
        Require(b.DryMassKg>0&&b.EvaporationKwhKg>0,"Invalid steam dry-air boundary");
        Require(c.AtomizationPump is null||c.FeedWaterCelsius.HasValue&&c.Evaporative&&c.AfterHeating,"Atomization pump requires exact liquid feed");
        Require((!c.Evaporative&&!c.AfterHeating)||c.FeedWaterCelsius.HasValue,"Exact humidifier requires feed-water temperature");
        if(c.FeedWaterCelsius is double feed){
            Require(double.IsFinite(feed)&&feed>=0&&feed<=100&&(!c.Evaporative||c.MaximumElectricKw==0)&&c.MaximumWaterKg is double limit&&double.IsFinite(limit)&&limit>=0,"Exact humidifier requires water limit, liquid feed and ideal zero-power evaporative mode");
            Require(c.AtomizationPump is null||c.Evaporative&&c.AfterHeating&&b.Passive.FullMoistAirChain,"Atomization pump requires exact sequential evaporative mode");
            var effectiveFeed=c.AtomizationPump?.NozzleFeedCelsius(feed)??feed;
            var cp=b.AirCapacityKwhPerK/b.DryMassKg;var x0=state.SupplyX;var mixed=b.Passive.MixedC;var t0=mixed;var preheat=0d;
            if(c.AfterHeating){Require(b.Passive.FullMoistAirChain&&state.FullMoistAirChain&&state.CoolingCoilKwh==0&&Math.Abs(x0-b.Passive.MixedX)<1e-10&&c.VerifiedColdPreheat is null,"Sequential humidifier requires exact heating-only state");t0=mixed+state.HeatingCoilKwh/(b.DryMassKg*G.MoistCp(cp,x0));}
            if(c.VerifiedColdPreheat is {} heater){Require(!c.Evaporative&&b.Passive.FullMoistAirChain&&double.IsFinite(heater.MaximumElectricKw)&&heater.MaximumElectricKw>=0&&double.IsFinite(heater.TargetInletCelsius)&&heater.TargetInletCelsius>=0&&heater.TargetInletCelsius<=50&&!string.IsNullOrWhiteSpace(heater.Evidence)&&(heater.Evidence.StartsWith("MODEL:EXECUTED:",StringComparison.Ordinal)||heater.Evidence.StartsWith("MEASURED:",StringComparison.Ordinal)),"Invalid verified cold steam preheater");if(mixed<0){preheat=b.DryMassKg*G.MoistCp(cp,x0)*(heater.TargetInletCelsius-mixed);Require(preheat<=heater.MaximumElectricKw,"Cold steam preheater capacity insufficient");t0=heater.TargetInletCelsius;}}
            Require(t0>=0&&t0<=50,"Exact liquid-water treatment requires nonfreezing inlet");var fanKwh=b.SensibleCapacityKwhPerK*(b.Passive.SupplyC-mixed);var waterLimit=c.MaximumWaterKg!.Value;
            if(!c.Evaporative)waterLimit=Math.Min(waterLimit,c.MaximumElectricKw/(G.SteamEnthalpy-G.LiquidEnthalpy(feed)));
            double low=x0,high=Math.Max(x0,Math.Min(c.TargetHumidityRatio,x0+waterLimit/b.DryMassKg));
            double Temp(double x)=>G.HumidifiedTemperature(cp,t0,x0,x,effectiveFeed,!c.Evaporative);
            for(int i=0;i<60;i++){var mid=(low+high)/2;var tm=Temp(mid);if(tm>=0&&tm<=50&&mid<=J2.SaturationHumidityRatio(tm,b.PressurePa))low=mid;else high=mid;}
            var xNew=low;var t=Temp(xNew);var pump=c.AtomizationPump?.Execute(feed,b.DryMassKg*(xNew-x0));return state with {SupplyC=t+fanKwh/(b.DryMassKg*G.MoistCp(cp,xNew)),SupplyX=xNew,HumidifierWaterKg=b.DryMassKg*(xNew-x0),ExecutedSteam=!c.Evaporative,HumidifierFeedWaterCelsius=effectiveFeed,HumidifierAfterHeating=c.AfterHeating,HumidifierPreheatElectricKwh=preheat,AtomizationPump=pump,AuxiliaryElectricKwh=state.AuxiliaryElectricKwh+preheat+(pump?.ElectricKwh??0)};
        }
        var x=Math.Max(state.SupplyX,Math.Min(c.TargetHumidityRatio,Math.Min(J2.SaturationHumidityRatio(state.SupplyC-(b.Passive.SupplyC-b.Passive.MixedC),b.PressurePa),state.SupplyX+c.MaximumElectricKw/(b.DryMassKg*b.EvaporationKwhKg))));
        return state with {SupplyX=x,HumidifierWaterKg=b.DryMassKg*(x-state.SupplyX),ExecutedSteam=true};
    }
}
