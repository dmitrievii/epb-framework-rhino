using Dispatch = IVANCALC.Eaw.Core.TechnicalSystems.EawGeneratorDispatch;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;

/// <summary>Research/qualification hourly plant dispatcher. NOT the accepted WP-21
/// coupled-hour authority until service topology, pumps, emission and storage are wired
/// with source-exact ownership. It never posts an independent energy ledger.</summary>
public static class GeneratorHourlyDispatcher
{
    private const double Eps=1e-8;
    private sealed class Machine
    {
        public readonly PhysicalGenerator Unit;
        public double RemainingFraction=1;
        public double H,C,D,Internal,InternalImport,Input,Environment,Rejected,Loss;
        public bool AuxiliaryPosted;
        public double HeatingInput,CoolingInput,DhwInput,IntermediateInput,SharedAuxiliaryInput;
        public GeneratorService Mode=GeneratorService.None;
        public double? ActiveHeatingOutletCelsius;
        public double? ActiveCoolingOutletCelsius;
        public GeneratorService ActiveHeatingService;
        public readonly HashSet<string> Methods=new(StringComparer.Ordinal);
        public Machine(PhysicalGenerator unit){Unit=unit;}
        public GeneratorUnitHour Result()=>new(Unit.Id,Unit.Technology,H,C,D,Internal,Input,
            Environment,Rejected,Loss,string.Join(" | ",Methods.Order()))
        {IntermediateImportKwh=InternalImport,ServiceCarrier=new(HeatingInput,CoolingInput,DhwInput,IntermediateInput,SharedAuxiliaryInput)};
    }
    private sealed record Candidate(Machine Machine,GeneratorPerformance Performance,
        GeneratorPerformanceEvaluator.Point Point,double MaxKw,double MinimumKw,GeneratorPerformanceEvaluator.Prepared? Prepared);
    private sealed record Allocation(Candidate Candidate,double Kw,double CarrierPerKwh);

    public static IReadOnlyList<GeneratorHourResult> ExecuteSeries(PhysicalGenerationPlant plant,IReadOnlyList<GeneratorHourRequest> hours)
    {
        ArgumentNullException.ThrowIfNull(hours);
        return Array.AsReadOnly(hours.Select(h=>Step(plant,h)).ToArray());
    }

    public static GeneratorHourResult Step(PhysicalGenerationPlant plant,GeneratorHourRequest request) => StepCore(plant,request,null,null);

    // One machine state per physical generator for the entire hour, irrespective of circuit count.
    internal static GeneratorHourResult StepCircuits(PhysicalGenerationPlant plant,double duration,double outdoor,IReadOnlyList<CircuitDemand> demands,List<CircuitDelivery> deliveries)
        =>StepCircuits(plant,duration,outdoor,demands,deliveries,null);
    internal static GeneratorHourResult StepCircuits(PhysicalGenerationPlant plant,double duration,double outdoor,
        IReadOnlyList<CircuitDemand> demands,List<CircuitDelivery> deliveries,PreparedPlant.Group? prepared)
    {
        var request=new GeneratorHourRequest(duration,outdoor,
            demands.Where(x=>x.Service==GeneratorService.Heating).Sum(x=>x.DemandKw),
            demands.Where(x=>x.Service==GeneratorService.Cooling).Sum(x=>x.DemandKw),
            demands.Where(x=>x.Service==GeneratorService.Dhw).Sum(x=>x.DemandKw),0,0,0);
        return StepCore(plant,request,demands,deliveries,prepared);
    }
    private static GeneratorHourResult StepCore(PhysicalGenerationPlant plant,GeneratorHourRequest request,
        IReadOnlyList<CircuitDemand>? circuits,List<CircuitDelivery>? deliveries,PreparedPlant.Group? prepared=null)
    {
        using var phase=CoupledHourlyPerformance.Measure("plant_generator_dispatch");
        if(prepared is null){GenerationPlantValidator.Validate(plant);GeneratorTemplates.RequireQualified(plant);}
        else if(!ReferenceEquals(plant,prepared.Definition.Plant))throw new InvalidOperationException("E4B2: foreign prepared plant");
        foreach(var (name,value) in new[]{("duration",request.DurationHours),("outdoor",request.OutdoorCelsius),
            ("heating",request.HeatingDemandKw),("cooling",request.CoolingDemandKw),("DHW",request.DhwDemandKw),
            ("heating sink",request.HeatingSinkCelsius),("cooling sink",request.CoolingSinkCelsius),
            ("DHW sink",request.DhwSinkCelsius)})
            GenerationPlantValidator.Require(double.IsFinite(value) &&
                (name is not ("duration" or "heating" or "cooling" or "DHW") || value>=0) &&
                (name!="duration" || value>0),"R7C-H01",$"Invalid hour {name}");
        var dt=request.DurationHours;
        var byId=plant.Generators.ToDictionary(g=>g.Id,g=>new Machine(g),StringComparer.Ordinal);
        var remain=new Dictionary<GeneratorService,double>
        {
            [GeneratorService.Heating]=request.HeatingDemandKw,
            [GeneratorService.Cooling]=request.CoolingDemandKw,
            [GeneratorService.Dhw]=request.DhwDemandKw
        };
        // A serial booster's condenser heat is assigned to the requested service,
        // while its evaporator heat remains an INTERNAL transfer from a source plant.
        // First implementation: single root->booster, no fabricating pipe/HX losses.
        if(plant.Arrangement==GeneratorArrangement.SerialBooster)
        {
            GenerationPlantValidator.Require(circuits is null,"R7H3B-01","Serial booster circuit dispatch is not qualified");
            var booster=plant.Generators.Single(x=>x.SourceGeneratorId is not null);
            var source=plant.Generators.Single(x=>x.Id==booster.SourceGeneratorId);
            foreach(var service in plant.Priority)
            {
                if(!booster.Services.HasFlag(service) || service==GeneratorService.Cooling || remain[service]<=Eps)continue;
                var sink=Sink(service);
                var b=Find(booster,service,sink,booster.IntermediateSinkCelsius);
                var s=Find(source,GeneratorService.Heating,booster.IntermediateSinkCelsius!.Value,null);
                if(b is null||s is null)continue;
                GenerationPlantValidator.Require(b.Point.CopOrEer>1,"R7C-H02","Booster COP must exceed 1");
                var evaporatorShare=1-1/b.Point.CopOrEer;
                var maxBySource=s.MaxKw/evaporatorShare;
                var dhwKw=Math.Min(remain[service],Math.Min(b.MaxKw,maxBySource));
                var sourceKw=dhwKw*evaporatorShare;
                if(dhwKw+Eps<b.MinimumKw || sourceKw+Eps<s.MinimumKw)continue;
                Commit(s,sourceKw,GeneratorService.None,true);
                Commit(b,dhwKw,service,false,true);
                remain[service]-=dhwKw;
                // The booster source energy from the first stage is not ambient heat.
                byId[booster.Id].Environment-=sourceKw*dt;
                byId[booster.Id].InternalImport+=sourceKw*dt;
                byId[booster.Id].Methods.Add("Booster evaporator heat transferred from "+source.Id+
                    "; ideal intermediate HX, explicit source temperature");
            }
        }
        // Once internal coupling is served, coordinate remaining H, C, DHW requests
        // from the same physical generator capacity budget and mode interlock.
        if(circuits is not null)
        {
            foreach(var service in plant.Priority)
            foreach(var demand in circuits.Where(x=>x.Service==service).OrderBy(x=>x.Priority).ThenBy(x=>x.Id,StringComparer.Ordinal))
            {
                var left=demand.DemandKw;
                var rows=new List<GeneratorDelivery>();
                var candidates=(prepared is null?plant.Generators.Where(g=>BuildingDispatcher.Connected(g,demand)):prepared.Suppliers(demand))
                    .Select(g=>Find(g,service,demand.SinkCelsius,null)).OfType<Candidate>().ToArray();
                // Parallel bivalence: primary first, backup only for residual demand.
                // Alternative eligibility is enforced by Find using the existing R7C policy.
                var groups=plant.Arrangement==GeneratorArrangement.BivalentParallel
                    ? new[]{candidates.Where(x=>x.Machine.Unit.Id==plant.PrimaryGeneratorId).ToArray(),
                            candidates.Where(x=>x.Machine.Unit.Id!=plant.PrimaryGeneratorId).ToArray()}
                    : new[]{candidates};
                foreach(var group in groups)
                foreach(var allocation in Select(group,left,plant.Strategy))
                {
                    Commit(allocation.Candidate,allocation.Kw,service,false,sinkOverride:demand.SinkCelsius);
                    left-=allocation.Kw;
                    rows.Add(new(allocation.Candidate.Machine.Unit.Id,allocation.Kw*dt,
                        allocation.Kw/allocation.Candidate.Point.CapacityKw));
                }
                remain[service]-=demand.DemandKw-Math.Max(0,left);
                deliveries!.Add(new(demand.Id,service,demand.DemandKw*dt,Math.Max(0,left)*dt,rows.AsReadOnly()));
            }
        }
        else foreach(var service in plant.Priority)
        {
            if(remain[service]<=Eps)continue;
            var sink=Sink(service);
            var candidates=plant.Generators.Where(g=>g.SourceGeneratorId is null)
                .Select(g=>Find(g,service,sink,null)).OfType<Candidate>().ToArray();
            var allocations=Select(candidates,remain[service],plant.Strategy);
            foreach(var allocation in allocations)
            {
                Commit(allocation.Candidate,allocation.Kw,service,false);
                remain[service]-=allocation.Kw;
            }
        }
        var result=new GeneratorHourResult(byId.Values.OrderBy(x=>x.Unit.Id,StringComparer.Ordinal)
                .Select(x=>x.Result()).ToArray(),
            request.HeatingDemandKw*dt,request.CoolingDemandKw*dt,request.DhwDemandKw*dt,
            Math.Max(0,remain[GeneratorService.Heating])*dt,
            Math.Max(0,remain[GeneratorService.Cooling])*dt,
            Math.Max(0,remain[GeneratorService.Dhw])*dt,
            "R7C OPT-IN research: generation-only; explicit sink from Distribution; no guessed hydraulics,"
            +" storage, cycling, heat-exchanger losses, defrost or dew-point protection");
        CheckClosure(result);
        return result;

        double Sink(GeneratorService service)=> service switch
        {
            GeneratorService.Heating=>request.HeatingSinkCelsius,
            GeneratorService.Cooling=>request.CoolingSinkCelsius,
            _=>request.DhwSinkCelsius
        };
        Candidate? Find(PhysicalGenerator g,GeneratorService service,double sink,double? sourceOverride)
        {
            var m=byId[g.Id];
            if(!g.Enabled||!g.Services.HasFlag(service))return null;
            if(g.SourceGeneratorId is not null && sourceOverride is null)return null;
            if(service==GeneratorService.Cooling && m.Mode is GeneratorService.Heating or GeneratorService.Dhw &&
                !g.AllowsSimultaneousHeatingAndCooling)return null;
            if(service!=GeneratorService.Cooling && m.Mode==GeneratorService.Cooling &&
                !g.AllowsSimultaneousHeatingAndCooling)return null;
            if(service!=GeneratorService.Cooling && m.ActiveHeatingOutletCelsius is { } activeSink &&
               Math.Abs(activeSink-sink)>1e-6 && (!g.AllowsIntraHourHeatingDhwSwitch ||
                   (circuits is not null && m.ActiveHeatingService==service)))return null;
            if(circuits is not null && service==GeneratorService.Cooling &&
                m.ActiveCoolingOutletCelsius is { } coolingSink && Math.Abs(coolingSink-sink)>1e-6)return null;
            if(plant.Arrangement is GeneratorArrangement.BivalentAlternative or GeneratorArrangement.BivalentParallel)
            {
                if(plant.PrimaryGeneratorId==g.Id)
                {
                    if(plant.Arrangement==GeneratorArrangement.BivalentAlternative &&
                        Dispatch.SecondaryOwnsTemperature(request.OutdoorCelsius,plant.BivalenceOutdoorCelsius??throw new InvalidOperationException("Missing bivalence temperature."),false) ||
                       plant.PrimaryCutoutOutdoorCelsius is { } cut && Dispatch.SecondaryOwnsTemperature(request.OutdoorCelsius,cut,false))return null;
                }
                else if(plant.Arrangement==GeneratorArrangement.BivalentAlternative &&
                    request.OutdoorCelsius>=plant.BivalenceOutdoorCelsius ||
                    plant.Arrangement==GeneratorArrangement.BivalentParallel &&
                    request.OutdoorCelsius>=plant.BivalenceOutdoorCelsius)return null;
            }
            var perf=service==GeneratorService.Cooling?g.CoolingPerformance:g.HeatingPerformance;
            if(perf is null)return null;
            var source=sourceOverride??request.OutdoorCelsius;
            var preparedPerformance=prepared?.Performance(perf);
            var point=GeneratorPerformanceEvaluator.Evaluate(perf,source,sink,preparedPerformance);
            if(point.CapacityKw<=Eps || point.CopOrEer<=Eps)return null;
            if(g.Technology is GeneratorTechnology.HeatPump && point.CopOrEer<=1 && service!=GeneratorService.Cooling)
                throw new InvalidOperationException($"R7C-H03: {g.Id} heat pump COP<=1 outside HP scope");
            if(g.Technology is GeneratorTechnology.Boiler or GeneratorTechnology.DirectElectric or GeneratorTechnology.DistrictHeat or GeneratorTechnology.DistrictCool)
                GenerationPlantValidator.Require(point.CopOrEer<=1+Eps,"R7C-H04","Conversion efficiency/import ratio above 1");
            var max=point.CapacityKw*m.RemainingFraction;
            var min=point.CapacityKw*Math.Max(perf.MinimumModulationFraction??0,
                circuits is not null && perf.PartLoadFactors is {Count:>0} curve?(preparedPerformance?.Curve?[0].Fraction??curve.Min(p=>p.Fraction)):0);
            // The minimum is based on the unit's original available capacity, not
            // the residual after serving another service.
            return max+Eps>=min && max>Eps ? new Candidate(m,perf,point,max,min,preparedPerformance) : null;
        }
        void Commit(Candidate c,double kw,GeneratorService service,bool internalTransfer,bool booster=false,double? sinkOverride=null)
        {
            GenerationPlantValidator.Require(kw>=c.MinimumKw-Eps && kw<=c.MaxKw+Eps,"R7C-H05","Invalid modulation / capacity allocation");
            var machine=c.Machine;
            var m=machine;
            m.RemainingFraction=Math.Max(0,m.RemainingFraction-kw/c.Point.CapacityKw);
            if(service==GeneratorService.Cooling)m.C+=kw*dt;
            else if(service==GeneratorService.Dhw)m.D+=kw*dt;
            else if(service==GeneratorService.Heating)m.H+=kw*dt;
            if(internalTransfer)m.Internal+=kw*dt;
            if(service==GeneratorService.Cooling){m.Mode=GeneratorService.Cooling;m.ActiveCoolingOutletCelsius=sinkOverride??request.CoolingSinkCelsius;}
            else
            {
                m.Mode|=GeneratorService.Heating;
                m.ActiveHeatingService=service;
                m.ActiveHeatingOutletCelsius=internalTransfer
                    ?m.Unit.Technology==GeneratorTechnology.HeatPump
                        ?plant.Generators.Single(x=>x.SourceGeneratorId==m.Unit.Id).IntermediateSinkCelsius
                        :null
                    :sinkOverride??(service==GeneratorService.Dhw?request.DhwSinkCelsius:request.HeatingSinkCelsius);
            }
            var actualFraction=kw/c.Point.CapacityKw;
            var factor=GeneratorPerformanceEvaluator.Factor(c.Performance,actualFraction,c.Prepared);
            var efficiency=c.Point.CopOrEer*factor;
            GenerationPlantValidator.Require(efficiency>0,"R7C-H06","Invalid part-load efficiency");
            if(m.Unit.Technology is GeneratorTechnology.Boiler or GeneratorTechnology.DirectElectric or GeneratorTechnology.DistrictHeat or GeneratorTechnology.DistrictCool)
                GenerationPlantValidator.Require(efficiency<=1+Eps,"R7C-H07","Conversion efficiency greater than unity");
            var input=kw*dt/efficiency;
            m.Input+=input;
            if(internalTransfer)m.IntermediateInput+=input;
            else if(service==GeneratorService.Heating)m.HeatingInput+=input;
            else if(service==GeneratorService.Cooling)m.CoolingInput+=input;
            else if(service==GeneratorService.Dhw)m.DhwInput+=input;
            else throw new InvalidOperationException("REF3D-HOLD: Unowned generator conversion input");
            if(service==GeneratorService.Cooling && m.Unit.Technology!=GeneratorTechnology.DistrictCool)m.Rejected+=kw*dt+input;
            else if(m.Unit.Technology is GeneratorTechnology.HeatPump)
                m.Environment+=kw*dt-input;
            else m.Loss+=input-kw*dt;
            // An auxiliary declared as part of whole-unit COP is NOT posted again.
            if(!m.AuxiliaryPosted && c.Performance.Boundary==GeneratorEnergyBoundary.CompressorOnly &&
                c.Performance.AuxiliaryKw is { } auxiliary)
            {
                m.Input+=auxiliary*dt;
                m.SharedAuxiliaryInput+=auxiliary*dt;
                m.Loss+=auxiliary*dt; // separate auxiliary/device electrical use, not useful condenser heat
                m.Methods.Add($"Separate auxiliary device {c.Performance.AuxiliaryDeviceId}");
            }
            m.AuxiliaryPosted=true;
            m.Methods.Add(c.Point.Method+(booster?"; BOOSTER":""));
        }
    }

    private static IReadOnlyList<Allocation> Select(IReadOnlyList<Candidate> input,double demand,GeneratorDispatchStrategy strategy)
    {
        if(input.Count==0||demand<=Eps)return Array.Empty<Allocation>();
        // Same ordering and epsilon rules as the capacity and COP-ordered branches.
        if(input.Count==1)
        {
            var c=input[0];
            if(strategy==GeneratorDispatchStrategy.CapacityBased&&c.MaxKw+Eps>=demand&&c.MinimumKw<=demand+Eps)
                return new[]{new Allocation(c,demand,1/c.Point.CopOrEer)};
            var kw=Math.Min(c.MaxKw,demand);
            return kw<c.MinimumKw-Eps?Array.Empty<Allocation>():new[]{new Allocation(c,kw,1/c.Point.CopOrEer)};
        }
        // Capacity strategy activates a single appropriately sized unit whenever
        // possible; e.g. 10+20 kW plant: 8 -> small; 15 -> large; 25 -> both.
        if(strategy==GeneratorDispatchStrategy.CapacityBased)
        {
            var suitable=input.Where(x=>x.MaxKw+Eps>=demand && x.MinimumKw<=demand+Eps)
                .OrderBy(x=>x.MaxKw).ThenBy(x=>x.Machine.Unit.Id,StringComparer.Ordinal).FirstOrDefault();
            if(suitable is not null)return new[]{new Allocation(suitable,demand,1/suitable.Point.CopOrEer)};
            var chosen=input.OrderBy(x=>x.MaxKw).ThenBy(x=>x.Machine.Unit.Id,StringComparer.Ordinal).ToArray();
            var remaining=demand;var result=new List<Allocation>();
            foreach(var c in chosen)
            {
                var kw=Math.Min(c.MaxKw,remaining);
                if(kw<c.MinimumKw-Eps)continue;
                result.Add(new(c,kw,1/c.Point.CopOrEer));remaining-=kw;
                if(remaining<=Eps)break;
            }
            return result;
        }
        // For two units, enumerate all feasible dispatch partitions on a bounded
        // 0.1 kW grid, preserving exact total output at one endpoint. For N>2
        // use a deterministic COP-ordered dispatch (not a global optimum).
        if(input.Count==2)
        {
            var a=input[0];var b=input[1];
            var target=Math.Min(demand,a.MaxKw+b.MaxKw);
            var fractions=new HashSet<double>{0,a.MaxKw,Math.Max(0,target-b.MaxKw),Math.Min(a.MaxKw,target)};
            for(var k=0;k<=200;k++)fractions.Add(Math.Min(target,a.MaxKw)*k/200.0);
            bool found=false;
            double bestX=0,bestY=0,bestAC=0,bestBC=0;
            var bestInput=double.PositiveInfinity;
            foreach(var x in fractions)
            {
                var y=target-x;
                if(y<-Eps||y>b.MaxKw+Eps)continue;
                if(x>Eps&&x<a.MinimumKw-Eps || y>Eps&&y<b.MinimumKw-Eps)continue;
                if(x>Eps&&a.Performance.PartLoadFactors is { } aCurve &&
                   x/a.Point.CapacityKw<(a.Prepared?.Curve?[0].Fraction??aCurve.Min(v=>v.Fraction))-Eps ||
                   y>Eps&&b.Performance.PartLoadFactors is { } bCurve &&
                   y/b.Point.CapacityKw<(b.Prepared?.Curve?[0].Fraction??bCurve.Min(v=>v.Fraction))-Eps)continue;
                // Evaluate the original partition grid in original enumeration order.
                // Same zero-based, left-to-right sum and strict tie criterion, no
                // per-partition list or Allocation objects; materialize only the winner.
                double ac=0,bc=0,cost=0;
                if(x>Eps){ac=1/(a.Point.CopOrEer*GeneratorPerformanceEvaluator.Factor(a.Performance,x/a.Point.CapacityKw,a.Prepared));cost+=x*ac;}
                if(y>Eps){bc=1/(b.Point.CopOrEer*GeneratorPerformanceEvaluator.Factor(b.Performance,y/b.Point.CapacityKw,b.Prepared));cost+=y*bc;}
                if(cost<bestInput-1e-10){bestInput=cost;found=true;bestX=x;bestY=y;bestAC=ac;bestBC=bc;}
            }
            if(found)
            {
                var best=new List<Allocation>(2);
                if(bestX>Eps)best.Add(new(a,bestX,bestAC));
                if(bestY>Eps)best.Add(new(b,bestY,bestBC));
                return best;
            }
        }
        var sorted=input.OrderByDescending(x=>x.Point.CopOrEer).ThenBy(x=>x.Machine.Unit.Id,StringComparer.Ordinal);
        var left=demand;var output=new List<Allocation>();
        foreach(var c in sorted)
        {
            var kw=Math.Min(left,c.MaxKw);
            if(kw<c.MinimumKw-Eps)continue;
            output.Add(new(c,kw,1/c.Point.CopOrEer));left-=kw;
            if(left<=Eps)break;
        }
        return output;
    }
    public static void CheckClosure(GeneratorHourResult r)
    {
        const double tol=1e-6;
        void Demand(double requested,double delivered,double unmet,string name)
        {
            if(Math.Abs(requested-delivered-unmet)>tol || unmet< -tol)
                throw new InvalidOperationException("R7C-CLOSURE-01: "+name+" service energy is not conserved");
        }
        Demand(r.HeatingDemandKwh,r.HeatingDeliveredKwh,r.UnmetHeatingKwh,"Heating");
        Demand(r.CoolingDemandKwh,r.CoolingDeliveredKwh,r.UnmetCoolingKwh,"Cooling");
        Demand(r.DhwDemandKwh,r.DhwDeliveredKwh,r.UnmetDhwKwh,"DHW");
        foreach(var g in r.Units)
        {
            g.ServiceCarrier?.Validate(g.CarrierInputKwh);
            if(new[]{g.HeatingKwh,g.CoolingKwh,g.DhwKwh,g.IntermediateExportKwh,
                     g.CarrierInputKwh,g.EnvironmentalHeatKwh,g.HeatRejectionKwh,g.ConversionLossKwh,g.IntermediateImportKwh}
                .Any(x=>!double.IsFinite(x)||x < -tol))
                throw new InvalidOperationException($"R7C-CLOSURE-02: {g.Id} negative/nonfinite ledger energy");
            if(g.CoolingKwh>tol && g.Technology!=GeneratorTechnology.DistrictCool)
            {
                if(Math.Abs(g.HeatRejectionKwh-g.CoolingKwh-
                    (g.CarrierInputKwh-g.ConversionLossKwh))>tol)
                    throw new InvalidOperationException($"R7C-CLOSURE-03: {g.Id} cooling/rejection mismatch");
            }
            else if(g.CoolingKwh<=tol && Math.Abs(g.HeatingKwh+g.DhwKwh+g.IntermediateExportKwh-
                g.CarrierInputKwh-g.EnvironmentalHeatKwh-g.IntermediateImportKwh+g.ConversionLossKwh)>tol)
                throw new InvalidOperationException($"R7C-CLOSURE-04: {g.Id} heating/inlet mismatch");
        }
        // A serial source is an internal link, not a second useful heat delivery.
        var internalSent=r.Units.Sum(x=>x.IntermediateExportKwh);
        if(internalSent>tol)
        {
            var booster=r.Units.Where(x=>x.Method.Contains("BOOSTER",StringComparison.Ordinal)).ToArray();
            if(booster.Length!=1)
                throw new InvalidOperationException("R7C-CLOSURE-05: serial booster ownership missing");
        }
    }
}
