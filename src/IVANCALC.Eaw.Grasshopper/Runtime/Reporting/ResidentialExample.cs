using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One authoring contract shared by the native example and managed component-chain checks.
/// The explicit equipment owns site NAT; the paired Climate component owns monthly weather only.</summary>
public static class ResidentialExample
{
    public const double DesignTemperature = -13.4;
    public const int CadastralCommunity = 67612;
    public const double Elevation = 750;
    public static H5056InstalledPhysicalSelection Equipment(EawZoneAssignmentPlan plan)
    {
        if(plan.IsPlaceholder || plan.Rows.Count!=1 || plan.Rows[0].UseProfileId!="WG_1_2")
            throw new InvalidOperationException("Single residential zone authoring did not resolve.");
        return new H5056InstalledPhysicalSelection(new ZoneId(plan.Rows[0].ZoneId),"HF3 residential gas example",
            H5056PhysicalOperatorResolution.DescribeLegacyOperator(H5056HeatingDhwPreset.EfhGasCombination70_55),
            new H5056InstalledCatalogInputs("HF3 equipment-owned design temperature",H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,DesignTemperature));
    }
    public static void RequireOwner(EawModel model)
    {
        if(!model.IsAuthoringReady || model.ClimateContext is not {HasNormativeComparisonPair:true,DeclaredSiteDesignTemperatureCelsius:null,CadastralCommunityNumber:CadastralCommunity,ElevationMetres:Elevation} ||
            model.InstalledPhysicalSelection is not {} selection || selection.ClimateAndAssessment.SiteDesignOutdoorTemperatureCelsius!=DesignTemperature ||
            model.InstalledCatalogInputs?.SiteDesignOutdoorTemperatureCelsius!=DesignTemperature || model.HeatingDhwDefinitions.Count!=1)
            throw new InvalidOperationException("HF3 requires paired monthly Climate without a declared NAT, and one saved physical equipment owner with the declared design temperature.");
        PhysicalAuthoringRuntime.RequirePartitionParity(model);
    }
    public static void RequireCurrentResult(EawCalculationResultData data,EawModel model)
    {
        if(data.Status is "NotRun" or "Failed" || data.SourceModelFingerprint!=model.ValueFingerprint || data.Diagnostics.Any(d=>d.Code=="EAW-GH-CALC-001" && d.Message.StartsWith("Run is false",StringComparison.Ordinal)))
            throw new InvalidOperationException("Current Calculate result is absent, failed, or stale: "+data.Status+"; "+string.Join("; ",data.Diagnostics.Select(d=>d.Message)));
    }
}
