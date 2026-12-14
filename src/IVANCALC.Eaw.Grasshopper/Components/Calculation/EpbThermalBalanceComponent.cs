using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Runtime;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Iso52016;
using IVANCALC.Epb.Iso52016Part3;
using IVANCALC.Epb.Iso13790;

namespace IVANCALC.Eaw.Grasshopper.Components;

/// <summary>Single generic monthly/hourly thermal-balance facade; no duplicate monthly solver is exposed.</summary>
public sealed class EpbThermalBalanceComponent : GH_Component
{
    public EpbThermalBalanceComponent() : base(
        "EPB Thermal Balance", "Thermal Balance",
        "Unified thermal-balance facade. Normal generic hourly execution consumes Resolved EPB Model; AT2025 uses its national monthly route. Direct solver DTO and ISO 13790 paths remain compatibility/research-only inputs and are not exposed by normal selectors.",
        "EAW", "06 Calculate") { }

    public override Guid ComponentGuid => new("26084D6E-9BF8-521E-A740-6333A8A05EB7");
    public override GH_Exposure Exposure => GH_Exposure.hidden; // Stage C compatibility shim; canonical production path is EPB Model -> Calculate.

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddGenericParameter("Resolved EPB Model", "Resolved Model", "Normal path: EawResolvedEpbModel. Compatibility/research inputs (EawResult/EawModel/direct ISO DTOs) remain accepted programmatically.", GH_ParamAccess.list);
        p.AddTextParameter("Profile", "Profile", "Normal selector: AUTO, AT2025 or ISO52016.", GH_ParamAccess.item);
        p.AddTextParameter("Method", "Method", "Normal selector: AUTO, MONTHLY or HOURLY.", GH_ParamAccess.item);
        p.AddTextParameter("Zone Id", "Zone", "Zone id for direct generic monthly input.", GH_ParamAccess.item);
        p.AddGenericParameter("Adaptive Control", "Adaptive", "Optional simplified, detailed multi-node, or AVF ISO 52016-3 adaptive-control plan. Accepted only for Profile=ISO52016 + HOURLY; all AT2025, monthly and ISO13790 routes fail closed.", GH_ParamAccess.item);
        p.AddBooleanParameter("Run", "Run", "Execute calculation. Existing EawResult extraction is allowed only when Run=true to keep component behaviour deterministic.", GH_ParamAccess.item);
        p[1].Optional = true; p[2].Optional = true; p[3].Optional = true; p[4].Optional = true; p[5].Optional = true;
    }

    public override void AddedToDocument(GH_Document document)
    {
        base.AddedToDocument(document);
        EawCanvasControlFactory.ScheduleValueList(document, this, 1, "Profile", new[]
        {
            new EawValueListItemSpec("Auto", "\"AUTO\"", true),
            new EawValueListItemSpec("Austria AT2025", "\"AT2025\"", false),
            new EawValueListItemSpec("EN ISO 52016", "\"ISO52016\"", false),
        });
        EawCanvasControlFactory.ScheduleValueList(document, this, 2, "Method", new[]
        {
            new EawValueListItemSpec("Auto", "\"AUTO\"", true),
            new EawValueListItemSpec("Monthly", "\"MONTHLY\"", false),
            new EawValueListItemSpec("Hourly", "\"HOURLY\"", false),
        });
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddGenericParameter("Thermal Balance", "Balance", "EpbThermalBalanceResult.", GH_ParamAccess.item);
        p.AddTextParameter("Status", "Status", "Execution status.", GH_ParamAccess.item);
        p.AddTextParameter("Diagnostics", "Diagnostics", "Contract/method provenance and validation notes.", GH_ParamAccess.list);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ReportHarmonization.DeprecationMessage("Thermal Balance", "Calculate"));
        if (!EawDataAccess.Boolean(da, 5, true))
        {
            da.SetData(1, "NotRun");
            da.SetDataList(2, new[] { "Run=false; no thermal-balance calculation or extraction was performed." });
            return;
        }
        var values = EawDataAccess.ObjectList(da, 0).Select(Unwrap).Where(x => x is not null).ToArray();
        if (values.Length == 0) throw new ArgumentException("Input is required.");
        var profile = EawDataAccess.Text(da, 1, "AUTO").Trim().ToUpperInvariant();
        var method = EawDataAccess.Text(da, 2, "AUTO").Trim().ToUpperInvariant();
        var zoneId = EawDataAccess.Text(da, 3, "ZT1");
        var adaptive = Unwrap(EawDataAccess.Object(da, 4));
        if(adaptive is not null && adaptive is not Iso52016Part3AdaptiveControlPlan && adaptive is not Iso52016Part3DetailedAdaptiveControlPlan && adaptive is not Iso52016Part3AvfControlPlan) throw new ArgumentException($"Adaptive Control expects an ISO 52016-3 simplified, detailed, or AVF control plan; received {adaptive.GetType().Name}.");
        var adaptiveDiagnostics = new List<string>();

        EpbThermalBalanceResult result;
        if (values.Length == 1 && values[0] is EawResolvedEpbModel resolvedModel)
        {
            if(adaptive is not null)
                throw new InvalidOperationException("Resolved EPB Model + Adaptive Control requires the dedicated multi-zone same-hour Part1↔Part3 coordinator. The single-zone compatibility controller is not applied implicitly.");
            if(profile is "AT2025" or "ISO13790_LEGACY") throw new InvalidOperationException("Resolved EPB Model is the generic ISO52016 route and is incompatible with AT2025/ISO13790 legacy profiles.");
            if(method is "MONTHLY" or "LEGACY_5R1C") throw new InvalidOperationException("Resolved EPB Model currently materializes the ISO52016 hourly route; use Method=AUTO or HOURLY.");
            var materialization=EawIso52016HourlyMaterializer.Materialize(resolvedModel);
            result=EawIso52016HourlyExecutor.Execute(materialization,"ISO52016");
        }
        else if (values.Length == 1 && values[0] is EawResult eawResult)
        {
            if(adaptive is not null) throw new InvalidOperationException("Adaptive Control cannot be retroactively applied to an embedded EawResult. Supply an Iso52016HourlySolverInput so the same-hour Part1↔Part3 loop can execute.");
            result = eawResult.Data?.ThermalBalance ?? throw new InvalidOperationException("EawResult has no embedded ThermalBalance. Re-run Complete Calculation with Phase 7.10+.");
            CheckRequested(profile, method, result);
        }
        else if (values.Length == 1 && values[0] is EawModel model)
        {
            if(adaptive is not null) throw new InvalidOperationException("Adaptive Control is generic ISO52016+HOURLY only and cannot enter the AT2025 Energieausweis route.");
            if (profile is "ISO52016" or "ISO13790_LEGACY" || method is "HOURLY" or "LEGACY_5R1C") throw new InvalidOperationException("EawModel is an AT2025 authoring contract. AT2025 Hourly and legacy ISO13790 5R1C are not defined national Energy Certificate methods.");
            var execution = AustrianEnergyAssessmentCoordinator.ExecuteComplete(model);
            result = execution.Result.Data?.ThermalBalance ?? throw new InvalidOperationException("AT2025 calculation did not produce a thermal-balance result. Inspect EAW Complete Calculation diagnostics.");
        }
        else if (values.Length == 1 && values[0] is Iso13790FiveR1CCase legacy)
        {
            if(adaptive is not null) throw new InvalidOperationException("Adaptive Control is not defined for the legacy ISO13790 5R1C route.");
            if (profile == "AT2025") throw new InvalidOperationException("AT2025 + ISO13790 legacy 5R1C is intentionally unsupported; the superseded method is research/compatibility only.");
            if (profile == "ISO52016") throw new InvalidOperationException("Iso13790FiveR1CCase is incompatible with Profile=ISO52016.");
            if (method is "MONTHLY" or "HOURLY") throw new InvalidOperationException("Iso13790FiveR1CCase requires Method=AUTO or LEGACY_5R1C.");
            result = Iso13790ThermalBalanceFacade.CalculateLegacyFiveR1C(legacy);
        }
        else if (values.Length == 1 && values[0] is Iso52016HourlySolverInput hourly)
        {
            if (profile is "AT2025" or "ISO13790_LEGACY") throw new InvalidOperationException("Hourly ISO52016 input is incompatible with AT2025 and ISO13790 legacy profiles.");
            if (method is "MONTHLY" or "LEGACY_5R1C") throw new InvalidOperationException("Hourly ISO52016 solver input is incompatible with the requested method.");
            if(adaptive is null) result = Iso52016ThermalBalanceFacade.CalculateHourly(hourly);
            else if(adaptive is Iso52016Part3AdaptiveControlPlan simplified)
            {
                var integrated=Iso52016Part3InteractiveIntegration.Calculate(hourly,simplified);result=integrated.ThermalBalance;adaptiveDiagnostics.Add($"ISO52016-3 simplified interactive control trace: {integrated.ControlTrace.Count} hourly decisions.");adaptiveDiagnostics.AddRange(integrated.ControlTrace.Select(x=>$"Part3[{x.StepIndex}] {x.DecisionId}; theta_op,prov={x.ProvisionalOperativeTemperatureCelsius:0.###}°C; theta_op,final={x.FinalOperativeTemperatureCelsius:0.###}°C; load={x.SignedLoadWatts:0.###} W"));
            }
            else if(adaptive is Iso52016Part3DetailedAdaptiveControlPlan detailed)
            {
                var integrated=Iso52016Part3DetailedInteractiveIntegration.Calculate(hourly,detailed);result=integrated.ThermalBalance;adaptiveDiagnostics.Add($"ISO52016-3 detailed multi-node control trace: {integrated.ControlTrace.Count} hourly decisions.");adaptiveDiagnostics.AddRange(integrated.ControlTrace.Select(x=>$"Part3-Detailed[{x.StepIndex}] {x.DecisionId}; theta_op,prov={x.ProvisionalOperativeTemperatureCelsius:0.###}°C; theta_op,final={x.FinalOperativeTemperatureCelsius:0.###}°C; load={x.SignedLoadWatts:0.###} W; convergence={(x.DetailedPropertyConvergence is null?"n/a":string.Join(",",x.DetailedPropertyConvergence.Attempts.Select(a=>$"{a.Purpose}:{a.PropertyIterations}it/{a.MaxAbsolutePropertyChangeSameUnit:0.###}")))}"));
            }
            else
            {
                var integrated=Iso52016Part3AvfInteractiveIntegration.Calculate(hourly,(Iso52016Part3AvfControlPlan)adaptive);result=integrated.ThermalBalance;adaptiveDiagnostics.Add($"ISO52016-3 AVF Table-34 control trace: {integrated.ControlTrace.Count} hourly decisions; auxiliary={integrated.HourlySolverResult.AnnualAdaptiveEnvelopeAuxiliaryElectricityKilowattHours:0.###} kWh.");adaptiveDiagnostics.AddRange(integrated.ControlTrace.Select(x=>$"Part3-AVF[{x.StepIndex}] {x.Table34RuleId}; mode={x.AvfModeIdentifier}; function={x.MainFunction}; qV={string.Join(",",x.AirFlowRateCubicMetresPerSecondByElement.Select(kv=>$"{kv.Key}:{kv.Value:0.######}"))}; providers={string.Join(",",x.PhysicsProviderByElement.Select(kv=>$"{kv.Key}:{kv.Value}"))}; theta_op,prov={x.ProvisionalOperativeTemperatureCelsius:0.###}°C; theta_op,final={x.FinalOperativeTemperatureCelsius:0.###}°C; load={x.SignedLoadWatts:0.###} W; Paux={x.AuxiliaryElectricPowerWatts:0.###} W"));
            }
        }
        else if (values.All(x => x is Iso52016MonthlyPreprocessedMonth))
        {
            if(adaptive is not null) throw new InvalidOperationException("Adaptive Control requires ISO52016+HOURLY; monthly ISO52016 intentionally fails closed.");
            if (profile is "AT2025" or "ISO13790_LEGACY") throw new InvalidOperationException("Direct ISO52016 monthly preprocessed rows are incompatible with AT2025 and ISO13790 legacy profiles.");
            if (method is "HOURLY" or "LEGACY_5R1C") throw new InvalidOperationException("Monthly ISO52016 preprocessed input is incompatible with the requested method.");
            result = Iso52016ThermalBalanceFacade.CalculateMonthly(zoneId, values.Cast<Iso52016MonthlyPreprocessedMonth>().ToArray());
        }
        else
        {
            throw new ArgumentException("Normal input must be EawResolvedEpbModel. Compatibility inputs: EawResult/EawModel, one Iso52016HourlySolverInput, exactly 12 Iso52016MonthlyPreprocessedMonth rows, or one Iso13790FiveR1CCase.");
        }

        result.Validate();
        da.SetData(0, result);
        da.SetData(1, "Calculated");
        da.SetDataList(2, result.Diagnostics.Concat(adaptiveDiagnostics).Concat(new[] { $"Profile={result.ProfileId}", $"Method={result.Method}", $"Owner={result.MethodOwner}" }).ToArray());
    }

    private static void CheckRequested(string profile, string method, EpbThermalBalanceResult result)
    {
        if (profile != "AUTO" && !string.Equals(profile, result.ProfileId, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Requested Profile={profile} but embedded result Profile={result.ProfileId}.");
        var canonicalMethod = method == "LEGACY_5R1C" ? nameof(EpbThermalBalanceMethod.Legacy5R1C) : method;
        if (method != "AUTO" && !string.Equals(canonicalMethod, result.Method.ToString(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Requested Method={method} but embedded result Method={result.Method}.");
    }

    private static object? Unwrap(object? value)
    {
        object? current = value;
        for (var i = 0; i < 5 && current is not null; i++)
        {
            if (current is IGH_Goo goo)
            {
                var next = goo.ScriptVariable();
                if (next is not null && !ReferenceEquals(next, current)) { current = next; continue; }
            }
            break;
        }
        return current;
    }
}
