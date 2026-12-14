using System;
using System.Collections.Generic;
using System.Linq;
using IVANCALC.Eaw.Grasshopper.Goo;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Stage 3B: one frozen C.4 emitter model and one source dispatch per hour.
/// This is a POST-ISO52016, temperature-prescribed quasi-steady energy coupling;
/// it does not solve zone-temperature feedback or radiator/pump transient dynamics.
/// Unverified hydraulic topology, distribution ownership or source capacity is BLOCKED,
/// not replaced by rated-power inference or silently treated as delivered heat.</summary>
public static class En15316C4HourlyCouplingRuntime
{
    public const string Boundary = "EN15316-1_STAGE3B_POST_SOLVE; emitter ON/OFF + source availability + explicitly nonrecoverable distribution; " +
        "temperature at generator sink is a resolved hourly SETPOINT, not measured outlet temperature; " +
        "no zone feedback, pump electricity, transient emitter inertia, internal recoverable pipes, or normative H5056 monthly substitution";

    public sealed record ZoneDemand(string ZoneId,double RequiredRoomHeatKwh);
    public sealed record ZoneEmission(string ZoneId,En15316AnnexC4EmitterRuntime.Result Emission);
    public sealed record Plan(
        IReadOnlyList<ZoneEmission> ZoneEmissions,
        double SourceFlowTemperatureC,
        double RequestedRoomHeatKwh,
        double PotentialDeliveredRoomHeatKwh,
        double PotentialUnmetRoomHeatKwh,
        double NonRecoverableDistributionLossKwh,
        double DistributionLossOnPowerKw,
        double MaximumSimultaneousSourceOnPowerKw,
        double GeneratorThermalRequestKwh,
        string Boundary);

    public sealed record Hour(
        IReadOnlyList<ZoneEmission> ZoneEmissions,
        double RequestedRoomHeatKwh,
        double PotentialDeliveredRoomHeatKwh,
        double? VerifiedDeliveredRoomHeatKwh,
        double? VerifiedUnmetRoomHeatKwh,
        double NonRecoverableDistributionLossKwh,
        double GeneratorThermalRequestKwh,
        double ActualGeneratorThermalOutputKwh,
        double MaximumSimultaneousSourceOnPowerKw,
        double? FirstLawResidualKwh,
        string Status,
        string Boundary)
    {
        public double? StorageOutletTemperatureFloorC { get; init; }
        public double? StorageTemperatureBeforeDischargeC { get; init; }
        public double? StorageTemperatureAfterDischargeC { get; init; }
        public double? StorageAmbientExchangeKwh { get; init; }
        public double? StorageCircuitThermalRequestKwh { get; init; }
        public double? StorageEnergyChangeKwh { get; init; }
        public double? StoragePhysicalBalanceResidualKwh { get; init; }
        public IReadOnlyList<double>? StorageHotMixingFractions { get; init; }
        public string ThermalSource { get; init; } = "DIRECT_GENERATOR";
        public bool Verified => Status is "C4_VERIFIED" or "C4_VERIFIED_WITH_EMITTER_UNMET" or
            "C4_OFF_NO_DEMAND" or "C4_STORAGE_VERIFIED" or "C4_STORAGE_VERIFIED_WITH_EMITTER_UNMET" or "C4_STORAGE_OFF_NO_DEMAND";
    }

    private static void AssertNear(double a,double b,string code)
    {
        if(!double.IsFinite(a)||!double.IsFinite(b)||Math.Abs(a-b)>1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b))))
            throw new InvalidOperationException(code+": first-law or dispatch balance mismatch.");
    }

    /// <summary>Creates a source-facing request, NEVER dispatches the generator. Shared
    /// nonrecoverable pipe UA may be used only with one emitter and DIRECT hydraulics;
    /// allocating shared pipe loss over asynchronous multi-zone ON times requires an
    /// explicit circuit graph not present in the frozen Stage 3A contract.</summary>
    public static Plan Prepare(EawFrozenEn15316C4Emission equipment,
        EawResolvedHourlyHeatingCircuit circuit,IReadOnlyList<ZoneDemand> loads,
        double outdoorCelsius,double stepHours)
    {
        ArgumentNullException.ThrowIfNull(equipment);
        ArgumentNullException.ThrowIfNull(circuit);
        ArgumentNullException.ThrowIfNull(loads);
        equipment.Validate(circuit.IndoorDesignTemperatureCelsius);
        circuit.Validate();
        if(!double.IsFinite(outdoorCelsius)||!double.IsFinite(stepHours)||stepHours<=0 ||
           loads.Count==0 ||loads.Any(x=>string.IsNullOrWhiteSpace(x.ZoneId)||
                !double.IsFinite(x.RequiredRoomHeatKwh)||x.RequiredRoomHeatKwh<0)||
           loads.Select(x=>x.ZoneId).Distinct(StringComparer.Ordinal).Count()!=loads.Count)
            throw new InvalidOperationException("EN15316-1-3B-001: unique zones and finite nonnegative aligned demand are required.");
        if(equipment.Network is { Branches.Count: 0, DistributionPlacement: EawFrozenC4HydraulicNetwork.ReturnOnly } singleNetwork && loads.Count==1)
        {
            var singleUa=circuit.NonRecoverableDistributionUaWattsPerKelvin ??
                throw new InvalidOperationException("EN15316-1-3B-003: distribution UA missing.");
            var one=equipment with { Network=singleNetwork with {
                Branches=Array.AsReadOnly(new[]{new EawC4DeclaredBranch(loads[0].ZoneId,equipment.NominalEmitterPowerKw,singleUa)})
            } };
            var circuitWithoutSharedLoss=circuit with {NonRecoverableDistributionUaWattsPerKelvin=0};
            return Prepare(one,circuitWithoutSharedLoss,loads,outdoorCelsius,stepHours);
        }
        if(equipment.Network is { Branches.Count: > 0 } network)
        {
            network.Validate();
            if(circuit.NonRecoverableDistributionUaWattsPerKelvin is not 0)
                throw new InvalidOperationException("EN15316-1-3B1-010: shared trunk UA must be explicitly zero for independently rated branches; no shared-loss allocation.");
            if(network.DistributionPlacement!=EawFrozenC4HydraulicNetwork.ReturnOnly &&
               network.Branches.Any(x=>x.NonRecoverableUaWattsPerKelvin>0))
                throw new InvalidOperationException("EN15316-1-3B1-016: nonzero branch UA requires explicit return-only downstream-of-emitter placement.");
            if(equipment.MixingValvePresent && network.Branches.Any(x=>x.NonRecoverableUaWattsPerKelvin>0))
                throw new InvalidOperationException("EN15316-1-3B1-011: emitter mixer after nonzero branch UA requires declared supply/return placement and cannot be assumed.");
            if(network.Branches.Count!=loads.Count ||
               loads.Any(x=>!network.Branches.Any(b=>b.ZoneId==x.ZoneId)))
                throw new InvalidOperationException("EN15316-1-3B1-012: branch IDs must match all assigned thermal zones exactly.");
            var sum=network.Branches.Sum(x=>x.RatedEmitterPowerKw);
            if(equipment.RatedPowerScope=="SYSTEM_GROUP_TOTAL" &&
                Math.Abs(sum-equipment.NominalEmitterPowerKw)>1e-8*Math.Max(1,sum))
                throw new InvalidOperationException("EN15316-1-3B1-013: branch rated-power sum must equal declared SYSTEM_GROUP_TOTAL rating.");
            if(equipment.RatedPowerScope=="POWER_PER_ZONE_IDENTICAL" &&
               network.Branches.Any(b=>Math.Abs(b.RatedEmitterPowerKw-equipment.NominalEmitterPowerKw)>1e-8*Math.Max(1,equipment.NominalEmitterPowerKw)))
                throw new InvalidOperationException("EN15316-1-3B1-014: branch rating contradicts POWER_PER_ZONE_IDENTICAL equipment.");
            var branchPlans=new List<Plan>();
            foreach(var load in loads)
            {
                var b=network.Branches.Single(x=>x.ZoneId==load.ZoneId);
                var localized=equipment with { NominalEmitterPowerKw=b.RatedEmitterPowerKw,
                    RatedPowerScope="POWER_PER_ZONE_IDENTICAL",Network=null };
                var branchCircuit=circuit with { NonRecoverableDistributionUaWattsPerKelvin=b.NonRecoverableUaWattsPerKelvin };
                var branchPlan=Prepare(localized,branchCircuit with {
                    NonRecoverableDistributionUaWattsPerKelvin=0
                },new[]{load},outdoorCelsius,stepHours);
                // With ALL declared pipe UA on the return after the emitter, the
                // emitter inlet supply is not cooled by the distribution segment.
                var emitter=branchPlan.ZoneEmissions[0].Emission;
                var lossOn=b.NonRecoverableUaWattsPerKelvin*Math.Max(0,
                    emitter.EmitterReturnTemperatureC-branchCircuit.DistributionLossEnvironmentTemperatureCelsius!.Value)/1000;
                branchPlan=branchPlan with {
                    NonRecoverableDistributionLossKwh=lossOn*emitter.ActualOnHours,
                    DistributionLossOnPowerKw=lossOn,
                    MaximumSimultaneousSourceOnPowerKw=branchPlan.MaximumSimultaneousSourceOnPowerKw+lossOn,
                    GeneratorThermalRequestKwh=branchPlan.GeneratorThermalRequestKwh+lossOn*emitter.ActualOnHours,
                    Boundary=Boundary+"; VERIFIED_RETURN_ONLY_PIPE_PLACEMENT"
                };
                branchPlans.Add(branchPlan);
            }
            var sameFlow=branchPlans[0].SourceFlowTemperatureC;
            if(branchPlans.Any(p=>Math.Abs(p.SourceFlowTemperatureC-sameFlow)>1e-8))
                throw new InvalidOperationException("EN15316-1-3B1-015: branch source temperatures disagree.");
            return new Plan(Array.AsReadOnly(branchPlans.SelectMany(p=>p.ZoneEmissions).ToArray()),sameFlow,
                branchPlans.Sum(p=>p.RequestedRoomHeatKwh),branchPlans.Sum(p=>p.PotentialDeliveredRoomHeatKwh),
                branchPlans.Sum(p=>p.PotentialUnmetRoomHeatKwh),branchPlans.Sum(p=>p.NonRecoverableDistributionLossKwh),
                branchPlans.Sum(p=>p.DistributionLossOnPowerKw),branchPlans.Sum(p=>p.MaximumSimultaneousSourceOnPowerKw),
                branchPlans.Sum(p=>p.GeneratorThermalRequestKwh),Boundary+"; INDEPENDENT_DECLARED_BRANCHES; no shared trunk UA");
        }
        if(equipment.RatedPowerScope=="SYSTEM_GROUP_TOTAL" && loads.Count!=1)
            throw new InvalidOperationException("EN15316-1-3B-002: total group rating has no declared emitter-by-zone allocation.");
        if(circuit.NonRecoverableDistributionUaWattsPerKelvin is not { } ua)
            throw new InvalidOperationException("EN15316-1-3B-003: unverified external distribution UA cannot be assumed zero.");
        if(ua>0 && (loads.Count>1 || equipment.MixingValvePresent))
            throw new InvalidOperationException("EN15316-1-3B-004: nonzero shared distribution UA needs an explicit multi-zone hydraulic graph / mixer placement.");
        var loadKw=loads.Sum(x=>x.RequiredRoomHeatKwh)/stepHours;
        // The H5056-design curve is used ONLY to specify the source requested supply.
        // Its 1.1/1.3 emitter exponent is NOT used as a C.4 physical emitter law.
        var curve=HourlyHeatingCircuitRuntime.Evaluate(circuit,outdoorCelsius,loadKw,stepHours);
        var sourceFlow=curve.GeneratorRequiredSupplyTemperatureCelsius;
        if(sourceFlow>equipment.MaximumEmitterFlowTemperatureC+1e-8 && !equipment.MixingValvePresent &&
           loads.Any(x=>x.RequiredRoomHeatKwh>0))
            throw new InvalidOperationException("EN15316-1-3B-005: direct source setpoint exceeds declared emitter maximum.");
        var zoneOutputs=new List<ZoneEmission>(loads.Count);
        foreach(var zone in loads)
        {
            var result=En15316Part1Runtime.ResolveIntermittentEmitter(
                new En15316AnnexC4EmitterRuntime.Inputs(
                    zone.RequiredRoomHeatKwh,stepHours,stepHours,circuit.IndoorDesignTemperatureCelsius,
                    sourceFlow,equipment.NominalEmitterPowerKw,equipment.NominalMeanWaterToAirDeltaK,
                    equipment.NominalWaterDeltaK,equipment.EmitterExponent,
                    equipment.WaterVolumetricHeatCapacityKwhPerM3K,equipment.MaximumEmitterFlowTemperatureC,
                    equipment.DesiredOnDutyFraction,equipment.MixingValvePresent));
            AssertNear(result.WaterExtractedKwh,result.DeliveredRoomHeatKwh,"EN15316-1-3B-006");
            AssertNear(result.DeliveredRoomHeatKwh+result.UnmetRoomHeatKwh,zone.RequiredRoomHeatKwh,"EN15316-1-3B-007");
            zoneOutputs.Add(new ZoneEmission(zone.ZoneId,result));
        }
        var delivered=zoneOutputs.Sum(x=>x.Emission.DeliveredRoomHeatKwh);
        var unmet=zoneOutputs.Sum(x=>x.Emission.UnmetRoomHeatKwh);
        var total=loads.Sum(x=>x.RequiredRoomHeatKwh);
        AssertNear(delivered+unmet,total,"EN15316-1-3B-008");
        double loss=0,lossOnKw=0;
        if(ua>0 && zoneOutputs[0].Emission.ActualOnHours>0)
        {
            var e=zoneOutputs[0].Emission;
            var ambient=circuit.DistributionLossEnvironmentTemperatureCelsius!.Value;
            lossOnKw=ua*Math.Max(0,(sourceFlow+e.EmitterReturnTemperatureC)/2-ambient)/1000;
            loss=lossOnKw*e.ActualOnHours;
        }
        // When simultaneous ON schedules are unavailable, their summed ON capacity is
        // a conservative, explicit simultaneous nameplate power requirement. It is
        // NEVER interpreted as energy actually generated for a full hour.
        var instant=zoneOutputs.Sum(x=>x.Emission.ActualOnHours>0?x.Emission.EmissionOnPowerKw:0)+lossOnKw;
        return new Plan(Array.AsReadOnly(zoneOutputs.ToArray()),sourceFlow,total,delivered,unmet,
            loss,lossOnKw,instant,delivered+loss,Boundary);
    }

    /// <summary>First-law closure AFTER the one committed generator step. A full-hour
    /// uncommitted probe must establish instantaneous source power at the same sink
    /// temperature BEFORE dispatching any heat. On probe failure, no delivered room
    /// heat is asserted. Numerical source shortfall also remains unresolved rather
    /// than disguising the unknown outlet temperature as a measured value.</summary>
    public static Hour Finish(Plan plan,double actualGeneratorHeatKwh,bool instantaneousPowerConfirmed)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if(!double.IsFinite(actualGeneratorHeatKwh)||actualGeneratorHeatKwh<0)
            throw new InvalidOperationException("EN15316-1-3B-009: invalid generator heat.");
        bool sourceCovered=instantaneousPowerConfirmed &&
            Math.Abs(plan.GeneratorThermalRequestKwh-actualGeneratorHeatKwh)<=
                1e-8*Math.Max(1,plan.GeneratorThermalRequestKwh);
        if(!sourceCovered)
        {
            // Source delivered a thermal quantity, but its inlet/outlet conditions
            // cannot be inferred if the C4 ON power or planned energy was unavailable.
            return new Hour(plan.ZoneEmissions,plan.RequestedRoomHeatKwh,
                plan.PotentialDeliveredRoomHeatKwh,null,null,plan.NonRecoverableDistributionLossKwh,
                plan.GeneratorThermalRequestKwh,actualGeneratorHeatKwh,
                plan.MaximumSimultaneousSourceOnPowerKw,null,
                !instantaneousPowerConfirmed?"C4_UNRESOLVED_INSTANTANEOUS_SOURCE":"C4_UNRESOLVED_GENERATOR_SHORTFALL",plan.Boundary);
        }
        var residual=actualGeneratorHeatKwh-plan.PotentialDeliveredRoomHeatKwh-plan.NonRecoverableDistributionLossKwh;
        AssertNear(residual,0,"EN15316-1-3B-010");
        var status=plan.RequestedRoomHeatKwh==0?"C4_OFF_NO_DEMAND":
            plan.PotentialUnmetRoomHeatKwh>1e-8*Math.Max(1,plan.RequestedRoomHeatKwh)?
            "C4_VERIFIED_WITH_EMITTER_UNMET":"C4_VERIFIED";
        return new Hour(plan.ZoneEmissions,plan.RequestedRoomHeatKwh,
            plan.PotentialDeliveredRoomHeatKwh,plan.PotentialDeliveredRoomHeatKwh,
            plan.PotentialUnmetRoomHeatKwh,plan.NonRecoverableDistributionLossKwh,
            plan.GeneratorThermalRequestKwh,actualGeneratorHeatKwh,
            plan.MaximumSimultaneousSourceOnPowerKw,residual,status,plan.Boundary);
    }
}
