using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.Geometry;
using IVANCALC.Eaw.Core.Calculation.Indicators;
using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5059_1;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>
/// H 5050-1 final-energy, primary-energy, CO2 and OIB requirement calculator. It never substitutes
/// an unmaterialized reference/allowable scenario with the current real scenario.
/// </summary>
public sealed class H5050FinalEnergyCalculator
{
    public H5050Result Calculate(
        EawProject project,
        BuildingGeometryResult geometry,
        MonthlyDemandResult buildingDemand,
        H5056HeatingDhwResult? heating,
        H5059LightingResult? lighting,
        H5050ExternalSystemEnergy? externalSystems = null,
        B8110EnergyIndicatorResult? indicators = null,
        IReadOnlyList<double>? monthlyUsageWeights = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(buildingDemand);

        var diagnostics = new List<Diagnostic>();
        var weights = monthlyUsageWeights?.ToArray() ?? new[] { 31d, 28d, 31d, 30d, 31d, 30d, 31d, 31d, 30d, 31d, 30d, 31d };
        var external = externalSystems ?? new H5050ExternalSystemEnergy();
        var ledger = H5050EnergyFlowFactory.Build(project, heating, lighting, external, weights, diagnostics);
        var area = Math.Max(1e-12, project.Building.ConditionedGrossFloorAreaSquareMetres);
        var scenarioKind = buildingDemand.ClimateBasis == ClimateBasis.Reference
            ? H5050ScenarioKind.RealReferenceClimate
            : H5050ScenarioKind.RealSiteClimate;

        var heatingMonthly = heating is null
            ? MonthlyValues<EnergyKWh>.Zero
            : H5050EquationKernel.Sum(heating.Zones.Select(x => x.HeatingEnergyDemandKilowattHours).ToArray());
        var coolingMonthly = external.CoolingFinalEnergy ?? MonthlyValues<EnergyKWh>.Zero;
        var lightingMonthly = lighting is null
            ? MonthlyValues<EnergyKWh>.Zero
            : H5050EquationKernel.Sum(lighting.Zones.Select(x => x.MonthlyLightingEnergyKilowattHours).ToArray());
        var baseElectricity = ResolveBaseElectricity(project, external, ledger);

        var complete = heating is not null && heating.CompleteHeatingEnergyDemandCalculated;
        if (heating is null)
        {
            complete = false;
            diagnostics.Add(new Diagnostic("EAW-H5050-UPSTREAM-H5056", DiagnosticSeverity.Warning,
                "H 5050 requires a complete H 5056 heating/DHW result. No H 5056 result is present."));
        }
        else if (!heating.CompleteHeatingEnergyDemandCalculated)
        {
            complete = false;
            diagnostics.Add(new Diagnostic("EAW-H5050-UPSTREAM-H5056-PARTIAL", DiagnosticSeverity.Warning,
                "The H 5056 branch executed but is not source-closed/numerically accepted; H 5050 indicators are therefore provisional."));
        }

        if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding)
        {
            if (buildingDemand.AnnualCoolingDemandKilowattHours > 0.0 && (!external.H5058FinalEnergyIntegrated || external.CoolingFinalEnergy is null))
            {
                complete = false;
                diagnostics.Add(new Diagnostic("EAW-H5050-UPSTREAM-COOLING", DiagnosticSeverity.Warning,
                    "The H 5058 cooling-final-energy stage is not closed for this scenario; cooling final energy is omitted or provisional."));
            }
            if (project.VentilationDefinitions.Any(x => x.Mode != VentilationMode.Natural) && !external.H5057FinalEnergyIntegrated)
            {
                complete = false;
                diagnostics.Add(new Diagnostic("EAW-H5050-UPSTREAM-RLT", DiagnosticSeverity.Warning,
                    "The H 5057 fan/RLT final-energy allocation stage is not closed for this scenario."));
            }
            if (external.HouseholdOrOperationalElectricity is null || !external.NwgBsbSourceClosed)
            {
                complete = false;
                diagnostics.Add(new Diagnostic("EAW-H5050-UPSTREAM-BSB", DiagnosticSeverity.Warning,
                    "The non-residential H 5050-1 equation-(4) BSB series is missing or its B 8110-5 source identity is not closed."));
            }
        }

        if (!ledger.PhotovoltaicAllocationSourceClosed)
        {
            complete = false;
            diagnostics.Add(new Diagnostic(
                "EAW-H5050-UPSTREAM-PV-SOURCE", DiagnosticSeverity.Warning,
                "The Phase-5.7 H 5056 §12 PV allocation executed, but its legal partition/cap source boundary is not closed; H 5050 indicators remain provisional."));
        }

        var scenarioInput = new H5050ScenarioInput(
            scenarioKind,
            ledger,
            heatingMonthly,
            coolingMonthly,
            lightingMonthly,
            baseElectricity,
            area,
            complete,
            complete
                ? "All applicable upstream final-energy series are source-closed."
                : "The H 5050 carrier equations executed, but one or more upstream/source-scenario inputs remain open.");
        var scenario = new H5050ScenarioCalculator().Calculate(scenarioInput);

        var requirements = BuildRequirements(project, geometry, scenario, heating, indicators, diagnostics);
        return new H5050Result(
            project.RegulatoryContext.BuildingCategory,
            area,
            geometry.CharacteristicLengthMetres,
            new[] { scenario },
            requirements,
            diagnostics.OrderBy(x => x.Code, StringComparer.Ordinal).ToArray(),
            H5050NormativeCoverage.IsSourceSurfaceClosed && scenario.IsComplete,
            H5050NormativeCoverage.IsNumericallyAccepted);
    }

    /// <summary>Calculates an already materialized six-scenario set without exposing any GH transport component.</summary>
    public H5050Result CalculateScenarioSet(
        BuildingCategory category,
        double characteristicLengthMetres,
        IReadOnlyList<H5050ScenarioInput> scenarios,
        IReadOnlyList<H5050RequirementResult>? requirements = null,
        Func<H5050EnergyCarrier, H5050ConversionFactorProfile>? factorResolver = null)
    {
        ArgumentNullException.ThrowIfNull(scenarios);
        if (scenarios.Count == 0) throw new ArgumentException("At least one H 5050 scenario is required.", nameof(scenarios));
        var duplicate = scenarios.GroupBy(x => x.Scenario).FirstOrDefault(x => x.Count() > 1);
        if (duplicate is not null) throw new ArgumentException($"Duplicate H 5050 scenario '{duplicate.Key}'.", nameof(scenarios));
        var results = scenarios.Select(x => new H5050ScenarioCalculator().Calculate(x, factorResolver)).ToArray();
        var area = scenarios[0].GrossFloorAreaSquareMetres;
        if (scenarios.Any(x => Math.Abs(x.GrossFloorAreaSquareMetres - area) > 1e-8))
            throw new ArgumentException("All H 5050 scenarios must use the same conditioned gross floor area (BGF).", nameof(scenarios));
        var completeSet = Enum.GetValues<H5050ScenarioKind>().All(kind => results.Any(x => x.Scenario == kind && x.IsComplete));
        return new H5050Result(category, area, characteristicLengthMetres, results,
            (requirements ?? Array.Empty<H5050RequirementResult>()).Select(r =>
                completeSet && H5050NormativeCoverage.IsSourceSurfaceClosed && H5050NormativeCoverage.IsNumericallyAccepted && r.NormativeLimitAvailable
                    ? r : r with { NormativeLimitAvailable = false, FinalEnergyCompliant = false, PrimaryEnergyCompliant = false, IsCompliant = false, Source = "PROVISIONAL LIMIT — no normative EEB/PEB admission. " + r.Source }).ToArray(), Array.Empty<Diagnostic>(),
            H5050NormativeCoverage.IsSourceSurfaceClosed && completeSet,
            H5050NormativeCoverage.IsNumericallyAccepted);
    }

    private static MonthlyValues<EnergyKWh> ResolveBaseElectricity(
        EawProject project,
        H5050ExternalSystemEnergy external,
        H5050EnergyCarrierLedger ledger)
    {
        if (external.HouseholdOrOperationalElectricity is not null)
            return external.HouseholdOrOperationalElectricity;
        var use = project.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding
            ? H5050EnergyUse.HouseholdElectricity
            : H5050EnergyUse.OperationalElectricity;
        var vectors = ledger.Flows.Where(x => !x.IsExport && x.Use == use).Select(x => x.EnergyKilowattHours).ToArray();
        return vectors.Length == 0 ? MonthlyValues<EnergyKWh>.Zero : H5050EquationKernel.Sum(vectors);
    }

    private static IReadOnlyList<H5050RequirementResult> BuildRequirements(
        EawProject project,
        BuildingGeometryResult geometry,
        H5050ScenarioResult actual,
        H5056HeatingDhwResult? heating,
        B8110EnergyIndicatorResult? indicators,
        List<Diagnostic> diagnostics)
    {
        var results = new List<H5050RequirementResult>();
        var area = Math.Max(1e-12, project.Building.ConditionedGrossFloorAreaSquareMetres);
        var actualHwb = indicators?.SpecificAnnualHeatingDemandKilowattHoursPerSquareMetre
            ?? heating?.Zones.Sum(x => x.UsefulSpaceHeatingDemandKilowattHours.AnnualSum) / area
            ?? 0.0;
        var externalCooling = indicators?.SpecificExternalCoolingDemandKilowattHoursPerCubicMetre ?? 0.0;
        var usefulDhwSpecific = heating?.PreBalance.AnnualUsefulDhwHeatDemandKilowattHours / area ?? 0.0;
        var actualHeatingEffort = actualHwb + usefulDhwSpecific <= 0.0
            ? 1.0
            : actual.HeatingDemandKilowattHoursPerSquareMetreYear / (actualHwb + usefulDhwSpecific);
        if (!double.IsFinite(actualHeatingEffort) || actualHeatingEffort <= 0.0) actualHeatingEffort = 1.0;

        var baseElectricitySpecific = actual.HouseholdOrOperationalElectricity.AnnualSum / area;
        var primaryToFinal = actual.FinalEnergyKilowattHoursPerSquareMetreYear <= 0.0
            ? 0.0
            : actual.PrimaryEnergyKilowattHoursPerSquareMetreYear / actual.FinalEnergyKilowattHoursPerSquareMetreYear;

        foreach (var measure in Enum.GetValues<OibBuildingMeasure>())
        foreach (var path in Enum.GetValues<OibCompliancePath>())
        {
            var allowableHwb = OibRl6_2025Requirements.AllowableReferenceHeatingDemand(
                project.RegulatoryContext.BuildingCategory, measure, path, geometry.CharacteristicLengthMetres);
            var allowableCooling = project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding
                ? OibRl6_2025Requirements.AllowableExternalCoolingDemand(measure)
                : 0.0;
            var allowableFinal = actualHeatingEffort * (allowableHwb + usefulDhwSpecific) + baseElectricitySpecific;
            if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding)
            {
                allowableFinal += OibRl6_2025Requirements.ReferenceCoolingEnergyRatio(OibReferenceCoolingType.Compression) *
                    allowableCooling * geometry.ConditionedGrossVolumeCubicMetres / area;
            }
            var allowablePrimary = primaryToFinal > 0.0 ? allowableFinal * primaryToFinal : 0.0;
            var hwbOk = actualHwb <= allowableHwb + 1e-9;
            var coolingOk = project.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding ||
                externalCooling <= allowableCooling + 1e-9;
            const bool finalOk = false;
            const bool primaryOk = false; // Single-state compatibility path cannot establish a reference allowance.
            results.Add(new H5050RequirementResult(
                measure,
                path,
                allowableHwb,
                allowableCooling,
                allowableFinal,
                allowablePrimary,
                hwbOk,
                coolingOk,
                finalOk,
                primaryOk,
                false,
                "PROVISIONAL LIMIT — single-state energy-effort approximation, not normative EEB/PEB. OIB-Richtlinie 6:2025 requires independently materialized reference states."));
        }

        {
            diagnostics.Add(new Diagnostic("EAW-H5050-COMPLIANCE-PROVISIONAL", DiagnosticSeverity.Warning,
                "OIB requirement rows are shown for transparency, but compliance is not asserted until the complete H 5050 scenario set and all upstream H 5056/H 5057/H 5058 inputs are source-closed."));
        }
        return results;
    }
}
