using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static class T59AuthoringRuntime
{
    private sealed record Contract(H5050T59ApSelection T59Ap);
    private static readonly JsonSerializerOptions Options=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),WriteIndented=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    public static bool IsContract(string? text)
    {
        if(string.IsNullOrWhiteSpace(text))return false;
        using var doc=JsonDocument.Parse(text);
        return doc.RootElement.ValueKind==JsonValueKind.Object&&doc.RootElement.TryGetProperty("t59Ap",out _);
    }
    public static H5050T59ApSelection Parse(string text)
    {
        using var doc=JsonDocument.Parse(text);
        void Check(JsonElement e){if(e.ValueKind==JsonValueKind.Object){var names=new HashSet<string>(StringComparer.Ordinal);foreach(var p in e.EnumerateObject()){if(!names.Add(p.Name))throw new ArgumentException("Duplicate T59 field: "+p.Name);Check(p.Value);}}else if(e.ValueKind==JsonValueKind.Array)foreach(var x in e.EnumerateArray())Check(x);}
        Check(doc.RootElement);
        var obj=doc.RootElement.GetProperty("t59Ap");
        foreach(var name in new[]{"zoneId","sourceId","equipment","siteDesignTemperatureCelsius"})
            if(!obj.TryGetProperty(name,out _))throw new ArgumentException("Missing T59 field: "+name);
        var equipment=obj.GetProperty("equipment");
        foreach(var name in new[]{"grossFloorAreaSquareMetres","netFloorAreaSquareMetres","chpBasePowerKilowatts","chpShare","chpHigherLowerRatio","backupPowerKilowatts","backupHigherLowerRatio","backupPumpAreaSquareMetres","heatingBranchMetres","heatingBranchDiameterMillimetres","dhwBranchMetres","dhwStorageLitres","dhwStorageTemperatureCelsius"})
            if(!equipment.TryGetProperty(name,out _))throw new ArgumentException("Missing T59 equipment field: "+name);
        var s=JsonSerializer.Deserialize<Contract>(text,Options)?.T59Ap??throw new ArgumentException("T59 contract required.");
        Validate(s);return s;
    }
    public static string Serialize(H5050T59ApSelection s){Validate(s);return JsonSerializer.Serialize(new Contract(s),Options);}
    private static void Validate(H5050T59ApSelection s)
    {
        try{s.ValidateDeclaration();}
        catch(InvalidOperationException ex){throw new ArgumentException(ex.Message,nameof(s),ex);}
    }
    public static H5056HeatingDhwDefinition Definition(H5050T59ApSelection s)=>new(s.ZoneId,H5056HeatingDhwPreset.EfhHydrogenFuelCell,s.SourceId);
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan plan,H5050T59ApSelection s)
    {
        Validate(s);
        if(plan.IsPlaceholder||plan.HebStudy is not null||plan.InstalledCatalogInputs is not null||plan.InstalledPhysicalSelection is not null||plan.SharedMonthlyPlan is not null||plan.InstalledT59ApSelection is not null||plan.Rows.Count!=1||plan.Rows[0].ZoneId!=s.ZoneId.Value||plan.Rows[0].UseProfileId!="WG_1_2")throw new InvalidOperationException("T59 requires one exclusive EFH assignment owner.");
        return plan with{InstalledT59ApSelection=s,ValueFingerprint=EawFingerprint.Of(new{plan.ValueFingerprint,T59=s})};
    }
    public static EawModel Bind(EawModel model,EawZoneAssignmentPlan? plan)
    {
        if(plan?.InstalledT59ApSelection is not {} s)return model;
        PhysicalAuthoringRuntime.RequirePartitionParity(model);
        // Existing graph must not own an additional heating definition.
        if(model.HeatingDhwDefinitions.Count!=0||model.InstalledT59ApSelection is not null)throw new InvalidOperationException("T59: competing installed heating owner.");
        var bound=PhysicalAuthoringRuntime.BindLocalHeatingPayload(model,Definition(s)) with
            {InstalledT59ApSelection=s,ValueFingerprint=EawFingerprint.Of(new{model.ValueFingerprint,T59=s})};
        RequireModel(bound);return bound;
    }
    public static void RequireModel(EawModel model)
    {
        var s=model.InstalledT59ApSelection??throw new InvalidOperationException("Missing T59 owner.");Validate(s);
        var zones=model.CoreProject?.UseZones;
        if(model.IsPlaceholder||!model.IsAuthoringReady||model.AuthoringRoute!="AT_NORMATIVE"||model.CoreProject?.RegulatoryContext.BuildingCategory!=BuildingCategory.SingleFamilyHouse||zones is not {Count:1}||zones[0].Id!=s.ZoneId||zones[0].UsageProfileId.Value!="WG_1_2"||!zones[0].IsHeated||zones[0].IsCooled||Math.Abs(zones[0].ConditionedGrossFloorAreaSquareMetres-s.Equipment.GrossFloorAreaSquareMetres)>1e-8||
            model.HebStudy is not null||model.InstalledCatalogInputs is not null||model.InstalledPhysicalSelection is not null||model.SharedMonthlyPlan is not null||model.RegulatoryPartitions.Count>1||model.ChpDefinitions.Count!=0||model.BatteryDefinitions.Count!=0||model.PhotovoltaicDefinitions.Count!=0||model.SolarThermalDefinitions.Count!=0||model.Systems?.Heating.Count is >0||model.Systems?.Dhw.Count is >0||model.Systems?.SolarThermal.Count is >0||model.Systems?.Chp.Count is >0||model.Systems?.Battery.Count is >0||model.Systems?.Photovoltaic.Count is >0||model.HeatingDhwDefinitions.Count!=1||model.HeatingDhwDefinitions[0]!=Definition(s)||model.RltDefinitions.Count!=0||model.CoolingDefinitions.Count!=0||model.LightingDefinitions.Count!=0||model.PhysicalResearchOnly||model.PhysicalEquipmentSnapshot is not null)throw new InvalidOperationException("T59 requires one exclusive native monthly EFH physical owner, without competing energy systems.");
        PhysicalAuthoringRuntime.RequirePartitionParity(model);
        CanonicalH505xCalculateRuntime.AssertCalculatePayload(model);
    }
}
