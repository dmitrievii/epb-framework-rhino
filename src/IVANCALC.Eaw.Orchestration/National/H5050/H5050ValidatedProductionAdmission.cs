using IVANCALC.Eaw.Core.Diagnostics;
using IVANCALC.Eaw.Normative.At2025.H5050_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>REF12D: qualify an already executed, physically resolved operator, separately
/// from the statutory source/compliance gates. No case IDs, targets, or expected energies.
/// Called only after the REF12B authored local-gas resolver and successful settlement.</summary>
internal static class H5050ValidatedProductionAdmission
{
    private static readonly HashSet<string> KnownHolds = new(StringComparer.Ordinal)
    {
        "AUD-H5056-006", "H5056_RUNTIME_SOURCE_OPEN", "H5056_VALIDATION_ONLY_CONTEXT",
        "OIB_REFERENCE_PIPE_INSTALLATION_YEAR_AUTHORITY_OPEN", "H5056_HEATING_FRACTION_RECONCILIATION_OPEN"
    };
    internal static void AdmitLocalGas(H5056InstalledCatalogMigration.Execution execution)
    {
        var run=execution.ActualRun;
        if(run.Exception is not null || run.H5050FinalEnergy is not {} result || !result.IsCalculated ||
            result.SourceSurfaceClosed || result.H5050_2NumericallyAccepted ||
            result.Scenarios.Count!=6 || result.Scenarios.Select(x=>x.Scenario).Distinct().Count()!=6 ||
            result.Requirements.Count!=1 || result.Requirements.Any(x=>x.NormativeLimitAvailable || x.IsCompliant)) return;
        var holds=new HashSet<string>(StringComparer.Ordinal);
        foreach(var entry in execution.EnumerateStates())
        {
            if(entry.Result.ComparativeH5050 is null) return;
            if(entry.Run is {} branch)
            {
                if(branch.Exception is not null || branch.H5056HeatingDhw is not {Zones.Count:1} heating ||
                    !heating.Zones.Single().Readiness.ExecutionAllowed) return;
                holds.UnionWith(heating.Zones.Single().Readiness.OpenFindings);
            }
        }
        foreach(var state in result.Scenarios)
        {
            if(state.IsComplete || state.Ledger.Flows.Any(f=>f.EnergyKilowattHours.ToArray().Any(v=>!double.IsFinite(v)||v<0))) return;
            if(state.HeatingEnergyDemand.ToArray().Any(v=>!double.IsFinite(v)||v<0) ||
               state.FinalEnergyDemand.ToArray().Any(v=>!double.IsFinite(v)||v<0)) return;
            if(state.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate)
            {
                var plant=state.ReferenceRequirementBoundary?.IndependentPlant;
                var topology=plant?.ExecutedTopology;
                if(plant?.ConditionalHeatingLedger is null || topology is null || !topology.DefinedTopologyMatches ||
                    !topology.InheritedCirculationMatches || !topology.HeatingDaysSourceClosed ||
                    topology.AppliedHeatingFractions.Count!=12 || topology.AppliedHeatingFractions.Any(f=>f is not (0 or 1))) return;
                holds.UnionWith(topology.OpenFindings);
            }
        }
        // Unknown findings are never silently admitted; known findings remain visible.
        if(holds.Count==0 || !holds.IsSubsetOf(KnownHolds))return;
        run.AttachFinalEnergyAdmission(result with {ValidatedProduction=new H5050ValidatedProductionReceipt(
            "Authored local instantaneous gas combi / naturally ventilated single-family home / existing REF12B operator",
            "REF12A-REF12C archived AP and H5050-2 numerical evidence", Array.AsReadOnly(result.Scenarios.Select(s=>s.Scenario).ToArray()),
            Array.AsReadOnly(holds.OrderBy(x=>x,StringComparer.Ordinal).ToArray()))});
        run.Diagnostics.Add(new Diagnostic("REF12D_VALIDATED_PRODUCTION",DiagnosticSeverity.Information,
            "Previously validated local gas operator executed in its supported scope. Strict source holds remain; no statutory certificate or compliance admission."));
    }
}
