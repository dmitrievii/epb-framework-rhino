using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Orchestration;
using B=IVANCALC.Eaw.Normative.At2025.H5056_1.H5056SharedMonthlyBuildingBalance;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One saved monthly equipment owner, using the existing typed binding routes.</summary>
public static class MonthlyEquipmentAuthoring
{
    private sealed record SharedContract(H5056SharedMonthlyPlan SharedMonthly);
    private static readonly JsonSerializerOptions Options=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),WriteIndented=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,Converters={new JsonStringEnumConverter(global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.EnumIdentityPolicy,allowIntegerValues:false)}};
    public static bool IsShared(string? text)
    {
        if(string.IsNullOrWhiteSpace(text))return false;
        using var doc=JsonDocument.Parse(text);
        return doc.RootElement.ValueKind==JsonValueKind.Object&&doc.RootElement.TryGetProperty("sharedMonthly",out _);
    }
    public static H5056SharedMonthlyPlan ParseShared(string text)
    {
        using var doc=JsonDocument.Parse(text);
        void Check(JsonElement e){if(e.ValueKind==JsonValueKind.Object){var names=new HashSet<string>(StringComparer.Ordinal);foreach(var p in e.EnumerateObject()){if(!names.Add(p.Name))throw new ArgumentException("Duplicate equipment field: "+p.Name);Check(p.Value);}}else if(e.ValueKind==JsonValueKind.Array)foreach(var x in e.EnumerateArray())Check(x);}
        Check(doc.RootElement);
        var root=doc.RootElement.GetProperty("sharedMonthly");
        foreach(var name in new[]{"owner","buildingId","physical","generator","auxiliary","emissions","heatingPumpHours","higherToLowerHeatingValueFactor","source"})if(!root.TryGetProperty(name,out _))throw new ArgumentException("Missing shared equipment field: "+name);
        var plan=JsonSerializer.Deserialize<SharedContract>(text,Options)?.SharedMonthly??throw new ArgumentException("Shared monthly equipment is required.");
        if(plan.Owner is null||plan.Physical is null||plan.Generator is null||plan.Auxiliary is null||plan.Emissions is null||plan.HeatingPumpHours is null||string.IsNullOrWhiteSpace(plan.Source))throw new ArgumentException("Incomplete shared equipment contract.");
        plan=plan.Freeze();
        var ids=plan.Emissions.Select(e=>e.Id).ToArray();
        B.ResolveTopology(plan.Owner,plan.BuildingId,ids);
        if(plan.Owner.BuildingEquipment.Any(e=>e.BuildingId!=plan.BuildingId)||!plan.Owner.ZoneEmitters.Select(e=>e.ZoneId).ToHashSet().SetEquals(ids.Select(x=>x.Value)))throw new ArgumentException("Shared equipment must have exactly one building and its declared zone roster.");
        if(plan.UseZoneBasedReferenceTopology)SharedAuthoringRuntime.SelectReferenceTopology(plan,true);
        return plan;
    }
    public static string SerializeShared(H5056SharedMonthlyPlan source)
    {
        var plan=source.Freeze();var text=JsonSerializer.Serialize(new SharedContract(plan),Options);
        if(EawFingerprint.Of(ParseShared(text))!=EawFingerprint.Of(plan))throw new InvalidOperationException("Shared equipment serialization changes the physical contract.");
        return text;
    }
    public static string Canonical(string text)=>IndependentPlantAuthoring.IsContract(text)?IndependentPlantAuthoring.Serialize(IndependentPlantAuthoring.Parse(text)):IsShared(text)?SerializeShared(ParseShared(text)):T59AuthoringRuntime.IsContract(text)?T59AuthoringRuntime.Serialize(T59AuthoringRuntime.Parse(text)):InstalledEquipmentAuthoring.Serialize(InstalledEquipmentAuthoring.Parse(text));
    /// <summary>Default topology for saved paired calculations. Manual allocation and
    /// explicit comparison input overrides are preserved.</summary>
    public static H5056SharedMonthlyPlan ResolveSavedSharedReferenceDefaults(H5056SharedMonthlyPlan plan)
        => plan.CalculateBothActualClimates && plan.IncludeReferenceVentilation && plan.IncludeAllowableDesign!=false && plan.ReferencePipeAllocation is null
            ? SharedAuthoringRuntime.SelectReferenceTopology(plan,true):plan;
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan plan,string text)
        => PhysicalGraphExecution.Attach(plan,text);
    public static string Seed(EawZoneAssignmentPlan? plan)=>plan?.IndependentMonthlyPlantGroups is {} groups?IndependentPlantAuthoring.Serialize(groups):plan?.SharedMonthlyPlan is {} shared?SerializeShared(shared):plan?.InstalledT59ApSelection is {} t59?T59AuthoringRuntime.Serialize(t59):plan?.InstalledPhysicalSelection is {} installed?InstalledEquipmentAuthoring.Serialize(installed):"";
    public static string Kind(string? text)=>string.IsNullOrWhiteSpace(text)?"Not declared":IndependentPlantAuthoring.IsContract(text)?"Independent plant groups":IsShared(text)?"Shared building plant":T59AuthoringRuntime.IsContract(text)?"Fuel cell / CHP":"Installed equipment";
}
