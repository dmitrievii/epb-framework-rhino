using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Explicit, physically constrained second ISO52016 thermal pass in the
/// SAME hourly solver with persisted zone state. Only source-confirmed capacities.
/// No feedback into Stage3C/H505x and no repeat generator dispatch.</summary>
public static class En15316Part2PhysicalCalculateRuntime
{
    public const string Boundary="SEPARATE_SOURCED_CAPACITY_ISO52016_THERMAL_FEEDBACK_NO_H505X_POSTING";
    public sealed record Projection(EpbThermalBalanceResult PhysicalThermalBalance,
        IReadOnlyList<En15316Part2HourlyDeliveryRuntime.Result> Zones,
        En15316Part2BuildingLedger.Result Building,
        string Boundary, string Status)
    {
        public IReadOnlyList<En15316C4IsoCoupledRuntime.Zone> HydronicZones { get; init; }
            = Array.Empty<En15316C4IsoCoupledRuntime.Zone>();
        public int? HydronicIterations { get; init; }
        public double? HydronicTemperatureResidualC { get; init; }
        public En15316SourceChainRuntime.Coupled? SourceChain { get; init; }
        public En15316Part3ThermalFeedbackRuntime.Result? DistributionThermalFeedback { get; init; }
    }

    public static Projection? TryFromCalculate(EawModel model,
        EawIso52016HourlyMaterialization materialization,
        IReadOnlyList<EawAdaptiveControlDefinition>? controls=null,
        IReadOnlyList<EawAvfControlDefinition>? avf=null,
        EawIso52016HourlyExecutionResult? baseline=null)
    {
        var systems=model.Systems;
        if(systems is null || (systems.HourlyEmitterAvailableCapacities.Count==0 && systems.HourlyC4HydronicBoundaries.Count==0 && systems.HourlySourceCouplingLinks.Count==0))
        {
            if(systems?.HourlyEmissionAuxiliaryDevices.Count>0)
                throw new InvalidOperationException("EN2-4C1-CALC-001: auxiliary-only configuration does not authorize invented terminal capacities.");
            return null;
        }
        var source=systems.HourlySourceCouplingLinks.Count>0
            ? En15316SourceChainRuntime.Execute(materialization,systems,baseline,controls,avf)
            : null;
        var water=source?.Water ?? (systems.HourlyC4HydronicBoundaries.Count>0
            ? En15316C4IsoCoupledRuntime.Execute(materialization,
                systems.HourlyC4HydronicBoundaries,systems.HourlyEmitterAvailableCapacities,controls,avf)
            : null);
        var capacity=water?.Capacities ?? systems.HourlyEmitterAvailableCapacities
            .ToDictionary(x=>x.ZoneId,StringComparer.Ordinal);
        var run=water?.Run ?? EawIso52016HourlyExecutor.ExecuteWithTrace(
            materialization,"ISO52016-SOURCED-EMITTER",controls,avf,null,capacity);
        var required=run.RequiredLoadWattsByZoneId ?? throw new InvalidOperationException("EN2-4C1-CALC-002: solver omitted required load.");
        var zones=new List<En15316Part2HourlyDeliveryRuntime.Result>();
        var first=materialization.InputsByZoneId.Values.First();
        int start=first.InitializationHours; int count=first.AnnualHours;
        var time=first.Boundary.DurationSeconds.Skip(start).Take(count).ToArray();
        if(time.Any(dt=>Math.Abs(dt-3600)>1e-8))
            throw new InvalidOperationException("EN2-4C1-CALC-003: hourly ledger requires 3600-second reporting steps.");
        foreach(var zone in run.ThermalBalance.Zones)
        {
            var input=materialization.InputsByZoneId[zone.ZoneId];
            if(input.InitializationHours!=start || input.AnnualHours!=count)
                throw new InvalidOperationException("EN2-4C1-CALC-004: zone reporting axes differ.");
            var loads=required[zone.ZoneId].Skip(start).Take(count).ToArray();
            var physical=zone.Hourly?.SignedLoadWatts.Skip(start).Take(count).ToArray()
                ?? throw new InvalidOperationException("EN2-4C1-CALC-005: physical hourly loads absent.");
            var cap=capacity[zone.ZoneId];
            var heating=loads.Select(x=>Math.Max(x,0)/1000d).ToArray();
            var cooling=loads.Select(x=>Math.Max(-x,0)/1000d).ToArray();
            var ah=cap.AvailableHeatingWatts.Skip(start).Take(count)
                .Select(x=>Math.Min(x,input.Zone.MaximumHeatingPowerWatts)/1000d).ToArray();
            var ac=cap.AvailableCoolingWatts.Skip(start).Take(count)
                .Select(x=>Math.Min(x,input.Zone.MaximumCoolingPowerWatts)/1000d).ToArray();
            var delivery=En15316Part2HourlyDeliveryRuntime.Reconcile(zone.ZoneId,heating,cooling,ah,ac,
                cap.Source,Array.Empty<En15316Part2HourlyDeliveryRuntime.Auxiliary>());
            for(int i=0;i<count;i++)
            {
                double expected=delivery.Hours[i].DeliveredHeatingKwh-delivery.Hours[i].DeliveredCoolingKwh;
                if(Math.Abs(expected-physical[i]/1000d)>1e-7*Math.Max(1,Math.Abs(expected)))
                    throw new InvalidOperationException("EN2-4C1-CALC-006: solver delivered load differs from ledger: "+zone.ZoneId+"/"+i);
            }
            zones.Add(delivery);
        }
        // Every auxiliary full-time-axis series MUST match the prepared climate before slicing.
        foreach(var d in systems.HourlyEmissionAuxiliaryDevices)
            if(d.PowerW is null || d.OperatingFraction is null ||
                d.PowerW.Count!=first.Boundary.Count || d.OperatingFraction.Count!=first.Boundary.Count)
                throw new InvalidOperationException("EN2-4C1-CALC-007: device series must include initialization and annual hours.");
        var auxiliaries=systems.HourlyEmissionAuxiliaryDevices.Select(d=>d with {
            PowerW=d.PowerW.Skip(start).Take(count).ToArray(),
            OperatingFraction=d.OperatingFraction.Skip(start).Take(count).ToArray()}).ToArray();
        // Only the final converged source-chain dispatch may contribute pump electricity.
        // This synthetic DEVICE is not posted to H505x; duplicates with externally
        // accounted pumps are rejected by the existing exclusive building ledger.
        var deviceList=new List<En15316Part2HourlyDeliveryRuntime.Auxiliary>(auxiliaries);
        if(source is not null)
            foreach(var plant in source.Plants.Where(p=>p.HydraulicHours is not null))
            {
                var h=plant.HydraulicHours!;
                if(h.Count!=first.Boundary.Count || string.IsNullOrWhiteSpace(plant.PumpDeviceId))
                    throw new InvalidOperationException("EN2-4C3-032: converged pump time axis and device identity required.");
                deviceList.Add(new En15316Part2HourlyDeliveryRuntime.Auxiliary(
                    plant.PumpDeviceId!,"DISTRIBUTION","OPERATION:4C3_COMPUTED_FROM_SOURCED_PUMP_CURVE",
                    h.Skip(start).Take(count).Select(x=>x.ElectricalPowerW).ToArray(),
                    h.Skip(start).Take(count).Select(x=>x.DutyFraction).ToArray()));
            }
        var building=En15316Part2BuildingLedger.Reconcile(zones,deviceList,1d);
        if(source is not null)
            En15316Part3ThermalFeedbackRuntime.VerifyAuxiliaryOwner(source,building,start);
        return new Projection(run.ThermalBalance,zones.AsReadOnly(),building,
            source is not null?source.Boundary:water is null?Boundary:En15316C4IsoCoupledRuntime.Boundary,
            source?.ThermalFeedback is not null
                ?"5B_DISTRIBUTION_PUMP_SYSTEM_HEAT_COUPLED_TO_ISO52016_NOT_H505X":
            source is not null && source.Plants.Any(x=>x.HydraulicHours is not null)
                ?"4C3_FIXED_SPEED_SHARED_HYDRAULICS_PUMP_ELECTRICITY_RESEARCH_NO_H505X":
            source is not null?"4C2_SOURCE_DISTRIBUTION_STORAGE_EMISSION_ROOM_RESEARCH_NOT_H505X":
                water is null?"SOURCE_BOUNDED_THERMAL_STATE_REPLAY_NOT_NORMATIVE_CLAUSE_6_5":
                "C4_WATER_ROOM_FIXED_POINT_NO_PLANT_DISPATCH_NO_CLAUSE_6_5")
        {
            HydronicZones=water?.WaterZones ?? Array.Empty<En15316C4IsoCoupledRuntime.Zone>(),
            HydronicIterations=water?.Iterations,
            HydronicTemperatureResidualC=water?.MaxTemperatureResidualC,
            SourceChain=source,
            DistributionThermalFeedback=source?.ThermalFeedback
        };
    }
}
