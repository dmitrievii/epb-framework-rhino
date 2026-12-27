using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.Climate;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

/// <summary>
/// H 5056-1:2025 heating-period materializer. Phase 1 closes the source-resolved dHeiz/fH contract
/// (Eq.59–63) while Eq.(5)–(6) circuit-temperature diagnostics are materialized by the full-system distribution route.
/// No validation target, annual-profile heating-day proxy or calendar redistribution is used.
/// </summary>
public sealed class H5056HeatingPeriodCalculator
{
    public const string InterpretationId = "AT25-X-003";
    public const string EdgePolicyId = "AT25-H56-002";
    public const string H5050MonthStateInterpretationId = "AT2025-H5056-PERIOD-H5050-MONTH-STATE-EQ59-v1";
    [Obsolete("Use H5050MonthStateInterpretationId. Retained only for source compatibility with Phase 3.9 diagnostics.")]
    public const string OutsideMonthVetoInterpretationId = H5050MonthStateInterpretationId;
    private const double Epsilon = 1e-12;

    public H5056HeatingPeriodResult Calculate(
        EawProject project,
        H5056DhwPreBalanceResult? preBalance,
        MonthlyDemandResult monthlyDemand,
        ClimateResult climate) => CalculateCore(project, preBalance, monthlyDemand, climate, null);

    /// <summary>
    /// Explicit non-statutory H5050 comparison boundary. The §7.2 building-only heating
    /// month decision is independent of the §7.4 equipment heat balance used for Eq.61.
    /// No default or canonical-production calculation uses this alternate entry point.
    /// </summary>
    public H5056HeatingPeriodResult CalculateComparisonWithIndependentBuildingMonthState(
        EawProject project, H5056DhwPreBalanceResult? preBalance,
        MonthlyDemandResult monthlyDemand, ClimateResult climate,
        MonthlyDemandResult buildingMonthState)
    {
        ArgumentNullException.ThrowIfNull(buildingMonthState);
        if (buildingMonthState.Zones.Count != monthlyDemand.Zones.Count ||
            !buildingMonthState.Zones.Select(z => z.ZoneId).ToHashSet().SetEquals(monthlyDemand.Zones.Select(z => z.ZoneId)))
            throw new InvalidOperationException("REF7M independent HWB month-state zone identity mismatch.");
        return CalculateCore(project, preBalance, monthlyDemand, climate, buildingMonthState);
    }

    private H5056HeatingPeriodResult CalculateCore(
        EawProject project, H5056DhwPreBalanceResult? preBalance,
        MonthlyDemandResult monthlyDemand, ClimateResult climate,
        MonthlyDemandResult? buildingMonthState)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(monthlyDemand);
        ArgumentNullException.ThrowIfNull(climate);

        B8110_5SemiSyntheticTemperatureYear? temperatureYear = null;
        var temperatureClosed = false;
        var temperatureNote = string.Empty;
        if (climate.Basis == ClimateBasis.Site &&
            climate.MonthlyDailyTemperatureAmplitudeKelvin is not null &&
            climate.MonthlyTemperatureAmplitudeKelvin is not null)
        {
            temperatureYear = B8110_5SemiSyntheticTemperatureCalculator.Materialize(
                climate.MonthlyOutdoorTemperatureCelsius.ToArray(),
                climate.MonthlyDailyTemperatureAmplitudeKelvin.ToArray(),
                climate.MonthlyTemperatureAmplitudeKelvin.ToArray());
            temperatureClosed = temperatureYear.IsComplete;
            temperatureNote = $"B 8110-5 Annex C site-climate daily series materialized for region {climate.ClimateRegionCode}; its independent mean-preservation status is tracked separately from dHeiz/fH.";
        }
        else
        {
            temperatureNote = climate.Basis == ClimateBasis.Reference
                ? "Reference-climate Annex-C daily series is not required for the Phase-1 Eq.59–63 dHeiz/fH contract and remains independently unresolved."
                : "Site Annex-C amplitude inputs are unavailable; this does not substitute or block the Eq.59–63 dHeiz/fH contract.";
        }

        var preByZone = (preBalance?.Zones ?? Array.Empty<H5056ZonePreBalanceResult>()).ToDictionary(x => x.ZoneId);
        var demandByZone = monthlyDemand.Zones.ToDictionary(x => x.ZoneId);
        var zones = new List<H5056ZoneHeatingPeriodResult>();
        var diagnostics = new List<Diagnostic>();

        foreach (var zone in project.UseZones)
        {
            if (!demandByZone.TryGetValue(zone.Id, out var demand))
            {
                diagnostics.Add(Error("EAW-H5056-PERIOD-000", "B 8110 monthly demand is missing for H 5056 heating-period materialization.", zone.Id));
                continue;
            }

            var monthState = buildingMonthState?.Zones.Single(z => z.ZoneId == zone.Id) ?? demand;
            preByZone.TryGetValue(zone.Id, out var pre);
            var baseGains = new double[12];
            var recoverable = new double[12];
            var rawGamma = new double[12];
            var gamma = new double[12];
            var gammaValid = true;

            for (var m = 0; m < 12; m++)
            {
                recoverable[m] = pre?.BuildingDhwRecovery[m] ?? 0.0;
                baseGains[m] = demand.HeatGainsHeating[m] - recoverable[m];
                var losses = demand.HeatTransferHeating[m];
                var totalGains = baseGains[m] + recoverable[m];
                if (!double.IsFinite(losses) || Math.Abs(losses) <= Epsilon || !double.IsFinite(totalGains))
                {
                    gammaValid = false;
                    diagnostics.Add(Error(
                        "EAW-H5056-PERIOD-007",
                        $"H 5056 Eq.(61) is undefined for month {m + 1}: Ql={losses:R}, Qg+QTW,beh={totalGains:R}. A zero/non-finite denominator cannot be replaced by an invented gamma.",
                        zone.Id));
                    rawGamma[m] = double.NaN;
                    gamma[m] = double.NaN;
                }
                else
                {
                    // Eq.(61) may yield a negative gamma when the signed monthly heat-transfer
                    // term is negative. H 5056 subsequently prescribes replacing negative gamma
                    // values by the next positive month; rejecting them here would make that
                    // printed rule unreachable.
                    rawGamma[m] = totalGains / losses;
                    gamma[m] = rawGamma[m];
                }
            }

            if (gammaValid && !ReplaceNegativeGammaWithNextPositive(gamma))
            {
                gammaValid = false;
                diagnostics.Add(Error(
                    "EAW-H5056-PERIOD-008",
                    $"H 5056 requires a negative gamma_H value to be replaced by the next month with positive gamma_H, but no positive month exists. Edge policy {EdgePolicyId} fails visible.",
                    zone.Id));
            }

            var months = new H5056HeatingPeriodMonthResult[12];
            var mappingClosed = gammaValid;
            for (var m = 0; m < 12; m++)
            {
                var annex = temperatureYear?.Months[m];
                double? dHeiz = null;
                double? fH = null;

                H5056HeatingFractionEvaluation? fractionEvaluation = null;
                var usefulHeatingProxyPositive = monthState.HeatingDemand[m] > Epsilon;
                var outsideHeatingPeriodVetoApplied = false;
                var crossStandardHeatingMonthContradiction = false;

                if (mappingClosed)
                {
                    if (!TryHeatingFraction(demand, gamma, m, out fractionEvaluation, out var reason))
                    {
                        mappingClosed = false;
                        diagnostics.Add(Error(
                            "EAW-H5056-PERIOD-009",
                            $"H 5056 Eq.(60)–(63) could not be evaluated for month {m + 1}: {reason}. Edge policy {EdgePolicyId} fails visible.",
                            zone.Id));
                    }
                    else
                    {
                        fH = fractionEvaluation.HeatingFraction;

                        // H 5056-1 §8.1 first delegates the yes/no decision whether the month is
                        // heated to H 5050-1. Eq.(59) then assigns the complete calendar month when
                        // that H 5050 month state is positive. The independently calculated fH from
                        // Eq.(60)-(63) is used in the energy balance, but it is not a replacement for
                        // the H 5050 month-state decision and must not veto dHeiz.
                        dHeiz = usefulHeatingProxyPositive
                            ? B8110_5SemiSyntheticTemperatureCalculator.CalendarDaysPerMonth[m]
                            : 0.0;

                        var fractionSaysHeating = fH > Epsilon;
                        if (fractionSaysHeating != usefulHeatingProxyPositive)
                        {
                            crossStandardHeatingMonthContradiction = true;
                            diagnostics.Add(new Diagnostic(
                                "EAW-H5056-PERIOD-010",
                                DiagnosticSeverity.Warning,
                                FormattableString.Invariant($"Month {m + 1} has H5050HeatingMonth={usefulHeatingProxyPositive} and H5056 fH={fH:R}. H 5056-1 §8.1/Eq.(59) uses the H 5050 month state for dHeiz; Eq.(60)-(63) independently supplies fH for the monthly balance."),
                                zone.Id.Value));
                        }
                    }
                }

                months[m] = new H5056HeatingPeriodMonthResult(
                    MonthNumber: m + 1,
                    CalendarDays: B8110_5SemiSyntheticTemperatureCalculator.CalendarDaysPerMonth[m],
                    MonthlyMeanOutdoorTemperatureCelsius: climate.MonthlyOutdoorTemperatureCelsius[m],
                    LinearFirstDayOutdoorTemperatureCelsius: annex?.FirstDayLinearBaseTemperatureCelsius,
                    ModifiedMonthlyAmplitudeKelvin: annex?.ModifiedMonthlyAmplitudeKelvin,
                    DailyMeanOutdoorTemperatureCelsius: annex?.DailyMeanOutdoorTemperatureCelsius,
                    HeatTransferHeatingKilowattHours: demand.HeatTransferHeating[m],
                    BaseHeatGainsHeatingKilowattHours: baseGains[m],
                    RecoverableDhwLossesKilowattHours: recoverable[m],
                    TimeConstantHeatingHours: demand.TimeConstantHeatingHours[m],
                    HeatingBoundaryTemperatureCelsius: null,
                    RawGammaH: rawGamma[m],
                    ResolvedGammaH: gamma[m],
                    GammaLimit: fractionEvaluation?.GammaLimit,
                    GammaAtMonthBeginning: fractionEvaluation?.GammaAtMonthBeginning,
                    GammaAtMonthEnd: fractionEvaluation?.GammaAtMonthEnd,
                    Gamma1: fractionEvaluation?.Gamma1,
                    Gamma2: fractionEvaluation?.Gamma2,
                    HeatingFractionBranch: fractionEvaluation?.Branch,
                    UsefulHeatingProxyPositive: usefulHeatingProxyPositive,
                    OutsideHeatingPeriodVetoApplied: outsideHeatingPeriodVetoApplied,
                    CrossStandardHeatingMonthContradiction: crossStandardHeatingMonthContradiction,
                    HeatingDays: mappingClosed ? dHeiz : null,
                    HeatingFraction: mappingClosed ? fH : null)
                {
                    NumericalParameterHeating = demand.NumericalParameterHeating[m],
                    UsefulHeatingDemandForMonthStateKilowattHours = monthState.HeatingDemand[m],
                    UsefulHeatingDemandBranch = monthState.HeatingBranchByMonth[m]
                };
            }

            // If a later month failed, clear previously calculated values so the zone cannot appear partially closed.
            if (!mappingClosed)
            {
                months = months.Select(x => x with { HeatingDays = null, HeatingFraction = null }).ToArray();
            }

            var note = temperatureNote + (buildingMonthState is null ? "" : " REF7M comparison-only independent building HWB month state; Eq.61 gains/losses remain equipment-balance inputs.") +
                $" Phase-1 {InterpretationId}: H 5056-1 §8.1 delegates the heated-month decision to H 5050-1; Eq.(59) assigns the full calendar month when the H 5050/B 8110 useful-heating month state is positive. fH is independently calculated from Eq.(60)–(63), including the printed cyclic gamma replacement rule. Any disagreement between the H 5050 month state and fH is retained as warning EAW-H5056-PERIOD-010; fH does not override dHeiz. Eq.(5)–(6) heating-limit/circuit-temperature values are materialized separately in H5056HeatingDistributionDiagnostics; HeatingBoundaryTemperatureCelsius remains null here to avoid duplicating that calculation.";
            var state = mappingClosed
                ? "AT2025_EQ59_63_DHEIZ_FH_CLOSED_THETA_BOUNDARY_OPEN"
                : "BLOCKED_AT2025_EQ59_63_DIGITAL_EDGE";

            zones.Add(new H5056ZoneHeatingPeriodResult(
                zone.Id,
                climate.Basis,
                months,
                temperatureClosed,
                HeatingBoundarySourceClosed: false,
                HeatingDaysSourceClosed: mappingClosed,
                HeatingFractionSourceClosed: mappingClosed,
                state,
                note));

            diagnostics.Add(new Diagnostic(
                "EAW-H5056-PERIOD-101",
                mappingClosed ? DiagnosticSeverity.Information : DiagnosticSeverity.Warning,
                note,
                zone.Id.Value));
        }

        return new H5056HeatingPeriodResult(
            zones,
            diagnostics.OrderBy(x => x.Code, StringComparer.Ordinal).ThenBy(x => x.ObjectId, StringComparer.Ordinal).ToArray());
    }

    /// <summary>
    /// Reject a caller-supplied period inconsistent with the canonical Eq.(59)–(63) calculation
    /// for the same unscaled zone. This is an integrity guard, not a normative decision about
    /// which H5050 input state is appropriate. Historical diagnostic overrides must remain
    /// validation-only. Annex D rescaling happens after this check.
    /// </summary>
    internal static void RequireCanonicalPeriod(ZoneMonthlyDemandResult demand,
        H5056ZonePreBalanceResult pre, H5056ZoneHeatingPeriodResult supplied, ClimateResult climate)
    {
        if (supplied.ZoneId != demand.ZoneId || supplied.ZoneId != pre.ZoneId ||
            supplied.ClimateBasis != climate.Basis || supplied.Months.Count != 12 ||
            !supplied.ExecutableHeatingPeriodClosed)
            throw new InvalidOperationException("EAW-H5056-PERIOD-B10A: incompatible or incomplete period receipt.");
        var gamma = new double[12];
        for (var m = 0; m < 12; m++)
        {
            var losses = demand.HeatTransferHeating[m];
            var recovered = pre.BuildingDhwRecovery[m];
            var gains = (demand.HeatGainsHeating[m] - recovered) + recovered;
            if (!double.IsFinite(losses) || Math.Abs(losses) <= Epsilon || !double.IsFinite(gains))
                throw new InvalidOperationException($"EAW-H5056-PERIOD-B10A: undefined Eq.61 in month {m+1}.");
            gamma[m] = gains / losses;
        }
        if (!ReplaceNegativeGammaWithNextPositive(gamma))
            throw new InvalidOperationException("EAW-H5056-PERIOD-B10A: no positive successor for Eq.61.");
        for (var m = 0; m < 12; m++)
        {
            var receipt = supplied.Months[m];
            var days = B8110_5SemiSyntheticTemperatureCalculator.CalendarDaysPerMonth[m];
            var expectedDays = demand.HeatingDemand[m] > Epsilon ? days : 0;
            if (!TryHeatingFraction(demand, gamma, m, out var expected, out var reason))
                throw new InvalidOperationException($"EAW-H5056-PERIOD-B10A: {reason}");
            if (receipt.MonthNumber != m+1 || receipt.CalendarDays != days ||
                receipt.HeatingDays != expectedDays || !receipt.HeatingFraction.HasValue ||
                !double.IsFinite(receipt.HeatingFraction.Value) ||
                Math.Abs(receipt.HeatingFraction.Value - expected.HeatingFraction) > Epsilon)
                throw new InvalidOperationException($"EAW-H5056-PERIOD-B10A: noncanonical dHeiz/fH for month {m+1}. Diagnostic period substitution is validation-only.");
        }
    }

    private static bool ReplaceNegativeGammaWithNextPositive(double[] gamma)
    {
        for (var m = 0; m < gamma.Length; m++)
        {
            if (gamma[m] >= 0.0) continue;
            var found = false;
            for (var offset = 1; offset <= 12; offset++)
            {
                var candidate = gamma[(m + offset) % 12];
                if (double.IsFinite(candidate) && candidate > 0.0)
                {
                    gamma[m] = candidate;
                    found = true;
                    break;
                }
            }
            if (!found) return false;
        }
        return true;
    }

    private static bool TryHeatingFraction(
        ZoneMonthlyDemandResult demand,
        IReadOnlyList<double> gamma,
        int m,
        out H5056HeatingFractionEvaluation evaluation,
        out string reason)
    {
        evaluation = default!;
        reason = string.Empty;
        try
        {
            evaluation = H5056HeatingPeriodEquations.Equations62And63(
                gamma[(m + 11) % 12], gamma[m], gamma[(m + 1) % 12], demand.NumericalParameterHeating[m]);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            reason = ex.Message;
            return false;
        }
    }

    private static Diagnostic Error(string code, string message, ZoneId zoneId) =>
        new(code, DiagnosticSeverity.Error, message, zoneId.Value);
}

public sealed record H5056HeatingPeriodMonthResult(
    int MonthNumber,
    int CalendarDays,
    double MonthlyMeanOutdoorTemperatureCelsius,
    double? LinearFirstDayOutdoorTemperatureCelsius,
    double? ModifiedMonthlyAmplitudeKelvin,
    IReadOnlyList<double>? DailyMeanOutdoorTemperatureCelsius,
    double HeatTransferHeatingKilowattHours,
    double BaseHeatGainsHeatingKilowattHours,
    double RecoverableDhwLossesKilowattHours,
    double TimeConstantHeatingHours,
    double? HeatingBoundaryTemperatureCelsius,
    double RawGammaH,
    double ResolvedGammaH,
    double? GammaLimit,
    double? GammaAtMonthBeginning,
    double? GammaAtMonthEnd,
    double? Gamma1,
    double? Gamma2,
    string? HeatingFractionBranch,
    bool UsefulHeatingProxyPositive,
    bool OutsideHeatingPeriodVetoApplied,
    bool CrossStandardHeatingMonthContradiction,
    double? HeatingDays,
    double? HeatingFraction)
{
    // B10A provenance: raw H5050/B8110 state and parameter a from the same calculation.
    // The branch can explicitly identify externally supplied useful-demand overrides.
    public double? NumericalParameterHeating { get; init; }
    public double? UsefulHeatingDemandForMonthStateKilowattHours { get; init; }
    public string? UsefulHeatingDemandBranch { get; init; }
}

public sealed record H5056ZoneHeatingPeriodResult(
    ZoneId ZoneId,
    ClimateBasis ClimateBasis,
    IReadOnlyList<H5056HeatingPeriodMonthResult> Months,
    bool DailyTemperatureSeriesSourceClosed,
    bool HeatingBoundarySourceClosed,
    bool HeatingDaysSourceClosed,
    bool HeatingFractionSourceClosed,
    string MappingState,
    string SourceNote)
{
    public IReadOnlyList<double>? MonthlyHeatingDays =>
        HeatingDaysSourceClosed && Months.Count == 12 && Months.All(x => x.HeatingDays.HasValue)
            ? Months.Select(x => x.HeatingDays!.Value).ToArray()
            : null;

    public IReadOnlyList<double>? MonthlyHeatingFractions =>
        HeatingFractionSourceClosed && Months.Count == 12 && Months.All(x => x.HeatingFraction.HasValue)
            ? Months.Select(x => x.HeatingFraction!.Value).ToArray()
            : null;

    /// <summary>Exact closure needed by H 5056/H 5057 execution. Theta-boundary provenance remains separately open.</summary>
    public bool ExecutableHeatingPeriodClosed => HeatingDaysSourceClosed && HeatingFractionSourceClosed;

    public bool SourceInputsClosed => DailyTemperatureSeriesSourceClosed && HeatingBoundarySourceClosed && HeatingDaysSourceClosed && HeatingFractionSourceClosed;
}

public sealed record H5056HeatingPeriodResult(
    IReadOnlyList<H5056ZoneHeatingPeriodResult> Zones,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool ExecutableHeatingPeriodClosed => Zones.Count > 0 && Zones.All(x => x.ExecutableHeatingPeriodClosed) && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
    public bool SourceInputsClosed => Zones.Count > 0 && Zones.All(x => x.SourceInputsClosed) && Diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
}
