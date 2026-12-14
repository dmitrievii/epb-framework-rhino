using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>Energy-level checkpoints of the common H 5056 heating chain.</summary>
public enum H5056BaseChainStage
{
    UsefulDemand,
    EmissionInput,
    DistributionInput,
    StorageInput,
    GenerationInput,
}

/// <summary>
/// Monthly loss vectors supplied by the relevant H 5056-1 submodels. This contract only defines
/// energy-level composition; it does not claim that the individual loss formulas are source-closed.
/// </summary>
public sealed record H5056BaseChainLossInput(
    MonthlyValues<EnergyKWh> EmissionLosses,
    MonthlyValues<EnergyKWh> DistributionLosses,
    MonthlyValues<EnergyKWh> StorageLosses,
    MonthlyValues<EnergyKWh> GenerationLosses,
    string SourceId,
    bool SourceInputsClosed);

public sealed record H5056BaseChainResult(
    MonthlyValues<EnergyKWh> UsefulDemand,
    MonthlyValues<EnergyKWh> EmissionInput,
    MonthlyValues<EnergyKWh> DistributionInput,
    MonthlyValues<EnergyKWh> StorageInput,
    MonthlyValues<EnergyKWh> GenerationInput,
    H5056BaseChainLossInput Losses,
    bool SourceInputsClosed,
    string CoverageNote);

/// <summary>
/// Common energy-accounting spine: useful demand -> emission -> distribution -> storage -> generation.
/// Each stage adds exactly one loss family; recoverable-loss handling remains outside this ledger.
/// </summary>
public static class H5056BaseChainCalculator
{
    public static H5056BaseChainResult Calculate(
        MonthlyValues<EnergyKWh> usefulDemand,
        H5056BaseChainLossInput losses)
    {
        ArgumentNullException.ThrowIfNull(usefulDemand);
        ArgumentNullException.ThrowIfNull(losses);

        var emission = Add(usefulDemand, losses.EmissionLosses);
        var distribution = Add(emission, losses.DistributionLosses);
        var storage = Add(distribution, losses.StorageLosses);
        var generation = Add(storage, losses.GenerationLosses);

        return new H5056BaseChainResult(
            usefulDemand,
            emission,
            distribution,
            storage,
            generation,
            losses,
            losses.SourceInputsClosed,
            losses.SourceInputsClosed
                ? "Common H5056 energy-level chain materialized; submodel source closure is carried by the input contract."
                : "Common H5056 energy-level chain materialized, but one or more submodel loss inputs remain fail-closed.");
    }

    private static MonthlyValues<EnergyKWh> Add(MonthlyValues<EnergyKWh> left, MonthlyValues<EnergyKWh> right)
    {
        var values = new double[MonthlyValues<EnergyKWh>.MonthCount];
        for (var i = 0; i < values.Length; i++)
        {
            if (left[i] < -1e-9 || right[i] < -1e-9)
                throw new ArgumentOutOfRangeException(nameof(right), "H5056 base-chain energy and loss values must be non-negative.");
            values[i] = left[i] + right[i];
        }
        return new MonthlyValues<EnergyKWh>(values);
    }
}
