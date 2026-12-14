using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Explicit heating-period LE fan declaration. Thermal night ventilation and heat recovery remain on the upstream ventilation definition.</summary>
public static class ResidentialFanBinding
{
    public const string Decentralized = "RESIDENTIAL_LE_EFH_DECENTRALIZED";
    public const string Central = "RESIDENTIAL_LE_CENTRAL_MFH";
    public static bool IsHeatingOnly(string mode)=>mode is Decentralized or Central;
    public static H5057SfpUsageClass UsageClass(string mode)=>mode switch {Central=>H5057SfpUsageClass.CentralMultiFamily,Decentralized=>H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily,_=>throw new ArgumentException("No explicit residential LE fan class.")};
    public static H5057RltDefinition Apply(EawRltSystemData data, VentilationDefinition ventilation, H5057RltDefinition definition)
    {
        if(data.CanonicalSharedProcessProjection)
        {
            if(data.SourceInputsClosed||data.DesignAirFlowCubicMetresPerHour is not double q||!double.IsFinite(q)||q<=0||data.ZoneIds.Count<2||data.ZoneIds.Distinct().Count()!=data.ZoneIds.Count||IsHeatingOnly(data.FanDefinitionMode))
                throw new InvalidOperationException("HF2A-HF1: invalid canonical shared fan source.");
            var ids=data.ZoneIds.Select(z=>z.Value).OrderBy(z=>z,StringComparer.Ordinal).ToArray();
            if(data.CommonCavCalendar is not null&&data.SystemKind!=H5057SystemKind.ConstantVolumeProcess)
                throw new InvalidOperationException("HF2A-HF3: synchronized CAV calendar cannot be used by a VAV owner.");
            var grouped=data.PhysicalAhuOwnerId is not null||data.PresetId=="OWNER_KEYED_HOURLY_PROCESS";
            if(grouped&&string.IsNullOrWhiteSpace(data.PhysicalAhuOwnerId))
                throw new InvalidOperationException("RC2HF3: missing physical AHU owner in grouped normative projection.");
            if(data.NormativeCavCalendar is not null&&(!grouped||data.SystemKind!=H5057SystemKind.ConstantVolumeProcess||
                data.CommonCavCalendar is null||data.NormativeCavCalendar.SourceId==data.CommonCavCalendar.SourceId))
                throw new InvalidOperationException("RC2HF3: independently declared normative CAV source required.");
            data.NormativeCavCalendar?.ValidateStructure(ids);
            // Grouped physical calendars are not normative durations. Missing declarations stay missing.
            // Existing non-grouped CAV definitions retain their previously qualified authority.
            var calendar=grouped?data.NormativeCavCalendar:data.CommonCavCalendar;
            var key=grouped?"RLT:AHU:"+Uri.EscapeDataString(data.PhysicalAhuOwnerId!):"RLT:"+EawFingerprint.Of(ids);
            // Exact installed owner-keyed steam + indirect water heater and independent
            // CAV calendar select the existing V treatment inputs. This is not a
            // source-closed common receipt; calculated period and climate still required.
            var installedSteam=grouped&&data.SystemKind==H5057SystemKind.ConstantVolumeProcess&&calendar is not null&&
                data.Conditioning==H5057ConditioningKind.HeatingHumidificationCooling&&
                data.Humidifier is {Kind:H5057HumidifierKind.Steam,Requirement:H5057HumidityRequirement.WithTolerance,
                    SteamTechnology:H5057SteamHumidifierTechnology.ElectricElectrodeOrResistance,SourceInputsClosed:true} steam&&
                steam.SourceNote=="ZONE_MANAGER:AHU:CANONICAL_H5057_PROJECTION:"+data.PhysicalAhuOwnerId+": installed physical electric steam"&&
                data.AirHeating is {Topology:H5057AirHeatingTopology.CentralOutdoorAirIndirect,DistributionLossKind:H5057AirDistributionLossKind.InsideConditionedZone,SourceInputsClosed:true};
            return definition with {SharedFanOwner=new H5057SharedFanOwner(key,q,ids){CommonCavCalendar=calendar},
                UseCatalogSiteClimateConversion=definition.UseCatalogSiteClimateConversion||installedSteam,
                UseLoadResolvedKvsCharacteristics=definition.UseLoadResolvedKvsCharacteristics||installedSteam,SourceInputsClosed=false};
        }
        if(!IsHeatingOnly(data.FanDefinitionMode))return definition;
        if(ventilation.Mode!=VentilationMode.Mechanical || ventilation.MechanicalVentilatedVolumeFraction!=1 ||
            data.SystemKind!=H5057SystemKind.AirRenewal || data.Conditioning!=H5057ConditioningKind.None ||
            data.AirHeating is not null || data.FrostProtection is not null || data.Humidifier is {Kind:not H5057HumidifierKind.None} ||
            !data.SourceInputsClosed || !data.UseNormativeDefaultSfp ||
            new[]{data.SupplySpecificFanPower,data.ExtractSpecificFanPower,data.SupplyPressureRisePascal,data.ExtractPressureRisePascal,data.SupplyFanEfficiency,data.ExtractFanEfficiency}.Any(v=>v.HasValue))
            throw new InvalidOperationException("REF14F7: heating-only residential LE requires fully mechanical, source-closed air renewal with normative fans and no competing process equipment.");
        return definition with {SfpUsageClass=UsageClass(data.FanDefinitionMode),
            ResidentialMechanicalNightVentilation=false,ResidentialAnnualFanBoundaryConfirmed=false,DailyRltHoursOverride=24,
            SourceNote=definition.SourceNote+"; explicitly declared residential heating-period LE, no mechanical night operation."};
    }
    public static void ValidateUsage(EawRltSystemData data,IReadOnlyList<EawUseZone> zones)
    {
        if(!IsHeatingOnly(data.FanDefinitionMode))return;
        var profiles=zones.Where(z=>data.ZoneIds.Contains(z.Id)).Select(z=>z.UsageProfileId.Value).ToArray();
        if(profiles.Length!=data.ZoneIds.Count || profiles.Any(x=>x is not ("WG_1_2" or "WG_3_9" or "WG_10_PLUS")) || data.FanDefinitionMode==Central&&profiles.Any(x=>x=="WG_1_2"))
            throw new InvalidOperationException("REF14F7: residential LE fan class is incompatible with the resolved usage profile.");
    }
}
