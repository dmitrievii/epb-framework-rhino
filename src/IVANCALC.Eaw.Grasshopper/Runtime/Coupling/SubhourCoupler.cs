using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
using Heating=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler;
using Cooling=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoolingCoupler;
using Store=IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical.StorageResearchHour;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Research-only simultaneous constant-power, variable-flow four-port substeps.
/// Storage terminal duty is homogenised; peak flows use actual on-power. Direct terminals
/// require continuous operation. No pressure network or automatic schedule inference.</summary>
public static class SubhourCoupler
{
    public sealed record BranchLimit(string Id,double MaxTankKgPerHour);
    public sealed record Boundary(string StorageId,double ChargeOutletCelsius,double RequestedChargeKw,double MaxPrimaryKgPerHour,IReadOnlyList<BranchLimit> Branches,int Priority=0);
    public sealed record Substep(double Hours,double OutdoorCelsius,IReadOnlyList<Heating.Circuit> Heating,IReadOnlyList<Cooling.Circuit> Cooling,IReadOnlyList<Boundary> Storage) { public IReadOnlyList<CircuitDemand> Coils {get;init;}=[]; }
    public sealed record BranchReceipt(string Id,double DeliveredKwh,double ReturnCelsius,double SupplyCelsius,double PeakTankKgPerHour,double PeakBranchKgPerHour,double DutyFraction);
    public sealed record TankReceipt(Store.State End,double ChargedKwh,double DeliveredKwh,double AmbientGainKwh,double DeltaStoredKwh,double ResidualKwh,double PeakPrimaryKgPerHour,IReadOnlyList<BranchReceipt> Branches);
    public sealed record StepResult(double Hours,BuildingHour Generation,IReadOnlyList<Heating.CircuitHour> Heating,IReadOnlyList<Heating.CircuitHour> Cooling,IReadOnlyDictionary<string,TankReceipt> Storage);
    public sealed record Result(IReadOnlyList<StepResult> Steps,IReadOnlyDictionary<string,Store.State> End);
    private static void Require(bool valid,string message){if(!valid)throw new InvalidOperationException("R7H5B3: "+message);}
    private static bool Nonnegative(double x)=>double.IsFinite(x)&&x>=0;
    private static double Min(params double[] x)=>x.Min();
    private const double Tol=1e-8;
    private sealed record Plan(PhysicalStorageUnit Unit,Boundary Boundary,double Sign,double Initial,double Passive,double Gain,double ChargeKw,bool Charging,CircuitDemand[] Branches);
    public static Result Run(EquipmentAdmission.Snapshot snapshot,IReadOnlyDictionary<string,Store.State> previous,IReadOnlyList<Substep> schedule)
    {
        Require(schedule.Count>0,"Empty schedule");var state=previous.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);var results=new List<StepResult>();
        foreach(var step in schedule){var r=Step(snapshot,state,step);results.Add(r);state=r.Storage.ToDictionary(x=>x.Key,x=>x.Value.End,StringComparer.Ordinal);}
        return new(results.AsReadOnly(),new System.Collections.ObjectModel.ReadOnlyDictionary<string,Store.State>(state));
    }
    public static StepResult Step(EquipmentAdmission.Snapshot snapshot,IReadOnlyDictionary<string,Store.State> previous,Substep input)
    {
        using var phase=CoupledHourlyPerformance.Measure("plant_simultaneous_storage");
        var dt=input.Hours;Require(double.IsFinite(dt)&&dt>0&&dt<=1&&double.IsFinite(input.OutdoorCelsius),"Substep must be within (0,1] hour");
        var registry=snapshot.Storage??throw new InvalidOperationException("R7H5B3: missing storage registry");StorageValidator.Validate(registry);
        Require(previous.Count==registry.Units.Count&&input.Storage.Count==registry.Units.Count&&input.Storage.Select(b=>b.StorageId).Distinct(StringComparer.Ordinal).Count()==input.Storage.Count&&registry.Units.All(u=>previous.ContainsKey(u.Id)&&input.Storage.Any(b=>b.StorageId==u.Id)),"Every tank needs one state and boundary");
        var h=Heating.Prepare(snapshot,dt,input.OutdoorCelsius,input.Heating,GeneratorService.Heating);var c=Cooling.Prepare(snapshot,dt,input.OutdoorCelsius,input.Cooling);
        var all=h.Demands.Concat(c.Thermal.Demands).ToArray();Require(all.Select(d=>d.Id).Distinct(StringComparer.Ordinal).Count()==all.Length,"Duplicate circuit ID");
        var gens=snapshot.Plants.SelectMany(p=>p.Plant.Generators).ToArray();var owners=new HashSet<string>(StringComparer.Ordinal);var plans=new List<Plan>();var chargeRequests=new List<CircuitDemand>();
        foreach(var u in registry.Units.OrderBy(u=>u.Id,StringComparer.Ordinal))
        {
            Require(u.HydraulicTopology==StorageHydraulicTopology.FourPortBuffer&&u.ThermalModel==StorageThermalModel.FullyMixed&&u.Kind is (StorageKind.HeatingBuffer or StorageKind.CoolingBuffer)&&u.BoosterGeneratorId is null&&u.ExchangePartnerStorageId is null,"Only fully mixed four-port heating/cooling buffers admitted");
            var sign=u.Kind==StorageKind.HeatingBuffer?1d:-1d;var service=sign>0?GeneratorService.Heating:GeneratorService.Cooling;
            Require(sign>0||u.VapourTightCondensationProtectionDeclared&&!string.IsNullOrWhiteSpace(u.CondensationProtectionEvidence),"Chilled buffer protection missing");
            var b=input.Storage.Single(b=>b.StorageId==u.Id);var s=previous[u.Id];
            Require(double.IsFinite(s.MeanCelsius)&&s.MeanCelsius>=u.MinimumCelsius&&s.MeanCelsius<=u.MaximumCelsius&&double.IsFinite(b.ChargeOutletCelsius)&&Nonnegative(b.RequestedChargeKw)&&Nonnegative(b.MaxPrimaryKgPerHour),"Invalid state or primary boundary");
            Require(u.DischargeCircuitIds.Length>0&&u.DischargeCircuitIds.All(owners.Add)&&b.Branches.Count==u.DischargeCircuitIds.Length&&b.Branches.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()==b.Branches.Count&&b.Branches.All(x=>u.DischargeCircuitIds.Contains(x.Id,StringComparer.Ordinal)&&Nonnegative(x.MaxTankKgPerHour)),"Invalid/overlapping secondary ownership or flow limits");
            var branches=u.DischargeCircuitIds.Select(id=>all.SingleOrDefault(d=>d.Id==id&&d.Service==service)??throw new InvalidOperationException("R7H5B3: missing branch "+id)).OrderBy(d=>d.Priority).ThenBy(d=>d.Id,StringComparer.Ordinal).ToArray();
            Require(branches.All(d=>!gens.Any(g=>BuildingDispatcher.Connected(g,d))),"Direct bypass unsupported");Require(u.ChargingGeneratorIds.Length>0&&u.ChargingGeneratorIds.All(id=>gens.Any(g=>g.Id==id&&g.Services.HasFlag(service))),"Unresolved charging supplier");
            double initial=sign*s.MeanCelsius,ambient=sign*u.AmbientCelsius,upper=Math.Max(sign*u.MinimumCelsius,sign*u.MaximumCelsius);
            double a=u.StandbyUaWPerK/1000,x=a*dt/u.CapacityKwhPerK,decay=x<1e-5?x*(1-x/2+x*x/6):1-Math.Exp(-x);
            double passive=initial+(ambient-initial)*decay,gain=x==0?dt/u.CapacityKwhPerK:decay/a;
            Require(double.IsFinite(gain)&&gain>0&&double.IsFinite(passive),"Invalid thermal response");
            double target=sign*u.ChargeTargetCelsius,outlet=sign*b.ChargeOutletCelsius;bool charging=u.ChargeControl==StorageChargeControl.ExternalRequest?b.RequestedChargeKw>0:s.ChargingActive;
            if(u.ChargeControl==StorageChargeControl.TemperatureHysteresis){if(initial<=target-u.ChargeHysteresisKelvin)charging=true;if(initial>=target)charging=false;}
            // No-discharge upper envelope guarantees admissible charging even when dispatch is curtailed.
            double f=b.MaxPrimaryKgPerHour*u.WaterHeatCapacityKwhPerKgK;
            double q=charging?Math.Max(0,Min(b.RequestedChargeKw,u.MaxChargeKw,(Math.Min(upper,target)-passive)/gain,f*(outlet-initial),f*(outlet-passive)/(1+f*gain))):0;
            Require(double.IsFinite(q),"Invalid charge bound");plans.Add(new(u,b,sign,initial,passive,gain,q,charging,branches));chargeRequests.Add(new(u.Id,service,q,b.ChargeOutletCelsius,b.Priority){StorageSupplierIds=u.ChargingGeneratorIds});
        }
        var requests=all.Where(d=>!owners.Contains(d.Id)).Concat(chargeRequests).Concat(input.Coils).ToArray();
        VentilationWaterSide.ValidateSharedOutlets(snapshot,requests,input.Coils);
        foreach(var g in gens.Where(g=>g.Enabled))foreach(var service in new[]{GeneratorService.Heating,GeneratorService.Cooling})
            Require(requests.Where(d=>d.Service==service&&d.DemandKw>0&&BuildingDispatcher.Connected(g,d)).Select(d=>d.SinkCelsius).Distinct().Count()<=1,"One simultaneous generator outlet required: "+g.Id);
        var generation=EquipmentAdmission.DispatchDraft(snapshot,dt,input.OutdoorCelsius,requests);
        var receipts=new Dictionary<string,TankReceipt>(StringComparer.Ordinal);var delivery=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var p in plans)
        {
            var u=p.Unit;var b=p.Boundary;var sign=p.Sign;var charge=generation.Circuits.Single(d=>d.Id==u.Id).Generators.Sum(g=>g.DeliveredKwh)/dt;Require(charge>=0&&charge<=p.ChargeKw+Tol,"Invalid charge receipt");
            double unservedEnd=p.Passive+p.Gain*charge,lower=Math.Min(sign*u.MinimumCelsius,sign*u.MaximumCelsius),upper=Math.Max(sign*u.MinimumCelsius,sign*u.MaximumCelsius);
            var accepted=new List<(CircuitDemand Demand,Store.TerminalFlow Flow,double Kw)>();double total=0,peakTotal=0,floor=lower;var flows=sign>0?h.SingleActiveTerminalFlows:c.Thermal.SingleActiveTerminalFlows;
            foreach(var d in p.Branches)
            {
                delivery.Add(d.Id,0);if(d.DemandKw<=0)continue;Require(flows.TryGetValue(d.Id,out var flow)&&flow is not null,"One active terminal per branch required: "+d.Id);
                var tf=flow!;double cp=u.WaterHeatCapacityKwhPerKgK,limit=b.Branches.Single(x=>x.Id==d.Id).MaxTankKgPerHour;
                Require(Math.Abs(tf.WaterCapacityKwhM3K-1000*u.WaterDensityKgPerL*cp)<=Tol*Math.Max(1,tf.WaterCapacityKwhM3K)&&sign*(d.SinkCelsius-tf.ReturnCelsius)>0&&tf.OnPowerKw>0,"Incompatible emitter fluid/temperature boundary");if(limit<=0||peakTotal+tf.OnPowerKw>u.MaxDischargeKw+Tol)continue;
                var nextFloor=Math.Max(floor,Math.Max(sign*d.SinkCelsius,sign*tf.ReturnCelsius+tf.OnPowerKw/(cp*limit)));
                if(p.Initial<nextFloor-Tol)continue;
                var q=Math.Max(0,Min(d.DemandKw,u.MaxDischargeKw-total,(unservedEnd-nextFloor)/p.Gain-total));if(q<=0)continue;
                total+=q;peakTotal+=tf.OnPowerKw;floor=nextFloor;accepted.Add((d,tf,q));delivery[d.Id]=q*dt;
            }
            var end=unservedEnd-p.Gain*total;Require(double.IsFinite(end)&&end>=lower-Tol&&end<=upper+Tol,"Storage state bounds violated");
            double low=Math.Min(p.Initial,end),high=Math.Max(p.Initial,end),primary=0;
            if(charge>0){double gap=sign*b.ChargeOutletCelsius-high;Require(gap>0,"Zero primary temperature difference");primary=charge/(u.WaterHeatCapacityKwhPerKgK*gap);Require(primary<=b.MaxPrimaryKgPerHour+Tol,"Primary flow limit exceeded");}
            var branchReceipts=new List<BranchReceipt>();
            foreach(var (d,tf,q) in accepted)
            {
                bool mixer=sign>0?input.Heating.Single(x=>x.Id==d.Id).HeaderMixerPresent:input.Cooling.Single(x=>x.Id==d.Id).HeaderMixerPresent;
                Require(mixer||high<=sign*d.SinkCelsius+Tol,"Variable tank supply requires branch regulation: "+d.Id);
                if(sign<0){var cc=input.Cooling.Single(x=>x.Id==d.Id);Require(cc.ColdHeaderCondensationProtected||-high>=cc.Terminals.Max(t=>t.DewPointCelsius+t.MarginKelvin)-Tol,"Cold header condensation protection missing");}
                double peak=tf.OnPowerKw/(u.WaterHeatCapacityKwhPerKgK*(low-sign*tf.ReturnCelsius)),branch=tf.OnPowerKw/(u.WaterHeatCapacityKwhPerKgK*sign*(d.SinkCelsius-tf.ReturnCelsius));
                Require(peak<=branch+Tol&&peak<=b.Branches.Single(x=>x.Id==d.Id).MaxTankKgPerHour+Tol,"Secondary peak flow/mixing limit exceeded");branchReceipts.Add(new(d.Id,q*dt,tf.ReturnCelsius,d.SinkCelsius,peak,branch,q/tf.OnPowerKw));
            }
            double delta=sign*u.CapacityKwhPerK*(end-p.Initial),a=u.StandbyUaWPerK/1000,x=a*dt/u.CapacityKwhPerK;
            // Independent analytic mean temperature for the ambient first-law term.
            double mf=x<1e-5?x/2-x*x/6+x*x*x/24:1-(1-Math.Exp(-x))/x;
            double mean=p.Initial+(sign*u.AmbientCelsius-p.Initial)*mf+(charge-total)*dt/u.CapacityKwhPerK*(x<1e-5?.5-x/6+x*x/24:mf/x);
            double ambient=sign*a*(sign*u.AmbientCelsius-mean)*dt,residual=delta-sign*(charge-total)*dt-ambient;
            Require(double.IsFinite(residual)&&Math.Abs(residual)<=Tol*Math.Max(1,(charge+total)*dt+Math.Abs(ambient)),"Storage energy closure failed");
            bool active=p.Charging;if(u.ChargeControl==StorageChargeControl.TemperatureHysteresis&&end>=sign*u.ChargeTargetCelsius-Tol)active=false;
            receipts.Add(u.Id,new(new(sign*end,active),charge*dt,total*dt,ambient,delta,residual,primary,branchReceipts.AsReadOnly()));
        }
        var heat=h.FinishWithStorage(generation,delivery).Circuits;var cool=c.Thermal.FinishWithStorage(generation,delivery).Circuits;
        foreach(var circuit in heat.Concat(cool).Where(circuit=>!owners.Contains(circuit.Id)))Require(circuit.Terminals.All(t=>t.DeliveredKwh<=0||Math.Abs(t.OnHours-dt)<=Tol),"Direct terminal duty requires explicit substep scheduling: "+circuit.Id);
        foreach(var r in receipts.Values)foreach(var branch in r.Branches){var t=heat.Concat(cool).Single(x=>x.Id==branch.Id).Terminals.Single(x=>x.DeliveredKwh>0);Require(Math.Abs(t.DeliveredKwh-branch.DeliveredKwh)<=Tol&&Math.Abs(t.OnHours/dt-branch.DutyFraction)<=Tol,"Terminal receipt mismatch");}
        return new(dt,generation,heat,cool,new System.Collections.ObjectModel.ReadOnlyDictionary<string,TankReceipt>(receipts));
    }
}
