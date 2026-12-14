using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Phase 5.7 source boundary for H 5056-1 §12.  Gross generation is source-exact once the physical
/// peak-power partition is known.  H 5056-2 Tables 51-53 publish only total PV power (plus the
/// presence of Solargebot in Table 53), so their internal Komp/Opt split is retained as a named
/// validation reconciliation and is never promoted to source-exact production.
/// </summary>
public static class H5056PhotovoltaicSourceSemantics
{
    public const string SourceExactPartitionProfileId =
        "AT2025-H5056-PV-EQ197-203-EXPLICIT-PARTITION-v1";
    public const string Part2PartitionReconciliationProfileId =
        "AT2025-H5056-PV-PART2-5KWP-KOMP-RECONCILIATION-v1";
    public const string OptimizationShareReconciliationProfileId =
        "AT2025-H5056-PV-XOPT-COMPLEMENT-RECONCILIATION-v1";
    public const string H5050AllocationBoundaryProfileId =
        "AT2025-H5056-PV-EQ205-222-H5050-DEMAND-BOUNDARY-v1";

    public sealed record PartitionResolution(
        H5056PhotovoltaicPeakPowerPartition Partition,
        bool SourceClosed,
        string ProfileId,
        string Note);

    public static PartitionResolution ResolvePartition(
        H5056HeatingDhwDefinition definition,
        H5056SystemDefaultSet defaults)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(defaults);

        if (definition.PhotovoltaicPeakPowerPartition is { } authored)
        {
            authored.Validate();
            // Eq.(197) and the exhaustive partition Eq.(201)-(203) imply xOpt=PPK,Opt/PPK.
            return new(authored, true, SourceExactPartitionProfileId,
                "Explicit SolG/Komp/Opt peak-power partition; optimization share is the conservation complement of the other two shares (Eq.197-203). No validation target used.");
        }

        // Validation-only reconstruction of the H 5056-2 equipment rows.  The 5.00 kWp base is
        // treated as Komp and the Table-53 increment 6.44-5.00=1.44 kWp as Solargebot solely to keep
        // the legal streams distinguishable.  This is intentionally not a source-closed claim.
        return definition.Preset switch
        {
            H5056HeatingDhwPreset.EfhPvDirectElectric or
            H5056HeatingDhwPreset.EfhPvDirectElectricBattery =>
                new(new H5056PhotovoltaicPeakPowerPartition(0.0, 5.0, 0.0), false,
                    Part2PartitionReconciliationProfileId,
                    "H 5056-2 publishes 5.00 kWp total but no Komp/Opt classification. Phase 5.7 assigns the 5.00 kWp base to Komp only as an explicit validation reconciliation; no Part-2 target is read."),

            H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate or
            H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion =>
                new(new H5056PhotovoltaicPeakPowerPartition(1.44, 5.0, 0.0), false,
                    Part2PartitionReconciliationProfileId,
                    "H 5056-2 raises total PV from 5.00 to 6.44 kWp when Solargebot is present but does not publish the legal Komp/Opt partition. The 1.44 kWp increment is isolated as Solargebot and the 5.00 kWp base as Komp only as an explicit validation reconciliation; no Part-2 target is read."),

            _ => throw new InvalidOperationException(
                $"EAW-H5056-PV-197: no explicit three-part PV peak-power partition is available for {definition.Preset}.")
        };
    }

    public static MonthlyValues<EnergyKWh> GrossYield(
        ClimateResult climate,
        H5056HeatingDhwPreset preset,
        double peakPowerKilowatts) =>
        H5056NormativeEquationKernel.Vector(i => peakPowerKilowatts <= 0.0
            ? 0.0
            : H5056RenewableSpecialRoutes.RequiresSouth45Surface(preset)
                ? H5056RenewableSpecialRoutes.PvGrossYield(climate, i, peakPowerKilowatts)
                : H5056NormativeEquationKernel.PhotovoltaicGrossYield(
                    peakPowerKilowatts,
                    climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre[i],
                    1.0,
                    0.76));

    public static H5056PhotovoltaicAllocationLedger CreateH5056BoundaryLedger(
        ClimateResult climate,
        H5056HeatingDhwDefinition definition,
        PartitionResolution resolution)
    {
        var sol = GrossYield(climate, definition.Preset, resolution.Partition.SolargebotPeakPowerKilowatts);
        var komp = GrossYield(climate, definition.Preset, resolution.Partition.CompensationPeakPowerKilowatts);
        var opt = GrossYield(climate, definition.Preset, resolution.Partition.OptimizationPeakPowerKilowatts);
        var findings = resolution.SourceClosed
            ? Array.Empty<string>()
            : new[] { "AUD-H5056-033/035:PV_PARTITION_RECONCILIATION" };
        var readiness = new H5056SourceReadiness(
            resolution.SourceClosed ? H5056ClosureLevel.SourceInputsClosed : H5056ClosureLevel.TypedContractComplete,
            true,
            resolution.ProfileId,
            findings,
            resolution.Note + " Eq.(205)-(222) net allocation is intentionally deferred to the H 5050 demand boundary and is not represented as a false zero in H 5056.").Validate();
        return new H5056PhotovoltaicAllocationLedger(
            sol, komp, opt,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            MonthlyValues<EnergyKWh>.Zero,
            readiness);
    }
}
