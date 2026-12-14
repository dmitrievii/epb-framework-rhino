using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using static IVANCALC.Eaw.Grasshopper.Runtime.EquipmentInputProjection;
namespace IVANCALC.Eaw.Grasshopper.Runtime;
public static class EquipmentResultProjection
{
    public static IReadOnlyList<PropertyValue> StorageDetails(H5056HeatingDhwDefinition d)
    {
        if(!H5056ResolvedHeatingEquipment.TryStorage(d,out var r))return Array.Empty<PropertyValue>();
        PropertyValue Read(string key,string unit,double? v)=>new(key,unit,"Not independently resolved","—",PropertyValue.Number(v,unit),"READ ONLY",r.Source+"; standard test conditions, not annual loss.");
        return new[]{Read("HeatingStorageConnectionLoss","W/K",H5056HeatingStorageCatalog.ConnectionLossWattsPerKelvin(r)),Read("HeatingStorageDailyTestLoss","kWh/d",r.ExplicitVolumeLitres is double v&&v>0?H5056HeatingStorageCatalog.DailyTestLossKilowattHoursPerDay(r.AgeClass,v):null)};
    }
    public static IReadOnlyList<PropertyValue> ReferenceRows(EawCalculationResultData? result)
    {
        var rows=new List<PropertyValue>();if(result?.NwgIndependentComparison is not {} r)return rows;
        void Add(string name,string unit,double? value,string source)=>rows.Add(new(name,unit,"Not editable","—",PropertyValue.Number(value,unit),value.HasValue?"READ ONLY":"UNRESOLVED",source));
        foreach(var st in r.States){var label=st.Scenario.ToString();var source=(st.PlantSource??"No independent equipment source")+"; "+string.Join("; ",st.Holds);
            rows.Add(new(label+" equipment authority","","—","—",st.PlantSource??"Unavailable",st.ComparativeEnergyCalculated?"COMPARATIVE":"HOLD",source));
            if(st.MechanicalReference is {} m){Add(label+" thermal reference ventilation volume","m³",m.ThermalReferenceVolumeM3,source);Add(label+" installed process volume","m³",m.InstalledProcessVolumeM3,source);}}
        void Design(string label,EawNwgIndependentAllowableDesign? d){if(d is null)return;Add(label+" heating rating","kW",d.HeatingPowerKw,"Independent result design receipt; not installed rating.");Add(label+" combined rating","kW",d.CombinedPowerKw,"Independent result design receipt; not installed rating.");}
        Design("Zul RK",r.ReferenceClimateDesign);Design("Zul SK",r.SiteClimateDesign);Design("Reference heating",r.ReferenceHeatingDesign);
        if(r.AnnualReferenceCoolingLimit is {} c)Add("Zul RK annual cooling requirement","kWh/(m²·a)",c.SpecificAnnualLimit,c.Source+"; annual requirement, NOT a machine rating.");
        rows.Add(new("Independent statutory cooling machine rating","kW","—","—","Unavailable","HOLD","No independent statutory machine sizing receipt in this result."));
        rows.Add(new("Statutory admission","","—","—",r.StatutoryAdmission?"Yes":"No",r.StatutoryAdmission?"READ ONLY":"HOLD",string.Join("; ",r.Holds)));
        return rows;
    }
    public static IReadOnlyList<Curve> HeatPumpCurves(H5056HeatingDhwDefinition d)
    {
        var cls=d.GeneratorClassification;if(cls?.HeatPumpSourceSinkFamily is not H5056HeatPumpSourceSinkFamily.OutdoorAirToWater||HeatingValue(d,"HeatingHeatPumpF0") is not double f||f<=0||f>1)return Array.Empty<Curve>();
        var result=new List<Curve>();
        foreach(double sink in new[]{35d,55d}){
            var temperatures=Enumerable.Range(-10,26).Select(x=>(double)x).ToArray();
            result.Add(new($"Heat pump full-load COP at {sink} °C sink","Outdoor source [°C]","Full-load COP","H5056 Eq.128; resolved f0; fixed illustrative sink; not seasonal COP or operating envelope.",temperatures.Select(t=>new EquipmentInputProjection.Point(t,H5056NormativeEquationKernel.HeatPumpCoefficientOfPerformance(f,sink,t))).ToArray()));
            if(cls.NominalPowerKilowatts is double p&&p>0&&!cls.AutomaticNominalPower)result.Add(new($"Heat pump Table 43 capacity at {sink} °C sink","Outdoor source [°C]","Thermal capacity [kW]","H5056 Table 43; declared nominal rating, fixed illustrative sink; no cutout or modulation implied.",temperatures.Select(t=>new EquipmentInputProjection.Point(t,H5056HeatPumpIntervalEquations.Table43CapacityKilowatts(cls.HeatPumpSourceSinkFamily.Value,p,sink,t))).ToArray()));
        }return result;
    }
    public static Curve? CompressionCurve(H5058CoolingDefinition d)
    {
        if(d.SystemKind==H5058CoolingSystemKind.AirCooledRoomCompression)return CoolingCurve(d);
        if(d.SystemKind is not (H5058CoolingSystemKind.WaterCooledCentralCompression or H5058CoolingSystemKind.RltPlusFanCoilCompression)||d.GeneratorMachines is {Count:>0}||d.CoolingTopology is not (H5058CoolingTopology.StaticOrDecentralOnly or H5058CoolingTopology.RltOnly))return null;
        var eer=d.UseNormativeGenerationDefaults?H5058NormativeDefaults.WaterCooledEer(d.Refrigerant,d.CompressorKind,d.CoolingWaterTemperatures,d.ChilledWaterTemperatures):d.GenerationEnergyEfficiencyRatio;
        if(eer<=0)return null;var rlt=d.CoolingTopology==H5058CoolingTopology.RltOnly;
        var plv=d.UseNormativeGenerationDefaults?H5058GenerationCatalog.WaterCooledPartLoad(d.PartLoadControlKind,rlt,rlt&&d.RltHeatRecoveryPresent,d.CoolingWaterOperation).PartLoadFactor:d.PartLoadFactor;
        return new("Water-cooled compression — annual conversion sensitivity","Generator-useful cooling [kWh]","Generator electricity [kWh]","H5058 Eq.21; fixed EER and annual PLVav; no mixed static/RLT weighting or auxiliary energy.",Enumerable.Range(0,21).Select(i=>new EquipmentInputProjection.Point(i*100d,H5058EquationKernel.Eq21CompressionAnnualFinalEnergy(i*100d,eer,plv))).ToArray());
    }
    public static IReadOnlyList<PropertyValue> Owners(EawBuildingSystems s,string section)
    {
        var rows=new List<PropertyValue>();
        void Add(string key,string unit,double? v,string source)=>rows.Add(new(key,unit,"Not independently resolved","—",PropertyValue.Number(v,unit),"READ ONLY",source));
        if(section=="Generation")foreach(var h in s.Heating.Select(x=>x.Data).OfType<EawHeatingSystemData>()){
            var id=string.Join(", ",h.ZoneIds.Select(z=>z.Value));var source="Frozen typed heating row; zones: "+id+"; "+h.SourceNote;
            Add("Heating rated power ["+id+"]","kW",h.Generator.RatedPowerKilowatts,source);Add("Heating maximum output ["+id+"]","kW",h.Generator.MaximumAvailableThermalPowerKilowatts,source);}
        if(section=="AHU")foreach(var a in s.Rlt.Select(x=>x.Data).OfType<EawRltSystemData>()){
            var id=string.Join(", ",a.ZoneIds.Select(z=>z.Value));var source="Frozen typed AHU row; zones: "+id+"; "+a.SourceNote;
            Add("AHU design flow ["+id+"]","m³/h",a.DesignAirFlowCubicMetresPerHour,source);Add("AHU heat recovery ["+id+"]","",a.HeatRecoveryFraction,source);}
        if(section=="Cooling")foreach(var c in s.Cooling.Select(x=>x.Data).OfType<EawCoolingSystemData>()){
            var id=string.Join(", ",c.ZoneIds.Select(z=>z.Value));var d=c.CoreDefinition;Add("Cooling capacity ["+id+"]","kW",d.CapacityResolutionMode!=H5058CoolingCapacityResolutionMode.AnnexAAuto&&d.NominalCoolingCapacityKilowatts>0?d.NominalCoolingCapacityKilowatts:null,"Frozen typed cooling row; "+c.SourceNote);}
        return rows;
    }
}
