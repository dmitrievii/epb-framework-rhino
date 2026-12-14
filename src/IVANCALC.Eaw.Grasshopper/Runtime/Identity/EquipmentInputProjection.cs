using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Transient building equipment inspection, never a separate equipment source.</summary>
public static class EquipmentInputProjection
{
    public sealed record Point(double X,double Y);
    public sealed record Curve(string Name,string XLabel,string YLabel,string Source,IReadOnlyList<Point> Points);
    public static PropertyValue Input(string key,string unit,double? automatic,double? authored,double? effective,string source,string missing="Deferred / not declared")
    {
        var row=PropertyValue.Numeric(key,unit,automatic,authored,effective,source);
        return row with {Auto=automatic.HasValue?row.Auto:missing,Effective=effective.HasValue?row.Effective:missing};
    }
    public static double? HeatingValue(H5056HeatingDhwDefinition d,string key)
    {
        var cls=d.GeneratorClassification;
        if(key=="HeatingHeatPumpF0")return cls?.HeatPumpSourceSinkFamily is {} family
            ?d.Overrides?.HeatPumpThermodynamicQualityFactor??(cls.ConstructionYear is int year?H5056HeatPumpTable41.DefaultThermodynamicQualityFactor(family,H5056HeatPumpTable41.PeriodFromConstructionYear(year)):null):null;
        if(key=="HeatingGeneratorEfficiency")
        {
            if(cls?.HeatPumpSourceSinkFamily is not null)return null;
            return d.Overrides?.GeneratorEfficiencyAtFullLoad??TemperatureCurveAuthoring.ResolveDeclaredBoiler(cls)?.EfficiencyAtFullLoad??
                (cls?.IndependentProductionGenerator==true?null:H5056ResolvedHeatingEquipment.Defaults(d,H5056HeatingDhwCatalog.Metadata(d.Preset)).GeneratorEfficiencyAtFullLoad);
        }
        if(key=="HeatingStorageVolume"&&H5056ResolvedHeatingEquipment.TryStorage(d,out var store))
            return store.ExplicitVolumeLitres; // Auto needs load sizing and Annex D system-unit allocation.
        return null;
    }
    public static double DhwValue(H5056DhwLossInput d,double bf,double bgf,string key)
    {
        if(d.SystemUnitCount<=0||d.LocalStorageUnitCount is not null)throw new InvalidOperationException("Independent DHW storage unit allocation is not resolved by this view.");
        var area=d.GrossFloorAreaPerSystemSquareMetres is double a?0.8*a:bf/d.SystemUnitCount;
        var p=H5056PhysicalPipeLengths.ResolveDhw(d,area);
        return key switch {"DhwDistributionLength"=>p.Distribution,"DhwRiserLength"=>p.Riser,"DhwBranchLength"=>p.Branch,
            "DhwCirculationDistributionLength"=>p.CirculationDistribution,"DhwCirculationRiserLength"=>p.CirculationRiser,
            "DhwStorageVolume"=>d.StorageVolumeLitres??H5056DhwLossCatalog.StorageVolumeLitres(d.StorageType,area),_=>throw new ArgumentOutOfRangeException(nameof(key))};
    }
    public static double? FanSfp(EawRltSystemData d,bool extract)
    {
        if(LocalFanOwnership.IsLocal(d))return null;
        if(ResidentialFanBinding.IsHeatingOnly(d.FanDefinitionMode))return H5057NormativeDefaults.DefaultSpecificFanPower(ResidentialFanBinding.UsageClass(d.FanDefinitionMode),false,extract);
        if(d.FanDefinitionMode=="PRESSURE_EFFICIENCY")
        {
            var p=extract?d.ExtractPressureRisePascal:d.SupplyPressureRisePascal;var e=extract?d.ExtractFanEfficiency:d.SupplyFanEfficiency;
            return p.HasValue&&e.HasValue?H5057EquationKernel.Eq42To43SpecificFanPower(p.Value,e.Value):null;
        }
        return extract?d.ExtractSpecificFanPower:d.SupplySpecificFanPower;
    }
    public static Curve? FanCurve(EawRltSystemData d,double designFlow,bool extract)
    {
        // Eq.36/37 is a design-flow sensitivity, not a VVS fan-speed model.
        if(d.SystemKind!=H5057SystemKind.AirRenewal||FanSfp(d,extract) is not double sfp||sfp<=0||!double.IsFinite(designFlow)||designFlow<=0)return null;
        return new((extract?"Extract":"Supply")+" fan — constant SFP design sensitivity","Design airflow [m³/h]","Electrical power [kW]","H5057 Eq.36/37; fixed resolved SFP; no runtime or variable-speed law implied.",
            Enumerable.Range(1,20).Select(i=>{var q=designFlow*i/20;return new Point(q,H5057EquationKernel.Eq36To37FanPowerKilowatts(q,sfp));}).ToArray());
    }
    public static Curve? StorageCurve(H5056HeatingDhwDefinition d)
    {
        if(!H5056ResolvedHeatingEquipment.TryStorage(d,out var row)||HeatingValue(d,"HeatingStorageVolume") is not double v||v<=0)return null;
        return new("Heating storage — standard test loss","Storage volume [l]","Test loss [kWh/d]","H5056 Tables 29–34; same catalog test-loss operator, fixed age class; not actual annual standby loss.",
            Enumerable.Range(1,20).Select(i=>{var l=v*i/10;return new Point(l,H5056HeatingStorageCatalog.DailyTestLossKilowattHoursPerDay(row.AgeClass,l));}).ToArray());
    }
    public static double? StaticDxEer(H5058CoolingDefinition d)
    {
        if(d.SystemKind!=H5058CoolingSystemKind.AirCooledRoomCompression||d.GeneratorMachines is {Count:>0}||d.CoolingTopology!=H5058CoolingTopology.StaticOrDecentralOnly)return null;
        return !d.UseNormativeGenerationDefaults?d.GenerationEnergyEfficiencyRatio:d.RoomUnitKind!=H5058RoomUnitKind.Unspecified?H5058NormativeDefaults.RoomUnitEer(d.RoomUnitKind):H5058NormativeDefaults.AirCooledEer(d.Refrigerant,d.CompressorKind,d.ChilledWaterTemperatures==H5058ChilledWaterTemperaturePair.C14_8);
    }
    public static Curve? CoolingCurve(H5058CoolingDefinition d)
    {
        // Use the current 2025 annual selector, not legacy ten-bin curves which are not executed.
        if(StaticDxEer(d) is not double eer||eer<=0)return null;
        var plv=d.UseNormativeGenerationDefaults?H5058GenerationCatalog.AirCooledPartLoad(d.PartLoadControlKind,false,false,d.BuildingUse).PartLoadFactor:d.PartLoadFactor;
        return new("Static DX — annual conversion sensitivity","Generator-useful cooling [kWh]","Generator electricity [kWh]","H5058 Eq.21; fixed EER and annual PLVav, not an instantaneous compressor map or auxiliary consumption.",
            Enumerable.Range(0,21).Select(i=>{var q=i*100d;return new Point(q,H5058EquationKernel.Eq21CompressionAnnualFinalEnergy(q,eer,plv));}).ToArray());
    }
    public static IReadOnlyList<PropertyValue> DeclaredFields(string text,string section)=>BuildingEquipmentAuthoring.Fields(text).Where(f=>f.Section==section).Select(f=>new PropertyValue(f.Name,f.Unit,"No independent reset authority",f.Editable?f.Value:"—",f.Value,f.Editable?"DECLARED":"READ ONLY",f.Path+"; "+f.Status)).ToArray();
}
