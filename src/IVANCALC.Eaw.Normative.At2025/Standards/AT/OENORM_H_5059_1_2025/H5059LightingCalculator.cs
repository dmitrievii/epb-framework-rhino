using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5059_1;

/// <summary>
/// ÖNORM H 5059-1:2025-10 fast-track / benchmark lighting calculator. All arithmetic remains
/// unrounded; H 5059-2 display rounding is applied only by reports/validation comparisons.
/// </summary>
public sealed class H5059LightingCalculator
{
    private const double FractionTolerance = 1e-9;

    public H5059LightingResult Calculate(
        EawProject project,
        IReadOnlyList<H5059LightingDefinition>? definitions,
        IUsageProfileService usageProfiles)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(usageProfiles);
        var input = (definitions ?? Array.Empty<H5059LightingDefinition>()).ToArray();
        var diagnostics = new List<Diagnostic>();
        var zoneResults = new List<H5059ZoneLightingResult>();

        var nonResidentialZones = project.UseZones
            .Where(z => z.ResolveUsageProfile(usageProfiles).Group == UsageProfileGroup.NonResidential)
            .ToArray();

        foreach (var definition in input)
        {
            if (!double.IsFinite(definition.AreaFraction) || definition.AreaFraction <= 0.0 || definition.AreaFraction > 1.0)
                diagnostics.Add(Error("EAW-H5059-DEF-001", "Lighting area fraction must be > 0 and <= 1.", definition.ZoneId));
            if (definition.SpecificConnectedLightingPowerWattsPerSquareMetre.HasValue &&
                (!double.IsFinite(definition.SpecificConnectedLightingPowerWattsPerSquareMetre.Value) ||
                 definition.SpecificConnectedLightingPowerWattsPerSquareMetre.Value <= 0.0))
                diagnostics.Add(Error("EAW-H5059-DEF-005", "Specific connected lighting power must be finite and > 0 W/m² when supplied.", definition.ZoneId));
            if (definition.Method == H5059LightingMethod.Declared)
                diagnostics.Add(Error("EAW-H5059-PRIORITY-001", "A declared BelEB is not a qualified normative method. Select H 5059 fast track/benchmark or complete EN 15193-1 method 1 with source evidence.", definition.ZoneId));
            if (definition.Method == H5059LightingMethod.DetailedEn15193Method1 && definition.DetailedEvidence is null)
                diagnostics.Add(Error("EAW-H5059-PRIORITY-002", "Detailed EN 15193-1 requires frozen Method-1 annual evidence; an hourly physical result alone is insufficient.", definition.ZoneId));
            if (!project.UseZones.Any(z => z.Id == definition.ZoneId))
                diagnostics.Add(Error("EAW-H5059-DEF-003", "Lighting definition references an unknown EAW zone.", definition.ZoneId));
        }
        if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error))
            return new H5059LightingResult(Array.Empty<H5059ZoneLightingResult>(), 0.0, diagnostics);

        foreach (var zone in nonResidentialZones)
        {
            var profile = zone.ResolveUsageProfile(usageProfiles);
            var zoneDefinitions = input.Where(x => x.ZoneId == zone.Id).ToArray();
            if (zoneDefinitions.Length == 0)
            {
                diagnostics.Add(Error("EAW-H5059-CALC-001", $"Non-residential zone '{zone.Name}' requires at least one EAW Lighting definition.", zone.Id));
                continue;
            }

            var fractionSum = zoneDefinitions.Sum(x => x.AreaFraction);
            if (Math.Abs(fractionSum - 1.0) > FractionTolerance)
            {
                diagnostics.Add(Error("EAW-H5059-CALC-002", $"Lighting area fractions for zone '{zone.Name}' must sum to 1.0; current sum is {fractionSum:0.########}.", zone.Id));
                continue;
            }

            if (zoneDefinitions.Any(x => x.Method != H5059LightingMethod.FastTrack) &&
                (zoneDefinitions.Length != 1 || Math.Abs(zoneDefinitions[0].AreaFraction - 1.0) > FractionTolerance))
            {
                diagnostics.Add(Error("EAW-H5059-CALC-006",
                    "Benchmark and Declared BelEB are whole-zone alternatives to the H 5059-1 fast-track procedure and cannot be mixed with partial-area lighting definitions.", zone.Id));
                continue;
            }

            if (zoneDefinitions.Any(x => x.Method == H5059LightingMethod.FastTrack) &&
                (!profile.MaintainedIlluminanceLux.HasValue ||
                 !profile.AnnualLightingHoursDay.HasValue ||
                 !profile.AnnualLightingHoursNight.HasValue))
            {
                diagnostics.Add(Error("EAW-H5059-CALC-003", $"Usage profile '{profile.Id.Value}' has no H 5059 lighting parameters in B 8110-5.", zone.Id));
                continue;
            }

            foreach(var d in zoneDefinitions.Where(x => x.Method == H5059LightingMethod.DetailedEn15193Method1))
            {
                var expectedGross=zone.ConditionedGrossFloorAreaSquareMetres;
                var actualGross=d.DetailedEvidence?.AustrianGrossFloorAreaSquareMetres;
                if (!actualGross.HasValue || Math.Abs(actualGross.Value-expectedGross)>1e-8*Math.Max(1,expectedGross))
                    diagnostics.Add(Error("EAW-H5059-PRIORITY-005", "EN detailed BGF does not match the Austrian project zone BGF; EN LENI area is not BGF.",zone.Id));
            }
            if (diagnostics.Any(x => x.Severity == DiagnosticSeverity.Error)) continue;
            var segments = new List<H5059LightingSegmentResult>();
            foreach (var definition in zoneDefinitions)
            {
                try { segments.Add(CalculateSegment(definition, profile)); }
                catch (Exception ex)
                {
                    diagnostics.Add(Error("EAW-H5059-CALC-004", ex.Message, zone.Id));
                }
            }
            if (segments.Count != zoneDefinitions.Length) continue;

            var belEb = segments.Sum(x => x.WeightedBelEbContributionKilowattHoursPerSquareMetreYear);
            var annualAbsolute = belEb * zone.ConditionedGrossFloorAreaSquareMetres;
            var annualDays = profile.MonthlyUsageDays.AnnualSum;
            if (annualDays <= 0.0)
            {
                diagnostics.Add(Error("EAW-H5059-CALC-005", $"Usage profile '{profile.Id.Value}' has zero annual usage days.", zone.Id));
                continue;
            }
            // EN 15193 Method 1 has an actually calculated monthly sequence. Do not
            // redistribute this detailed result using the H 5059 fast-track usage-day weights.
            var detailed = zoneDefinitions.SingleOrDefault(x => x.Method == H5059LightingMethod.DetailedEn15193Method1);
            var monthly = detailed?.DetailedEvidence?.MonthlyEnergyKilowattHours
                ?? new MonthlyValues<EnergyKWh>(profile.MonthlyUsageDays.ToArray()
                    .Select(days => annualAbsolute * days / annualDays));

            zoneResults.Add(new H5059ZoneLightingResult(
                zone.Id, profile.Id, zone.ConditionedGrossFloorAreaSquareMetres, belEb, annualAbsolute, monthly,
                segments));
        }

        foreach (var residential in project.UseZones.Where(z => z.ResolveUsageProfile(usageProfiles).Group == UsageProfileGroup.Residential))
        {
            if (input.Any(x => x.ZoneId == residential.Id))
                diagnostics.Add(new Diagnostic("EAW-H5059-DEF-004", DiagnosticSeverity.Warning,
                    $"Lighting definition for residential zone '{residential.Name}' is ignored; B 8110-6-1 equation (63) already includes residential lighting gains.", residential.Id.Value));
        }

        return new H5059LightingResult(zoneResults, zoneResults.Sum(x => x.AnnualLightingEnergyKilowattHours), diagnostics);
    }

    public H5059LightingSegmentResult CalculateSegment(H5059LightingDefinition definition, ResolvedUsageProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.Group != UsageProfileGroup.NonResidential)
            throw new InvalidOperationException("H 5059-1 fast-track lighting is used here only for non-residential EAW zones.");
        if (definition.Method == H5059LightingMethod.FastTrack &&
            (!profile.MaintainedIlluminanceLux.HasValue || !profile.AnnualLightingHoursDay.HasValue || !profile.AnnualLightingHoursNight.HasValue))
            throw new InvalidOperationException($"Usage profile '{profile.Id.Value}' does not contain the required B 8110-5 lighting parameters.");
        if (!double.IsFinite(definition.AreaFraction) || definition.AreaFraction <= 0.0 || definition.AreaFraction > 1.0)
            throw new ArgumentOutOfRangeException(nameof(definition.AreaFraction), "Area fraction must be > 0 and <= 1.");

        double? em = profile.MaintainedIlluminanceLux; // Not required by EN 15193 Method 1 or H 5059 benchmark.
        if (definition.Method == H5059LightingMethod.Benchmark)
        {
            var benchmark = H5059LightingCatalog.BenchmarkBelEb(profile.Id);
            return new H5059LightingSegmentResult(definition.ZoneId, definition.Method, definition.AreaFraction, em,
                null, null, null, null, null, null, null, null, benchmark, definition.AreaFraction * benchmark, definition.SourceId);
        }
        if (definition.Method == H5059LightingMethod.Declared)
            throw new InvalidOperationException("EAW-H5059-PRIORITY-001: Declared energy is not a normative route; supply complete EN 15193-1 Method-1 evidence.");
        if (definition.Method == H5059LightingMethod.DetailedEn15193Method1)
        {
            var detail = definition.DetailedEvidence
                ?? throw new InvalidOperationException("EAW-H5059-PRIORITY-002: Missing EN 15193-1 method-1 evidence.");
            var sourceIds = new[] {detail.SourceId, detail.NationalChoiceSourceId,detail.DaylightSourceId,
                detail.OccupancyControlSourceId,detail.StandbySourceId,detail.CalendarSourceId};
            if (!string.Equals(definition.SourceId,detail.SourceId,StringComparison.Ordinal) ||
                !detail.Method1EligibilityConfirmed || !detail.SoftwareQualityEvidencePass ||
                detail.CompleteCalendarHours != 8760 ||
                !string.Equals(detail.MethodId,"EN15193-METHOD1-HOURLY-PREPARED-FACTORS",StringComparison.Ordinal) ||
                sourceIds.Any(string.IsNullOrWhiteSpace) ||
                sourceIds.Any(x => x.Contains("RESEARCH", StringComparison.OrdinalIgnoreCase) ||
                                   x.Contains("UNVERIFIED",StringComparison.OrdinalIgnoreCase)) ||
                sourceIds.Any(x => !(x.StartsWith("MODEL:",StringComparison.Ordinal) ||
                                     x.StartsWith("NORM:",StringComparison.Ordinal))) ||
                detail.MonthlyEnergyKilowattHours is null ||
                detail.MonthlyEnergyKilowattHours.ToArray().Any(x => x<0) ||
                (detail.MonthlyEnergyKilowattHours is not null &&
                 Math.Abs(detail.MonthlyEnergyKilowattHours.AnnualSum-detail.AnnualLightingEnergyKilowattHours)>1e-7*Math.Max(1,detail.AnnualLightingEnergyKilowattHours)) ||
                !double.IsFinite(detail.AnnualLightingEnergyKilowattHours) || detail.AnnualLightingEnergyKilowattHours < 0 ||
                !double.IsFinite(detail.EnUsefulFloorAreaSquareMetres) || detail.EnUsefulFloorAreaSquareMetres <= 0 ||
                !double.IsFinite(detail.AustrianGrossFloorAreaSquareMetres) || detail.AustrianGrossFloorAreaSquareMetres <= 0 ||
                !double.IsFinite(detail.EnLeniKilowattHoursPerSquareMetreYear) || detail.EnLeniKilowattHoursPerSquareMetreYear < 0 ||
                Math.Abs(detail.AnnualLightingEnergyKilowattHours - detail.EnLeniKilowattHoursPerSquareMetreYear *
                    detail.EnUsefulFloorAreaSquareMetres) > 1e-7 * Math.Max(1,detail.AnnualLightingEnergyKilowattHours))
                throw new InvalidOperationException("EAW-H5059-PRIORITY-003: Invalid, incomplete or non-normative EN 15193-1 Method-1 annual evidence; LENI/area/calendar/method mismatch.");
            // H 5059 BelEB is normalized to Austrian BGF. EN 15193 LENI is normalized to useful area.
            // Never copy the EN LENI number into BelEB: transfer absolute annual energy instead.
            var detailedBelEb = detail.AnnualLightingEnergyKilowattHours / detail.AustrianGrossFloorAreaSquareMetres;
            return new H5059LightingSegmentResult(definition.ZoneId, definition.Method,
                definition.AreaFraction,em,null,null,null,null,null,null,null,null,detailedBelEb,
                detailedBelEb*definition.AreaFraction,detail.SourceId);
        }
        if (definition.Method != H5059LightingMethod.FastTrack)
            throw new InvalidOperationException("EAW-H5059-PRIORITY-004: Unsupported lighting normative route.");

        var etaLuminaire = H5059LightingCatalog.LuminaireEfficiency(definition.LuminaireType);
        var etaLamp = H5059LightingCatalog.LampLuminousEfficacy(definition.LampType);
        var pSpecific = definition.SpecificConnectedLightingPowerWattsPerSquareMetre
            ?? (em ?? throw new InvalidOperationException("Missing B8110-5 illuminance for FastTrack")) / (etaLamp * etaLuminaire); // Eq. (1), normalized by BGF, W/m². Declared design power may replace the default derivation.
        var fo = H5059LightingCatalog.OccupancyFactor(profile.Id, definition.OccupancyControl);
        var fd = H5059LightingCatalog.DaylightPartialUseFactor;
        var fc = H5059LightingCatalog.ConstantLightFactor(definition.ConstantLightSystem);
        var wpe = definition.EmergencyLighting ? H5059LightingCatalog.EmergencyLightingStandbyEnergyDensity : 0.0;

        // H 5059-2:2025 validation variants apply the Table 6 Wpc default also to the manually
        // switched variants. Following the published validation oracle therefore fixes Wpc=1.5
        // for the H 5059-1 fast-track/default route; arbitrary alternatives belong to EN 15193-1.
        var wpc = H5059LightingCatalog.AutomaticControlStandbyEnergyDensity;
        var belEb = fc * (pSpecific / 1000.0) * fo *
            ((profile.AnnualLightingHoursDay ?? throw new InvalidOperationException("Missing B8110-5 tBel,D")) * fd + (profile.AnnualLightingHoursNight ?? throw new InvalidOperationException("Missing B8110-5 tBel,N"))) + wpe + wpc;

        return new H5059LightingSegmentResult(definition.ZoneId, definition.Method, definition.AreaFraction, em,
            etaLuminaire, etaLamp, pSpecific, fo, fd, fc, wpe, wpc, belEb, definition.AreaFraction * belEb, definition.SourceId);
    }

    private static Diagnostic Error(string code, string message, ZoneId zoneId) =>
        new(code, DiagnosticSeverity.Error, message, zoneId.Value);
}
