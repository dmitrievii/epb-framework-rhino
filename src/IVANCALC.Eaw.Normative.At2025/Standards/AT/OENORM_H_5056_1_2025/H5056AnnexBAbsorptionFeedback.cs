using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public sealed record H5056AnnexBZoneFeedbackResult(
    ZoneId ZoneId,
    MonthlyValues<EnergyKWh> H5058AbsorptionMachineHeat,
    MonthlyValues<EnergyKWh> HeatProvisionIncludingDistributionAndHeatExchanger,
    // Historical property names: these are total H + TW generation losses.
    MonthlyValues<EnergyKWh> BaselineHeatingGenerationLoss,
    MonthlyValues<EnergyKWh> HeatingGenerationLossWithAbsorptionProvision,
    MonthlyValues<EnergyKWh> CoolingAttributedIncrementalGenerationLoss,
    MonthlyValues<EnergyKWh> AdjustedAbsorptionHeatForCoolingDemand,
    bool SourceInputsClosed,
    string SourceNote);

public sealed record H5056AnnexBAbsorptionFeedbackResult(
    IReadOnlyList<H5056AnnexBZoneFeedbackResult> Zones,
    bool Applies,
    bool SourceInputsClosed,
    string InterpretationProfile,
    string SourceNote)
{
    public MonthlyValues<EnergyKWh> TotalAdditionalHeatProvision => Sum(Zones.Select(x => x.HeatProvisionIncludingDistributionAndHeatExchanger));
    public MonthlyValues<EnergyKWh> TotalIncrementalGenerationLoss => Sum(Zones.Select(x => x.CoolingAttributedIncrementalGenerationLoss));
    public MonthlyValues<EnergyKWh> TotalAdjustedAbsorptionHeat => Sum(Zones.Select(x => x.AdjustedAbsorptionHeatForCoolingDemand));

    private static MonthlyValues<EnergyKWh> Sum(IEnumerable<MonthlyValues<EnergyKWh>> xs)
    {
        var v = new double[12];
        foreach (var x in xs) for (var i = 0; i < 12; i++) v[i] += x[i];
        return new MonthlyValues<EnergyKWh>(v);
    }
}

public sealed record H5056AnnexBApplication(
    H5058CoolingResult Cooling,
    H5056AnnexBAbsorptionFeedbackResult Feedback,
    IReadOnlyList<Diagnostic> Diagnostics);

/// <summary>
/// H 5056-1:2025 Annex B cross-standard feedback for absorption chillers.
/// The H 5058 absorption-machine heat is first multiplied by 1.05. H 5056 generation losses are
/// then evaluated once without and once with this additional generation-only heat. Only the
/// generation-loss difference is attributed back to cooling.
/// </summary>
public static class H5056AnnexBAbsorptionFeedbackCalculator
{
    public const string InterpretationProfileId = "AT2025-H5056-ANNEX-B-ABSORPTION-TWO-PASS-v1";
    public const double DistributionAndHeatExchangerFactor = 1.05;

    public static (double HeatProvisionKilowattHours, double IncrementalGenerationLossKilowattHours, double AdjustedAbsorptionHeatKilowattHours) ComputeMonthlyFeedback(
        double absorptionMachineHeatKilowattHours,
        double baselineHeatingGenerationLossKilowattHours,
        double secondPassHeatingGenerationLossKilowattHours)
    {
        var provision = ThermalProvision(absorptionMachineHeatKilowattHours);
        if (!double.IsFinite(baselineHeatingGenerationLossKilowattHours) || baselineHeatingGenerationLossKilowattHours < 0.0)
            throw new ArgumentOutOfRangeException(nameof(baselineHeatingGenerationLossKilowattHours));
        if (!double.IsFinite(secondPassHeatingGenerationLossKilowattHours) || secondPassHeatingGenerationLossKilowattHours < 0.0)
            throw new ArgumentOutOfRangeException(nameof(secondPassHeatingGenerationLossKilowattHours));
        var delta = secondPassHeatingGenerationLossKilowattHours - baselineHeatingGenerationLossKilowattHours;
        if (delta < -1e-8)
            throw new InvalidOperationException($"EAW-H5056-ANNEXB-002: Annex B second-pass generation loss decreased by {-delta:R} kWh; negative cooling-attributed loss is not accepted.");
        var incremental = Math.Max(0.0, delta);
        return (provision, incremental, provision + incremental);
    }

    public static double ThermalProvision(double absorptionMachineHeatKilowattHours)
    {
        if (!double.IsFinite(absorptionMachineHeatKilowattHours) || absorptionMachineHeatKilowattHours < 0.0)
            throw new ArgumentOutOfRangeException(nameof(absorptionMachineHeatKilowattHours));
        double provision = absorptionMachineHeatKilowattHours * DistributionAndHeatExchangerFactor;
        if (!double.IsFinite(provision))
            throw new ArgumentOutOfRangeException(nameof(absorptionMachineHeatKilowattHours));
        return provision;
    }

    public static IReadOnlyDictionary<ZoneId, MonthlyValues<EnergyKWh>> BuildAdditionalGenerationHeat(H5058CoolingResult cooling)
    {
        ArgumentNullException.ThrowIfNull(cooling);
        var result = new Dictionary<ZoneId, MonthlyValues<EnergyKWh>>();
        foreach (var zone in cooling.Zones)
        {
            if (zone.Eq61To64?.InterpretationProfile.Contains(InterpretationProfileId, StringComparison.Ordinal) == true)
                throw new InvalidOperationException("EAW-H5056-ANNEXB-003: Annex B feedback cannot be applied twice.");
            var absorption = zone.Eq61To64?.MonthlyAbsorptionMachineHeat;
            if (absorption is null) continue;
            var provision = absorption.ToArray().Select(ThermalProvision).ToArray();
            if (provision.All(x => x == 0)) continue;
            result[zone.ZoneId] = new MonthlyValues<EnergyKWh>(provision);
        }
        return result;
    }

    /// <summary>Execute the coupled physical heat provision once, from the
    /// resolved cooling demand. The caller supplies the baseline and a replay
    /// of its own heating method with the same physical generator, thermal
    /// state, calendar and source inputs. The returned object contains only
    /// the increment assigned to cooling, not a second heating ledger.</summary>
    public static H5056AnnexBApplication? ExecuteCoupled(
        H5058CoolingResult cooling,
        Func<IReadOnlyDictionary<ZoneId,MonthlyValues<EnergyKWh>>,
            (H5056HeatingDhwResult Baseline,H5056HeatingDhwResult WithAdditional)> replay)
    {
        ArgumentNullException.ThrowIfNull(replay);
        var additional=BuildAdditionalGenerationHeat(cooling);
        if(additional.Count==0)return null;
        var (baseline,withAdditional)=replay(additional);
        return Apply(baseline,withAdditional,cooling);
    }

    public static void RequireSamePlant(H5056CoupledPlant.Inlets baseline,H5056CoupledPlant.Inlets additional,
        MonthlyValues<EnergyKWh> provision)
    {
        if(string.IsNullOrWhiteSpace(baseline.FixedHeatingOwner)||
           baseline.FixedHeatingOwner!=additional.FixedHeatingOwner||baseline.WaterOwner!=additional.WaterOwner||
           baseline.UnitWeight!=1||additional.UnitWeight!=1||baseline.TankId!=additional.TankId||
           baseline.CylinderCount!=additional.CylinderCount)
            throw new InvalidOperationException("Annex B replay changed the heat source, cylinder or service basis.");
        for(int m=0;m<12;m++)
        {
            var required=baseline.Heating[m]+provision[m];
            if(!double.IsFinite(required)||!double.IsFinite(additional.Heating[m])||
               !double.IsFinite(baseline.Dhw[m])||baseline.Dhw[m]!=additional.Dhw[m]||
               baseline.Heating[m]<0||baseline.Dhw[m]<0||provision[m]<0||
               Math.Abs(required-additional.Heating[m])>1e-8)
                throw new InvalidOperationException("Annex B requires exactly one additional generator load in month "+(m+1));
        }
    }

    public static H5056AnnexBApplication Apply(
        H5056HeatingDhwResult baseline,
        H5056HeatingDhwResult withAdditionalGenerationHeat,
        H5058CoolingResult cooling)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(withAdditionalGenerationHeat);
        ArgumentNullException.ThrowIfNull(cooling);

        var diagnostics = new List<Diagnostic>();
        var baseByZone = baseline.Zones.ToDictionary(x => x.ZoneId);
        var rerunByZone = withAdditionalGenerationHeat.Zones.ToDictionary(x => x.ZoneId);
        var feedback = new List<H5056AnnexBZoneFeedbackResult>();
        var adjustedZones = new List<H5058ZoneResult>(cooling.Zones.Count);

        foreach (var zone in cooling.Zones)
        {
            var ledger = zone.Eq61To64;
            if (ledger?.InterpretationProfile.Contains(InterpretationProfileId, StringComparison.Ordinal) == true)
                throw new InvalidOperationException("EAW-H5056-ANNEXB-003: Annex B feedback cannot be applied twice.");
            var absorption = ledger?.MonthlyAbsorptionMachineHeat;
            if (absorption is null || absorption.AnnualSum <= 1e-12)
            {
                adjustedZones.Add(zone);
                continue;
            }

            if (!baseByZone.TryGetValue(zone.ZoneId, out var b) || !rerunByZone.TryGetValue(zone.ZoneId, out var r))
            {
                diagnostics.Add(new Diagnostic("EAW-H5056-ANNEXB-001", DiagnosticSeverity.Error,
                    $"Annex B absorption feedback requires both baseline and second-pass H 5056 results for zone '{zone.ZoneId.Value}'.", zone.ZoneId.Value));
                adjustedZones.Add(zone with { SourceInputsClosed = false, CoverageNote = zone.CoverageNote + " Annex B feedback incomplete: H 5056 comparison result missing." });
                continue;
            }

            var provision = new double[12];
            var incremental = new double[12];
            var adjustedAbsorption = new double[12];
            // Combined generation is allocated to H and TW by service inlet fractions.
            // A change in that allocation is not an incremental generator loss.
            var baselineLoss = Add(b.Ledger.HeatingGenerationLosses, b.Ledger.DhwGenerationLosses);
            var rerunLoss = Add(r.Ledger.HeatingGenerationLosses, r.Ledger.DhwGenerationLosses);
            // Stage5F.1: independent two-pass arithmetic does not, by itself, establish
            // normative source closure. Preserve the existing fail-closed rule, but publish
            // the exact unmet upstream evidence instead of an opaque cooling flag.
            var missingEvidence = new List<string>();
            if (!b.CompleteHeatingEnergyDemandCalculated) missingEvidence.Add("BASELINE_H5056_SOURCE_OPEN");
            if (!r.CompleteHeatingEnergyDemandCalculated) missingEvidence.Add("RERUN_H5056_SOURCE_OPEN");
            if (!b.Readiness.ExecutionAllowed) missingEvidence.Add("BASELINE_EXECUTION_NOT_AUTHORIZED");
            if (!r.Readiness.ExecutionAllowed) missingEvidence.Add("RERUN_EXECUTION_NOT_AUTHORIZED");
            if (b.ExecutionProfileId != H5056ExecutionProfiles.ReconciledProduction.ProfileId)
                missingEvidence.Add("BASELINE_UNEXPECTED_EXECUTION_PROFILE");
            if (r.ExecutionProfileId != H5056ExecutionProfiles.ReconciledProduction.ProfileId)
                missingEvidence.Add("RERUN_UNEXPECTED_EXECUTION_PROFILE");
            var openFindings = b.Readiness.OpenFindings.Concat(r.Readiness.OpenFindings)
                .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var zoneClosed = missingEvidence.Count == 0;

            for (var m = 0; m < 12; m++)
            {
                try
                {
                    var month = ComputeMonthlyFeedback(Math.Max(0.0, absorption[m]), baselineLoss[m], rerunLoss[m]);
                    provision[m] = month.HeatProvisionKilowattHours;
                    incremental[m] = month.IncrementalGenerationLossKilowattHours;
                    adjustedAbsorption[m] = month.AdjustedAbsorptionHeatKilowattHours;
                }
                catch (InvalidOperationException ex)
                {
                    diagnostics.Add(new Diagnostic("EAW-H5056-ANNEXB-002", DiagnosticSeverity.Error,
                        $"{ex.Message} Zone '{zone.ZoneId.Value}', month {m + 1}.", zone.ZoneId.Value));
                    zoneClosed = false;
                    provision[m] = Math.Max(0.0, absorption[m]) * DistributionAndHeatExchangerFactor;
                    incremental[m] = 0.0;
                    adjustedAbsorption[m] = provision[m];
                }
            }

            var adjustedAbs = new MonthlyValues<EnergyKWh>(adjustedAbsorption);
            var newFinal = ReplaceAbsorptionInEq61(ledger!, adjustedAbs, zone.SourceInputsClosed && zoneClosed);
            var deltaFinal = Subtract(newFinal.MonthlyCoolingEnergyDemand, ledger!.MonthlyCoolingEnergyDemand);
            var newGenerationInput = Add(zone.GenerationInput, deltaFinal);
            var newCoolingFinal = Add(zone.CoolingFinalEnergy, deltaFinal);

            var result = new H5056AnnexBZoneFeedbackResult(
                zone.ZoneId,
                absorption,
                new MonthlyValues<EnergyKWh>(provision),
                baselineLoss,
                rerunLoss,
                new MonthlyValues<EnergyKWh>(incremental),
                adjustedAbs,
                zoneClosed,
                $"H 5056-1:2025 Annex B a)-c); factor={DistributionAndHeatExchangerFactor:R}; generation-loss delta calculated by two H 5056 passes; profile={InterpretationProfileId}; source-status={(zoneClosed ? "CLOSED" : "OPEN")}; blocking-inputs=[{string.Join(",", missingEvidence)}]; normative-open-findings=[{string.Join(",", openFindings)}].");
            feedback.Add(result);

            adjustedZones.Add(zone with
            {
                GenerationInput = newGenerationInput,
                CoolingFinalEnergy = newCoolingFinal,
                SourceInputsClosed = zone.SourceInputsClosed && zoneClosed,
                CoverageNote = zone.CoverageNote + $" Annex B two-pass absorption feedback applied ({InterpretationProfileId}); source-status={(zoneClosed ? "CLOSED" : "OPEN")}; blocking-inputs=[{string.Join(",", missingEvidence)}]; normative-open-findings=[{string.Join(",", openFindings)}].",
                Eq61To64 = newFinal
            });
        }

        var applies = feedback.Count > 0;
        var feedbackClosed = !applies || (feedback.All(x => x.SourceInputsClosed) && diagnostics.All(x => x.Severity != DiagnosticSeverity.Error));
        var adjusted = new H5058CoolingResult(
            adjustedZones,
            cooling.Diagnostics.Concat(diagnostics).OrderBy(x => x.Code, StringComparer.Ordinal).ToArray(),
            cooling.SourceSurfaceClosed && feedbackClosed,
            cooling.H5058_2NumericallyAccepted)
        {
            ExecutionProfileId = cooling.ExecutionProfileId,
            ResidentialFanOnly = cooling.ResidentialFanOnly
        };

        return new H5056AnnexBApplication(
            adjusted,
            new H5056AnnexBAbsorptionFeedbackResult(
                feedback,
                applies,
                feedbackClosed,
                InterpretationProfileId,
                applies
                    ? "H 5056-1:2025 Annex B two-pass generation-loss feedback applied to H 5058 absorption heat; only the incremental H 5056 generation loss is attributed to cooling."
                    : "No positive H 5058 absorption-machine heat; Annex B is not applicable."),
            diagnostics);
    }

    private static H5058Eq61To64FinalLedger ReplaceAbsorptionInEq61(H5058Eq61To64FinalLedger old, MonthlyValues<EnergyKWh> absorption, bool sourceClosed)
    {
        var q = new double[12];
        for (var m = 0; m < 12; m++)
            q[m] = old.MonthlyCompressionMachineElectricity[m] + absorption[m] + old.MonthlyHeatRejectionElectricity[m]
                + old.MonthlyRltPumpElectricity[m] + old.MonthlyStaticPumpElectricity[m] + old.MonthlyRoomFanElectricity[m]
                + old.MonthlyAirTransportCoolingElectricity[m] + old.MonthlyDistrictCoolingEnergy[m];
        var qv = new MonthlyValues<EnergyKWh>(q);
        var annual = qv.AnnualSum;
        var specific = old.ConditionedGrossFloorAreaSquareMetres > 0.0 ? annual / old.ConditionedGrossFloorAreaSquareMetres : 0.0;
        return old with
        {
            MonthlyAbsorptionMachineHeat = absorption,
            MonthlyCoolingEnergyDemand = qv,
            AnnualAbsorptionMachineHeatKilowattHours = absorption.AnnualSum,
            AnnualCoolingEnergyDemandKilowattHours = annual,
            SpecificAnnualCoolingEnergyDemandKilowattHoursPerSquareMetre = specific,
            AnnualCoolingTechnologyEnergyDemandKilowattHours = annual,
            SpecificAnnualCoolingTechnologyEnergyDemandKilowattHoursPerSquareMetre = specific,
            SourceInputsClosed = old.SourceInputsClosed && sourceClosed,
            InterpretationProfile = old.InterpretationProfile + "+" + InterpretationProfileId,
            SourceNote = old.SourceNote + " H 5056-1 Annex B: absorption heat replaced by 1.05Â·Q_C,Abs plus incremental H 5056 generation loss from the two-pass comparison."
        };
    }

    private static MonthlyValues<EnergyKWh> Add(MonthlyValues<EnergyKWh> a, MonthlyValues<EnergyKWh> b) =>
        new(Enumerable.Range(0, 12).Select(i => a[i] + b[i]));
    private static MonthlyValues<EnergyKWh> Subtract(MonthlyValues<EnergyKWh> a, MonthlyValues<EnergyKWh> b) =>
        new(Enumerable.Range(0, 12).Select(i => a[i] - b[i]));
}
