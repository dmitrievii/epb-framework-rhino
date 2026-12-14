using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static class HebAuthoringRuntime
{
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan plan,EawHebStudy? study)
    {
        if(study is null)return plan;
        if(plan.HebStudy is not null || plan.InstalledCatalogInputs is not null || plan.InstalledPhysicalSelection is not null)throw new InvalidOperationException("HEB study already owned by Assignment Plan.");
        var frozen=study.Freeze();
        return plan with {HebStudy=frozen,ValueFingerprint=EawFingerprint.Of(new {plan.ValueFingerprint,HebStudy=frozen})};
    }
    public static EawModel Bind(EawModel model,EawZoneAssignmentPlan? plan)
    {
        if(plan?.HebStudy is not {} study)return model;
        if(plan.IsPlaceholder || model.HebStudy is not null || model.CoreProject is null || model.AuthoringRoute!="AT_NORMATIVE")
            throw new InvalidOperationException("HEB study must be bound exactly once to a ready native AT Assignment Plan/Model.");
        var frozen=study.Freeze();
        return model with {HebStudy=frozen,ValueFingerprint=EawFingerprint.Of(new {model.ValueFingerprint,HebStudy=frozen})};
    }
}
