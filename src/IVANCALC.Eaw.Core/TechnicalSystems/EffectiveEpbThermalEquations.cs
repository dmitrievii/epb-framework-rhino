using System;
using System.Collections.Generic;

namespace IVANCALC.Eaw.Core.TechnicalSystems;

/// <summary>
/// Stage 7.2R2: ONE physical implementation for the operations migrated from
/// the H5056/H5058 equation entrypoints. National clauses specify which inputs
/// and coefficients apply; they do not create a second physical energy receipt.
/// These identities are NOT a claim that all EN 15316 and H 505x methods agree.
/// </summary>
public static class EffectiveEpbThermalEquations
{
    public enum Operation
    {
        HeatingPipeEnergy,
        CoolingGeneratorThermalRequirement,
        CoolingDistributionEfficiencyLoss
    }

    public sealed record ResolvedOperation(
        Operation Id, string GeneralPhysicalFoundation, string NationalApplication,
        string PhysicalOwner, bool FormulaMigrated, bool FullNormativeEquivalenceEstablished);

    private static readonly IReadOnlyDictionary<Operation, ResolvedOperation> Map =
        new Dictionary<Operation, ResolvedOperation>
        {
            [Operation.HeatingPipeEnergy] = new(Operation.HeatingPipeEnergy,
                "EN 15316-3:2017 clause 6; pipe heat flow [W] times operating duration [h]",
                "OENORM H 5056-1:2025 Eq.(66) with separately resolved Eq.(67)-(70) inputs",
                "ONE_HEATING_DISTRIBUTION_PIPE",true,false),
            [Operation.CoolingGeneratorThermalRequirement] = new(Operation.CoolingGeneratorThermalRequirement,
                "First-law balance; EN 15316-3:2017 clause 6 distribution contribution",
                "OENORM H 5058-1:2025 Eq.(13) RLT / Eq.(16) static circuit",
                "ONE_COOLING_SERVICE_CHAIN",true,false),
            [Operation.CoolingDistributionEfficiencyLoss] = new(Operation.CoolingDistributionEfficiencyLoss,
                "Nonnegative loss on a declared useful-energy boundary",
                "OENORM H 5058-1:2025 Eq.(15) RLT / Eq.(18) static circuit",
                "ONE_COOLING_DISTRIBUTION",true,false)
        };

    public static IReadOnlyCollection<ResolvedOperation> Migrated =>
        Array.AsReadOnly(new[] { Map[Operation.HeatingPipeEnergy],
            Map[Operation.CoolingGeneratorThermalRequirement],
            Map[Operation.CoolingDistributionEfficiencyLoss] });

    public static ResolvedOperation Resolve(Operation operation) =>
        Map.TryGetValue(operation, out var entry) ? entry :
        throw new InvalidOperationException("EN15316-STAGE72R2-UNRESOLVED_OPERATION");

    private static void NonNegative(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(name,"Energy, power and time must be finite and nonnegative.");
    }

    /// <summary>W x h / 1000 = kWh. All coefficients and source choices belong
    /// to the H5056 Eq.(67)-(70) caller; no hidden defaults or second receipt.</summary>
    public static double HeatingPipeEnergyKwh(double conditionedEquivalentPowerW,
        double unconditionedEquivalentPowerW, double activeDays, double hoursPerDay)
    {
        NonNegative(conditionedEquivalentPowerW,nameof(conditionedEquivalentPowerW));
        NonNegative(unconditionedEquivalentPowerW,nameof(unconditionedEquivalentPowerW));
        NonNegative(activeDays,nameof(activeDays));
        NonNegative(hoursPerDay,nameof(hoursPerDay));
        var energy = (conditionedEquivalentPowerW+unconditionedEquivalentPowerW)*activeDays*hoursPerDay/1000.0;
        if (!double.IsFinite(energy)) throw new InvalidOperationException("EN15316-STAGE72R2-ENERGY_OVERFLOW");
        return energy;
    }

    /// <summary>Generator input service energy = useful + distinct emission,
    /// distribution and storage terms; no fuel, electricity or COP is added.</summary>
    public static double CoolingGeneratorRequirementKwh(double useful,
        double emissionLoss, double distributionLoss, double storageLoss)
    {
        NonNegative(useful,nameof(useful));
        NonNegative(emissionLoss,nameof(emissionLoss));
        NonNegative(distributionLoss,nameof(distributionLoss));
        NonNegative(storageLoss,nameof(storageLoss));
        var energy=useful+emissionLoss+distributionLoss+storageLoss;
        if(!double.IsFinite(energy))throw new InvalidOperationException("EN15316-STAGE72R2-ENERGY_OVERFLOW");
        return energy;
    }

    /// <summary>National declared efficiency on its declared service boundary:
    /// (1 - eta) Q; do not substitute a reciprocal efficiency formula.</summary>
    public static double CoolingDistributionLossKwh(double useful, double efficiency)
    {
        NonNegative(useful,nameof(useful));
        if(!double.IsFinite(efficiency)||efficiency<=0||efficiency>1)
            throw new ArgumentOutOfRangeException(nameof(efficiency),"Efficiency must be within (0,1].");
        var energy=(1.0-efficiency)*useful;
        if(!double.IsFinite(energy))throw new InvalidOperationException("EN15316-STAGE72R2-ENERGY_OVERFLOW");
        return energy;
    }
}
