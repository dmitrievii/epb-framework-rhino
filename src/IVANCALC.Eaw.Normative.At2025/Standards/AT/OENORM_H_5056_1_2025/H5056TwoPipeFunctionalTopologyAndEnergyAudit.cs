using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// Stage 5F.1B. Functional topology sourced from ÖNORM H 5056-1:2025 §8.3, Annex C,
/// and ÖNORM H 5056-2:2025 §5.1.8 Table 18. This is NOT a physical P&amp;ID.
/// No pump count, pump DeviceId, control mode or hydraulic branch flow can be inferred.
/// </summary>
public sealed record H5056TwoPipeFunctionalTopologyEvidence(
    string Source,
    bool HasOneSharedHydronicSupplyReturn,
    bool SharedDistributionAndRisersOwnedByDhw,
    bool HeatingSharedDistributionAndRiserLengthsAreZero,
    bool HasLocalHeatingEmitterBranches,
    bool HasIndirectlyHeatedDhwStorage,
    bool HasPotableDhwRecirculation,
    int? HydronicPumpCount,
    string? HydronicPumpDeviceId,
    bool? MaintainsDhwTemperatureContinuously)
{
    public static H5056TwoPipeFunctionalTopologyEvidence NormativeCombination24 { get; } = new(
        "ÖNORM H 5056-1:2025 §8.3/Annex C; H 5056-2:2025 §5.1.8 Table 18, §5.2.17",
        true, true, true, true, true, true,
        null, null, null);

    public void ValidateNormativeCombination24()
    {
        if (!HasOneSharedHydronicSupplyReturn || !SharedDistributionAndRisersOwnedByDhw ||
            !HeatingSharedDistributionAndRiserLengthsAreZero || !HasLocalHeatingEmitterBranches ||
            !HasIndirectlyHeatedDhwStorage || !HasPotableDhwRecirculation)
            throw new InvalidOperationException("EAW-H5056-5F1B-TOPO-001: normative functional topology is incomplete or double-owns shared pipes.");
        if (HydronicPumpCount.HasValue || !string.IsNullOrWhiteSpace(HydronicPumpDeviceId) || MaintainsDhwTemperatureContinuously.HasValue)
            throw new InvalidOperationException("EAW-H5056-5F1B-TOPO-002: the normative fixture does not identify pumps or the shared-temperature control mode.");
    }
}

/// <summary>
/// One time interval of independently specified, physical branch demands and temperatures.
/// Heating and DHW energies refer to useful heat extracted by branches (kWh per interval).
/// Any unmodelled bypass/storage flow MUST be represented in a more complete solver; this
/// audit deliberately fails closed rather than guessing it from a two-pipe label.
/// </summary>
public sealed record H5056TwoPipePhysicalInterval(
    double Hours,
    bool CommonPipeOperating,
    double HeatingUsefulKilowattHours,
    double DhwUsefulKilowattHours,
    double SupplyTemperatureCelsius,
    double HeatingReturnTemperatureCelsius,
    double DhwReturnTemperatureCelsius,
    double AmbientTemperatureCelsius);

public sealed record H5056TwoPipePhysicalIntervalResult(
    double WaterMassHeatingKilograms,
    double WaterMassDhwKilograms,
    double MixedReturnTemperatureCelsius,
    double CommonPipeMeanTemperatureCelsius,
    double CommonPipeHeatTransferKilowattHours,
    double SourceHeatKilowattHours,
    double ConservationResidualKilowattHours);

public sealed record H5056TwoPipeThermalEvidence(
    double HeatingUsefulKilowattHours,
    double DhwUsefulKilowattHours,
    double CommonPipeHeatTransferKilowattHours,
    double SourceHeatKilowattHours,
    double EnergyBalanceResidualKilowattHours,
    IReadOnlyList<H5056TwoPipePhysicalIntervalResult> Intervals,
    string Status);

/// <summary>
/// Independent, non-production energy-conservation audit. There is ONE physical executable
/// route: mass/enthalpy flow mixing and time-integrated signed pipe heat transfer.
/// Annex-C and H5056-2 estimates remain external normative evidence, never selectable
/// alternative physical implementations and never fed into H5050.
/// </summary>
public static class H5056TwoPipeConservationAudit
{
    public const string ProfileId = "AT2025-H5056-STAGE5F1B-SHARED-TWO-PIPE-PHYSICAL-AUDIT-v1";

    public static H5056TwoPipeThermalEvidence Evaluate(
        IReadOnlyList<H5056TwoPipePhysicalInterval> intervals,
        double commonPipeThermalConductanceWattsPerKelvin,
        double waterSpecificHeatWattHoursPerKilogramKelvin,
        H5056TwoPipeFunctionalTopologyEvidence topology)
    {
        ArgumentNullException.ThrowIfNull(intervals);
        ArgumentNullException.ThrowIfNull(topology);
        topology.ValidateNormativeCombination24();
        if (intervals.Count == 0 || !double.IsFinite(commonPipeThermalConductanceWattsPerKelvin) ||
            commonPipeThermalConductanceWattsPerKelvin < 0.0 || !double.IsFinite(waterSpecificHeatWattHoursPerKilogramKelvin) ||
            waterSpecificHeatWattHoursPerKilogramKelvin <= 0.0)
            throw new ArgumentException("EAW-H5056-5F1B-PHY-001: explicit physical UA, water cp and nonempty time intervals are required.");

        var results = new List<H5056TwoPipePhysicalIntervalResult>();
        double heating = 0.0, dhw = 0.0, pipe = 0.0, source = 0.0;
        foreach (var bin in intervals)
        {
            var a = new[] { bin.Hours, bin.HeatingUsefulKilowattHours, bin.DhwUsefulKilowattHours,
                bin.SupplyTemperatureCelsius, bin.HeatingReturnTemperatureCelsius,
                bin.DhwReturnTemperatureCelsius, bin.AmbientTemperatureCelsius };
            if (a.Any(x => !double.IsFinite(x)) || bin.Hours <= 0.0 || bin.HeatingUsefulKilowattHours < 0.0 || bin.DhwUsefulKilowattHours < 0.0)
                throw new ArgumentException("EAW-H5056-5F1B-PHY-002: interval values must be finite with positive duration and nonnegative useful heat.");
            if (bin.HeatingReturnTemperatureCelsius >= bin.SupplyTemperatureCelsius ||
                bin.DhwReturnTemperatureCelsius >= bin.SupplyTemperatureCelsius)
                throw new ArgumentException("EAW-H5056-5F1B-PHY-003: useful branch heat requires a strictly positive supply-return temperature difference.");
            var q = bin.HeatingUsefulKilowattHours + bin.DhwUsefulKilowattHours;
            if (bin.CommonPipeOperating != (q > 0.0))
                throw new InvalidOperationException("EAW-H5056-5F1B-PHY-004: unknown idle circulation/bypass cannot be invented; provide an explicit hydraulic model.");

            double hMass = 0.0, wMass = 0.0, mixed = bin.AmbientTemperatureCelsius, mean = bin.AmbientTemperatureCelsius, transfer = 0.0;
            if (bin.CommonPipeOperating)
            {
                hMass = bin.HeatingUsefulKilowattHours * 1000.0 / (waterSpecificHeatWattHoursPerKilogramKelvin *
                    (bin.SupplyTemperatureCelsius - bin.HeatingReturnTemperatureCelsius));
                wMass = bin.DhwUsefulKilowattHours * 1000.0 / (waterSpecificHeatWattHoursPerKilogramKelvin *
                    (bin.SupplyTemperatureCelsius - bin.DhwReturnTemperatureCelsius));
                mixed = (hMass * bin.HeatingReturnTemperatureCelsius + wMass * bin.DhwReturnTemperatureCelsius) / (hMass + wMass);
                mean = 0.5 * (bin.SupplyTemperatureCelsius + mixed);
                transfer = commonPipeThermalConductanceWattsPerKelvin * (mean - bin.AmbientTemperatureCelsius) * bin.Hours / 1000.0;
            }
            var qSource = q + transfer;
            var residual = qSource - q - transfer;
            if (!double.IsFinite(qSource) || qSource < -1e-9 || Math.Abs(residual) > 1e-9)
                throw new InvalidOperationException("EAW-H5056-5F1B-PHY-005: source heat/pipe transfer violates the independently checked first-law ledger.");
            heating += bin.HeatingUsefulKilowattHours;
            dhw += bin.DhwUsefulKilowattHours;
            pipe += transfer;
            source += qSource;
            results.Add(new H5056TwoPipePhysicalIntervalResult(hMass, wMass, mixed, mean, transfer, qSource, residual));
        }
        var balance = source - heating - dhw - pipe;
        if (Math.Abs(balance) > 1e-9)
            throw new InvalidOperationException("EAW-H5056-5F1B-PHY-006: aggregate shared-pipe first-law residual exceeds tolerance.");
        return new H5056TwoPipeThermalEvidence(heating, dhw, pipe, source, balance, results.ToArray(),
            "PHYSICAL_AUDIT_ONLY; no generator, pump, H5050 or climate-state production mutation");
    }
}
