using System;
using System.Collections.Generic;
using System.Linq;
namespace IVANCALC.Epb.Core.TechnicalSystems;

/// <summary>EN 15316-4-3:2017 source-selection contract. Stage 6C.1 does not execute equations or post energy.</summary>
public enum En15316Part43Method
{
    SolarThermalSystemTest=1,SolarThermalMonthly=2,SolarThermalHourlyCollectorStorage=3,
    PvAnnual=4,PvMonthly=5,PvHourly=6
}
public enum En15316Part43SourceKind { SolarThermal,Photovoltaic }
public sealed record En15316Part43AuthoringSelection(
    string DeviceId,En15316Part43SourceKind SourceKind,En15316Part43Method Method,
    string GeometrySourceId,double CollectorOrModuleAreaM2,string EvidenceReference,
    string ClimateDataReference,string ServiceOwnerId,string Service,
    string? StorageContractId,IReadOnlyList<string> GeneratorAuxiliaryDeviceIds,
    IReadOnlyList<string> DistributionAuxiliaryDeviceIds,
    string AuthoringSource,bool UseInformativeDefaults=false);
public sealed record En15316Part43FrozenContract(
    En15316Part43AuthoringSelection Selection,string CalculationBoundary = "EN15316-4-3:2017/STAGE6C1/FROZEN_INPUT_ONLY_NO_H5056_POSTING");

public static class En15316Part43FrozenContractValidator
{
    private static void Require(bool valid,string code,string message)
    {if(!valid)throw new InvalidOperationException("EN43-6C1-"+code+": "+message);}
    public static En15316Part43FrozenContract Freeze(En15316Part43AuthoringSelection s)
    {
        ArgumentNullException.ThrowIfNull(s);
        Require(!string.IsNullOrWhiteSpace(s.DeviceId)&&!string.IsNullOrWhiteSpace(s.GeometrySourceId),"001","device and physical geometry identity required");
        Require(Enum.IsDefined(s.SourceKind)&&Enum.IsDefined(s.Method),"002","known technology and EN 15316-4-3 method required");
        Require((s.SourceKind==En15316Part43SourceKind.SolarThermal)==((int)s.Method<=3),"003","solar thermal Methods 1-3, PV Methods 4-6");
        Require(double.IsFinite(s.CollectorOrModuleAreaM2)&&s.CollectorOrModuleAreaM2>0,"004","finite positive active area required");
        Require(!string.IsNullOrWhiteSpace(s.ServiceOwnerId)&&!string.IsNullOrWhiteSpace(s.Service),"005","explicit service owner required");
        Require(!string.IsNullOrWhiteSpace(s.EvidenceReference)&&
            (s.EvidenceReference.StartsWith("PRODUCT:",StringComparison.Ordinal)||
             s.EvidenceReference.StartsWith("MEASUREMENT:",StringComparison.Ordinal)||
             s.EvidenceReference.StartsWith("STANDARD:",StringComparison.Ordinal)),"006","explicit evidence reference, not an H5056 default");
        Require(!string.IsNullOrWhiteSpace(s.ClimateDataReference),"007","source-owned irradiation series required");
        Require(s.AuthoringSource?.StartsWith("ZONE_MANAGER:",StringComparison.Ordinal)==true,"008","frozen authoring only from Zone Manager");
        Require(s.GeneratorAuxiliaryDeviceIds is not null&&s.DistributionAuxiliaryDeviceIds is not null,"009","explicit auxiliary ownership arrays required");
        var aux=s.GeneratorAuxiliaryDeviceIds!;var dist=s.DistributionAuxiliaryDeviceIds!;
        Require(aux.Concat(dist).All(x=>!string.IsNullOrWhiteSpace(x))&&aux.Concat(dist).Distinct(StringComparer.Ordinal).Count()==aux.Count+dist.Count,
            "010","generator and distribution auxiliaries must not overlap");
        if(s.SourceKind==En15316Part43SourceKind.SolarThermal)
        {
            Require(s.Service is "HEATING" or "DHW" or "HEATING_AND_DHW","011","explicit solar heat service required");
            Require(!string.IsNullOrWhiteSpace(s.StorageContractId),"012","explicit EN 15316-5 storage source required");
            if(s.Method==En15316Part43Method.SolarThermalHourlyCollectorStorage)
                Require(s.ClimateDataReference.StartsWith("HOURLY:",StringComparison.Ordinal),"013","Method 3 requires 1-hour climate/storage coupling");
        }
        else
        {
            Require(s.Service=="BUILDING_ELECTRICITY","014","PV output belongs to building electric bus");
            Require(s.StorageContractId is null,"015","electrical storage is not EN 15316-5 thermal storage");
            if(s.Method==En15316Part43Method.PvHourly)
                Require(s.ClimateDataReference.StartsWith("HOURLY:",StringComparison.Ordinal),"016","Method 6 requires hourly irradiation");
        }
        if(s.UseInformativeDefaults)
            Require(s.EvidenceReference.StartsWith("STANDARD:EN15316-4-3:2017/ANNEX_B/",StringComparison.Ordinal),"017","informative Annex B requires explicit selection and provenance");
        return new En15316Part43FrozenContract(s with
        {
            GeneratorAuxiliaryDeviceIds=Array.AsReadOnly(aux.ToArray()),
            DistributionAuxiliaryDeviceIds=Array.AsReadOnly(dist.ToArray())
        });
    }
    public static void Validate(En15316Part43FrozenContract f)
    {
        ArgumentNullException.ThrowIfNull(f);
        var expected=Freeze(f.Selection);
        Require(f.CalculationBoundary==expected.CalculationBoundary,"018","contract must not claim numerical H5056 posting");
    }
}
