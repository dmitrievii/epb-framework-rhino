using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
using Gh = IVANCALC.Eaw.Grasshopper.Enums;
using IVANCALC.Eaw.Grasshopper.Runtime.Diagnostics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Comparison extension of canonical Calculate. Returns a distinct HEB receipt,
/// not EawResult, and never enters the statutory result cache or native hourly postings.</summary>
public static class ReferenceComparisonRuntime
{
    private static readonly JsonSerializerOptions Options=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),
        PropertyNameCaseInsensitive=false,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        Converters={new JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy,allowIntegerValues:false)}};
    public static EawReferenceCompatibleSettings Parse(string json)
    {
        if(string.IsNullOrWhiteSpace(json))throw new ArgumentException("REF7E: explicit comparison settings JSON required.");
        using var doc=JsonDocument.Parse(json);
        void Check(JsonElement e){if(e.ValueKind==JsonValueKind.Object){var names=new HashSet<string>(StringComparer.Ordinal);foreach(var p in e.EnumerateObject()){if(!names.Add(p.Name))throw new ArgumentException("REF7E duplicate settings property: "+p.Name);Check(p.Value);}}else if(e.ValueKind==JsonValueKind.Array)foreach(var x in e.EnumerateArray())Check(x);}
        Check(doc.RootElement);
        return JsonSerializer.Deserialize<EawReferenceCompatibleSettings>(json,Options) ?? throw new ArgumentException("REF7E invalid comparison settings.");
    }
    public static string Serialize(EawReferenceCompatibleSettings settings)=>JsonSerializer.Serialize(settings,Options);
    public static EnergyAssessmentExecution Status(string message,Gh.CalculationStatus status)
    {
        var diagnostics=EawDiagnosticsFactory.Build("HEB reference-compatible comparison",new[]{status==Gh.CalculationStatus.Failed?
            EawDiagnosticsFactory.Error(DiagnosticCodes.ReferenceComparisonHold,message):EawDiagnosticsFactory.Warning(DiagnosticCodes.ReferenceComparisonOnly,message)});
        return new(new EawResult("No statutory EAW result",string.Empty,true),status,diagnostics,false);
    }
    public static EnergyAssessmentExecution Execute(EawModel model,string json,CancellationToken cancellationToken=default)
        => ExecuteCore(model,()=>EawHebStudy.FromSettings(Parse(json)),false,cancellationToken);
    public static EnergyAssessmentExecution ExecuteAuthored(EawModel model,CancellationToken cancellationToken=default)
        => ExecuteCore(model,()=>model.HebStudy??throw new InvalidOperationException("Missing authored HEB Study."),true,cancellationToken);
    private static EnergyAssessmentExecution ExecuteCore(EawModel model,Func<EawHebStudy> getStudy,bool authored,CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if(model.IsPlaceholder || model.CoreProject is null || !model.IsAuthoringReady || model.RegulatoryPartitions.Count>1 ||
               model.ResolvedEpbModel is not null || model.SiaAtNormativeMonthly is not null ||
               (!string.IsNullOrEmpty(model.AuthoringRoute) && model.AuthoringRoute!="AT_NORMATIVE") ||
               model.PhysicalResearchOnly || model.PhysicalEquipmentSnapshot is not null || model.Systems?.StaticEnvironmentalEquipment is not null ||
               model.Systems?.StaticHydronicEquipment is not null || model.Systems?.PhysicalProfileSources is not null ||
               model.CalculationClimateOverride is not null || model.MonthlyEnergyNeedOverride is not null ||
               model.CoolingDefinitions.Count!=0 || model.Systems?.Cooling.Count>0 ||
               model.PhotovoltaicDefinitions.Count!=0 || model.BatteryDefinitions.Count!=0 || model.ChpDefinitions.Count!=0 ||
               model.Systems?.Photovoltaic.Count>0 || model.Systems?.Battery.Count>0 || model.Systems?.Chp.Count>0)
                throw new InvalidOperationException("REF7E: comparison currently supports a single native AT monthly catalog plant; no physical research, external thermal override, independent PV, battery or CHP source.");
            BuildingEnergyCalculationCoordinator.RejectNativeAirNetworkOutsideHourly(model,"REF7E comparison");
            CanonicalH505xCalculateRuntime.AssertCalculatePayload(model);
            var validation=AustrianEnergyAssessmentCoordinator.Validate(model);
            // HEB comparison has no cooling-system output. Keep all other authoring guards;
            // never suppress an actual authored cooling plant (rejected above).
            var errors=validation.Diagnostics.Entries.Where(x=>x.Severity=="Error" && x.Code!="EAW-GH-CALC-004").ToArray();
            if(errors.Length>0)throw new InvalidOperationException("REF7E invalid model: "+string.Join("; ",errors.Select(x=>x.Message)));
            if(!authored && model.HebStudy is not null)throw new InvalidOperationException("Competing HEB settings: use either Zone Manager study or legacy JSON, not both.");
            var study=getStudy().Freeze();
            var result=study.Calculate(EnergyAssessmentWorker.PrepareNativeRequest(model),cancellationToken);
            var routeNotes=result.States.Select(x=>x.CalculationRoute).Distinct().Where(x=>x!="Historical-reference-compatible").ToArray();
            return Status("Comparison only; no statutory H5050 admission. "+study.MethodSourceId+(routeNotes.Length==0?"":". "+string.Join("; ",routeNotes)),Gh.CalculationStatus.Completed) with {
                ReferenceCompatible=result.States.Count==1?result.States.Single():null,HebStudy=authored?result:null};
        }
        catch(OperationCanceledException){return Status("Comparison cancelled.",Gh.CalculationStatus.Cancelled);}
        catch(Exception ex){return Status(ex.Message,Gh.CalculationStatus.Failed);}
    }
}
