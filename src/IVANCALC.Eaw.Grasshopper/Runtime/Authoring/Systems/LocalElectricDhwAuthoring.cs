using System.Globalization;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Explicit ordinary zone-local point-of-use electric DHW authoring.
/// Independent of the room heating generator. No DHW energy or runtime is supplied.</summary>
public static class LocalElectricDhwAuthoring
{
    public const string Mode="LOCAL_ELECTRIC_DHW";
    public const string Source="ZONE_MANAGER:LOCAL_ELECTRIC_DHW";
    public const string Technology="DIRECT_ELECTRIC_DHW";
    public static string CircuitId(string id)=>id+":DIRECT";
    public sealed record Device(string ZoneId,string GeneratorId,double NominalKw,H5056DhwFittingType Fitting,H5056DhwAccountingType Accounting);
    static void Need(bool condition,string detail){if(!condition)throw new InvalidOperationException("LOCAL-ELECTRIC-DHW-HOLD: "+detail);}
    public static IReadOnlyList<Device> Parse(string? raw,IReadOnlyCollection<string> zoneIds)
    {
        Need(!string.IsNullOrWhiteSpace(raw)&&zoneIds.Count>0&&zoneIds.Distinct(StringComparer.Ordinal).Count()==zoneIds.Count,"explicit complete zone roster required");
        var devices=new List<Device>();
        foreach(var row in raw!.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            var a=row.Split('|',StringSplitOptions.TrimEntries);
            Need(a.Length==5,"zone|generator ID|nominal kW|fitting|accounting required");
            Need(a[1].Length>0&&a[1].All(c=>char.IsLetterOrDigit(c)||c=='-'||c=='_'),"invalid physical generator ID");
            var validRating=double.TryParse(a[2],NumberStyles.Float,CultureInfo.InvariantCulture,out var kw)&&double.IsFinite(kw)&&kw>0;
            var validFitting=Enum.TryParse<H5056DhwFittingType>(a[3],out var fitting)&&Enum.IsDefined(fitting);
            var validAccounting=Enum.TryParse<H5056DhwAccountingType>(a[4],out var accounting)&&Enum.IsDefined(accounting);
            Need(validRating&&validFitting&&validAccounting,"invalid rating/fitting/accounting");
            devices.Add(new(a[0],a[1],kw,fitting,accounting));
        }
        Need(devices.Count==zoneIds.Count&&devices.Select(d=>d.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(zoneIds)&&devices.Select(d=>d.GeneratorId).Distinct(StringComparer.Ordinal).Count()==devices.Count,"one distinct physical device per declared zone required");
        return devices.OrderBy(d=>d.ZoneId,StringComparer.Ordinal).ToArray();
    }
    public static IReadOnlyList<EawDhwSystem> Materialize(string? raw,IReadOnlyCollection<string> zoneIds)
        =>Parse(raw,zoneIds).Select(d=>{
            var loss=new H5056DhwLossInput(d.Fitting,d.Accounting,H5056PipeLocation.Conditioned,H5056PipeInsulationRatio.OneThird,true,
                H5056PipeLocation.Conditioned,H5056PipeInsulationRatio.OneThird,true,false,H5056DhwBranchMaterial.Copper,
                H5056DhwUsageCategory.OfficeRestaurantEducationRetail,H5056DhwStorageType.None,false,false,false,H5056PipeLocation.Conditioned,
                1,null,false,false,Source+":"+d.GeneratorId)
                {ProjectDeclaredAndValidated=true,DistributionAndRiserApplicable=false,DistributionLengthMetres=0,RiserLengthMetres=0,BranchLengthMetres=0,CirculationDistributionLengthMetres=0,CirculationRiserLengthMetres=0,StorageVolumeLitres=0};
            _=new H5056DhwPhysicalTopology(loss,H5056DhwGeneratorConnection.IndependentDirectElectric,d.GeneratorId,Source).Validate();
            var generator=new EawHeatGeneratorData(H5056GeneratorKind.DirectElectric,H5056EnergyCarrier.Electricity,d.NominalKw,false,Technology,
                null,null,null,null,null,null,null,null,new H5056SystemOverrides(),true,Source)
                {PhysicalOwnerId=d.GeneratorId,MaximumAvailableThermalPowerKilowatts=d.NominalKw,AbsoluteThermalPowerLimitKilowatts=d.NominalKw,DeclaredHeatConversionEfficiency=1};
            var data=new EawDhwSystemData(new[]{new ZoneId(d.ZoneId)},null,null,generator,false,true,Source+":"+d.GeneratorId){AuthoredLossInput=loss};
            return new EawDhwSystem("Local instantaneous electric DHW · "+d.ZoneId,EawFingerprint.Of(data),false){Data=data};
        }).ToArray();

    public static bool IsDeclared(EawDhwSystem row)=>row.Data?.SourceNote.StartsWith(Source+":",StringComparison.Ordinal)==true;
    public static IReadOnlyDictionary<ZoneId,EawDhwSystemData> ValidateRoster(IReadOnlyList<EawDhwSystem> rows,IReadOnlyCollection<ZoneId> zones)
    {
        Need(rows.Count==zones.Count&&rows.Count>0&&rows.All(IsDeclared),"exact independent local DHW declaration required");
        var data=rows.Select(r=>r.Data!).ToArray();
        Need(data.All(d=>d.ZoneIds.Count==1&&!d.Circulation&&d.Distribution is null&&d.Storage is null&&d.ResolvedHourlyDirectDhw is null&&
            d.Generator is {GeneratorKind:H5056GeneratorKind.DirectElectric,EnergyCarrier:H5056EnergyCarrier.Electricity,CombinedDhw:false,RatedPowerKilowatts:>0,PhysicalOwnerId:not null,DeclaredHeatConversionEfficiency:1}&&
            double.IsFinite(d.Generator.RatedPowerKilowatts!.Value)&&d.Generator.MaximumAvailableThermalPowerKilowatts==d.Generator.RatedPowerKilowatts&&d.Generator.AbsoluteThermalPowerLimitKilowatts==d.Generator.RatedPowerKilowatts&&
            d.AuthoredLossInput is {ProjectDeclaredAndValidated:true,SourceTranscribed:false,DistributionAndRiserApplicable:false,HasCirculation:false,StorageType:H5056DhwStorageType.None,SystemUnitCount:1,
                DistributionLengthMetres:0,RiserLengthMetres:0,BranchLengthMetres:0,CirculationDistributionLengthMetres:0,CirculationRiserLengthMetres:0,StorageVolumeLitres:0}),
            "only explicitly rated instantaneous electric point-of-use with zero pipes/no storage or circulation is admitted");
        Need(data.Select(d=>d.ZoneIds.Single()).ToHashSet().SetEquals(zones)&&data.Select(d=>d.Generator.PhysicalOwnerId).Distinct(StringComparer.Ordinal).Count()==data.Length,"duplicate device or zone scope mismatch");
        return data.ToDictionary(d=>d.ZoneIds.Single());
    }

    /// <summary>Exact extension point for Master-owned Stage-D materializer.
    /// Returns false for every legacy topology; malformed declared local topology throws.
    /// No numerical source or execution admission is inferred.</summary>
    public static bool TryBindDefinitions(IReadOnlyList<EawHeatingSystem> heating,IReadOnlyList<EawDhwSystem> dhw,out List<H5056HeatingDhwDefinition> definitions)
    {
        definitions=new();
        if(!dhw.Any(IsDeclared))return false;
        Need(heating.Count>0&&heating.All(h=>!h.IsPlaceholder&&h.Data is {Generator:{GeneratorKind:H5056GeneratorKind.Boiler,EnergyCarrier:H5056EnergyCarrier.NaturalGas,TypeId:"GAS_STANDARD_BOILER",CombinedDhw:false},Dhw:null}),"local electric pairing requires explicit standard gas space heating only");
        var heat=heating.SelectMany(h=>h.Data!.CoreDefinitions).ToArray();
        var roster=ValidateRoster(dhw,heat.Select(d=>d.ZoneId).ToArray());
        Need(heat.Select(d=>d.ZoneId).Distinct().Count()==heat.Length&&heat.All(d=>d.DhwTopology is null&&d.StorageTopology.All(s=>s.ServiceRole!=H5056StorageServiceRole.DomesticHotWater)),"competing pre-existing DHW topology");
        foreach(var d in heat)
        {
            var w=roster[d.ZoneId];
            definitions.Add(d with{DhwTopology=new H5056DhwPhysicalTopology(w.AuthoredLossInput!,H5056DhwGeneratorConnection.IndependentDirectElectric,w.Generator.PhysicalOwnerId!,Source).Validate()});
        }
        return true;
    }
}
