using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Orchestration;

/// <summary>Physical RLT/cooling input to Calculate for the existing AP-compatible convention.
/// No result vectors or statutory override. Building, heating and lighting remain request-owned.</summary>
public sealed record H5050InstalledAirServiceSelection(string SourceId,
    IReadOnlyList<H5057RltDefinition> RltDefinitions,
    IReadOnlyList<H5058CoolingDefinition> CoolingDefinitions)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ComparativePlantDefinition? ReferencePlant {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050ComparativePlantDefinition? AllowablePlant {get;init;}

    // Explicit benchmark selection; result is not a full air-service allowance.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public H5050AllowableHwbDiagnostic.DesignBenchmark? NwgAllowableHeatingBenchmark {get;init;}

    // REF12H13: ordinary typed NWG requests use the same assessment mapping
    // as the existing physical heating selection. Explicit comparator overrides
    // remain non-certifying; an independently authored allowable plant wins.
    internal H5050AllowableHwbDiagnostic.DesignBenchmark? ResolveAllowableBenchmark(EawCalculationRequest request)
        =>H505xPhysicalInputBinding.ResolveAirBenchmark(request,NwgAllowableHeatingBenchmark,AllowablePlant);

    /// <summary>Compatibility query over the canonical physical input boundary.</summary>
    public static bool CanAutoBind(EawCalculationRequest r)=>H505xPhysicalInputBinding.CanBindOrdinaryAir(r);

    /// <summary>Bind the already authored physical air equipment without a second copy of
    /// its parameters, fixture identifiers, or a numerical target. The caller must explicitly
    /// select the existing AP-compatible (non-certifying) convention.</summary>
    public static EawCalculationRequest FromAuthoredRequest(EawCalculationRequest request,string sourceId)
    {
        ArgumentNullException.ThrowIfNull(request);
        if(H505xPhysicalInputBinding.HasSharedAirAuthority(request) || request.InstalledAirServiceSelection is not null || string.IsNullOrWhiteSpace(sourceId))
            throw new InvalidOperationException("REF12H14: one explicit air-service source authority required.");
        var selection=new H5050InstalledAirServiceSelection(sourceId,
            Array.AsReadOnly(request.RltDefinitions.ToArray()),Array.AsReadOnly(request.CoolingDefinitions.ToArray()));
        return request with {InstalledAirServiceSelection=selection,
            RltDefinitions=Array.Empty<H5057RltDefinition>(),CoolingDefinitions=Array.Empty<H5058CoolingDefinition>()};
    }

    internal EawCalculationRequest Bind(EawCalculationRequest request)
        =>H505xPhysicalInputBinding.ImportAirServices(request,this);

    internal static EawCalculationRequest BindAuthored(EawCalculationRequest request,string source,
        out H5050AllowableHwbDiagnostic.DesignBenchmark? benchmark)
        =>H505xPhysicalInputBinding.BindOrdinaryAir(request,source,out benchmark);
}
