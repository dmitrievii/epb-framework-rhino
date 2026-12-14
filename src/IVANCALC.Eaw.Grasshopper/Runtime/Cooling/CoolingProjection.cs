using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>One nonposting H5058 view of the existing physical common chiller.
/// Never replaces the physical execution core, or combines distinct secondary pumps.</summary>
public static class CoolingProjection
{
    public sealed record PumpSource(string Id,double DesignFlowM3h,double DesignPressurePa,double Efficiency,double DesignElectricalKw)
    {
        public string? ZoneId {get;init;}
    }
    public sealed record Projection(H5058CoolingDefinition Definition,string AhuId,string CoilId,double CoilMaximumKw,double CoilWaterSupplyCelsius,
        PumpSource? RltPump,IReadOnlyList<PumpSource> StaticPumps)
    {
        public bool SourceInputsClosed=>false;
    }
    /// <summary>Bind only explicit method-specific classifications; nameplate values remain owned by physical equipment.</summary>
    public static H5058CoolingDefinition BindIndependentPumps(Projection projection,IReadOnlyDictionary<string,H5058PumpCircuitDefinition> classifications)
    {
        var physical=projection.StaticPumps.Append(projection.RltPump??throw new InvalidOperationException("Missing physical RLT pump")).ToArray();
        Require(physical.Select(p=>p.Id).Distinct(StringComparer.Ordinal).Count()==physical.Length&&classifications.Count==physical.Length&&physical.All(p=>classifications.ContainsKey(p.Id)),"exact pump classification roster required");
        var sources=physical.Select(p=>{
            var c=classifications[p.Id];
            Require(c.DeclaredNominalElectricalPowerKilowatts is null&&c.DeclaredDesignPressurePascal is null&&c.DeclaredDesignVolumeFlowCubicMetresPerSecond is null,"duplicate numerical pump declaration");
            Require(double.IsFinite(p.DesignFlowM3h)&&p.DesignFlowM3h>0&&double.IsFinite(p.DesignPressurePa)&&p.DesignPressurePa>0&&p.Efficiency>0&&p.Efficiency<=1&&double.IsFinite(p.DesignElectricalKw)&&Math.Abs(p.DesignElectricalKw-p.DesignFlowM3h*p.DesignPressurePa/(3600000*p.Efficiency))<1e-12,"invalid physical pump passport");
            return new H5058IndependentPumpDefinition(p.Id,p.ZoneId is null?null:new IVANCALC.Eaw.Core.Primitives.ZoneId(p.ZoneId),c with{DeclaredNominalElectricalPowerKilowatts=p.DesignElectricalKw,DeclaredDesignPressurePascal=p.DesignPressurePa,DeclaredDesignVolumeFlowCubicMetresPerSecond=p.DesignFlowM3h/3600,SourceNote="Physical pump "+p.Id+"; explicit normative classification"});
        }).ToArray();
        return projection.Definition with{IndependentPumps=sources,StaticPumpCircuit=null,RltPumpCircuit=null,SourceInputsClosed=false};
    }
    static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException("HF2B-HF2-HOLD: "+why);}
    public static bool Declared(AhuPhysicalSectionsDraft d)=>d.MonthlyCoolingMedium.HasValue||d.MonthlyCoolingHumidity.HasValue||d.MonthlyCoolingAirDistribution.HasValue||d.MonthlyCoolingDistributionLocation.HasValue;
    public static Projection? Resolve(EawBuildingSystems s,AhuPhysicalSectionsDraft d)
    {
        if(!Declared(d))return null;
        Require(d.Enabled&&d.Cooling!=AhuPhysicalSectionsDraft.CoolingKind.None,"monthly classification requires installed physical cooling coil");
        Require(d.MonthlyCoolingMedium is H5058RltCoolingMediumKind.ChilledWater6_12 or H5058RltCoolingMediumKind.ChilledWater14_18 or H5058RltCoolingMediumKind.ChilledWater18_20,"explicit supported chilled-water class required");
        Require(d.MonthlyCoolingHumidity.HasValue&&Enum.IsDefined(d.MonthlyCoolingHumidity.Value)&&d.MonthlyCoolingAirDistribution.HasValue&&Enum.IsDefined(d.MonthlyCoolingAirDistribution.Value)&&d.MonthlyCoolingDistributionLocation.HasValue&&Enum.IsDefined(d.MonthlyCoolingDistributionLocation.Value),"complete explicit H5058 classifications required");
        Require(d.MonthlyCoolingHumidity!=H5058HumidityRequirement.WithTolerance||d.Cooling==AhuPhysicalSectionsDraft.CoolingKind.Wet,"humidity tolerance requires physical wet coil in this route");
        var coil=s.CoolingCoil??throw new InvalidOperationException("HF2B-HF2-HOLD: missing physical coil");
        Require(s.Cooling.Count==1&&s.Cooling[0].Data?.SharedHydronicCooling is not null,"one existing shared hydronic chiller required");
        var c=s.Cooling[0].Data!;var g=c.Generator;var m=g.Machine;
        Require(g.SystemKind==H5058CoolingSystemKind.WaterCooledCentralCompression&&m.Id==coil.GeneratorId&&m.Id==d.CoolingGeneratorId&&g.RatedCapacityKilowatts>0&&double.IsFinite(g.RatedCapacityKilowatts)&&m.NominalCoolingCapacityKilowatts==g.RatedCapacityKilowatts&&c.CoreDefinition.NominalCoolingCapacityKilowatts==g.RatedCapacityKilowatts&&g.DeclaredEerOrCop is >0&&double.IsFinite(g.DeclaredEerOrCop.Value)&&m.DeclaredEnergyEfficiencyRatio==g.DeclaredEerOrCop&&c.CoreDefinition.GenerationEnergyEfficiencyRatio==g.DeclaredEerOrCop&&!m.UseNormativeDefaults,"inconsistent physical rating, EER or identity");
        Require(c.CoreDefinition.StaticCoolingSystem==H5058StaticCoolingSystemKind.CoolingCeiling16_18&&c.SharedHydronicCooling!.Branches.Select(x=>x.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(c.ZoneIds.Select(x=>x.Value)),"exact installed ceiling branch roster required");
        var air=s.PhysicalProfileSources?.Air;
        Require(air is {Count:1}&&air[0].AhuId==coil.AhuId&&air[0].Zones.Select(x=>x.ZoneId).ToHashSet(StringComparer.Ordinal).SetEquals(c.ZoneIds.Select(x=>x.Value))&&double.IsFinite(air[0].SensibleRecoveryEfficiency)&&air[0].SensibleRecoveryEfficiency>=0&&air[0].SensibleRecoveryEfficiency<=1&&air[0].MoistureRecoveryEfficiency==0,"matching physical recovery passport required");
        var pump=coil.Hydronic?.Distribution.Circulator;
        PumpSource P(Generation.PhysicalDistributionRuntime.Pump p)=>new(p.Id,p.DesignFlowM3h,p.DesignPressurePa,p.Efficiency,p.DesignFlowM3h*p.DesignPressurePa/(3600000*p.Efficiency));
        var pumps=c.SharedHydronicCooling!.Branches.Select(b=>(P(b.Physical.Distribution.Circulator) with{ZoneId=b.ZoneId})).OrderBy(p=>p.Id,StringComparer.Ordinal).ToArray();
        Require(pumps.Select(p=>p.Id).Append(pump?.Id??"NONE").Distinct(StringComparer.Ordinal).Count()==pumps.Length+1,"duplicate physical pump identity");
        var definition=c.CoreDefinition with{ZoneIds=c.ZoneIds,SourceInputsClosed=false,SourceNote="Canonical shared physical chiller projection; periods, pump classification and carrier posting HOLD",GeneratorMachines=new[]{m},CoolingTopology=H5058CoolingTopology.CombinedRltAndStatic,RltCoolingMedium=d.MonthlyCoolingMedium!.Value,RltHumidityRequirement=d.MonthlyCoolingHumidity!.Value,AirDistributionKind=d.MonthlyCoolingAirDistribution!.Value,RltDistributionLocation=d.MonthlyCoolingDistributionLocation!.Value,RltHeatRecoveryPresent=air![0].SensibleRecoveryEfficiency>0,StaticPumpCircuit=null,RltPumpCircuit=null};
        return new(definition,coil.AhuId,coil.CoilId,coil.MaximumKw,coil.WaterSupplyCelsius,pump is null?null:P(pump),pumps);
    }
}
