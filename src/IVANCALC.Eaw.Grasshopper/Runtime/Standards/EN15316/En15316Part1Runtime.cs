using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// EN 15316-1:2017 system-boundary audit and selected equations, initial Stage G integration.
/// Numerical reference: user's v1.0_final_audit_validated_candidate Python package.
/// This is a research POST-SOLVE ledger; it never modifies H5056/H5050 monthly calculations,
/// invokes a generator, invents auxiliary energy or turns a recoverable loss into a zone gain.
/// Annex C.4 uses a single separately bounded physical ON/OFF emitter solution (Stage 2),
/// not the contradictory printed C.47-C.50 expressions.
/// </summary>
public static class En15316Part1Runtime
{
    public const string Source = "BS EN 15316-1:2017 (candidate Python v1.0); Clause 5.1.8 Eq(1), Clause 6.8.3 Eq(28), Clause 6.9.1 Eq(29)";
    public const string Boundary = "RESEARCH_EN15316_1_SELECTED_KERNELS_AND_ACCOUNTING; " +
        "hourly post-solve only; no zone feedback; no external module losses inferred; " +
        "C.4 physically dispatched on explicitly frozen hourly circuits where verified; " +
        "Stage 3C independently audits committed energy; not EN15316-1 certified";
    /// <summary>Annex C.4 physical-only intermittent-flow solver.
    /// Requires authored emitter/circuit design and source temperature; no implicit dispatch.
    /// This result may be used by future emission and distribution integrations but is NOT
    /// retroactively inserted into the existing post-solve room-delivery ledger.</summary>
    public static En15316AnnexC4EmitterRuntime.Result ResolveIntermittentEmitter(
        En15316AnnexC4EmitterRuntime.Inputs input)
        => global::IVANCALC.Eaw.Grasshopper.Runtime.Emission.En15316AnnexC4EmitterModel.Execute(input);

    private static void Finite(double value, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentException($"EN15316-1-INPUT: non-finite {name}.");
    }
    private static void Nonnegative(double value, string name)
    {
        Finite(value, name);
        if (value < 0) throw new ArgumentException($"EN15316-1-INPUT: negative {name}.");
    }
    private static void Fraction(double value, string name)
    {
        Finite(value, name);
        if (value < 0 || value > 1) throw new ArgumentException($"EN15316-1-INPUT: {name} must be in [0,1].");
    }

    /// <summary>Literal selected-scope Eq(1), kWh: Q_in = Q_out + Q_ls - W_aux*f_aux,rh - Q_ls*f_ls,rh.
    /// This is a REQUIRED THERMAL input balance, not a fuel-input equation. The auxiliary electricity
    /// is separately purchased energy, and no recovered heat is duplicated in another subsystem.
    /// Storage-state changes must be accounted by the physical ledger separately.</summary>
    public static double Equation1RequiredThermalInputKwh(double outputKwh, double thermalLossKwh,
        double auxiliaryEnergyKwh, double auxiliaryDirectRecoveryFraction, double thermalLossDirectRecoveryFraction)
    {
        Nonnegative(outputKwh, nameof(outputKwh));
        Nonnegative(thermalLossKwh, nameof(thermalLossKwh));
        Nonnegative(auxiliaryEnergyKwh, nameof(auxiliaryEnergyKwh));
        Fraction(auxiliaryDirectRecoveryFraction, nameof(auxiliaryDirectRecoveryFraction));
        Fraction(thermalLossDirectRecoveryFraction, nameof(thermalLossDirectRecoveryFraction));
        return outputKwh + thermalLossKwh - auxiliaryEnergyKwh * auxiliaryDirectRecoveryFraction
            - thermalLossKwh * thermalLossDirectRecoveryFraction;
    }

    /// <summary>Eq(28) selected service/carrier allocation across active generators.
    /// Input matrices are generator-major; do not silently resolve zero-output generators:
    /// source equation is undefined there and the caller must establish the carrier ownership.</summary>
    public static double Equation28ParallelCarrierAllocationKwh(IReadOnlyList<double> chosenServiceOutputsKwh,
        IReadOnlyList<IReadOnlyList<double>> allServiceOutputsByGeneratorKwh,
        IReadOnlyList<IReadOnlyList<double>> carrierInputsByGeneratorServiceKwh)
    {
        ArgumentNullException.ThrowIfNull(chosenServiceOutputsKwh);
        ArgumentNullException.ThrowIfNull(allServiceOutputsByGeneratorKwh);
        ArgumentNullException.ThrowIfNull(carrierInputsByGeneratorServiceKwh);
        if(chosenServiceOutputsKwh.Count==0 || chosenServiceOutputsKwh.Count!=allServiceOutputsByGeneratorKwh.Count ||
           chosenServiceOutputsKwh.Count!=carrierInputsByGeneratorServiceKwh.Count)
            throw new ArgumentException("EN15316-1-EQ28: nonempty and aligned generator-indexed matrices required.");
        var total=0d;
        for(var k=0;k<chosenServiceOutputsKwh.Count;k++)
        {
            var outs=allServiceOutputsByGeneratorKwh[k]??throw new ArgumentException("EN15316-1-EQ28: missing output matrix row.");
            var inputs=carrierInputsByGeneratorServiceKwh[k]??throw new ArgumentException("EN15316-1-EQ28: missing input matrix row.");
            if(outs.Count==0 || outs.Count!=inputs.Count)throw new ArgumentException("EN15316-1-EQ28: service rows must align.");
            Nonnegative(chosenServiceOutputsKwh[k],"selected generator output");
            foreach(var value in outs)Nonnegative(value,"generator service output");
            foreach(var value in inputs)Nonnegative(value,"generator carrier input");
            var denominator=outs.Sum();
            if(denominator<=0)throw new InvalidOperationException("EN15316-1-EQ28: generator has zero total service output; allocation undefined.");
            if(chosenServiceOutputsKwh[k]>denominator+1e-9*Math.Max(1,denominator))
                throw new ArgumentException("EN15316-1-EQ28: selected output exceeds total generator output.");
            total+=inputs.Sum()*chosenServiceOutputsKwh[k]/denominator;
        }
        return total;
    }

    /// <summary>Eq(29): subsystem auxiliary energy must be counted once; no unreported pump electricity
    /// is fabricated for an otherwise unresolved physical system.</summary>
    public static double Equation29TotalAuxiliaryKwh(IReadOnlyList<double> emissionKwh,
        IReadOnlyList<double> distributionKwh,IReadOnlyList<double> storageKwh,IReadOnlyList<double> generationKwh)
    {
        ArgumentNullException.ThrowIfNull(emissionKwh);
        ArgumentNullException.ThrowIfNull(distributionKwh);
        ArgumentNullException.ThrowIfNull(storageKwh);
        ArgumentNullException.ThrowIfNull(generationKwh);
        double total=0;
        foreach(var v in emissionKwh.Concat(distributionKwh).Concat(storageKwh).Concat(generationKwh))
        {
            Nonnegative(v,"subsystem auxiliary energy"); total+=v;
        }
        return total;
    }

    /// <summary>Disjoint ownership: direct recovery is NOT a second recoverable room gain,
    /// and non-recoverable heat is NOT used to reduce zone demand.</summary>
    public sealed record ExplicitLossOwnership(double TotalThermalLossKwh, double DirectlyRecoveredKwh,
        double RecoverableToRoomKwh, double NonrecoverableKwh)
    {
        public void Validate()
        {
            Nonnegative(TotalThermalLossKwh,nameof(TotalThermalLossKwh));
            Nonnegative(DirectlyRecoveredKwh,nameof(DirectlyRecoveredKwh));
            Nonnegative(RecoverableToRoomKwh,nameof(RecoverableToRoomKwh));
            Nonnegative(NonrecoverableKwh,nameof(NonrecoverableKwh));
            if(Math.Abs(TotalThermalLossKwh-DirectlyRecoveredKwh-RecoverableToRoomKwh-NonrecoverableKwh)
                >1e-8*Math.Max(1,TotalThermalLossKwh))
                throw new InvalidOperationException("EN15316-1-LOSS-001: loss ownership must sum exactly once.");
        }
    }

    public sealed record Hour(string PlantId,int HourIndex,string Mode,
        double GeneratorThermalOutputKwh,double GeneratorHeatRequestKwh,double UnmetGeneratorRequestKwh,
        double CarrierInputKwh,double? IdealZoneHeatingNeedKwh,double? DistributionLossKwh,
        double? StorageCircuitDeliveryKwh,double? DhwPhysicalWithdrawalKwh,double? DhwUsefulDeliveryKwh,
        double? StorageDeltaKwh,double? StorageAmbientExchangeKwh,
        double BoundaryResidualKwh,string DeliveryQualityStatus)
    {
        public bool StorageConfigured => StorageDeltaKwh.HasValue;
        public bool HasVerifiedDistributionBoundary => DistributionLossKwh.HasValue;
    }
    public sealed record Projection(IReadOnlyList<Hour> Hours,string Boundary)
    {
        public double TotalCarrierInputKwh=>Hours.Sum(h=>h.CarrierInputKwh);
        public double TotalGeneratorThermalOutputKwh=>Hours.Sum(h=>h.GeneratorThermalOutputKwh);
        public double TotalStorageDeltaKwh=>Hours.Sum(h=>h.StorageDeltaKwh??0);
        public double TotalPhysicalDhwWithdrawalKwh=>Hours.Sum(h=>h.DhwPhysicalWithdrawalKwh??0);
        public double TotalDhwUsefulAtTemperatureKwh=>Hours.Sum(h=>h.DhwUsefulDeliveryKwh??0);
        public int MissingDistributionHours=>Hours.Count(h=>!h.HasVerifiedDistributionBoundary);
        public int UnresolvedDeliveryHours=>Hours.Count(h=>h.DeliveryQualityStatus!="ObservedRequestCovered" &&
            h.DeliveryQualityStatus is not ("C4_VERIFIED" or "C4_VERIFIED_WITH_EMITTER_UNMET" or "C4_OFF_NO_DEMAND" or
                "C4_STORAGE_VERIFIED" or "C4_STORAGE_VERIFIED_WITH_EMITTER_UNMET" or "C4_STORAGE_OFF_NO_DEMAND"));
        public double MaxAbsoluteResidualKwh=>Hours.Count==0?0:Hours.Max(h=>Math.Abs(h.BoundaryResidualKwh));
        public bool FullyCoupledToRooms=>false;
        public bool NormativelyCertified=>false;
    }

    /// <summary>Reads existing post-solve outputs without executing any generator a second time.
    /// Heating-side delivery to the ZONE remains unresolved when the generator/storage fails to cover
    /// its requested thermal power. For combined storage, potable *physical* withdrawal is not the
    /// same as useful heat above the specified DHW temperature.</summary>
    public static Projection FromExistingHourly(HourlyGenerationProductionRuntime.Projection executed)
    {
        ArgumentNullException.ThrowIfNull(executed);
        var rows=new List<Hour>();
        foreach(var p in executed.Plants)
        {
            var withCircuit=p.HeatingCircuitHours;
            var storage=p.StorageHours;
            if(withCircuit is not null && withCircuit.Count!=p.Hours.Count ||
               storage is not null && storage.Count!=p.Hours.Count ||
               p.C4EmissionHours is not null && p.C4EmissionHours.Count!=p.Hours.Count)
                throw new InvalidOperationException("EN15316-1-LEDGER-001: hourly source and system vector lengths differ.");
            for(var j=0;j<p.Hours.Count;j++)
            {
                var g=p.Hours[j];
                if(g.ByGenerator.Any(x=>Math.Abs(x.DhwHeatKilowattHours)>1e-9))
                    throw new InvalidOperationException("EN15316-1-LEDGER-005: unowned DHW generator energy in heating-only ledger.");
                var qGen=g.ByGenerator.Sum(x=>x.HeatingHeatKilowattHours);
                var carrier=g.ByGenerator.Sum(x=>x.CarrierInputKilowattHours);
                var circuit=withCircuit is null?null:withCircuit[j];
                var zone=circuit?.IdealZoneHeatingDemandKilowattHours;
                // A failed C4 source verification cannot turn UNKNOWN pipe heat into zero.
                double? loss=p.C4EmissionHours is { } emissions && !emissions[j].Verified
                    ? null : circuit?.NonRecoverableDistributionLossKilowattHours;
                var tank=storage is null?null:storage[j].Tank;
                var residual=tank is null
                    ? g.HeatingDemandKilowattHours-qGen-g.UnmetHeatingKilowattHours
                    : qGen-tank.DeliveredUsefulKilowattHours-tank.AmbientExchangeKilowattHours-
                      tank.DeltaStoredEnergyKilowattHours;
                AssertPhysical(residual,qGen+g.HeatingDemandKilowattHours,"EN15316-1-LEDGER-002");
                if(circuit is not null)
                {
                    var request=circuit.GeneratorHeatingRequestKilowattHours;
                    var supplied=tank is null?g.HeatingDemandKilowattHours:storage![j].HeatingCircuitRequestKilowattHours;
                    AssertPhysical(request-supplied,request,"EN15316-1-LEDGER-003");
                }
                var demandCovered=tank is null?g.UnmetHeatingKilowattHours<=1e-8:
                    tank.UnmetUsefulKilowattHours<=1e-8;
                var c4=p.C4EmissionHours is null?null:p.C4EmissionHours[j];
                var quality=c4 is not null ? c4.Status : !demandCovered?"UnmetRequest_NoZoneFeedback":
                    circuit is null?"DistributionNotResolved":
                    "ObservedRequestCovered";
                rows.Add(new Hour(p.SystemId,j,storage is null?"GeneratorOnly":"Generator_Storage_Circuit",
                    qGen,g.HeatingDemandKilowattHours,g.UnmetHeatingKilowattHours,carrier,zone,loss,
                    tank?.DeliveredUsefulKilowattHours,null,null,tank?.DeltaStoredEnergyKilowattHours,
                    tank?.AmbientExchangeKilowattHours,residual,quality));
            }
        }
        foreach(var p in executed.CombinedPlants)
        {
            for(var j=0;j<p.Series.Hours.Count;j++)
            {
                var h=p.Series.Hours[j];
                var tank=h.Tank;
                var residual=h.GeneratedHeatKwh-tank.DeliveredHeatingKwh-tank.DhwDrawEnergyKwh-
                    tank.OuterAmbientExchangeKwh-tank.DeltaStoredKwh;
                AssertPhysical(residual,h.GeneratedHeatKwh+h.HeatingDemandKwh+h.DhwRequiredKwh,"EN15316-1-LEDGER-004");
                var quality=tank.UnmetHeatingKwh>1e-8||tank.DhwUnmetRequiredEnergyKwh>1e-8
                    ?"UnmetHeatingOrDhw_NoZoneFeedback":"ObservedRequestCovered";
                rows.Add(new Hour(p.SystemId,j,"TankInTank_HeatingDhw",
                    h.GeneratedHeatKwh,h.Generator.HeatingDemandKilowattHours,h.Generator.UnmetHeatingKilowattHours,
                    h.CarrierInputKwh,null,null,tank.DeliveredHeatingKwh,
                    tank.DhwDrawEnergyKwh,tank.DhwUsefulAtRequiredTemperatureKwh,tank.DeltaStoredKwh,
                    tank.OuterAmbientExchangeKwh,residual,quality));
            }
        }
        return new Projection(Array.AsReadOnly(rows.ToArray()),Boundary);
    }
    private static void AssertPhysical(double residual,double scale,string code)
    {
        Finite(residual,"energy residual");
        if(Math.Abs(residual)>1e-8*Math.Max(1,Math.Abs(scale)))
            throw new InvalidOperationException($"{code}: physical energy balance mismatch: {residual:R} kWh.");
    }
}
