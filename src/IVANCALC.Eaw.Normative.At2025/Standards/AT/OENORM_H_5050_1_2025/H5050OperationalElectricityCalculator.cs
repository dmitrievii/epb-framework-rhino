using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>
/// ÖNORM H 5050-1:2025-10 equations (4) and (5), Betriebsstrombedarf (BSB).
/// The required q_i,h, q_i,c and x_Ger,q values are taken from the already-resolved B 8110-5
/// usage profile. Calendar days, not usage days, are used by equation (4).
/// </summary>
public sealed class H5050OperationalElectricityCalculator
{
    private static readonly double[] CalendarDays = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };

    public MonthlyValues<EnergyKWh> Calculate(EawProject project, IUsageProfileService profiles)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(profiles);
        if (project.RegulatoryContext.BuildingCategory != BuildingCategory.NonResidentialBuilding)
            return MonthlyValues<EnergyKWh>.Zero;

        var monthly = new double[12];
        foreach (var zone in project.UseZones)
        {
            var profile = zone.ResolveUsageProfile(profiles);
            if (profile.Group != UsageProfileGroup.NonResidential)
                throw new InvalidOperationException($"H 5050 BSB requires a non-residential usage profile for zone '{zone.Id.Value}'.");

            var coolingGainDensity = profile.InternalGainsCoolingWattsPerSquareMetre
                ?? throw new InvalidOperationException($"H 5050 BSB requires q_i,c for non-residential profile '{profile.Id.Value}'.");
            var averageEquipmentGain = 0.5 * (
                profile.InternalGainsHeatingWattsPerSquareMetre +
                coolingGainDensity) * profile.EquipmentGainFraction;

            for (var month = 0; month < 12; month++)
            {
                monthly[month] += averageEquipmentGain *
                    zone.ConditionedGrossFloorAreaSquareMetres * CalendarDays[month] * 24.0 / 1000.0;
            }
        }
        return new MonthlyValues<EnergyKWh>(monthly);
    }
}
