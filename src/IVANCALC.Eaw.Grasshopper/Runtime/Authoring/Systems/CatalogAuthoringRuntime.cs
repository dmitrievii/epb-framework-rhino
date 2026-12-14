using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Typed assignment-plan transfer for already authored catalog equipment inputs.
/// No diagnostic HEB study, fixture lookup or output target is accepted.</summary>
public static class CatalogAuthoringRuntime
{
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan plan,H5056InstalledCatalogInputs inputs)
    {
        if(plan.IsPlaceholder || plan.HebStudy is not null || plan.InstalledCatalogInputs is not null || plan.InstalledPhysicalSelection is not null)
            throw new InvalidOperationException("REF9C: one ready assignment-plan owner required.");
        var frozen=inputs.Freeze();
        return plan with {InstalledCatalogInputs=frozen,ValueFingerprint=EawFingerprint.Of(new {plan.ValueFingerprint,InstalledCatalogInputs=frozen})};
    }
    public static EawModel Bind(EawModel model,EawZoneAssignmentPlan? plan)
    {
        if(plan?.InstalledCatalogInputs is not {} inputs)return model;
        if(plan.IsPlaceholder || plan.HebStudy is not null || model.HebStudy is not null || model.InstalledCatalogInputs is not null || model.CoreProject is null || model.AuthoringRoute!="AT_NORMATIVE" || model.RegulatoryPartitions.Count>1)
            throw new InvalidOperationException("REF9C: bind exactly one native installed catalog source.");
        var frozen=inputs.Freeze();
        return model with {InstalledCatalogInputs=frozen,ValueFingerprint=EawFingerprint.Of(new {model.ValueFingerprint,InstalledCatalogInputs=frozen})};
    }
}
