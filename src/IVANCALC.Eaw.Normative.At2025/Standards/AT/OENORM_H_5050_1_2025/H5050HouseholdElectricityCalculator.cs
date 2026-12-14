using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Normative.At2025.H5050_1;

/// <summary>H 5050-1:2025 §5.2 Eqs.(1)-(3). Profile-derived HHSB, conditioned BGF,
/// calendar days and continuous 24-hour reporting basis; independent of thermal-gain scheduling.</summary>
public sealed class H5050HouseholdElectricityCalculator
{
    private static readonly double[] CalendarDays = {31,28,31,30,31,30,31,31,30,31,30,31};

    public MonthlyValues<EnergyKWh> Calculate(EawProject project, IUsageProfileService profiles)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(profiles);
        if (project.RegulatoryContext.BuildingCategory == BuildingCategory.NonResidentialBuilding)
            throw new InvalidOperationException("H5050 HHSB must not be used for a non-residential building; resolve BSB instead.");
        var values = new double[12];
        foreach (var zone in project.UseZones)
        {
            var profile = zone.ResolveUsageProfile(profiles);
            if (profile.Group != UsageProfileGroup.Residential)
                throw new InvalidOperationException($"H5050 HHSB requires residential usage profile for {zone.Id.Value}.");
            double area = zone.ConditionedGrossFloorAreaSquareMetres;
            double density = profile.InternalGainsHeatingWattsPerSquareMetre;
            double equipmentFraction = profile.EquipmentGainFraction;
            if (!double.IsFinite(area) || area <= 0 || !double.IsFinite(density) || density < 0 ||
                !double.IsFinite(equipmentFraction) || equipmentFraction < 0 || equipmentFraction > 1)
                throw new InvalidOperationException("Invalid H5050 Eq.(1) floor area or equipment-gain inputs.");
            for (int i=0;i<12;i++) values[i] += density * equipmentFraction * area * CalendarDays[i] * 24 / 1000;
        }
        return new MonthlyValues<EnergyKWh>(values);
    }
}
