using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Exclusive typed shared-equipment source. Does not invent missing graph, rating or loss-location data.</summary>
public static class SharedAuthoringRuntime
{
    private static void Require(bool ok,string reason){if(!ok)throw new InvalidOperationException("REF9M-HOLD: "+reason);}
    public static H5056SharedMonthlyPlan SelectReferenceTopology(H5056SharedMonthlyPlan plan,bool automatic)
    {
        Require(!automatic||plan.ReferencePipeAllocation is null,"automatic reference topology conflicts with authored pipe allocation");
        Require(!automatic||plan.CalculateBothActualClimates&&plan.IncludeReferenceVentilation&&plan.IncludeAllowableDesign!=false,"automatic reference topology requires allowable paired states");
        return plan with{UseZoneBasedReferenceTopology=automatic};
    }
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan assignment,H5056SharedMonthlyPlan source)
    {
        Require(!assignment.IsPlaceholder&&assignment.HebStudy is null&&assignment.InstalledCatalogInputs is null&&assignment.InstalledPhysicalSelection is null&&assignment.InstalledT59ApSelection is null&&assignment.SharedMonthlyPlan is null,"exclusive assignment owner required");
        var plan=source.Freeze();
        Require(assignment.Rows.Count==plan.Emissions.Count&&assignment.Rows.All(r=>r.BuildingId==plan.BuildingId)&&assignment.Rows.Select(r=>r.ZoneId).ToHashSet().SetEquals(plan.Emissions.Select(e=>e.Id.Value)),"assignment building/zone roster mismatch");
        if(assignment.BuildingOwnershipView is {} owner)
        {
            // REF13B: Stage-G also materializes an empty graph for a deliberately
            // unowned monthly building. It is not a competing equipment source.
            bool empty=owner.ZoneEmitters.Count==0&&owner.BuildingEquipment.Count==0&&owner.Circuits.Count==0&&owner.Findings.Count==0;
            if(!empty)
            {
                Require(EawFingerprint.Of(owner)==EawFingerprint.Of(plan.Owner),"canonical graph and shared source disagree");
                plan=(plan with{Owner=owner}).Freeze();
            }
            else Require(assignment.EquipmentAdmissionSnapshot?.HasDraft!=true,"empty canonical graph has active unresolved draft equipment");
        }
        B.ResolveTopology(plan.Owner,plan.BuildingId,plan.Emissions.Select(e=>e.Id).ToArray());
        return assignment with{SharedMonthlyPlan=plan,BuildingOwnershipView=plan.Owner,ValueFingerprint=EawFingerprint.Of(new{assignment.ValueFingerprint,Shared=plan})};
    }
    public static EawModel Bind(EawModel model,EawZoneAssignmentPlan? assignment)
    {
        if(assignment?.SharedMonthlyPlan is not {} plan)return model;
        Require(model.SharedMonthlyPlan is null&&!assignment.IsPlaceholder&&assignment.HebStudy is null&&assignment.InstalledCatalogInputs is null&&assignment.InstalledPhysicalSelection is null&&assignment.InstalledT59ApSelection is null,"exclusive model owner required");
        RequireExclusiveModel(model,plan);
        var frozen=plan.Freeze();
        return model with{SharedMonthlyPlan=frozen,ValueFingerprint=EawFingerprint.Of(new{model.ValueFingerprint,Shared=frozen})};
    }
    public static void RequireExclusiveModel(EawModel model,H5056SharedMonthlyPlan plan)=>RequireExclusiveModel(model,plan.Emissions.Select(e=>e.Id).ToArray());
    internal static void RequireExclusiveModel(EawModel model,IReadOnlyCollection<IVANCALC.Eaw.Core.Primitives.ZoneId> zones)
    {
        Require(model.CoreProject is not null&&!model.IsPlaceholder&&model.IsAuthoringReady&&model.AuthoringRoute=="AT_NORMATIVE"&&model.ResolvedEpbModel is null&&model.HebStudy is null&&model.InstalledCatalogInputs is null,"ready native AT owner required");
        Require(model.CoreProject!.UseZones.Count==zones.Count&&model.CoreProject.UseZones.Select(z=>z.Id).ToHashSet().SetEquals(zones),"model zone roster mismatch");
        Require(model.RegulatoryPartitions.Count<=1&&model.RegulatoryPartitions.All(p=>p.ZoneIds.ToHashSet().SetEquals(zones.Select(e=>e.Value))&&p.HeatingDhwDefinitions.Count==0&&p.LightingDefinitions.Count==0&&p.RltDefinitions.Count==0&&p.CoolingDefinitions.Count==0),"competing partition owners");
        Require(model.HeatingDhwDefinitions.Count==0&&model.LightingDefinitions.Count==0&&model.RltDefinitions.Count==0&&model.CoolingDefinitions.Count==0&&model.SolarThermalDefinitions.Count==0&&model.PhotovoltaicDefinitions.Count==0&&model.BatteryDefinitions.Count==0&&model.ChpDefinitions.Count==0,"competing technical definitions");
        if(model.Systems is {} s)
            Require(s.Heating.Count==0&&s.Dhw.Count==0&&s.Lighting.Count==0&&s.Rlt.Count==0&&s.Cooling.Count==0&&s.SolarThermal.Count==0&&s.Photovoltaic.Count==0&&s.Battery.Count==0&&s.Chp.Count==0&&s.FrozenDistrictEnergyNetworks.Count==0&&s.FrozenEn48Heaters.Count==0,"competing installed system owner");
    }
}
