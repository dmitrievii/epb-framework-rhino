using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52016;

namespace IVANCALC.Epb.Iso13790;

/// <summary>One legacy 5R1C case for the unified thermal-balance facade.</summary>
public sealed record Iso13790FiveR1CCase(
    string ZoneId,
    Iso13790FiveR1CNetwork Network,
    IReadOnlyList<Iso13790FiveR1CHourInput> Hours,
    double InitialMassTemperatureCelsius,
    bool OperativeTemperatureControl = false)
{
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ZoneId)) throw new ArgumentException("ZoneId is required.", nameof(ZoneId));
        Network.Validate();
        if (Hours.Count == 0) throw new ArgumentException("At least one simple-hourly input is required.", nameof(Hours));
        foreach (var hour in Hours) hour.Validate();
        if (!double.IsFinite(InitialMassTemperatureCelsius)) throw new ArgumentOutOfRangeException(nameof(InitialMassTemperatureCelsius));
    }
}

/// <summary>
/// Discrimination result between the superseded ISO 13790 monthly utilization-factor equations
/// and the current EN ISO 52016-1 common monthly kernel. This comparison is deliberately equation-level:
/// it does not imply that the standards have identical preprocessing, season/intermittency policy, or application scope.
/// </summary>
public sealed record Iso13790Iso52016MonthlyComparison(
    double LegacyHeatingNeed,
    double Iso52016HeatingNeed,
    double HeatingDelta,
    double LegacyCoolingNeed,
    double Iso52016CoolingNeed,
    double CoolingDelta,
    double LegacyHeatingEta,
    double Iso52016HeatingEta,
    double LegacyCoolingEta,
    double Iso52016CoolingEta,
    double TimeConstantHours,
    bool WithinTolerance,
    string ScopeNote);

public static class Iso13790Iso52016Reconciliation
{
    /// <summary>
    /// Compare the common monthly utilization-factor domain. Intermittency factors must be unity because
    /// ISO 52016 and ISO 13790 application-specific intermittent-operation semantics are not asserted identical here.
    /// </summary>
    public static Iso13790Iso52016MonthlyComparison CompareCommonContinuousMonthlyCore(
        Iso13790MonthlyLegacyInput input,
        double tolerance = 1e-10)
    {
        if (!double.IsFinite(tolerance) || tolerance <= 0d) throw new ArgumentOutOfRangeException(nameof(tolerance));
        if (Math.Abs(input.HeatingIntermittencyReductionFactor - 1d) > 1e-12 ||
            Math.Abs(input.CoolingIntermittencyReductionFactor - 1d) > 1e-12)
            throw new InvalidOperationException("Common-core reconciliation requires continuous-operation factors = 1; intermittency is a separate application-policy surface.");

        var legacy = Iso13790MonthlyLegacyKernel.Calculate(input);
        var isoTau = Iso52016MonthlyBalanceKernel.TimeConstantHours(
            input.InternalHeatCapacityJPerK,
            input.AdjustedTransmissionCoefficientWPerK,
            0d,
            input.AdjustedVentilationCoefficientWPerK);
        var gammaH = Iso52016MonthlyBalanceKernel.HeatBalanceRatio(input.HeatGainsHeating, input.HeatTransferHeating);
        var gammaC = Iso52016MonthlyBalanceKernel.HeatBalanceRatio(input.HeatGainsCooling, input.HeatTransferCooling);
        // ISO 52016-1 adds explicit zero-demand branches around the utilization equations. The legacy
        // Eq. (3)/(5) path is therefore compared as an identical useful-need equation only in the common
        // active branch domain; outside it, the utilization-factor equations remain comparable but the
        // full need branch semantics are intentionally classified as changed rather than forced equal.
        if (gammaH > 2d || gammaC <= 0d || 1d / gammaC > 2d)
            throw new NotSupportedException("The requested point activates an ISO 52016 explicit zero-demand branch. Full useful-need equality with ISO 13790 is not claimed outside the common active monthly branch domain (gamma_H<=2 and 1/gamma_C<=2).");
        var aH = Iso52016MonthlyBalanceKernel.NumericalParameter(input.HeatingA0, isoTau, input.HeatingTau0Hours);
        var aC = Iso52016MonthlyBalanceKernel.NumericalParameter(input.CoolingA0, isoTau, input.CoolingTau0Hours);
        var currentH = Iso52016MonthlyBalanceKernel.CalculateHeating(
            input.HeatTransferHeating, input.HeatGainsHeating, gammaH, aH,
            Iso52016MonthlyBalanceKernel.HeatingGammaZeroPolicy.ZeroDemandLimitAuditOnly);
        var currentC = Iso52016MonthlyBalanceKernel.CalculateCoolingUnadjusted(
            input.HeatTransferCooling, input.HeatGainsCooling, gammaC, aC);

        var dh = legacy.HeatingNeed - currentH.NeedKilowattHours;
        var dc = legacy.CoolingNeed - currentC.UnadjustedNeedKilowattHours;
        var ok = Math.Abs(dh) <= tolerance && Math.Abs(dc) <= tolerance &&
                 Math.Abs(legacy.HeatingGainUtilizationFactor - currentH.UtilizationFactor) <= tolerance &&
                 Math.Abs(legacy.CoolingLossUtilizationFactor - currentC.UtilizationFactor) <= tolerance &&
                 Math.Abs(legacy.TimeConstantHours - isoTau) <= tolerance;
        return new(
            legacy.HeatingNeed, currentH.NeedKilowattHours, dh,
            legacy.CoolingNeed, currentC.UnadjustedNeedKilowattHours, dc,
            legacy.HeatingGainUtilizationFactor, currentH.UtilizationFactor,
            legacy.CoolingLossUtilizationFactor, currentC.UtilizationFactor,
            isoTau, ok,
            "Equation-level continuous monthly utilization-factor comparison only; preprocessing, seasonal routing, intermittency, national modifiers and superseded/current normative status remain distinct.");
    }
}

/// <summary>Maps the ISO 13790 Annex C legacy 5R1C engine into the Phase 7.10 country-neutral result contract.</summary>
public static class Iso13790ThermalBalanceFacade
{
    public static EpbThermalBalanceResult CalculateLegacyFiveR1C(Iso13790FiveR1CCase input)
    {
        input.Validate();
        var sim = Iso13790FiveR1C.Simulate(input.Network, input.Hours, input.InitialMassTemperatureCelsius, input.OperativeTemperatureControl);
        var months = Enumerable.Range(1, 12).Select(m => new EpbThermalBalanceMonthResult(
            m,
            sim.MonthlyHeatingKWh[m - 1],
            sim.MonthlyCoolingKWh[m - 1],
            null, null, null, null, null, null, null, null, null, null,
            "ISO13790-AnnexC-legacy-5R1C", "ISO13790-AnnexC-legacy-5R1C")).ToArray();
        var signed = sim.Hours.Select(x => x.AppliedLoadW).ToArray();
        var operative = sim.Hours.Select(x => x.OperativeC).ToArray();
        var air = sim.Hours.Select(x => x.AirC).ToArray();
        // In the 5R1C reduction the central surface-node temperature is used as the legacy mean-radiant proxy
        // for the unified diagnostic contract; this is explicitly reported and is not a redefinition of ISO 13790.
        var meanRadiantProxy = sim.Hours.Select(x => x.SurfaceC).ToArray();
        var solar = input.Hours.Select(x => x.SolarGainsWatts).ToArray();
        var hourly = new EpbThermalBalanceHourlyResult(signed, operative, air, meanRadiantProxy, solar, 0, sim.Hours.Count);
        var zone = new EpbThermalBalanceZoneResult(
            input.ZoneId, months, sim.HeatingKWh, sim.CoolingKWh,
            signed.Where(x => x > 0).DefaultIfEmpty(0).Max(),
            signed.Where(x => x < 0).Select(Math.Abs).DefaultIfEmpty(0).Max(),
            hourly);
        var diagnostics = new[]
        {
            "LEGACY_REFERENCE_ONLY: ISO 13790:2008 is superseded and is not an AT2025 certification route.",
            "PRIMARY_SOURCE_RECONCILED: ISO 13790:2008(E) equation/table census reconciled; ISO13790-SRC-001 remains explicitly classified for Eq. (71)/(72).",
            "Unified MeanRadiantTemperatureCelsius field carries the Annex C central surface temperature as an explicit 5R1C diagnostic proxy.",
        };
        var result = new EpbThermalBalanceResult(
            "ISO13790_LEGACY",
            EpbThermalBalanceMethod.Legacy5R1C,
            "SimpleHourly5R1C",
            "ISO 13790:2008 Annex C (superseded legacy reference)",
            new[] { zone }, sim.HeatingKWh, sim.CoolingKWh,
            diagnostics,
            new[] { Iso13790Standard.Source("Annex C", note: "Primary-PDF-reconciled legacy 5R1C facade; superseded reference only") });
        result.Validate();
        return result;
    }
}
