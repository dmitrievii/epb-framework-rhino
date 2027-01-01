using IVANCALC.Epb.Core.Performance;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Grasshopper.Kernel;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Calculation;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Preparation;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
using Gh = IVANCALC.Eaw.Grasshopper.Enums;

using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public sealed record EnergyAssessmentExecution(
    EawResult Result,
    Gh.CalculationStatus Status,
    EawDiagnostics Diagnostics,
    bool WasCacheHit)
{
    /// <summary>Optional external hourly-validation payload handle. Ordinary Result data remains unchanged.</summary>
    public EawHourlyTraceHandle? HourlyTrace { get; init; }
    public IVANCALC.Epb.Core.Performance.EpbPerformanceReport? PerformanceReport { get; init; }
    public Generation.PhysicalHourlyCalculationCoordinator.Execution? PhysicalResearch { get; init; }
    public EawReferenceCompatibleResult? ReferenceCompatible { get; init; }
    public EawHebStudyResult? HebStudy {get;init;}
}

/// <summary>
/// Phase 4.4 calculation and result runtime. Normative equations remain in the certified core;
/// this adapter materializes requests, executes the six-state graph and exposes immutable result views.
/// </summary>
public static class AustrianEnergyAssessmentCoordinator
{
    public const string CalculationProfileId = "AT2025-GH-PHASE4.4-COMPLETE-CALCULATION-v1";

    private static readonly IReadOnlySet<string> Implemented = new HashSet<string>(StringComparer.Ordinal)
    {
        "eaw.calculate.validate-model",
        "eaw.result.scenario-selector",
        "eaw.result.summary",
        "eaw.result.monthly",
        "eaw.result.carrier-ledger",
        "eaw.result.compliance",
        "eaw.result.comparison",
        "eaw.result.export",
    };

    public static IReadOnlySet<string> ImplementedContractIds => Implemented;

    public static bool TrySolve(string contractId, IGH_DataAccess da)
    {
        if (!Implemented.Contains(contractId)) return false;
        try
        {
            switch (contractId)
            {
                case "eaw.calculate.validate-model": SolveValidateModel(da); break;
                case "eaw.result.scenario-selector": SolveScenarioSelector(da); break;
                case "eaw.result.summary": SolveSummary(da); break;
                case "eaw.result.monthly": SolveMonthly(da); break;
                case "eaw.result.carrier-ledger": SolveCarrierLedger(da); break;
                case "eaw.result.compliance": SolveCompliance(da); break;
                case "eaw.result.comparison": SolveComparison(da); break;
                case "eaw.result.export": SolveExport(da); break;
                default: return false;
            }
        }
        catch (Exception ex)
        {
            EmitFailure(contractId, da, ex);
        }
        return true;
    }

    public static EnergyAssessmentExecution ExecuteComplete(
        EawModel model,
        CancellationToken cancellationToken = default,
        IProgress<EawCalculationProgress>? progress = null) =>
        EnergyAssessmentWorker.Execute(model, cancellationToken, progress);

    public static Task<EnergyAssessmentExecution> ExecuteCompleteAsync(
        EawModel model,
        CancellationToken cancellationToken = default,
        IProgress<EawCalculationProgress>? progress = null) =>
        EnergyAssessmentWorker.ExecuteAsync(model, cancellationToken, progress);

    public static void EmitCompleteResult(IGH_DataAccess da, EnergyAssessmentExecution execution)
    {
        if(execution.ReferenceCompatible is {} physical)
        {
            da.SetData(0,new EawResultGoo(execution.Result));
            da.SetData(1,execution.Result.Data?.CalculationProfileId=="REF9C-InstalledCatalogHEB-v1"?"INSTALLED CATALOG HEB · Partial (non-statutory)":execution.Result.Data?.Scenarios.Count==6?"INSTALLED PHYSICAL SIX STATES · Partial (non-statutory)":"INSTALLED PHYSICAL HEB · Partial (non-statutory)");
            da.SetData(2,new EawDiagnosticsGoo(execution.Diagnostics));
            da.SetData(7,physical);
            da.SetDataList(8,physical.MonthlyHebKilowattHours);
            da.SetData(9,physical.AnnualHebSpecific);
            return;
        }
        da.SetData(0, new EawResultGoo(execution.Result));
        var monthly=execution.Result.Data?.SixStateProduction;
        if(monthly?.EngineeringCalculationVerified==true && !monthly.AllSixSourceClosed &&
            execution.Result.Data!.Diagnostics.All(d=>!string.Equals(d.Severity,"Error",StringComparison.OrdinalIgnoreCase)))
        {
            var unmet=monthly.States.Where(s=>s.PublishedCoolingCoverage is {InPeriodShortfallKilowattHours:>1e-8})
                .Select(s=>H5050ProductionReporting.Label(s.Scenario)+" "+s.PublishedCoolingCoverage!.InPeriodShortfallKilowattHours.ToString("0.##")+" kWh");
            var detail=string.Join(", ",unmet);
            da.SetData(1,"MONTHLY · six engineering balances verified · statutory approval pending"+
                (detail.Length==0?"":" · unmet cooling "+detail));
        }
        else da.SetData(1, execution.Status.ToString());
        da.SetData(2, new EawDiagnosticsGoo(execution.Diagnostics));
    }

    public static EnergyAssessmentExecution InvalidModelExecution()
    {
        var diagnostics = EawDiagnosticsFactory.Build("EAW Complete Calculation", new[]
        {
            EawDiagnosticsFactory.Error("EAW-GH-CALC-000", "A valid EAW Model is required."),
        });
        var closure = new EawSourceClosureData(false, "InvalidModel", Array.Empty<EawModuleClosureData>(), Array.Empty<string>(), "No model was supplied.");
        var data = new EawCalculationResultData(
            EawGrasshopperRuntimeInfo.Release, string.Empty, EawFingerprint.Of(new { invalid = true, CalculationProfileId }),
            "Failed", DateTimeOffset.UtcNow, false, false, "Unknown", "Unknown",
            Array.Empty<EawScenarioResultData>(), closure, diagnostics.Entries, CalculationProfileId);
        return WrapExecution(data, Gh.CalculationStatus.Failed, diagnostics, false);
    }

    public static EnergyAssessmentExecution UnsupportedCalculationExecution(EawModel model, string message)
    {
        var diagnostics = EawDiagnosticsFactory.Build("EAW Complete Calculation", new[]
        {
            EawDiagnosticsFactory.Error("EAW-GH-CALC-MODEL-UNAVAILABLE", message),
        });
        var closure = new EawSourceClosureData(false, "UnavailableCalculationModel", Array.Empty<EawModuleClosureData>(), Array.Empty<string>(), message);
        var data = new EawCalculationResultData(
            EawGrasshopperRuntimeInfo.Release, model.ValueFingerprint, EawFingerprint.Of(new { model.ValueFingerprint, CalculationProfileId, unavailableCalculationModel = message }),
            "Failed", DateTimeOffset.UtcNow, false, false, model.ResolvedEpbModel is null ? "LegacyAT2025" : "GenericEPB", "UnavailableCalculationModel",
            Array.Empty<EawScenarioResultData>(), closure, diagnostics.Entries, CalculationProfileId)
        {
            Provenance = ReportHarmonization.Collect(model),
            ReportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
        };
        return WrapExecution(data, Gh.CalculationStatus.Failed, diagnostics, false);
    }

    public static EnergyAssessmentExecution UnsupportedAdaptiveExecution(EawModel model, string message)
    {
        var diagnostics = EawDiagnosticsFactory.Build("EAW Complete Calculation", new[]
        {
            EawDiagnosticsFactory.Error("EAW-GH-CALC-ADAPTIVE-UNSUPPORTED", message),
        });
        var closure = new EawSourceClosureData(false, "UnsupportedAdaptiveRoute", Array.Empty<EawModuleClosureData>(), Array.Empty<string>(), message);
        var data = new EawCalculationResultData(
            EawGrasshopperRuntimeInfo.Release, model.ValueFingerprint, EawFingerprint.Of(new { model.ValueFingerprint, CalculationProfileId, unsupportedAdaptive = message }),
            "Failed", DateTimeOffset.UtcNow, false, false, "LegacyAT2025", "UnsupportedAdaptiveRoute",
            Array.Empty<EawScenarioResultData>(), closure, diagnostics.Entries, CalculationProfileId)
        {
            Provenance = ReportHarmonization.Collect(model),
            ReportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
        };
        return WrapExecution(data, Gh.CalculationStatus.Failed, diagnostics, false);
    }

    public static EnergyAssessmentExecution UnsupportedMonthlyExecution(EawModel model, string message)
    {
        var diagnostics = EawDiagnosticsFactory.Build("EAW Complete Calculation", new[]
        {
            EawDiagnosticsFactory.Error("EAW-GH-CALC-MONTHLY-UNSUPPORTED", message),
        });
        var closure = new EawSourceClosureData(false, "UnsupportedMonthlyRoute", Array.Empty<EawModuleClosureData>(), Array.Empty<string>(), message);
        var data = new EawCalculationResultData(
            EawGrasshopperRuntimeInfo.Release, model.ValueFingerprint, EawFingerprint.Of(new { model.ValueFingerprint, CalculationProfileId, unsupportedMonthly = message }),
            "Failed", DateTimeOffset.UtcNow, false, false, model.ResolvedEpbModel is null ? "LegacyAT2025" : "GenericEPB", "UnsupportedMonthlyRoute",
            Array.Empty<EawScenarioResultData>(), closure, diagnostics.Entries, CalculationProfileId)
        {
            Provenance = ReportHarmonization.Collect(model),
            ReportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
        };
        return WrapExecution(data, Gh.CalculationStatus.Failed, diagnostics, false);
    }

    public static EnergyAssessmentExecution UnsupportedSolarExecution(EawModel model, string message)
    {
        var diagnostics = EawDiagnosticsFactory.Build("EAW Complete Calculation", new[]
        {
            EawDiagnosticsFactory.Error("EAW-GH-CALC-SOLAR-UNSUPPORTED", message),
        });
        var closure = new EawSourceClosureData(false, "UnsupportedSolarRoute", Array.Empty<EawModuleClosureData>(), Array.Empty<string>(), message);
        var data = new EawCalculationResultData(
            EawGrasshopperRuntimeInfo.Release, model.ValueFingerprint, EawFingerprint.Of(new { model.ValueFingerprint, CalculationProfileId, unsupportedSolar = message }),
            "Failed", DateTimeOffset.UtcNow, false, false, model.ResolvedEpbModel is null ? "LegacyAT2025" : "GenericEPB", "UnsupportedSolarRoute",
            Array.Empty<EawScenarioResultData>(), closure, diagnostics.Entries, CalculationProfileId)
        {
            Provenance = ReportHarmonization.Collect(model),
            ReportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
        };
        return WrapExecution(data, Gh.CalculationStatus.Failed, diagnostics, false);
    }

    public static EnergyAssessmentExecution NotRunExecution(EawModel model)
    {
        var validation = Validate(model);
        var diagnostics = EawDiagnosticsFactory.Build("EAW Complete Calculation", validation.Diagnostics.Entries.Concat(new[]
        {
            EawDiagnosticsFactory.Info("EAW-GH-CALC-001", "Run is false; the calculation graph was not executed."),
        }));
        var fingerprint = EawFingerprint.Of(new { model.ValueFingerprint, CalculationProfileId, notRun = true });
        var data = new EawCalculationResultData(
            EawGrasshopperRuntimeInfo.Release, model.ValueFingerprint, fingerprint,
            "NotRun", DateTimeOffset.UtcNow, false, false,
            model.CoreProject?.RegulatoryContext.BuildingCategory.ToString() ?? "Unknown",
            model.CoreProject?.RegulatoryContext.AssessmentType.ToString() ?? "Unknown",
            Array.Empty<EawScenarioResultData>(), validation.SourceClosure, diagnostics.Entries, CalculationProfileId)
        {
            Provenance = ReportHarmonization.Collect(model),
            ReportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
        };
        return WrapExecution(data, Gh.CalculationStatus.NotRun, diagnostics, false);
    }

    private static EnergyAssessmentExecution WrapExecution(EawCalculationResultData data, Gh.CalculationStatus status, EawDiagnostics diagnostics, bool cacheHit)
    {
        var value = new EawResult(
            $"{data.Status}: scenarios={data.Scenarios.Count}; complete={data.IsComplete}; cache={(cacheHit ? "HIT" : "MISS")}",
            data.CalculationFingerprint, false) { Data = data };
        return new EnergyAssessmentExecution(value, status, diagnostics, cacheHit);
    }

    public static EnergyAssessmentModelValidation Validate(EawModel model)
    {
        if (model.ResolvedEpbModel is not null) return BuildingEnergyCalculationCoordinator.Validate(model);
        var diagnostics = new List<EawDiagnosticEntry>();
        diagnostics.AddRange(model.AuthoringDiagnostics);
        if (model.IsPlaceholder)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-CALC-001", "The EAW Model is a placeholder."));
        if (model.CoreProject is null)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-CALC-002", "The EAW Model contains no core project."));

        if (model.RegulatoryPartitions.Count > 0)
        {
            foreach (var partition in model.RegulatoryPartitions)
            {
                var prepared = EawProjectPreparationService.Prepare(partition.Project);
                diagnostics.AddRange(prepared.Validation.Diagnostics.Select(x => PrefixPartitionDiagnostic(partition.PartitionId, EawDiagnosticsFactory.FromCore(x))));
                foreach (var zone in partition.Project.UseZones)
                {
                    if (zone.IsHeated && partition.HeatingDhwDefinitions.All(x => x.ZoneId != zone.Id) && model.SharedMonthlyPlan?.Emissions.Count(x=>x.Id==zone.Id)!=1 && model.IndependentMonthlyPlantGroups?.ServedZones().Count(z=>z==zone.Id)!=1)
                    {
                        if (ExplicitlyNotInstalled(model.Systems, zone.Id.Value, "Heating"))
                            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-CALC-006", $"[{partition.PartitionId}] Zone '{zone.Id.Value}' retains useful heating need while Heating is explicitly NOT_INSTALLED; no H 5056 delivered-system definition is required.", zone.Id.Value));
                        else
                            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-CALC-003", $"[{partition.PartitionId}] Heated zone '{zone.Id.Value}' has no H 5056 system assignment.", zone.Id.Value));
                    }
                    if (zone.IsCooled && partition.CoolingDefinitions.All(x => !x.ZoneIds.Contains(zone.Id)))
                        diagnostics.Add(model.MonthlyAssessment is not null && model.CoolingDefinitions.Count==0 && partition.CoolingDefinitions.Count==0 && !model.MonthlyAssessment.IncludeActualOnlyServices
                            ? EawDiagnosticsFactory.Info(DiagnosticCodes.HeatingDhwOnlyScope,$"[{partition.PartitionId}] Cooled zone '{zone.Id.Value}': only heating/DHW is evaluated; H 5058 and statutory assessment remain unavailable.")
                            : EawDiagnosticsFactory.Error("EAW-GH-CALC-004", $"[{partition.PartitionId}] Cooled zone '{zone.Id.Value}' has no H 5058 system assignment.", zone.Id.Value));
                }
                if (partition.BuildingCategory == BuildingCategory.NonResidentialBuilding && partition.LightingDefinitions.Count == 0)
                    diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-CALC-005", $"[{partition.PartitionId}] A non-residential regulatory partition requires an H 5059 lighting definition."));
            }
        }
        else if (model.CoreProject is { } project)
        {
            var prepared = EawProjectPreparationService.Prepare(project);
            diagnostics.AddRange(prepared.Validation.Diagnostics.Select(EawDiagnosticsFactory.FromCore));
            foreach (var zone in project.UseZones)
            {
                if (zone.IsHeated && model.HeatingDhwDefinitions.All(x => x.ZoneId != zone.Id) && model.SharedMonthlyPlan?.Emissions.Count(x=>x.Id==zone.Id)!=1 && model.IndependentMonthlyPlantGroups?.ServedZones().Count(z=>z==zone.Id)!=1)
                {
                    if (ExplicitlyNotInstalled(model.Systems, zone.Id.Value, "Heating"))
                        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-CALC-006", $"Zone '{zone.Id.Value}' retains useful heating need while Heating is explicitly NOT_INSTALLED; no H 5056 delivered-system definition is required.", zone.Id.Value));
                    else
                        diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-CALC-003", $"Heated zone '{zone.Id.Value}' has no H 5056 system assignment.", zone.Id.Value));
                }
                if (zone.IsCooled && model.CoolingDefinitions.All(x => !x.ZoneIds.Contains(zone.Id)))
                    diagnostics.Add(model.MonthlyAssessment is not null && model.CoolingDefinitions.Count==0
                        ? EawDiagnosticsFactory.Info(DiagnosticCodes.HeatingDhwOnlyScope,$"Cooled zone '{zone.Id.Value}': only heating/DHW is evaluated; H 5058 and statutory assessment remain unavailable.")
                        : EawDiagnosticsFactory.Error("EAW-GH-CALC-004", $"Cooled zone '{zone.Id.Value}' has no H 5058 system assignment."));
            }
            if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding && model.LightingDefinitions.Count == 0)
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-CALC-005", "A non-residential project requires an H 5059 lighting definition."));
        }

        var closure = BuildAuthoringClosure(model, diagnostics);
        var isValid = diagnostics.All(x => !IsError(x));
        return new EnergyAssessmentModelValidation(isValid, EawDiagnosticsFactory.Build("EAW Validate Model", diagnostics), closure);
    }

    private static bool ExplicitlyNotInstalled(EawBuildingSystems? systems, string zoneId, string service)
    {
        if (systems is null) return false;
        var zone = systems.ZoneSubsystemSelections.FirstOrDefault(x => string.Equals(x.ZoneId, zoneId, StringComparison.Ordinal));
        var selection = service switch
        {
            "Heating" => zone?.Heating,
            "Cooling" => zone?.Cooling,
            "Ventilation" => zone?.Ventilation,
            _ => null,
        };
        if (selection is not null) return selection.IsExplicitNotInstalled;
        var fallback = service switch
        {
            "Heating" => systems.TechnicalSystemSelections?.Heating,
            "Cooling" => systems.TechnicalSystemSelections?.Cooling,
            "Ventilation" => systems.TechnicalSystemSelections?.Ventilation,
            _ => null,
        };
        return fallback?.IsExplicitNotInstalled == true;
    }

    private static void SolveValidateModel(IGH_DataAccess da)
    {
        if (!EawDataAccess.Contract<EawModel>(da, 0, out var model))
            throw new ArgumentException("A valid EAW Model is required.");
        var validation = Validate(model);
        var closureValue = new EawSourceClosure(validation.SourceClosure.Note, EawFingerprint.Of(validation.SourceClosure), false)
        {
            Data = validation.SourceClosure,
        };
        da.SetData(0, validation.IsValid);
        da.SetData(1, new EawDiagnosticsGoo(validation.Diagnostics));
        da.SetData(2, new EawSourceClosureGoo(closureValue));
    }

    private static void SolveScenarioSelector(IGH_DataAccess da)
    {
        if (!EawDataAccess.Contract<EawResult>(da, 0, out var result) || result.Data is null)
            throw new ArgumentException("A calculated EAW Result is required.");
        var requested = EawDataAccess.EnumValue(da, 1, Gh.CalculationScenario.Real_SK);
        var id = requested.ToString();
        var kind=H5050ProductionReporting.Core(requested);
        var scenario = H5050ProductionReporting.Select(result.Data,kind);
        var diagnostics = new List<EawDiagnosticEntry>();
        if(result.Data.SixStateProduction?.States.SingleOrDefault(x=>x.Scenario==kind) is {} state)
            diagnostics.AddRange(state.Holds.Select(h=>EawDiagnosticsFactory.Warning("EAW-H5050-STATE-SCOPE",h,H5050ProductionReporting.Label(kind))));
        if (scenario is null)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-RESULT-001", $"Scenario '{id}' is not available in the result."));
        var value = scenario is null
            ? new EawScenarioResult($"Scenario {id} unavailable", EawFingerprint.Of(new { result.ValueFingerprint, id }), true)
            : new EawScenarioResult($"{id}: complete={scenario.IsComplete}; EEB={Specific(scenario, "EEB"):0.###} kWh/(m²a)", EawFingerprint.Of(scenario), false) { Data = scenario };
        da.SetData(0, new EawScenarioResultGoo(value));
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Scenario Selector", diagnostics)));
    }

    private static void SolveSummary(IGH_DataAccess da)
    {
        if (!EawDataAccess.Contract<EawScenarioResult>(da, 0, out var scenarioValue) || scenarioValue.Data is null)
            throw new ArgumentException("A valid EAW Scenario Result is required.");
        var s = scenarioValue.Data;
        double? pvGenerationAnnual = TryMetric(s,"PVGeneration",out var generation)?generation.Annual:null;
        double? pvSelfAnnual = TryMetric(s,"PVSelfConsumed",out var self)?self.Annual:null;
        double? electricDemandAnnual = TryMetric(s,"GridElectricityImport",out var grid)?pvSelfAnnual+grid.Annual:null;
        var summary = new EawResultSummaryData(
            s.ScenarioId,
            Specific(s, "HWB"), Specific(s, "KB"), Specific(s, "HEB"), Specific(s, "HTEB"),
            Specific(s, "KEB"), Specific(s, "KTEB"), Specific(s, "BelEB"), Specific(s, "BefEB"),
            Specific(s, "EEB"), Specific(s, "PEB"), Specific(s, "PEBnr"), Specific(s, "PEBr"),
            Specific(s, "CO2eq"), Specific(s, "PVExport"),
            Specific(s, "PVGeneration"), Specific(s, "PVSelfConsumed"), Specific(s, "PVTechnicalExport"), Specific(s, "GridElectricityImport"),
            pvGenerationAnnual > 1e-12 ? 100.0 * pvSelfAnnual / pvGenerationAnnual : null,
            electricDemandAnnual > 1e-12 ? 100.0 * pvSelfAnnual / electricDemandAnnual : null,
            Specific(s, "CO2eqTechnical"), s.AutomaticCompliance);
        var value = new EawResultSummary(
            $"{s.ScenarioId}: HWB={summary.Hwb:0.###}; KB={summary.Kb:0.###}; EEB={summary.Eeb:0.###}; compliant={summary.Compliant}",
            EawFingerprint.Of(summary), false) { Data = summary };
        da.SetData(0, new EawResultSummaryGoo(value));
        if(summary.Hwb is double v1)da.SetData(1,v1);
        if(summary.Kb is double v2)da.SetData(2,v2);
        if(summary.Heb is double v3)da.SetData(3,v3);
        if(summary.Hteb is double v4)da.SetData(4,v4);
        if(summary.Keb is double v5)da.SetData(5,v5);
        if(summary.Kteb is double v6)da.SetData(6,v6);
        if(summary.BelEb is double v7)da.SetData(7,v7);
        if(summary.BefEb is double v8)da.SetData(8,v8);
        if(summary.Eeb is double v9)da.SetData(9,v9);
        if(summary.Peb is double v10)da.SetData(10,v10);
        if(summary.PebNonRenewable is double v11)da.SetData(11,v11);
        if(summary.PebRenewable is double v12)da.SetData(12,v12);
        if(summary.Co2Equivalent is double v13)da.SetData(13,v13);
        if(summary.PvExport is double v14)da.SetData(14,v14);
        if(summary.PvGeneration is double v15)da.SetData(15,v15);
        if(summary.PvSelfConsumed is double v16)da.SetData(16,v16);
        if(summary.PvTechnicalExport is double v17)da.SetData(17,v17);
        if(summary.GridElectricityImport is double v18)da.SetData(18,v18);
        if(summary.PvSelfConsumptionPercent is double v19)da.SetData(19,v19);
        if(summary.PvSelfSufficiencyPercent is double v20)da.SetData(20,v20);
        if(summary.TechnicalCo2Equivalent is double v21)da.SetData(21,v21);
        da.SetData(22, summary.Compliant);
        da.SetData(23, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Result Summary", new[]{EawDiagnosticsFactory.Info("EAW-RESULT-SCOPE",s.CompletenessNote)})));
    }

    private static void SolveMonthly(IGH_DataAccess da)
    {
        if (!EawDataAccess.Contract<EawScenarioResult>(da, 0, out var scenarioValue) || scenarioValue.Data is null)
            throw new ArgumentException("A valid EAW Scenario Result is required.");
        var metricId = EawDataAccess.Text(da, 1, "HWB");
        var diagnostics = new List<EawDiagnosticEntry>();
        if (!TryMetric(scenarioValue.Data, metricId, out var metric))
        {
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MONTHLY-001",
                $"Unknown metric '{metricId}'. Available metrics: {string.Join(", ", scenarioValue.Data.Metrics.Keys.OrderBy(x => x, StringComparer.Ordinal))}."));
            da.SetData(0,new EawMonthlySeriesGoo(new EawMonthlySeries($"{metricId} unavailable",EawFingerprint.Of(new {scenarioValue.ValueFingerprint,metricId}),true)));
            da.SetData(4,new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Monthly Results",diagnostics)));
            return;
        }
        var data = new EawMonthlySeriesData(scenarioValue.Data.ScenarioId, metric.MetricId, metric.Values, metric.Unit);
        var value = new EawMonthlySeries($"{data.ScenarioId}/{data.MetricId}: annual={data.Annual:0.###} {data.Unit}", EawFingerprint.Of(data), diagnostics.Any(IsError)) { Data = data };
        da.SetData(0, new EawMonthlySeriesGoo(value));
        da.SetDataList(1, data.Values);
        da.SetData(2, data.Annual);
        da.SetData(3, data.Unit);
        da.SetData(4, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Monthly Results", diagnostics)));
    }

    private static void SolveCarrierLedger(IGH_DataAccess da)
    {
        if (!EawDataAccess.Contract<EawScenarioResult>(da, 0, out var scenarioValue) || scenarioValue.Data is null)
            throw new ArgumentException("A valid EAW Scenario Result is required.");
        var carrierRaw = EawDataAccess.Object(da, 1);
        var serviceRaw = EawDataAccess.Object(da, 2);
        var carrierFilter = ParseOptionalEnum<Gh.EnergyCarrier>(carrierRaw);
        var serviceFilter = ParseOptionalEnum<Gh.EnergyService>(serviceRaw);
        var rows = scenarioValue.Data.CarrierLedger
            .Where(x => !carrierFilter.HasValue || MatchesCarrier(x, carrierFilter.Value))
            .Where(x => !serviceFilter.HasValue || MatchesService(x, serviceFilter.Value))
            .OrderBy(x => x.Path, StringComparer.Ordinal)
            .ToArray();
        var data = new EawCarrierLedgerData(scenarioValue.Data.ScenarioId, rows);
        var value = new EawCarrierLedger($"{data.ScenarioId}: rows={rows.Length}; annual={rows.Sum(x => x.Annual):0.###} kWh", EawFingerprint.Of(data), false) { Data = data };
        da.SetData(0, new EawCarrierLedgerGoo(value));
        da.SetDataList(1, rows.Select(x => x.Values.ToArray()).ToArray());
        da.SetDataList(2, rows.Select(x => x.Path));
        da.SetData(3, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Carrier Ledger", Array.Empty<EawDiagnosticEntry>())));
    }

    private static void SolveCompliance(IGH_DataAccess da)
    {
        if (!EawDataAccess.Contract<EawResult>(da, 0, out var result) || result.Data is null)
            throw new ArgumentException("A calculated EAW Result is required.");
        var route = EawDataAccess.EnumValue(da, 1, Gh.RequirementRoute.Automatic);
        var diagnostics = new List<EawDiagnosticEntry>();
        var scenario = result.Data.SixStateProduction is not null
            ? H5050ProductionReporting.Select(result.Data,H5050ScenarioKind.RealReferenceClimate)
            : result.Data.Scenarios.FirstOrDefault(x => x.ScenarioId == Gh.CalculationScenario.Real_SK.ToString()) ?? result.Data.Scenarios.FirstOrDefault();
        var checks = scenario?.RequirementChecks ?? Array.Empty<EawRequirementCheckData>();
        var expectedNonResidential = string.Equals(result.Data.BuildingCategory, BuildingCategory.NonResidentialBuilding.ToString(), StringComparison.Ordinal);
        if (route == Gh.RequirementRoute.Residential && expectedNonResidential)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-COMP-010", "Residential requirement route was requested for a non-residential result; the computed AT2025 requirements are retained."));
        if (route == Gh.RequirementRoute.NonResidential && !expectedNonResidential)
            diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-COMP-011", "Non-residential requirement route was requested for a residential result; the computed AT2025 requirements are retained."));
        var requirement=result.Data.SixStateProduction?.RkRequirement;
        var requirementLines=new List<string>();
        if(result.Data.SixStateProduction is not null)
        {
            if(requirement is null) requirementLines.Add("Zul RK: independent requirement authority unavailable.");
            else requirementLines.Add($"Zul RK: HWB={H5050ProductionReporting.Format(requirement.AllowableHwb)}; EEB={H5050ProductionReporting.Format(requirement.AllowableEeb)}; PEB={H5050ProductionReporting.Format(requirement.AllowablePeb)}; engineering EEB={H5050ProductionReporting.Format(requirement.EngineeringAllowableEeb)}; engineering PEB={H5050ProductionReporting.Format(requirement.EngineeringAllowablePeb)}; normative limit available={requirement.NormativeLimitAvailable}; {requirement.Authority}");
            if(requirement?.NormativeLimitAvailable!=true)diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-H5050-REQUIREMENT-HOLD","No statutory RK requirement admission; comparison only."));
        }
        var data = new EawComplianceData(route.ToString(), checks.Any(x => x.IsCompliant) && (result.Data.SixStateProduction is null || requirement?.NormativeLimitAvailable==true), checks);
        var value = new EawComplianceResult($"{route}: compliant={data.IsCompliant}; checks={checks.Count}", EawFingerprint.Of(data), false) { Data = data };
        da.SetData(0, new EawComplianceResultGoo(value));
        da.SetData(1, data.IsCompliant);
        da.SetDataList(2, checks.Select(FormatRequirement).Concat(requirementLines));
        da.SetData(3, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Compliance", diagnostics)));
    }

    private static void SolveComparison(IGH_DataAccess da)
    {
        if (!EawDataAccess.Contract<EawResult>(da, 0, out var a) || a.Data is null)
            throw new ArgumentException("Result A is required.");
        if (!EawDataAccess.Contract<EawResult>(da, 1, out var b) || b.Data is null)
            throw new ArgumentException("Result B is required.");
        var scenarioId = EawDataAccess.EnumValue(da, 2, Gh.CalculationScenario.Real_SK).ToString();
        var scope = EawDataAccess.EnumValue(da, 3, Gh.ComparisonScope.Summary);
        var core=H5050ProductionReporting.Core(EawDataAccess.EnumValue(da, 2, Gh.CalculationScenario.Real_SK));
        var sa = H5050ProductionReporting.Select(a.Data,core)
            ?? throw new ArgumentException($"Result A has no scenario {scenarioId}.");
        var sb = H5050ProductionReporting.Select(b.Data,core)
            ?? throw new ArgumentException($"Result B has no scenario {scenarioId}.");
        var deltas = new SortedDictionary<string, double>(StringComparer.Ordinal);
        var lines = new List<string>();
        switch (scope)
        {
            case Gh.ComparisonScope.Summary:
            case Gh.ComparisonScope.MonthlyMetrics:
                foreach (var key in sa.Metrics.Keys.Intersect(sb.Metrics.Keys, StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal))
                {
                    var annual = sb.Metrics[key].Annual - sa.Metrics[key].Annual;
                    deltas[key] = annual;
                    var maxMonthly = sa.Metrics[key].Values.Zip(sb.Metrics[key].Values, (x, y) => Math.Abs(y - x)).DefaultIfEmpty().Max();
                    lines.Add($"{key}: Δannual={annual:0.######}; max|Δmonth|={maxMonthly:0.######} {sa.Metrics[key].Unit}");
                }
                break;
            case Gh.ComparisonScope.CarrierLedger:
                var paths = sa.CarrierLedger.Select(x => x.Path).Union(sb.CarrierLedger.Select(x => x.Path), StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal);
                foreach (var path in paths)
                {
                    var annual = sb.CarrierLedger.Where(x => x.Path == path).Sum(x => x.Annual) - sa.CarrierLedger.Where(x => x.Path == path).Sum(x => x.Annual);
                    deltas[path] = annual;
                    lines.Add($"{path}: Δannual={annual:0.######} kWh");
                }
                break;
            case Gh.ComparisonScope.Compliance:
                deltas["Compliance"] = Convert.ToInt32(sb.AutomaticCompliance, CultureInfo.InvariantCulture) - Convert.ToInt32(sa.AutomaticCompliance, CultureInfo.InvariantCulture);
                lines.Add($"Compliance: A={sa.AutomaticCompliance}; B={sb.AutomaticCompliance}");
                break;
        }
        var data = new EawComparisonData(scenarioId, scope.ToString(), deltas, lines);
        var value = new EawComparisonResult($"{scenarioId}/{scope}: entries={lines.Count}", EawFingerprint.Of(data), false) { Data = data };
        da.SetData(0, new EawComparisonResultGoo(value));
        da.SetDataList(1, lines);
        da.SetData(2, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Result Comparison", Array.Empty<EawDiagnosticEntry>())));
    }

    // The original frozen component keeps its positional contract. The V3.3 component
    // owns a separate GUID so it can display Model second without changing old wires.
    private static void SolveExport(IGH_DataAccess da) =>
        SolveExportCore(da, resultIndex: 0, modelIndex: 6, formatIndex: 1,
            pathIndex: 2, evidenceIndex: 3, runIndex: 4, traceIndex: 5);

    public static void TrySolveExportV2(IGH_DataAccess da)
    {
        try
        {
            SolveExportCore(da, resultIndex: 0, modelIndex: 1, formatIndex: 2,
                pathIndex: 3, evidenceIndex: 4, runIndex: 5, traceIndex: 6);
        }
        catch (Exception ex) { EmitFailure("eaw.result.export", da, ex); }
    }

    // V3.3R2: Result / Model / Trace are the first three inputs. All 10-slot
    // legacy and V2 components retain their GUIDs and original port positions.
    public static void TrySolveExportV3(IGH_DataAccess da)
    {
        try
        {
            SolveExportCore(da, resultIndex: 0, modelIndex: 1, formatIndex: 3,
                pathIndex: 4, evidenceIndex: 5, runIndex: 6, traceIndex: 2);
        }
        catch (Exception ex) { EmitFailure("eaw.result.export", da, ex); }
    }

    private static void SolveExportCore(IGH_DataAccess da, int resultIndex, int modelIndex,
        int formatIndex, int pathIndex, int evidenceIndex, int runIndex, int traceIndex)
    {
        if (!EawDataAccess.Contract<EawResult>(da, resultIndex, out var result) || result.Data is null)
            throw new ArgumentException("A calculated EAW Result is required.");
        var format = EawDataAccess.EnumValue(da, formatIndex, Gh.ExportFormat.ZipEvidenceBundle);
        var path = EawDataAccess.Text(da, pathIndex);
        var includeEvidence = EawDataAccess.Boolean(da, evidenceIndex, true);
        var run = EawDataAccess.Boolean(da, runIndex, false);
        var diagnostics = new List<EawDiagnosticEntry>();
        if (!run)
        {
            diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-EXPORT-000", "Run is false; no files were written."));
            da.SetDataList(0, Array.Empty<string>());
            da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Export", diagnostics)));
            return;
        }
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Export path is required when Run is true.");
        EawHourlyTraceHandle? trace = null;
        EawModel? model = null;
        if (EawDataAccess.Object(da, traceIndex) is { } rawTrace)
        {
            for (var i = 0; i < 5 && rawTrace is global::Grasshopper.Kernel.Types.IGH_Goo traceGoo; i++)
            {
                var next = traceGoo.ScriptVariable();
                if (next is null || ReferenceEquals(next, rawTrace)) break;
                rawTrace = next;
            }
            trace = rawTrace as EawHourlyTraceHandle ?? throw new ArgumentException("Validation Trace input must be a Calculate EawHourlyTraceHandle.");
        }
        if (EawDataAccess.Object(da, modelIndex) is { } rawModel)
        {
            for (var i = 0; i < 5 && rawModel is global::Grasshopper.Kernel.Types.IGH_Goo modelGoo; i++)
            {
                var next = modelGoo.ScriptVariable();
                if (next is null || ReferenceEquals(next, rawModel)) break;
                rawModel = next;
            }
            model = rawModel as EawModel ?? throw new ArgumentException("Model input must be a frozen EAW Model.");
        }
        var buildingId = EawDataAccess.Text(da, 7);
        var variantName = EawDataAccess.Text(da, 8);
        var includeVisualization = EawDataAccess.Boolean(da, 9, true);
        var files = EawResultExporter.Export(result.Data, format, path, includeEvidence, model, trace,
            buildingId, variantName, includeVisualization);
        da.SetDataList(0, files);
        da.SetData(1, new EawDiagnosticsGoo(EawDiagnosticsFactory.Build("EAW Export", diagnostics)));
    }

    private static EawSourceClosureData BuildAuthoringClosure(EawModel model, IReadOnlyList<EawDiagnosticEntry> diagnostics)
    {
        var h5056Readiness = model.HeatingDhwDefinitions
            .Select(x => H5056HeatingDhwCatalog.Metadata(x.Preset).Readiness)
            .ToArray();
        var h5056Level = h5056Readiness.Length == 0 ? H5056ClosureLevel.Blocked : h5056Readiness.Min(x => x.Level);
        var h5056ExecutionAllowed = h5056Readiness.Length > 0 && h5056Readiness.All(x => x.ExecutionAllowed);
        var h5056Closed = h5056Readiness.Length > 0 && h5056Readiness.All(x => x.NormativelyClosed);
        var h5056State = model.HeatingDhwDefinitions.Count == 0 ? "Open" : h5056ExecutionAllowed ? "RepairCandidate" : "Blocked";

        var modules = new List<EawModuleClosureData>
        {
            new("Authoring", diagnostics.Any(IsError) ? "Failed" : "Completed", !diagnostics.Any(IsError), "Typed project, geometry, profiles and system assignments."),
            new("H5056", h5056State, h5056Closed,
                $"Definitions={model.HeatingDhwDefinitions.Count}; minimum closure={h5056Level}; executionAllowed={h5056ExecutionAllowed}; Phase 5.3 conventional-generator hardening applied; full H 5056 equation chain not recertified.")
                { ClosureLevel = h5056Level.ToString() },
            new("H5057", model.RltDefinitions.Count > 0 ? "Configured" : "NotApplicableOrOpen", model.CoreProject?.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding || model.RltDefinitions.Count > 0, $"Definitions={model.RltDefinitions.Count}"),
            new("H5058", model.CoolingDefinitions.Count > 0 ? "Configured" : "NotApplicableOrOpen", model.CoreProject?.UseZones.All(x => !x.IsCooled) != false || model.CoolingDefinitions.Count > 0, $"Definitions={model.CoolingDefinitions.Count}"),
            new("H5059", model.LightingDefinitions.Count > 0 ? "Configured" : "NotApplicableOrOpen", model.CoreProject?.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding || model.LightingDefinitions.Count > 0, $"Definitions={model.LightingDefinitions.Count}"),
        };
        var profiles = new[]
        {
            "AT2025 production policies",
            H5056ExecutionProfiles.ReleaseContract.ContractId,
            "H5057 ReconciledProduction",
            "H5058 ReconciledProduction",
            H5050IntegratedGateProfile.ProductionProfileId,
        };
        var closed = modules.All(x => x.IsClosed) && !diagnostics.Any(IsError);
        return new EawSourceClosureData(closed, closed ? "SourceClosedForConfiguredProductionRoutes" : "SourceOpenOrInvalid", modules, profiles,
            closed ? "All configured authoring routes are normatively recertified." : "Phase 5.3 keeps unresolved H 5056 source-gap/reconciliation routes non-closed; remaining equation families are recertified in later Phase-5 stages.");
    }

    internal static EawSourceClosureData BuildCalculationClosure(EawOrchestrationResult outcome)
    {
        var modules = outcome.ModuleStatuses.Values
            .OrderBy(x => x.Module)
            .Select(x =>
            {
                if (x.Module == EawNormativeModule.H5056HeatingAndDhw && outcome.H5056HeatingDhw is { } h5056)
                {
                    var level = h5056.MinimumClosureLevel;
                    return new EawModuleClosureData(x.Module.ToString(), x.State.ToString(), h5056.NormativelyClosed,
                        $"{x.Detail}; Phase5 closure={level}; normativelyClosed={h5056.NormativelyClosed}") { ClosureLevel = level.ToString() };
                }
                return new EawModuleClosureData(x.Module.ToString(), x.State.ToString(), x.State == EawModuleExecutionState.Completed, x.Detail);
            })
            .ToArray();
        var profiles = new HashSet<string>(StringComparer.Ordinal)
        {
            H5050IntegratedGateProfile.ProductionProfileId,
        };
        if (outcome.H5056HeatingDhw is not null)
            foreach (var p in outcome.H5056HeatingDhw.Zones.Select(x => x.Readiness.ProfileId)) profiles.Add(p);
        if (outcome.H5057Rlt is not null) profiles.Add(outcome.H5057Rlt.ExecutionProfileId);
        if (outcome.H5058Cooling is not null) profiles.Add(outcome.H5058Cooling.ExecutionProfileId);
        if (outcome.H5050FinalEnergy is not null) profiles.Add(outcome.H5050FinalEnergy.ExecutionProfileId);
        var closed = outcome.H5050FinalEnergy is { Scenarios.Count: 6 } h5050 && h5050.Scenarios.All(x => x.IsComplete)
            && modules.Where(x => x.State != EawModuleExecutionState.Pending.ToString()).All(x => x.IsClosed);
        return new EawSourceClosureData(closed, closed ? "Complete" : "FailClosedOrPartial", modules, profiles.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            closed ? "All six H 5050 scenarios and normative module closures are complete." : "Calculation output may exist, but Phase 5 closure metadata prevents executed-yet-unrecertified H 5056 branches from being reported as source-closed.");
    }

    internal static EawCalculationResultData MaterializeResult(EawModel model, EawOrchestrationResult outcome, string calculationFingerprint, bool cacheHit)
    {
        var diagnostics = outcome.Diagnostics.Select(EawDiagnosticsFactory.FromCore).ToList();
        if (outcome.Exception is not null)
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-CALC-500", outcome.Exception.Message, path: outcome.Exception.GetType().Name));
        var closure = BuildCalculationClosure(outcome);
        if(model.CalculationClimateOverride is not null)
        {
            var bridgeModule=new EawModuleClosureData(
                "Climate-EPW-MonthlyBridge",
                outcome.Exception is null ? "OperationalClimateBridge" : "Failed",
                false,
                "Hourly EPW was aggregated to monthly AT climate quantities; this route is operational but non-certifying and does not replace the statutory AT Reference+Site climate pair.")
                { ClosureLevel = "TemporaryBridge" };
            closure=new EawSourceClosureData(
                false,
                outcome.Exception is null ? "OperationalClimateBridge" : "Failed",
                closure.Modules.Concat(new[]{bridgeModule}).ToArray(),
                closure.InterpretationProfiles.Concat(new[]{HourlyAtMonthlyBridgeRuntime.ClimateProfileId}).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal).ToArray(),
                "MONTHLY+EPW climate bridge: B 8110 monthly demand and H505x system results are calculated from the connected EPW-derived monthly climate, but statutory AT climate compliance is not claimed.");
        }
        var requirements = (outcome.H5050FinalEnergy?.Requirements ?? Array.Empty<H5050RequirementResult>()).Select(ToRequirement).ToArray();
        var assessment = model.CoreProject?.RegulatoryContext.AssessmentType ?? AssessmentType.NewBuilding;
        var measure = assessment == AssessmentType.MajorRenovation ? OibBuildingMeasure.MajorRenovation : OibBuildingMeasure.NewBuilding;
        var scenarios = (outcome.H5050FinalEnergy?.Scenarios ?? Array.Empty<H5050ScenarioResult>())
            .Select(x => ToScenario(x, requirements, measure, model.BatteryDefinitions))
            .ToArray();
        if(outcome.IndependentMonthlyPlantSettlement is {} independent && outcome.Exception is null)
        {
            var mapped=ToScenario(independent.Actual,Array.Empty<EawRequirementCheckData>(),measure);
            var allowed=new HashSet<string>(new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq","OperationalElectricity"},StringComparer.OrdinalIgnoreCase);
            var metrics=mapped.Metrics.Where(x=>allowed.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
            if(outcome.MonthlyDemand is {} demand)metrics["HWB"]=Metric("HWB",demand.HeatingDemand,"kWh");
            scenarios=new[]{mapped with{Metrics=metrics,IsComplete=false,AutomaticCompliance=false}};
        }
        if(outcome.SharedMonthlyHeb is {} shared && outcome.Exception is null)
        {
            var kind=outcome.Request.ClimateBasis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate;
            var metrics=new Dictionary<string,EawMetricSeriesData>(StringComparer.OrdinalIgnoreCase) { ["HEB"]=Metric("HEB",shared.Heb,"kWh") };
            if(outcome.MonthlyDemand is {} demand) metrics["HWB"]=Metric("HWB",demand.HeatingDemand,"kWh");
            if(outcome.SharedMonthlyComparison is {} comparison)
            {
                var mapped=ToScenario(comparison,Array.Empty<EawRequirementCheckData>(),measure);
                var admittedMetrics=new HashSet<string>(new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq","OperationalElectricity"},StringComparer.OrdinalIgnoreCase);
                var comparisonMetrics=mapped.Metrics.Where(x=>admittedMetrics.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
                foreach(var metric in metrics)comparisonMetrics[metric.Key]=metric.Value;
                scenarios=new[]{mapped with {Metrics=comparisonMetrics,AutomaticCompliance=false,IsComplete=false}};
            }
            else scenarios=new[]{new EawScenarioResultData(kind.ToString(),kind,false,"REF9L shared actual HEB only; national posting not admitted",outcome.Request.Project.Building.ConditionedGrossFloorAreaSquareMetres,metrics,Array.Empty<EawCarrierLedgerRowData>(),Array.Empty<EawRequirementCheckData>(),false,"REF9L-SharedMonthlyActual-v1")};
        }
        var complete = closure.IsClosed && scenarios.Length == 6 && scenarios.All(x => x.IsComplete) && diagnostics.All(x => !IsError(x));
        var thermal = outcome.MonthlyDemand is null ? null : AttachThermalMetadata(model, At2025ThermalBalanceBridge.FromMonthlyDemand(outcome.MonthlyDemand));
        var thermalSummary = thermal is null ? null : EpbThermalBalanceSummaryReader.Read(thermal);
        return new EawCalculationResultData(
            EawGrasshopperRuntimeInfo.Release,
            model.ValueFingerprint,
            calculationFingerprint,
            outcome.Exception is null ? (complete ? "Completed" : "Partial") : "Failed",
            DateTimeOffset.UtcNow,
            complete,
            cacheHit,
            model.CoreProject?.RegulatoryContext.BuildingCategory.ToString() ?? "Unknown",
            assessment.ToString(),
            scenarios,
            closure,
            diagnostics,
            outcome.SharedMonthlyComparison is not null ? "REF9M-SharedMonthlyComparison-v1" : outcome.SharedMonthlyHeb is not null ? "REF9L-SharedMonthlyActual-v1" : CalculationProfileId)
        {
            SystemPresetManifest = model.SystemPresetManifest,
            PhysicalAnalysis = MaterializePhysicalAnalysis(model, outcome),
            ThermalBalance = thermal,
            ThermalSummary = thermalSummary,
            UseOwnershipByZoneId = model.UseOwnershipByZoneId,
            Provenance = ReportHarmonization.Collect(model),
            ReportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
        };
    }

    /// <summary>Catalog-backed HEB-only states: do not manufacture a national carrier ledger.</summary>
    internal static EnergyAssessmentExecution MaterializeCatalogExecution(EawModel model,H5056InstalledCatalogMigration.Execution execution,string fingerprint)
    {
        var run=execution.ActualRun;
        var data=MaterializeResult(model,run,fingerprint,false);
        var profile=execution.Actual.ComparativeH5050 is null?"REF9C-InstalledCatalogHEB-v1":H5050CatalogComparisonEnergy.ProfileId;
        EawScenarioResultData Map(EawReferenceCompatibleResult r,H5050ScenarioKind kind,EawOrchestrationResult? stateRun=null)
        {
            var metrics=new Dictionary<string,EawMetricSeriesData>(StringComparer.OrdinalIgnoreCase) { ["HEB"]=new("HEB",r.MonthlyHebKilowattHours,"kWh") };
            if(stateRun?.MonthlyDemand is {} demand && stateRun.H5056HeatingDhw?.Zones.SingleOrDefault() is {} heating)
            {
                metrics["HWB"]=Metric("HWB",demand.HeatingDemand,"kWh");
                metrics["KB"]=Metric("KB",demand.CoolingDemand,"kWh");
                metrics["HTEB"]=Metric("HTEB",heating.HeatingTechnologyEnergyDemandKilowattHours,"kWh");
            }
            if(r.ComparativeH5050 is {} energy)
            {
                if(energy.IsComplete || energy.Scenario!=kind || !energy.HeatingEnergyDemand.ToArray().SequenceEqual(r.MonthlyHebKilowattHours))
                    throw new InvalidOperationException("REF9Q comparative receipt identity mismatch.");
                var measure=run.Request.Project.RegulatoryContext.AssessmentType==AssessmentType.MajorRenovation?OibBuildingMeasure.MajorRenovation:OibBuildingMeasure.NewBuilding;
                var mapped=ToScenario(energy,Array.Empty<EawRequirementCheckData>(),measure);
                foreach(var k in new[]{"EEB","PEB","PEBnr","PEBr","CO2eq","OperationalElectricity"})metrics[k]=mapped.Metrics[k];
                if(energy.LightingEnergyDemand.AnnualSum>0)metrics["BelEB"]=mapped.Metrics["BelEB"];
                if(energy.PhotovoltaicAllocation is not null)
                    foreach(var k in new[]{"PVExport","PVGrossSolG","PVGrossKomp","PVGrossOpt","PVGross","PVCoverable","PVNet","PVNetKomp"})metrics[k]=mapped.Metrics[k];
                if(r.State!=EawReferenceCompatibleState.Allowable && execution.DeclaredElectricalStorage is {} storage)
                {
                    metrics["BatteryUsableCapacity"]=new("BatteryUsableCapacity",Enumerable.Repeat(storage.UsableCapacityKilowattHours,12).ToArray(),"kWh");
                    metrics["BatteryMaximumChargePower"]=new("BatteryMaximumChargePower",Enumerable.Repeat(storage.MaximumChargePowerKilowatts,12).ToArray(),"kW");
                }
                return mapped with {Metrics=metrics};
            }
            return new(kind.ToString(),kind,false,"Catalog-backed HEB only; national posting not admitted",r.GrossFloorAreaSquareMetres,metrics,Array.Empty<EawCarrierLedgerRowData>(),Array.Empty<EawRequirementCheckData>(),false,profile);
        }
        var scenarios=execution.EnumerateStates().Select(x=>Map(x.Result,x.Kind,x.Run)).ToList();
        if(execution.OtherClimate is not null)
        {
            if(scenarios.Any(x=>!x.Metrics.ContainsKey("EEB")||x.IsComplete||x.AutomaticCompliance))throw new InvalidOperationException("REF11Q invalid independent comparative states");
            // A blocked equipment state can still expose its independently evaluated building balance.
            // Do not create a zero HEB, EEB or a carrier ledger for that state.
            if(execution.AllowableSiteThermalHold is {BuildingOnlyBoundary:{Count:12} building} thermal)
            {
                if(execution.AllowableSite is not null || scenarios.Any(x=>x.CoreScenario==H5050ScenarioKind.AllowableSiteClimate))
                    throw new InvalidOperationException("REF11S conflicting allowable site thermal and energy states");
                var metrics=new Dictionary<string,EawMetricSeriesData>(StringComparer.OrdinalIgnoreCase) {
                    ["HWB"]=new("HWB",building.Select(m=>m.UsefulHeatingKwh).ToArray(),"kWh"),
                    ["UsefulHeatingWithDhwRecovery"]=new("UsefulHeatingWithDhwRecovery",thermal.MonthlyUsefulHeatingKwh,"kWh")};
                var kind=H5050ScenarioKind.AllowableSiteClimate;
                scenarios.Add(new EawScenarioResultData(kind.ToString(),kind,false,"Building-only thermal result; equipment heating energy blocked by interval capacity. No HEB/EEB or compliance.",execution.Allowable.GrossFloorAreaSquareMetres,metrics,Array.Empty<EawCarrierLedgerRowData>(),Array.Empty<EawRequirementCheckData>(),false,profile));
            }
            scenarios=scenarios.OrderBy(x=>x.CoreScenario).ToList();
        }
        else if(execution.OtherActualOnly is not null)scenarios=scenarios.OrderBy(x=>x.CoreScenario).ToList();
        data=data with {Status="Partial",IsComplete=false,CalculationProfileId=profile,Scenarios=scenarios.ToArray(),ActualPairValidatedProduction=run.H5050FinalEnergy?.ActualPairValidatedProduction,SixStateProduction=run.SixStateProduction};
        var diagnostics=EawDiagnosticsFactory.Build("REF9C installed catalog HEB",data.Diagnostics);
        return WrapExecution(data,Gh.CalculationStatus.Completed,diagnostics,false) with {ReferenceCompatible=execution.Actual};
    }

    /// <summary>REF9: publish the calculated actual state in the ordinary Result contract.
    /// No national compliance, absent state, or uncalculated metric is synthesized.</summary>
    internal static EnergyAssessmentExecution MaterializeInstalledExecution(EawModel model,EawOrchestrationResult run,EawReferenceCompatibleResult receipt)
    {
        var actual=receipt.ComparativeH5050 ?? throw new InvalidOperationException("REF9 actual carrier receipt missing.");
        if(actual.IsComplete || receipt.StatutoryAdmission || run.H5050FinalEnergy is {} published &&
            (run.InstalledPhysicalActual!=receipt || published.SourceSurfaceClosed || published.H5050_2NumericallyAccepted ||
             published.Requirements.Any(r=>r.NormativeLimitAvailable || r.HeatingDemandCompliant || r.ExternalCoolingDemandCompliant ||
                 r.FinalEnergyCompliant || r.PrimaryEnergyCompliant || r.IsCompliant) ||
             !published.Scenarios.Contains(actual)))
            throw new InvalidOperationException("REF9 unexpected statutory posting.");
        var fingerprint=EawFingerprint.Of(new {model.ValueFingerprint,Profile="REF9-InstalledPhysicalActual-v1",run.Request.ClimateBasis});
        var data=MaterializeResult(model,run,fingerprint,false);
        var measure=model.CoreProject?.RegulatoryContext.AssessmentType==AssessmentType.MajorRenovation?OibBuildingMeasure.MajorRenovation:OibBuildingMeasure.NewBuilding;
        var scenario=ToScenario(actual,Array.Empty<EawRequirementCheckData>(),measure);
        var keys=new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq","OperationalElectricity"};
        var metrics=keys.ToDictionary(k=>k,k=>scenario.Metrics[k],StringComparer.OrdinalIgnoreCase);
        var demand=run.MonthlyDemand ?? throw new InvalidOperationException("REF9 monthly demand missing.");
        var heating=run.H5056HeatingDhw!.Zones.Single();
        metrics["HWB"]=Metric("HWB",demand.HeatingDemand,"kWh");
        metrics["KB"]=Metric("KB",demand.CoolingDemand,"kWh");
        metrics["HTEB"]=Metric("HTEB",heating.HeatingTechnologyEnergyDemandKilowattHours,"kWh");
        data=data with {Scenarios=new[]{scenario with {Metrics=metrics}},Status="Partial",IsComplete=false,CalculationProfileId="REF9-InstalledPhysicalActual-v1"};
        var diagnostics=EawDiagnosticsFactory.Build("REF9 Installed Physical Calculation",data.Diagnostics);
        return WrapExecution(data,Gh.CalculationStatus.Completed,diagnostics,false) with {ReferenceCompatible=receipt};
    }

    /// <summary>REF9B: expose six calculated carrier states without fabricating missing metrics.</summary>
    internal static EnergyAssessmentExecution MaterializeInstalledSixStateExecution(EawModel model,H5056InstalledPlantMigration.SixStateExecution execution)
    {
        var study=execution.Study;
        var run=execution.SelectedActualRun;
        var actual=study.States.Single(x=>x.State==EawReferenceCompatibleState.Actual && x.ClimateBasis==run.Request.ClimateBasis);
        var primary=MaterializeInstalledExecution(model,run,actual);
        var data=primary.Result.Data!;
        var selected=data.Scenarios.Single();
        var measure=run.Request.Project.RegulatoryContext.AssessmentType==AssessmentType.MajorRenovation?OibBuildingMeasure.MajorRenovation:OibBuildingMeasure.NewBuilding;
        var keys=new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq","OperationalElectricity"};
        var scenarios=study.States.Select(r=>
        {
            var state=r.ComparativeH5050??throw new InvalidOperationException("REF9B missing comparative carrier state.");
            if(state.IsComplete || r.StatutoryAdmission)throw new InvalidOperationException("REF9B unexpected statutory state.");
            var mapped=state.Scenario==selected.CoreScenario?selected:ToScenario(state,Array.Empty<EawRequirementCheckData>(),measure);
            var metrics=keys.ToDictionary(k=>k,k=>mapped.Metrics[k],StringComparer.OrdinalIgnoreCase);
            var thermal=execution.StateMetrics[state.Scenario];
            metrics["HWB"]=new EawMetricSeriesData("HWB",thermal.HeatingDemand,"kWh");
            metrics["KB"]=new EawMetricSeriesData("KB",thermal.CoolingDemand,"kWh");
            metrics["HTEB"]=new EawMetricSeriesData("HTEB",thermal.HeatingTechnologyEnergy,"kWh");
            return mapped with {Metrics=metrics};
        }).ToArray();
        var profile="REF9B-InstalledPhysicalSixState-v1";
        var notes=data.Diagnostics.Concat(new[]{EawDiagnosticsFactory.Info(DiagnosticCodes.ComparativeBenchmarkStates,$"Six independent installed-plant states; comparative benchmark={study.Benchmark}; HP rating policy={study.HeatPumpRatingPolicy}; no statutory admission.")}).ToArray();
        data=data with {Scenarios=scenarios,Diagnostics=notes,CalculationProfileId=profile,CalculationFingerprint=EawFingerprint.Of(new {model.ValueFingerprint,Profile=profile,study.Benchmark,study.HeatPumpRatingPolicy,run.Request.ClimateBasis})};
        var diagnostics=EawDiagnosticsFactory.Build("REF9B Installed Physical Six-State Calculation (comparative; "+study.Benchmark+")",data.Diagnostics);
        return WrapExecution(data,Gh.CalculationStatus.Completed,diagnostics,false) with {ReferenceCompatible=actual,HebStudy=study};
    }

    private static EpbThermalBalanceResult AttachThermalMetadata(EawModel model, EpbThermalBalanceResult thermal)
    {
        if (model.CoreProject is null) return thermal;
        var zoneById = model.CoreProject.UseZones.ToDictionary(x => x.Id.Value, StringComparer.Ordinal);
        var metadata = thermal.Zones.ToDictionary(
            z => z.ZoneId,
            z =>
            {
                if (!zoneById.TryGetValue(z.ZoneId, out var zone))
                    throw new InvalidOperationException($"Thermal result zone '{z.ZoneId}' is missing from the resolved project.");
                model.UseOwnershipByZoneId.TryGetValue(z.ZoneId, out var owner);
                var partition = model.RegulatoryPartitions.FirstOrDefault(p => p.ZoneIds.Contains(z.ZoneId, StringComparer.Ordinal));
                return new EpbThermalBalanceZoneMetadata(
                    z.ZoneId, zone.Name, owner?.UsageProfileId ?? zone.UsageProfileId.Value,
                    owner?.UsageGroup ?? partition?.UsageGroup ?? string.Empty,
                    owner?.RegulatoryPartitionId ?? partition?.PartitionId ?? string.Empty,
                    zone.ConditionedGrossFloorAreaSquareMetres);
            },
            StringComparer.Ordinal);
        var result = thermal with { ZoneMetadataByZoneId = metadata };
        result.Validate();
        return result;
    }

    private static EawPhysicalAnalysisData? MaterializePhysicalAnalysis(EawModel model, EawOrchestrationResult outcome)
    {
        if (outcome.EffectiveProject is null || outcome.Transmission is null || outcome.HeatTransfer is null ||
            outcome.MonthlyDemand is null || outcome.InternalGains is null || outcome.SolarGains is null)
            return null;

        var project = outcome.EffectiveProject;
        var demandByZone = outcome.MonthlyDemand.Zones.ToDictionary(x => x.ZoneId);
        var heatByZone = outcome.HeatTransfer.Zones.ToDictionary(x => x.ZoneId);
        var internalByZone = outcome.InternalGains.Zones.ToDictionary(x => x.ZoneId);
        var solarByZone = outcome.SolarGains.Zones.ToDictionary(x => x.ZoneId);
        var transmissionByZone = outcome.Transmission.Zones.ToDictionary(x => x.ZoneId);
        var opaqueById = project.OpaqueElements.ToDictionary(x => x.Id);

        var zoneRows = new List<EawZonePhysicalBalanceData>();
        foreach (var zone in project.UseZones.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
        {
            if (!demandByZone.TryGetValue(zone.Id, out var demand) || !heatByZone.TryGetValue(zone.Id, out var heat)) continue;
            internalByZone.TryGetValue(zone.Id, out var internalGains);
            solarByZone.TryGetValue(zone.Id, out var solarGains);
            transmissionByZone.TryGetValue(zone.Id, out var zoneTransmission);

            var contributions = outcome.Transmission.Elements.Where(x => x.ZoneId == zone.Id && x.IncludedInExternalTransmission).ToArray();
            double hWall = 0, hRoof = 0, hGround = 0, hFloor = 0, hWindow = 0, hOther = 0;
            double cWall = 0, cRoof = 0, cGround = 0, cFloor = 0, cWindow = 0, cOther = 0;
            foreach (var e in contributions)
            {
                if (e.IsTransparent)
                {
                    hWindow += e.CorrectedConductanceHeatingWattsPerKelvin;
                    cWindow += e.CorrectedConductanceCoolingWattsPerKelvin;
                    continue;
                }
                if (e.BoundaryType == BoundaryType.Ground)
                {
                    hGround += e.CorrectedConductanceHeatingWattsPerKelvin;
                    cGround += e.CorrectedConductanceCoolingWattsPerKelvin;
                    continue;
                }
                if (e.BoundaryType == BoundaryType.OutdoorAir && opaqueById.TryGetValue(e.ElementId, out var o))
                {
                    // Core envelope tilt is intentionally unsigned (0..90° from horizontal),
                    // so it cannot distinguish an upward roof from a downward exterior floor.
                    // Preserve the BuildingPhysics adapter's resolved semantic surface class
                    // instead of reconstructing role from tilt.
                    model.OpaqueSurfaceClasses.TryGetValue(e.ElementId.Value, out string? resolvedClass);
                    if (resolvedClass?.StartsWith("Roof", StringComparison.OrdinalIgnoreCase) == true)
                    { hRoof += e.CorrectedConductanceHeatingWattsPerKelvin; cRoof += e.CorrectedConductanceCoolingWattsPerKelvin; }
                    else if (resolvedClass?.StartsWith("Floor over outdoor", StringComparison.OrdinalIgnoreCase) == true)
                    { hFloor += e.CorrectedConductanceHeatingWattsPerKelvin; cFloor += e.CorrectedConductanceCoolingWattsPerKelvin; }
                    else if (resolvedClass?.Contains("wall", StringComparison.OrdinalIgnoreCase) == true)
                    { hWall += e.CorrectedConductanceHeatingWattsPerKelvin; cWall += e.CorrectedConductanceCoolingWattsPerKelvin; }
                    else
                    { hOther += e.CorrectedConductanceHeatingWattsPerKelvin; cOther += e.CorrectedConductanceCoolingWattsPerKelvin; }
                }
                else
                {
                    hOther += e.CorrectedConductanceHeatingWattsPerKelvin;
                    cOther += e.CorrectedConductanceCoolingWattsPerKelvin;
                }
            }

            var hBridge = zoneTransmission?.AllocatedThermalBridgeConductanceHeatingWattsPerKelvin ?? 0.0;
            var cBridge = zoneTransmission?.AllocatedThermalBridgeConductanceCoolingWattsPerKelvin ?? 0.0;
            var hTotal = zoneTransmission?.TotalTransmissionConductanceHeatingWattsPerKelvin ?? (hWall+hRoof+hGround+hFloor+hWindow+hOther+hBridge);
            var cTotal = zoneTransmission?.TotalTransmissionConductanceCoolingWattsPerKelvin ?? (cWall+cRoof+cGround+cFloor+cWindow+cOther+cBridge);
            var qTh = heat.TransmissionHeatTransferHeating.ToArray();
            var qTc = heat.TransmissionHeatTransferCooling.ToArray();

            // Phase 6.11 HF1: expose infiltration as a first-class physical heat-loss term.
            // The normative B 8110 result remains unchanged: we only decompose the already
            // calculated Q_V into ventilation-only and explicitly included infiltration.
            // In the ordinary natural-ventilation branch infiltration is embedded in the
            // prescribed natural air-change formulation and therefore cannot be separated
            // additively without double counting; in that state the explicit infiltration
            // series is kept at zero.
            var explicitInfiltrationIncluded = heat.VentilationMode is VentilationMode.Mechanical or VentilationMode.Mixed
                || heat.VentilationAggregationMethod.Contains("explicitly prescribed infiltration", StringComparison.OrdinalIgnoreCase);
            var qInfH = explicitInfiltrationIncluded ? heat.InfiltrationHeatTransferHeating.ToArray() : Zero12();
            var qInfC = explicitInfiltrationIncluded ? heat.InfiltrationHeatTransferCooling.ToArray() : Zero12();
            var qVentOnlyH = Subtract(heat.VentilationHeatTransferHeating.ToArray(), qInfH);
            var qVentOnlyC = Subtract(heat.VentilationHeatTransferCooling.ToArray(), qInfC);

            var ownership = model.UseOwnershipByZoneId.TryGetValue(zone.Id.Value, out var ownedUse) ? ownedUse : null;
            zoneRows.Add(new EawZonePhysicalBalanceData(
                zone.Id.Value, zone.Name, zone.ConditionedGrossFloorAreaSquareMetres, zone.ConditionedGrossVolumeCubicMetres,
                demand.HeatingDemand.ToArray(), demand.CoolingDemand.ToArray(),
                internalGains?.AdjustedInternalGainsHeating.ToArray() ?? Zero12(), internalGains?.AdjustedInternalGainsCooling.ToArray() ?? Zero12(),
                solarGains?.TotalSolarGainsHeating.ToArray() ?? Zero12(), solarGains?.TotalSolarGainsCooling.ToArray() ?? Zero12(),
                demand.HeatGainsHeating.ToArray(), demand.HeatGainsCooling.ToArray(),
                demand.UtilizationFactorHeating.ToArray(), demand.UtilizationFactorCooling.ToArray(), demand.CoolingCorrectionFactor.ToArray(),
                Split(qTh,hWall,hTotal), Split(qTh,hRoof,hTotal), Split(qTh,hGround,hTotal), Split(qTh,hFloor,hTotal), Split(qTh,hWindow,hTotal), Split(qTh,hOther,hTotal), Split(qTh,hBridge,hTotal), qVentOnlyH, qInfH,
                Split(qTc,cWall,cTotal), Split(qTc,cRoof,cTotal), Split(qTc,cGround,cTotal), Split(qTc,cFloor,cTotal), Split(qTc,cWindow,cTotal), Split(qTc,cOther,cTotal), Split(qTc,cBridge,cTotal), qVentOnlyC, qInfC)
            {
                UsageProfileId = ownership?.UsageProfileId ?? zone.UsageProfileId.Value,
                UsageGroup = ownership?.UsageGroup ?? string.Empty,
                RegulatoryPartitionId = ownership?.RegulatoryPartitionId ?? string.Empty,
            });
        }

        // Phase 6.4 visualization payload. This is diagnostic materialization only: no second
        // thermal calculation is performed. Transmission values are reconciled to the exact
        // zone transmission series using the already calculated corrected conductances; solar
        // values are read directly from the element-level B 8110 solar result.
        var transparentById = project.TransparentElements.ToDictionary(x => x.Id);
        var solarTransparentById = outcome.SolarGains.TransparentElements.ToDictionary(x => x.ElementId);
        var solarOpaqueById = outcome.SolarGains.OpaqueElements.ToDictionary(x => x.ElementId);
        var surfaceRows = new List<EawSurfacePhysicalBalanceData>();
        foreach (var e in outcome.Transmission.Elements
                     .Where(x => x.IncludedInExternalTransmission)
                     .OrderBy(x => x.ElementId.Value, StringComparer.Ordinal))
        {
            if (!heatByZone.TryGetValue(e.ZoneId, out var zoneHeat)) continue;
            transmissionByZone.TryGetValue(e.ZoneId, out var zt);
            var hTotal = zt?.TotalTransmissionConductanceHeatingWattsPerKelvin ?? 0.0;
            var cTotal = zt?.TotalTransmissionConductanceCoolingWattsPerKelvin ?? 0.0;
            var qH = Split(zoneHeat.TransmissionHeatTransferHeating.ToArray(), e.CorrectedConductanceHeatingWattsPerKelvin, hTotal);
            var qC = Split(zoneHeat.TransmissionHeatTransferCooling.ToArray(), e.CorrectedConductanceCoolingWattsPerKelvin, cTotal);

            string surfaceClass;
            double area;
            double azimuth;
            double tilt;
            double[] solarH = Zero12();
            double[] solarC = Zero12();
            if (e.IsTransparent && transparentById.TryGetValue(e.ElementId, out var w))
            {
                surfaceClass = "Window";
                area = w.GrossAreaSquareMetres;
                azimuth = w.AzimuthDegrees;
                tilt = w.TiltDegrees;
                if (solarTransparentById.TryGetValue(e.ElementId, out var sw))
                {
                    solarH = sw.SolarGainsHeating.ToArray();
                    solarC = sw.SolarGainsCooling.ToArray();
                }
            }
            else if (opaqueById.TryGetValue(e.ElementId, out var o))
            {
                area = o.AreaSquareMetres;
                azimuth = o.AzimuthDegrees;
                tilt = o.TiltDegrees;
                surfaceClass = o.BoundaryType == BoundaryType.Ground ? "Ground / foundation"
                    : o.BoundaryType != BoundaryType.OutdoorAir ? "Other opaque"
                    : model.OpaqueSurfaceClasses.TryGetValue(e.ElementId.Value, out string? resolvedClass) && !string.IsNullOrWhiteSpace(resolvedClass)
                        ? resolvedClass.StartsWith("Roof", StringComparison.OrdinalIgnoreCase) ? "Roof"
                        : resolvedClass.StartsWith("Floor over outdoor", StringComparison.OrdinalIgnoreCase) ? "Floor over outdoor"
                        : resolvedClass.Contains("wall", StringComparison.OrdinalIgnoreCase) ? "Wall"
                        : "Other opaque"
                    : "Other opaque";
                if (solarOpaqueById.TryGetValue(e.ElementId, out var so))
                    solarC = so.SolarGainsCooling.ToArray();
            }
            else
            {
                continue;
            }

            surfaceRows.Add(new EawSurfacePhysicalBalanceData(
                e.ElementId.Value, e.ZoneId.Value, surfaceClass, area, azimuth, tilt,
                qH, qC, solarH, solarC));
        }

        var directionDefs = new (string Label, double Az)[] { ("N",0),("NE",45),("E",90),("SE",135),("S",180),("SW",225),("W",270),("NW",315) };
        var buckets = directionDefs.ToDictionary(x => x.Label, x => new double[4], StringComparer.Ordinal);
        bool hasExactHorizontalUp = model.EnvelopeHorizontalUpAreaSquareMetres.HasValue;
        bool hasExactHorizontalDown = model.EnvelopeHorizontalDownAreaSquareMetres.HasValue;
        double horizontalUp = Math.Max(0.0, model.EnvelopeHorizontalUpAreaSquareMetres ?? 0.0);
        double horizontalDown = Math.Max(0.0, model.EnvelopeHorizontalDownAreaSquareMetres ?? 0.0);
        var contributionById = outcome.Transmission.Elements.ToDictionary(x => x.ElementId);
        void AddOrientation(ElementId id, double area, double azimuth, double tilt, bool transparent)
        {
            if (tilt <= 60.0) { if (!hasExactHorizontalUp) horizontalUp += area; return; }
            if (tilt >= 120.0) { if (!hasExactHorizontalDown) horizontalDown += area; return; }
            var az = ((azimuth % 360.0) + 360.0) % 360.0;
            var idx = (int)Math.Floor((az + 22.5) / 45.0) % 8;
            var key = directionDefs[idx].Label;
            var b = buckets[key];
            if (transparent) b[1] += area; else b[0] += area;
            if (contributionById.TryGetValue(id, out var tc))
            {
                if (transparent) b[3] += tc.CorrectedConductanceHeatingWattsPerKelvin;
                else b[2] += tc.CorrectedConductanceHeatingWattsPerKelvin;
            }
        }

        bool AddExactOrientationAreas(ElementId id, double totalElementArea, bool transparent)
        {
            if (!model.EnvelopeOrientationAreasM2ByElementId.TryGetValue(id.Value, out var exact) || exact.Count == 0)
                return false;

            double verticalArea = 0.0;
            foreach (var direction in directionDefs)
                if (exact.TryGetValue(direction.Label, out double a) && double.IsFinite(a) && a > 0.0)
                    verticalArea += a;

            if (!(verticalArea > 1.0e-12)) return true; // exact horizontal-only ownership
            contributionById.TryGetValue(id, out var tc);
            foreach (var direction in directionDefs)
            {
                if (!exact.TryGetValue(direction.Label, out double area) || !double.IsFinite(area) || !(area > 0.0))
                    continue;
                var b = buckets[direction.Label];
                if (transparent) b[1] += area; else b[0] += area;
                if (tc is not null && totalElementArea > 1.0e-12)
                {
                    double share = Math.Max(0.0, Math.Min(1.0, area / totalElementArea));
                    if (transparent) b[3] += tc.CorrectedConductanceHeatingWattsPerKelvin * share;
                    else b[2] += tc.CorrectedConductanceHeatingWattsPerKelvin * share;
                }
            }
            return true;
        }
        // The public core stores tilt unsigned in [0,90] degrees. The former rose still used a
        // legacy >=120° test for downward faces, and reconstructed wall/roof/floor roles from that
        // unsigned angle. Once BuildingCreator began preserving downward semantics separately this
        // made the rose progressively lose/misclassify geometry. Use the already resolved semantic
        // surface class instead; orientation values remain the exact per-element core values.
        foreach (var surface in surfaceRows)
        {
            var id = new ElementId(surface.SurfaceElementId);
            bool transparent = surface.SurfaceClass.Equals("Window", StringComparison.OrdinalIgnoreCase);

            // HOTFIX15: Stage-C retains BuildingCreator's exact local-normal area ownership.
            // Prefer it for every envelope element, including curved boundaries whose dominant
            // summary class may be "Other opaque". The former rose ignored those opaque areas
            // completely and then divided only by window area, producing false WWR=100% on a
            // cylinder. Exact N/NE/... areas also preserve the true compass distribution instead
            // of collapsing a curved element to one mean azimuth.
            if (AddExactOrientationAreas(id, surface.AreaSquareMetres, transparent))
                continue;

            if (surface.SurfaceClass.Equals("Roof", StringComparison.OrdinalIgnoreCase))
            {
                if (!hasExactHorizontalUp) horizontalUp += surface.AreaSquareMetres;
                continue;
            }
            if (surface.SurfaceClass.Equals("Floor over outdoor", StringComparison.OrdinalIgnoreCase))
            {
                if (!hasExactHorizontalDown) horizontalDown += surface.AreaSquareMetres;
                continue;
            }
            if (transparent)
            {
                AddOrientation(id, surface.AreaSquareMetres, surface.AzimuthDegrees, surface.TiltDegrees, true);
                continue;
            }
            if (surface.SurfaceClass.Equals("Wall", StringComparison.OrdinalIgnoreCase))
                AddOrientation(id, surface.AreaSquareMetres, surface.AzimuthDegrees, surface.TiltDegrees, false);
        }
        var orientation = directionDefs.Select(x => new EawOrientationBucketData(x.Label,x.Az,buckets[x.Label][0],buckets[x.Label][1],buckets[x.Label][2],buckets[x.Label][3])).ToArray();

        return new EawPhysicalAnalysisData(zoneRows, orientation, horizontalUp, horizontalDown,
            "Monthly opaque/window/bridge transmission is allocated from the exact zone transmission heat-transfer series in proportion to the corresponding B 8110 corrected conductances; the components reconcile to the exact zone transmission total.",
            "Conditioned-adjacent boundaries are excluded from the external B 8110 transmission balance. Their stable topology is retained for the ISO 52016 Annex-D coupled-zone route; no software-only setpoint-equivalence rejection is applied.")
        {
            Surfaces = surfaceRows,
        };
    }

    private static double[] Split(IReadOnlyList<double> total, double conductance, double totalConductance)
    {
        if (!(totalConductance > 0.0) || !(conductance > 0.0)) return Zero12();
        var f = conductance / totalConductance;
        return total.Select(x => x * f).ToArray();
    }

    private static double[] Subtract(IReadOnlyList<double> total, IReadOnlyList<double> part)
    {
        var result = new double[12];
        for (var i = 0; i < 12; i++)
            result[i] = (i < total.Count ? total[i] : 0.0) - (i < part.Count ? part[i] : 0.0);
        return result;
    }

    private static double[] Zero12() => new double[12];

    internal static EawScenarioResultData ToScenario(
        H5050ScenarioResult scenario,
        IReadOnlyList<EawRequirementCheckData> requirements,
        OibBuildingMeasure measure,
        IReadOnlyList<EawBatteryData>? batteries = null)
    {
        var area = scenario.GrossFloorAreaSquareMetres;
        var building = scenario.BuildingDemandState;
        var technical = scenario.TechnicalEnergyState;
        var metrics = new Dictionary<string, EawMetricSeriesData>(StringComparer.OrdinalIgnoreCase)
        {
            ["HWB"] = Metric("HWB", building?.RawHeatingDemand ?? MonthlyValues<EnergyKWh>.Zero, "kWh"),
            ["KB"] = Metric("KB", building?.RawCoolingDemand ?? MonthlyValues<EnergyKWh>.Zero, "kWh"),
            ["HEB"] = Metric("HEB", technical?.HeatingEnergyDemand ?? scenario.HeatingEnergyDemand, "kWh"),
            ["HTEB"] = Metric("HTEB", technical?.HeatingTechnologyEnergyDemand ?? scenario.HeatingEnergyDemand, "kWh"),
            ["KEB"] = Metric("KEB", technical?.CoolingEnergyDemand ?? scenario.CoolingEnergyDemand, "kWh"),
            ["KTEB"] = Metric("KTEB", technical?.CoolingTechnologyEnergyDemand ?? scenario.CoolingEnergyDemand, "kWh"),
            ["BelEB"] = Metric("BelEB", technical?.LightingEnergyDemand ?? scenario.LightingEnergyDemand, "kWh"),
            ["BefEB"] = Metric("BefEB", technical?.HumidificationEnergyDemand ?? MonthlyValues<EnergyKWh>.Zero, "kWh"),
            ["EEB"] = Metric("EEB", scenario.FinalEnergyDemand, "kWh"),
            ["PEB"] = Metric("PEB", scenario.PrimaryEnergyDemand, "kWh"),
            ["PEBnr"] = Metric("PEBnr", scenario.PrimaryEnergyNonRenewable, "kWh"),
            ["PEBr"] = Metric("PEBr", scenario.PrimaryEnergyRenewable, "kWh"),
            ["CO2eq"] = Metric("CO2eq", scenario.CarbonDioxideEquivalentKilograms, "kg"),
            ["PVExport"] = Metric("PVExport", scenario.PhotovoltaicExport, "kWh"),
            ["EEB_Komp"] = Metric("EEB_Komp", scenario.CompensationOnlyFinalEnergyDemand, "kWh"),
            ["PEB_Komp"] = Metric("PEB_Komp", scenario.CompensationOnlyPrimaryEnergyDemand, "kWh"),
            ["OperationalElectricity"] = Metric("OperationalElectricity", scenario.HouseholdOrOperationalElectricity, "kWh"),
        };
        foreach (var flow in scenario.SystemFlowMetrics)
            metrics[flow.Key] = Metric(flow.Key, flow.Value, "kWh");
        if (scenario.OnSiteElectricityAllocation is { } onSite)
        {
            metrics["PVGeneration"] = Metric("PVGeneration", onSite.PhotovoltaicGrossGeneration, "kWh");
            metrics["GridElectricityImport"] = Metric("GridElectricityImport", scenario.TechnicalGridElectricityImport, "kWh");
            metrics["CO2eqTechnical"] = Metric("CO2eqTechnical", scenario.TechnicalOperationalCarbonDioxideEquivalentKilograms, "kg");
            if (scenario.PhotovoltaicTechnicalExport is { } pvTechnicalExport)
                metrics["PVTechnicalExport"] = Metric("PVTechnicalExport", pvTechnicalExport, "kWh");
            if (scenario.PhotovoltaicTechnicalSelfUse is { } pvSelfUse)
            {
                metrics["PVSelfConsumed"] = Metric("PVSelfConsumed", pvSelfUse, "kWh");
                metrics["PVSelfConsumptionRate"] = new EawMetricSeriesData("PVSelfConsumptionRate",
                    Enumerable.Range(0,12).Select(i => onSite.PhotovoltaicGrossGeneration[i] > 1e-12 ? 100.0 * pvSelfUse[i] / onSite.PhotovoltaicGrossGeneration[i] : 0.0).ToArray(), "%");
                metrics["PVSelfSufficiencyRate"] = new EawMetricSeriesData("PVSelfSufficiencyRate",
                    Enumerable.Range(0,12).Select(i => onSite.BuildingElectricityDemand[i] > 1e-12 ? 100.0 * pvSelfUse[i] / onSite.BuildingElectricityDemand[i] : 0.0).ToArray(), "%");
            }
        }
        var battery = batteries?.FirstOrDefault();
        // Keep the battery result/chart contract stable even when the quick workflow declares no
        // storage. Capacity, charge, discharge and losses are explicitly zero until a source-closed
        // sub-monthly dispatch exists. A manually authored battery may expose its declared capacity,
        // but it still receives no invented monthly energy benefit.
        metrics["BatteryUsableCapacity"] = new EawMetricSeriesData("BatteryUsableCapacity",
            Enumerable.Repeat(battery?.UsableCapacityKilowattHours ?? 0.0, 12).ToArray(), "kWh");
        metrics["BatteryChargeTechnical"] = new EawMetricSeriesData("BatteryChargeTechnical", new double[12], "kWh");
        metrics["BatteryDischargeTechnical"] = new EawMetricSeriesData("BatteryDischargeTechnical", new double[12], "kWh");
        metrics["BatteryLossTechnical"] = new EawMetricSeriesData("BatteryLossTechnical", new double[12], "kWh");
        if (scenario.PhotovoltaicAllocation is { } pv)
        {
            metrics["PVGrossSolG"] = Metric("PVGrossSolG", pv.GrossSolargebot, "kWh");
            metrics["PVGrossKomp"] = Metric("PVGrossKomp", pv.GrossCompensation, "kWh");
            metrics["PVGrossOpt"] = Metric("PVGrossOpt", pv.GrossOptimization, "kWh");
            metrics["PVGross"] = Metric("PVGross", pv.GrossTotal, "kWh");
            metrics["PVCoverable"] = Metric("PVCoverable", pv.MaximumCoverableDemand, "kWh");
            metrics["PVNet"] = Metric("PVNet", pv.NetPhotovoltaicTotal, "kWh");
            metrics["PVNetKomp"] = Metric("PVNetKomp", pv.NetPhotovoltaicCompensation, "kWh");
        }
        // Supplier indicators are technical evidence, not replacement H5050 factors.
        // Expose them only under clearly separate metric IDs; don't substitute
        // national PEB/CO2eq / regulatory compliance calculations.
        if(scenario.Ledger.DistrictEnergyBoundaryEvidence.Count>0)
        {
            var suppliers=scenario.Ledger.DistrictEnergyBoundaryEvidence;
            // A generic EawMetricSeriesData computes Annual by SUMMATION. Factor ratios
            // are intensive properties and cannot be exposed as ordinary energy metrics;
            // they are available in the typed non-additive evidence below instead.
            metrics["DistrictMeterDelivery"] = new EawMetricSeriesData("DistrictMeterDelivery",
                Enumerable.Range(0,12).Select(month=>suppliers.Sum(p=>p.BuildingMeterKilowattHours[month])).ToArray(),"kWh");
        }
        var rows = scenario.Ledger.Flows.Select((x, i) => new EawCarrierLedgerRowData(
            $"{{{x.Carrier};{x.Use};{i}}}", x.Carrier, x.Use, x.IsExport, x.SourceId, x.EnergyKilowattHours.ToArray())
        { NativeAuxiliaryComponents = x.NativeAuxiliaryComponents, NativeGeneratorComponents = x.NativeGeneratorComponents, NativeLightingComponents = x.NativeLightingComponents, NativeSourceZoneId = x.NativeSourceZoneId, UncooledNwgFanOutsideCertificateScope=x.UncooledNwgFanOutsideCertificateScope }).ToArray();
        var auto = requirements.Where(x => x.Measure == measure).Any(x => x.IsCompliant);
        return new EawScenarioResultData(
            MapScenario(scenario.Scenario).ToString(), scenario.Scenario, scenario.IsComplete, scenario.CompletenessNote,
            area, metrics, rows, requirements, auto, scenario.ExecutionProfileId)
        { DistrictEnergyBoundaryEvidence=scenario.Ledger.DistrictEnergyBoundaryEvidence };
    }

    private static EawRequirementCheckData ToRequirement(H5050RequirementResult x) => new(
        x.Measure, x.Path, x.AllowableReferenceHeatingDemandKilowattHoursPerSquareMetreYear,
        x.AllowableExternalCoolingDemandKilowattHoursPerCubicMetreYear,
        x.AllowableFinalEnergyKilowattHoursPerSquareMetreYear,
        x.AllowablePrimaryEnergyKilowattHoursPerSquareMetreYear,
        x.HeatingDemandCompliant, x.ExternalCoolingDemandCompliant, x.FinalEnergyCompliant,
        x.PrimaryEnergyCompliant, x.IsCompliant, x.Source);

    internal static EawDiagnosticEntry PrefixPartitionDiagnostic(string partitionId, EawDiagnosticEntry diagnostic) => diagnostic with
    {
        Message = $"[{partitionId}] {diagnostic.Message}",
        Path = string.IsNullOrWhiteSpace(diagnostic.Path) ? partitionId : $"{partitionId}/{diagnostic.Path}",
    };

    private static EawMetricSeriesData Metric(string id, MonthlyValues<EnergyKWh> values, string unit) => new(id, values.ToArray(), unit);

    private static double Annual(EawScenarioResultData scenario, string metricId) =>
        TryMetric(scenario, metricId, out var metric) ? metric.Annual : 0.0;

    private static double? Specific(EawScenarioResultData scenario, string metricId)
        => H5050ProductionReporting.Specific(scenario,metricId);

    private static bool TryMetric(EawScenarioResultData scenario, string metricId, out EawMetricSeriesData metric)
    {
        if (scenario.Metrics.TryGetValue(metricId, out metric!)) return true;
        var key = scenario.Metrics.Keys.FirstOrDefault(x => string.Equals(x, metricId, StringComparison.OrdinalIgnoreCase));
        if (key is not null) { metric = scenario.Metrics[key]; return true; }
        metric = default!;
        return false;
    }

    private static Gh.CalculationScenario MapScenario(H5050ScenarioKind scenario) => scenario switch
    {
        H5050ScenarioKind.RealReferenceClimate => Gh.CalculationScenario.Real_RK,
        H5050ScenarioKind.RealSiteClimate => Gh.CalculationScenario.Real_SK,
        H5050ScenarioKind.ReferenceVentilationReferenceClimate => Gh.CalculationScenario.Reference_RK,
        H5050ScenarioKind.ReferenceVentilationSiteClimate => Gh.CalculationScenario.Reference_SK,
        H5050ScenarioKind.AllowableReferenceClimate => Gh.CalculationScenario.Allowable_RK,
        H5050ScenarioKind.AllowableSiteClimate => Gh.CalculationScenario.Allowable_SK,
        _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
    };

    private static string FormatRequirement(EawRequirementCheckData x) =>
        $"{x.Measure}/{x.Path}: HWBzul={x.AllowableHwb:0.###}; EEBzul={x.AllowableEeb:0.###}; PEBzul={x.AllowablePeb:0.###}; compliant={x.IsCompliant}";

    private static bool MatchesCarrier(EawCarrierLedgerRowData row, Gh.EnergyCarrier carrier) => carrier switch
    {
        Gh.EnergyCarrier.Electricity => row.Carrier == H5050EnergyCarrier.Electricity && row.Use is not H5050EnergyUse.PhotovoltaicGeneration
            and not H5050EnergyUse.PhotovoltaicSolargebotGeneration and not H5050EnergyUse.PhotovoltaicCompensationGeneration
            and not H5050EnergyUse.PhotovoltaicOptimizationGeneration and not H5050EnergyUse.PhotovoltaicTechnicalGeneration and not H5050EnergyUse.OnSiteGeneration,
        Gh.EnergyCarrier.NaturalGas => row.Carrier == H5050EnergyCarrier.GaseousFossil,
        Gh.EnergyCarrier.HeatingOil => row.Carrier == H5050EnergyCarrier.LiquidFossil,
        Gh.EnergyCarrier.Coal => row.Carrier == H5050EnergyCarrier.SolidFossil,
        Gh.EnergyCarrier.SolidBiogenic => row.Carrier == H5050EnergyCarrier.SolidBiogenic,
        Gh.EnergyCarrier.DistrictHeat => row.Carrier is H5050EnergyCarrier.DistrictHeatRenewable or H5050EnergyCarrier.DistrictHeatNonRenewable or H5050EnergyCarrier.DistrictHeatChp,
        Gh.EnergyCarrier.Hydrogen => row.Carrier == H5050EnergyCarrier.Hydrogen,
        Gh.EnergyCarrier.PhotovoltaicGeneration => row.Use is H5050EnergyUse.PhotovoltaicGeneration
            or H5050EnergyUse.PhotovoltaicSolargebotGeneration or H5050EnergyUse.PhotovoltaicCompensationGeneration
            or H5050EnergyUse.PhotovoltaicOptimizationGeneration or H5050EnergyUse.PhotovoltaicTechnicalGeneration,
        Gh.EnergyCarrier.ChpElectricityYield => row.IsExport && row.Carrier == H5050EnergyCarrier.Electricity && row.Use == H5050EnergyUse.OnSiteGeneration,
        _ => false,
    };

    private static bool MatchesService(EawCarrierLedgerRowData row, Gh.EnergyService service) => service switch
    {
        Gh.EnergyService.SpaceHeating => row.Use == H5050EnergyUse.SpaceHeating,
        Gh.EnergyService.DomesticHotWater => row.Use == H5050EnergyUse.DomesticHotWater,
        Gh.EnergyService.Cooling => row.Use == H5050EnergyUse.Cooling,
        Gh.EnergyService.Ventilation => row.Use == H5050EnergyUse.Ventilation,
        Gh.EnergyService.Humidification => row.Use == H5050EnergyUse.Humidification,
        Gh.EnergyService.Lighting => row.Use == H5050EnergyUse.Lighting,
        Gh.EnergyService.Auxiliary => row.Use == H5050EnergyUse.HeatingAuxiliary,
        Gh.EnergyService.Generation => row.Use is H5050EnergyUse.OnSiteGeneration or H5050EnergyUse.PhotovoltaicGeneration
            or H5050EnergyUse.PhotovoltaicSolargebotGeneration or H5050EnergyUse.PhotovoltaicCompensationGeneration
            or H5050EnergyUse.PhotovoltaicOptimizationGeneration or H5050EnergyUse.PhotovoltaicTechnicalGeneration,
        Gh.EnergyService.Export => row.IsExport || row.Use == H5050EnergyUse.Export,
        _ => false,
    };

    private static TEnum? ParseOptionalEnum<TEnum>(object? raw) where TEnum : struct, Enum
    {
        if (raw is null) return null;
        if (raw is TEnum direct) return direct;
        if (raw is string text && Enum.TryParse<TEnum>(text, true, out var parsed)) return parsed;
        if (int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ordinal)
            && Enum.IsDefined(typeof(TEnum), ordinal)) return (TEnum)Enum.ToObject(typeof(TEnum), ordinal);
        return null;
    }

    private static bool IsError(EawDiagnosticEntry d) => string.Equals(d.Severity, "Error", StringComparison.OrdinalIgnoreCase);

    private static void EmitFailure(string contractId, IGH_DataAccess da, Exception ex)
    {
        var contract = EawContractRuntime.Component(contractId);
        var index = contract.Outputs.ToList().FindIndex(x => x.GooTypeId == "eaw.gh.diagnostics");
        if (index < 0) return;
        var diagnostics = EawDiagnosticsFactory.Build(contractId, new[]
        {
            EawDiagnosticsFactory.Error("EAW-GH-P44-EXCEPTION", ex.Message, path: ex.GetType().Name),
        });
        da.SetData(index, new EawDiagnosticsGoo(diagnostics));
    }
}

public sealed record EnergyAssessmentModelValidation(bool IsValid, EawDiagnostics Diagnostics, EawSourceClosureData SourceClosure);

public static class EnergyAssessmentWorker
{
    private sealed record CalculationPayload(EawCalculationResultData Data,EawReferenceCompatibleResult? Physical=null,EawHebStudyResult? Study=null);
    private static readonly ConcurrentDictionary<string, CalculationPayload> Cache = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, ActiveCalculation> Active = new(StringComparer.Ordinal);

    private sealed class ActiveCalculation : IDisposable
    {
        public ActiveCalculation(Func<CancellationToken, Task<CalculationPayload>> factory)
        {
            Cancellation = new CancellationTokenSource();
            Task = new Lazy<Task<CalculationPayload>>(
                () => factory(Cancellation.Token), LazyThreadSafetyMode.ExecutionAndPublication);
        }

        public CancellationTokenSource Cancellation { get; }
        public Lazy<Task<CalculationPayload>> Task { get; }
        public int Waiters;
        public void Dispose() => Cancellation.Dispose();
    }

    // Validation-only async flow scope. Do not clear, reuse or populate the user's production cache.
    private static readonly AsyncLocal<int> ValidationCacheIsolation = new();
    internal static IDisposable BeginValidationCacheIsolation()
    {
        var previous=ValidationCacheIsolation.Value;ValidationCacheIsolation.Value=previous+1;
        return new ValidationCacheScope(previous);
    }
    private sealed class ValidationCacheScope(int previous):IDisposable
    {
        private bool _disposed;
        public void Dispose(){if(_disposed)return;_disposed=true;ValidationCacheIsolation.Value=previous;}
    }

    public static int CachedResultCount => Cache.Count;
    public static int ActiveCalculationCount => Active.Count;
    public static void ClearCache() => Cache.Clear();

    public static EnergyAssessmentExecution Execute(
        EawModel model,
        CancellationToken cancellationToken = default,
        IProgress<EawCalculationProgress>? progress = null,
        bool allowInstalledMigration=false) =>
        ExecuteAsync(model, cancellationToken, progress,allowInstalledMigration).GetAwaiter().GetResult();

    public static Task<EnergyAssessmentExecution> ExecuteAsync(
        EawModel model,
        CancellationToken cancellationToken = default,
        IProgress<EawCalculationProgress>? progress = null,
        bool allowInstalledMigration=false) =>
        ExecuteCoreAsync(model,cancellationToken,progress,allowInstalledMigration,false);

    public static EnergyAssessmentExecution ReplayHistoricalComparison(EawModel model,
        CancellationToken cancellationToken=default) =>
        ExecuteCoreAsync(model,cancellationToken,null,true,true).GetAwaiter().GetResult();

    private static async Task<EnergyAssessmentExecution> ExecuteCoreAsync(EawModel model,
        CancellationToken cancellationToken,IProgress<EawCalculationProgress>? progress,
        bool allowInstalledMigration,bool historicalReplay)
    {
        ArgumentNullException.ThrowIfNull(model);
        if(model.Systems?.PassiveAhuCoupling==true)
            return AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,AhuMonthlySources.Explain(model.Systems!));
        if(model.InstalledT59ApSelection is not null)
        {
            if(!allowInstalledMigration)return AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"T59 requires native MONTHLY.");
            try{T59AuthoringRuntime.RequireModel(model);}catch(Exception ex) when(ex is InvalidOperationException or ArgumentException){return AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,ex.Message);}
        }
        if(model.IndependentMonthlyPlantGroups is {} independent)
        {
            if(!allowInstalledMigration)return AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"Independent plant groups require native MONTHLY.");
            try{IndependentPlantAuthoring.RequireModel(model,independent);model=model with{IndependentMonthlyPlantGroups=independent.Freeze()};}
            catch(InvalidOperationException ex){return AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,ex.Message);}
        }
        if(model.SharedMonthlyPlan is {} shared)
        {
            if(!allowInstalledMigration)
                return AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"REF9M: requires native MONTHLY.");
            try { SharedAuthoringRuntime.RequireExclusiveModel(model,shared); model=model with {SharedMonthlyPlan=shared.Freeze()}; }
            catch(InvalidOperationException ex) { return AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,ex.Message); }
        }
        if(model.MonthlyAssessment is {} input)
        {
            if(!allowInstalledMigration || model.RegulatoryPartitions.Count>1 || model.HebStudy is not null)
                return AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"REF9C catalog equipment requires native MONTHLY and one unambiguous owner.");
            try {
                if(model.HeatingDhwDefinitions.Any(d=>d.DirectEquipmentRows is not null))
                    PhysicalAuthoringRuntime.RequirePartitionParity(model);
                if(model.InstalledPhysicalSelection is not null)
                    CanonicalH505xCalculateRuntime.AssertCalculatePayload(model);
                if(model.InstalledPhysicalSelection is {} physicalSource)
                {
                    if(model.InstalledCatalogInputs is {} projection &&
                       EawFingerprint.Of(projection.Freeze())!=EawFingerprint.Of(input.Freeze()))
                        throw new InvalidOperationException("Conflicting assessment definitions for the same physical installation.");
                    model=model with{InstalledPhysicalSelection=physicalSource.Freeze(),InstalledCatalogInputs=null};
                }
                else model=model with {InstalledCatalogInputs=input.Freeze()};
            }
            catch(InvalidOperationException ex) { return AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,ex.Message); }
        }
        var validation = AustrianEnergyAssessmentCoordinator.Validate(model);
        if (!validation.IsValid)
        {
            var failedData = new EawCalculationResultData(
                EawGrasshopperRuntimeInfo.Release, model.ValueFingerprint,
                EawFingerprint.Of(new { model.ValueFingerprint, AustrianEnergyAssessmentCoordinator.CalculationProfileId }),
                "Failed", DateTimeOffset.UtcNow, false, false,
                model.CoreProject?.RegulatoryContext.BuildingCategory.ToString() ?? "Unknown",
                model.CoreProject?.RegulatoryContext.AssessmentType.ToString() ?? "Unknown",
                Array.Empty<EawScenarioResultData>(), validation.SourceClosure, validation.Diagnostics.Entries,
                AustrianEnergyAssessmentCoordinator.CalculationProfileId)
            {
                Provenance = ReportHarmonization.Collect(model),
                ReportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
            };
            return Wrap(failedData, Gh.CalculationStatus.Failed, validation.Diagnostics, false);
        }

        var calculationFingerprint = EawFingerprint.Of(new
        {
            EawGrasshopperRuntimeInfo.Release,
            model.ValueFingerprint,
            AustrianEnergyAssessmentCoordinator.CalculationProfileId,
            model.ClimateBasis,
        });
        if(model.MonthlyAssessment is not null)
            calculationFingerprint=EawFingerprint.Of(new {calculationFingerprint,InstalledCatalogInputs=model.MonthlyAssessment,model.HeatingDhwDefinitions,model.RltDefinitions,model.LightingDefinitions,model.CoreProject,model.OpaqueSolarInputs,model.ThermalBridgeMethod});
        if(model.SharedMonthlyPlan is not null || model.IndependentMonthlyPlantGroups is not null || model.InstalledT59ApSelection is not null || model.OrdinaryDistrictEvidence is not null)
            calculationFingerprint=EawFingerprint.Of(new {calculationFingerprint,model});
        if(allowInstalledMigration && model.RltDefinitions.Count+model.CoolingDefinitions.Count>0)
            calculationFingerprint=EawFingerprint.Of(new {calculationFingerprint,model,Route="REF12H15 physical air dispatch"});
        // An internal native MONTHLY route must not share a cache entry with an
        // hourly downstream/temporary bridge request using the ordinary legacy worker.
        var cacheKey=allowInstalledMigration?EawFingerprint.Of(new {calculationFingerprint,Route="REF9B native monthly installed"}):calculationFingerprint;
        cacheKey = EawFingerprint.Of(new
        {
            cacheKey,
            CoordinatorBuild = typeof(AustrianEnergyAssessmentCoordinator).Module.ModuleVersionId,
            EngineBuild = typeof(At2025EawCalculationOrchestrator).Module.ModuleVersionId,
        });
        if(historicalReplay)cacheKey+="|explicit-historical-comparison";
        var isolatedValidation=ValidationCacheIsolation.Value>0;
        if(isolatedValidation)cacheKey+="|validation|"+Guid.NewGuid().ToString("N");
        if (!isolatedValidation && Cache.TryGetValue(cacheKey, out var cached))
        {
            EpbExecutionProfiler.Count("native.monthly_cache_hit");
            var cacheHit = cached.Data with { WasCacheHit = true };
            var diagnostics = EawDiagnosticsFactory.Build("EAW Complete Calculation", cacheHit.Diagnostics.Concat(new[]
            {
                EawDiagnosticsFactory.Info("EAW-GH-CACHE-001", "Deterministic model fingerprint cache hit; calculation was not repeated."),
            }));
            return Wrap(cacheHit, Gh.CalculationStatus.Completed, diagnostics, true) with {ReferenceCompatible=cached.Physical,HebStudy=cached.Study};
        }

        EpbExecutionProfiler.Count("native.monthly_cache_miss");
        var active = Active.GetOrAdd(cacheKey, _ => new ActiveCalculation(token =>
            Task.Run(() => Calculate(model, calculationFingerprint, progress, token,allowInstalledMigration,historicalReplay), token)));
        Interlocked.Increment(ref active.Waiters);
        try
        {
            var payload = await active.Task.Value.WaitAsync(cancellationToken).ConfigureAwait(false);
            var data=payload.Data;
            if(data.Diagnostics.Any(item=>item.Code=="EAW-H5056-REF9I-OWNER"))
            {
                var assembly=typeof(AustrianEnergyAssessmentCoordinator).Assembly;
                var engine=typeof(At2025EawCalculationOrchestrator).Assembly;
                var provenance=System.Text.Json.JsonSerializer.Serialize(new
                {
                    Assembly=assembly.FullName, assembly.Location, ModuleId=assembly.ManifestModule.ModuleVersionId,
                    EngineAssembly=engine.FullName, EngineLocation=engine.Location, EngineModuleId=engine.ManifestModule.ModuleVersionId,
                    NativeMonthlyRoute=allowInstalledMigration, HistoricalReplay=historicalReplay, model.ValueFingerprint
                });
                data=data with{Diagnostics=data.Diagnostics.Append(EawDiagnosticsFactory.Info("EAW-GH-DISTRICT-ROUTE",provenance)).ToArray()};
            }
            if (!isolatedValidation && data.Status == "Completed" && data.IsComplete &&
                data.Diagnostics.All(item => !string.Equals(item.Severity, "Error", StringComparison.OrdinalIgnoreCase)))
                Cache[cacheKey] = payload;
            var diagnostics = EawDiagnosticsFactory.Build("EAW Complete Calculation", data.Diagnostics);
            var status = data.Status switch
            {
                "Completed" => Gh.CalculationStatus.Completed,
                "Partial" => Gh.CalculationStatus.Completed,
                "Cancelled" => Gh.CalculationStatus.Cancelled,
                _ => Gh.CalculationStatus.Failed,
            };
            return Wrap(data, status, diagnostics, false) with {ReferenceCompatible=payload.Physical,HebStudy=payload.Study};
        }
        catch (OperationCanceledException)
        {
            var diagnostics = EawDiagnosticsFactory.Build("EAW Complete Calculation", new[]
            {
                EawDiagnosticsFactory.Warning("EAW-GH-CALC-499", "Calculation request was cancelled cooperatively. The shared task is cancelled when no other consumer remains; cancelled results are never cached."),
            });
            var cancelled = new EawResult("Calculation cancelled", calculationFingerprint, false)
            {
                Data = new EawCalculationResultData(EawGrasshopperRuntimeInfo.Release, model.ValueFingerprint, calculationFingerprint,
                    "Cancelled", DateTimeOffset.UtcNow, false, false,
                    model.CoreProject?.RegulatoryContext.BuildingCategory.ToString() ?? "Unknown",
                    model.CoreProject?.RegulatoryContext.AssessmentType.ToString() ?? "Unknown",
                    Array.Empty<EawScenarioResultData>(), validation.SourceClosure, diagnostics.Entries,
                    AustrianEnergyAssessmentCoordinator.CalculationProfileId)
                {
                    Provenance = ReportHarmonization.Collect(model),
                    ReportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
                },
            };
            return new EnergyAssessmentExecution(cancelled, Gh.CalculationStatus.Cancelled, diagnostics, false);
        }
        finally
        {
            var remaining = Interlocked.Decrement(ref active.Waiters);
            if (remaining == 0 && Active.TryRemove(cacheKey, out var removed))
            {
                if (removed.Task.IsValueCreated && !removed.Task.Value.IsCompleted)
                {
                    removed.Cancellation.Cancel();
                    _ = removed.Task.Value.ContinueWith(
                        _ => removed.Dispose(), CancellationToken.None,
                        TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                }
                else
                {
                    removed.Dispose();
                }
            }
        }
    }

    private static CalculationPayload Calculate(
        EawModel model,
        string fingerprint,
        IProgress<EawCalculationProgress>? progress,
        CancellationToken cancellationToken,
        bool allowInstalledMigration,bool historicalReplay)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (model.RegulatoryPartitions.Count > 1)
        {
            if(model.ClimateContext?.DeclaredSiteDesignTemperatureCelsius is not null)
                throw new InvalidOperationException("Declared site design temperature is not yet qualified for mixed-use partition calculation.");
            if(model.NativeDistrictEnergyCandidates.Count>0)
                throw new InvalidOperationException("EN45-6E4-PARTITION_HOLD: district meter receipts cannot be distributed among independently calculated national partitions without partition-owned source rows");
            if(model.NativeEn48Candidates.Count>0)
                throw new InvalidOperationException("EN48-6F4R3-PARTITION_HOLD: EN48 H5056 injection requires partition-exact source and climate pairing");
            return new(CalculateMixed(model, fingerprint, progress, cancellationToken));
        }

        var request = PrepareNativeRequest(model);
        if(model.IndependentMonthlyPlantGroups is not null)
        {
            try
            {
                var execution=H5050IndependentProductionExecution.Calculate(request,cancellationToken,progress);
                var data=execution.ActualRuns.Concat(execution.ReferenceRuns).Select(run=>AustrianEnergyAssessmentCoordinator.MaterializeResult(model,run,fingerprint,false)).ToArray();
                var selected=data[model.ClimateBasis==ClimateBasis.Reference?0:1];
                var scenarios=data.SelectMany(x=>x.Scenarios).ToList();
                var diagnostics=data.SelectMany(x=>x.Diagnostics).Distinct().ToList();
                var thermal=execution.Thermal;
                if(thermal is not null)
                {
                    foreach(var (kind,demand) in new[]{(H5050ScenarioKind.AllowableReferenceClimate,thermal.Reference),(H5050ScenarioKind.AllowableSiteClimate,thermal.Site)})
                    {
                        var state=execution.SixState.States.Single(s=>s.Scenario==kind);
                        var metrics=new Dictionary<string,EawMetricSeriesData>(StringComparer.OrdinalIgnoreCase){["HWB"]=new("HWB",demand.MonthlyHwbKilowattHours,"kWh")};
                        if(state.PublishedEnergy is {} energy)
                        {
                            var mapped=AustrianEnergyAssessmentCoordinator.ToScenario(energy,Array.Empty<EawRequirementCheckData>(),OibBuildingMeasure.NewBuilding);
                            var admitted=new HashSet<string>(new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq","OperationalElectricity"},StringComparer.OrdinalIgnoreCase);
                            foreach(var m in mapped.Metrics.Where(m=>admitted.Contains(m.Key)))metrics[m.Key]=m.Value;
                            scenarios.Add(mapped with{Metrics=metrics,IsComplete=false,AutomaticCompliance=false});
                        }
                        else scenarios.Add(new(kind.ToString(),kind,false,"Independent allowable HWB without equipment gains; energy HOLD.",thermal.GrossAreaSquareMetres,metrics,Array.Empty<EawCarrierLedgerRowData>(),Array.Empty<EawRequirementCheckData>(),false,"REF14B6-IndependentThermalDesign-v1"));
                    }
                }
                // The six-state publication is the sole authority. Reference
                // ventilation runs retained for evidence must not override a
                // materialized HP reference or silently fill a held Ref state.
                if(model.IndependentMonthlyPlantGroups.UseServiceOwnedReferenceAllocation||
                    model.IndependentMonthlyPlantGroups.HeatPumps is {Count:>0}&&model.IndependentMonthlyPlantGroups.Groups.Count==0)
                {
                    var independentStates=new[]{execution.ReferenceHeatPump?.Reference,execution.ReferenceHeatPump?.Site,
                        execution.AllowableHeatPump?.Reference,execution.AllowableHeatPump?.Site}.Where(x=>x is not null).Select(x=>x!).ToArray();
                    var allocatedStates=new[]{execution.AllocatedReference?.Reference,execution.AllocatedReference?.Site,
                        execution.AllocatedAllowable?.Reference,execution.AllocatedAllowable?.Site}.Where(x=>x is not null).Select(x=>x!).ToArray();
                    foreach(var state in execution.SixState.States.Where(s=>s.Scenario is not (H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)))
                    {
                        var old=scenarios.FirstOrDefault(x=>x.CoreScenario==state.Scenario);
                        var hpState=independentStates.SingleOrDefault(x=>x.Scenario.Scenario==state.Scenario);
                        var allocatedState=allocatedStates.SingleOrDefault(x=>x.Scenario.Scenario==state.Scenario);
                        var independentEnergy=allocatedState?.Scenario??hpState?.Scenario;
                        var independentUseful=allocatedState?.UsefulHeating??hpState?.UsefulHeating;
                        if(independentEnergy is null&&state.PublishedEnergy is not null)continue;
                        scenarios.RemoveAll(x=>x.CoreScenario==state.Scenario);
                        if(independentEnergy is not null&&independentUseful is not null)
                        {
                            var mapped=AustrianEnergyAssessmentCoordinator.ToScenario(independentEnergy,Array.Empty<EawRequirementCheckData>(),OibBuildingMeasure.NewBuilding);
                            var metrics=mapped.Metrics.Where(m=>new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq","OperationalElectricity"}.Contains(m.Key,StringComparer.OrdinalIgnoreCase))
                                .ToDictionary(m=>m.Key,m=>m.Value,StringComparer.OrdinalIgnoreCase);
                            metrics["HWB"]=new("HWB",independentUseful.ToArray(),"kWh");
                            scenarios.Add(mapped with{Metrics=metrics,IsComplete=false,AutomaticCompliance=false});
                        }
                        else if(old is not null)
                        {
                            var metrics=old.Metrics.Where(m=>m.Key=="HWB").ToDictionary(m=>m.Key,m=>m.Value,StringComparer.OrdinalIgnoreCase);
                            scenarios.Add(new(state.Scenario.ToString(),state.Scenario,false,"Independent reference equipment HOLD.",request.Project.Building.ConditionedGrossFloorAreaSquareMetres,
                                metrics,Array.Empty<EawCarrierLedgerRowData>(),Array.Empty<EawRequirementCheckData>(),false,"IndependentReferenceHold"));
                        }
                    }
                }
                foreach(var state in execution.SixState.States.Where(s=>s.Status=="HOLD"))
                    diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.ComparativeScenarioHold,state.Scenario+": "+string.Join("; ",state.Holds)));
                return new(selected with{Scenarios=scenarios.OrderBy(s=>s.CoreScenario).ToArray(),Diagnostics=diagnostics.ToArray(),Status="Partial",IsComplete=false,CalculationProfileId="REF14B6-IndependentMonthlyGroups-v1",SixStateProduction=execution.SixState,
                    IndependentMonthlyPlantSettlements=execution.ActualRuns.Select(r=>r.IndependentMonthlyPlantSettlement!).ToArray(),IndependentMonthlyReferenceSettlements=execution.ReferenceRuns.Select(r=>r.IndependentMonthlyPlantSettlement!).ToArray(),IndependentAllowableThermal=thermal,SharedAllowableDesign=execution.Allowable});
            }
            catch(InvalidOperationException ex){return new(AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,ex.Message).Result.Data!);}
        }
        if(request.SiteDesignTemperature is not null && (!allowInstalledMigration || !(H5050InstalledAirServiceSelection.CanAutoBind(request) || H5056InstalledCatalogMigration.SupportsDeclaredLocalGas(request)) ||
            model.HebStudy is not null || model.MonthlyAssessment is not null || model.InstalledPhysicalSelection is not null || model.InstalledT59ApSelection is not null ||
            model.SharedMonthlyPlan is not null || model.BatteryDefinitions.Count!=0 || model.ChpDefinitions.Count!=0 || model.SolarThermalDefinitions.Count!=0 ||
            model.Systems?.Battery.Count is >0 || model.Systems?.Chp.Count is >0 || model.Systems?.SolarThermal.Count is >0))
            throw new InvalidOperationException("Declared site design temperature requires a qualified ordinary monthly air-service or declared local instantaneous gas owner.");
        // REF13A: a single outer production dispatch for the ordinary native MONTHLY
        // worker. The UI binds an authored source, never selects a mathematical operator.
        // Explicit comparison, mixed partitions and downstream hourly bases remain scoped.
        if (allowInstalledMigration && model.HebStudy is null && model.SharedMonthlyPlan is null &&
            model.CoreProject is not null && model.IsAuthoringReady && !model.IsPlaceholder &&
            model.AuthoringRoute=="AT_NORMATIVE" && model.RegulatoryPartitions.Count<=1)
        {
            try
            {
                var routedRequest = request;
                if(model.InstalledT59ApSelection is {} t59)
                    routedRequest=request with {InstalledT59ApSelection=t59};
                else if(model.MonthlyAssessment is {} catalog)
                {
                    if(model.BatteryDefinitions.Count!=0 || model.ChpDefinitions.Count!=0 ||
                        model.Systems?.Battery.Count is >0 || model.Systems?.Chp.Count is >0 ||
                        (!catalog.IncludeActualOnlyServices && model.Systems?.Cooling.Count is >0) || model.Systems?.Photovoltaic.Count is >0)
                        throw new InvalidOperationException("REF9C: competing model owners or non-native monthly model.");
                    // Preserve explicit comparison scope and typed physical ownership.
                    // A legacy catalogue-only model remains readable; ordinary authored equipment
                    // is routed through its frozen typed source, not a validation identifier.
                    routedRequest=model.InstalledPhysicalSelection is {} selection
                        ? request with {InstalledPhysicalSelection=selection}
                        : request with {InstalledCatalogInputs=catalog};
                }
                // The old UI gates intentionally excluded independently owned assets from
                // automatic comparative migration. Keep their native calculation; do not
                // replace a building-owned generator/battery with a local comparison plant.
                var hasIndependentAssets=model.BatteryDefinitions.Count!=0 || model.ChpDefinitions.Count!=0 || model.SolarThermalDefinitions.Count!=0 ||
                    model.Systems?.Battery.Count is >0 || model.Systems?.Chp.Count is >0 || model.Systems?.SolarThermal.Count is >0 || model.Systems?.Photovoltaic.Count is >0;
                var explicitOwner=model.InstalledT59ApSelection is not null || model.MonthlyAssessment is not null;
                var solarOwner=model.HeatingDhwDefinitions.Count(d=>d.SolarDhwCircuit is not null)==1 &&
                    model.Systems?.SolarThermal.Count==1 && model.Systems.Photovoltaic.Count==0 &&
                    model.BatteryDefinitions.Count==0 && model.ChpDefinitions.Count==0 &&
                    model.Systems.Battery.Count==0 && model.Systems.Chp.Count==0;
                var chpOwner=model.HeatingDhwDefinitions.Count(d=>d.Cogeneration is not null)==1 &&
                    model.Systems?.Chp.Count==1 && model.Systems.Photovoltaic.Count==0 &&
                    model.BatteryDefinitions.Count==0 && model.SolarThermalDefinitions.Count==0 &&
                    model.Systems.Battery.Count==0 && model.Systems.SolarThermal.Count==0;
                // Standalone PV owns the building electrical bus. It does not
                // replace the default shared district thermal owner.
                var districtWithIndependentPv=request.PhotovoltaicDefinitions.Count>0 &&
                    model.BatteryDefinitions.Count==0 && model.ChpDefinitions.Count==0 && model.SolarThermalDefinitions.Count==0 &&
                    !(model.Systems?.Battery.Count is >0 || model.Systems?.Chp.Count is >0 || model.Systems?.SolarThermal.Count is >0) &&
                    H5050OrdinaryDistrictProduction.IsDefaultNwgDistrictPvCandidate(request);
                if(!hasIndependentAssets || explicitOwner || solarOwner || chpOwner || districtWithIndependentPv)
                {
                    if(routedRequest.InstalledPhysicalSelection is not null||routedRequest.InstalledT59ApSelection is not null||
                       H5050InstalledAirServiceSelection.CanAutoBind(routedRequest))
                        routedRequest=CanonicalH505xCalculateRuntime.ReleaseMonthlyServices(model,routedRequest);
                    var engine=new At2025EawCalculationOrchestrator();
                    var run=historicalReplay
                        ?engine.CalculateHistoricalComparison(routedRequest,cancellationToken,progress)
                        :engine.Calculate(routedRequest,cancellationToken,progress);
                    cancellationToken.ThrowIfCancellationRequested();
                    return MapProductionResult(model,run,routedRequest,fingerprint);
                }
            }
            catch(InvalidOperationException ex)
            {
                return new(AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,ex.Message).Result.Data!);
            }
        }
        if (model.InstalledT59ApSelection is not null || model.MonthlyAssessment is not null || model.InstalledPhysicalSelection is not null)
            return new(AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,"REF13A: installed equipment requires the ready native MONTHLY production route.").Result.Data!);
        if(model.SharedMonthlyPlan is {CalculateBothActualClimates:true})
        {
            try
            {
                var execution=H5050SharedProductionExecution.Calculate(request,cancellationToken,progress);
                var states=execution.Runs;
                var results=states.Select(run=>AustrianEnergyAssessmentCoordinator.MaterializeResult(model,run,fingerprint,false)).ToArray();
                var selected=results[model.ClimateBasis==ClimateBasis.Reference?0:results.Length/2];
                var scenarios=results.SelectMany(r=>r.Scenarios).ToList();
                var diagnostics=results.SelectMany(r=>r.Diagnostics).Distinct().ToList();
                var allowable=execution.Allowable;
                if(allowable is not null)
                {
                    try
                    {
                        EawScenarioResultData DesignState(H5050ScenarioKind kind,H5050SharedAllowableDesign.ClimateDemand demand)=>new(kind.ToString(),kind,false,
                            "REF9N: building-only allowable HWB without recoverable DHW gains. Reference energy and compliance unavailable.",allowable.GrossAreaSquareMetres,
                            new Dictionary<string,EawMetricSeriesData>(StringComparer.OrdinalIgnoreCase){["HWB"]=new("HWB",demand.MonthlyHwbKilowattHours,"kWh")},
                            Array.Empty<EawCarrierLedgerRowData>(),Array.Empty<EawRequirementCheckData>(),false,"REF9N-SharedAllowableDesign-v1");
                        EawScenarioResultData EnergyState(H5050SharedReferenceSettlement.Result energy,H5050SharedAllowableDesign.ClimateDemand demand)
                        {
                            var mapped=AustrianEnergyAssessmentCoordinator.ToScenario(energy.Scenario,Array.Empty<EawRequirementCheckData>(),OibBuildingMeasure.NewBuilding);
                            var accepted=new HashSet<string>(new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq","OperationalElectricity"},StringComparer.OrdinalIgnoreCase);
                            var metrics=mapped.Metrics.Where(x=>accepted.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
                            metrics["HWB"]=new("HWB",demand.MonthlyHwbKilowattHours,"kWh");
                            return mapped with{Metrics=metrics,IsComplete=false,AutomaticCompliance=false};
                        }
                        if(allowable.FullReferenceEnergyAvailable)
                        {
                            scenarios.Insert(2,EnergyState(allowable.ReferenceEnergy!,allowable.Reference));scenarios.Add(EnergyState(allowable.SiteEnergy!,allowable.Site));
                            diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.ComparativeStatesOnly,"Six comparative energy states available; no statutory admission. fGEE not applicable in H5050-1:2025 (foreword and introduction)."));
                        }
                        else
                        {
                            scenarios.Insert(2,DesignState(H5050ScenarioKind.AllowableReferenceClimate,allowable.Reference));scenarios.Add(DesignState(H5050ScenarioKind.AllowableSiteClimate,allowable.Site));
                            diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.AllowableEnergyHold,allowable.EnergyHold??"Independent reference energy unavailable."));
                        }
                    }
                    catch(InvalidOperationException ex)
                    {
                        diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.AllowableDesignHold,ex.Message));
                    }
                }
                if(allowable is null && execution.DesignHold is {} hold && model.SharedMonthlyPlan.RequestsAllowableDesign(request.Project.RegulatoryContext.AssessmentType))
                    diagnostics.Add(EawDiagnosticsFactory.Warning(DiagnosticCodes.AllowableDesignHold,hold));
                return new(selected with{Scenarios=scenarios.ToArray(),Diagnostics=diagnostics.ToArray(),Status="Partial",IsComplete=false,SharedAllowableDesign=allowable,SixStateProduction=execution.SixState,CalculationProfileId=allowable is null?"REF9M-SharedMonthlyComparison-v1":"REF9N-SharedAllowableDesign-v1"});
            }
            catch(InvalidOperationException ex){return new(AustrianEnergyAssessmentCoordinator.UnsupportedCalculationExecution(model,ex.Message).Result.Data!);}
        }
        using var calculateScope=EpbExecutionProfiler.Measure("Native.AT2025Orchestrator");
        var outcome = new At2025EawCalculationOrchestrator().CalculateMonthlyBasis(request, cancellationToken, progress);
        calculateScope.Dispose();
        cancellationToken.ThrowIfCancellationRequested();
        using var resultScope=EpbExecutionProfiler.Measure("Native.ResultMaterialization");
        return new(AustrianEnergyAssessmentCoordinator.MaterializeResult(model, outcome, fingerprint, false));
    }

    // Route-specific presentation is not route-specific calculation. All of these
    // projections consume receipts from the same outer Calculate invocation.
    private static CalculationPayload MapProductionResult(EawModel model,EawOrchestrationResult run,
        EawCalculationRequest request,string fingerprint)
    {
        if(run.InstalledT59ApCompatibility is {} t59Receipt)
        {
                // No legacy national values or incomplete carrier rows are presented as T59 results.
                var data=AustrianEnergyAssessmentCoordinator.MaterializeResult(model,run,fingerprint,false);
                if(run.H5050FinalEnergy?.ExecutionProfileId==H5050T59MonthlyCarrierSettlement.ProductionProfileId && run.SixStateProduction is {AllSixPublished:true} t59Six)
                {
                    var physicalMetrics=new HashSet<string>(new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq","OperationalElectricity","GridElectricityImport"},StringComparer.OrdinalIgnoreCase);
                    var physicalStates=data.Scenarios.Select(mapped=>mapped with{Metrics=mapped.Metrics.Where(x=>physicalMetrics.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value),IsComplete=false,AutomaticCompliance=false,RequirementChecks=Array.Empty<EawRequirementCheckData>(),ExecutionProfileId=H5050T59MonthlyCarrierSettlement.ProductionProfileId}).ToArray();
                    return new(data with{Status="Partial",IsComplete=false,Scenarios=physicalStates,CalculationProfileId=H5050T59MonthlyCarrierSettlement.ProductionProfileId,T59ApCompatibility=t59Receipt,T59CarrierOwnership=H5050T59ApSelection.DescribeCarrierOwnership(t59Receipt),SixStateProduction=t59Six});
                }
                var states=t59Receipt.Actual.Select(c=>new EawScenarioResultData("T59 AP compatibility "+c.Basis,c.Basis==ClimateBasis.Reference?H5050ScenarioKind.RealReferenceClimate:H5050ScenarioKind.RealSiteClimate,false,"AP compatibility HEB only; carrier/Ref/Zul settlement unavailable",t59Receipt.Equipment.GrossFloorAreaSquareMetres,
                    new Dictionary<string,EawMetricSeriesData>{{"HEB",new EawMetricSeriesData("HEB",c.Months.Select(m=>m.WitnessHeb??m.CandidateHeb).ToArray(),"kWh")}},Array.Empty<EawCarrierLedgerRowData>(),Array.Empty<EawRequirementCheckData>(),false,"REF12H3-T59-AP-Compatibility-v1")).ToArray();
                var accounting=run.SixStateProduction.GetEngineeringActual().Where(a=>a.Authority==H5050SixStateProductionReceipt.ActualAuthority.ApReporting).Select(a=>a.Energy).ToArray();
                if(accounting.Length!=0)
                {
                    var measure=request.Project.RegulatoryContext.AssessmentType==AssessmentType.MajorRenovation?OibBuildingMeasure.MajorRenovation:OibBuildingMeasure.NewBuilding;
                    var allowed=new HashSet<string>(new[]{"HEB","EEB","PEB","PEBnr","PEBr","CO2eq","OperationalElectricity"},StringComparer.OrdinalIgnoreCase);
                    states=accounting.Select(a=>{var mapped=AustrianEnergyAssessmentCoordinator.ToScenario(a,Array.Empty<EawRequirementCheckData>(),measure);return mapped with{ScenarioId="AP reporting only: "+a.Scenario,Metrics=mapped.Metrics.Where(x=>allowed.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value),IsComplete=false,AutomaticCompliance=false,ExecutionProfileId="REF12H3-T59-AP-ReportedAccounting-v1"};}).ToArray();
                }
                return new(data with{Status="Partial",IsComplete=false,Scenarios=states,CalculationProfileId=t59Receipt.ApReportedAccounting is null?"REF12H3-T59-AP-Compatibility-v1":"REF12H3-T59-AP-ReportedAccounting-v1",T59ApCompatibility=t59Receipt,T59CarrierOwnership=H5050T59ApSelection.DescribeCarrierOwnership(t59Receipt),SixStateProduction=run.SixStateProduction});
        }
        if(run.ApEquivalentH5050Settlement is {StatutoryAdmission:false} airReceipt)
        {
            var receipt=airReceipt;
                var data=AustrianEnergyAssessmentCoordinator.MaterializeResult(model,run,fingerprint,false);
                var allowed=new HashSet<string>(new[]{"HEB","KEB","BelEB","EEB","PEB","PEBnr","PEBr","CO2eq","OperationalElectricity"},StringComparer.OrdinalIgnoreCase);
                var scenarios=data.Scenarios.Select(mapped=>{
                    var state=receipt.States.Single(s=>s.Scenario==mapped.CoreScenario);
                    var metrics=mapped.Metrics.Where(x=>allowed.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
                    if((state.CertificateThermalState?.RawHeatingDemand ?? state.UsefulHeatingDemand) is {} hwb) metrics["HWB"]=new("HWB",hwb.ToArray(),"kWh");
                    if(receipt.NwgReferenceDemandStates?.SingleOrDefault(x=>x.Scenario==state.Scenario) is {} thermal)
                    {
                        metrics["HWB"]=new("HWB",thermal.RawHeatingDemand.ToArray(),"kWh");
                        // Keep the raw B8110/table value distinct from the §7.2.7 normalized value.
                        if(state.Scenario is H5050ScenarioKind.ReferenceVentilationReferenceClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate)
                        {
                            metrics["HWBRef"]=new("HWBRef",thermal.RawHeatingDemand.ToArray(),"kWh");
                            metrics["HWBRefNormalized"]=new("HWBRefNormalized",thermal.RawHeatingDemand.ToArray().Select(v=>v*thermal.ComputedReferenceHeightFactor).ToArray(),"kWh");
                        }
                    }
                    if((state.CertificateThermalState?.RawCoolingDemand ?? state.UsefulCoolingDemand) is {} kb) metrics["KB"]=new("KB",kb.ToArray(),"kWh");
                    if(state.SettledEquipmentIndicators is not null && state.CoolingAllocation is {} shortfall) metrics["UnallocatedCooling"]=new("UnallocatedCooling",shortfall.Months.Select(m=>m.Unallocated).ToArray(),"kWh");
                    if(state.HumidificationFinalEnergy is {} bef) metrics["BefEB"]=new("BefEB",bef.ToArray(),"kWh");
                    if(state.HeatingFan is {} hf) metrics["VentilationHeatingEnergy"]=new("VentilationHeatingEnergy",hf.ToArray(),"kWh");
                    if(state.CoolingFan is {} cf) metrics["VentilationCoolingEnergy"]=new("VentilationCoolingEnergy",cf.ToArray(),"kWh");
                    return mapped with{Metrics=metrics,IsComplete=false,AutomaticCompliance=false,RequirementChecks=Array.Empty<EawRequirementCheckData>()};
                }).ToArray();
                // Preserve independent Ref/Zul provenance separately from the Actual-only receipt.
                // Eq.84 remains annual RK arithmetic, never a monthly physical carrier posting.
                EawNwgIndependentAllowableDesign? Design(H5050MaximumReferenceDiagnostic.Receipt? q)=>q is null?null:
                    new(q.HeatingPowerKw,q.CombinedPowerKw,q.AllowableLt,q.ReferenceLv);
                var zul=receipt.NwgUnifiedAllowable;
                var comparisonEvidence=new EawNwgIndependentComparisonData(receipt.States.Where(st=>st.Scenario is not
                    (H5050ScenarioKind.RealReferenceClimate or H5050ScenarioKind.RealSiteClimate)).Select(st=>
                    new EawNwgIndependentComparisonState(st.Scenario,st.IndependentPlantSource,st.ComparativeLedgerIndicators is not null,st.Blockers){MechanicalReference=st.MechanicalReference}).ToArray(),
                    Design(zul?.ReferenceClimate),Design(zul?.SiteClimate),zul?.AnnualReferenceRequirement,
                    (zul?.Holds??Array.Empty<string>()).Concat(receipt.NwgReferenceDemandHolds??Array.Empty<string>()).ToArray())
                    {ReferenceDemandStates=receipt.NwgReferenceDemandStates,HeightCorrectedRequirement=zul?.HeightCorrectedRequirement,AnnualReferenceCoolingLimit=receipt.NwgAllowableHeating?.AnnualReferenceCoolingLimit,
                    ReferenceHeatingDesign=Design(zul?.IndependentReferenceHeating?.ReferenceClimate),AnnualRequirementAdmission=receipt.AnnualRequirementAdmission,
                    ReferenceHeatingRkSpecific=zul?.IndependentReferenceHeating is {} h ? h.ReferenceClimate.Scenario.HeatingEnergyDemand.AnnualSum/h.ReferenceClimate.Scenario.GrossFloorAreaSquareMetres:null,
                    ReferenceHeatingSkSpecific=zul?.IndependentReferenceHeating is {} hsk ? hsk.SiteClimate.Scenario.HeatingEnergyDemand.AnnualSum/hsk.SiteClimate.Scenario.GrossFloorAreaSquareMetres:null};
                return new(data with {Scenarios=scenarios,CalculationProfileId="REF11T-AP-ComparativeServices-v1",IsComplete=false,Status="Partial",ActualPairValidatedProduction=run.H5050FinalEnergy?.ActualPairValidatedProduction,EquipmentOnlyActualAdmission=receipt.EquipmentOnlyActualAdmission,NwgIndependentComparison=comparisonEvidence,SixStateProduction=run.SixStateProduction});
        }
        if(run.InstalledCatalogExecution is {} catalog)
        {
            var mapped=AustrianEnergyAssessmentCoordinator.MaterializeCatalogExecution(model,catalog,fingerprint);
            return new(mapped.Result.Data!,mapped.ReferenceCompatible);
        }
        if(request.InstalledCatalogInputs?.IncludeActualOnlyServices==true || request.InstalledPhysicalSelection?.ClimateAndAssessment.IncludeActualOnlyServices==true)
        {
            var data=AustrianEnergyAssessmentCoordinator.MaterializeResult(model,run,fingerprint,false);
            return new(data with {CalculationProfileId=H5050CatalogComparisonEnergy.OfficeServicesProfileId,IsComplete=false,Status="Partial",SixStateProduction=run.SixStateProduction});
        }
        if(run.InstalledPhysicalSixStateExecution is {} six)
        {
            var mapped=AustrianEnergyAssessmentCoordinator.MaterializeInstalledSixStateExecution(model,six);
            return new(mapped.Result.Data! with {SixStateProduction=run.SixStateProduction},mapped.ReferenceCompatible,mapped.HebStudy);
        }
        if(run.InstalledPhysicalActual is {} actual)
        {
            if(run.Exception is not null)throw new InvalidOperationException(run.Exception.Message,run.Exception);
            var mapped=AustrianEnergyAssessmentCoordinator.MaterializeInstalledExecution(model,run,actual);
            return new(mapped.Result.Data! with {SixStateProduction=run.SixStateProduction},mapped.ReferenceCompatible,mapped.HebStudy);
        }
        var native=AustrianEnergyAssessmentCoordinator.MaterializeResult(model,run,fingerprint,false);
        return new(run.Exception is null || run.NationalAssessment is not null ? native with {SixStateProduction=run.SixStateProduction}:native);
    }

    /// <summary>Run national H5050 from the final EPB Model. Imported selections
    /// provide declarations only. The national transaction has no comparison owner.</summary>
    public static EawOrchestrationResult CalculateNationalMonthly(EawModel model,
        CancellationToken cancellationToken=default,IProgress<EawCalculationProgress>? progress=null)
    {
        ArgumentNullException.ThrowIfNull(model);
        cancellationToken.ThrowIfCancellationRequested();
        if(model.CoreProject is null||model.AuthoringRoute!="AT_NORMATIVE"||model.IsPlaceholder||
           !model.IsAuthoringReady||model.PhysicalResearchOnly||model.RegulatoryPartitions.Count>1||
           model.HebStudy is not null||model.CanonicalH505xNumericalAdapter is null||
           model.InstalledCatalogInputs is not null||model.Systems?.PassiveAhuCoupling==true)
            throw new InvalidOperationException("National monthly execution requires a finalized Austrian model and physical equipment rows.");
        if(model.InstalledT59ApSelection is not null)T59AuthoringRuntime.RequireModel(model);
        var request=CanonicalH505xCalculateRuntime.ReleaseMonthlyServices(model,PrepareNativeRequest(model));
        var physical=model.InstalledPhysicalSelection?.Freeze();
        if(physical is not null)request=physical.BindNationalOperatingInputs(request);
        var assessment=physical?.ClimateAndAssessment;
        request=EawSiteDesignTemperature.BindImported(request,
            assessment?.SiteDesignOutdoorTemperatureCelsius??model.InstalledT59ApSelection?.SiteDesignTemperatureCelsius,
            assessment?.SourceId??model.InstalledT59ApSelection?.SourceId);
        if(assessment?.ElectricityMonthlyFactors is {} factors)
        {
            if(request.ExternalMonthlyConversionFactors.Count!=0)
                throw new InvalidOperationException("Competing monthly conversion factor owners.");
            request=request with {ExternalMonthlyConversionFactors=new[]{factors}};
        }
        var plant=model.InstalledT59ApSelection?.InstalledPlant();
        if(model.InstalledT59ApSelection is not null&&plant is null)
            throw new InvalidOperationException("Missing physical fuel cell or DHW owner.");
        return new At2025EawCalculationOrchestrator().CalculateNationalMonthly(request,plant,
            assessment?.LocalHeatPumpEquipment,cancellationToken,progress);
    }

    /// <summary>Single source-materialization path shared with the explicit comparison input.</summary>
    internal static EawCalculationRequest PrepareNativeRequest(EawModel model)
    {
        using var pvScope=EpbExecutionProfiler.Measure("Native.PVInputResolution");
        var photovoltaicDefinitions = MaterializePhotovoltaicDefinitions(model);
        pvScope.Dispose();
        using var hScope=EpbExecutionProfiler.Measure("Native.H5056StaticFreeze");
        var groupedGraph=model.CanonicalH505xNumericalAdapter?.GroupedCanonicalGraph;
        var commonMonthlySource=BuildingModelComponentRuntime.BindDeclaredCommonMonthlySource(
            model.Systems,groupedGraph,model.ValueFingerprint);
        if(commonMonthlySource is not null&&(model.AuthoringRoute!="AT_NORMATIVE"||model.CoreProject is null||
            model.PhysicalResearchOnly||model.RegulatoryPartitions.Count>1))
            throw new InvalidOperationException("EAW-COMMON-MONTHLY-H5056-OWNER: ordinary native monthly project required.");
        var nativeH5056 = commonMonthlySource is null
            ? En15316Part4NativeH5056Runtime.Bind(model.Systems,model.HeatingDhwDefinitions,model.NativeEn48Candidates)
            : En15316Part4NativeH5056Runtime.BindCommonMonthly(model.Systems!,groupedGraph!,
                model.HeatingDhwDefinitions,commonMonthlySource,model.NativeEn48Candidates);
        hScope.Dispose();
        // Guard against energy receipts that are not rooted in the one frozen Zone Manager
        // configuration. No late-static supplier resolution or heuristic matching.
        if(model.NativeDistrictEnergyCandidates.Count>0)
        {
            var networks=model.Systems?.FrozenDistrictEnergyNetworks ??
                Array.Empty<IVANCALC.Epb.Core.TechnicalSystems.En15316Part45FrozenDistrictEnergyContract>();
            foreach(var receipt in model.NativeDistrictEnergyCandidates)
            {
                if(receipt is null || networks.Count(n=>
                    n.Authoring.DistrictEnergySystemId==receipt.Frozen.Authoring.DistrictEnergySystemId &&
                    n.Authoring.SystemSetId==receipt.Frozen.Authoring.SystemSetId &&
                    ReferenceEquals(n,receipt.Frozen))!=1)
                    throw new InvalidOperationException("EN45-6E3-ZONE_MANAGER: numerical supplier receipts must reference exactly one frozen Zone Manager contract instance");
                IVANCALC.Epb.Core.TechnicalSystems.En15316Part45FrozenDistrictEnergyValidator.Validate(receipt.Frozen);
            }
        }
        if(model.NativeEn48Candidates.Count>0)
        {
            var frozen=model.Systems?.FrozenEn48Heaters ??
                Array.Empty<IVANCALC.Epb.Core.TechnicalSystems.En15316Part48FrozenHeaterContract>();
            foreach(var item in model.NativeEn48Candidates)
                if(item is null || frozen.Count(x=>x.Authoring.HeaterId==item.HeaterId &&
                    x.Authoring.SystemSetId==item.SystemSetId &&
                    x.Authoring.InstallationRoomId==item.ZoneId &&
                    x.Authoring.ZoneManagerSourceReference==item.FrozenGeneratorReceipt)!=1)
                    throw new InvalidOperationException("EN48-6F3-FROZEN_OWNER: source H5050 candidate not rooted in one Zone Manager heater");
        }
        // R14: use ONLY the Zone Manager-frozen native Stage H generator
        // and independently solved hourly duties. Reject competing source owners.
        var r14Requested=model.DirectGenerationCircuitPlans.Count>0 ||
            model.DirectGeneratorWeather.Count>0;
        var r15Requested=model.SharedStorageCircuitPlans.Count>0 ||
            model.SharedStorageWeather.Count>0 ||
            model.PotableDraws.Count>0 ||
            model.ThermalReferenceCelsius.HasValue;
        var r14GraphSources=model.HvacSourceYears;
        IReadOnlyDictionary<IVANCALC.Eaw.Core.Model.ClimateBasis,
            IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger.Plan> r14PhysicalPlans=
            new Dictionary<IVANCALC.Eaw.Core.Model.ClimateBasis,
                IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger.Plan>();
        string? r14Status=null;
        if(r14Requested)
        {
            if(r15Requested)
                r14Status="HOLD: R14_R15_COMPETING_SOURCE_OWNERS";
            else if(r14GraphSources.Count>0 || model.NativeHourlyCircuitSourceYears.Count>0)
            {
                // A competing owner invalidates the entire R14 proof chain;
                // do not retain an otherwise individually closed R13 receipt.
                r14GraphSources=new Dictionary<IVANCALC.Eaw.Core.Model.ClimateBasis,
                    IVANCALC.Eaw.Orchestration.NativeHvacGraph.SourceYear>();
                r14Status="HOLD: R14_MULTIPLE_HOURLY_SOURCE_OWNERS";
            }
            else if(model.HvacGraph is null)
                r14Status="HOLD: R14_FROZEN_GENERATOR_GRAPH_MISSING";
            else if(model.Systems?.Heating.Count!=1 ||
                model.Systems.Heating[0].Data?.ResolvedGenerationPlant is not { } r14Plant)
                r14Status="HOLD: R14_SINGLE_FROZEN_ZONE_MANAGER_PLANT_REQUIRED";
            else
            {
                var executed=NativeDirectGenerationBridge.TryExecute(
                    model.HvacGraph,r14Plant,
                    model.DirectGenerationCircuitPlans,
                    model.DirectGeneratorWeather);
                if(executed.SourceDrivenGraphClosed)
                {
                    r14GraphSources=executed.GeneratorSourceYears;
                    r14PhysicalPlans=model.DirectGenerationCircuitPlans;
                }
                r14Status=executed.SourceDrivenGraphClosed?executed.PostingStatus:
                    "HOLD: "+string.Join("; ",executed.Blockers);
            }
        }
        // R15: execute frozen shared generator + storage, not direct generator
        // bypass. Site/reference are separate physical yearly dispatches. The
        // R13 graph receipts are always non-posting and never upgrade H5050.
        string? r15Status=null;
        if(r15Requested)
        {
            if(r14Requested || model.HvacSourceYears.Count>0 ||
                model.NativeHourlyCircuitSourceYears.Count>0)
            {
                r14GraphSources=new Dictionary<IVANCALC.Eaw.Core.Model.ClimateBasis,
                    IVANCALC.Eaw.Orchestration.NativeHvacGraph.SourceYear>();
                r14PhysicalPlans=new Dictionary<IVANCALC.Eaw.Core.Model.ClimateBasis,
                    IVANCALC.Eaw.Orchestration.SharedThermalServiceLedger.Plan>();
                r14Status="HOLD: R14_R15_COMPETING_HOURLY_SOURCE_OWNERS";
                r15Status="HOLD: R15_COMPETING_HOURLY_SOURCE_OWNERS";
            }
            else if(model.HvacGraph is null)
                r15Status="HOLD: R15_FROZEN_STORAGE_GRAPH_MISSING";
            else if(model.ThermalReferenceCelsius is not { } reference)
                r15Status="HOLD: R15_THERMAL_ENTHALPY_REFERENCE_REQUIRED";
            else if(model.Systems?.Heating is not { Count: 1 } r15HeatingSystems ||
                r15HeatingSystems[0].Data?.ResolvedGenerationPlant is not { } plant15 ||
                r15HeatingSystems[0].Data?.ResolvedHourlyStorage is not { } store15)
                r15Status="HOLD: R15_SINGLE_FROZEN_ZONE_MANAGER_PLANT_AND_STORAGE_REQUIRED";
            else
            {
                var executed=NativeSharedStorageDispatchBridge.TryExecute(
                    model.HvacGraph,plant15,store15,
                    model.SharedStorageCircuitPlans,
                    model.SharedStorageWeather,
                    model.PotableDraws,reference);
                if(executed.SourceDrivenGraphClosed)
                {
                    r14GraphSources=executed.SourceYears;
                    r14PhysicalPlans=model.SharedStorageCircuitPlans;
                }
                r15Status=executed.SourceDrivenGraphClosed?executed.PostingStatus:
                    "HOLD: "+string.Join("; ",executed.Blockers);
            }
        }
        var request = new EawCalculationRequest(
            model.CoreProject!, model.ClimateBasis, model.OpaqueSolarInputs, null,
            model.LightingDefinitions, nativeH5056.Definitions,
            EawCalculationPolicies.Production(model.ThermalBridgeMethod),
            12, null, model.RltDefinitions, model.CoolingDefinitions, photovoltaicDefinitions,
            model.CalculationClimateOverride, model.MonthlyEnergyNeedOverride)
        { SharedMonthlyPlan=model.SharedMonthlyPlan,IndependentMonthlyPlantGroups=model.IndependentMonthlyPlantGroups,
          OrdinaryDistrictEvidence=model.OrdinaryDistrictEvidence?.Freeze(),
          GroupedCanonicalGraph=model.CanonicalH505xNumericalAdapter?.GroupedCanonicalGraph,
          GroupedNwgNetworkEvidence=model.CanonicalH505xNumericalAdapter?.GroupedNwgNetworkEvidence,
          CommonMonthlyHeatingSource=commonMonthlySource,
          NativeR13HvacGraph=model.HvacGraph,
          NativeR13HvacSourceYears=r14GraphSources,
          NativeSharedThermalServicePlansByClimate=r14PhysicalPlans,
          NativeR14DirectGenerationStatus=r14Status,
          NativeR15SharedStorageDispatchStatus=r15Status,
          NativeHourlyCircuitSourceYears=model.NativeHourlyCircuitSourceYears,
          NativeHourlyPumpThermalRoutings=model.Systems?.PumpRoutings ??
                Array.Empty<IVANCALC.Eaw.Orchestration.NativeHourlyCircuitGenerator.PumpRouting>(),
          NativePumpHydraulicControls=model.Systems?.PumpControls ??
                Array.Empty<IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.PumpControl>(),
          NativeCircuitHydraulicControls=model.Systems?.CircuitControls ??
                Array.Empty<IVANCALC.Eaw.Orchestration.NativeHourlyHydraulicSolver.CircuitControl>(),
          NativeFrozenPumps=model.Systems?.FrozenPumps ??
                Array.Empty<IVANCALC.Eaw.Orchestration.NativePumpSourceClosure.FrozenPump>(),
          NativeBoilerCandidates=model.NativeBoilerCandidates,
          NativeHeatPumpCandidates=model.NativeHeatPumpCandidates,
          NativeAcceptedHydronicPumpCandidates=model.NativePumpCandidates,
          NativeAcceptedLuminaireCandidates=model.NativeLightingCandidates,
          NativeSharedHeatPumpPlantEvidence=model.NativeSharedPlantEvidence,
          NativeDistrictEnergyCandidates=model.NativeDistrictEnergyCandidates,
          NativeEn48HeatingCandidates=model.NativeEn48Candidates,
          NativeAhuElectricalPostings=model.NativeJ3AhuElectricalPostings,
          UnifiedVentilationPostings=model.NativeJ4UnifiedVentilationPostings,
          ActivateNativeEn48InNationalCalculate=model.NativeEn48Candidates.Count>0 };
        if(model.ClimateContext is {DeclaredSiteDesignTemperatureCelsius:double nat} climate)
        {
            if(climate.Mode!=IVANCALC.Eaw.BuildingIntegration.EawClimateModeKind.AtNormative || climate.CadastralCommunityNumber is not int kgnr || climate.ElevationMetres is not double elev ||
                string.IsNullOrWhiteSpace(climate.DeclaredSiteDesignTemperatureSource))throw new InvalidOperationException("Invalid declared site design temperature authority.");
            var design=new EawSiteDesignTemperature(nat,kgnr,elev,climate.DeclaredSiteDesignTemperatureSource);
            design.ValidateForLocation(model.CoreProject!.Location);
            request=request with {SiteDesignTemperature=design};
        }
        return AhuHeatingSources.BindRequest(model.Systems,request);
    }

    internal static IReadOnlyList<EawPhotovoltaicDefinition> MaterializePhotovoltaicDefinitions(EawModel model)
    {
        var physicalSystems = model.PhotovoltaicDefinitions
            .Where(x => x.IndependentTechnicalGeneration && x.SourceInputsClosed && x.TotalAreaSquareMetres > 0.0)
            .ToArray();
        // Duplicate GH references to the SAME Rhino document face must not credit that
        // area twice on the common building electricity bus. Do not deduplicate by
        // GeometrySignature: that fingerprint is derived from area/normal in some legacy
        // routes, so two separate identical panels could otherwise be rejected.
        // Detached and numeric-only authoring has no authoritative document-face ID.
        var duplicateFace = physicalSystems.SelectMany(pv => pv.PvSurfaces)
            .Where(face => !string.IsNullOrWhiteSpace(face.PhysicalReferenceId))
            .GroupBy(face => face.PhysicalReferenceId!, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateFace is not null)
            throw new InvalidOperationException(
                $"The same Rhino document PV face '{duplicateFace.Key}' is referenced {duplicateFace.Count()} times by building-bus PV definitions. Remove duplicate references before energy calculation.");
        return physicalSystems.Select((pv, pvIndex) =>
            {
                foreach (var surface in pv.PvSurfaces)
                {
                    if (surface.TiltDegrees > 90.0 + 1e-9 || surface.ActiveNormalZ is < -1e-9)
                        throw new InvalidOperationException($"PV active face points downward (tilt={surface.TiltDegrees:0.###}°, normalZ={surface.ActiveNormalZ?.ToString("0.######") ?? "unknown"}). Reverse the Rhino surface normal; AT_NORMATIVE does not silently fold a downward face to an upward face.");
                }
                return new EawPhotovoltaicDefinition(
                    pv.PvSurfaces.Select((surface, surfaceIndex) => new EawPhotovoltaicSurfaceDefinition(
                        new ElementId($"PV_PHASE67_{pvIndex:D3}_{surfaceIndex:D3}_{EawFingerprint.Of(new { surface.GeometrySignature, surface.AreaSquareMetres, surface.AzimuthDegrees, surface.TiltDegrees, surface.ActiveNormalX, surface.ActiveNormalY, surface.ActiveNormalZ })[..12]}"),
                        surface.AreaSquareMetres, surface.AzimuthDegrees, surface.TiltDegrees)).ToArray(),
                    pv.TechnologyId, pv.InstallationType, pv.ModuleEfficiency, pv.SystemPerformanceFactor,
                    pv.SourceInputsClosed, pv.SourceNote + $" Active-face geometry: {string.Join("; ", pv.PvSurfaces.Select(x => $"A={x.AreaSquareMetres:0.###}m² tilt={x.TiltDegrees:0.###}° az={x.AzimuthDegrees:0.###}° dir={x.ActiveFaceDirection}"))}.", pv.PhysicalPeakPowerKilowatts);
            }).ToArray();
    }

    private static EawCalculationResultData CalculateMixed(
        EawModel model,
        string fingerprint,
        IProgress<EawCalculationProgress>? progress,
        CancellationToken cancellationToken)
    {
        // Phase 7.23.11: physical electricity assets are building-level, not regulatory-partition-owned.
        // Keep only genuinely unresolved legal/thermal semantics fail-closed. Independent technical PV
        // and battery metadata are applied once after WG/NWG scenario aggregation.
        if (model.PhotovoltaicDefinitions.Any(x => !x.IndependentTechnicalGeneration))
            throw new InvalidOperationException("Mixed-use legal-route PV requires an explicit future SolG/Komp/Opt regulatory allocation. Use independent physical PV for the shared building electrical bus; no legal credit is duplicated across partitions.");
        ValidateMixedSolarThermalOwnership(model);
        if (model.ChpDefinitions.Count > 0)
            throw new InvalidOperationException("Mixed-use CHP/fuel-cell requires explicit Heating/DHW thermal dispatch topology before electrical co-generation can enter the shared building bus. Rated kW is not converted to monthly yield implicitly.");

        var partitionResults = new List<(EawRegulatoryPartition Partition, EawCalculationResultData Result)>();
        var total = model.RegulatoryPartitions.Count;
        for (var i = 0; i < total; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var partition = model.RegulatoryPartitions[i];
            progress?.Report(EawCalculationProgress.Create($"Mixed-use {partition.PartitionId}", i, total));
            var partitionModel = CreatePartitionModel(model, partition);
            var partitionMonthlyOverride = FilterMonthlyEnergyNeedOverride(model.MonthlyEnergyNeedOverride, partition.ZoneIds);
        var request = new EawCalculationRequest(
                partition.Project, model.ClimateBasis, partition.OpaqueSolarInputs, null,
                partition.LightingDefinitions, partition.HeatingDhwDefinitions,
                EawCalculationPolicies.Production(model.ThermalBridgeMethod),
                12, null, partition.RltDefinitions, partition.CoolingDefinitions, Array.Empty<EawPhotovoltaicDefinition>(),
                model.CalculationClimateOverride, partitionMonthlyOverride);
            var outcome = new At2025EawCalculationOrchestrator().CalculateMonthlyBasis(request, cancellationToken, progress);
            var partitionFingerprint = EawFingerprint.Of(new { fingerprint, partition.PartitionId, partition.Project.ProjectId });
            var data = AustrianEnergyAssessmentCoordinator.MaterializeResult(partitionModel, outcome, partitionFingerprint, false);
            partitionResults.Add((partition, data));
        }
        return AggregateMixed(model, fingerprint, partitionResults);
    }


    /// <summary>
    /// A collector attached to a single explicitly identified service owner may cross the
    /// WG/NWG regulatory partition boundary without being duplicated. This gate checks that
    /// Stage C has actually materialized the validated H5056 renewable route for that owner.
    /// It never invents a shared thermal allocation across several H5056 zone definitions.
    /// </summary>
    internal static void ValidateMixedSolarThermalOwnership(EawModel model)
    {
        if (model.SolarThermalDefinitions.Count == 0) return;
        if (model.SolarThermalDefinitions.Count != 1)
            throw new InvalidOperationException("Mixed-use solar thermal requires one explicitly owned collector system; multiple collectors need a validated allocation model.");
        var solar = model.SolarThermalDefinitions[0];
        if (string.IsNullOrWhiteSpace(solar.ServedZoneId) || !solar.SourceInputsClosed ||
            !solar.H5056ExecutionRouteSupported)
            throw new InvalidOperationException("Mixed-use solar thermal requires an explicit zone owner and a source-closed executable H5056 route.");
        var ownerDefinition = model.HeatingDhwDefinitions.Where(x => x.ZoneId.Value == solar.ServedZoneId).ToArray();
        if (ownerDefinition.Length != 1 ||
            ownerDefinition[0].Preset != H5056HeatingDhwPreset.EfhSolarThermalWoodChip ||
            Math.Abs((ownerDefinition[0].Overrides?.SolarCollectorAreaSquareMetres ?? 0.0) - solar.CollectorAreaSquareMetres) > 1e-7 ||
            model.RegulatoryPartitions.Count(x => x.ZoneIds.Contains(solar.ServedZoneId, StringComparer.Ordinal)) != 1)
            throw new InvalidOperationException("Mixed-use collector owner must match exactly one regulatory partition and one materialized EFH wood-chip H5056 solar route with the complete physical collector area. No pro-rata or duplicated allocation is permitted.");
    }

    private static EawMonthlyEnergyNeedOverride? FilterMonthlyEnergyNeedOverride(
        EawMonthlyEnergyNeedOverride? source,
        IReadOnlyList<string> zoneIds)
    {
        if (source is null) return null;
        var owned = zoneIds.ToHashSet(StringComparer.Ordinal);
        var rows = source.Zones.Where(x => owned.Contains(x.ZoneId.Value)).ToArray();
        if (rows.Length != owned.Count)
            throw new InvalidOperationException($"Monthly energy-need bridge does not cover regulatory partition exactly. Expected={owned.Count}; actual={rows.Length}.");
        return source with { Zones = rows };
    }

    private static EawModel CreatePartitionModel(EawModel host, EawRegulatoryPartition partition)
    {
        var elementIds = partition.Project.OpaqueElements.Select(x => x.Id.Value).ToHashSet(StringComparer.Ordinal);
        return host with
        {
            Summary = $"{host.Summary} / {partition.PartitionId}",
            ValueFingerprint = EawFingerprint.Of(new { host.ValueFingerprint, partition.PartitionId, partition.Project.ProjectId }),
            CoreProject = partition.Project,
            OpaqueSolarInputs = partition.OpaqueSolarInputs,
            LightingDefinitions = partition.LightingDefinitions,
            HeatingDhwDefinitions = partition.HeatingDhwDefinitions,
            RltDefinitions = partition.RltDefinitions,
            CoolingDefinitions = partition.CoolingDefinitions,
            SolarThermalDefinitions = Array.Empty<EawSolarThermalData>(),
            PhotovoltaicDefinitions = Array.Empty<EawPhotovoltaicData>(),
            BatteryDefinitions = Array.Empty<EawBatteryData>(),
            ChpDefinitions = Array.Empty<EawChpData>(),
            OpaqueSurfaceClasses = host.OpaqueSurfaceClasses.Where(x => elementIds.Contains(x.Key)).ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal),
            EnvelopeOrientationAreasM2ByElementId = host.EnvelopeOrientationAreasM2ByElementId
                .Where(x => partition.Project.OpaqueElements.Any(e => e.Id.Value == x.Key) ||
                            partition.Project.TransparentElements.Any(e => e.Id.Value == x.Key))
                .ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal),
            // Horizontal up/down is a building-level scalar in the current authoring metadata.
            // Do not duplicate it into every mixed-use regulatory partition; partition results
            // fall back to their own legacy element classification for these two summary values.
            EnvelopeHorizontalUpAreaSquareMetres = null,
            EnvelopeHorizontalDownAreaSquareMetres = null,
            RegulatoryPartitions = new[] { partition },
            UseOwnershipByZoneId = host.UseOwnershipByZoneId.Where(x => partition.ZoneIds.Contains(x.Key, StringComparer.Ordinal)).ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal),
            AuthoringDiagnostics = Array.Empty<EawDiagnosticEntry>(),
        };
    }

    private static EawCalculationResultData AggregateMixed(
        EawModel host,
        string fingerprint,
        IReadOnlyList<(EawRegulatoryPartition Partition, EawCalculationResultData Result)> partitions)
    {
        var diagnostics = partitions.SelectMany(x => x.Result.Diagnostics.Select(d => AustrianEnergyAssessmentCoordinator.PrefixPartitionDiagnostic(x.Partition.PartitionId, d))).ToList();
        diagnostics.Add(EawDiagnosticsFactory.Info("EAW-GH-MIXED-200", $"AT2025 mixed-use result aggregates {partitions.Count} independently calculated regulatory partitions by additive energy quantity; compliance remains partition-specific."));

        var scenarioIds = partitions.SelectMany(x => x.Result.Scenarios.Select(s => s.ScenarioId)).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var scenarios = new List<EawScenarioResultData>();
        foreach (var scenarioId in scenarioIds)
        {
            var rows = partitions.Select(x => (x.Partition, Scenario: x.Result.Scenarios.FirstOrDefault(s => s.ScenarioId == scenarioId))).Where(x => x.Scenario is not null).ToArray();
            if (rows.Length != partitions.Count)
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MIXED-201", $"Scenario '{scenarioId}' is missing from one or more regulatory partitions."));
                continue;
            }
            var metrics = AggregateMetrics(rows.Select(x => x.Scenario!).ToArray(), diagnostics, scenarioId);
            var ledger = rows.SelectMany(x => x.Scenario!.CarrierLedger.Select(r => r with { Path = $"[{x.Partition.PartitionId}] {r.Path}" })).ToArray();
            var requirements = rows.SelectMany(x => x.Scenario!.RequirementChecks.Select(r => r with
            {
                RegulatoryPartitionId = x.Partition.PartitionId,
                Source = $"[{x.Partition.PartitionId}] {r.Source}",
            })).ToArray();
            var coreScenario = rows[0].Scenario!.CoreScenario;
            var complete = rows.All(x => x.Scenario!.IsComplete);
            var automaticCompliance = rows.All(x => x.Scenario!.AutomaticCompliance);
            var profile = string.Join(" + ", rows.Select(x => x.Scenario!.ExecutionProfileId).Distinct(StringComparer.Ordinal));
            var completeness = string.Join(" | ", rows.Select(x => $"{x.Partition.PartitionId}: {x.Scenario!.CompletenessNote}"));
            scenarios.Add(new EawScenarioResultData(
                scenarioId, coreScenario, complete, completeness,
                rows.Sum(x => x.Scenario!.GrossFloorAreaSquareMetres), metrics, ledger, requirements, automaticCompliance, profile)
            {
                RegulatoryPartitions = rows.Select(x => new EawScenarioPartitionData(
                    x.Partition.PartitionId, x.Partition.BuildingCategory.ToString(), x.Scenario!.GrossFloorAreaSquareMetres,
                    x.Scenario.IsComplete, x.Scenario.AutomaticCompliance, x.Scenario.ExecutionProfileId)
                {
                    ZoneIds = x.Partition.ZoneIds.OrderBy(z => z, StringComparer.Ordinal).ToArray(),
                    UsageProfileIdByZoneId = x.Partition.UsageProfileIdByZoneId,
                }).ToArray(),
            });
        }

        ApplySharedMixedUseElectricityBus(host, scenarios, diagnostics);

        var closureModules = partitions.SelectMany(x => x.Result.SourceClosure.Modules.Select(m => m with { Module = $"{x.Partition.PartitionId}/{m.Module}" })).ToArray();
        var closure = new EawSourceClosureData(
            partitions.All(x => x.Result.SourceClosure.IsClosed),
            partitions.All(x => x.Result.SourceClosure.IsClosed) ? "Complete" : "FailClosedOrPartial",
            closureModules,
            partitions.SelectMany(x => x.Result.SourceClosure.InterpretationProfiles).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            "Mixed-use AT2025 closure is the conjunction of independently calculated regulatory partitions; no residential/NWG category is forced across the whole building.");
        var physical = AggregatePhysicalAnalysis(partitions.Select(x => x.Result.PhysicalAnalysis).Where(x => x is not null).Cast<EawPhysicalAnalysisData>().ToArray());
        var thermal = AggregateThermalBalance(partitions.Select(x => x.Result.ThermalBalance).Where(x => x is not null).Cast<EpbThermalBalanceResult>().ToArray());
        var expectedZoneIds = host.UseOwnershipByZoneId.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var physicalZoneIds = physical?.Zones.Select(x => x.ZoneId).OrderBy(x => x, StringComparer.Ordinal).ToArray() ?? Array.Empty<string>();
        var thermalZoneIds = thermal?.Zones.Select(x => x.ZoneId).OrderBy(x => x, StringComparer.Ordinal).ToArray() ?? Array.Empty<string>();
        if (!expectedZoneIds.SequenceEqual(physicalZoneIds, StringComparer.Ordinal))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MIXED-205", $"Physical mixed-use aggregation does not exactly cover model ZoneIds. expected={string.Join(',', expectedZoneIds)} actual={string.Join(',', physicalZoneIds)}."));
        if (!expectedZoneIds.SequenceEqual(thermalZoneIds, StringComparer.Ordinal))
            diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MIXED-206", $"Thermal mixed-use aggregation does not exactly cover model ZoneIds. expected={string.Join(',', expectedZoneIds)} actual={string.Join(',', thermalZoneIds)}."));
        var anyFailed = partitions.Any(x => x.Result.Status == "Failed");
        var completeResult = !anyFailed && closure.IsClosed && scenarios.Count == 6 && scenarios.All(x => x.IsComplete) && diagnostics.All(x => !string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase));
        return new EawCalculationResultData(
            EawGrasshopperRuntimeInfo.Release, host.ValueFingerprint, fingerprint,
            anyFailed ? "Failed" : completeResult ? "Completed" : "Partial",
            DateTimeOffset.UtcNow, completeResult, false, "Mixed",
            host.CoreProject?.RegulatoryContext.AssessmentType.ToString() ?? "Unknown",
            scenarios, closure, diagnostics, AustrianEnergyAssessmentCoordinator.CalculationProfileId)
        {
            SystemPresetManifest = host.SystemPresetManifest,
            PhysicalAnalysis = physical,
            ThermalBalance = thermal,
            ThermalSummary = thermal is null ? null : EpbThermalBalanceSummaryReader.Read(thermal),
            UseOwnershipByZoneId = host.UseOwnershipByZoneId,
            Provenance = ReportHarmonization.Collect(host),
            ReportSchemaVersion = ReportHarmonization.ReportSchemaVersion,
        };
    }

    private static void ApplySharedMixedUseElectricityBus(
        EawModel host,
        List<EawScenarioResultData> scenarios,
        List<EawDiagnosticEntry> diagnostics)
    {
        var pvDefinitions = MaterializePhotovoltaicDefinitions(host);
        var battery = host.BatteryDefinitions.FirstOrDefault();
        if (pvDefinitions.Count == 0 && battery is null) return;
        if (host.CoreProject is null)
            throw new InvalidOperationException("Shared mixed-use electrical bus requires the host CoreProject for climate/location context.");

        diagnostics.Add(EawDiagnosticsFactory.Info(
            "EAW-GH-MIXED-ELBUS-200",
            "Mixed-use technical electricity is resolved on one physical building bus after independent regulatory-partition calculations. PV self-consumption/export/grid import are building-level technical indicators; normative EEB/PEB and compliance remain partition-specific and are not silently reallocated."));

        if (battery is not null)
            diagnostics.Add(EawDiagnosticsFactory.Info(
                "EAW-GH-MIXED-ELBUS-201",
                $"One building-level battery is retained on the shared electrical bus (usable capacity={battery.UsableCapacityKilowattHours:0.###} kWh). The current battery dispatch contract is source-open, therefore charge/discharge/loss remain zero and no storage benefit is invented."));

        var repository = pvDefinitions.Count > 0 ? new At2025ClimateDataRepository() : null;
        var climateCache = new Dictionary<ClimateBasis, ClimateResult>();
        var electricityCo2KgPerKwh = H5050ConversionFactorCatalog.Resolve(H5050EnergyCarrier.Electricity)
            .CarbonDioxideEquivalentGramsPerKilowattHour / 1000.0;

        for (var scenarioIndex = 0; scenarioIndex < scenarios.Count; scenarioIndex++)
        {
            var scenario = scenarios[scenarioIndex];
            var metrics = scenario.Metrics.ToDictionary(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase);
            var ledger = scenario.CarrierLedger.ToList();

            var demand = metrics.TryGetValue("GridElectricityImport", out var gridBefore)
                ? gridBefore.Values.ToArray()
                : Enumerable.Range(0, 12).Select(month => ledger
                    .Where(x => !x.IsExport && x.Carrier == H5050EnergyCarrier.Electricity)
                    .Sum(x => Math.Max(0.0, x.Values[month]))).ToArray();

            var pvGross = pvDefinitions.Count == 0
                ? new double[12]
                : CalculateSharedPhotovoltaicGeneration(host, pvDefinitions, scenario.CoreScenario, repository!, climateCache);

            var gridAfter = new double[12];
            var pvSelfUse = new double[12];
            var pvExport = new double[12];
            for (var month = 0; month < 12; month++)
            {
                var allocation = H5050OnSiteElectricitySemantics.AllocateMonth(demand[month], 0.0, pvGross[month]);
                gridAfter[month] = Math.Max(0.0, demand[month] - allocation.DirectUseKilowattHours);
                pvSelfUse[month] = allocation.DirectUseKilowattHours;
                pvExport[month] = allocation.ExportKilowattHours;
            }

            metrics["GridElectricityImport"] = new EawMetricSeriesData("GridElectricityImport", gridAfter, "kWh");
            metrics["PVGeneration"] = new EawMetricSeriesData("PVGeneration", pvGross, "kWh");
            metrics["PVSelfConsumed"] = new EawMetricSeriesData("PVSelfConsumed", pvSelfUse, "kWh");
            metrics["PVTechnicalExport"] = new EawMetricSeriesData("PVTechnicalExport", pvExport, "kWh");
            metrics["PVSelfConsumptionRate"] = new EawMetricSeriesData("PVSelfConsumptionRate",
                Enumerable.Range(0, 12).Select(i => pvGross[i] > 1e-12 ? 100.0 * pvSelfUse[i] / pvGross[i] : 0.0).ToArray(), "%");
            metrics["PVSelfSufficiencyRate"] = new EawMetricSeriesData("PVSelfSufficiencyRate",
                Enumerable.Range(0, 12).Select(i => demand[i] > 1e-12 ? 100.0 * pvSelfUse[i] / demand[i] : 0.0).ToArray(), "%");

            if (metrics.TryGetValue("CO2eqTechnical", out var co2Technical) && co2Technical.Values.Count == 12)
            {
                metrics["CO2eqTechnical"] = new EawMetricSeriesData("CO2eqTechnical",
                    Enumerable.Range(0, 12)
                        .Select(i => Math.Max(0.0, co2Technical.Values[i] - pvSelfUse[i] * electricityCo2KgPerKwh))
                        .ToArray(), "kg");
            }

            var usableCapacity = battery?.UsableCapacityKilowattHours ?? 0.0;
            metrics["BatteryUsableCapacity"] = new EawMetricSeriesData("BatteryUsableCapacity", Enumerable.Repeat(usableCapacity, 12).ToArray(), "kWh");
            metrics["BatteryChargeTechnical"] = new EawMetricSeriesData("BatteryChargeTechnical", new double[12], "kWh");
            metrics["BatteryDischargeTechnical"] = new EawMetricSeriesData("BatteryDischargeTechnical", new double[12], "kWh");
            metrics["BatteryLossTechnical"] = new EawMetricSeriesData("BatteryLossTechnical", new double[12], "kWh");

            if (pvDefinitions.Count > 0)
            {
                ledger.Add(new EawCarrierLedgerRowData(
                    "[Shared electrical bus] PV technical generation",
                    H5050EnergyCarrier.Electricity,
                    H5050EnergyUse.PhotovoltaicTechnicalGeneration,
                    true,
                    "PHASE7.23.11_SHARED_BUILDING_ELECTRICAL_BUS",
                    pvGross));
            }

            scenarios[scenarioIndex] = scenario with { Metrics = metrics, CarrierLedger = ledger };
        }
    }

    private static double[] CalculateSharedPhotovoltaicGeneration(
        EawModel host,
        IReadOnlyList<EawPhotovoltaicDefinition> photovoltaicDefinitions,
        H5050ScenarioKind scenario,
        At2025ClimateDataRepository repository,
        IDictionary<ClimateBasis, ClimateResult> climateCache)
    {
        var basis = scenario is H5050ScenarioKind.RealSiteClimate or H5050ScenarioKind.ReferenceVentilationSiteClimate or H5050ScenarioKind.AllowableSiteClimate
            ? ClimateBasis.Site
            : ClimateBasis.Reference;

        ClimateResult climate;
        if (host.CalculationClimateOverride is not null)
        {
            climate = host.CalculationClimateOverride;
        }
        else if (!climateCache.TryGetValue(basis, out climate!))
        {
            var surfaces = photovoltaicDefinitions.SelectMany(x => x.Surfaces)
                .Select(x => new SurfaceOrientation(x.SurfaceId, x.AzimuthDegrees, x.TiltDegrees))
                .ToArray();
            climate = new At2025ClimateService(repository).Resolve(new ClimateServiceRequest(
                basis,
                basis == ClimateBasis.Site ? host.CoreProject!.Location.CadastralCommunityNumber : null,
                basis == ClimateBasis.Site ? host.CoreProject!.Location.ElevationMetres : null,
                surfaces));
            climateCache[basis] = climate;
        }

        var monthly = new double[12];
        foreach (var pv in photovoltaicDefinitions)
        {
            foreach (var surface in pv.Surfaces)
            {
                SurfaceIrradiationResult irradiation;
                try
                {
                    irradiation = climate.GetSurface(surface.SurfaceId);
                }
                catch (KeyNotFoundException ex)
                {
                    throw new InvalidOperationException(
                        $"Shared mixed-use PV surface '{surface.SurfaceId.Value}' has no incident-irradiation series in climate '{climate.Provenance.PackageRelease}'. Re-materialize the climate bridge with the PV surfaces; no orientation-independent yield is invented.", ex);
                }
                var peakPower = pv.DeclaredPeakPowerKilowatts.HasValue
                    ? pv.DeclaredPeakPowerKilowatts.Value * surface.AreaSquareMetres / pv.TotalAreaSquareMetres
                    : surface.AreaSquareMetres * pv.ModuleEfficiency;
                for (var month = 0; month < 12; month++)
                    monthly[month] += H5056NormativeEquationKernel.PhotovoltaicGrossYield(
                        peakPower,
                        irradiation.MonthlyIrradiationKWhPerSquareMetre[month],
                        1.0,
                        pv.SystemPerformanceFactor);
            }
        }
        return monthly;
    }

    private static IReadOnlyDictionary<string,EawMetricSeriesData> AggregateMetrics(
        IReadOnlyList<EawScenarioResultData> scenarios,
        List<EawDiagnosticEntry> diagnostics,
        string scenarioId)
    {
        var result = new Dictionary<string,EawMetricSeriesData>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in scenarios.SelectMany(x => x.Metrics.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var rows = scenarios.Where(x => x.Metrics.ContainsKey(id)).Select(x => x.Metrics[id]).ToArray();
            if (rows.Length != scenarios.Count)
            {
                diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-MIXED-202", $"Metric '{id}' in scenario '{scenarioId}' is absent from one regulatory partition and is omitted from the mixed aggregate."));
                continue;
            }
            var unit = rows[0].Unit;
            if (rows.Any(x => !string.Equals(x.Unit, unit, StringComparison.Ordinal) || x.Values.Count != 12))
            {
                diagnostics.Add(EawDiagnosticsFactory.Error("EAW-GH-MIXED-203", $"Metric '{id}' in scenario '{scenarioId}' has incompatible units or month counts across regulatory partitions."));
                continue;
            }
            if (unit == "%")
            {
                diagnostics.Add(EawDiagnosticsFactory.Warning("EAW-GH-MIXED-204", $"Non-additive percentage metric '{id}' is omitted from mixed-use aggregation. Partition-specific values remain available in the calculation evidence."));
                continue;
            }
            var values = Enumerable.Range(0, 12).Select(m => rows.Sum(x => x.Values[m])).ToArray();
            result[id] = new EawMetricSeriesData(id, values, unit);
        }
        return result;
    }

    private static EawPhysicalAnalysisData? AggregatePhysicalAnalysis(IReadOnlyList<EawPhysicalAnalysisData> items)
    {
        if (items.Count == 0) return null;
        var zoneRows = items.SelectMany(x => x.Zones).OrderBy(x => x.ZoneId, StringComparer.Ordinal).ToArray();
        var duplicateZone = zoneRows.GroupBy(x => x.ZoneId, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicateZone is not null)
            throw new InvalidOperationException($"Mixed-use physical aggregation received duplicate stable ZoneId '{duplicateZone.Key}'. Regulatory partitions must be disjoint.");
        var surfaceRows = items.SelectMany(x => x.Surfaces).OrderBy(x => x.SurfaceElementId, StringComparer.Ordinal).ToArray();
        var duplicateSurface = surfaceRows.GroupBy(x => x.SurfaceElementId, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicateSurface is not null)
            throw new InvalidOperationException($"Mixed-use physical aggregation received duplicate surface '{duplicateSurface.Key}'. Surface ownership must be unique.");
        var buckets = items.SelectMany(x => x.OrientationBuckets).GroupBy(x => x.Direction, StringComparer.Ordinal)
            .Select(g => new EawOrientationBucketData(g.Key, g.First().AzimuthDegrees,
                g.Sum(x => x.OpaqueAreaSquareMetres), g.Sum(x => x.TransparentAreaSquareMetres),
                g.Sum(x => x.OpaqueHeatingConductanceWattsPerKelvin), g.Sum(x => x.TransparentHeatingConductanceWattsPerKelvin)))
            .OrderBy(x => x.AzimuthDegrees).ToArray();
        return new EawPhysicalAnalysisData(
            zoneRows, buckets,
            items.Sum(x => x.HorizontalUpAreaSquareMetres), items.Sum(x => x.HorizontalDownAreaSquareMetres),
            "REGULATORY_PARTITION_SUM",
            "Mixed-use physical analysis is concatenated by stable ZoneId and additive orientation/conductance quantities.")
        {
            Surfaces = surfaceRows,
        };
    }

    private static EpbThermalBalanceResult? AggregateThermalBalance(IReadOnlyList<EpbThermalBalanceResult> items)
    {
        if (items.Count == 0) return null;
        var zones = items.SelectMany(x => x.Zones).OrderBy(x => x.ZoneId, StringComparer.Ordinal).ToArray();
        if (zones.Length == 0) return null;
        var duplicateZone = zones.GroupBy(x => x.ZoneId, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicateZone is not null)
            throw new InvalidOperationException($"Mixed-use thermal aggregation received duplicate stable ZoneId '{duplicateZone.Key}'. Regulatory partitions must be disjoint.");
        var metadata = items.SelectMany(x => x.ZoneMetadataByZoneId).ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
        var result = new EpbThermalBalanceResult(
            "AT2025-MIXED", items.All(x => x.Method == items[0].Method) ? items[0].Method : EpbThermalBalanceMethod.Monthly,
            items[0].TimeBasis, "AT2025 regulatory-partition aggregation", zones,
            zones.Sum(x => x.AnnualHeatingNeedKilowattHours), zones.Sum(x => x.AnnualCoolingNeedKilowattHours),
            items.SelectMany(x => x.Diagnostics).ToArray(), items.SelectMany(x => x.Sources).Distinct().ToArray())
        {
            ZoneMetadataByZoneId = metadata,
        };
        result.Validate();
        return result;
    }

    private static EnergyAssessmentExecution Wrap(EawCalculationResultData data, Gh.CalculationStatus status, EawDiagnostics diagnostics, bool cacheHit)
    {
        var value = new EawResult(
            $"{data.Status}: scenarios={data.Scenarios.Count}; complete={data.IsComplete}; cache={(cacheHit ? "HIT" : "MISS")}; fingerprint={data.CalculationFingerprint[..Math.Min(16, data.CalculationFingerprint.Length)]}",
            data.CalculationFingerprint, false) { Data = data };
        return new EnergyAssessmentExecution(value, status, diagnostics, cacheHit);
    }
}

internal static class EawResultExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),
    };

    public static IReadOnlyList<string> Export(EawCalculationResultData data, Gh.ExportFormat format, string requestedPath,
        bool includeEvidence, EawModel? model = null, EawHourlyTraceHandle? trace = null,
        string? buildingId = null, string? variantName = null, bool includeVisualization = true)
    {
        // A connected model must identify the calculation for every monthly export,
        // not only the ZIP. Reject before writing any file.
        if (data.SixStateProduction is not null && model is not null)
        {
            var source = string.IsNullOrWhiteSpace(data.SourceModelFingerprint) ? data.ModelFingerprint : data.SourceModelFingerprint;
            if (!string.Equals(source, model.ValueFingerprint, StringComparison.Ordinal))
                throw new InvalidOperationException("MONTHLY_EXPORT_MODEL_MISMATCH: connect the EPB Model used for Calculate; recalculate after edits.");
        }
        var full = Path.GetFullPath(requestedPath);
        return format switch
        {
            Gh.ExportFormat.Csv => ExportCsv(data, EnsureDirectory(full)),
            Gh.ExportFormat.JsonEvidence => ExportJson(data, ResolveFile(full, "eaw-result.json"), includeEvidence),
            Gh.ExportFormat.PdfReportData => ExportReportData(data, ResolveFile(full, "eaw-report-data.json"), includeEvidence),
            Gh.ExportFormat.ZipEvidenceBundle => ExportZip(data, ResolveFile(full, "eaw-evidence-bundle.zip"), includeEvidence,
                model, trace, buildingId, variantName, includeVisualization),
            _ => throw new ArgumentOutOfRangeException(nameof(format)),
        };
    }

    private static IReadOnlyList<string> ExportCsv(EawCalculationResultData data, string directory)
    {
        Directory.CreateDirectory(directory);
        var files = new[]
        {
            Path.Combine(directory, "scenario-summary.csv"),
            Path.Combine(directory, "monthly-metrics.csv"),
            Path.Combine(directory, "carrier-ledger.csv"),
            Path.Combine(directory, "compliance.csv"),
        };
        File.WriteAllText(files[0], BuildScenarioSummary(data), Encoding.UTF8);
        File.WriteAllText(files[1], BuildMonthly(data), Encoding.UTF8);
        File.WriteAllText(files[2], BuildLedger(data), Encoding.UTF8);
        File.WriteAllText(files[3], BuildCompliance(data), Encoding.UTF8);
        if(H5050ProductionReporting.Build(data) is {} report)
        {
            var statePath=Path.Combine(directory,"h5050-six-state-report.csv");var requirementPath=Path.Combine(directory,"h5050-rk-requirement.csv");
            File.WriteAllText(statePath,H5050ProductionReporting.StateCsv(report),Encoding.UTF8);
            File.WriteAllText(requirementPath,H5050ProductionReporting.RequirementCsv(report),Encoding.UTF8);
            files=files.Concat(new[]{statePath,requirementPath}).ToArray();
        }
        var part1Csv=data.HourlyEn15316Part1?.Hours.Count>0
            ? Path.Combine(directory,"hourly-en15316-1-system-research-ledger.csv") : null;
        if(part1Csv is not null)
            File.WriteAllText(part1Csv,BuildEn15316Part1(data),Encoding.UTF8);
        var combinedCsv=data.HourlyGeneration?.CombinedPlants.Count>0
            ? Path.Combine(directory,"hourly-combined-dhw-tank-in-tank-research.csv") : null;
        if(combinedCsv is not null)
            File.WriteAllText(combinedCsv,BuildHourlyCombinedDhw(data),Encoding.UTF8);
        if(data.HourlyGeneration?.Plants.Count>0)
        {
            var hourlyPath=Path.Combine(directory,data.HourlyStorage?.Plants.Count>0?"hourly-generation-physical-research.csv":"hourly-generation-generator-only.csv");
            File.WriteAllText(hourlyPath,BuildHourlyGeneration(data),Encoding.UTF8);
            var storagePath=Path.Combine(directory,"hourly-storage-research-ledger.csv");
            if(data.HourlyStorage?.Plants.Count>0)
                File.WriteAllText(storagePath,BuildHourlyStorage(data),Encoding.UTF8);
            if(data.HourlyGeneration.Plants.Any(p=>p.HasResolvedHourlyCircuit))
            {
                var circuitPath=Path.Combine(directory,"hourly-heating-circuit-research.csv");
                File.WriteAllText(circuitPath,BuildHourlyHeatingCircuit(data),Encoding.UTF8);
                return files.Concat(new[]{hourlyPath,circuitPath}).Concat(data.HourlyStorage?.Plants.Count>0?new[]{storagePath}:Array.Empty<string>())
                    .Concat(combinedCsv is null?Array.Empty<string>():new[]{combinedCsv})
                    .Concat(part1Csv is null?Array.Empty<string>():new[]{part1Csv}).ToArray();
            }
            return files.Append(hourlyPath).Concat(data.HourlyStorage?.Plants.Count>0?new[]{storagePath}:Array.Empty<string>())
                .Concat(combinedCsv is null?Array.Empty<string>():new[]{combinedCsv})
                    .Concat(part1Csv is null?Array.Empty<string>():new[]{part1Csv}).ToArray();
        }
        return files.Concat(combinedCsv is null?Array.Empty<string>():new[]{combinedCsv})
            .Concat(part1Csv is null?Array.Empty<string>():new[]{part1Csv}).ToArray();
    }

    private static IReadOnlyList<string> ExportJson(EawCalculationResultData data, string file, bool includeEvidence)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var payload = includeEvidence ? data : data with { Diagnostics = Array.Empty<EawDiagnosticEntry>() };
        File.WriteAllText(file, JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8);
        return new[] { file };
    }

    private static IReadOnlyList<string> ExportReportData(EawCalculationResultData data, string file, bool includeEvidence)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var payload = includeEvidence ? data : data with { Diagnostics = Array.Empty<EawDiagnosticEntry>() };
        var preset = data.SystemPresetManifest;
        var report = new
        {
            calculation = payload,
            h5050ProductionReport = H5050ProductionReporting.Build(data),
            systemConfiguration = preset is null ? null : new
            {
                preset.AuthoringMode,
                preset.HeatingPresetId,
                preset.CoolingPresetId,
                preset.VentilationPresetId,
                preset.LightingTechnology,
                thermalBridgeMethod = preset.ThermalBridgeMethod.ToString(),
                preset.UserOverridesAllowed,
                preset.DefaultAssumptions,
                preset.SourceNote,
            },
            systemConfigurationText = preset is null ? Array.Empty<string>() : new[]
            {
                $"Authoring mode: {preset.AuthoringMode}",
                $"Heating & DHW preset: {preset.HeatingPresetId}",
                $"Cooling preset: {preset.CoolingPresetId}",
                $"Ventilation / RLT preset: {preset.VentilationPresetId}",
                $"Lighting: {preset.LightingTechnology}",
                $"Thermal bridges: {preset.ThermalBridgeMethod}",
                $"User engineering overrides allowed: {preset.UserOverridesAllowed}",
            }.Concat(preset.DefaultAssumptions.Select(x => "Default assumption: " + x)).ToArray(),
        };
        File.WriteAllText(file, JsonSerializer.Serialize(report, JsonOptions), Encoding.UTF8);
        return new[] { file };
    }

    // Stage V3.0: output-only data projection. The original native result and ledgers
    // are never altered, recomputed or posted a second time.
    private static IReadOnlyList<string> ExportZip(
        EawCalculationResultData data, string file, bool includeEvidence,
        EawModel? model = null, EawHourlyTraceHandle? trace = null,
        string? buildingId = null, string? variantName = null,
        bool includeVisualization = true)
    {
        // Native MONTHLY+EPW converts the incoming resolved EPB Model to an immutable
        // Stage-H AT systems execution model. Its fingerprint must NOT be mistaken
        // for the fingerprint of the original connected EPB Model. Both identities
        // are retained, independently checkable, and never recomputed at export.
        var sourceFingerprint = string.IsNullOrWhiteSpace(data.SourceModelFingerprint)
            ? data.ModelFingerprint : data.SourceModelFingerprint;
        if (model is not null && !string.Equals(sourceFingerprint, model.ValueFingerprint, StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"V3_EXPORT_MODEL_MISMATCH: connected Model={model.ValueFingerprint}, Result source={sourceFingerprint}, " +
                $"Result execution={data.ModelFingerprint}. Connect the exact EPB Model used for this calculation " +
                "and rerun Calculate after model edits; no ZIP was written.");
        if (trace is not null)
        {
            // The initial capture fingerprint identifies the trace session, not
            // the Result, which is finalized only after the solver and any bridge.
            // A final-result binding is written by Calculate to the source manifest.
            // An old or foreign trace is never matched by proximity/model alone.
            if (string.IsNullOrWhiteSpace(trace.ResultCalculationFingerprint) ||
                !string.Equals(data.CalculationFingerprint, trace.ResultCalculationFingerprint, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"V3_EXPORT_TRACE_MISMATCH: Trace={trace.TraceId}, capture={trace.CalculationFingerprint}, " +
                    $"bound_result={trace.ResultCalculationFingerprint}, actual_result={data.CalculationFingerprint}. " +
                    "Connect Result and Trace from the same Calculate execution; recalculate with V3.3R2 to bind legacy traces. No ZIP was written.");
            if (!string.IsNullOrWhiteSpace(trace.ModelFingerprint) &&
                !string.Equals(sourceFingerprint, trace.ModelFingerprint, StringComparison.Ordinal) &&
                !string.Equals(data.ModelFingerprint, trace.ModelFingerprint, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "V3_EXPORT_TRACE_MODEL_MISMATCH: Validation Trace source/execution Model fingerprints do not match Result. No ZIP was written.");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temporary = Path.Combine(Path.GetDirectoryName(file)!, "." + Path.GetFileName(file) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: false, entryNameEncoding: Encoding.UTF8))
            {
                // Preserve the established native ZIP contract, including all research ledgers.
                var resultEntry = archive.CreateEntry("result.json", CompressionLevel.Optimal);
                using (var outStream = resultEntry.Open())
                    JsonSerializer.Serialize(outStream, includeEvidence ? data : data with { Diagnostics = Array.Empty<EawDiagnosticEntry>() }, JsonOptions);
                AddText(archive, "scenario-summary.csv", BuildScenarioSummary(data));
                AddText(archive, "monthly-metrics.csv", BuildMonthly(data));
                AddText(archive, "carrier-ledger.csv", BuildLedger(data));
                AddText(archive, "compliance.csv", BuildCompliance(data));
                if(H5050ProductionReporting.Build(data) is {} report)
                {
                    AddText(archive,"h5050-six-state-report.csv",H5050ProductionReporting.StateCsv(report));
                    AddText(archive,"h5050-rk-requirement.csv",H5050ProductionReporting.RequirementCsv(report));
                }
                if (data.HourlyGeneration?.Plants.Count > 0)
                    AddText(archive, data.HourlyStorage?.Plants.Count > 0 ? "hourly-generation-physical-research.csv" : "hourly-generation-generator-only.csv", BuildHourlyGeneration(data));
                if (data.HourlyStorage?.Plants.Count > 0)
                    AddText(archive, "hourly-storage-research-ledger.csv", BuildHourlyStorage(data));
                if (data.HourlyGeneration?.Plants.Any(p => p.HasResolvedHourlyCircuit) == true)
                    AddText(archive, "hourly-heating-circuit-research.csv", BuildHourlyHeatingCircuit(data));
                if (data.HourlyGeneration?.CombinedPlants.Count > 0)
                    AddText(archive, "hourly-combined-dhw-tank-in-tank-research.csv", BuildHourlyCombinedDhw(data));
                if (data.HourlyEn15316Part1?.Hours.Count > 0)
                    AddText(archive, "hourly-en15316-1-system-research-ledger.csv", BuildEn15316Part1(data));
                if (data.SystemPresetManifest is not null)
                    AddText(archive, "system-configuration.json", JsonSerializer.Serialize(data.SystemPresetManifest, JsonOptions));
                AddText(archive, "manifest.json", JsonSerializer.Serialize(new
                {
                    data.Release, data.ModelFingerprint, data.SourceModelFingerprint,
                    data.CalculationFingerprint, data.CalculationProfileId,
                    data.IsComplete, exportedAtUtc = DateTimeOffset.UtcNow,
                }, JsonOptions));
                if (includeVisualization)
                    WriteVisualization(archive, data, model, trace, buildingId, variantName);
            }
            // Commit only a closed and successfully written archive. A failed export
            // leaves any previous ZIP at the requested path intact.
            File.Move(temporary, file, overwrite: true);
            return new[] { file };
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private static StreamWriter OpenVisCsv(ZipArchive archive, string file, string header)
    {
        var writer = new StreamWriter(archive.CreateEntry("visualization/" + file, CompressionLevel.Optimal).Open(), new UTF8Encoding(false), 65536);
        writer.WriteLine(header);
        return writer;
    }

    private static string VisCell(object? value)
    {
        if (value is null) return string.Empty;
        var text = value switch
        {
            double d when double.IsFinite(d) => d.ToString("R", CultureInfo.InvariantCulture),
            double => throw new InvalidDataException("Non-finite physical value cannot be exported."),
            float f when float.IsFinite(f) => f.ToString("R", CultureInfo.InvariantCulture),
            float => throw new InvalidDataException("Non-finite physical value cannot be exported."),
            bool b => b ? "true" : "false",
            IFormattable v => v.ToString(null, CultureInfo.InvariantCulture) ?? string.Empty,
            _ => value.ToString() ?? string.Empty,
        };
        return text.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0 ? text : "\"" + text.Replace("\"", "\"\"") + "\"";
    }

    private static void VisRow(TextWriter writer, params object?[] cells) =>
        writer.WriteLine(string.Join(",", cells.Select(VisCell)));

    private static string VisAzimuth(double value) => ((value % 360 + 360) % 360) switch
    {
        var d when d < 22.5 || d >= 337.5 => "N",
        var d when d < 67.5 => "NE",
        var d when d < 112.5 => "E",
        var d when d < 157.5 => "SE",
        var d when d < 202.5 => "S",
        var d when d < 247.5 => "SW",
        var d when d < 292.5 => "W",
        _ => "NW",
    };

    private static void WriteVisualization(ZipArchive archive, EawCalculationResultData data,
        EawModel? model, EawHourlyTraceHandle? trace, string? buildingId, string? variantName)
    {
        var thermal = data.ThermalBalance;
        var physical = data.PhysicalAnalysis;
        var core = model?.CoreProject;
        // EPW authoring has a canonical BuildingCreator snapshot instead of an
        // AT CoreProject. Preserve its authoritative surface/opening geometry
        // without fabricating unavailable U/g/solar-control properties.
        var buildingSnapshot = model?.ResolvedEpbModel?.BuildingModel;
        if (buildingSnapshot is not null)
            AddText(archive, "visualization/building-creator-model.json",
                JsonSerializer.Serialize(buildingSnapshot, JsonOptions));
        var zoneMetadata = thermal?.ZoneMetadataByZoneId;
        var datasets = new Dictionary<string, object?>(StringComparer.Ordinal);
        var catalog = new Dictionary<string, (string Dataset, string Scope, string Unit, string Kind, string Temporal, string Rule, string Owner, string Status)>(StringComparer.Ordinal);
        void Availability(string name, bool present, long rows, string? detail = null) =>
            datasets[name] = new { present, rows, reason = present ? null : (detail ?? "not_available_in_result_or_trace") };
        void Signal(string id, string file, string scope, string unit, string kind, string temporal, string rule, string owner, string status="physical") =>
            catalog[id] = (file, scope, unit, kind, temporal, rule, owner, status);

        int? annualHours = thermal?.Zones.Select(z => z.Hourly?.AnnualHours).FirstOrDefault(x => x.HasValue);
        int? initializationHours = thermal?.Zones.Select(z => z.Hourly?.InitializationHours).FirstOrDefault(x => x.HasValue);
        if (thermal?.Zones.Any(z => z.Hourly is { } h &&
            (h.AnnualHours != annualHours || h.InitializationHours != initializationHours)) == true)
            throw new InvalidDataException("V3_EXPORT_TIME_AXIS_MISMATCH: zone hourly axes do not agree.");
        if (annualHours is not null && annualHours is not (8760 or 8784))
            throw new InvalidDataException("V3_EXPORT_HOURS: expected 8760 or 8784 reporting hours; the original Result is unchanged.");

        var manifest = new
        {
            schema_version = 1, extension_version = 3, source = "EPB_RHINO_RESULT_EXPORT", calculation_fingerprint = data.CalculationFingerprint,
            model_fingerprint = data.ModelFingerprint, source_model_fingerprint = data.SourceModelFingerprint,
            execution_model_fingerprint = data.ModelFingerprint, calculation_profile_id = data.CalculationProfileId,
            climate_fingerprint = trace?.ClimateFingerprint,
            time_basis = annualHours is not null ? "hourly" : "monthly",
            annual_hours = annualHours, initialization_hours = initializationHours,
            hour_index_origin = 1, calendar_semantics = "reference_calendar_when_source_calendar_absent",
            timestamp_semantics = "trace_source_timestamps_only", is_complete = data.IsComplete,
            missing_semantics = "empty_or_absent_is_not_zero", national_ledger_is_additive_with_research = false,
            building_id = string.IsNullOrWhiteSpace(buildingId) ? null : buildingId.Trim(),
            variant_name = string.IsNullOrWhiteSpace(variantName) ? null : variantName.Trim(),
        };
        AddText(archive, "visualization/manifest.json", JsonSerializer.Serialize(manifest, JsonOptions));
        AddText(archive, "visualization/building.json", JsonSerializer.Serialize(new
        {
            building_id = manifest.building_id, variant_name = manifest.variant_name,
            data.ModelFingerprint, data.SourceModelFingerprint, data.CalculationFingerprint, data.CalculationProfileId,
            data.Release, data.Status, data.IsComplete, data.CompletedAtUtc,
            data.BuildingCategory, data.AssessmentType,
            name = core?.Building.Name,
            conditioned_gross_floor_area_m2 = (double?)core?.Building.ConditionedGrossFloorAreaSquareMetres
                ?? (buildingSnapshot is not null && buildingSnapshot.Zones.Count > 0
                    ? buildingSnapshot.Zones.Sum(z => z.FloorAreaM2) : null),
            conditioned_gross_volume_m3 = (double?)core?.Building.ConditionedGrossVolumeCubicMetres
                ?? (buildingSnapshot is not null && buildingSnapshot.Zones.Count > 0
                    ? buildingSnapshot.Zones.Sum(z => z.VolumeM3) : null),
            floor_area_basis = core is not null ? "conditioned_gross_floor_area"
                : buildingSnapshot is not null ? "building_creator_zone_floor_area_sum" : "unavailable", climate_location = core?.Location.Municipality,
            climate_fingerprint = trace?.ClimateFingerprint,
            zone_count = thermal?.Zones.Count ?? physical?.Zones.Count ?? core?.UseZones.Count ?? buildingSnapshot?.Zones.Count,
            reporting_hours = annualHours, initialization_hours = initializationHours,
            reference_calendar = annualHours is not null,
            scenario_floor_areas = data.Scenarios.Select(s => new { scenario_id = s.ScenarioId, gross_floor_area_m2 = s.GrossFloorAreaSquareMetres }).ToArray(),
        }, JsonOptions));

        // Preserve the exact V1/V2 JSON metadata representation as an independent companion.
        if (zoneMetadata is not null && zoneMetadata.Count > 0)
            AddText(archive, "visualization/zone-metadata.json", JsonSerializer.Serialize(zoneMetadata, JsonOptions));
        var zoneIds = (thermal?.Zones.Select(x => x.ZoneId) ?? physical?.Zones.Select(x => x.ZoneId) ??
            core?.UseZones.Select(x => x.Id.Value) ?? buildingSnapshot?.Zones.Select(x => x.ZoneId) ?? Enumerable.Empty<string>())
            .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var physByZone = physical?.Zones.ToDictionary(x => x.ZoneId, StringComparer.Ordinal);
        var coreByZone = core?.UseZones.ToDictionary(x => x.Id.Value, StringComparer.Ordinal);
        var snapshotByZone = buildingSnapshot?.Zones.ToDictionary(x => x.ZoneId, StringComparer.Ordinal);
        using (var writer = OpenVisCsv(archive, "zones.csv", "zone_id,zone_name,usage_profile_id,usage_group,regulatory_partition_id,floor_area_m2,floor_area_basis,volume_m3,is_heated,is_cooled"))
        {
            foreach (var id in zoneIds)
            {
                var metadata = zoneMetadata is not null && zoneMetadata.TryGetValue(id, out var foundMetadata) ? foundMetadata : null;
                var phys = physByZone is not null && physByZone.TryGetValue(id, out var foundPhys) ? foundPhys : null;
                var zone = coreByZone is not null && coreByZone.TryGetValue(id, out var foundZone) ? foundZone : null;
                var snapshotZone = snapshotByZone is not null && snapshotByZone.TryGetValue(id, out var foundSnapshotZone) ? foundSnapshotZone : null;
                data.UseOwnershipByZoneId.TryGetValue(id, out var owner);
                VisRow(writer, id, metadata?.ZoneName ?? phys?.ZoneName ?? zone?.Name,
                    metadata?.UsageProfileId ?? phys?.UsageProfileId ?? owner?.UsageProfileId ?? zone?.UsageProfileId.Value,
                    metadata?.UsageGroup ?? phys?.UsageGroup ?? owner?.UsageGroup,
                    metadata?.RegulatoryPartitionId ?? phys?.RegulatoryPartitionId ?? owner?.RegulatoryPartitionId,
                    (object?)metadata?.FloorAreaSquareMetres ?? phys?.GrossFloorAreaSquareMetres ?? zone?.ConditionedGrossFloorAreaSquareMetres ?? snapshotZone?.FloorAreaM2,
                    "conditioned_gross_or_native_reported", (object?)phys?.VolumeCubicMetres ?? zone?.ConditionedGrossVolumeCubicMetres ?? snapshotZone?.VolumeM3,
                    zone?.IsHeated, zone?.IsCooled);
            }
        }
        Availability("zones.csv", zoneIds.Length > 0, zoneIds.Length);

        long surfaces = 0, openings = 0;
        using (var writer = OpenVisCsv(archive, "surface-inventory.csv", "surface_id,zone_id,surface_class,boundary_type,adjacent_zone_id,area_m2,azimuth_deg,tilt_deg,construction_id,u_value_w_m2k,area_semantics,origin"))
        {
            if (core is not null)
            {
                foreach (var s in core.OpaqueElements.OrderBy(s => s.Id.Value, StringComparer.Ordinal))
                {
                    VisRow(writer, s.Id.Value, s.ZoneId.Value,
                        model?.OpaqueSurfaceClasses.TryGetValue(s.Id.Value, out var cls) == true ? cls : "opaque",
                        s.BoundaryType, null, s.AreaSquareMetres, s.AzimuthDegrees, s.TiltDegrees,
                        null, s.ThermalTransmittanceWattsPerSquareMetreKelvin, "net_opaque", "frozen_model");
                    surfaces++;
                }
            }
            else if (buildingSnapshot is not null)
            {
                // Final Building Creator surface elements are already split into
                // opaque/net fragments and transparent opening fragments. Do not
                // export transparent elements here: openings.csv owns those areas.
                var transparentIds = buildingSnapshot.Openings.Select(o => o.SurfaceElementId)
                    .ToHashSet(StringComparer.Ordinal);
                var hostById = buildingSnapshot.Boundaries.ToDictionary(b => b.BoundaryId, StringComparer.Ordinal);
                var construction = model?.ResolvedEpbModel?.ConstructionContext;
                foreach (var surface in buildingSnapshot.SurfaceElements.OrderBy(x => x.SurfaceElementId, StringComparer.Ordinal))
                {
                    if (transparentIds.Contains(surface.SurfaceElementId) ||
                        surface.Kind is IVANCALC.Analysis.Contracts.SurfaceElementKind.Window or
                            IVANCALC.Analysis.Contracts.SurfaceElementKind.Rooflight)
                        continue;
                    if (!hostById.TryGetValue(surface.ParentBoundaryId, out var host))
                        throw new InvalidDataException("V34_SURFACE_PARENT_UNKNOWN: " + surface.SurfaceElementId);
                    double? u = null;
                    string? constructionId = null;
                    if (construction is not null && surface.AreaM2 > 1e-9)
                    {
                        var role = EawResolvedEpbModelMaterializer.ResolveRole(host);
                        if (construction.ResolvedOpaqueOverridesByBoundaryId.TryGetValue(host.BoundaryId, out var ov))
                        {
                            constructionId = ov.Construction.ShortName;
                            u = ov.Construction.ThermalPerformance.For(
                                ConstructionAssignmentMaterializer.DirectionFor(role))
                                .ThermalTransmittanceWattsPerSquareMetreKelvin;
                        }
                        else if (construction.TryGetOpaque(role, out var assigned))
                        {
                            constructionId = assigned.ShortName;
                            u = assigned.ThermalPerformance.For(
                                ConstructionAssignmentMaterializer.DirectionFor(role))
                                .ThermalTransmittanceWattsPerSquareMetreKelvin;
                        }
                    }
                    VisRow(writer, surface.SurfaceElementId, surface.ZoneId, surface.Kind.ToString(),
                        surface.Condition.ToString(), host.AdjacentZoneId, surface.AreaM2,
                        surface.AzimuthDegrees, surface.TiltDegrees, constructionId, u,
                        "final_net_opaque_surface_fragment", "building_creator_resolved_snapshot");
                    surfaces++;
                }
            }
            else if (physical is not null)
            {
                foreach (var s in physical.Surfaces.OrderBy(s => s.SurfaceElementId, StringComparer.Ordinal))
                {
                    VisRow(writer, s.SurfaceElementId, s.ZoneId, s.SurfaceClass, null, null,
                        s.AreaSquareMetres, s.AzimuthDegrees, s.TiltDegrees, null, null,
                        "native_physical_surface", "physical_analysis");
                    surfaces++;
                }
            }
        }
        Availability("surface-inventory.csv", surfaces > 0, surfaces, "model_or_physical_surface_inventories_missing");
        if (surfaces > 0)
        {
            Signal("surface.area_m2", "surface-inventory.csv", "surface", "m2", "area", "static", "sum_nonoverlapping_fragments", "building_creator_geometry");
            Signal("surface.u_value_w_m2k", "surface-inventory.csv", "surface", "W/(m2 K)", "thermal_property", "static", "not_additive", "resolved_construction");
        }
        using (var writer = OpenVisCsv(archive, "opening-inventory.csv", "opening_id,parent_surface_id,zone_id,area_m2,width_m,height_m,azimuth_deg,tilt_deg,construction_id,u_value_w_m2k,solar_g_value,effective_glazing_fraction,fixed_shading_factor_heating,fixed_shading_factor_cooling,shading_control_mode,origin,visible_transmittance,activated_g_tot,solar_protection_type,hourly_control_source"))
        {
            if (core is not null)
                foreach (var w in core.TransparentElements.OrderBy(x => x.Id.Value, StringComparer.Ordinal))
                {
                    VisRow(writer, w.Id.Value, null, w.ZoneId.Value, w.GrossAreaSquareMetres, null, null,
                        w.AzimuthDegrees, w.TiltDegrees, null, w.ThermalTransmittanceWattsPerSquareMetreKelvin,
                        w.SolarEnergyTransmittance, w.EffectiveGlazingFraction, w.Shading.FixedShadingFactorHeating,
                        w.Shading.FixedShadingFactorCooling, w.Shading.ControlMode, "frozen_model",
                        null, w.Shading.TotalSolarEnergyTransmittanceActivated, null, null);
                    openings++;
                }
            else if (buildingSnapshot is not null)
                foreach (var w in buildingSnapshot.Openings.OrderBy(x => x.OpeningId, StringComparer.Ordinal))
                {
                    // Physical fragment area (never repeated source opening area).
                    // ConstructionContext is the same resolved source used by
                    // the ISO 52016 solver and Stage-H monthly bridge.
                    var construction = model?.ResolvedEpbModel?.ConstructionContext;
                    var ov = construction?.WindowOverride(w.OpeningId);
                    // An unrelated/internal opening may have no applicable
                    // transparent construction. Missing assignment stays blank
                    // rather than failing a successfully completed M2 export.
                    var window = ov?.Construction ?? construction?.WindowConstruction;
                    VisRow(writer, w.OpeningId, w.SurfaceElementId, w.ZoneId, w.AreaM2,
                        w.WidthM, w.HeightM, w.AzimuthDegrees, w.TiltDegrees,
                        window?.ShortName,
                        window?.ThermalPerformance.ThermalTransmittanceWattsPerSquareMetreKelvin,
                        window?.SolarEnergyTransmittance, window?.EffectiveGlazingFraction,
                        ov?.FixedShadingFactorHeating, ov?.FixedShadingFactorCooling,
                        ov?.SolarProtectionControl, "building_creator_resolved_construction",
                        window?.VisibleTransmittance, ov?.ActivatedSolarEnergyTransmittance,
                        ov?.SolarProtectionType, ov?.SolarProtectionHourlyControl);
                    openings++;
                }
        }
        Availability("opening-inventory.csv", openings > 0, openings, "model_not_connected_or_no_openings");
        if (openings > 0)
        {
            Signal("opening.area_m2", "opening-inventory.csv", "opening", "m2", "area", "static", "sum_fragment_areas", "building_creator_geometry");
            Signal("opening.u_value_w_m2k", "opening-inventory.csv", "opening", "W/(m2 K)", "thermal_property", "static", "not_additive", "resolved_window_assignment");
            Signal("opening.solar_g_value", "opening-inventory.csv", "opening", "1", "optical_property", "static", "not_additive", "resolved_window_assignment");
            Signal("opening.activated_g_tot", "opening-inventory.csv", "opening", "1", "solar_protection_property", "static", "not_additive", "window_override_only");
        }

        long directions = 0;
        using (var writer = OpenVisCsv(archive, "orientation-buckets.csv", "zone_id,direction,azimuth_deg,opaque_net_wall_m2,opening_gross_m2,facade_total_m2,wwr_fraction,origin"))
        {
            if (core is not null)
            {
                // Only vertical outdoor walls. This is an explicit geometric grouping,
                // never a reconstruction of a missing physical solver time series.
                foreach (var zoneId in zoneIds)
                {
                    var grouped = new Dictionary<string,double>(StringComparer.Ordinal);
                    var windows = new Dictionary<string,double>(StringComparer.Ordinal);
                    void AddArea(Dictionary<string,double> target, string elementId, double area, double azimuth, double tilt)
                    {
                        if (model is not null && model.EnvelopeOrientationAreasM2ByElementId.TryGetValue(elementId, out var slices) && slices.Count > 0)
                        {
                            foreach (var (direction, share) in slices)
                            {
                                if (direction is not ("N" or "NE" or "E" or "SE" or "S" or "SW" or "W" or "NW") || share <= 0) continue;
                                if (!double.IsFinite(share)) throw new InvalidDataException("Non-finite precise orientation area: " + elementId);
                                target[direction] = target.GetValueOrDefault(direction) + share;
                            }
                            return; // Exact 8-sector surface ownership; no azimuth-based double counting.
                        }
                        if (tilt < 60 || tilt > 120) return;
                        var directionFallback = VisAzimuth(azimuth);
                        target[directionFallback] = target.GetValueOrDefault(directionFallback) + area;
                    }
                    foreach (var e in core.OpaqueElements.Where(x => x.ZoneId.Value == zoneId && x.BoundaryType == BoundaryType.OutdoorAir))
                        AddArea(grouped, e.Id.Value, e.AreaSquareMetres, e.AzimuthDegrees, e.TiltDegrees);
                    foreach (var e in core.TransparentElements.Where(x => x.ZoneId.Value == zoneId && x.BoundaryType == BoundaryType.OutdoorAir))
                        AddArea(windows, e.Id.Value, e.GrossAreaSquareMetres, e.AzimuthDegrees, e.TiltDegrees);
                    foreach (var direction in grouped.Keys.Union(windows.Keys).OrderBy(x => x, StringComparer.Ordinal))
                    {
                        grouped.TryGetValue(direction, out var net);
                        windows.TryGetValue(direction, out var glazing);
                        var total = net + glazing;
                        VisRow(writer, zoneId, direction, null, net, glazing, total,
                            total > 0 ? glazing / total : (double?)null, "frozen_model_outdoor_vertical_net_plus_glazing");
                        directions++;
                    }
                }
            }
            else if (buildingSnapshot is not null)
            {
                // Directional wall areas are frozen in the Building Creator
                // boundary snapshot. These source vectors already distinguish
                // net opaque and allocated transparent areas; avoid subtracting
                // opening area twice or projecting an azimuth onto one sector.
                foreach (var zoneId in zoneIds)
                {
                    var opaque = new Dictionary<string,double>(StringComparer.Ordinal);
                    var glazed = new Dictionary<string,double>(StringComparer.Ordinal);
                    foreach (var boundary in buildingSnapshot.Boundaries.Where(b => b.ZoneId == zoneId &&
                        b.Condition == IVANCALC.Analysis.Contracts.BoundaryConditionKind.Outdoors &&
                        b.TiltDegrees >= 60d && b.TiltDegrees <= 120d))
                    {
                        void Add(IReadOnlyDictionary<IVANCALC.Analysis.Contracts.OrientationSector,double> values,
                            double fallback, Dictionary<string,double> target)
                        {
                            if (values.Count > 0)
                            {
                                foreach (var part in values)
                                {
                                    if (!double.IsFinite(part.Value) || part.Value < 0d)
                                        throw new InvalidDataException("Invalid frozen directional wall area " + boundary.BoundaryId);
                                    var direction = part.Key.ToString();
                                    target[direction] = target.GetValueOrDefault(direction) + part.Value;
                                }
                            }
                            else if (fallback > 0d)
                            {
                                var direction = VisAzimuth(boundary.AzimuthDegrees);
                                target[direction] = target.GetValueOrDefault(direction) + fallback;
                            }
                        }
                        Add(boundary.NetOpaqueAreaByOrientationM2, boundary.NetOpaqueAreaM2, opaque);
                        Add(boundary.OpeningAreaByOrientationM2, boundary.OpeningAreaM2, glazed);
                    }
                    foreach (var direction in opaque.Keys.Union(glazed.Keys).OrderBy(x => x, StringComparer.Ordinal))
                    {
                        var net = opaque.GetValueOrDefault(direction);
                        var openingArea = glazed.GetValueOrDefault(direction);
                        var total = net + openingArea;
                        VisRow(writer, zoneId, direction, null, net, openingArea,
                            total, total > 0d ? openingArea / total : (double?)null,
                            "building_creator_outdoor_wall_net_opaque_plus_opening");
                        directions++;
                    }
                }
            }
            else if (physical is not null)
                foreach (var b in physical.OrientationBuckets.OrderBy(x => x.AzimuthDegrees))
                {
                    var total = b.OpaqueAreaSquareMetres + b.TransparentAreaSquareMetres;
                    VisRow(writer, null, b.Direction, b.AzimuthDegrees, b.OpaqueAreaSquareMetres,
                        b.TransparentAreaSquareMetres, total, total > 0 ? b.TransparentAreaSquareMetres / total : (double?)null,
                        "physical_analysis_aggregate_not_individual_facade");
                    directions++;
                }
        }
        Availability("orientation-buckets.csv", directions > 0, directions);
        if (directions > 0)
        {
            Signal("orientation.wwr_fraction", "orientation-buckets.csv", "zone", "1", "ratio", "static", "area_weighted_not_sum", "building_creator_exact_directional_areas");
            Signal("orientation.opening_gross_m2", "orientation-buckets.csv", "zone", "m2", "area", "static", "sum_nonoverlapping_directions", "building_creator_geometry");
        }

        long hourlyRows = 0, monthlyRows = 0, physicalZoneRows = 0, physicalSurfaceRows = 0;
        // V2 importer rejects a present-but-empty 'month' column. Omit that
        // column entirely when native month indexing was not captured, rather
        // than inventing a source calendar or exporting invalid blank months.
        var nativeMonthAvailable = thermal is not null && thermal.Zones.Any(z => z.Hourly is not null)
            && thermal.Zones.Where(z => z.Hourly is not null).All(z => z.Hourly!.MonthIndexOneBased is not null);
        var hourlyHeader = "zone_id,hour_index," + (nativeMonthAvailable ? "month," : string.Empty)
            + "signed_load_w,heating_load_w,cooling_load_w,operative_temp_c,air_temp_c,radiant_temp_c,solar_gain_w,free_floating_temp_c,rh_pct,humidification_load_w,dehumidification_load_w";
        using (var writer = OpenVisCsv(archive, "hourly-thermal.csv", hourlyHeader))
        {
            if (thermal is not null)
                foreach (var zone in thermal.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal))
                {
                    var h = zone.Hourly;
                    if (h is null) continue;
                    h.Validate();
                    for (var i = 0; i < h.AnnualHours; i++)
                    {
                        var j = i + h.InitializationHours;
                        var signed = h.SignedLoadWatts[j];
                        var values = new object?[] {
                            zone.ZoneId, i + 1, signed, Math.Max(0, signed), Math.Max(0, -signed),
                            h.OperativeTemperatureCelsius[j], h.AirTemperatureCelsius[j],
                            h.MeanRadiantTemperatureCelsius[j], h.SolarGainWatts[j],
                            h.FreeFloatingOperativeTemperatureCelsius is null ? null : h.FreeFloatingOperativeTemperatureCelsius[j],
                            h.RelativeHumidityPercent is null ? null : h.RelativeHumidityPercent[j],
                            h.HumidificationLoadWatts is null ? null : h.HumidificationLoadWatts[j],
                            h.DehumidificationLoadWatts is null ? null : h.DehumidificationLoadWatts[j],
                        };
                        if (nativeMonthAvailable)
                        {
                            // Native calendar month, never a synthesized month.
                            VisRow(writer, values.Take(2).Concat(new object?[] { h.MonthIndexOneBased![j] }).Concat(values.Skip(2)).ToArray());
                        }
                        else VisRow(writer, values);
                        hourlyRows++;
                    }
                }
        }
        Availability("hourly-thermal.csv", hourlyRows > 0, hourlyRows, "no_native_hourly_thermal_results");

        // V3.4 independent files: each selected zone is readable without
        // inflating every zone's hourly thermal CSV. Stable SHA-256 path names
        // avoid unsafe ZIP path characters and preserve exact zone identity in
        // the accompanying zone-index.csv. Legacy hourly-thermal.csv remains.
        long indexedZoneRows = 0;
        long buildingHourlyRows = 0;
        var zoneIndexRows = new List<(string ZoneId, string RelativePath, int ReportingHours)>();
        {
            if (thermal is not null)
                foreach (var zone in thermal.Zones.OrderBy(z => z.ZoneId, StringComparer.Ordinal))
                {
                    if (zone.Hourly is not { } h) continue;
                    h.Validate();
                    var stable = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                        Encoding.UTF8.GetBytes(zone.ZoneId))).ToLowerInvariant();
                    var relative = "zones/" + stable + "/hourly-thermal.csv";
                    using (var output = OpenVisCsv(archive, relative, hourlyHeader))
                    {
                        for (var i = 0; i < h.AnnualHours; i++)
                        {
                            var j = i + h.InitializationHours;
                            var signed = h.SignedLoadWatts[j];
                            var cells = new object?[] {
                                zone.ZoneId, i + 1, signed, Math.Max(0d, signed), Math.Max(0d, -signed),
                                h.OperativeTemperatureCelsius[j], h.AirTemperatureCelsius[j],
                                h.MeanRadiantTemperatureCelsius[j], h.SolarGainWatts[j],
                                h.FreeFloatingOperativeTemperatureCelsius is null ? null : h.FreeFloatingOperativeTemperatureCelsius[j],
                                h.RelativeHumidityPercent is null ? null : h.RelativeHumidityPercent[j],
                                h.HumidificationLoadWatts is null ? null : h.HumidificationLoadWatts[j],
                                h.DehumidificationLoadWatts is null ? null : h.DehumidificationLoadWatts[j],
                            };
                            if (nativeMonthAvailable)
                                VisRow(output, cells.Take(2).Concat(new object?[] { h.MonthIndexOneBased![j] })
                                    .Concat(cells.Skip(2)).ToArray());
                            else VisRow(output, cells);
                            indexedZoneRows++;
                        }
                    }
                    zoneIndexRows.Add((zone.ZoneId, "visualization/" + relative, h.AnnualHours));
                }
        }
        using (var zoneIndex = OpenVisCsv(archive, "zone-index.csv", "zone_id,hourly_thermal_path,reporting_hours,source"))
            foreach (var row in zoneIndexRows)
                VisRow(zoneIndex, row.ZoneId, row.RelativePath, row.ReportingHours,
                    "ISO52016_native_reporting_hours_no_initialization");
        Availability("zone-index.csv", indexedZoneRows > 0,
            thermal?.Zones.Count(z => z.Hourly is not null) ?? 0, "no_hourly_zone_partition");

        // Whole-building hourly energy flows: independent sums of positive
        // heating and cooling need, plus solar gain. Temperature states are
        // intentionally absent. Every zone must have the full annual axis.
        if (thermal is not null && annualHours is int n && n > 0 &&
            thermal.Zones.Count == zoneIds.Length &&
            thermal.Zones.All(z => z.Hourly is { } h && h.AnnualHours == n &&
                                   h.InitializationHours == initializationHours))
        {
            var heating = new double[n];
            var cooling = new double[n];
            var solar = new double[n];
            foreach (var zone in thermal.Zones)
            {
                var hour = zone.Hourly!;
                for (var i = 0; i < n; i++)
                {
                    var j = i + hour.InitializationHours;
                    var signed = hour.SignedLoadWatts[j];
                    heating[i] += Math.Max(0d, signed);
                    cooling[i] += Math.Max(0d, -signed);
                    solar[i] += hour.SolarGainWatts[j];
                }
            }
            using var summary = OpenVisCsv(archive, "building-hourly.csv",
                "hour_index,heating_load_w,cooling_load_w,solar_gain_w,zone_count,aggregation_owner");
            for (var i = 0; i < n; i++)
            {
                VisRow(summary, i+1, heating[i], cooling[i], solar[i],
                    zoneIds.Length, "exact_sum_completed_zone_hourly_M2");
                buildingHourlyRows++;
            }
            foreach (var id in new[] { "heating_load_w", "cooling_load_w", "solar_gain_w" })
                Signal("building." + id, "building-hourly.csv", "building", "W", "power",
                    "hourly", "integrate_or_mean", "sum_native_M2_zones");
        }
        Availability("building-hourly.csv", buildingHourlyRows > 0, buildingHourlyRows,
            "incomplete_or_missing_zone_hourly_vectors");
        if (hourlyRows > 0 && thermal is not null)
        {
            foreach (var id in new[] { "signed_load_w", "heating_load_w", "cooling_load_w" })
                Signal(id, "hourly-thermal.csv", "zone", "W", "power", "hourly", "integrate_or_mean", "ISO52016");
            foreach (var id in new[] { "air_temp_c", "operative_temp_c", "radiant_temp_c" })
                Signal(id, "hourly-thermal.csv", "zone", "degC", "temperature", "hourly", "mean_min_max", "ISO52016");
            if (thermal.Zones.Any(z => z.Hourly?.FreeFloatingOperativeTemperatureCelsius is not null))
                Signal("free_floating_temp_c", "hourly-thermal.csv", "zone", "degC", "temperature", "hourly", "mean_min_max", "ISO52016");
            Signal("solar_gain_w", "hourly-thermal.csv", "zone", "W", "power", "hourly", "integrate_or_mean", "ISO52016");
            if (thermal.Zones.Any(z => z.Hourly?.RelativeHumidityPercent is not null))
                Signal("rh_pct", "hourly-thermal.csv", "zone", "%", "ratio", "hourly", "mean_min_max", "ISO52016");
            if (thermal.Zones.Any(z => z.Hourly?.HumidificationLoadWatts is not null))
                Signal("humidification_load_w", "hourly-thermal.csv", "zone", "W", "power", "hourly", "integrate_or_mean", "ISO52016");
            if (thermal.Zones.Any(z => z.Hourly?.DehumidificationLoadWatts is not null))
                Signal("dehumidification_load_w", "hourly-thermal.csv", "zone", "W", "power", "hourly", "integrate_or_mean", "ISO52016");
        }

        using (var writer = OpenVisCsv(archive, "monthly-thermal.csv", "zone_id,month,heating_need_kwh,cooling_need_kwh"))
        {
            if (thermal is not null)
                foreach (var z in thermal.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal))
                    foreach (var m in z.Months.OrderBy(x => x.Month))
                    {
                        VisRow(writer, z.ZoneId, m.Month, m.HeatingNeedKilowattHours, m.CoolingNeedKilowattHours);
                        monthlyRows++;
                    }
        }
        Availability("monthly-thermal.csv", monthlyRows > 0, monthlyRows);
        if (monthlyRows > 0)
        {
            Signal("heating_need_kwh", "monthly-thermal.csv", "zone", "kWh", "energy_per_interval", "monthly", "sum", "ISO52016_or_monthly_method");
            Signal("cooling_need_kwh", "monthly-thermal.csv", "zone", "kWh", "energy_per_interval", "monthly", "sum", "ISO52016_or_monthly_method");
        }

        using (var writer = OpenVisCsv(archive, "monthly-physical-zones.csv", "zone_id,month,quantity,value,unit,source"))
        {
            if (physical is not null)
                foreach (var z in physical.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal))
                {
                    var channels = new (string Name, IReadOnlyList<double> Values, string Unit)[] {
                        ("heating_demand",z.HeatingDemand,"kWh"),("cooling_demand",z.CoolingDemand,"kWh"),
                        ("internal_gains_heating",z.InternalGainsHeating,"kWh"),("internal_gains_cooling",z.InternalGainsCooling,"kWh"),
                        ("solar_gains_heating",z.SolarGainsHeating,"kWh"),("solar_gains_cooling",z.SolarGainsCooling,"kWh"),
                        ("total_gains_heating",z.TotalGainsHeating,"kWh"),("total_gains_cooling",z.TotalGainsCooling,"kWh"),
                        ("utilization_factor_heating",z.UtilizationFactorHeating,"1"),("utilization_factor_cooling",z.UtilizationFactorCooling,"1"),
                        ("cooling_correction_factor",z.CoolingCorrectionFactor,"1"),
                        ("wall_transmission_heating",z.WallTransmissionHeating,"kWh"),("roof_transmission_heating",z.RoofTransmissionHeating,"kWh"),
                        ("ground_transmission_heating",z.GroundTransmissionHeating,"kWh"),("exterior_floor_transmission_heating",z.ExteriorFloorTransmissionHeating,"kWh"),
                        ("transparent_transmission_heating",z.TransparentTransmissionHeating,"kWh"),
                        ("other_opaque_transmission_heating",z.OtherOpaqueTransmissionHeating,"kWh"),
                        ("thermal_bridge_transmission_heating",z.ThermalBridgeTransmissionHeating,"kWh"),
                        ("ventilation_transmission_heating",z.VentilationTransmissionHeating,"kWh"),
                        ("infiltration_transmission_heating",z.InfiltrationTransmissionHeating,"kWh"),
                        ("wall_transmission_cooling",z.WallTransmissionCooling,"kWh"),("roof_transmission_cooling",z.RoofTransmissionCooling,"kWh"),
                        ("ground_transmission_cooling",z.GroundTransmissionCooling,"kWh"),("exterior_floor_transmission_cooling",z.ExteriorFloorTransmissionCooling,"kWh"),
                        ("transparent_transmission_cooling",z.TransparentTransmissionCooling,"kWh"),
                        ("other_opaque_transmission_cooling",z.OtherOpaqueTransmissionCooling,"kWh"),
                        ("thermal_bridge_transmission_cooling",z.ThermalBridgeTransmissionCooling,"kWh"),
                        ("ventilation_transmission_cooling",z.VentilationTransmissionCooling,"kWh"),
                        ("infiltration_transmission_cooling",z.InfiltrationTransmissionCooling,"kWh")
                    };
                    foreach (var ch in channels)
                    {
                        if (ch.Values.Count != 12) throw new InvalidDataException("Physical monthly zone values must have exactly 12 periods: " + ch.Name);
                        for (var m = 0; m < 12; m++)
                        {
                            VisRow(writer, z.ZoneId, m+1, ch.Name, ch.Values[m], ch.Unit, "physical_analysis");
                            physicalZoneRows++;
                        }
                        Signal(ch.Name, "monthly-physical-zones.csv", "zone", ch.Unit,
                            ch.Unit == "1" ? "ratio" : "energy_per_interval", "monthly", ch.Unit == "1" ? "mean_not_sum" : "sum", "physical_analysis", "diagnostic");
                    }
                }
            else if (thermal is not null)
            {
                // In M2CalculatedOnly runs, physical_analysis is absent by
                // design. The actual M2 heating/cooling needs are still
                // authoritative and may be exposed as native monthly terms.
                // Do not invent envelope losses, internal gains or utilization.
                foreach (var zone in thermal.Zones.OrderBy(z => z.ZoneId, StringComparer.Ordinal))
                    foreach (var month in zone.Months.OrderBy(m => m.Month))
                    {
                        VisRow(writer, zone.ZoneId, month.Month, "heating_demand",
                            month.HeatingNeedKilowattHours, "kWh", "M2_native_monthly_need");
                        VisRow(writer, zone.ZoneId, month.Month, "cooling_demand",
                            month.CoolingNeedKilowattHours, "kWh", "M2_native_monthly_need");
                        physicalZoneRows += 2;
                    }
                Signal("heating_demand", "monthly-physical-zones.csv", "zone", "kWh",
                    "energy_per_interval", "monthly", "sum", "ISO52016_M2_native");
                Signal("cooling_demand", "monthly-physical-zones.csv", "zone", "kWh",
                    "energy_per_interval", "monthly", "sum", "ISO52016_M2_native");
                if (nativeMonthAvailable)
                {
                    // A physical solar flow is present in the hourly M2 result.
                    // Integrate by the solver's OWN native month index. This
                    // represents total solar heat gain, not a heating- or
                    // cooling-specific utilization split.
                    foreach (var zone in thermal.Zones.OrderBy(z => z.ZoneId, StringComparer.Ordinal))
                    {
                        if (zone.Hourly is not { } h || h.MonthIndexOneBased is null) continue;
                        var nativeMonthlySolar = new double[12];
                        for (var i = 0; i < h.AnnualHours; i++)
                        {
                            var j = i + h.InitializationHours;
                            nativeMonthlySolar[h.MonthIndexOneBased[j]-1] += h.SolarGainWatts[j] / 1000d;
                        }
                        for (var m = 0; m < 12; m++)
                        {
                            VisRow(writer, zone.ZoneId, m+1, "solar_gains_hourly_integrated",
                                nativeMonthlySolar[m], "kWh", "M2_native_hourly_integral");
                            physicalZoneRows++;
                        }
                    }
                    Signal("solar_gains_hourly_integrated", "monthly-physical-zones.csv", "zone", "kWh",
                        "energy_per_interval", "monthly", "sum", "ISO52016_M2_native_integral");
                }
            }
        }
        Availability("monthly-physical-zones.csv", physicalZoneRows > 0, physicalZoneRows);
        using (var writer = OpenVisCsv(archive, "monthly-physical-surfaces.csv", "surface_id,zone_id,surface_class,month,quantity,value,unit,source"))
        {
            if (physical is not null)
                foreach (var s in physical.Surfaces.OrderBy(x => x.SurfaceElementId, StringComparer.Ordinal))
                {
                    foreach (var ch in new (string Name, IReadOnlyList<double> Values)[] {
                        ("transmission_heating", s.TransmissionHeating),("transmission_cooling",s.TransmissionCooling),
                        ("solar_gains_heating",s.SolarGainsHeating),("solar_gains_cooling",s.SolarGainsCooling)})
                    {
                        if (ch.Values.Count != 12) throw new InvalidDataException("Physical monthly surface values must have exactly 12 periods: " + ch.Name);
                        for (var m = 0; m < 12; m++)
                        {
                            VisRow(writer, s.SurfaceElementId, s.ZoneId, s.SurfaceClass, m+1, ch.Name, ch.Values[m], "kWh", "physical_analysis");
                            physicalSurfaceRows++;
                        }
                        Signal("surface." + ch.Name, "monthly-physical-surfaces.csv", "surface", "kWh", "energy_per_interval", "monthly", "sum", "physical_analysis", "diagnostic");
                    }
                }
        }
        Availability("monthly-physical-surfaces.csv", physicalSurfaceRows > 0, physicalSurfaceRows,
            physical is null ? "M2_calculated_only_no_native_surface_flux_decomposition" : "no_native_surface_physical_channels");

        long solarRows = 0;
        if (hourlyRows > 0 && thermal is not null)
        {
            using var writer = OpenVisCsv(archive, "solar-hourly.csv", "zone_id,hour_index,quantity,value,unit,origin,status");
            foreach (var z in thermal.Zones.OrderBy(x => x.ZoneId, StringComparer.Ordinal))
            {
                var h = z.Hourly;
                if (h is null) continue;
                for (var i = 0; i < h.AnnualHours; i++)
                {
                    VisRow(writer, z.ZoneId, i+1, "zone_solar_gain_w", h.SolarGainWatts[i+h.InitializationHours], "W", "thermal_balance", "physical");
                    solarRows++;
                }
            }
            Signal("zone_solar_gain_w", "solar-hourly.csv", "zone", "W", "power", "hourly", "integrate_or_mean", "thermal_balance");
        }
        Availability("solar-hourly.csv", solarRows > 0, solarRows, "no_native_hourly_solar_gains");

        var traceSignals = new Dictionary<string, (string Unit, string Scope)>(StringComparer.Ordinal);
        long traceRows = 0;
        long zoneTraceRows = 0;
        var zoneTraceIndexes = new List<(string ZoneId, string Path, long Rows)>();
        if (trace is not null)
        {
            // One-pass capture: keep the existing full original trace for old
            // readers, and spool ONLY reporting samples into compact per-zone
            // temp files. No archive entry is opened while another ZIP stream
            // is open. Temp files are strictly cleaned even when export fails.
            var tempDirectory = Path.Combine(Path.GetTempPath(),
                "eaw-v34-trace-" + Guid.NewGuid().ToString("N"));
            var spools = new Dictionary<string,(string Path, StreamWriter Writer)>(StringComparer.Ordinal);
            var counts = new Dictionary<string,long>(StringComparer.Ordinal);
            try
            {
                Directory.CreateDirectory(tempDirectory);
                using (var fullTrace = OpenVisCsv(archive, "validation-trace.csv",
                    "step,timestamp,period_label,initialization,category,quantity,scope,zone_id,object_id,node_index,numeric_value,text_value,unit"))
                {
                    foreach (var r in EawHourlyTraceReader.Enumerate(trace))
                    {
                        VisRow(fullTrace, r.Step, r.Timestamp.ToString("O", CultureInfo.InvariantCulture), r.PeriodLabel,
                            r.Initialization, r.Category, r.Quantity, r.Scope, r.ZoneId, r.ObjectId, r.NodeIndex,
                            r.NumericValue, r.TextValue, r.Unit);
                        traceSignals.TryAdd(r.Category + "." + r.Quantity, (r.Unit, r.Scope.ToString()));
                        traceRows++;
                        if (r.Initialization || string.IsNullOrWhiteSpace(r.ZoneId) ||
                            r.Step < trace.InitializationCount ||
                            r.Step >= trace.InitializationCount + trace.ReportingCount)
                            continue;
                        if (!spools.TryGetValue(r.ZoneId, out var spool))
                        {
                            var stable = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                                Encoding.UTF8.GetBytes(r.ZoneId))).ToLowerInvariant();
                            var diskPath = Path.Combine(tempDirectory, stable + ".csv");
                            var file = new FileStream(diskPath, FileMode.CreateNew, FileAccess.Write,
                                FileShare.None, 65536, FileOptions.SequentialScan);
                            var traceWriter = new StreamWriter(file, new UTF8Encoding(false), 65536);
                            traceWriter.WriteLine("hour_index,category,quantity,numeric_value,text_value,unit,object_id,node_index");
                            spool = (diskPath, traceWriter);
                            spools.Add(r.ZoneId, spool);
                            counts.Add(r.ZoneId, 0);
                        }
                        VisRow(spool.Writer, r.Step - trace.InitializationCount + 1,
                            r.Category, r.Quantity, r.NumericValue, r.TextValue, r.Unit,
                            r.ObjectId, r.NodeIndex);
                        counts[r.ZoneId]++;
                        zoneTraceRows++;
                    }
                }
                foreach (var spool in spools.Values) spool.Writer.Dispose();
                // Close all temp writers before ZIP entry creation, and emit
                // one index for random access by stable zone identity.
                foreach (var pair in spools.OrderBy(x => x.Key, StringComparer.Ordinal))
                {
                    var stable = Path.GetFileNameWithoutExtension(pair.Value.Path);
                    var relative = "visualization/zones/" + stable + "/validation-trace.csv";
                    var entry = archive.CreateEntry(relative, CompressionLevel.Optimal);
                    using (var src = File.OpenRead(pair.Value.Path))
                    using (var dst = entry.Open()) src.CopyTo(dst);
                    zoneTraceIndexes.Add((pair.Key, relative, counts[pair.Key]));
                }
            }
            finally
            {
                foreach (var spool in spools.Values) spool.Writer.Dispose();
                if (Directory.Exists(tempDirectory)) Directory.Delete(tempDirectory, recursive:true);
            }
        }
        using (var traceIndex = OpenVisCsv(archive, "trace-zone-index.csv",
            "zone_id,validation_trace_path,reporting_records,source"))
            foreach (var row in zoneTraceIndexes)
                VisRow(traceIndex, row.ZoneId, row.Path, row.Rows,
                    "validation_trace_reporting_samples_no_initialization");
        Availability("trace-zone-index.csv", zoneTraceIndexes.Count > 0,
            zoneTraceIndexes.Count, "trace_has_no_zone_reporting_records");
        if (trace is not null)
            AddText(archive, "visualization/validation-trace-manifest.json", JsonSerializer.Serialize(new
            {
                trace.TraceId, trace.Release, trace.CalculationFingerprint,
                trace.ResultCalculationFingerprint, trace.ModelFingerprint,
                trace.ClimateFingerprint, trace.TemporalBasis, trace.CalculationMethod, trace.MethodOwner,
                trace.Mode, trace.StorageMode, trace.InitializationCount, trace.ReportingCount,
                trace.Start, trace.End, trace.ZoneIds, trace.ObjectIds, trace.AvailableQuantities,
                trace.ManifestFingerprint, trace.FormatVersion,
            }, JsonOptions));
        Availability("validation-trace.csv", traceRows > 0, traceRows, "validation_trace_not_connected_or_empty");
        Availability("partitioned-validation-trace", zoneTraceRows > 0, zoneTraceRows,
            "no_zone_scoped_reporting_samples_captured");
        foreach (var (id, info) in traceSignals)
        {
            var kind = info.Unit is "C" or "°C" or "degC" ? "temperature"
                : info.Unit is "ppm" ? "concentration" : info.Unit is "W" or "kW" ? "power"
                : info.Unit is "m3/s" or "m³/s" ? "flow_rate" : "unknown_requires_explicit_aggregation";
            Signal("trace." + id, "validation-trace.csv", info.Scope, info.Unit, kind, "trace_native",
                kind == "unknown_requires_explicit_aggregation" ? "no_automatic_aggregation" : "mean_min_max_or_integral_where_physical", "validation_trace", "diagnostic");
        }
        // Optional, source-backed ventilation and HVAC diagnostic subsets; never
        // reinterpret commanded flow as actual flow or research as national energy.
        long ventilationRows = 0, hvacRows = 0;
        if (trace is not null && traceSignals.Keys.Any(x => x.StartsWith("ventilation.", StringComparison.OrdinalIgnoreCase) || x.StartsWith("co2.", StringComparison.OrdinalIgnoreCase) || x.StartsWith("ahu.", StringComparison.OrdinalIgnoreCase)))
        {
            using var writer = OpenVisCsv(archive, "ventilation-hourly.csv", "step,timestamp,initialization,category,quantity,scope,zone_id,object_id,value,text_value,unit,origin,status");
            foreach (var r in EawHourlyTraceReader.Enumerate(trace))
                if (r.Category is "ventilation" or "co2" or "ahu" or "airflow")
                {
                    VisRow(writer, r.Step, r.Timestamp.ToString("O", CultureInfo.InvariantCulture), r.Initialization, r.Category,
                        r.Quantity, r.Scope, r.ZoneId, r.ObjectId, r.NumericValue, r.TextValue, r.Unit, "validation_trace", "diagnostic");
                    ventilationRows++;
                }
        }
        Availability("ventilation-hourly.csv", ventilationRows > 0, ventilationRows, "no_captured_ventilation_or_co2_signals");
        if (trace is not null && traceSignals.Keys.Any(x => x.StartsWith("system.", StringComparison.OrdinalIgnoreCase) || x.StartsWith("hvac.", StringComparison.OrdinalIgnoreCase) || x.StartsWith("generator.", StringComparison.OrdinalIgnoreCase)))
        {
            using var writer = OpenVisCsv(archive, "hvac-hourly.csv", "step,timestamp,initialization,category,quantity,scope,zone_id,object_id,value,text_value,unit,origin,status");
            foreach (var r in EawHourlyTraceReader.Enumerate(trace))
                if (r.Category is "system" or "hvac" or "generator")
                {
                    VisRow(writer, r.Step, r.Timestamp.ToString("O", CultureInfo.InvariantCulture), r.Initialization, r.Category,
                        r.Quantity, r.Scope, r.ZoneId, r.ObjectId, r.NumericValue, r.TextValue, r.Unit, "validation_trace", "diagnostic");
                    hvacRows++;
                }
        }
        Availability("hvac-hourly.csv", hvacRows > 0, hvacRows, "no_captured_system_or_hvac_signals");
        var nativeMetricRows = data.Scenarios.Sum(x => x.Metrics.Values.Sum(v => v.Values.Count));
        var nativeCarrierRows = data.Scenarios.Sum(x => x.CarrierLedger.Count);
        Availability("monthly-metrics.csv", nativeMetricRows > 0, nativeMetricRows,
            "native_H505x_monthly_metrics_not_calculated_or_not_available");
        Availability("carrier-ledger.csv", nativeCarrierRows > 0, nativeCarrierRows,
            "native_H5050_carrier_ledger_not_calculated_or_not_available");
        Availability("hourly-system-ledgers", data.HourlyGeneration?.Plants.Count > 0 ||
            data.HourlyStorage?.Plants.Count > 0 || data.HourlyEn15316Part1?.Hours.Count > 0,
            0, "no_native_hourly_HVAC_system_ledger_in_Result");

        using (var writer = OpenVisCsv(archive, "signal-catalog.csv", "quantity_id,display_name,source_dataset,scope,unit,physical_kind,temporal_basis,aggregation_rule,owner,status"))
            foreach (var row in catalog.OrderBy(x => x.Key, StringComparer.Ordinal))
                VisRow(writer, row.Key, row.Key.Replace('_', ' '), row.Value.Dataset, row.Value.Scope, row.Value.Unit,
                    row.Value.Kind, row.Value.Temporal, row.Value.Rule, row.Value.Owner, row.Value.Status);
        Availability("signal-catalog.csv", true, catalog.Count);
        AddText(archive, "visualization/data-quality.json", JsonSerializer.Serialize(new
        {
            schema_version = 1, extension_version = 3, data.CalculationFingerprint, data.ModelFingerprint,
            complete = data.IsComplete, datasets,
            source_consistency = new { model = model is null ? "not_connected" : "exact_fingerprint_match",
                trace = trace is null ? "not_connected" : "exact_calculation_fingerprint_match" },
            temporal = new { annual_hours = annualHours, initialization_hours = initializationHours,
                hour_index_origin = 1, initialization_excluded_from_hourly_csv = true,
                timestamps = "no_source_timestamp_fabrication" },
            caveats = new[] {
                "Missing signals are absent, never zero-filled.",
                "Native national H505x ledgers remain separate from physical/research diagnostic evidence.",
                "Window parent surface, width/height, glazing construction and visible transmittance are unknown unless explicitly captured by source model.",
                "Core model opaque surfaces use net area. Orientation WWR uses outdoor vertical net opaque plus gross opening area; no opening subtraction is applied twice.",
                "Trace hourly/controls availability depends on settings used in original Calculate; Export does not reconstruct missing traces.",
                "ZIP may be large when full Trace is captured; prefer zone-specific source files or selective import.",
                "M2-only calculations contain useful needs but no completed H505x final energy ledger. Empty national tables are not zero values.",
                "Building Creator directional boundary areas and resolved window construction properties are exported without repeating analytical window fragments.",
            },
        }, JsonOptions));
    }

    private static void AddText(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    // Keep raw calculation evidence immutable. The user-facing monthly CSV tables
    // use exactly the same state projection as H5050 Results and the charts.
    private static IEnumerable<EawScenarioResultData> ExportScenarios(EawCalculationResultData data) =>
        data.SixStateProduction is null ? data.Scenarios :
        H5050ProductionReporting.Order.Select(k=>H5050ProductionReporting.Select(data,k)).OfType<EawScenarioResultData>();

    private static string BuildScenarioSummary(EawCalculationResultData data)
    {
        var sb = new StringBuilder("scenario,is_complete,automatic_compliance,hwb,kb,heb,hteb,keb,kteb,beleb,befeb,eeb,peb,pebnr,pebr,co2eq,pv_export\n");
        foreach (var s in ExportScenarios(data))
        {
            var values = new[] { "HWB", "KB", "HEB", "HTEB", "KEB", "KTEB", "BelEB", "BefEB", "EEB", "PEB", "PEBnr", "PEBr", "CO2eq", "PVExport" }
                .Select(x => s.Metrics.TryGetValue(x, out var m) && s.GrossFloorAreaSquareMetres > 0 ? m.Annual / s.GrossFloorAreaSquareMetres : (double?)null)
                .Select(H5050ProductionReporting.Format);
            sb.Append(s.ScenarioId).Append(',').Append(s.IsComplete).Append(',').Append(s.AutomaticCompliance).Append(',').AppendJoin(',', values).Append('\n');
        }
        return sb.ToString();
    }

    private static string BuildMonthly(EawCalculationResultData data)
    {
        var sb = new StringBuilder("scenario,metric,unit,month,value\n");
        foreach (var s in ExportScenarios(data))
            foreach (var metric in s.Metrics.Values.OrderBy(x => x.MetricId, StringComparer.Ordinal))
                for (var month = 0; month < metric.Values.Count; month++)
                    sb.Append(s.ScenarioId).Append(',').Append(metric.MetricId).Append(',').Append(metric.Unit).Append(',')
                        .Append(month + 1).Append(',').Append(Format(metric.Values[month])).Append('\n');
        return sb.ToString();
    }

    private static string BuildLedger(EawCalculationResultData data)
    {
        var sb = new StringBuilder("scenario,path,carrier,use,is_export,source_id,month,value_kwh\n");
        foreach (var s in ExportScenarios(data))
            foreach (var row in s.CarrierLedger)
                for (var month = 0; month < row.Values.Count; month++)
                    sb.Append(s.ScenarioId).Append(',').Append(Escape(row.Path)).Append(',').Append(row.Carrier).Append(',').Append(row.Use).Append(',')
                        .Append(row.IsExport).Append(',').Append(Escape(row.SourceId)).Append(',').Append(month + 1).Append(',').Append(Format(row.Values[month])).Append('\n');
        return sb.ToString();
    }

    private static string BuildHourlyCombinedDhw(EawCalculationResultData data)
    {
        var sb=new StringBuilder("system_id,hour_index,dhw_demand_source,authored_or_normative_required_kwh,withdrawn_potable_litres,generator_heat_kwh,generator_carrier_kwh,heating_heat_delivered_kwh,dhw_thermal_enthalpy_withdrawn_kwh,dhw_useful_kwh,dhw_unmet_kwh,outer_ambient_exchange_kwh,delta_stored_two_tanks_kwh,outer_end_c,potable_end_c,wall_internal_heat_kwh,energy_residual_kwh,scope\n");
        if(data.HourlyGeneration is null)return sb.ToString();
        foreach(var p in data.HourlyGeneration.CombinedPlants)
        for(var i=0;i<p.Series.Hours.Count;i++)
        {
            var h=p.Series.Hours[i];
            var t=h.Tank;
            sb.Append(Escape(p.SystemId)).Append(',').Append(i+1).Append(',')
                .Append(Escape(p.DhwDrawSource)).Append(',')
                .Append(Format(h.DhwRequiredKwh)).Append(',')
                .Append(Format(p.PotableDrawHours[i].WithdrawnFromInnerLitres)).Append(',')
                .Append(Format(h.GeneratedHeatKwh)).Append(',')
                .Append(Format(h.CarrierInputKwh)).Append(',')
                .Append(Format(t.DeliveredHeatingKwh)).Append(',')
                .Append(Format(t.DhwDrawEnergyKwh)).Append(',')
                .Append(Format(t.DhwUsefulAtRequiredTemperatureKwh)).Append(',')
                .Append(Format(t.DhwUnmetRequiredEnergyKwh)).Append(',')
                .Append(Format(t.OuterAmbientExchangeKwh)).Append(',')
                .Append(Format(t.DeltaStoredKwh)).Append(',')
                .Append(Format(t.EndState.OuterCelsius)).Append(',')
                .Append(Format(t.EndState.PotableCelsius)).Append(',')
                .Append(Format(t.WallHeatTransferToPotableKwh)).Append(',')
                .Append(Format(h.CoupledEnergyResidualKwh)).Append(',')
                .Append(Escape(p.Series.Boundary)).Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>Explicit non-certifying hourly generator energy. No H5050 ledger aliasing.</summary>
    private static string BuildHourlyStorage(EawCalculationResultData data)
    {
        var sb=new StringBuilder("system_id,hour_index,generator_charge_request_kwh,generator_produced_kwh,carrier_input_kwh,storage_charge_kwh,storage_discharge_kwh,storage_unmet_circuit_kwh,storage_ambient_exchange_kwh,delta_storage_kwh,storage_end_c,storage_energy_residual_kwh,hydraulic_topology,hx_max_charge_kwh,hx_effectiveness,scope\n");
        if(data.HourlyStorage is null)return sb.ToString();
        foreach(var plant in data.HourlyStorage.Plants)
        for(var i=0;i<plant.Hours.Count;i++)
        {
            var x=plant.Hours[i];
            sb.Append(Escape(plant.SystemId)).Append(',').Append(i+1).Append(',')
                .Append(Format(x.GeneratorChargeRequestKilowattHours)).Append(',')
                .Append(Format(x.GeneratorHeatKilowattHours)).Append(',')
                .Append(Format(x.CarrierInputKilowattHours)).Append(',')
                .Append(Format(x.Tank.AcceptedChargeKilowattHours)).Append(',')
                .Append(Format(x.Tank.DeliveredUsefulKilowattHours)).Append(',')
                .Append(Format(x.Tank.UnmetUsefulKilowattHours)).Append(',')
                .Append(Format(x.Tank.AmbientExchangeKilowattHours)).Append(',')
                .Append(Format(x.Tank.DeltaStoredEnergyKilowattHours)).Append(',')
                .Append(Format(x.Tank.EndState.MeanWaterTemperatureCelsius)).Append(',')
                .Append(Format(x.CoupledEnergyResidualKilowattHours)).Append(',')
                .Append(Escape(x.Topology)).Append(',')
                .Append(Format(x.ExchangerMaximumChargeKilowattHours)).Append(',')
                .Append(Format(x.ExchangerEffectiveness)).Append(',')
                .Append(Escape(data.HourlyStorage.Boundary)).Append('\n');
        }
        return sb.ToString();
    }

    private static string BuildEn15316Part1(EawCalculationResultData data)
    {
        var sb=new StringBuilder();
        sb.AppendLine("PlantId,HourIndex,Mode,GeneratorHeat_kWh,GeneratorRequest_kWh,UnmetGenerator_kWh,CarrierInput_kWh,IdealZoneHeatingNeed_kWh,DistributionLoss_kWh,StorageCircuitHeat_kWh,PhysicalDhwDraw_kWh,UsefulDhwAtTemperature_kWh,StorageDelta_kWh,AmbientExchange_kWh,PhysicalResidual_kWh,DeliveryStatus");
        if(data.HourlyEn15316Part1 is null)return sb.ToString();
        static string F(double? x)=>x.HasValue?x.Value.ToString("R",CultureInfo.InvariantCulture):"";
        static string Q(string value)=>"\""+value.Replace("\"","\"\"")+"\"";
        foreach(var h in data.HourlyEn15316Part1.Hours)
            sb.Append(Q(h.PlantId)).Append(',').Append(h.HourIndex).Append(',').Append(Q(h.Mode)).Append(',')
              .Append(F(h.GeneratorThermalOutputKwh)).Append(',').Append(F(h.GeneratorHeatRequestKwh)).Append(',')
              .Append(F(h.UnmetGeneratorRequestKwh)).Append(',').Append(F(h.CarrierInputKwh)).Append(',')
              .Append(F(h.IdealZoneHeatingNeedKwh)).Append(',').Append(F(h.DistributionLossKwh)).Append(',')
              .Append(F(h.StorageCircuitDeliveryKwh)).Append(',').Append(F(h.DhwPhysicalWithdrawalKwh)).Append(',')
              .Append(F(h.DhwUsefulDeliveryKwh)).Append(',').Append(F(h.StorageDeltaKwh)).Append(',')
              .Append(F(h.StorageAmbientExchangeKwh)).Append(',').Append(F(h.BoundaryResidualKwh)).Append(',')
              .AppendLine(Q(h.DeliveryQualityStatus));
        return sb.ToString();
    }

    private static string BuildHourlyGeneration(EawCalculationResultData data)
    {
        var sb=new StringBuilder("system_id,hour_index,generator_id,energy_carrier,heating_kwh,dhw_kwh,carrier_input_kwh,environmental_heat_kwh,conversion_loss_kwh,unmet_heating_kwh,unmet_dhw_kwh,boundary\n");
        if(data.HourlyGeneration is not { } projection)return sb.ToString();
        foreach(var plant in projection.Plants)
        {
            for(var i=0;i<plant.Hours.Count;i++)
            {
                var row=plant.Hours[i];
                foreach(var g in row.ByGenerator)
                {
                    sb.Append(Escape(plant.SystemId)).Append(',').Append(i+1).Append(',')
                        .Append(Escape(g.GeneratorId)).Append(',').Append(g.Carrier).Append(',')
                        .Append(Format(g.HeatingHeatKilowattHours)).Append(',').Append(Format(g.DhwHeatKilowattHours)).Append(',')
                        .Append(Format(g.CarrierInputKilowattHours)).Append(',').Append(Format(g.EnvironmentalHeatKilowattHours)).Append(',')
                        .Append(Format(g.InputOrConversionLossKilowattHours)).Append(",0,0,")
                        .Append(Escape(projection.Boundary)).Append('\n');
                }
                // Plant-level unserved energy is recorded ONCE, not repeated for every generator.
                sb.Append(Escape(plant.SystemId)).Append(',').Append(i+1)
                    .Append(",PLANT_UNMET,,0,0,0,0,0,")
                    .Append(Format(row.UnmetHeatingKilowattHours)).Append(',')
                    .Append(Format(row.UnmetDhwKilowattHours)).Append(',')
                    .Append(Escape(projection.Boundary)).Append('\n');
            }
        }
        return sb.ToString();
    }

    /// <summary>Separate physical circuit ledger. It intentionally is NOT combined
    /// with the H5050 monthly carrier ledger or the generator-only CSV schema.</summary>
    private static string BuildHourlyHeatingCircuit(EawCalculationResultData data)
    {
        var sb=new StringBuilder("system_id,hour_index,outdoor_c,heating_fraction,emitter_supply_c,emitter_return_c,circuit_minimum_generator_supply_c,generator_return_c,ideal_zone_heat_kwh,nonrecoverable_distribution_loss_kwh,circuit_request_kwh,actual_generator_request_kwh,generator_heat_to_storage_or_direct_kwh,generator_unmet_request_kwh,scope\n");
        if(data.HourlyGeneration is null)return sb.ToString();
        foreach(var plant in data.HourlyGeneration.Plants)
        {
            if(plant.HeatingCircuitHours is not { } steps)continue;
            for(var i=0;i<steps.Count;i++)
            {
                var step=steps[i];
                var dispatch=plant.Hours[i];
                sb.Append(Escape(plant.SystemId)).Append(',').Append(i+1).Append(',')
                  .Append(Format(step.OutdoorTemperatureCelsius)).Append(',')
                  .Append(Format(step.HeatingLoadFraction)).Append(',')
                  .Append(Format(step.EmitterSupplyTemperatureCelsius)).Append(',')
                  .Append(Format(step.EmitterReturnTemperatureCelsius)).Append(',')
                  .Append(Format(step.GeneratorRequiredSupplyTemperatureCelsius)).Append(',')
                  .Append(Format(step.GeneratorRequiredReturnTemperatureCelsius)).Append(',')
                  .Append(Format(step.IdealZoneHeatingDemandKilowattHours)).Append(',')
                  .Append(Format(step.NonRecoverableDistributionLossKilowattHours)).Append(',')
                  .Append(Format(step.GeneratorHeatingRequestKilowattHours)).Append(',')
                  .Append(Format(plant.HasStorage?plant.StorageHours![i].GeneratorChargeRequestKilowattHours:dispatch.HeatingDemandKilowattHours)).Append(',')
                  .Append(Format(dispatch.ByGenerator.Sum(g=>g.HeatingHeatKilowattHours))).Append(',')
                  .Append(Format(dispatch.UnmetHeatingKilowattHours)).Append(',')
                  .Append(Escape(plant.HasStorage?"GENERATOR->STORAGE->CIRCUIT; generator output is charge, NOT direct circuit heat; " + step.Boundary:step.Boundary)).Append('\n');
            }
        }
        return sb.ToString();
    }

    private static string BuildCompliance(EawCalculationResultData data)
    {
        var sb = new StringBuilder("scenario,measure,path,hwb_allowable,eeb_allowable,peb_allowable,is_compliant\n");
        foreach (var s in ExportScenarios(data))
            foreach (var c in s.RequirementChecks)
                sb.Append(s.ScenarioId).Append(',').Append(c.Measure).Append(',').Append(c.Path).Append(',')
                    .Append(Format(c.AllowableHwb)).Append(',').Append(Format(c.AllowableEeb)).Append(',').Append(Format(c.AllowablePeb)).Append(',').Append(c.IsCompliant).Append('\n');
        return sb.ToString();
    }

    private static string EnsureDirectory(string path)
    {
        if (Path.HasExtension(path)) path = Path.GetDirectoryName(path) ?? Directory.GetCurrentDirectory();
        Directory.CreateDirectory(path);
        return path;
    }

    private static string ResolveFile(string path, string defaultName)
    {
        if (!Path.HasExtension(path)) path = Path.Combine(path, defaultName);
        return path;
    }

    private static string Format(double value) => value.ToString("G17", CultureInfo.InvariantCulture);
    private static string Escape(string value) => value.Contains(',') || value.Contains('"') ? '"' + value.Replace("\"", "\"\"") + '"' : value;
}
