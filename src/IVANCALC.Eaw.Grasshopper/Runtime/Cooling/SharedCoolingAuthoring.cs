using System.Text.Json;
using System.Text.Json.Serialization;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Building-owned physical plant independent of H5058 use partitions.
/// Preserve the original national source rows; project one hourly plant only.
/// No normative admission, primary hydraulic network or additional energy boundary inferred.</summary>
public static class SharedCoolingAuthoring
{
    const string Source="ZONE_MANAGER:REF15B4HF1F:SHARED_COOLING";
    static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException("REF15B4-HF1F-HOLD: "+message);}
    public sealed record BranchInput(
        [property:JsonRequired] string ZoneId,[property:JsonRequired] double ReservedKw,
        [property:JsonRequired] double SupplyCelsius,[property:JsonRequired] double MinimumSupplyCelsius,[property:JsonRequired] double MaximumSupplyCelsius,
        [property:JsonRequired] double DewPointUpperBoundCelsius,[property:JsonRequired] double DewPointMarginKelvin,[property:JsonRequired] string DewPointEvidence,
        [property:JsonRequired] double RatedTerminalKw,[property:JsonRequired] double RatedMeanDeltaKelvin,[property:JsonRequired] double RatedWaterDeltaKelvin,[property:JsonRequired] double Exponent,[property:JsonRequired] double WaterCapacityKwhM3K,
        [property:JsonRequired] double SupplyUaWPerK,[property:JsonRequired] double ReturnUaWPerK,[property:JsonRequired] double ExternalAmbientCelsius,
        [property:JsonRequired] double DesignFlowM3h,[property:JsonRequired] double DesignPressurePa,[property:JsonRequired] double PumpEfficiency,[property:JsonRequired] double MotorLossFractionToFluid,[property:JsonRequired] bool ColdPipesProtected)
    {
        public SharedCooling.Branch Freeze(Input p)=>new(ZoneId,ReservedKw,new HydronicAuthoring.Input(p.Eer,SupplyCelsius,MinimumSupplyCelsius,MaximumSupplyCelsius,DewPointUpperBoundCelsius,DewPointMarginKelvin,DewPointEvidence,RatedTerminalKw,RatedMeanDeltaKelvin,RatedWaterDeltaKelvin,Exponent,WaterCapacityKwhM3K,SupplyUaWPerK,ReturnUaWPerK,ExternalAmbientCelsius,DesignFlowM3h,DesignPressurePa,PumpEfficiency,MotorLossFractionToFluid,p.MinimumGeneratorCelsius,p.MaximumGeneratorCelsius,ColdPipesProtected).Freeze(ZoneId));
    }
    public sealed record Input([property:JsonRequired] string GeneratorId,[property:JsonRequired] double NominalKw,[property:JsonRequired] double Eer,
        [property:JsonRequired] double MinimumGeneratorCelsius,[property:JsonRequired] double MaximumGeneratorCelsius,
        [property:JsonRequired] string DecoupledHeaderEvidence,[property:JsonRequired] bool DemandDrivenCapacity,[property:JsonRequired] IReadOnlyList<BranchInput> Branches)
    {
        public Input Validate()
        {
            Require(!string.IsNullOrWhiteSpace(GeneratorId)&&GeneratorId==GeneratorId.Trim()&&double.IsFinite(NominalKw)&&NominalKw>0&&double.IsFinite(Eer)&&Eer>0&&!string.IsNullOrWhiteSpace(DecoupledHeaderEvidence)&&Branches is {Count:>=1}&&(Branches.Count>1||DemandDrivenCapacity),"explicit shared chiller rating, EER and independent secondary boundaries required");
            Require(Branches.All(b=>b is not null&&!string.IsNullOrWhiteSpace(b.ZoneId)&&double.IsFinite(b.ReservedKw)&&b.ReservedKw>0)&&Branches.Select(b=>b.ZoneId).Distinct(StringComparer.Ordinal).Count()==Branches.Count&&Branches.Sum(b=>b.ReservedKw)<=NominalKw,"invalid branch roster or reservation sum");
            foreach(var b in Branches)_=b.Freeze(this);
            return this;
        }
    }
    static readonly JsonSerializerOptions Json=new(){WriteIndented=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    public static Input Parse(string raw)
    {
        try{return (JsonSerializer.Deserialize<Input>(raw,Json)??throw new ArgumentException("Missing shared cooling declaration")).Validate();}
        catch(JsonException e){throw new ArgumentException("Invalid shared cooling JSON: "+e.Message,e);}
    }
    public static string Serialize(Input p)=>JsonSerializer.Serialize(p.Validate(),Json);
    // Shared helper is exercised with GH_Chunk stubs; native component Write/Read call this exact key.
    public static void WriteDeclaration(GH_IO.Serialization.GH_IWriter writer,int index,string? raw)
    { if(raw is not null)writer.SetString($"StageGSystemSet{index}Ref15b4Hf1fSharedCooling",raw); }
    public static string? ReadDeclaration(GH_IO.Serialization.GH_IReader reader,int index)
    { var key=$"StageGSystemSet{index}Ref15b4Hf1fSharedCooling";return reader.ItemExists(key)?reader.GetString(key):null; }

    // Re-edit against the retained source partitions, never against a previous physical projection.
    public static EawZoneAssignmentPlan Restore(EawZoneAssignmentPlan p)
    {
        if(p.NormativeCoolingPartitions is not {} original)return p;
        Require(p.Systems is not null,"missing physical systems");
        return p with{Systems=p.Systems! with{Cooling=original},NormativeCoolingPartitions=null};
    }
    public static EawZoneAssignmentPlan Attach(EawZoneAssignmentPlan input,Input authoring)
    {
        var a=authoring.Validate();var p=Restore(input);var s=p.Systems;
        Require(!p.IsPlaceholder&&s is not null&&CanonicalHeating.EligibleForHeating(p),"ordinary resolved project without competing plant required");
        var partitions=s!.Cooling;
        Require(partitions.Count>0&&partitions.All(x=>!x.IsPlaceholder&&x.Data is not null),"resolved normative source partitions required");
        var zoneIds=partitions.SelectMany(x=>x.Data!.ZoneIds).ToArray();var ids=zoneIds.Select(x=>x.Value).ToArray();
        Require(ids.Length==a.Branches.Count&&ids.Distinct(StringComparer.Ordinal).Count()==ids.Length&&ids.ToHashSet(StringComparer.Ordinal).SetEquals(a.Branches.Select(x=>x.ZoneId)),"exact served-zone roster must match original partitions");
        Require(p.Rows.Select(x=>x.ZoneId).Distinct(StringComparer.Ordinal).Count()==p.Rows.Count&&ids.All(z=>p.Rows.Any(r=>r.ZoneId==z)&&p.ZoneHvacLimits.TryGetValue(z,out var l)&&l.CoolingInstalled==true),"one installed cooling terminal per declared zone required");
        var buildings=p.Rows.Where(r=>ids.Contains(r.ZoneId)).Select(r=>r.BuildingId).Distinct(StringComparer.Ordinal).ToArray();
        Require(buildings.Length==1&&!string.IsNullOrWhiteSpace(buildings[0]),"one physical building owner required");
        foreach(var entry in partitions)
        {
            var d=entry.Data!;var c=d.CoreDefinition;
            Require(d.SourceInputsClosed&&d.Generator.SourceInputsClosed&&d.ZoneIds.ToHashSet().SetEquals(c.ZoneIds)&&d.Generator==BuildingModelComponentRuntime.GeneratorDataFromDefinition(c)&&d.SharedHydronicCooling is null&&d.HydronicCooling is null&&d.HydronicCompressorEer is null&&d.DxCompressorEer is null&&d.DxIndoorFanWatts is null&&d.Distribution is null&&d.Storage is null&&d.RltLink is null&&d.FrozenEn15316Part2Emission is null&&c.CapacityResolutionMode==H5058CoolingCapacityResolutionMode.AnnexAAuto&&c.NominalCoolingCapacityKilowatts==0&&c.StaticCoolingSystem is H5058StaticCoolingSystemKind.ChilledWater6_12 or H5058StaticCoolingSystemKind.CoolingCeiling16_18,"ordinary central water template without competing explicit equipment required");
            // Validate the existing pump and equipment template per zone without changing any source row.
            foreach(var z in d.ZoneIds)HydronicAuthoring.ValidateCore(c with{ZoneIds=new[]{z},StaticCoolingSystem=H5058StaticCoolingSystemKind.CoolingCeiling16_18});
        }
        // This is a physical execution view, not a normative partition. BuildingUse is
        // unused by the admitted constant-EER R7H4 path. Original use-specific cores stay intact.
        var core=new H5058CoolingDefinition(zoneIds,H5058CoolingSystemKind.WaterCooledCentralCompression,Source,GenerationEnergyEfficiencyRatio:a.Eer,DistributionEfficiency:1,EmissionEfficiency:1,AuxiliaryFraction:0,SourceInputsClosed:true,CoolingTopology:H5058CoolingTopology.StaticOrDecentralOnly,StaticCoolingSystem:H5058StaticCoolingSystemKind.CoolingCeiling16_18,NominalCoolingCapacityKilowatts:a.NominalKw);
        var g=new EawCoolingGeneratorData(core.SystemKind,core.FinalEnergyCarrier,a.NominalKw,a.Eer,null,new(a.GeneratorId,a.NominalKw,core.SystemKind,DeclaredEnergyEfficiencyRatio:a.Eer,UseNormativeDefaults:false),true,Source);
        var data=new EawCoolingSystemData(zoneIds,"CoolingCeiling",null,null,g,null,core,true,Source){SharedHydronicCooling=new(a.Branches.Select(b=>b.Freeze(a)).ToArray(),a.DecoupledHeaderEvidence){DemandDrivenCapacity=a.DemandDrivenCapacity?true:null}};
        var physicalIds=data.SharedHydronicCooling!.Branches.SelectMany(b=>new[]{b.Physical.CircuitId,b.Physical.TerminalId,b.Physical.Distribution.Supply.Id,b.Physical.Distribution.Return.Id,b.Physical.Distribution.Circulator.Id}).Append(a.GeneratorId).ToHashSet(StringComparer.Ordinal);
        var existingIds=s.Heating.SelectMany(h=>h.Data?.ResolvedGenerationPlant?.Generators.Select(g=>g.Id)??Array.Empty<string>()).Concat(s.Dhw.Where(d=>d.Data?.ResolvedHourlyDirectDhw?.IndependentGenerator is not null).Select(d=>d.Data!.ResolvedHourlyDirectDhw!.IndependentGenerator!.Id));
        Require(!existingIds.Any(physicalIds.Contains),"cooling device ID collides with existing heating or DHW generator");
        var next=s with{Cooling=new[]{new EawCoolingSystem("Shared physical cooling; "+a.GeneratorId,EawFingerprint.Of(data),false){Data=data}},ValueFingerprint=EawFingerprint.Of(new{Base=s.ValueFingerprint,Physical=data})};
        var result=p with{Systems=next,NormativeCoolingPartitions=partitions,ValueFingerprint=EawFingerprint.Of(new{Base=p.ValueFingerprint,Physical=data,SourcePartitions=partitions})};
        _=DirectCooling.Resolve(next);var contract=CanonicalEquipment.Resolve(result);
        Require(contract.Findings.Count==0&&contract.Assets.Count(x=>x.Id==a.GeneratorId&&x.OwnerId==buildings[0])==1,"ambiguous physical equipment: "+string.Join(";",contract.Findings));
        return result;
    }
}
