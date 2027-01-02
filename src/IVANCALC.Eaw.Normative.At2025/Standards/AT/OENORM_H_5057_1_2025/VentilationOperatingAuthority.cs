using IVANCALC.Eaw.Core.Model;

namespace IVANCALC.Eaw.Normative.At2025.H5057_1;

/// <summary>Typed ownership of the independent H 5057 operating schedules.</summary>
/// <remarks>DailyRltHoursOverride is retained as an explicit residential fan contract only;
/// it is not a hygienic, cooling, or night-ventilation schedule.</remarks>
public sealed record VentilationOperatingAuthority(
    double HygienicDailyHours,
    double ProcessDailyHours,
    double CoolingDailyHours,
    double NightDailyHours,
    double ResidentialHeatingFanDailyHours,
    string HygienicSource,
    string ProcessSource,
    string CoolingSource,
    string NightSource,
    string ResidentialFanSource)
{
    public static VentilationOperatingAuthority Resolve(H5057RltDefinition? definition, ResolvedUsageProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var hygienic = profile.DailyUsageHours;
        var process = definition?.DailyRltHoursOverride ?? profile.DailyRltHours ?? hygienic;
        var cooling = profile.DailyRltHours ?? profile.DailyCoolingHours ?? hygienic;
        var night = definition?.DailyNightVentilationHoursOverride ?? profile.DailyNightVentilationHours ?? 0.0;
        var residentialFan = definition?.SystemKind == H5057SystemKind.AirRenewal
            ? process
            : process;
        return new(
            hygienic, process, cooling, night, residentialFan,
            "B8110-5 daily usage hours",
            definition?.DailyRltHoursOverride is not null ? "explicit H5057 RLT runtime" : "B8110-5 RLT/profile runtime",
            profile.DailyRltHours is not null ? "B8110-5 RLT runtime" : profile.DailyCoolingHours is not null ? "B8110-5 cooling runtime" : "B8110-5 daily usage hours",
            definition?.DailyNightVentilationHoursOverride is not null ? "explicit H5057 night runtime" : profile.DailyNightVentilationHours is not null ? "B8110-5 night runtime" : "not declared",
            definition?.SystemKind == H5057SystemKind.AirRenewal && definition.DailyRltHoursOverride is not null ? "explicit residential heating-fan contract" : "profile runtime");
    }
}
