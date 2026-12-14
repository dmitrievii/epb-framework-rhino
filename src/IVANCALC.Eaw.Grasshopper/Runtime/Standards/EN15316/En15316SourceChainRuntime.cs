using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stage 4C.2 opt-in research coupling of EXISTING Zone-Manager-frozen
/// generator, circuit, storage, C.4 emitter and stateful ISO 52016. One dispatch per
/// plant per candidate thermal history; candidate dispatches are discarded, not
/// booked. No guessed hydraulic topology, distribution UA, allocation priority,
/// DHW draw, auxiliary power, monthly H505x or certificate final-energy posting.</summary>
public static class En15316SourceChainRuntime
{
    public const string Boundary="4C2_SOURCE_DISPATCH_ONE_PER_PLANT_PER_CANDIDATE; EXPLICIT_NONRECOVERABLE_DISTRIBUTION_UA; " +
        "OPTIONAL_HOMOGENEOUS_STORE; C4_TERMINAL_ISO52016_FEEDBACK; NOT_H505X; NO_DHW_NO_PUMP_GUESS";

    public sealed record Plant(EawSourceLink Link, string SystemId,
        EawUniversalGenerationPlant Generation, EawResolvedHourlyHeatingCircuit Circuit,
        EawResolvedHourlyStorage? Storage,
        IReadOnlyDictionary<string,EawHourlyC4HydronicBoundary> Emitters);

    public sealed record Hour(int Index, double DemandRoomKwh, double GeneratorRequestKwh,
        double GeneratedKwh, double CarrierInputKwh, double StorageUsefulKwh,
        double StorageDeltaKwh, double StorageAmbientExchangeKwh,
        double DistributionLossKwh, double TerminalBudgetKwh,
        double DeliveredToRoomsKwh, double UnusedTerminalKwh,
        double FirstLawResidualKwh, double WaterSupplyC, string Source)
    {
        /// <summary>Electrical pump energy thermalized INTO WATER behind the
        /// store and generator. Counted exactly once in plant first-law residual.</summary>
        public double PumpHeatToWaterKwh { get; init; }
    }
    public sealed record PlantResult(string SystemId,IReadOnlyList<Hour> Hours,
        IReadOnlyDictionary<string,IReadOnlyList<double>> ZoneAllocatedKwh,
        string Source)
    {
        public double AnnualGeneratorKwh(int initialization)=>Hours.Skip(initialization).Sum(x=>x.GeneratedKwh);
        public double AnnualCarrierKwh(int initialization)=>Hours.Skip(initialization).Sum(x=>x.CarrierInputKwh);
        public double AnnualRoomKwh(int initialization)=>Hours.Skip(initialization).Sum(x=>x.DeliveredToRoomsKwh);
        public double AnnualDistributionKwh(int initialization)=>Hours.Skip(initialization).Sum(x=>x.DistributionLossKwh);
        public double AnnualStorageAmbientKwh(int initialization)=>Hours.Skip(initialization).Sum(x=>x.StorageAmbientExchangeKwh);
        public double AnnualStorageDeltaKwh(int initialization)=>Hours.Skip(initialization).Sum(x=>x.StorageDeltaKwh);
        public IReadOnlyList<En15316SharedHydraulicsRuntime.Hour>? HydraulicHours { get; init; }
        public string? PumpDeviceId { get; init; }
        /// <summary>Reporting-only physical heat split of the SAME electrical
        /// pump joules already booked to Distribution. Not additional energy;
        /// thermal source posting to water/zone is not yet enabled.</summary>
        public IReadOnlyList<En15316Part3PhysicalRuntime.PumpResult>? PumpThermalAudits { get; init; }
        /// <summary>Mixed return from explicit three-way bypass: room extraction
        /// divided by actual shared pump water volume. Null if plant has no network.</summary>
        public IReadOnlyList<double>? HydraulicMixedReturnC { get; init; }
        public IReadOnlyList<double>? HydraulicBypassVolumeM3 { get; init; }
        /// <summary>EN3 pipe heat is sourced from the one plant dispatch, and is
        /// part of the distribution budget, not an additional delivered terminal load.</summary>
        public IReadOnlyList<En15316Part3PhysicalRuntime.DistributionLedger>? PipeThermalHours { get; init; }
        public double AnnualPumpElectricityKwh(int initialization)=>HydraulicHours?.Skip(initialization)
            .Sum(x=>x.ElectricalKwh) ?? 0d;
    }
    public sealed record Coupled(EawIso52016HourlyExecutionResult Run,
        En15316C4IsoCoupledRuntime.Coupled Water,
        IReadOnlyList<PlantResult> Plants,int Iterations,double MaximumUnusedKwh,
        double MaximumRoomPowerDeltaW,string Boundary)
    {
        public En15316Part3ThermalFeedbackRuntime.Result? ThermalFeedback { get; init; }
    }

    private static void Require(bool value,string code,string detail)
    { if(!value)throw new InvalidOperationException($"EN2-4C2-{code}: {detail}"); }
    private static bool Close(double a,double b,double tol=1e-7)=>
        Math.Abs(a-b)<=tol*Math.Max(1,Math.Abs(a)+Math.Abs(b));

    /// <summary>Stage 7.1: a completed hydronic/ISO fixed point must converge in
    /// BOTH delivered power and temperature whenever pipe/pump feedback is active.
    /// Checking only the final water/heat residual after all 16 iterations is
    /// insufficient: it can produce physically different zone temperatures.</summary>
    public static bool IsNumericallyConverged(double maximumRoomPowerDeltaW,
        double maximumUnusedTerminalKwh,double maximumReturnAndRoomTemperatureDeltaK,
        bool hasThermalFeedback) =>
        double.IsFinite(maximumRoomPowerDeltaW) && maximumRoomPowerDeltaW>=0 &&
        double.IsFinite(maximumUnusedTerminalKwh) && maximumUnusedTerminalKwh>=0 &&
        maximumRoomPowerDeltaW<=1.0 && maximumUnusedTerminalKwh<=0.002 &&
        (!hasThermalFeedback || (double.IsFinite(maximumReturnAndRoomTemperatureDeltaK) &&
                                 maximumReturnAndRoomTemperatureDeltaK>=0 &&
                                 maximumReturnAndRoomTemperatureDeltaK<=0.015));

    public static IReadOnlyList<Plant> Resolve(EawBuildingSystems systems,
        EawIso52016HourlyMaterialization materialization)
    {
        Require(systems.HourlySourceCouplingLinks.Count>0,"002","not explicitly enabled");
        Require(systems.HourlyC4HydronicBoundaries.Count>0,"003","missing C.4 emitter inventory");
        var sourceIds=new HashSet<int>();
        var ownedZones=new HashSet<string>(StringComparer.Ordinal);
        var emitters=systems.HourlyC4HydronicBoundaries.ToDictionary(x=>x.ZoneId,StringComparer.Ordinal);
        var plants=new List<Plant>();
        var pumpOwners=new HashSet<string>(StringComparer.Ordinal);
        foreach(var link in systems.HourlySourceCouplingLinks)
        {
            link.Validate();
            Require(link.HeatingSystemIndex<systems.Heating.Count&&sourceIds.Add(link.HeatingSystemIndex),"004","unknown or duplicate plant ownership");
            var data=systems.Heating[link.HeatingSystemIndex].Data;
            Require(data is not null&&data.ResolvedGenerationPlant is not null&&data.ResolvedHourlyHeatingCircuit is not null,
                "005","no frozen generator and complete hourly circuit in Zone Manager");
            var ids=data!.ZoneIds.Select(x=>x.Value).ToHashSet(StringComparer.Ordinal);
            Require(ids.Count>0&&ids.SetEquals(link.AllocationWeights.Keys)&&ids.All(ownedZones.Add) &&
                ids.All(x=>emitters.ContainsKey(x)&&materialization.InputsByZoneId.ContainsKey(x)),
                "006","explicit zone allocation, C.4 emitter and heating ownership must match without overlap");
            var circuit=data.ResolvedHourlyHeatingCircuit!;
            circuit.Validate();
            Require(circuit.NonRecoverableDistributionUaWattsPerKelvin.HasValue,
                "007","distribution loss UA must be explicitly resolved (zero is allowed)");
            UniversalGenerationRuntime.Validate(data.ResolvedGenerationPlant!);
            var storage=data.ResolvedHourlyStorage;
            storage?.Validate();
            Require(storage?.TankInTank is null,"008","combined DHW tank-in-tank requires a jointly scheduled draw and is not yet supported");
            var matched=ids.ToDictionary(x=>x,x=>emitters[x],StringComparer.Ordinal);
            Require(link.EnableThermalFeedback ||
                (link.ThermalPipeSections is null || link.ThermalPipeSections.Count==0),
                "053","inactive Stage5B cannot silently discard an authored pipe thermal inventory");
            if(link.EnableThermalFeedback)
            {
                Require(link.InjectionTopology=="DOWNSTREAM_STORAGE_UPSTREAM_DISTRIBUTION",
                    "054","pump heat location must be frozen explicitly after storage and before distribution");
                Require(link.SharedHydraulicNetwork is not null &&
                    link.SharedHydraulicNetwork.ThermalPartition is not null,
                    "040","Stage5B feedback requires common physical pump with sourced complete partition");
                Require(Math.Abs(circuit.NonRecoverableDistributionUaWattsPerKelvin!.Value)<1e-12,
                    "041","Stage5B thermal pipe inventory replaces, not supplements, preexisting NONRECOVERABLE UA");
                var pipes=link.ThermalPipeSections;
                Require(pipes is not null && pipes.Count>0 &&
                    pipes.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()==pipes.Count,
                    "042","Stage5B unique nonempty physical pipe inventory required");
                foreach(var pipe in pipes!)
                {
                    pipe.Validate();
                    Require(ids.Contains(pipe.ZoneId),"043","pipe heat owner must be in the same frozen heating system");
                }
                var partition=link.SharedHydraulicNetwork!.ThermalPartition!;
                if(partition.HeatToConditionedZoneFraction>0)
                {
                    Require(partition.ConditionedZoneId is not null && ids.Contains(partition.ConditionedZoneId) &&
                        partition.ConditionedZoneConvectiveFraction is >=0 and <=1 &&
                        double.IsFinite(partition.ConditionedZoneConvectiveFraction.Value),
                        "044","explicit conditioned pump heat zone and air/radiant split required");
                }
                Require(partition.HeatToWaterFraction >=
                    link.SharedHydraulicNetwork.WireToWaterEfficiency-1e-8,
                    "045","hydraulic pump work must be thermalized in the water circuit");
            }
            if(link.SharedHydraulicNetwork is { } network)
            {
                int axis=materialization.InputsByZoneId[ids.First()].Boundary.Count;
                network.Validate(ids,axis);
                Require(pumpOwners.Add(network.PumpDeviceId),"030","shared pump DeviceId must be unique across plants");
                Require(matched.Values.All(b=>!b.Equipment.MixingValvePresent &&
                    (!b.FlowModulationPermitted || network.ThreeWayConstantFlowBypass)),"031",
                    "modulating emitter needs explicit three-way constant-flow bypass; primary/secondary mixers unsupported");
            }
            Require(matched.Values.All(x=>x.Equipment.Network is not {Branches.Count:>0} &&
                x.Equipment.RatedPowerScope=="POWER_PER_ZONE_IDENTICAL"),
                "009","unknown shared hydraulic emitter network cannot be synthesized");
            plants.Add(new Plant(link,$"HeatingSystem-{link.HeatingSystemIndex+1}",
                data.ResolvedGenerationPlant!,circuit,storage,matched));
        }
        Require(ownedZones.SetEquals(emitters.Keys),"010","all declared C.4 emitters require a uniquely linked plant");
        Require(ownedZones.Concat(systems.HourlyEmitterAvailableCapacities.Select(c=>c.ZoneId))
            .ToHashSet(StringComparer.Ordinal).SetEquals(materialization.InputsByZoneId.Keys) &&
            systems.HourlyEmitterAvailableCapacities.All(c=>!ownedZones.Contains(c.ZoneId)),
            "011","all remaining zones require separately confirmed cooling/heating capacity");
        return plants.AsReadOnly();
    }

    private static double Potential(EawHourlyC4HydronicBoundary b,double supplyC,double roomC,int i,
        double? constrainedFlowFraction=null)
    {
        var e=b.Equipment;
        var on=global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.EvaluateOnCapacity(
            roomC,supplyC,e.NominalEmitterPowerKw,e.NominalMeanWaterToAirDeltaK,
            e.NominalWaterDeltaK,e.EmitterExponent,e.WaterVolumetricHeatCapacityKwhPerM3K,
            e.MaximumEmitterFlowTemperatureC,e.MixingValvePresent,
            constrainedFlowFraction??b.FlowAvailableFraction[i]);
        return on.HeatPowerKw*b.AllowedOnFraction[i];
    }

    /// <summary>Weighted capped water filling: no energy allocated to a zero-load branch;
    /// surplus share is redistributed only to another branch with declared demand.
    /// Weights are frozen authoring inputs, not inferred equal allocation.</summary>
    public static IReadOnlyDictionary<string,double> Allocate(double budgetKwh,
        IReadOnlyDictionary<string,double> requestsKwh,IReadOnlyDictionary<string,double> priority)
    {
        Require(double.IsFinite(budgetKwh)&&budgetKwh>=0,"012","invalid source thermal budget");
        Require(requestsKwh.Count>0&&requestsKwh.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(priority.Keys) &&
                requestsKwh.Values.All(x=>double.IsFinite(x)&&x>=0) &&
                priority.Values.All(x=>double.IsFinite(x)&&x>0),"013","unowned or invalid terminal demand");
        var result=requestsKwh.Keys.ToDictionary(x=>x,x=>0d,StringComparer.Ordinal);
        var unsatisfied=new HashSet<string>(requestsKwh.Where(x=>x.Value>1e-12).Select(x=>x.Key),StringComparer.Ordinal);
        double remaining=budgetKwh;
        while(remaining>1e-12&&unsatisfied.Count>0)
        {
            var w=unsatisfied.Sum(x=>priority[x]);
            Require(w>0,"014","zero allocation weights");
            var assigned=0d;
            foreach(var id in unsatisfied.OrderBy(x=>x,StringComparer.Ordinal).ToArray())
            {
                var take=Math.Min(Math.Max(0,requestsKwh[id]-result[id]),remaining*priority[id]/w);
                result[id]+=take;
                assigned+=take;
            }
            remaining=Math.Max(0,remaining-assigned);
            foreach(var id in unsatisfied.ToArray())
                if(requestsKwh[id]-result[id]<1e-10)unsatisfied.Remove(id);
            if(assigned<=1e-12)break;
        }
        return result;
    }

    /// <summary>Dispatch one candidate building thermal history through a source once.
    /// The caller MUST subsequently reconcile real C.4/ISO delivery; any unused heat
    /// is an uncommitted candidate, not a silently accepted final energy sink.</summary>
    public static IReadOnlyList<PlantResult> Dispatch(IReadOnlyList<Plant> plants,
        IReadOnlyDictionary<string,IReadOnlyList<double>> requestedRoomKwh,
        IReadOnlyList<HourlyGenerationProductionRuntime.WeatherStep> weather,
        IReadOnlyDictionary<string,IReadOnlyList<double>>? ambientByZone=null,
        IReadOnlyDictionary<string,IReadOnlyList<double>>? returnByPlant=null)
    {
        Require(weather.Count>0,"015","weather timeline empty");
        var results=new List<PlantResult>();
        foreach(var plant in plants)
        {
            var n=weather.Count;
            foreach(var id in plant.Emitters.Keys)
                Require(requestedRoomKwh.TryGetValue(id,out var a)&&a.Count==n &&
                    a.All(x=>double.IsFinite(x)&&x>=0),"016","missing zone demand timeline");
            var allocations=plant.Emitters.Keys.ToDictionary(x=>x,x=>new double[n],StringComparer.Ordinal);
            var hours=new Hour[n];
            var hydraulic=plant.Link.SharedHydraulicNetwork is null?null:
                new En15316SharedHydraulicsRuntime.Hour[n];
            var pipeThermal=plant.Link.EnableThermalFeedback
                ?new En15316Part3PhysicalRuntime.DistributionLedger[n]:null;
            var tank=plant.Storage is null?null:new PhysicalStorageRuntime.State(plant.Storage.InitialTemperatureCelsius);
            EawHourlyGenerationState? state=null;
            for(int i=0;i<n;i++)
            {
                var w=weather[i];
                Require(double.IsFinite(w.OutdoorTemperatureCelsius)&&double.IsFinite(w.DurationHours)&&w.DurationHours>0,
                    "017","bad hourly weather step");
                Require(Math.Abs(w.DurationHours-1)<1e-9,"018","4C.2 source chain aligned to ISO 3600-second hours only");
                var demand=plant.Emitters.Keys.Sum(id=>requestedRoomKwh[id][i]);
                if(hydraulic is not null)
                {
                    var perZone=plant.Emitters.Keys.ToDictionary(id=>id,id=>requestedRoomKwh[id][i],StringComparer.Ordinal);
                    hydraulic[i]=global::IVANCALC.Eaw.Grasshopper.Runtime.Hydronics.FixedSpeedParallelHydronicNetworkSolver.Solve(
                        plant.Link.SharedHydraulicNetwork!,perZone,plant.Emitters,i,n,w.DurationHours);
                }
                var curve=HourlyHeatingCircuitRuntime.Evaluate(plant.Circuit,
                    w.OutdoorTemperatureCelsius,demand/w.DurationHours,w.DurationHours);
                double pumpHeatWater=0d;
                if(plant.Link.EnableThermalFeedback)
                {
                    Require(hydraulic is not null && plant.Link.SharedHydraulicNetwork?.ThermalPartition is { },
                        "046","thermal feedback cannot operate without hydraulic electricity and heat partition");
                    var network=plant.Link.SharedHydraulicNetwork!;
                    var pumpThermalPartition=network.ThermalPartition!;
                    var h=hydraulic![i];
                    var pump=En15316Part3PhysicalRuntime.EvaluatePump(
                        new En15316Part3PhysicalRuntime.PumpDevice(
                            network.PumpDeviceId,h.TotalFlowM3h,h.PumpHeadKpa,h.ElectricalPowerW,
                            h.DutyFraction*w.DurationHours,network.Source),
                        new En15316Part3PhysicalRuntime.PumpHeatFractions(
                            pumpThermalPartition.HeatToWaterFraction,pumpThermalPartition.HeatToConditionedZoneFraction,
                            pumpThermalPartition.HeatToExternalFraction,pumpThermalPartition.Source));
                    pumpHeatWater=pump.ToWaterKwh;
                }
                var requestedLoss=curve.NonRecoverableDistributionLossKilowattHours;
                if(pipeThermal is not null)
                {
                    Require(ambientByZone is not null,"047","hourly zone state required for recovered pipe heat");
                    double waterReturn=returnByPlant is not null &&
                        returnByPlant.TryGetValue(plant.SystemId,out var rt) && rt.Count==n
                            ?rt[i]:curve.EmitterSupplyTemperatureCelsius; // SEED ONLY; final return is iterated.
                    Require(double.IsFinite(waterReturn) && waterReturn<=curve.EmitterSupplyTemperatureCelsius+1e-7,
                        "048","physical supply/return temperatures required");
                    var waterMean=(curve.EmitterSupplyTemperatureCelsius+waterReturn)/2d;
                    var pipes=plant.Link.ThermalPipeSections.Select(section=>
                    {
                        Require(ambientByZone!.TryGetValue(section.ZoneId,out var room) && room is not null && room.Count==n &&
                            double.IsFinite(room[i]),"049","missing zone ambient temperature for pipe section");
                        var ambient=section.AmbientIsConditionedZone?room![i]:section.FixedAmbientCelsius!.Value;
                        return new En15316Part3PhysicalRuntime.PipeSection(section.Id,section.ZoneId,
                            En15316Part3PhysicalRuntime.Service.Heating,
                            section.PsiWattsPerMetreKelvin,section.LengthMetres,
                            section.EquivalentLengthMetres,waterMean,ambient,
                            hydraulic![i].DutyFraction*w.DurationHours,
                            section.AmbientIsConditionedZone,section.Source);
                    }).ToArray();
                    pipeThermal[i]=En15316Part3PhysicalRuntime.EvaluatePipes(pipes);
                    requestedLoss=pipeThermal[i].HeatWaterToAmbientKwh;
                    Require(requestedLoss>=-1e-9,"050",
                        "heating pipe gains FROM ambient require a reversible source model, not silent clipping");
                }
                var request=Math.Max(0d,demand+requestedLoss-pumpHeatWater);
                double generated,carrier,circuitUseful,ambient=0,delta=0;
                if(plant.Storage is null)
                {
                    var g=global::IVANCALC.Eaw.Grasshopper.Runtime.Generation.HourlyHeatGenerationDispatcher.Step(plant.Generation,
                        new EawHourlyGenerationRequest(w.DurationHours,w.OutdoorTemperatureCelsius,
                            request/w.DurationHours,curve.GeneratorRequiredSupplyTemperatureCelsius),state);
                    state=g.NextState;
                    generated=g.ByGenerator.Sum(x=>x.HeatingHeatKilowattHours);
                    carrier=g.ByGenerator.Sum(x=>x.CarrierInputKilowattHours);
                    circuitUseful=generated;
                }
                else
                {
                    var step=HourlyStorageProductionRuntime.Step(plant.Generation,plant.Storage,
                        tank!,state,w.DurationHours,w.OutdoorTemperatureCelsius,request,
                        curve.EmitterSupplyTemperatureCelsius);
                    tank=step.Tank.EndState;state=step.Generator.NextState;
                    generated=step.GeneratorHeatKilowattHours;
                    carrier=step.CarrierInputKilowattHours;
                    circuitUseful=step.Tank.DeliveredUsefulKilowattHours;
                    ambient=step.Tank.AmbientExchangeKilowattHours;
                    delta=step.Tank.DeltaStoredEnergyKilowattHours;
                }
                // Electricity-to-water pump heat is a distinct physical heat source;
                // it is NOT generated heat and NEVER posted as a second electric input.
                double circuitWithPump=circuitUseful+pumpHeatWater;
                if(pipeThermal is not null)
                    Require(circuitWithPump+1e-8>=requestedLoss,"051",
                        "source-starved thermal pipe model: water temperature cannot remain frozen");
                double distributionLoss=Math.Min(circuitWithPump,requestedLoss);
                var budget=Math.Max(0,circuitWithPump-distributionLoss);
                var demandMap=plant.Emitters.Keys.ToDictionary(id=>id,id=>requestedRoomKwh[id][i],StringComparer.Ordinal);
                var allocated=Allocate(budget,demandMap,plant.Link.AllocationWeights);
                foreach(var (id,energy) in allocated)allocations[id][i]=energy;
                double distributed=allocated.Values.Sum();
                double unused=budget-distributed;
                double residual=generated+pumpHeatWater-ambient-delta-distributionLoss-distributed-unused;
                Require(Close(residual,0,2e-7)&&generated>=-1e-9&&carrier>=-1e-9&&
                    circuitUseful>=-1e-9&&unused>=-1e-8,"019","generator/storage/pipe/terminal first-law violation");
                hours[i]=new Hour(i,demand,request,generated,carrier,circuitUseful,delta,ambient,
                    distributionLoss,budget,distributed,unused,residual,
                    curve.EmitterSupplyTemperatureCelsius,plant.Link.Source)
                {PumpHeatToWaterKwh=pumpHeatWater};
            }
            IReadOnlyList<En15316Part3PhysicalRuntime.PumpResult>? pumpThermalAudit=null;
            if(hydraulic is not null && plant.Link.SharedHydraulicNetwork?.ThermalPartition is { } partition)
            {
                var network=plant.Link.SharedHydraulicNetwork;
                var physical=new En15316Part3PhysicalRuntime.PumpResult[n];
                for(int i=0;i<n;i++)
                {
                    var hour=hydraulic[i];
                    physical[i]=En15316Part3PhysicalRuntime.EvaluatePump(
                        new En15316Part3PhysicalRuntime.PumpDevice(
                            network.PumpDeviceId,hour.TotalFlowM3h,hour.PumpHeadKpa,
                            hour.ElectricalPowerW,hour.DutyFraction*weather[i].DurationHours,network.Source),
                        new En15316Part3PhysicalRuntime.PumpHeatFractions(
                            partition.HeatToWaterFraction,partition.HeatToConditionedZoneFraction,
                            partition.HeatToExternalFraction,partition.Source));
                    Require(Math.Abs(physical[i].ElectricalEnergyKwh-hour.ElectricalKwh)<=1e-8,
                        "037","EN 15316-3 thermal partition must reuse existing pump electrical joules exactly");
                }
                pumpThermalAudit=Array.AsReadOnly(physical);
            }
            results.Add(new PlantResult(plant.SystemId,Array.AsReadOnly(hours),
                allocations.ToDictionary(x=>x.Key,x=>(IReadOnlyList<double>)Array.AsReadOnly(x.Value),StringComparer.Ordinal),
                plant.Link.Source)
            {
                HydraulicHours=hydraulic is null?null:Array.AsReadOnly(hydraulic),
                PumpDeviceId=plant.Link.SharedHydraulicNetwork?.PumpDeviceId,
                PumpThermalAudits=pumpThermalAudit,
                PipeThermalHours=pipeThermal is null?null:Array.AsReadOnly(pipeThermal)
            });
        }
        return results.AsReadOnly();
    }

    public static Coupled Execute(EawIso52016HourlyMaterialization materialization,
        EawBuildingSystems systems,EawIso52016HourlyExecutionResult? baseline=null,
        IReadOnlyList<EawAdaptiveControlDefinition>? controls=null,
        IReadOnlyList<EawAvfControlDefinition>? avf=null)
    {
        ArgumentNullException.ThrowIfNull(materialization);
        ArgumentNullException.ThrowIfNull(systems);
        var plants=Resolve(systems,materialization);
        baseline??=EawIso52016HourlyExecutor.ExecuteWithTrace(materialization,"ISO52016-4C2-IDEAL",controls,avf);
        // The ordinary ideal-load pass does not expose RequiredLoadWattsByZoneId;
        // its actual signed load is a SEED ONLY, never an invented source rating.
        var original=baseline.RequiredLoadWattsByZoneId ?? baseline.ThermalBalance.Zones.ToDictionary(
            z=>z.ZoneId,z=>(IReadOnlyList<double>)(z.Hourly?.SignedLoadWatts ??
                throw new InvalidOperationException("EN2-4C2-020: ideal ISO load unavailable")),StringComparer.Ordinal);
        var n=materialization.InputsByZoneId.Values.First().Boundary.Count;
        var times=materialization.InputsByZoneId.Values.First().Boundary.DurationSeconds;
        Require(times.Count==n&&materialization.PreparedWeatherSamples.Count==n,"021","weather/ISO time axes mismatch");
        var weather=Enumerable.Range(0,n).Select(i=>new HourlyGenerationProductionRuntime.WeatherStep(
            times[i]/3600d,materialization.PreparedWeatherSamples[i].DryBulbTemperatureC)).ToArray();
        var requested=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);
        foreach(var p in plants)
            foreach(var (id,b) in p.Emitters)
            {
                var ideal=original[id];
                var first=new double[n];
                for(int i=0;i<n;i++)
                {
                    var curve=HourlyHeatingCircuitRuntime.Evaluate(p.Circuit,weather[i].OutdoorTemperatureCelsius,
                        Math.Max(0,ideal[i])/1000,weather[i].DurationHours);
                    var room=materialization.InputsByZoneId[id].InitialStateTemperatureCelsius;
                    first[i]=Math.Min(Math.Max(0,ideal[i])/1000*weather[i].DurationHours,
                        Potential(b,curve.EmitterSupplyTemperatureCelsius,room,i)*weather[i].DurationHours);
                }
                requested[id]=first;
            }
        En15316C4IsoCoupledRuntime.Coupled? water=null;
        IReadOnlyList<PlantResult>? last=null;
        En15316Part3ThermalFeedbackRuntime.Result? appliedFeedback=null;
        var ambientByZone=materialization.InputsByZoneId.ToDictionary(x=>x.Key,
            x=>(IReadOnlyList<double>)Enumerable.Repeat(x.Value.InitialStateTemperatureCelsius,n).ToArray(),
            StringComparer.Ordinal);
        var returnByPlant=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);
        double maxDelta=double.PositiveInfinity,maxUnused=double.PositiveInfinity;
        double maxFeedbackTemperatureDelta=double.PositiveInfinity;
        int attempts=0;
        for(int step=0;step<16;step++)
        {
            attempts=step+1;
            var dispatch=Dispatch(plants,requested,weather,ambientByZone,returnByPlant);
            var thermalFeedback=En15316Part3ThermalFeedbackRuntime.Apply(materialization,plants,dispatch);
            var hydronic=new List<EawHourlyC4HydronicBoundary>();
            foreach(var p in plants)
            {
                var output=dispatch.Single(x=>x.SystemId==p.SystemId);
                foreach(var (id,b) in p.Emitters)
                {
                    var inlet=output.Hours.Select(x=>x.WaterSupplyC).ToArray();
                    var onPower=new double[n];
                    for(int i=0;i<n;i++)
                    {
                        var allowed=b.AllowedOnFraction[i];
                        onPower[i]=allowed>0?output.ZoneAllocatedKwh[id][i]/allowed/weather[i].DurationHours:0;
                    }
                    var flow=b.FlowAvailableFraction;
                    if(output.HydraulicHours is not null)
                    {
                        var rated=b.Equipment.NominalEmitterPowerKw/
                            (b.Equipment.WaterVolumetricHeatCapacityKwhPerM3K*b.Equipment.NominalWaterDeltaK);
                        flow=output.HydraulicHours.Select(h=>Math.Min(1d,h.BranchFlowM3h[id]/rated)).ToArray();
                    }
                    hydronic.Add(b with{Source="MODEL:4C2:"+p.Link.Source,
                        SourceInletTemperatureC=inlet,SourceAvailableOnPowerKw=onPower,
                        FlowAvailableFraction=flow,
                        FlowModulationPermitted=b.FlowModulationPermitted});
                }
            }
            water=En15316C4IsoCoupledRuntime.Execute(thermalFeedback.Materialization,hydronic,
                systems.HourlyEmitterAvailableCapacities,controls,avf);
            appliedFeedback=thermalFeedback.Feedback;
            var required=water.Run.RequiredLoadWattsByZoneId ??throw new InvalidOperationException("EN2-4C2-022: ISO delivered no source-constrained required load");
            maxDelta=0;maxUnused=0;
            var revised=new Dictionary<string,IReadOnlyList<double>>(StringComparer.Ordinal);
            foreach(var p in plants)
            {
                var output=dispatch.Single(x=>x.SystemId==p.SystemId);
                foreach(var (id,b) in p.Emitters)
                {
                    var room=water.Run.ThermalBalance.Zones.Single(x=>x.ZoneId==id).Hourly!.AirTemperatureCelsius;
                    var next=new double[n];
                    for(int i=0;i<n;i++)
                    {
                        double? networkFlow=null;
                        if(output.HydraulicHours is not null)
                        {
                            var e=b.Equipment;
                            var nominal=e.NominalEmitterPowerKw/(e.WaterVolumetricHeatCapacityKwhPerM3K*e.NominalWaterDeltaK);
                            networkFlow=output.HydraulicHours[i].BranchFlowM3h[id]/nominal;
                        }
                        double potential=Potential(b,output.Hours[i].WaterSupplyC,room[i],i,networkFlow)*weather[i].DurationHours;
                        next[i]=Math.Min(Math.Max(0,required[id][i])*weather[i].DurationHours/1000,potential);
                        maxDelta=Math.Max(maxDelta,Math.Abs(next[i]-requested[id][i])*1000/weather[i].DurationHours);
                    }
                    revised[id]=next;
                }
                for(int i=0;i<n;i++)
                {
                    var actual=p.Emitters.Keys.Sum(id=>Math.Max(0,water.Run.ThermalBalance.Zones.Single(x=>x.ZoneId==id).Hourly!.SignedLoadWatts[i])
                        /1000*weather[i].DurationHours);
                    maxUnused=Math.Max(maxUnused,Math.Abs(output.Hours[i].TerminalBudgetKwh-actual));
                }
            }
            // Temperature and return-water fixed point: pipe gains must use the
            // previous complete ISO state and C.4 enthalpy, not the ideal baseline.
            double feedbackTemperatureDelta=0d;
            foreach(var p in plants.Where(x=>x.Link.EnableThermalFeedback))
            {
                var row=dispatch.Single(x=>x.SystemId==p.SystemId);
                var returns=new double[n];
                for(int i=0;i<n;i++)
                {
                    var bulk=row.HydraulicHours![i].TotalFlowM3h*
                        row.HydraulicHours[i].DutyFraction*weather[i].DurationHours;
                    var extracted=p.Emitters.Keys.Sum(id=>water.WaterZones.Single(z=>z.ZoneId==id)
                        .Hours[i].WaterExtractedKwh);
                    var heatCap=p.Emitters.Values.First().Equipment.WaterVolumetricHeatCapacityKwhPerM3K;
                    returns[i]=bulk>1e-12?row.Hours[i].WaterSupplyC-extracted/(bulk*heatCap)
                        :row.Hours[i].WaterSupplyC;
                    Require(returns[i]<=row.Hours[i].WaterSupplyC+1e-7&&double.IsFinite(returns[i]),
                        "052","candidate return-water enthalpy invalid");
                    if(returnByPlant.TryGetValue(p.SystemId,out var prev))
                        feedbackTemperatureDelta=Math.Max(feedbackTemperatureDelta,Math.Abs(returns[i]-prev[i]));
                }
                returnByPlant[p.SystemId]=returns;
            }
            foreach(var zone in water.Run.ThermalBalance.Zones)
            {
                var now=zone.Hourly!.AirTemperatureCelsius;
                if(ambientByZone.TryGetValue(zone.ZoneId,out var prev))
                    for(int i=0;i<n;i++) feedbackTemperatureDelta=Math.Max(feedbackTemperatureDelta,
                        Math.Abs(now[i]-prev[i]));
                ambientByZone[zone.ZoneId]=now;
            }
            last=dispatch;
            maxFeedbackTemperatureDelta=feedbackTemperatureDelta;
            if(IsNumericallyConverged(maxDelta,maxUnused,maxFeedbackTemperatureDelta,
                appliedFeedback is not null))break;
            requested=revised;
        }
        Require(last is not null&&water is not null&&IsNumericallyConverged(
                maxDelta,maxUnused,maxFeedbackTemperatureDelta,appliedFeedback is not null),
            "023",$"no converged generator/storage/distribution/C4/ISO room closure after {attempts} passes; " +
                   $"source residual={maxUnused:R} kWh; room demand change={maxDelta:R} W; " +
                   $"room/return temperature change={maxFeedbackTemperatureDelta:R} K");
        var committed=last ?? throw new InvalidOperationException("EN2-4C2-026: no committed source dispatch");
        var committedWater=water ?? throw new InvalidOperationException("EN2-4C2-027: no committed water state");
        // The FINAL source dispatch is the only committed research ledger. All
        // candidate dispatch runs above are discarded. Nothing posts to H505x.
        var sealedRows=new List<PlantResult>();
        foreach(var p in plants)
        {
            var row=committed.Single(x=>x.SystemId==p.SystemId);
            var finalHours=new Hour[n];
            for(int i=0;i<n;i++)
            {
                double delivered=p.Emitters.Keys.Sum(id=>Math.Max(0,committedWater.Run.ThermalBalance.Zones
                    .Single(x=>x.ZoneId==id).Hourly!.SignedLoadWatts[i])/1000*weather[i].DurationHours);
                var old=row.Hours[i];
                var unused=old.TerminalBudgetKwh-delivered;
                Require(unused>=-0.002&&unused<=0.002,"024","terminal room/plant enthalpy mismatch");
                double residual=old.GeneratedKwh+old.PumpHeatToWaterKwh-
                    old.StorageAmbientExchangeKwh-old.StorageDeltaKwh-
                    old.DistributionLossKwh-delivered-unused;
                Require(Close(residual,0,1e-6),"025","final source energy audit failed");
                finalHours[i]=old with{DeliveredToRoomsKwh=delivered,UnusedTerminalKwh=unused,
                    FirstLawResidualKwh=residual};
            }
            double[]? returnTemp=null,bypassVolumes=null;
            if(row.HydraulicHours is not null)
            {
                returnTemp=new double[n];bypassVolumes=new double[n];
                for(int i=0;i<n;i++)
                {
                    var pump=row.HydraulicHours[i];
                    var bulkVolume=pump.TotalFlowM3h*pump.DutyFraction*weather[i].DurationHours;
                    var extracted=0d;
                    var emitterVolume=0d;
                    foreach(var id in p.Emitters.Keys)
                    {
                        var terminal=committedWater.WaterZones.Single(z=>z.ZoneId==id).Hours[i];
                        // Source branch is DIRECT; three-way diverter routes undrawn
                        // supply through bypass, not through the emitter heat exchanger.
                        var used=terminal.UpstreamFlowM3PerHour*terminal.ActualOnHours;
                        var available=pump.BranchFlowM3h[id]*pump.DutyFraction*weather[i].DurationHours;
                        Require(used<=available+1e-7,"033",
                            $"C.4 emitter water withdrawal exceeds fixed-speed pump branch delivered volume: plant={p.SystemId} zone={id} hour={i} used={used:R} available={available:R} onHours={terminal.ActualOnHours:R} pumpDuty={pump.DutyFraction:R}");
                        emitterVolume+=used;
                        extracted+=terminal.WaterExtractedKwh;
                    }
                    Require(emitterVolume<=bulkVolume+1e-7,"034","common return mass conservation failure");
                    bypassVolumes[i]=Math.Max(0,bulkVolume-emitterVolume);
                    var heatCapacity=p.Emitters.Values.First().Equipment.WaterVolumetricHeatCapacityKwhPerM3K;
                    Require(p.Emitters.Values.All(b=>Math.Abs(b.Equipment.WaterVolumetricHeatCapacityKwhPerM3K-heatCapacity)<1e-9),
                        "035","mixed-water return needs identical sourced water volumetric heat capacities");
                    returnTemp[i]=bulkVolume>0?row.Hours[i].WaterSupplyC-extracted/(bulkVolume*heatCapacity):row.Hours[i].WaterSupplyC;
                    Require(double.IsFinite(returnTemp[i])&&returnTemp[i]<=row.Hours[i].WaterSupplyC+1e-7&&
                        (bulkVolume>0||extracted<=1e-9),"036","nonphysical mixed return or heat without water flow");
                }
            }
            sealedRows.Add(row with{Hours=Array.AsReadOnly(finalHours),
                HydraulicMixedReturnC=returnTemp is null?null:Array.AsReadOnly(returnTemp),
                HydraulicBypassVolumeM3=bypassVolumes is null?null:Array.AsReadOnly(bypassVolumes)});
        }
        var boundary=sealedRows.Any(x=>x.HydraulicHours is not null)
            ?Boundary+"; "+En15316SharedHydraulicsRuntime.Boundary:Boundary;
        var sealedPlants=sealedRows.AsReadOnly();
        var verifiedFeedback=En15316Part3ThermalFeedbackRuntime.Audit(
            materialization,plants,sealedPlants,appliedFeedback);
        return new Coupled(committedWater.Run,committedWater,sealedPlants,attempts,maxUnused,maxDelta,
            verifiedFeedback is null?boundary:boundary+"; "+verifiedFeedback.Boundary)
        {ThermalFeedback=verifiedFeedback};
    }
}
