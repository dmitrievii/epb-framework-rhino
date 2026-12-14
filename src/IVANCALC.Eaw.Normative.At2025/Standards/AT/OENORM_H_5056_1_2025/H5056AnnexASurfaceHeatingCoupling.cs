using IVANCALC.Eaw.Core.Calculation.HeatLosses;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5056_1;

public sealed record H5056AnnexAElementResult(
    ZoneId ZoneId,
    ElementId ElementId,
    string SurfaceHeatingTypeId,
    double DesignFlowTemperatureCelsius,
    double DesignReturnTemperatureCelsius,
    double NormalOutdoorTemperatureCelsius,
    double HeatingSetpointCelsius,
    double CorrectionFactor,
    double AppliedConductanceWattsPerKelvin,
    MonthlyValues<EnergyKWh> AdditionalTransmissionHeatTransfer,
    string SourceId);

public sealed record H5056AnnexAResult(
    MonthlyValues<EnergyKWh> AdditionalTransmissionHeatTransfer,
    IReadOnlyList<H5056AnnexAElementResult> Elements,
    bool SourceInputsClosed,
    string SourceNote);

public sealed record H5056AnnexAApplication(
    MonthlyHeatLossResult HeatTransfer,
    H5056AnnexAResult AnnexA,
    IReadOnlyList<Diagnostic> Diagnostics);

/// <summary>
/// ÖNORM H 5056-1:2025 Annex A.  For an explicitly associated opaque exterior element the ordinary
/// B 8110 transmission term UA(θi-θe) is multiplied by fFH=(θFH-θe)/(θi-θe), with θFH from A.2.
/// The algebraic factor is 1 + (0.5(θVL,ne+θRL,ne)-θi)/(θi-θNe).  No guessed association is made.
/// </summary>
public static class H5056AnnexASurfaceHeatingCoupling
{
    public const string ProfileId = "AT2025-H5056-ANNEX-A-SURFACE-HEATING-v1";

    /// <summary>ÖNORM H 5056-1:2025 Annex A Eq. (A.2).</summary>
    public static double EqA2EquivalentSurfaceTemperature(
        double indoorTemperatureCelsius,
        double outdoorTemperatureCelsius,
        double designFlowTemperatureCelsius,
        double designReturnTemperatureCelsius,
        double normalOutdoorTemperatureCelsius)
    {
        var denominator = indoorTemperatureCelsius - normalOutdoorTemperatureCelsius;
        if (!double.IsFinite(denominator) || Math.Abs(denominator) <= 1e-12)
            throw new ArgumentOutOfRangeException(nameof(normalOutdoorTemperatureCelsius), "EAW-H5056-ANNEXA-003: Eq. (A.2) requires θi-θNe != 0.");
        var meanDesign = 0.5 * (designFlowTemperatureCelsius + designReturnTemperatureCelsius);
        var thetaFh = indoorTemperatureCelsius
            + (meanDesign - indoorTemperatureCelsius) / denominator
            * (indoorTemperatureCelsius - outdoorTemperatureCelsius);
        if (!double.IsFinite(thetaFh))
            throw new InvalidOperationException("EAW-H5056-ANNEXA-004: Eq. (A.2) produced a non-finite θFH.");
        return thetaFh;
    }

    /// <summary>ÖNORM H 5056-1:2025 Annex A Eq. (A.1), using θFH from Eq. (A.2).</summary>
    public static double EqA1CorrectionFactor(
        double indoorTemperatureCelsius,
        double outdoorTemperatureCelsius,
        double designFlowTemperatureCelsius,
        double designReturnTemperatureCelsius,
        double normalOutdoorTemperatureCelsius)
    {
        var denominator = indoorTemperatureCelsius - outdoorTemperatureCelsius;
        if (!double.IsFinite(denominator) || Math.Abs(denominator) <= 1e-12)
            throw new ArgumentOutOfRangeException(nameof(outdoorTemperatureCelsius), "EAW-H5056-ANNEXA-007: Eq. (A.1) requires θi-θe != 0.");
        var thetaFh = EqA2EquivalentSurfaceTemperature(indoorTemperatureCelsius, outdoorTemperatureCelsius,
            designFlowTemperatureCelsius, designReturnTemperatureCelsius, normalOutdoorTemperatureCelsius);
        var factor = (thetaFh - outdoorTemperatureCelsius) / denominator;
        if (!double.IsFinite(factor) || factor <= 0.0)
            throw new InvalidOperationException($"EAW-H5056-ANNEXA-004: Eq. (A.1) produced invalid fFH={factor:R}.");
        return factor;
    }

    /// <summary>Algebraically reduced A.1/A.2 factor; invariant with monthly θe where A.2 uses the same θe.</summary>
    public static double ReducedCorrectionFactor(
        double indoorTemperatureCelsius,
        double designFlowTemperatureCelsius,
        double designReturnTemperatureCelsius,
        double normalOutdoorTemperatureCelsius)
    {
        var denominator = indoorTemperatureCelsius - normalOutdoorTemperatureCelsius;
        if (!double.IsFinite(denominator) || denominator <= 1e-12)
            throw new ArgumentOutOfRangeException(nameof(normalOutdoorTemperatureCelsius), "EAW-H5056-ANNEXA-003: Annex A requires θi-θNe > 0.");
        var meanDesign = 0.5 * (designFlowTemperatureCelsius + designReturnTemperatureCelsius);
        var factor = 1.0 + (meanDesign - indoorTemperatureCelsius) / denominator;
        if (!double.IsFinite(factor) || factor <= 0.0)
            throw new InvalidOperationException($"EAW-H5056-ANNEXA-004: reduced Annex-A factor is invalid: {factor:R}.");
        return factor;
    }

    public static H5056AnnexAApplication Apply(
        MonthlyHeatLossResult heatTransfer,
        TransmissionConductanceResult transmission,
        ClimateResult climate,
        IReadOnlyList<H5056HeatingDhwDefinition>? definitions)
    {
        ArgumentNullException.ThrowIfNull(heatTransfer);
        ArgumentNullException.ThrowIfNull(transmission);
        ArgumentNullException.ThrowIfNull(climate);
        var defs = definitions ?? Array.Empty<H5056HeatingDhwDefinition>();
        var associations = defs.SelectMany(d => d.SurfaceHeatingEnvelopeAssociations.Select(a => (Definition: d, Association: a))).ToArray();
        if (associations.Length == 0)
            return new H5056AnnexAApplication(heatTransfer,
                new H5056AnnexAResult(MonthlyValues<EnergyKWh>.Zero, Array.Empty<H5056AnnexAElementResult>(), true,
                    "ÖNORM H 5056-1:2025 Annex A not applicable: no surface-heating envelope associations are authored."),
                Array.Empty<Diagnostic>());

        var diagnostics = new List<Diagnostic>();
        var results = new List<H5056AnnexAElementResult>();
        var correctionsByZone = heatTransfer.Zones.ToDictionary(z => z.ZoneId, _ => new double[12]);
        var claimed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var pair in associations)
        {
            var d = pair.Definition;
            var a = pair.Association;
            var zone = heatTransfer.Zones.SingleOrDefault(z => z.ZoneId == a.ZoneId);
            if (zone is null)
            {
                diagnostics.Add(new Diagnostic("EAW-H5056-ANNEXA-001", DiagnosticSeverity.Error,
                    $"Annex-A association references unknown zone '{a.ZoneId.Value}'.", a.ZoneId.Value));
                continue;
            }

            var meta = H5056HeatingDhwCatalog.Metadata(d.Preset);
            var defaults = H5056NormativeDefaults.Resolve(meta);
            var flow = d.Overrides?.HeatingFlowTemperatureCelsius ?? defaults.HeatingFlowTemperatureCelsius;
            var ret = d.Overrides?.HeatingReturnTemperatureCelsius ?? defaults.HeatingReturnTemperatureCelsius;
            var thetaI = zone.HeatingSetpointCelsius;
            var thetaNe = climate.NormalOutdoorTemperatureCelsius;
            double factor;
            try
            {
                factor = ReducedCorrectionFactor(thetaI, flow, ret, thetaNe);
            }
            catch (Exception ex) when (ex is ArgumentOutOfRangeException or InvalidOperationException)
            {
                diagnostics.Add(new Diagnostic(ex.Message.StartsWith("EAW-H5056-ANNEXA-004", StringComparison.Ordinal)
                        ? "EAW-H5056-ANNEXA-004" : "EAW-H5056-ANNEXA-003", DiagnosticSeverity.Error,
                    $"Annex-A factor cannot be evaluated for zone '{a.ZoneId.Value}': {ex.Message}", a.ZoneId.Value));
                continue;
            }

            foreach (var id in a.BoundaryElementIds)
            {
                var key = $"{a.ZoneId.Value}\u001f{id}";
                if (!claimed.Add(key))
                {
                    diagnostics.Add(new Diagnostic("EAW-H5056-ANNEXA-005", DiagnosticSeverity.Error,
                        $"Boundary element '{id}' is assigned to surface heating more than once in zone '{a.ZoneId.Value}'.", a.ZoneId.Value));
                    continue;
                }
                var element = transmission.Elements.SingleOrDefault(e => e.ZoneId == a.ZoneId && e.ElementId.Value == id);
                if (element is null)
                {
                    diagnostics.Add(new Diagnostic("EAW-H5056-ANNEXA-006", DiagnosticSeverity.Error,
                        $"Annex-A boundary element '{id}' is not present in the B 8110 transmission ledger.", a.ZoneId.Value));
                    continue;
                }
                if (element.IsTransparent || !element.IncludedInExternalTransmission || element.BoundaryType != BoundaryType.OutdoorAir)
                {
                    diagnostics.Add(new Diagnostic("EAW-H5056-ANNEXA-002", DiagnosticSeverity.Error,
                        $"Annex-A source-exact coupling is limited to explicitly associated opaque OutdoorAir envelope elements; '{id}' is {element.BoundaryType}, transparent={element.IsTransparent}.", a.ZoneId.Value));
                    continue;
                }

                var monthly = new double[12];
                for (var m = 0; m < 12; m++)
                {
                    var deltaT = thetaI - zone.OutdoorTemperatureCelsius[m];
                    monthly[m] = element.CorrectedConductanceHeatingWattsPerKelvin * (factor - 1.0) * deltaT * zone.MonthDurationHours[m] / 1000.0;
                    correctionsByZone[a.ZoneId][m] += monthly[m];
                }
                results.Add(new H5056AnnexAElementResult(a.ZoneId, element.ElementId, a.SurfaceHeatingTypeId, flow, ret, thetaNe, thetaI,
                    factor, element.CorrectedConductanceHeatingWattsPerKelvin, new MonthlyValues<EnergyKWh>(monthly), a.SourceId));
            }
        }

        var adjustedZones = heatTransfer.Zones.Select(z =>
        {
            var c = correctionsByZone[z.ZoneId];
            var tr = Enumerable.Range(0, 12).Select(m => z.TransmissionHeatTransferHeating[m] + c[m]).ToArray();
            var total = Enumerable.Range(0, 12).Select(m => z.TotalHeatTransferHeating[m] + c[m]).ToArray();
            return z with
            {
                TransmissionHeatTransferHeating = new MonthlyValues<EnergyKWh>(tr),
                TotalHeatTransferHeating = new MonthlyValues<EnergyKWh>(total)
            };
        }).ToArray();

        var buildingCorrection = new double[12];
        foreach (var c in correctionsByZone.Values)
            for (var m = 0; m < 12; m++) buildingCorrection[m] += c[m];
        var buildingTr = Enumerable.Range(0, 12).Select(m => heatTransfer.TransmissionHeatTransferHeating[m] + buildingCorrection[m]).ToArray();
        var buildingTotal = Enumerable.Range(0, 12).Select(m => heatTransfer.TotalHeatTransferHeating[m] + buildingCorrection[m]).ToArray();
        var adjusted = heatTransfer with
        {
            TransmissionHeatTransferHeating = new MonthlyValues<EnergyKWh>(buildingTr),
            TotalHeatTransferHeating = new MonthlyValues<EnergyKWh>(buildingTotal),
            AnnualTransmissionHeatTransferHeatingKilowattHours = buildingTr.Sum(),
            AnnualTotalHeatTransferHeatingKilowattHours = buildingTotal.Sum(),
            Zones = adjustedZones
        };
        var sourceClosed = diagnostics.All(x => x.Severity != DiagnosticSeverity.Error);
        return new H5056AnnexAApplication(adjusted,
            new H5056AnnexAResult(new MonthlyValues<EnergyKWh>(buildingCorrection), results, sourceClosed,
                $"ÖNORM H 5056-1:2025 Annex A A.1-A.2; profile={ProfileId}; explicit opaque OutdoorAir association only."),
            diagnostics.OrderBy(x => x.Code, StringComparer.Ordinal).ToArray());
    }
}
