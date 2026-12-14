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
        var e=s.Equipment??throw new ArgumentException("T59 equipment required.");
        if(s.ReferencePlantCandidates is {} candidates){
            if(candidates.Any(c=>c is null)||candidates.Count>2||candidates.Select(c=>c.StateAuthority).Distinct().Count()!=candidates.Count||candidates.Select(c=>c.SourceId).Distinct().Count()!=candidates.Count||candidates.SelectMany(c=>new[]{c.HeatingOwnerId,c.DhwOwnerId}).Distinct().Count()!=2*candidates.Count||candidates.Any(c=>c.SourceId==s.SourceId)||candidates.Count>1&&candidates.Any(c=>c.StateAuthority=="Unassigned"))throw new ArgumentException("T59 reference candidate ownership conflict.");
            foreach(var candidate in candidates)candidate.Validate();
            var owners=candidates.SelectMany(c=>new[]{c.HeatingOwnerId,c.DhwOwnerId}.Concat(c.PhysicalGeneration?.Backup is {} b?new[]{b.OwnerId}:Array.Empty<string>()).Concat(c.MonthlyCarrierSelection is {} m?new[]{m.DistributionOwnerId}:Array.Empty<string>())).ToArray();
            if(owners.Distinct(StringComparer.Ordinal).Count()!=owners.Length)throw new ArgumentException("REF12H6 duplicate reference generator owner.");
            if(candidates.Where(c=>c.MonthlyCarrierSelection is not null).Select(c=>c.MonthlyCarrierSelection!.SourceId).Any(x=>new[]{s.SourceId,s.ApReportedGasAccountingSource,e.ApWitnessSource}.Contains(x)))throw new ArgumentException("REF12H39 reference settlement authority conflicts with AP reporting.");
            if(s.ActualPhysicalGeneration is {} a&&new[]{a.Chp.GeneratorId,a.DistributionOwnerId,a.DhwOwnerId,a.Backup?.OwnerId}.Any(x=>x is not null&&owners.Contains(x)))throw new ArgumentException("REF12H39 conflicting Actual/reference owners.");
        }
        var physicalOwners=(s.ReferencePlantCandidates??Array.Empty<H5050T59ReferencePlantCandidate>()).SelectMany(c=>new[]{c.HeatingOwnerId,c.DhwOwnerId}.Concat(c.PhysicalGeneration?.Backup is {} backup?new[]{backup.OwnerId}:Array.Empty<string>()).Concat(c.MonthlyCarrierSelection is {} monthly?new[]{monthly.DistributionOwnerId}:Array.Empty<string>())).ToArray();
        s.ActualPhysicalGeneration?.Validate(s,physicalOwners);
        if(s.ApReportedGasAccountingSource is not null&&(string.IsNullOrWhiteSpace(s.ApReportedGasAccountingSource)||!e.ApWitnessAuxiliaryPowerKilowatts.HasValue))throw new ArgumentException("AP accounting requires a separate declared reporting source and auxiliary witness.");
        if(string.IsNullOrWhiteSpace(s.SourceId)||string.IsNullOrWhiteSpace(s.ZoneId.Value)||!double.IsFinite(s.SiteDesignTemperatureCelsius)||s.SiteDesignTemperatureCelsius>=20||
            new[]{e.GrossFloorAreaSquareMetres,e.NetFloorAreaSquareMetres,e.ChpBasePowerKilowatts,e.ChpShare,e.ChpHigherLowerRatio,e.BackupPowerKilowatts,e.BackupHigherLowerRatio,e.HeatingBranchMetres,e.HeatingBranchDiameterMillimetres,e.DhwBranchMetres,e.DhwStorageLitres,e.DhwStorageTemperatureCelsius}.Any(x=>!double.IsFinite(x)||x<=0)||e.ChpShare>1||e.ChpHigherLowerRatio<1||e.BackupHigherLowerRatio<1||e.BackupPumpAreaSquareMetres!=0||e.DhwStorageTemperatureCelsius!=65||Math.Abs(e.NetFloorAreaSquareMetres-.8*e.GrossFloorAreaSquareMetres)>1e-8||
            (e.ApWitnessAuxiliaryPowerKilowatts is double w&&(!double.IsFinite(w)||w<0||string.IsNullOrWhiteSpace(e.ApWitnessSource)))||(e.ApWitnessAuxiliaryPowerKilowatts is null&&!string.IsNullOrWhiteSpace(e.ApWitnessSource)))throw new ArgumentException("T59 requires the supported explicit local topology and sourced auxiliary witness, if any.");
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
        var defs=Array.AsReadOnly(new[]{Definition(s)});
        var bound=model with{InstalledT59ApSelection=s,HeatingDhwDefinitions=defs,RegulatoryPartitions=Array.AsReadOnly(model.RegulatoryPartitions.Select(p=>p with{HeatingDhwDefinitions=defs}).ToArray()),ValueFingerprint=EawFingerprint.Of(new{model.ValueFingerprint,T59=s})};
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
