using IVANCALC.Eaw.Grasshopper.Runtime.Generation.Physical;
using IVANCALC.Eaw.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Storage.Physical;

/// <summary>
/// Opt-in R7E research bridge: one physical R7C generator dispatch and multiple
/// H/C/DHW storage units, without a second copy of generator heat as end use.
/// The accepted WP-21 Calculate ledger, native hydraulic plant, pumps and H505x
/// outputs do not call this bridge. Direct and storage charge are distinct sinks.
/// No subhour mode switching is inferred and source/sink temperature quality is
/// checked; unresolved parallel mixing/HX/booster coupling fails closed.
/// </summary>
public static class CoupledStorageResearchHour
{
    public const string Boundary="RESEARCH_R7E_GENERATION_STORAGE_COUPLED_HOUR; " +
        "R7C generator energy once, direct demand + physical tank discharge, explicit charge sink; " +
        "no zone feedback/HX/pipe losses/accepted source-exact WP21 energy ledger";

    public sealed record TankDemand(string StorageId,double DesiredChargeKwh,
        double RequestedDischargeKwh,double RequiredStorageOutletCelsius);
    public sealed record Result(GeneratorHourResult Generator,
        IReadOnlyDictionary<string,StorageResearchHour.Result> Storage,
        double HeatingDeliveredKwh,double CoolingDeliveredKwh,double DhwDeliveredKwh,
        double UnmetHeatingKwh,double UnmetCoolingKwh,double UnmetDhwKwh,
        double GeneratorToStorageKwh,double GeneratorToDirectKwh,
        double ThermalAllocationResidualKwh,double StorageEnergyResidualKwh,string Boundary);

    private static StorageService Service(PhysicalStorageUnit u)=>u.Services switch
    {
        StorageService.Heating=>StorageService.Heating,
        StorageService.Cooling=>StorageService.Cooling,
        StorageService.Dhw=>StorageService.Dhw,
        _=>throw new NotSupportedException("R7E-COUPLED-001: multiple-temperature water inventory requires explicit port-level model")
    };
    private static double UnitServiceEnergy(GeneratorUnitHour u,StorageService service)=>service switch
    {
        StorageService.Heating=>u.HeatingKwh,StorageService.Cooling=>u.CoolingKwh,
        _=>u.DhwKwh
    };
    private static double SourceTemperature(GeneratorHourRequest q,StorageService service)=>service switch
    {
        StorageService.Heating=>q.HeatingSinkCelsius,
        StorageService.Cooling=>q.CoolingSinkCelsius,
        _=>q.DhwSinkCelsius
    };
    private static double Demand(GeneratorHourRequest q,StorageService service)=>service switch
    {
        StorageService.Heating=>q.HeatingDemandKw*q.DurationHours,
        StorageService.Cooling=>q.CoolingDemandKw*q.DurationHours,
        _=>q.DhwDemandKw*q.DurationHours
    };

    public static Result Step(PhysicalGenerationPlant generatorPlant,PhysicalStoragePlant storagePlant,
        IReadOnlyDictionary<string,StorageResearchHour.State> storageStates,
        GeneratorHourRequest serviceDemand,IReadOnlyList<TankDemand> tankDemands)
    {
        GenerationPlantValidator.Validate(generatorPlant);
        StorageValidator.ValidateConnections(storagePlant,generatorPlant);
        ArgumentNullException.ThrowIfNull(serviceDemand);
        if(!double.IsFinite(serviceDemand.DurationHours)||serviceDemand.DurationHours<=0||
           new[]{serviceDemand.HeatingDemandKw,serviceDemand.CoolingDemandKw,serviceDemand.DhwDemandKw}
              .Any(x=>!double.IsFinite(x)||x<0))
            throw new ArgumentException("R7E-COUPLED-002: bad service demand");
        if(generatorPlant.Arrangement==GeneratorArrangement.SerialBooster)
            throw new NotSupportedException("R7E-COUPLED-003: booster buffer/source-temperature fixed point not qualified");
        if(tankDemands.GroupBy(x=>x.StorageId,StringComparer.Ordinal).Any(x=>x.Count()!=1))
            throw new ArgumentException("R7E-COUPLED-004: duplicate storage request");
        var linked=storagePlant.Units.ToDictionary(x=>x.Id,StringComparer.Ordinal);
        var preview=new Dictionary<string,(StorageService Service,double Charge,double Discharge,double Outlet)>();
        foreach(var t in tankDemands)
        {
            if(!linked.TryGetValue(t.StorageId,out var unit))
                throw new ArgumentException($"R7E-COUPLED-005: unknown storage {t.StorageId}");
            if(!storageStates.TryGetValue(t.StorageId,out var previous))
                throw new ArgumentException($"R7E-COUPLED-006: missing state {t.StorageId}");
            if(new[]{t.DesiredChargeKwh,t.RequestedDischargeKwh,t.RequiredStorageOutletCelsius}
                .Any(x=>!double.IsFinite(x)) || t.DesiredChargeKwh<0||t.RequestedDischargeKwh<0)
                throw new ArgumentException("R7E-COUPLED-007: nonfinite/negative storage demand");
            var s=Service(unit);
            var generatorOutlet=SourceTemperature(serviceDemand,s);
            if(t.DesiredChargeKwh>0 &&
               (s==StorageService.Cooling?generatorOutlet>unit.ChargeTargetCelsius:
                    generatorOutlet<unit.ChargeTargetCelsius))
                throw new InvalidOperationException("R7E-COUPLED-008: generator outlet cannot satisfy storage charging target");
            // Preview useful discharge without new generator heat, so storage energy
            // is prioritized once rather than drawing both tank+generator for same zone load.
            var trial=StorageResearchHour.Step(unit,previous,new(
                serviceDemand.DurationHours,0,t.RequestedDischargeKwh,generatorOutlet,
                t.RequiredStorageOutletCelsius));
            // Preview charging capacity against actual storage temperature/hysteresis;
            // over-requested plant heat is never dispatched and then silently discarded.
            var chargeTrial=StorageResearchHour.Step(unit,previous,new(
                serviceDemand.DurationHours,t.DesiredChargeKwh,0,generatorOutlet,
                t.RequiredStorageOutletCelsius));
            preview.Add(t.StorageId,(s,chargeTrial.ChargedKwh,trial.DeliveredKwh,
                t.RequiredStorageOutletCelsius));
        }
        var thermalDemand=new Dictionary<StorageService,double>();
        var directNeeded=new Dictionary<StorageService,double>();
        foreach(var s in new[]{StorageService.Heating,StorageService.Cooling,StorageService.Dhw})
        {
            var draw=preview.Values.Where(x=>x.Service==s).Sum(x=>x.Discharge);
            if(draw>Demand(serviceDemand,s)+1e-8)
                throw new InvalidOperationException("R7E-COUPLED-009: storage discharge exceeds physical end-use demand");
            directNeeded[s]=Math.Max(0,Demand(serviceDemand,s)-draw);
            thermalDemand[s]=directNeeded[s]+preview.Values.Where(x=>x.Service==s).Sum(x=>x.Charge);
        }
        var generated=GeneratorHourlyDispatcher.Step(generatorPlant,serviceDemand with
        {
            HeatingDemandKw=thermalDemand[StorageService.Heating]/serviceDemand.DurationHours,
            CoolingDemandKw=thermalDemand[StorageService.Cooling]/serviceDemand.DurationHours,
            DhwDemandKw=thermalDemand[StorageService.Dhw]/serviceDemand.DurationHours
        });
        var perServiceRemaining=new Dictionary<StorageService,Dictionary<string,double>>();
        var directDelivered=new Dictionary<StorageService,double>();
        double allocatedDirect=0;
        foreach(var s in new[]{StorageService.Heating,StorageService.Cooling,StorageService.Dhw})
        {
            var candidates=generated.Units.ToDictionary(u=>u.Id,u=>UnitServiceEnergy(u,s),StringComparer.Ordinal);
            // The common interval priority operator consumes each produced
            // device's resolved heat once. Remaining energy is available for
            // connected storage, never an additional end-use delivery.
            var allocation=EawGeneratorDispatch.AllocatePriority(directNeeded[s],
                generated.Units.Select(unit=>new EawGeneratorDispatch.Capacity(unit.Id,candidates[unit.Id])));
            foreach(var delivery in allocation.Deliveries)
            {
                candidates[delivery.GeneratorId]-=delivery.Energy;
                allocatedDirect+=delivery.Energy;
            }
            directDelivered[s]=directNeeded[s]-allocation.UnservedEnergy;
            perServiceRemaining[s]=candidates;
        }
        var allResult=new Dictionary<string,StorageResearchHour.Result>(StringComparer.Ordinal);
        double chargedTotal=0;
        foreach(var s in new[]{StorageService.Dhw,StorageService.Heating,StorageService.Cooling})
        {
            var requests=tankDemands.Where(x=>preview[x.StorageId].Service==s)
                .Select(x=>new StorageFleetResearchHour.ChargeRequest(x.StorageId,
                    preview[x.StorageId].Charge,preview[x.StorageId].Discharge,
                    SourceTemperature(serviceDemand,s),preview[x.StorageId].Outlet)).ToArray();
            if(requests.Length==0)continue;
            var fleet=StorageFleetResearchHour.Step(storagePlant,storageStates,
                perServiceRemaining[s],requests,serviceDemand.DurationHours);
            foreach(var (id,res) in fleet.Units)
            {allResult.Add(id,res);chargedTotal+=res.ChargedKwh;}
            perServiceRemaining[s]=fleet.GeneratorRemainingKwh.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
        }
        var unused=perServiceRemaining.Values.SelectMany(x=>x.Values).Sum();
        // A generator production receipt that is neither delivered nor stored has
        // no physical sink. Reject, never invent an energy sink or duplicate it.
        if(unused>1e-8)
            throw new InvalidOperationException("R7E-COUPLED-010: unabsorbed generator heat requires plant redispatch");
        double StoredDelivery(StorageService s)=>allResult
            .Where(x=>preview[x.Key].Service==s).Sum(x=>x.Value.DeliveredKwh);
        var heating=directDelivered[StorageService.Heating]+StoredDelivery(StorageService.Heating);
        var cooling=directDelivered[StorageService.Cooling]+StoredDelivery(StorageService.Cooling);
        var dhw=directDelivered[StorageService.Dhw]+StoredDelivery(StorageService.Dhw);
        var totalProduction=generated.HeatingDeliveredKwh+generated.CoolingDeliveredKwh+generated.DhwDeliveredKwh;
        var allocationResidual=totalProduction-allocatedDirect-chargedTotal;
        if(!EawThermalServiceBalance.PartitionCloses(totalProduction,new[]{allocatedDirect,chargedTotal},1e-8))
            throw new InvalidOperationException("R7E-COUPLED-011: generator thermal allocations not conserved");
        return new(generated,allResult,heating,cooling,dhw,
            Math.Max(0,Demand(serviceDemand,StorageService.Heating)-heating),
            Math.Max(0,Demand(serviceDemand,StorageService.Cooling)-cooling),
            Math.Max(0,Demand(serviceDemand,StorageService.Dhw)-dhw),
            chargedTotal,allocatedDirect,allocationResidual,
            allResult.Values.Sum(x=>x.ResidualKwh),Boundary);
    }
}
