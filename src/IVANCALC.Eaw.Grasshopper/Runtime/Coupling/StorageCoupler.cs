using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;
using Heating=IVANCALC.Eaw.Grasshopper.Runtime.Generation.HeatingCoupler;
using Cooling=IVANCALC.Eaw.Grasshopper.Runtime.Generation.CoolingCoupler;
namespace IVANCALC.Eaw.Grasshopper.Runtime.Generation;

/// <summary>Research transaction: fully mixed sensible buffers, direct series or explicit R7H5B2 flow windows.
/// Preview admissible charging, dispatch once, commit the actual receipts. No mutation
/// of prior states. Shared inventory with dedicated storage-fed branches; no implicit bypass or mixing network.</summary>
public static class StorageCoupler
{
    public sealed record Boundary(string StorageId,double ChargeOutletCelsius,double MaximumRequestedChargeKwh,int Priority=0)
    { public StorageResearchHour.FlowSchedule? HydraulicSchedule {get;init;} }
    public sealed record DhwDraw(string StorageId,double Litres,double ColdInletCelsius,double TapCelsius);
    public sealed record Hour(BuildingHour Generation,IReadOnlyList<Heating.CircuitHour> HeatingCircuits,
        IReadOnlyList<Heating.CircuitHour> CoolingCircuits,IReadOnlyList<Cooling.Control> CoolingControls,
        IReadOnlyDictionary<string,StorageResearchHour.Result> Storage)
    { public IReadOnlyDictionary<string,double> DhwDeliveredLitres {get;init;}=new Dictionary<string,double>(); }
    public static Hour Step(EquipmentAdmission.Snapshot snapshot,double hours,double outdoor,
        IReadOnlyList<Heating.Circuit> heating,IReadOnlyList<Cooling.Circuit> cooling,
        IReadOnlyDictionary<string,StorageResearchHour.State> previous,IReadOnlyList<Boundary> boundaries,IReadOnlyList<DhwDraw>? dhw=null,IReadOnlyList<CircuitDemand>? coils=null)
    {
        using var phase=CoupledHourlyPerformance.Measure("plant_sequential_storage");
        void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("R7H5: "+message);}
        var plant=snapshot.Storage??throw new InvalidOperationException("R7H5: missing storage registry");
        StorageValidator.Validate(plant);
        Require(previous.Count==plant.Units.Count&&boundaries.Count==plant.Units.Count&&boundaries.Select(b=>b.StorageId).Distinct(StringComparer.Ordinal).Count()==boundaries.Count&&plant.Units.All(u=>previous.ContainsKey(u.Id)&&boundaries.Any(b=>b.StorageId==u.Id)),"Every physical tank requires exactly one state and boundary");
        dhw??=[];
        Require(dhw.Select(x=>x.StorageId).Distinct(StringComparer.Ordinal).Count()==dhw.Count&&dhw.All(x=>plant.Units.Any(u=>u.Id==x.StorageId&&u.Kind==StorageKind.DhwCylinder)),"Invalid DHW draw identity");
        var h=Heating.Prepare(snapshot,hours,outdoor,heating,GeneratorService.Heating);
        var c=Cooling.Prepare(snapshot,hours,outdoor,cooling);
        var direct=h.Demands.Concat(c.Thermal.Demands).ToArray();
        var generators=snapshot.Plants.SelectMany(p=>p.Plant.Generators).ToArray();
        var requests=new List<CircuitDemand>();
        var plans=new List<(PhysicalStorageUnit Unit,StorageResearchHour.State State,StorageResearchHour.Request Request,StorageResearchHour.Discharge[] Branches,StorageResearchHour.FlowSchedule? Flow,IReadOnlyDictionary<string,StorageResearchHour.TerminalFlow>? TerminalFlows)>();
        var served=new HashSet<string>(StringComparer.Ordinal);
        foreach(var u in plant.Units)
        {
            Require(u.Kind is StorageKind.HeatingBuffer or StorageKind.CoolingBuffer or StorageKind.DhwCylinder,"Unsupported storage kind");
            Require(u.HydraulicTopology is (StorageHydraulicTopology.DirectSeries or StorageHydraulicTopology.FourPortBuffer or StorageHydraulicTopology.IndirectHeatExchanger)&&u.ThermalModel==StorageThermalModel.FullyMixed&&u.BoosterGeneratorId is null&&u.ExchangePartnerStorageId is null,"Unsupported hydraulic topology");
            var service=u.Kind==StorageKind.HeatingBuffer?GeneratorService.Heating:u.Kind==StorageKind.CoolingBuffer?GeneratorService.Cooling:GeneratorService.Dhw;
            StorageResearchHour.Discharge[] branches;
            if(service==GeneratorService.Dhw)
            {
                Require(u.DischargeCircuitIds.Length==0,"DHW draw must use explicit potable-water boundary");
                var draw=dhw.SingleOrDefault(x=>x.StorageId==u.Id)??throw new InvalidOperationException("R7H5B: missing DHW draw boundary");
                Require(double.IsFinite(draw.Litres)&&draw.Litres>=0&&double.IsFinite(draw.ColdInletCelsius)&&double.IsFinite(draw.TapCelsius)&&draw.TapCelsius>draw.ColdInletCelsius,"Invalid DHW draw");
                branches=[new(u.Id,draw.Litres*u.WaterDensityKgPerL*u.WaterHeatCapacityKwhPerKgK*(draw.TapCelsius-draw.ColdInletCelsius),draw.TapCelsius)];
            }
            else
            {
                Require(u.DischargeCircuitIds.Length>0&&u.DischargeCircuitIds.All(served.Add),"Each discharge branch must have one storage owner");
                branches=u.DischargeCircuitIds.Select(id=>{
                    var d=direct.SingleOrDefault(x=>x.Id==id&&x.Service==service)??throw new InvalidOperationException("R7H5: missing matching circuit boundary: "+id);
                    Require(!generators.Any(g=>BuildingDispatcher.Connected(g,d)),"Direct generator bypass to storage-fed circuit unsupported");
                    return new StorageResearchHour.Discharge(id,d.DemandKw*hours,d.SinkCelsius,d.Priority);
                }).ToArray();
            }
            var b=boundaries.Single(x=>x.StorageId==u.Id);
            Require(double.IsFinite(b.ChargeOutletCelsius)&&double.IsFinite(b.MaximumRequestedChargeKwh)&&b.MaximumRequestedChargeKwh>=0,"Invalid charging boundary");
            var suppliers=u.ChargingGeneratorIds.Concat(service==GeneratorService.Dhw?generators.Where(g=>g.DhwStorageId==u.Id).Select(g=>g.Id):Enumerable.Empty<string>()).Distinct(StringComparer.Ordinal).ToArray();
            Require(suppliers.Length>0&&suppliers.All(id=>generators.Any(g=>g.Id==id&&g.Services.HasFlag(service))),"Unresolved or incompatible charging supplier");
            if(service==GeneratorService.Dhw)Require(generators.Where(g=>suppliers.Contains(g.Id,StringComparer.Ordinal)).All(g=>g.DhwStorageId is null||g.DhwStorageId==u.Id),"Conflicting DHW charging target");
            var flow=b.HydraulicSchedule;
            Require((u.HydraulicTopology==StorageHydraulicTopology.DirectSeries)==(flow is null),"Advanced hydraulic topology requires explicit flow schedule; direct-series does not accept it");
            var terminalFlows=service==GeneratorService.Heating?h.SingleActiveTerminalFlows:c.Thermal.SingleActiveTerminalFlows;
            if(flow is not null)
            {
                Require(suppliers.Length==1,"Advanced flow charging requires one declared supplier");
                var g=generators.Single(x=>x.Id==suppliers[0]);var perf=service==GeneratorService.Cooling?g.CoolingPerformance:g.HeatingPerformance;
                Require(perf is not null&&perf.PartLoadFactors is null&&perf.MinimumModulationFraction is null&&perf.AuxiliaryKw is null,"Advanced flow charging requires a performance model without unresolved intra-hour modulation/auxiliary power");
            }
            var state=previous[u.Id];
            var request=new StorageResearchHour.Request(hours,b.MaximumRequestedChargeKwh,branches.Sum(x=>x.DemandKwh),b.ChargeOutletCelsius,branches[0].DeliveryCelsius);
            var preview=StorageResearchHour.Step(u,state,request,branches,flow,terminalFlows);
            requests.Add(new CircuitDemand(u.Id,service,preview.ChargedKwh/hours,b.ChargeOutletCelsius,b.Priority){StorageSupplierIds=suppliers});
            plans.Add((u,state,request,branches,flow,terminalFlows));
        }
        // Mixed direct/storage supply with the same generator requires a joint hydraulic
        // operating point; permit only equal outlets for all positive linked requests.
        var all=direct.Where(d=>!served.Contains(d.Id)).Concat(requests).Concat(coils??[]).ToArray();
        VentilationWaterSide.ValidateSharedOutlets(snapshot,all,coils??[]);
        foreach(var g in generators)
        foreach(var mode in new[]{GeneratorService.Heating,GeneratorService.Cooling,GeneratorService.Dhw})
        {
            var active=all.Where(d=>d.Service==mode&&d.DemandKw>0&&BuildingDispatcher.Connected(g,d)).ToArray();
            Require(!active.Any(d=>d.StorageSupplierIds is not null)||active.Select(d=>d.SinkCelsius).Distinct().Count()<=1,"Different direct/charging outlets require a qualified hydraulic schedule");
        }
        foreach(var p in plans.Where(p=>p.Flow is not null))
        {
            var req=requests.Single(d=>d.Id==p.Unit.Id);
            if(req.DemandKw>0)
                Require(!all.Any(d=>d.Id!=req.Id&&d.DemandKw>0&&generators.Any(g=>BuildingDispatcher.Connected(g,req)&&BuildingDispatcher.Connected(g,d))),"Advanced fixed-flow charging cannot share an active generator without a qualified intra-hour schedule");
        }
        var generation=EquipmentAdmission.DispatchDraft(snapshot,hours,outdoor,all);
        var stores=new Dictionary<string,StorageResearchHour.Result>(StringComparer.Ordinal);
        var tapLitres=new Dictionary<string,double>(StringComparer.Ordinal);
        var delivery=new Dictionary<string,double>(StringComparer.Ordinal);
        foreach(var p in plans)
        {
            var receipt=generation.Circuits.Single(d=>d.Id==p.Unit.Id).Generators.Sum(g=>g.DeliveredKwh);
            var r=StorageResearchHour.Step(p.Unit,p.State,p.Request with {AvailableChargeKwh=receipt},p.Branches,p.Flow,p.TerminalFlows);
            Require(Math.Abs(r.ChargedKwh-receipt)<=1e-8*Math.Max(1,receipt),"Generator/storage receipt mismatch");
            if(r.Hydraulics is { } hydraulic&&receipt>0)
            {
                var op=generation.OperatingPoints.Single(x=>x.GeneratorId==generation.Circuits.Single(d=>d.Id==p.Unit.Id).Generators.Single(g=>g.DeliveredKwh>0).GeneratorId&&x.Service==generation.Circuits.Single(d=>d.Id==p.Unit.Id).Service);
                Require(hydraulic.Primary.PeakPowerKw<=op.AvailableCapacityKw+1e-8,"Primary flow exceeds actual generator instantaneous available capacity");
            }
            stores.Add(p.Unit.Id,r);
            if(p.Unit.Kind==StorageKind.DhwCylinder)
            {
                var draw=dhw.Single(x=>x.StorageId==p.Unit.Id);
                tapLitres.Add(p.Unit.Id,r.DeliveredKwh/(p.Unit.WaterDensityKgPerL*p.Unit.WaterHeatCapacityKwhPerKgK*(draw.TapCelsius-draw.ColdInletCelsius)));
            }
            else foreach(var pair in r.BranchDeliveryKwh)
            {
                var branch=p.Branches.Single(x=>x.Id==pair.Key);
                if(pair.Value>0)
                {
                    var tankOutlet=r.BranchStartCelsius[pair.Key];
                    if(p.Unit.Kind==StorageKind.HeatingBuffer)
                        Require(tankOutlet<=branch.DeliveryCelsius+1e-8||heating.Single(x=>x.Id==pair.Key).HeaderMixerPresent,"Hot storage branch requires declared temperature regulation: "+pair.Key);
                    else
                    {
                        var cc=cooling.Single(x=>x.Id==pair.Key);
                        Require(tankOutlet>=branch.DeliveryCelsius-1e-8||cc.HeaderMixerPresent,"Cold storage branch requires declared temperature regulation: "+pair.Key);
                        Require(cc.ColdHeaderCondensationProtected||tankOutlet>=cc.Terminals.Max(t=>t.DewPointCelsius+t.MarginKelvin)-1e-8,"Cold storage header requires condensation protection: "+pair.Key);
                    }
                }
                delivery.Add(pair.Key,pair.Value);
            }
        }
        var finishedH=h.FinishWithStorage(generation,delivery).Circuits;var finishedC=c.Thermal.FinishWithStorage(generation,delivery).Circuits;
        foreach(var p in plans.Where(p=>p.Flow is not null))
        foreach(var pair in stores[p.Unit.Id].Hydraulics!.Secondary)
        {
            var terminal=finishedH.Concat(finishedC).Single(x=>x.Id==pair.Key).Terminals.Single(x=>x.DeliveredKwh>0);
            Require(Math.Abs(terminal.OnHours-pair.Value.Hours)<=1e-8&&Math.Abs(terminal.HeaderVolumeM3*1000*p.Unit.WaterDensityKgPerL-pair.Value.BranchMassKg)<=1e-8*Math.Max(1,pair.Value.BranchMassKg),"Emitter/secondary flow receipt mismatch");
        }
        return new(generation,finishedH,finishedC,c.Controls,
            new System.Collections.ObjectModel.ReadOnlyDictionary<string,StorageResearchHour.Result>(stores)){DhwDeliveredLitres=new System.Collections.ObjectModel.ReadOnlyDictionary<string,double>(tapLitres)};
    }
}
