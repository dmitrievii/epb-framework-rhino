namespace IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;

/// <summary>
/// Experimental isolated thermal store step, not accepted Calculate. Signed first-law:
/// DeltaStored = sign*(charge - useful discharge) + ambient exchange.
/// sign=+1 for hot water; sign=-1 for chilled-water inventory. Both inputs and
/// cooling delivered are positive thermal magnitudes; no negative cooling kWh in UI.
/// Exact passive UA steps straddle ideal direct charge/discharge. Four-port fluid
/// mixing and HX pinch require explicit R7H5B2 flow schedules. Phase change and
/// room/plant energy ownership are not modelled here.
/// </summary>
public static class StorageResearchHour
{
    public const string Boundary="R7E_ISOLATED_STORAGE_RESEARCH; separate hot/cold sensible inventory; " +
        "ideal direct exchange, finite capacity/power, exact passive exchange; NOT production Calculate";

    public sealed record State(double MeanCelsius,bool ChargingActive=false);
    public sealed record Request(double Hours,double AvailableChargeKwh,double RequiredDischargeKwh,
        double GeneratorOutletCelsius,double RequiredDeliveryCelsius);
    public sealed record Discharge(string Id,double DemandKwh,double DeliveryCelsius,int Priority=0);
    // Independent primary and secondary water circuits. Explicit non-overlapping windows;
    // flow rates are kg/h, UA W/K, energy kWh. No inferred pump curves.
    public sealed record BranchFlow(string Id,double Hours,double MaxTankMassFlowKgPerHour);
    public sealed record FlowSchedule(double PrimaryMassFlowKgPerHour,double ChargeHours,IReadOnlyList<BranchFlow> Branches);
    public sealed record TerminalFlow(double ReturnCelsius,double OnPowerKw,double WaterCapacityKwhM3K);
    public sealed record FlowReceipt(double MassKg,double InletCelsius,double OutletCelsius,double Hours,double PeakPowerKw);
    public sealed record SecondaryReceipt(double TankMassKg,double BranchMassKg,double RecirculatedMassKg,double MeanTankOutletCelsius,double ReturnCelsius,double Hours,double PeakTankMassFlowKgPerHour);
    public sealed record HydraulicReceipt(FlowReceipt Primary,IReadOnlyDictionary<string,SecondaryReceipt> Secondary);
    // Exact simultaneous fixed-flow mixed four-port balance, independent of dispatch.
    public sealed record FourPortResult(double EndCelsius,double MeanOutletCelsius,double PrimaryKwh,double SecondaryKwh,double AmbientKwh,double ResidualKwh);
    public static FourPortResult FourPortFixedFlows(PhysicalStorageUnit u,double initial,double hours,double primaryKgPerHour,double primaryInlet,double secondaryKgPerHour,double secondaryReturn)
    {
        StorageValidator.Validate(new([u],u.Evidence));
        if(u.HydraulicTopology!=StorageHydraulicTopology.FourPortBuffer||u.ThermalModel!=StorageThermalModel.FullyMixed||u.Kind is not (StorageKind.HeatingBuffer or StorageKind.CoolingBuffer)||
            new[]{initial,hours,primaryKgPerHour,primaryInlet,secondaryKgPerHour,secondaryReturn}.Any(x=>!double.IsFinite(x))||hours<=0||primaryKgPerHour<0||secondaryKgPerHour<0||initial<u.MinimumCelsius||initial>u.MaximumCelsius)throw new InvalidOperationException("R7H5B2: invalid fixed-flow boundary");
        if(u.Kind==StorageKind.CoolingBuffer&&(!u.VapourTightCondensationProtectionDeclared||string.IsNullOrWhiteSpace(u.CondensationProtectionEvidence)))throw new InvalidOperationException("R7H5B2: cold storage protection missing");
        double p=primaryKgPerHour*u.WaterHeatCapacityKwhPerKgK,d=secondaryKgPerHour*u.WaterHeatCapacityKwhPerKgK,a=u.StandbyUaWPerK/1000, k=p+d+a,cap=u.CapacityKwhPerK;
        if(k==0)return new(initial,initial,0,0,0,0);
        var eq=(p*primaryInlet+d*secondaryReturn+a*u.AmbientCelsius)/k;
        var x=k*hours/cap;var decay=OneMinusExp(x);var end=initial+(eq-initial)*decay;
        var mean=x<1e-6?initial+(eq-initial)*(x/2-x*x/6):eq+(initial-eq)*decay/x;
        if(end<u.MinimumCelsius-1e-8||end>u.MaximumCelsius+1e-8)throw new InvalidOperationException("R7H5B2: fixed-flow storage bounds violated");
        var sign=u.Kind==StorageKind.CoolingBuffer?-1d:1d;
        // No reversed useful heat or undeclared over-power at any point.
        if(p>0&&(sign*(primaryInlet-initial)<-1e-8||sign*(primaryInlet-end)<-1e-8||p*Math.Max(Math.Abs(primaryInlet-initial),Math.Abs(primaryInlet-end))>u.MaxChargeKw+1e-8)||
           d>0&&(sign*(initial-secondaryReturn)<-1e-8||sign*(end-secondaryReturn)<-1e-8||d*Math.Max(Math.Abs(initial-secondaryReturn),Math.Abs(end-secondaryReturn))>u.MaxDischargeKw+1e-8))throw new InvalidOperationException("R7H5B2: fixed-flow direction or power violated");
        var qp=p*(primaryInlet-mean)*hours;var qs=d*(mean-secondaryReturn)*hours;var qa=a*(u.AmbientCelsius-mean)*hours;
        var residual=qp-qs+qa-cap*(end-initial);
        if(!double.IsFinite(residual)||Math.Abs(residual)>1e-8*Math.Max(1,Math.Abs(qp)+Math.Abs(qs)+Math.Abs(qa)))throw new InvalidOperationException("R7H5B2: fixed-flow closure");
        return new(end,mean,sign*qp,sign*qs,qa,residual);
    }
    private static double OneMinusExp(double x)=>x<1e-5?x*(1-x/2+x*x/6):1-Math.Exp(-x);
    public sealed record Result(State End,double ChargedKwh,double DeliveredKwh,
        double UnmetDeliveryKwh,double RejectedChargeKwh,double AmbientGainKwh,
        double DeltaStoredKwh,double ResidualKwh,bool ChargingActive,string Boundary)
    { public IReadOnlyDictionary<string,double> BranchDeliveryKwh {get;init;} = new Dictionary<string,double>();
      public IReadOnlyDictionary<string,double> BranchStartCelsius {get;init;} = new Dictionary<string,double>();
      public HydraulicReceipt? Hydraulics {get;init;} }

    public static Result Step(PhysicalStorageUnit unit,State previous,Request input,IReadOnlyList<Discharge>? branches=null,FlowSchedule? flow=null,IReadOnlyDictionary<string,TerminalFlow>? terminalFlows=null)
    {
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(input);
        var v=new[]{previous.MeanCelsius,input.Hours,input.AvailableChargeKwh,
            input.RequiredDischargeKwh,input.GeneratorOutletCelsius,input.RequiredDeliveryCelsius};
        if(v.Any(x=>!double.IsFinite(x))||input.Hours<=0||input.AvailableChargeKwh<0||
           input.RequiredDischargeKwh<0)throw new ArgumentException("R7E-HOUR-001: invalid step input");
        // Do not collapse DHW tank-in-tank, ice/PCM, exchanger or two-node physics
        // into a fictitious homogeneous water result.
        if(unit.Kind is StorageKind.TankInTank or StorageKind.IceStorage ||
           unit.ThermalModel!=StorageThermalModel.FullyMixed ||
           (flow is null?unit.HydraulicTopology!=StorageHydraulicTopology.DirectSeries:
            unit.HydraulicTopology is not (StorageHydraulicTopology.FourPortBuffer or StorageHydraulicTopology.IndirectHeatExchanger)))
            throw new NotSupportedException("R7E-HOUR-002: selected storage topology requires an independent qualified physical model");
        var hot=unit.Kind!=StorageKind.CoolingBuffer;
        if(flow is not null)
        {
            StorageValidator.Validate(new([unit],unit.Evidence));
            if(unit.Kind is not (StorageKind.HeatingBuffer or StorageKind.CoolingBuffer or StorageKind.DhwCylinder)||unit.Kind==StorageKind.DhwCylinder&&unit.HydraulicTopology!=StorageHydraulicTopology.IndirectHeatExchanger||
                !double.IsFinite(flow.PrimaryMassFlowKgPerHour)||flow.PrimaryMassFlowKgPerHour<0||!double.IsFinite(flow.ChargeHours)||flow.ChargeHours<0||
                flow.Branches.Any(b=>string.IsNullOrWhiteSpace(b.Id)||!double.IsFinite(b.Hours)||b.Hours<0||!double.IsFinite(b.MaxTankMassFlowKgPerHour)||b.MaxTankMassFlowKgPerHour<0)||
                flow.Branches.Select(b=>b.Id).Distinct(StringComparer.Ordinal).Count()!=flow.Branches.Count||flow.ChargeHours+flow.Branches.Sum(b=>b.Hours)>input.Hours+1e-9)
                throw new InvalidOperationException("R7H5B2: invalid or overlapping hydraulic schedule");
        }
        // Without an explicit vapour-tight construction, sub-ambient chilled
        // storage has no qualified condensation boundary in this model.
        if(!hot && (!unit.VapourTightCondensationProtectionDeclared ||
                    string.IsNullOrWhiteSpace(unit.CondensationProtectionEvidence)))
            throw new InvalidOperationException("R7E-HOUR-008: chilled-storage vapour-tight construction not evidenced");
        var sign=hot?1d:-1d;
        var cap=unit.CapacityKwhPerK;
        if(!double.IsFinite(cap)||cap<=0)throw new ArgumentException("R7E-HOUR-003: invalid heat capacity");
        if(previous.MeanCelsius<unit.MinimumCelsius-1e-8||previous.MeanCelsius>unit.MaximumCelsius+1e-8)
            throw new ArgumentException("R7E-HOUR-004: storage state outside limits");
        var t=previous.MeanCelsius;
        var ambient=0d;
        void Passive(double h)
        {
            var after=unit.AmbientCelsius+(t-unit.AmbientCelsius)*
                Math.Exp(-unit.StandbyUaWPerK/1000d/cap*h);
            ambient+=cap*(after-t); // positive when ambient heats tank
            t=after;
        }
        Passive(input.Hours/2);
        if(t<unit.MinimumCelsius-1e-8||t>unit.MaximumCelsius+1e-8)
            throw new InvalidOperationException("R7E-HOUR-005: passive heat exchange violates storage temperature limits");

        var charging=previous.ChargingActive;
        if(unit.ChargeControl==StorageChargeControl.TemperatureHysteresis)
        {
            if(hot)
            {
                if(t<=unit.ChargeTargetCelsius-unit.ChargeHysteresisKelvin)charging=true;
                if(t>=unit.ChargeTargetCelsius)charging=false;
            }
            else
            {
                if(t>=unit.ChargeTargetCelsius+unit.ChargeHysteresisKelvin)charging=true;
                if(t<=unit.ChargeTargetCelsius)charging=false;
            }
        }
        else charging=input.AvailableChargeKwh>0;

        var sourceAllows=hot?input.GeneratorOutletCelsius>t:input.GeneratorOutletCelsius<t;
        var sourceLimited=hot?Math.Min(unit.MaximumCelsius,input.GeneratorOutletCelsius):
            Math.Max(unit.MinimumCelsius,input.GeneratorOutletCelsius);
        var controllerLimit=unit.ChargeControl==StorageChargeControl.TemperatureHysteresis
            ?(hot?Math.Min(sourceLimited,unit.ChargeTargetCelsius):Math.Max(sourceLimited,unit.ChargeTargetCelsius))
            :sourceLimited;
        var headroom=hot?cap*Math.Max(0,controllerLimit-t):cap*Math.Max(0,t-controllerLimit);
        double chargeConductance=0,chargePeak=0,chargeStart=t;
        if(flow is not null)
        {
            var cpFlow=flow.PrimaryMassFlowKgPerHour*unit.WaterHeatCapacityKwhPerKgK;
            if(cpFlow>0&&flow.ChargeHours>0&&sourceAllows)
            {
                var effectiveness=unit.HydraulicTopology==StorageHydraulicTopology.IndirectHeatExchanger?OneMinusExp(unit.HeatExchangerUaWPerK!.Value/1000/cpFlow):1d;
                chargeConductance=cpFlow*effectiveness;
                var drive=sign*(input.GeneratorOutletCelsius-t);
                // At the primary outlet the approach is (1-epsilon)*bulk driving difference.
                // Fixed flow and fixed UA cannot promise heat beyond this pinch.
                if(unit.HydraulicTopology==StorageHydraulicTopology.IndirectHeatExchanger)
                {
                    var approach=unit.MinimumExchangerApproachK!.Value;
                    var remaining=Math.Exp(-unit.HeatExchangerUaWPerK!.Value/1000/cpFlow);
                    if(approach>0)headroom=Math.Min(headroom,remaining>0?cap*Math.Max(0,drive-approach/remaining):0);
                }
                headroom=Math.Min(headroom,cap*drive*OneMinusExp(chargeConductance*flow.ChargeHours/cap));
                chargePeak=chargeConductance*drive;
                if(charging&&input.AvailableChargeKwh>0&&headroom>0&&chargePeak>unit.MaxChargeKw+1e-8)throw new InvalidOperationException("R7H5B2: primary fixed-flow peak exceeds tank charge power");
            }
            else headroom=0;
        }
        var charge=charging && sourceAllows?
            Math.Min(input.AvailableChargeKwh,Math.Min(unit.MaxChargeKw*input.Hours,headroom)):0;
        t+=sign*charge/cap;
        FlowReceipt? primary=null;
        if(flow is not null)
        {
            var fraction=charge>0?charge/(cap*sign*(input.GeneratorOutletCelsius-chargeStart)):0;
            var on=charge>0?cap/chargeConductance*(fraction<1e-5?fraction*(1+fraction/2+fraction*fraction/3):-Math.Log(1-fraction)):0;
            var mass=flow.PrimaryMassFlowKgPerHour*on;
            if(!double.IsFinite(on)||on>flow.ChargeHours+1e-7||charge>0&&mass<=0)throw new InvalidOperationException("R7H5B2: primary flow-time closure");
            primary=new(mass,input.GeneratorOutletCelsius,charge>0?input.GeneratorOutletCelsius-sign*charge/(mass*unit.WaterHeatCapacityKwhPerKgK):input.GeneratorOutletCelsius,on,charge>0?chargePeak:0);
        }
        if(unit.ChargeControl==StorageChargeControl.TemperatureHysteresis &&
           (hot?t>=unit.ChargeTargetCelsius-1e-9:t<=unit.ChargeTargetCelsius+1e-9))charging=false;

        // A service cannot receive water below its minimum useful temperature for
        // heating nor above its maximum useful temperature for cooling.
        var targets=branches??new[]{new Discharge("single",input.RequiredDischargeKwh,input.RequiredDeliveryCelsius)};
        if(targets.Any(x=>string.IsNullOrWhiteSpace(x.Id)||!double.IsFinite(x.DemandKwh)||x.DemandKwh<0||!double.IsFinite(x.DeliveryCelsius))||targets.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()!=targets.Count||Math.Abs(targets.Sum(x=>x.DemandKwh)-input.RequiredDischargeKwh)>1e-8*Math.Max(1,input.RequiredDischargeKwh)) throw new ArgumentException("R7H5B: invalid discharge targets");
        if(flow is not null&&(flow.Branches.Count!=targets.Count||targets.Any(x=>!flow.Branches.Any(b=>b.Id==x.Id))||unit.Kind==StorageKind.DhwCylinder&&flow.Branches.Any(b=>b.MaxTankMassFlowKgPerHour!=0)))throw new InvalidOperationException("R7H5B2: missing or unexpected branch flow window");
        var secondary=new Dictionary<string,SecondaryReceipt>(StringComparer.Ordinal);
        var allocations=new Dictionary<string,double>(StringComparer.Ordinal);
        var starts=new Dictionary<string,double>(StringComparer.Ordinal);
        var delivered=0d;
        foreach(var target in targets.OrderBy(x=>x.Priority).ThenBy(x=>x.Id,StringComparer.Ordinal))
        {
            var outletLimit=hot?Math.Max(unit.MinimumCelsius,target.DeliveryCelsius):Math.Min(unit.MaximumCelsius,target.DeliveryCelsius);
            var available=hot?cap*Math.Max(0,t-outletLimit):cap*Math.Max(0,outletLimit-t);
            BranchFlow? window=null;TerminalFlow? terminal=null;
            if(flow is not null)
            {
                window=flow.Branches.Single(b=>b.Id==target.Id);
                available=Math.Min(available,unit.MaxDischargeKw*window.Hours);
                if(unit.Kind!=StorageKind.DhwCylinder&&target.DemandKwh>0)
                {
                    if(terminalFlows is null||!terminalFlows.TryGetValue(target.Id,out terminal)||!double.IsFinite(terminal.ReturnCelsius)||!double.IsFinite(terminal.OnPowerKw)||terminal.OnPowerKw<=0||!double.IsFinite(terminal.WaterCapacityKwhM3K)||Math.Abs(terminal.WaterCapacityKwhM3K-1000*unit.WaterDensityKgPerL*unit.WaterHeatCapacityKwhPerKgK)>1e-8*Math.Max(1,terminal.WaterCapacityKwhM3K)||sign*(target.DeliveryCelsius-terminal.ReturnCelsius)<=0)throw new InvalidOperationException("R7H5B2: invalid terminal hydraulic boundary");
                    // The ideal branch mixer modulates tank-side flow to deliver constant terminal on-power.
                    // At the end (least favourable temperature) the required tank flow must fit the declared maximum.
                    var massCapacity=window.MaxTankMassFlowKgPerHour*unit.WaterHeatCapacityKwhPerKgK;
                    var driving=sign*(t-terminal.ReturnCelsius);
                    if(massCapacity<=0||terminal.OnPowerKw>unit.MaxDischargeKw+1e-8)available=0;
                    else available=Math.Min(available,Math.Min(window.Hours*terminal.OnPowerKw,cap*Math.Max(0,driving-terminal.OnPowerKw/massCapacity)));
                }
            }
            var q=Math.Min(target.DemandKwh,Math.Min(Math.Max(0,unit.MaxDischargeKw*input.Hours-delivered),available));
            starts.Add(target.Id,t);allocations.Add(target.Id,q);delivered+=q;
            var end=t-sign*q/cap;
            if(terminal is not null&&q>0)
            {
                var cp=unit.WaterHeatCapacityKwhPerKgK;
                var dt0=sign*(t-terminal.ReturnCelsius);var dt1=sign*(end-terminal.ReturnCelsius);
                var f=q/(cap*dt0);var mass=cap/cp*(f<1e-5?f*(1+f/2+f*f/3):Math.Log(dt0/dt1));var branchMass=q/(cp*sign*(target.DeliveryCelsius-terminal.ReturnCelsius));
                var peak=terminal.OnPowerKw/(cp*dt1);
                if(!double.IsFinite(mass)||mass<=0||mass>branchMass+1e-7*Math.Max(1,branchMass)||peak>window!.MaxTankMassFlowKgPerHour+1e-7*Math.Max(1,peak))throw new InvalidOperationException("R7H5B2: secondary mass/flow closure");
                secondary.Add(target.Id,new(mass,branchMass,Math.Max(0,branchMass-mass),terminal.ReturnCelsius+sign*q/(cp*mass),terminal.ReturnCelsius,q/terminal.OnPowerKw,peak));
            }
            t=end;
        }
        Passive(input.Hours/2);
        if(t<unit.MinimumCelsius-1e-8||t>unit.MaximumCelsius+1e-8)
            throw new InvalidOperationException("R7E-HOUR-006: storage bounds violated after ambient exchange");
        var delta=cap*(t-previous.MeanCelsius);
        var residual=sign*(charge-delivered)+ambient-delta;
        var tolerance=1e-9*Math.Max(1,Math.Abs(charge)+Math.Abs(delivered)+Math.Abs(ambient)+Math.Abs(delta));
        if(!double.IsFinite(residual)||Math.Abs(residual)>tolerance)
            throw new InvalidOperationException("R7E-HOUR-007: storage energy conservation violated");
        return new Result(new State(t,charging),charge,delivered,
            input.RequiredDischargeKwh-delivered,input.AvailableChargeKwh-charge,
            ambient,delta,residual,charging,flow is null?Boundary:"R7H5B2_FLOW_SCHEDULE_RESEARCH; sequential charge/discharge; explicit primary and secondary flows; NOT production Calculate"){BranchDeliveryKwh=new System.Collections.ObjectModel.ReadOnlyDictionary<string,double>(allocations),BranchStartCelsius=new System.Collections.ObjectModel.ReadOnlyDictionary<string,double>(starts),Hydraulics=primary is null?null:new(primary,new System.Collections.ObjectModel.ReadOnlyDictionary<string,SecondaryReceipt>(secondary))};
    }
}

/// <summary>Research-only shared charging budget, preventing the same thermal kWh
/// of one heat pump being delivered into two physical tank inventories at once.
/// Supplies are explicit per-generator thermal budgets, not COP/electricity receipts.
/// An accepted ledger must provide and own these receipts in the future.</summary>
public static class StorageFleetResearchHour
{
    public sealed record ChargeRequest(string StorageId,double RequestedKwh,
        double DischargeKwh,double SourceCelsius,double RequiredOutletCelsius);
    public sealed record FleetResult(IReadOnlyDictionary<string,StorageResearchHour.Result> Units,
        IReadOnlyDictionary<string,double> GeneratorAllocatedKwh,
        IReadOnlyDictionary<string,double> GeneratorRemainingKwh,double ResidualKwh);

    public static FleetResult Step(PhysicalStoragePlant plant,
        IReadOnlyDictionary<string,StorageResearchHour.State> states,
        IReadOnlyDictionary<string,double> generatorThermalBudgetsKwh,
        IReadOnlyList<ChargeRequest> requests,double hours)
    {
        StorageValidator.Validate(plant);
        if(!double.IsFinite(hours)||hours<=0)throw new ArgumentException("R7E-FLEET-001: bad duration");
        var ids=plant.Units.Select(u=>u.Id).ToHashSet(StringComparer.Ordinal);
        if(requests.Select(x=>x.StorageId).Distinct(StringComparer.Ordinal).Count()!=requests.Count ||
           requests.Any(x=>!ids.Contains(x.StorageId)))
            throw new ArgumentException("R7E-FLEET-002: duplicate or unknown storage demand");
        var remaining=generatorThermalBudgetsKwh.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
        if(remaining.Any(x=>string.IsNullOrWhiteSpace(x.Key)||!double.IsFinite(x.Value)||x.Value<0))
            throw new ArgumentException("R7E-FLEET-003: invalid generator budget");
        var allocated=remaining.Keys.ToDictionary(x=>x,x=>0d,StringComparer.Ordinal);
        var results=new Dictionary<string,StorageResearchHour.Result>(StringComparer.Ordinal);
        foreach(var request in requests)
        {
            var unit=plant.Units.Single(x=>x.Id==request.StorageId);
            if(!states.TryGetValue(unit.Id,out var previous))
                throw new ArgumentException($"R7E-FLEET-004: state missing for {unit.Id}");
            if(unit.ChargingGeneratorIds.Length==0 && request.RequestedKwh>0)
                throw new ArgumentException($"R7E-FLEET-005: {unit.Id} has no charging generator");
            var available=unit.ChargingGeneratorIds.Sum(id=>remaining.TryGetValue(id,out var q)?q:
                throw new ArgumentException($"R7E-FLEET-006: missing thermal source {id}"));
            var demanded=Math.Min(request.RequestedKwh,available);
            var result=StorageResearchHour.Step(unit,previous,new(hours,demanded,
                request.DischargeKwh,request.SourceCelsius,request.RequiredOutletCelsius));
            var left=result.ChargedKwh;
            foreach(var id in unit.ChargingGeneratorIds)
            {
                var q=Math.Min(left,remaining[id]);remaining[id]-=q;allocated[id]+=q;left-=q;
            }
            if(left>1e-8)throw new InvalidOperationException("R7E-FLEET-007: thermal source overallocated");
            results[unit.Id]=result;
        }
        return new FleetResult(results,allocated,remaining,results.Values.Sum(x=>x.ResidualKwh));
    }
}
