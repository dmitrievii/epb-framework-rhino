using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Epb.Core.Building;
using IVANCALC.Epb.Core.TechnicalSystems;

namespace IVANCALC.Eaw.Grasshopper.Runtime.Coupling;

using IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Actual Stage-C ISO52016 hourly execution adapter. Never runs a second
/// thermal model; all frozen heater contracts originate in Zone Manager.</summary>
public static class En15316Part48HourlyGenerationAdapter
{
    public static IReadOnlyList<En48NativeHourlyGenerationLedger> FromCalculate(
        EawModel model,EpbThermalBalanceResult thermal)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(thermal);
        var schedules=model.HourlyOperatingSchedules;
        if(schedules.Count==0)return Array.Empty<En48NativeHourlyGenerationLedger>();
        var frozen=model.Systems?.FrozenEn48Heaters ??
            Array.Empty<En15316Part48FrozenHeaterContract>();
        if(frozen.Count==0)
            throw new InvalidOperationException("EN48-6F3-ZONE_MANAGER: missing frozen heater authoring");
        var actual=schedules.Select(x=>x.Frozen).ToArray();
        if(actual.Select(x=>x.Authoring.HeaterId).Distinct(StringComparer.Ordinal).Count()!=actual.Length ||
            schedules.Any(s=>frozen.Count(f=>ReferenceEquals(f,s.Frozen))!=1) ||
            frozen.Count!=actual.Length)
            throw new InvalidOperationException("EN48-6F3-FROZEN_SNAPSHOT: dynamic schedules must match each immutable Zone Manager device by reference");
        var scenario=model.ClimateBasis==IVANCALC.Eaw.Core.Model.ClimateBasis.Site?"SITE":"REFERENCE";
        if(schedules.Any(s=>s.ClimateScenarioId!=scenario))
            throw new InvalidOperationException("EN48-6F3-CLIMATE: reference/site hourly devices must not inherit another climate's receipts");
        var result=new List<En48NativeHourlyGenerationLedger>();
        foreach(var group in schedules.GroupBy(s=>(s.Frozen.Authoring.SystemSetId,s.Frozen.Authoring.InstallationRoomId)))
        {
            var year=group.First().CalendarYear;
            result.Add(En15316Part48NativeHourlyCoupling.Calculate(thermal,group.Key.InstallationRoomId,
                group.Key.SystemSetId,scenario,year,group.ToArray()));
        }
        return result.AsReadOnly();
    }
}
