using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Grasshopper.Runtime.Generation;
using IVANCALC.Epb.Core.Climate;
using J2=IVANCALC.Eaw.BuildingIntegration.En16798Part51ClosedLoop;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Ordinary HF2 hourly source adaptation; no new plant or moisture solver.</summary>
public static class AhuProfileSources
{
    // Fan/terminal root must support the existing 1e-8 K and moist-air balance guards.
    public const double MoistAirContinuityM3H=1e-8;
    public static bool IsAirOnly(EawBuildingSystems? s)=>s is {PassiveAhuCoupling:true,PhysicalProfileSources:{Air:{Count:>0},Lighting:null,ComfortZones:null,DomesticHotWater:null,Advanced:null},StaticEnvironmentalEquipment:null,StaticHydronicEquipment:null};
    public static bool IsGroupAirOnly(EawBuildingSystems? s)=>s is {PassiveAhuCoupling:false,HeatingCoil:null,CoolingCoil:null,PhysicalProfileSources:{Air:{Count:>1},Lighting:null,ComfortZones:null,DomesticHotWater:null,Advanced:null},StaticEnvironmentalEquipment:null,StaticHydronicEquipment:null}&&AhuSourceRegistry.Present(s.PhysicalProfileSources);
    public static bool IsOrdinaryAirOnly(EawBuildingSystems? s)=>IsAirOnly(s)||IsGroupAirOnly(s);
    private static InvalidOperationException Hold(string why)=>new("HF2D-B-HOLD: "+why);
    public static double Pressure(EpbWeatherSample w,double declared,bool epw)
    {
        var p=w.AtmosphericPressurePa??(epw?throw Hold("missing EPW station pressure at "+w.Timestamp):declared);
        if(!double.IsFinite(p)||p<30000||p>115000)throw Hold("invalid atmospheric pressure at "+w.Timestamp);
        return p;
    }
    public static double Humidity(EpbWeatherSample w,double p)
    {
        var sat=J2.SaturationHumidityRatio(w.DryBulbTemperatureC,p);
        if(w.MoistureMixingRatioKgKg is double x)
        {
            if(!double.IsFinite(x)||x<0||x>sat+1e-8)throw Hold("invalid humidity ratio at "+w.Timestamp);
            return x;
        }
        if(w.RelativeHumidityFraction is not double rh||!double.IsFinite(rh)||rh<0||rh>1)throw Hold("missing or invalid relative humidity at "+w.Timestamp);
        var pv=rh*p*sat/(.62198+sat);
        return .62198*pv/(p-pv);
    }
    public static EawModel Bind(EawModel model,EawIso52016HourlyMaterialization mat)
    {
        if(model.Systems?.PhysicalProfileSources is null)return model;
        if(!(IsAirOnly(model.Systems)||IsGroupAirOnly(model.Systems))||model.PhysicalResearchOnly||model.PhysicalEquipmentSnapshot is not null)throw Hold("ordinary route requires an exclusive AHU air passport");
        var p=model.Systems.PhysicalProfileSources;
        ProfileBoundaries.ValidateAuthoring(p,mat.InputsByZoneId.Keys,model.Systems.NativeAhus,[]);
        var src=ProfileBoundaries.MaterializeOrdinaryAir(model,mat,p).Supplemental??throw Hold("missing generated sources");
        var first=mat.InputsByZoneId.Values.First();
        var exterior=src.ExteriorAirflow!.ToDictionary(k=>k.Key,k=>(IReadOnlyList<En16798Part7Method1Expanded.Input>)HourlyBoundaryResolution.Replay(k.Value,first.InitializationHours,first.AnnualHours).Select((v,h)=>v with{Hour=h}).ToArray(),StringComparer.Ordinal);
        return model with{NativeEn16798Part51AirNetworkDemandsByAhuId=src.AhuDemands!,NativeEn16798Part51AirNetworkHourSourcesByAhuId=src.AhuHours!,NativeEn16798Part51InitialHumidityKgKgByZoneId=src.InitialHumidity!,NativeEn16798Part7PhysicalAirflowByZoneId=exterior};
    }
}
