using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Epb.Core.Occupancy;
using IVANCALC.Epb.Core.Provenance;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Provider-neutral Stage-G profile resolver. AT2025 and SIA2024 are the first implementations.
/// New providers must resolve to the same canonical EawUseContextDefinition; no hidden crosswalk is permitted.
/// </summary>
public static class IndoorConditionsProviders
{
    private static readonly At2025UsageProfileService AtProfiles=new(new At2025ClimateDataRepository());
    public static IReadOnlyList<string> ProviderIds { get; } = new[]{"AT2025","SIA2024"};

    public sealed record ProfileOption(string Id,string DisplayName);


    public static string NormalizeProvider(string? provider)
    {
        var p=(provider??"AT2025").Trim().ToUpperInvariant();
        if(p=="SIA")p="SIA2024";
        return p is "AT2025" or "SIA2024" ? p : throw new ArgumentException($"Unsupported Indoor Conditions provider '{provider}'. Available: AT2025, SIA2024.");
    }

    public static IReadOnlyList<ProfileOption> Profiles(string provider)
    {
        provider=NormalizeProvider(provider);
        return provider=="AT2025"
            ? AtProfiles.List().Select(x=>new ProfileOption(x.Id.Value,x.Name)).ToArray()
            : Sia2024UserCodeProfileLibrary.Profiles.Select(x=>new ProfileOption(x.Id,x.DisplayName)).ToArray();
    }

    public static string DefaultProfile(string provider)
    {
        provider=NormalizeProvider(provider);
        return provider=="AT2025" ? "HOTEL" : Sia2024UserCodeProfileLibrary.Profiles.First().Id;
    }

    public static IReadOnlyList<string> Scenarios(string provider)
        => NormalizeProvider(provider)=="SIA2024" ? new[]{"Standard","Target","Existing"} : Array.Empty<string>();

    public static EawUseContextDefinition Resolve(string provider,string profileId,string? scenarioId,out string provenance,out IReadOnlyList<string> capabilities)
        => Resolve(provider,profileId,scenarioId,null,out provenance,out capabilities);

    public static EawUseContextDefinition Resolve(string provider,string profileId,string? scenarioId,Sia2024CanonicalOverrides? providerOverrides,out string provenance,out IReadOnlyList<string> capabilities)
    {
        provider=NormalizeProvider(provider);
        if(provider=="AT2025")
        {
            var id=(profileId??string.Empty).Trim().ToUpperInvariant();
            if(string.IsNullOrWhiteSpace(id))id=DefaultProfile(provider);
            var profile=AtProfiles.Resolve(new UsageProfileId(id));
            var diagnostics=new List<string>{"Resolved by Stage-G provider interface: AT2025 / ÖNORM B 8110-5 usage profile.","No SIA/EN crosswalk or inherited values are applied."};
            IVANCALC.Epb.Core.Occupancy.EpbOccupancyOperatingProfile? op=null;string opSource;
            if(EawHourlyOperatingProfileResolver.TryResolveDefault(profile.Id.Value,out var auto,out opSource)){op=auto;diagnostics.Add("Hourly operating profile resolved by existing EAW source-backed bridge.");}
            else{opSource="AT_MONTHLY_PROFILE_NO_24H_SCHEDULE";diagnostics.Add($"Hourly operating profile is not defined by AT2025 profile {profile.Id.Value}. HOURLY_EPW remains valid for the MONTHLY bridge; ISO52016/ISO13790 require an explicit 24 h operating profile. No clock-positioned schedule is invented from B 8110 duration-only values.");}
            provenance=$"AT2025_B8110_5_USAGE_PROFILE:{profile.Id.Value}";
            capabilities=new[]{"THERMAL_SETPOINTS","AT2025_USAGE_PROFILE","OCCUPANCY_REFERENCE","INTERNAL_GAINS_REFERENCE","VENTILATION_REQUIREMENT_REFERENCE"};
            return new EawUseContextDefinition(profile.Id.Value,profile.HeatingSetpointCelsius,profile.CoolingSetpointCelsius,"AT2025_B8110_5_USAGE_PROFILE",diagnostics,op,opSource)
            {
                Profile=profile,ThermalMode="MECHANICAL",VentilationMethod="METHOD1",PollutionClass="LPB2",IndoorEnvironmentCategory="II"
            };
        }

        var room=Sia2024UserCodeProfileLibrary.Resolve(string.IsNullOrWhiteSpace(profileId)?DefaultProfile(provider):profileId.Trim());
        if(!Enum.TryParse<Sia2024Scenario>(string.IsNullOrWhiteSpace(scenarioId)?"Standard":scenarioId,true,out var scenario))
            throw new ArgumentException("SIA2024 Scenario must be Existing, Standard or Target.");
        var data=room.Resolve(scenario);
        var canonical=providerOverrides is { HasAny:true }?Sia2024CanonicalProfileRuntime.Resolve(room.Id,scenario,providerOverrides):null;
        double? CanonicalValue(string path)=>canonical?.Fields.FirstOrDefault(x=>string.Equals(x.Path,path,StringComparison.Ordinal))?.Value;
        var heating=CanonicalValue("climate.design_temperature.heating_case")??data.HeatingSetpointC;
        var cooling=CanonicalValue("climate.design_temperature.cooling_case")??data.CoolingSetpointC;
        var occupancyArea=CanonicalValue("people.area_per_person")??data.OccupancyAreaM2PerPerson;
        var op2=providerOverrides is { HasAny:true }
            ? Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(room,scenario,providerOverrides)
            : Sia2024UserCodeProfileLibrary.MaterializeOperatingProfile(room,scenario);
        var diagnostics2=new List<string>{
            $"Resolved by Stage-G provider interface: SIA2024 user-code profile {room.Id}; scenario={scenario}.",
            "SIA profile source is ExternalDependency; no SIA→AT2025 certification equivalence is invented.",
            "Existing/Standard/Target envelope and system reference fields do not overwrite Construction/System ownership."
        };
        provenance=$"{Sia2024UserCodeProfileLibrary.DatasetId}:{room.Id}:{scenario}";
        capabilities=new[]{"THERMAL_SETPOINTS","OCCUPANCY_REFERENCE","OPERATING_PROFILE","INTERNAL_GAINS_REFERENCE","VENTILATION_REQUIREMENT_REFERENCE","SCENARIO_EXISTING_STANDARD_TARGET"};
        return new EawUseContextDefinition(room.Id,heating,cooling,"SIA2024_USER_CODE_PROFILE_LIBRARY",diagnostics2,op2,provenance)
        {
            Profile=null,
            OccupancyAreaSquareMetresPerPerson=occupancyArea,
            ThermalMode="MECHANICAL",VentilationMethod="METHOD1",PollutionClass="LPB2",IndoorEnvironmentCategory="II"
        };
    }

    /// <summary>
    /// Applies explicit project overrides without mutating the source profile. The returned use context
    /// keeps the source ResolvedUsageProfile plus a separate UsageProfileOverrides payload. Calculation
    /// modules materialize a transient resolved profile only at the canonical resolution seam. Thermal
    /// criterion overrides are also marked explicitly for the hourly path.
    /// </summary>
    public static EawUseContextDefinition ApplyOverrides(EawUseContextDefinition source, UsageProfileOverrides? overrides)
    {
        ArgumentNullException.ThrowIfNull(source);
        if(overrides is null || !overrides.HasAny) return source;

        var heating=overrides.HeatingSetpointCelsius ?? source.HeatingSetpointCelsius;
        var cooling=overrides.CoolingSetpointCelsius ?? source.CoolingSetpointCelsius;

        // Validate AT2025-native profile values through the single Core resolver. The source profile remains immutable.
        if(source.Profile is { } p)
        {
            var resolved=UsageProfileOverrideResolution.Apply(p,overrides);
            heating=resolved.HeatingSetpointCelsius;
            cooling=resolved.CoolingSetpointCelsius;
        }
        else
        {
            if(!double.IsFinite(heating) || (cooling.HasValue && !double.IsFinite(cooling.Value)))
                throw new ArgumentOutOfRangeException(nameof(overrides), "Thermal setpoint override must be finite.");
            if(cooling.HasValue && cooling.Value <= heating)
                throw new ArgumentException($"Cooling setpoint {cooling.Value:0.###} °C must be above heating setpoint {heating:0.###} °C.");
        }

        var operating=ApplyOperatingProfileOverrides(source.OperatingProfile,overrides,heating,cooling);
        var diagnostics=(source.Diagnostics??Array.Empty<string>()).ToList();
        diagnostics.Add($"ZONE_MANAGER_PROJECT_PROFILE_OVERRIDE:{overrides.Signature}");
        return source with
        {
            HeatingSetpointCelsius=heating,
            CoolingSetpointCelsius=cooling,
            HeatingSetpointIsOverride=source.HeatingSetpointIsOverride || overrides.HeatingSetpointCelsius.HasValue,
            CoolingSetpointIsOverride=source.CoolingSetpointIsOverride || overrides.CoolingSetpointCelsius.HasValue,
            OccupancyAreaSquareMetresPerPerson=overrides.OccupancyAreaSquareMetresPerPerson??source.OccupancyAreaSquareMetresPerPerson,
            OperatingProfile=operating,
            Diagnostics=diagnostics,
            Profile=source.Profile,
            ProfileOverrides=overrides
        };
    }

    internal static EawUseContextDefinition ApplyZoneOverrides(EawUseContextDefinition inherited,UsageProfileOverrides zone)
    {
        if(inherited.Profile is null)
            throw new InvalidOperationException("Independent zone overrides require an Austrian source usage profile.");
        var set=inherited.ProfileOverrides??new UsageProfileOverrides();
        var combined=set with
        {
            HeatingSetpointCelsius=zone.HeatingSetpointCelsius??set.HeatingSetpointCelsius,
            CoolingSetpointCelsius=zone.CoolingSetpointCelsius??set.CoolingSetpointCelsius,
            HygienicAirChangePerHour=zone.HygienicAirChangePerHour??set.HygienicAirChangePerHour,
            RltAirChangePerHour=zone.RltAirChangePerHour??set.RltAirChangePerHour,
            NightAirChangePerHour=zone.NightAirChangePerHour??set.NightAirChangePerHour,
            InternalGainsHeatingWattsPerSquareMetre=zone.InternalGainsHeatingWattsPerSquareMetre??set.InternalGainsHeatingWattsPerSquareMetre,
            InternalGainsCoolingWattsPerSquareMetre=zone.InternalGainsCoolingWattsPerSquareMetre??set.InternalGainsCoolingWattsPerSquareMetre,
            DailyDhwHeatDemandWhPerSquareMetre=zone.DailyDhwHeatDemandWhPerSquareMetre??set.DailyDhwHeatDemandWhPerSquareMetre,
            DailyUsageHours=zone.DailyUsageHours??set.DailyUsageHours,
            DailyRltHours=zone.DailyRltHours??set.DailyRltHours,
            AnnualLightingHoursDay=zone.AnnualLightingHoursDay??set.AnnualLightingHoursDay,
            AnnualLightingHoursNight=zone.AnnualLightingHoursNight??set.AnnualLightingHoursNight,
            AnnualRltDays=zone.AnnualRltDays??set.AnnualRltDays,
            DailyHeatingHours=zone.DailyHeatingHours??set.DailyHeatingHours,
            AnnualHeatingDays=zone.AnnualHeatingDays??set.AnnualHeatingDays,
            DailyCoolingHours=zone.DailyCoolingHours??set.DailyCoolingHours,
            DailyNightVentilationHours=zone.DailyNightVentilationHours??set.DailyNightVentilationHours,
            AnnualCoolingDays=zone.AnnualCoolingDays??set.AnnualCoolingDays,
            MaintainedIlluminanceLux=zone.MaintainedIlluminanceLux??set.MaintainedIlluminanceLux,
            PersonGainFraction=zone.PersonGainFraction??set.PersonGainFraction,
            EquipmentGainFraction=zone.EquipmentGainFraction??set.EquipmentGainFraction,
            OccupancyAreaSquareMetresPerPerson=zone.OccupancyAreaSquareMetresPerPerson??set.OccupancyAreaSquareMetresPerPerson,
            EquipmentPowerWattsPerSquareMetre=zone.EquipmentPowerWattsPerSquareMetre??set.EquipmentPowerWattsPerSquareMetre,
            ProcessPowerWattsPerSquareMetre=zone.ProcessPowerWattsPerSquareMetre??set.ProcessPowerWattsPerSquareMetre,
            LightingReferencePowerWattsPerSquareMetre=zone.LightingReferencePowerWattsPerSquareMetre??set.LightingReferencePowerWattsPerSquareMetre,
            LightingTargetLux=zone.LightingTargetLux??set.LightingTargetLux,
            MonthlyUsageDays=zone.MonthlyUsageDays??set.MonthlyUsageDays,
            Occupancy24=zone.Occupancy24??set.Occupancy24,
            Equipment24=zone.Equipment24??set.Equipment24,
            Lighting24=zone.Lighting24??set.Lighting24,
            Ventilation24=zone.Ventilation24??set.Ventilation24,
            MonthlyScheduleModifiers=zone.MonthlyScheduleModifiers??set.MonthlyScheduleModifiers,
        };
        var resolved=ApplyOverrides(inherited,combined);
        return resolved with
        {
            Diagnostics=(resolved.Diagnostics??Array.Empty<string>())
                .Append($"ZONE_MANAGER_INDIVIDUAL_ZONE_OVERRIDE:{zone.Signature}").ToArray()
        };
    }

    private static EpbOccupancyOperatingProfile? ApplyOperatingProfileOverrides(EpbOccupancyOperatingProfile? source,UsageProfileOverrides o,double heating,double? cooling)
    {
        if(source is null)return null;
        static IReadOnlyList<double> V(IReadOnlyList<double>? candidate,IReadOnlyList<double> fallback,int count,string name)
        {
            if(candidate is null)return fallback;
            if(candidate.Count!=count||candidate.Any(x=>!double.IsFinite(x)||x<0d||x>1d))throw new ArgumentException($"{name} must contain {count} finite values in 0..1.");
            return candidate.ToArray();
        }
        var weekday=new EpbHourlyDiversityProfile(
            V(o.Occupancy24,source.Weekday.Occupants,24,nameof(o.Occupancy24)),
            V(o.Equipment24,source.Weekday.Appliances,24,nameof(o.Equipment24)),
            V(o.Lighting24,source.Weekday.Lighting,24,nameof(o.Lighting24)));
        var monthly=o.MonthlyScheduleModifiers is null?source.MonthlyScheduleModifiers:V(o.MonthlyScheduleModifiers,source.MonthlyScheduleModifiers??Enumerable.Repeat(1d,12).ToArray(),12,nameof(o.MonthlyScheduleModifiers));
        var vent=source.VentilationRuntimeProfile;
        if(o.Ventilation24 is not null)
        {
            var w=V(o.Ventilation24,vent?.Weekday24??Enumerable.Repeat(1d,24).ToArray(),24,nameof(o.Ventilation24));
            var e=vent?.Weekend24??Enumerable.Repeat(w.Min(),24).ToArray();
            vent=new EpbVentilationRuntimeProfile(EpbVentilationRuntimeProfileKind.SourceSchedule,w,e,"PROJECT_PROFILE_OVERRIDE",source.Provenance)
            {Holiday24=vent?.Holiday24,SpecialDay24=vent?.SpecialDay24};
            vent.Validate();
        }
        EpbProcessLoadReference? process=source.ProcessLoadReference;
        if(o.ProcessPowerWattsPerSquareMetre.HasValue)
        {
            var existing=source.ProcessLoadReference;
            process=new EpbProcessLoadReference(o.ProcessPowerWattsPerSquareMetre.Value,existing?.ScheduleKind??EpbProcessLoadScheduleKind.ApplianceSchedule,existing?.ZoneSensibleHeatGainFraction,existing?.Basis??"PROJECT_PROFILE_OVERRIDE",existing?.Provenance??source.Provenance);
            process.Validate();
        }
        var lightControl=source.LightingRuntimeControl;
        if(o.LightingTargetLux.HasValue)
        {
            lightControl=lightControl is null
                ?new EpbLightingRuntimeControl(EpbLightingRuntimeControlKind.ProfileSchedule,o.LightingTargetLux.Value,0d,"PROJECT_PROFILE_OVERRIDE",source.Provenance)
                :lightControl with {TargetIlluminanceLux=o.LightingTargetLux.Value,Basis="PROJECT_PROFILE_OVERRIDE"};
            lightControl.Validate();
        }
        // Do not synthesize/reshape an hourly schedule from AT2025 scalar daily-use hours.
        // Native hourly providers are edited through explicit 24 h schedule vectors instead.
        return source with
        {
            OccupancyAreaM2PerPerson=o.OccupancyAreaSquareMetresPerPerson??source.OccupancyAreaM2PerPerson,
            AppliancesGainWm2=o.EquipmentPowerWattsPerSquareMetre??source.AppliancesGainWm2,
            LightingGainWm2=o.LightingReferencePowerWattsPerSquareMetre??source.LightingGainWm2,
            LightingIlluminanceLux=o.LightingTargetLux??o.MaintainedIlluminanceLux??source.LightingIlluminanceLux,
            MinOperativeTemperatureOccupiedC=heating,
            MaxOperativeTemperatureOccupiedC=cooling??source.MaxOperativeTemperatureOccupiedC,
            Weekday=weekday,
            MonthlyScheduleModifiers=monthly,
            VentilationRuntimeProfile=vent,
            ProcessLoadReference=process,
            LightingRuntimeControl=lightControl
        };
    }
}
