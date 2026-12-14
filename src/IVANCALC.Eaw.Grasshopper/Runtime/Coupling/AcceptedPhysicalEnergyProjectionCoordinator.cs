using IVANCALC.Eaw.BuildingIntegration;
using IVANCALC.Eaw.Grasshopper.Goo;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>
/// Read-only reconciliation of the already accepted ISO/EN device-hour source
/// to physical calendar months. A different Austrian assessment basis never
/// vetoes physical conservation; this component dispatches no equipment.
/// </summary>
internal static class AcceptedPhysicalEnergyProjectionCoordinator
{
    internal static PhysicalDeviceEnergyMonthlyProjector.Proof? Project(
        EawBuildingSystems? systems,
        EawIso52016HourlyMaterialization materialization,
        FixedSpeedSingleBranchHydronicHourSource? hydronic,
        HydronicAcceptedHourAudit.Proof? hydronicAudit,
        PhysicalNationalCandidates.LightingPreparation? lighting,
        En16798Part51ClosedLoop? closedLoop)
    {
        if(hydronicAudit is null)return null;
        if(systems is null||hydronic is null)
            throw new InvalidOperationException("WP23-R3-HOLD: accepted hydronic identity is missing");
        IReadOnlyDictionary<string,MonthlyValues<EnergyKWh>>? fanMonths=null;
        if(closedLoop is not null)
        {
            var actualFanIds=closedLoop.AnnualFanByPhysicalDeviceKwh().Keys.ToHashSet(StringComparer.Ordinal);
            var roster=systems.PhysicalDeviceNodes.Where(x=>x.Owner=="VENTILATION").ToArray();
            if(roster.Length==actualFanIds.Count &&
               roster.Select(x=>x.EquipmentNodeId).ToHashSet(StringComparer.Ordinal).SetEquals(actualFanIds) &&
               roster.Select(x=>x.DeviceId).Distinct(StringComparer.Ordinal).Count()==roster.Length)
            {
                foreach(var fan in roster)fan.Validate();
                fanMonths=closedLoop.FanMonthsByCanonicalDevice(
                    roster.ToDictionary(x=>x.EquipmentNodeId,x=>x.DeviceId,StringComparer.Ordinal),
                    materialization.InputsByZoneId.Values.First().Boundary.MonthIndexOneBased ??
                        throw new InvalidOperationException("WP21-R2E1: accepted ISO month axis missing"));
            }
        }
        var physical=PhysicalDeviceEnergyMonthlyProjector.Project(materialization,
            hydronic.AcceptedHours,hydronicAudit,lighting,fanMonths);
        if(!physical.PhysicalMonthConserved)
            throw new InvalidOperationException("WP21-R2E1: source physical months did not conserve");
        return physical;
    }
}
